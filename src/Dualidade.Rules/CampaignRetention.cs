using Dualidade.Domain;

namespace Dualidade.Rules;

public sealed record ArchivedCombatEvent(string EncounterId, CombatEvent Event);

/// <summary>
/// Mantém no documento vivo da campanha apenas o que regra, correção ou tela atual ainda consultam.
/// O restante continua no banco: auditoria em campaign_events e combate em campaign_combat_events.
/// </summary>
public static class CampaignRetention
{
    public const int SchemaVersion = 1;
    public const int Checkpoints = 50;
    public const int LiveCombatEvents = 200;
    public const int EndedCombatEvents = 40;
    public const int RecentAudit = 100;

    public static CampaignState RequireKnownSchema(CampaignState state) => state.SchemaVersion is null or (>= 1 and <= SchemaVersion)
        ? state : throw new InvalidOperationException("campaign_schema_unsupported");

    /// <param name="oldestCheckpoint">Correções só voltam até aqui; toda auditoria posterior precisa permanecer para as barreiras.</param>
    public static (CampaignState State, ArchivedCombatEvent[] Archived) Trim(CampaignState state, long? oldestCheckpoint)
    {
        var from = Math.Min(oldestCheckpoint ?? long.MaxValue, state.Revision - RecentAudit);
        var archived = new List<ArchivedCombatEvent>();
        var encounters = state.Encounters?.Select(encounter =>
        {
            var events = encounter.Events ?? [];
            var limit = encounter.Ended ? EndedCombatEvents : LiveCombatEvents;
            if (events.Length <= limit) return encounter;
            var start = events.Length - limit;
            // O turno corrente fica inteiro; o primeiro fim de turno de cada um decide o bônus de primeiro turno.
            if (!encounter.Ended && Array.FindLastIndex(events, e => e.Kind is "turn_started" or "extra_turn_started") is >= 0 and var turn)
                start = Math.Min(start, turn);
            var actors = new HashSet<Guid?>(events.Skip(start).Where(e => e.Kind == "turn_ended").Select(e => e.ActorId));
            var kept = new List<CombatEvent>(limit + 8);
            foreach (var evt in events.Take(start).Reverse())
                if (!encounter.Ended && evt.Kind == "turn_ended" && actors.Add(evt.ActorId)) kept.Add(evt);
                else archived.Add(new(encounter.Id, evt));
            kept.Reverse();
            return encounter with { Events = [.. kept, .. events.Skip(start)] };
        }).ToArray();
        return (state with
        {
            SchemaVersion = SchemaVersion,
            Encounters = encounters,
            Audit = state.Audit.Where(a => a.Sequence > from || a.Arbitration is not null || a.Action == "ImportTalents").ToList()
        }, archived.ToArray());
    }
}
