using Dualidade.Domain;

namespace Dualidade.Rules;

public static class CombatAwakeningRules
{
    // O último encontro efetivamente iniciado é a fonte; um encontro intermediário
    // sem o personagem não apaga seu estado. Nunca transportar o auxílio ou a condição CD 30.
    public static ConditionInstance[] CarryToEncounter(CampaignState state, Guid character)
    {
        var last = (state.Encounters ?? []).LastOrDefault(e => e.Started && e.Ended
            && e.Participants.Any(p => p.Profile.CharacterId == character));
        return (last?.Participants.Single(p => p.Profile.CharacterId == character).Conditions ?? [])
            .Where(c => c.DefinitionId == "unconscious" && c.Id != CombatResurgenceRules.AwakeningConditionId)
            .Select(CombatConditions.Normalize).ToArray();
    }

    // Mesmo alcance de interação corporal das manobras; na arena usa volumes e barreiras reais.
    public static Result<bool> ValidateAssist(CampaignState state, Encounter encounter, CombatChange change)
    {
        if (change.ActorId is not { } actor || change.TargetId is not { } target || actor == target
            || !encounter.Participants.Any(p => p.Profile.CharacterId == target)) return Result<bool>.Fail("invalid_combat_target");
        var helper = CombatValidation.Participant(encounter, actor);
        var sheet = CombatValidation.Sheet(state, actor);
        if (!CombatValidation.Living(sheet) || sheet.Resources!.Health!.Frozen || sheet.Resurgence is { RemainingIntegrity: > 0 })
            return Result<bool>.Fail("combat_action_impossible");
        var cost = CombatValidation.Cost(encounter.Turn!, helper, CombatCost.Main);
        if (!cost.IsSuccess) return cost;
        if (ArenaRules.Attached(state, encounter))
        {
            var scene = PerceptionService.Scene(state, encounter);
            var from = scene.Tokens.Single(t => t.CharacterId == actor);
            var to = scene.Tokens.Single(t => t.CharacterId == target);
            if (SpatialService.Distance(from.Position, from.Body, to.Position, to.Body) > 2 || !SpatialService.Ray(scene, from, to))
                return Result<bool>.Fail("combat_target_out_of_range");
        }
        else if (CombatMath.Distance(helper.Profile.Position, CombatValidation.Participant(encounter, target).Profile.Position) > 2)
            return Result<bool>.Fail("combat_target_out_of_range");
        // A prévia não consulta consciência/vida do alvo: não é uma sonda de estado secreto.
        return Result<bool>.Success(true);
    }

    public static bool Eligible(SheetState sheet, Participant participant) => CombatValidation.Living(sheet)
        && sheet.Resources!.Health!.Frozen == false && CombatMath.Available(sheet, AttributeKind.Will)
        && (sheet.Resurgence is { AwaitingAwakening: true } || (participant.Conditions ?? []).Any(c => c.DefinitionId == "unconscious" && c.Id != CombatResurgenceRules.AwakeningConditionId));

    public static void Assist(CombatSession session, CombatChange change)
    {
        session.Require(ValidateAssist(session.State, session.Encounter, change));
        var actor = change.ActorId!.Value;
        var target = change.TargetId!.Value;
        session.Spend(CombatCost.Main);
        var natural = session.Dice.Draw(20); // Sem VON, perícia ou bônus do ajudante.
        var recipient = session.Participant(target);
        if (recipient.AwakeningAssist is null && Eligible(session.Sheet(target), recipient))
            session.SetParticipant(target, p => p with { AwakeningAssist = natural });
        // Mesmo evento visível para tentativa elegível, redundante ou sem efeito; o estado real é reservado.
        session.Event("awakening_assist", actor, target, "Tentativa de auxílio ao despertar (d20 puro; somente a primeira elegível vale).",
            new(0, session.CommandId, session.Time, "awakening_assist", Natural: natural));
    }

    public static void AwakenAtEndOfTurn(CombatSession session, Guid actor)
    {
        var sheet = session.Sheet(actor);
        if (!CombatValidation.Living(sheet) || sheet.Resources!.Health!.Frozen
            || sheet.Resurgence is { AwaitingAwakening: true } || !CombatMath.Available(sheet, AttributeKind.Will)) return;
        var conditions = session.Participant(actor).Conditions ?? [];
        var unconscious = conditions.Where(c => c.DefinitionId == "unconscious" && c.Id != CombatResurgenceRules.AwakeningConditionId).ToArray();
        if (unconscious.Length == 0) return;
        var natural = session.Dice.Draw(20);
        var total = natural + CombatMath.Mod(sheet, AttributeKind.Will) + (session.Participant(actor).AwakeningAssist ?? 0) + PerkRules.Awakening(session.State, session.Participant(actor));
        var success = total >= 15;
        if (success)
            session.SetParticipant(actor, p => p with { Conditions = (p.Conditions ?? []).Where(c => c.DefinitionId != "unconscious" || c.Id == CombatResurgenceRules.AwakeningConditionId).ToArray() });
        var kind = unconscious.Any(c => c.KnownToController) ? "awakening" : "awakening_hidden";
        session.Event(kind, actor, message: success ? "Despertou (CD 15)." : "Permanece inconsciente (CD 15).",
            details: new(0, session.CommandId, session.Time, kind, Natural: natural, AttackTotal: total, Hit: success));
    }
}
