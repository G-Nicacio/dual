using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class RacialAscensionClockTests
{
    private static CampaignState Marked(bool active = true)
    {
        var s = Setup();
        var sheet = Character(s, A) with
        {
            RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Conflict, "fixture"),
            AscensionUsage = new(0),
            ConventionalAscensionActive = true
        };
        sheet = AscensionBudgetRules.RecordActiveRound(sheet, Encounter(s).Id, 1).Value!;
        if (!active) sheet = AscensionBudgetRules.EndConventionalAscension(sheet).Value!;
        return s with { Characters = s.Characters.Select(c => c.Id == A ? c with { Sheet = sheet } : c).ToList() };
    }

    [Fact]
    public void GlobalBoundaryDebitsAndCarriesActiveFormButNotExtraTurn()
    {
        var s = Marked();
        s = Do(s, new(CombatAction.ExtraTurn, TargetId: A));
        s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        Assert.True(Encounter(s).Turn!.Extra);
        s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        Assert.Equal(0, Character(s, A).AscensionUsage!.SpentRounds);
        for (var round = 1; round <= 3; round++)
        {
            if (round > 1) s = Do(s, new(CombatAction.EndTurn, ActorId: A));
            s = Do(s, new(CombatAction.EndTurn, ActorId: B));
            var sheet = Character(s, A);
            Assert.Equal(round, sheet.AscensionUsage!.SpentRounds);
            Assert.Equal(round + 1, Encounter(s).Round);
            Assert.Equal(round < 3, sheet.ConventionalAscensionActive);
            Assert.Equal(round < 3 ? new AscensionRoundUse(Encounter(s).Id, round + 1) : new AscensionRoundUse(Encounter(s).Id, round, true), sheet.AscensionRound);
        }
    }

    [Fact]
    public void PausedBoundaryDoesNotDebitUntilContinuedEvenWhenFormAlreadyEnded()
    {
        var s = Marked(false);
        s = ResourceEngine.Apply(s, Guid.NewGuid(), A, new(ResourceAction.RegisterTimedEffect, Effect: new("decision", A, TimedEffectKind.Decision, 5, Dangerous: true, Source: "fixture"), Reason: "Fixture")).Value!;
        s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        s = Do(s, new(CombatAction.EndTurn, ActorId: B));
        Assert.True(Encounter(s).RoundDue);
        Assert.Equal(0, Character(s, A).AscensionUsage!.SpentRounds);
        s = ResourceEngine.Apply(s, Guid.NewGuid(), null, new(ResourceAction.ResolveDecision, EffectId: "decision", Approve: true, Reason: "Fixture")).Value!;
        s = Do(s, new(CombatAction.ContinueRound));
        Assert.Equal(1, Character(s, A).AscensionUsage!.SpentRounds);
        Assert.True(Character(s, A).AscensionRound!.Debited);
        s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        s = Do(s, new(CombatAction.EndTurn, ActorId: B));
        Assert.Equal(1, Character(s, A).AscensionUsage!.SpentRounds);
    }

    [Fact]
    public void UnconfirmedBoundaryDoesNotInventDebitOrMutateOriginal()
    {
        var s = Marked();
        s = s with { Characters = s.Characters.Select(c => c.Id == A ? c with { Sheet = c.Sheet! with { AscensionRound = null } } : c).ToList() };
        s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        var frozen = JsonSerializer.Serialize(s);
        Assert.Equal("ascension_round_not_recorded", CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.EndTurn, ActorId: B)).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(s));
    }

    [Fact]
    public void ExplicitUnconsciousnessEndsFormButPreservesPendingRound()
    {
        var s = Marked();
        var before = Character(s, A);
        s = Do(s, new(CombatAction.AddCondition, TargetId: A, Condition: new("sleep", "unconscious", "fixture", Remaining: 2)));
        var ended = Character(s, A);
        Assert.False(ended.ConventionalAscensionActive);
        Assert.Equal(before.AscensionRound, ended.AscensionRound);
        Assert.Equal(before.AscensionUsage, ended.AscensionUsage);
        Assert.Equal(before.CurrentHp, ended.CurrentHp);
        Assert.Equal(before.CurrentEnergy, ended.CurrentEnergy);
        s = Do(s, new(CombatAction.RemoveCondition, TargetId: A, ConditionId: "sleep"));
        Assert.False(Character(s, A).ConventionalAscensionActive);
        s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        s = Do(s, new(CombatAction.EndTurn, ActorId: B));
        Assert.Equal(1, Character(s, A).AscensionUsage!.SpentRounds);
        Assert.True(Character(s, A).AscensionRound!.Debited);
        Assert.False(Character(s, A).ConventionalAscensionActive);
    }

    [Fact]
    public void StunAndDyingDoNotProveUnconsciousness()
    {
        var s = Marked();
        s = Do(s, new(CombatAction.AddCondition, TargetId: A, Condition: new("stun", "stunned", "fixture", Remaining: 2)));
        Assert.True(Character(s, A).ConventionalAscensionActive);
        s = ResourceEngine.Apply(s, Guid.NewGuid(), A, new(ResourceAction.Health, Health: new(HealthAction.Damage, Character(s, A).CurrentHp!.Value, Origin: "fixture"), Reason: "Fixture")).Value!;
        Assert.Equal(LifeState.Dying, Character(s, A).Resources!.Health!.Life);
        Assert.True(Character(s, A).ConventionalAscensionActive);
        s = Do(s, new(CombatAction.AddCondition, TargetId: A, Condition: new("sleep", "unconscious", "fixture", Remaining: 2)));
        Assert.False(Character(s, A).ConventionalAscensionActive);
    }

    [Fact]
    public void UnconsciousnessDoesNotTurnAssimilationIntoConventionalForm()
    {
        var s = Setup(a: Sheet() with { RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Assimilation, "fixture") });
        s = Do(s, new(CombatAction.AddCondition, TargetId: A, Condition: new("sleep", "unconscious", "fixture", Remaining: 2)));
        var sheet = Character(s, A);
        Assert.Equal(HybridStage.Assimilation, sheet.RacialIdentity!.Stage);
        Assert.Null(sheet.ConventionalAscensionActive);
        Assert.Null(sheet.AscensionUsage);
        Assert.Equal(AscensionBudgetKind.Unlimited, AscensionBudgetRules.Describe(sheet).Kind);
    }

    private static CampaignState Inactive(HybridStage stage = HybridStage.Conflict, int spent = 0) => Setup(a: Sheet() with
    {
        RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, stage, "fixture"),
        AscensionUsage = new(spent),
        ConventionalAscensionActive = false
    });

    [Theory]
    [InlineData(HybridStage.Conflict)]
    [InlineData(HybridStage.Coexistence)]
    public void ActivationConsumesFullMovementAndFreeEndKeepsRound(HybridStage stage)
    {
        var s = Inactive(stage);
        var before = Character(s, A);
        var maximum = CombatMovement.Maximum(s, Encounter(s), A);
        Assert.True(maximum > 0);
        var frozen = JsonSerializer.Serialize(s);
        var prepared = CombatAscensionRules.Prepare(s, Encounter(s), A, true);
        Assert.True(prepared.IsSuccess, prepared.Error);
        Assert.Equal(maximum, prepared.Value!.MovementCost);
        Assert.Equal(frozen, JsonSerializer.Serialize(s));
        s = Do(s, new(CombatAction.ActivateAscension, ActorId: A));
        Assert.True(Character(s, A).ConventionalAscensionActive);
        Assert.Equal(before.CurrentHp, Character(s, A).CurrentHp);
        Assert.Equal(before.CurrentEnergy, Character(s, A).CurrentEnergy);
        Assert.Equal(0, Character(s, A).AscensionUsage!.SpentRounds);
        Assert.Equal(maximum, Encounter(s).Turn!.MovementSpent);
        Assert.Equal(0, Encounter(s).Turn!.MovementRemaining);
        Assert.True(Encounter(s).Turn!.MainAvailable);
        Assert.True(Encounter(s).Turn!.BonusAvailable);
        Assert.True(Encounter(s).Turn!.Acted);
        Assert.Equal("insufficient_movement", CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.Move, ActorId: A, Destination: new(-1))).Error);
        s = Do(s, new(CombatAction.DeactivateAscension, ActorId: A));
        Assert.False(Character(s, A).ConventionalAscensionActive);
        Assert.False(Character(s, A).AscensionRound!.Debited);
        Assert.Equal(maximum, Encounter(s).Turn!.MovementSpent);
        s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        s = Do(s, new(CombatAction.EndTurn, ActorId: B));
        Assert.Equal(1, Character(s, A).AscensionUsage!.SpentRounds);
    }

    [Fact]
    public void PartialMovementCannotPayFullActionButDashCanSupplyAnother()
    {
        var s = Inactive();
        s = Do(s, new(CombatAction.Move, ActorId: A, Destination: new(.5m)));
        var frozen = JsonSerializer.Serialize(s);
        Assert.Equal("insufficient_movement", CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.ActivateAscension, ActorId: A)).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(s));
        var remaining = CombatMovement.Remaining(s, Encounter(s));
        s = Do(s, new(CombatAction.Dash, ActorId: A));
        s = Do(s, new(CombatAction.ActivateAscension, ActorId: A));
        Assert.Equal(remaining, Encounter(s).Turn!.MovementRemaining);
        Assert.False(Encounter(s).Turn!.MainAvailable);
    }

    [Fact]
    public void AcceptancePaysBonusAndCannotReuseItAfterFreeEnd()
    {
        var s = Inactive(HybridStage.Acceptance);
        var movement = Encounter(s).Turn!.MovementRemaining;
        s = Do(s, new(CombatAction.ActivateAscension, ActorId: A));
        Assert.False(Encounter(s).Turn!.BonusAvailable);
        Assert.Equal(movement, Encounter(s).Turn!.MovementRemaining);
        Assert.True(Encounter(s).Turn!.MainAvailable);
        s = Do(s, new(CombatAction.DeactivateAscension, ActorId: A));
        Assert.Equal("combat_action_unavailable", CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.ActivateAscension, ActorId: A)).Error);
        Assert.False(Character(s, A).ConventionalAscensionActive);
        Assert.Equal(0, Character(s, A).AscensionUsage!.SpentRounds);
    }

    [Fact]
    public void ActivationRejectsExhaustedBlockedWrongTurnAndPausedWithoutMutation()
    {
        var s = Inactive(spent: 3);
        var change = new CombatChange(CombatAction.ActivateAscension, ActorId: A);
        Assert.Equal("ascension_budget_exhausted", CombatEngine.Apply(s, Guid.NewGuid(), change).Error);
        s = Inactive();
        Assert.Equal("not_your_turn", CombatEngine.Apply(s, Guid.NewGuid(), change with { ActorId = B }).Error);
        Assert.Equal("session_paused", CombatEngine.Apply(s with { Table = new(Paused: true) }, Guid.NewGuid(), change).Error);
        s = Do(s, new(CombatAction.AddCondition, TargetId: A, Condition: new("sleep", "unconscious", "fixture", Remaining: 2)));
        var frozen = JsonSerializer.Serialize(s);
        Assert.Equal("combat_action_impossible", CombatEngine.Apply(s, Guid.NewGuid(), change).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(s));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EndEncounterSettlesPendingRoundWithoutAdvancingClock(bool active)
    {
        var s = Marked(active);
        var time = s.Timeline!.Seconds;
        s = Do(s, new(CombatAction.End));
        Assert.True(Encounter(s).Ended);
        Assert.Equal(time, s.Timeline!.Seconds);
        Assert.Equal(1, Character(s, A).AscensionUsage!.SpentRounds);
        Assert.False(Character(s, A).ConventionalAscensionActive);
        Assert.True(Character(s, A).AscensionRound!.Debited);
        Assert.Equal("encounter_unavailable", CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.End)).Error);
    }

    [Fact]
    public void EndEncounterRejectsMissingMarkAndPreservesAssimilation()
    {
        var s = Marked();
        s = s with { Characters = s.Characters.Select(c => c.Id == A ? c with { Sheet = c.Sheet! with { AscensionRound = null } } : c).ToList() };
        var frozen = JsonSerializer.Serialize(s);
        Assert.Equal("ascension_round_not_recorded", CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.End)).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(s));
        var assimilated = Sheet() with { RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Assimilation, "fixture") };
        s = Do(Setup(a: assimilated), new(CombatAction.End));
        Assert.Equal(HybridStage.Assimilation, Character(s, A).RacialIdentity!.Stage);
        Assert.Null(Character(s, A).ConventionalAscensionActive);
        Assert.Null(Character(s, A).AscensionUsage);
    }

    [Fact]
    public void AscensionEventsAreReservedEvenFromController()
    {
        var s = Inactive();
        var gm = Guid.NewGuid(); var player = Guid.NewGuid();
        s = s with { Members = [new(gm, CampaignRole.GameMaster), new(player, CampaignRole.Player)], Access = [new(A, player, true)] };
        s = Do(s, new(CombatAction.ActivateAscension, ActorId: A));
        s = Do(s, new(CombatAction.DeactivateAscension, ActorId: A));
        Assert.Contains(CombatProjection.Project(s, gm).Single().Events, e => e.Kind == "ascension_activated");
        Assert.Contains(CombatProjection.Project(s, gm).Single().Events, e => e.Kind == "ascension_deactivated");
        Assert.DoesNotContain(CombatProjection.Project(s, player).Single().Events, e => e.Kind.StartsWith("ascension_", StringComparison.Ordinal));
    }
}
