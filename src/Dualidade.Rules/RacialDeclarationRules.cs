using Dualidade.Domain;
namespace Dualidade.Rules;

public static class RacialDeclarationRules
{
    // Recitação em progresso é explicitamente interrompível; categoria/nome não autorizam outros poderes.
    public static CampaignState Open(CampaignState state, Guid actor, Guid command, string? instanceId = null)
    {
        var e = (state.Encounters ?? []).SingleOrDefault(e => e.Started && !e.Ended && e.Participants.Any(p => p.Profile.CharacterId == actor));
        if (e is null || e.Pending is not null || !Eligible(state, e, actor, instanceId)) return state;
        var session = new CombatSession(state, e, command, null);
        Next(session, new(new(command.ToString("N"), actor, RegionId: instanceId), actor, "racial-manifestation", ContactQueue: e.Order.Where(id => id != actor).ToArray()));
        return session.Finish();
    }
    private static bool Eligible(CampaignState state, Encounter e, Guid actor, string? instanceId) => instanceId is null
        ? (state.Assets?.Recitations ?? []).Any(r => r.CasterId == actor && r.EncounterId == e.Id)
        : (state.Assets?.Instances ?? []).Any(i => i.Id == instanceId && i.CasterId == actor && i.Status == InstanceStatus.Active
            && (state.Assets?.Catalog?.Manifestations ?? []).Any(d => d.Id == i.DefinitionId && d.Version == i.DefinitionVersion && d.Duration.RequiresConcentration == true));
    public static void Next(CombatSession s, PendingResolution pending)
    {
        s.Encounter = s.Encounter with { Pending = null };
        if (!Eligible(s.State, s.Encounter, pending.Plan.ActorId, pending.Plan.RegionId)) return;
        var queue = pending.ContactQueue ?? [];
        for (var i = 0; i < queue.Length; i++)
        {
            var id = queue[i]; var p = s.Participant(id); var sheet = s.Sheet(id);
            if (!CombatAttackResolution.CanReact(s, p)) continue;
            var definition = (p.Profile.RacialCapabilities ?? []).Select(pin => RacialCapabilityRules.Bind(s.State, s.Encounter, id, pin))
                .Where(b => b.IsSuccess && b.Value!.Targeting.Racial!.Kind == RacialCapabilityKind.Hollenschrei).Select(b => b.Value!).FirstOrDefault();
            if (definition is null || CombatMath.Distance(p.Profile.Position, s.Participant(pending.Plan.ActorId).Profile.Position) > (CombatMath.Mastery(sheet, definition.Access.MasteryId) >= 4 ? 12 : 8)
                || definition.Targeting.LineOfEffect && !SpatialCombat.LineOfEffect(s.State, s.Encounter, id, pending.Plan.ActorId)) continue;
            s.Encounter = s.Encounter with { Pending = pending with { ReactorId = id, RacialResponse = null, ContactQueue = queue.Skip(i + 1).ToArray() } };
            return;
        }
    }
}
