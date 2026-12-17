using Dualidade.Domain;

namespace Dualidade.Rules;

public static class CombatAwakeningRules
{
    public static void AwakenAtEndOfTurn(CombatSession session, Guid actor)
    {
        var sheet = session.Sheet(actor);
        if (!CombatValidation.Living(sheet) || sheet.Resources!.Health!.Frozen
            || sheet.Resurgence is { AwaitingAwakening: true } || !CombatMath.Available(sheet, AttributeKind.Will)) return;
        var conditions = session.Participant(actor).Conditions ?? [];
        var unconscious = conditions.Where(c => c.DefinitionId == "unconscious" && c.Id != CombatResurgenceRules.AwakeningConditionId).ToArray();
        if (unconscious.Length == 0) return;
        var natural = session.Dice.Draw(20);
        var total = natural + CombatMath.Mod(sheet, AttributeKind.Will);
        var success = total >= 15;
        if (success)
            session.SetParticipant(actor, p => p with { Conditions = (p.Conditions ?? []).Where(c => c.DefinitionId != "unconscious" || c.Id == CombatResurgenceRules.AwakeningConditionId).ToArray() });
        var kind = unconscious.Any(c => c.KnownToController) ? "awakening" : "awakening_hidden";
        session.Event(kind, actor, message: success ? "Despertou (CD 15)." : "Permanece inconsciente (CD 15).",
            details: new(0, session.CommandId, session.Time, kind, Natural: natural, AttackTotal: total, Hit: success));
    }
}
