using Dualidade.Domain;

namespace Dualidade.Rules;

public sealed record CombatAscensionPlan(SheetState Sheet, TurnState Turn, CombatCost? ActionCost, decimal MovementCost);

// D03: candidatos sem RNG, custo de Energy ou concessão de capacidades.
public static class CombatAscensionRules
{
    public static Result<CombatAscensionPlan> Prepare(CampaignState state, Encounter encounter, Guid actor, bool activate)
    {
        if (!encounter.Started || encounter.Ended || encounter.Pending is not null || encounter.RoundDue
            || state.Table?.Paused == true || state.Timeline?.Decision is not null || state.Timeline?.ActiveRestId is not null
            || state.Arena?.Instance?.Trajectory is not null)
            return Result<CombatAscensionPlan>.Fail("combat_resolution_pending");
        if (encounter.Turn is not { } turn || turn.CharacterId != actor)
            return Result<CombatAscensionPlan>.Fail("not_your_turn");
        var participant = CombatValidation.Participant(encounter, actor);
        var sheet = CombatValidation.Sheet(state, actor);
        if (sheet.Resurgence is { RemainingIntegrity: > 0 } or { AwaitingAwakening: true })
            return Result<CombatAscensionPlan>.Fail("resurgence_blocks_conventional_ascension");
        if (!CombatValidation.Living(sheet) || sheet.Resources!.Health!.Frozen
            || CombatValidation.Restricted(participant, ActionRestriction.Body))
            return Result<CombatAscensionPlan>.Fail("combat_action_impossible");
        if (!activate)
        {
            if (sheet.ConventionalAscensionActive != true)
                return Result<CombatAscensionPlan>.Fail("conventional_ascension_not_active");
            if (sheet.AscensionRound is not { Debited: false } mark || mark.EncounterId != encounter.Id || mark.Round != encounter.Round)
                return Result<CombatAscensionPlan>.Fail("ascension_round_not_recorded");
            var ended = AscensionBudgetRules.EndConventionalAscension(sheet);
            if (!ended.IsSuccess) return Result<CombatAscensionPlan>.Fail(ended.Error!);
            var free = CombatActionRules.Spend(turn, ended.Value!, CombatCost.Free);
            return Result<CombatAscensionPlan>.Success(new(free.Sheet, free.Turn, CombatCost.Free, 0));
        }
        var activation = AscensionBudgetRules.PrepareActivation(sheet, encounter.Id, encounter.Round);
        if (!activation.IsSuccess) return Result<CombatAscensionPlan>.Fail(activation.Error!);
        if (activation.Value!.Cost == AscensionActivationCost.Bonus)
        {
            var valid = CombatValidation.Cost(turn, participant, CombatCost.Bonus);
            if (!valid.IsSuccess) return Result<CombatAscensionPlan>.Fail(valid.Error!);
            var bonus = CombatActionRules.Spend(turn, activation.Value.Sheet, CombatCost.Bonus);
            return Result<CombatAscensionPlan>.Success(new(bonus.Sheet, bonus.Turn, CombatCost.Bonus, 0));
        }
        // Uma ação inteira corresponde à capacidade base atual; Dash já concede uma unidade adicional.
        var movement = CombatMovement.Maximum(state, encounter, actor);
        if (movement <= 0 || CombatMovement.Remaining(state, encounter) < movement)
            return Result<CombatAscensionPlan>.Fail("insufficient_movement");
        var spent = CombatActionRules.Spend(turn, activation.Value.Sheet, CombatCost.Free);
        return Result<CombatAscensionPlan>.Success(new(spent.Sheet,
            spent.Turn with { MovementSpent = checked(turn.MovementSpent + movement) }, null, movement));
    }

    public static Result<SheetState> SettleEncounter(SheetState sheet, string encounterId, int round)
    {
        if (sheet.ConventionalAscensionActive != true && sheet.AscensionRound is not { Debited: false })
            return Result<SheetState>.Success(sheet);
        if (sheet.AscensionRound is not { Debited: false } mark || mark.EncounterId != encounterId || mark.Round != round)
            return Result<SheetState>.Fail("ascension_round_not_recorded");
        var debited = AscensionBudgetRules.DebitRecordedRound(sheet, encounterId, round);
        if (!debited.IsSuccess) return debited;
        return AscensionBudgetRules.EndConventionalAscension(debited.Value!);
    }
}
