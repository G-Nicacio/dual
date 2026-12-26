using Dualidade.Domain;

namespace Dualidade.Rules;

// ADR 0014: integração reservada, sem inferir histórico de personagens importados.
public static class CombatResurgenceRules
{
    public const string AwakeningConditionId = "unconscious:awakening";

    private static MasteryDefinition[] Definitions(CampaignState state) => [.. SheetCatalog.Masteries, .. state.MasteryCatalog ?? []];

    public static Result<SheetState> Prepare(CampaignState state, Encounter encounter, CombatChange change, Guid commandId)
    {
        if (!encounter.Started || encounter.Ended || encounter.Pending is not null || encounter.RoundDue
            || state.Table?.Paused == true || state.Timeline?.Decision is not null || state.Timeline?.ActiveRestId is not null
            || state.Arena?.Instance?.Trajectory is not null)
            return Result<SheetState>.Fail("combat_resolution_pending");
        if (change.TargetId is not { } target || !encounter.Participants.Any(p => p.Profile.CharacterId == target))
            return Result<SheetState>.Fail("invalid_combat_target");
        if (string.IsNullOrWhiteSpace(change.Reason) || change.PhysicalRolls is not null)
            return Result<SheetState>.Fail("invalid_resurgence_command");
        var sheet = CombatValidation.Sheet(state, target);
        if (change.Action == CombatAction.GrantResurgence)
        {
            if (commandId == Guid.Empty) return Result<SheetState>.Fail("invalid_resurgence_record");
            // O mestre confirma expressamente que não há utilização anterior fora do registro digital.
            var eligibility = RacialResurgenceRules.Prepare(sheet,
                change.ResurgenceHistoryConfirmed == true ? false : null, change.ResurgenceIntegrity, Definitions(state));
            if (!eligibility.IsSuccess) return Result<SheetState>.Fail(eligibility.Error!);
            // Não usar os máximos da ficha original como substituto da futura ficha de ápice.
            return Result<SheetState>.Fail("resurgence_peak_and_bot_required");
        }
        if (change.Action != CombatAction.DamageResurgenceIntegrity || change.ResurgenceHistoryConfirmed is not null
            || change.ResurgenceIntegrity is not { } amount)
            return Result<SheetState>.Fail("invalid_resurgence_command");
        return RacialResurgenceRules.DamageIntegrity(sheet, encounter.Id, amount, Definitions(state), state.Timeline?.Seconds ?? 0);
    }

    public static void Apply(CombatSession session, CombatChange change)
    {
        var prepared = Prepare(session.State, session.Encounter, change, session.CommandId);
        if (!prepared.IsSuccess) throw new InvalidOperationException(prepared.Error);
        var target = change.TargetId!.Value;
        var sheet = prepared.Value!;
        session.SetSheet(target, sheet);
        EnsureAwakeningCondition(session, target);
        session.Event(sheet.Resurgence!.AwaitingAwakening ? "resurgence_integrity_broken" : "resurgence_integrity_damaged", target: target, message: change.Reason!);
    }

    // A quebra já encerrou Trwanie na ficha, sem pagamento. Falta soltar o vínculo do encontro, que senão cobraria a manutenção ou o fim dele.
    internal static bool Released(Participant participant, SheetState? sheet) => participant.Trwanie is not null
        && sheet is { Resurgence.AwaitingAwakening: true, Resources.Health.Frozen: false };

    internal static Encounter Release(Encounter encounter, Guid actor) => encounter with
    {
        Participants = encounter.Participants.Select(p => p.Profile.CharacterId == actor ? p with { Trwanie = null } : p).ToArray()
    };

    internal static void ReleaseTrwanie(CombatSession session)
    {
        foreach (var actor in session.Encounter.Participants.Select(p => p.Profile.CharacterId).Where(id => Released(session.Participant(id), session.Sheet(id))).ToArray())
        {
            session.Encounter = Release(session.Encounter, actor);
            session.Event("trwanie_ended", actor, message: "resurgence_break");
        }
    }

    // O mesmo para comando fora do combate, como dano registrado pelo mestre.
    internal static CampaignState ReleaseTrwanie(CampaignState state)
    {
        bool Holds(Participant p) => Released(p, state.Characters.FirstOrDefault(c => c.Id == p.Profile.CharacterId)?.Sheet);
        return !(state.Encounters ?? []).Any(e => e.Participants.Any(Holds)) ? state : state with
        {
            Encounters = state.Encounters!.Select(e => e.Participants.Where(Holds).Select(p => p.Profile.CharacterId).Aggregate(e, Release)).ToArray()
        };
    }

    // O estado persistente, não a duração de uma condição genérica, governa esta inconsciência.
    public static void EnsureAwakeningCondition(CombatSession session, Guid actor)
    {
        if (session.Sheet(actor).Resurgence is not { AwaitingAwakening: true }) return;
        if ((session.Participant(actor).Conditions ?? []).Any(c => c.Id == AwakeningConditionId)) return;
        var condition = CombatConditions.Normalize(new(AwakeningConditionId, "unconscious", "ADR 0014", Remaining: int.MaxValue, Independent: true, KnownToController: true));
        session.SetParticipant(actor, p => p with { Conditions = [.. p.Conditions ?? [], condition] });
    }

    public static void AwakenAtEndOfTurn(CombatSession session, Guid actor)
    {
        var sheet = session.Sheet(actor);
        if (sheet.Resurgence is not { AwaitingAwakening: true } || !CombatValidation.Living(sheet)
            || sheet.Resources!.Health!.Frozen || !CombatMath.Available(sheet, AttributeKind.Will)) return;
        var natural = session.Dice.Draw(20);
        var assistance = session.Participant(actor).AwakeningAssist;
        var total = natural + CombatMath.Mod(sheet, AttributeKind.Will) + (assistance ?? 0);
        var result = RacialResurgenceRules.AttemptAwakening(sheet, natural, Definitions(session.State), assistance);
        if (!result.IsSuccess) throw new InvalidOperationException(result.Error);
        session.SetSheet(actor, result.Value!);
        if (!result.Value!.Resurgence!.AwaitingAwakening)
            session.SetParticipant(actor, p => p with { Conditions = (p.Conditions ?? []).Where(c => c.Id != AwakeningConditionId).ToArray() });
        session.Event("resurgence_awakening", actor, message: "Despertar CD 30.", details: new(0, session.CommandId, session.Time, "resurgence_awakening", Natural: natural, AttackTotal: total, Hit: !result.Value!.Resurgence!.AwaitingAwakening));
    }
}
