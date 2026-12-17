using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class CombatAwakeningTests
{
    private static CampaignState Unconscious(CampaignState state, bool known = true, TickUnit unit = TickUnit.TargetTurn) => Do(state,
        new(CombatAction.AddCondition, TargetId: A, Condition: new("sleep", "unconscious", "fixture", Unit: unit, KnownToController: known)));

    [Theory]
    [InlineData(14, false)]
    [InlineData(15, true)]
    public void CombatOrdinaryAwakeningUsesWillAndDifficulty15(int natural, bool success)
    {
        var state = Unconscious(Setup());
        var before = Character(state, A);
        var cursor = Encounter(state).RandomCursor;
        state = Do(state, new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: [new(20, natural)]));
        var evt = Assert.Single(Encounter(state).Events!, e => e.Kind == "awakening");
        Assert.Equal(success, evt.Hit);
        Assert.Equal((decimal)natural, evt.AttackTotal);
        Assert.Equal(cursor + 1, Encounter(state).RandomCursor);
        Assert.Equal(!success, (CombatValidation.Participant(Encounter(state), A).Conditions ?? []).Any(c => c.DefinitionId == "unconscious"));
        Assert.Equal(before.CurrentHp, Character(state, A).CurrentHp);
        Assert.Equal(before.CurrentEnergy, Character(state, A).CurrentEnergy);
        Assert.Equal(B, Encounter(state).Turn!.CharacterId);
    }

    [Fact]
    public void CombatFailurePersistsAcrossGlobalRoundAndOnlyOwnTurnRolls()
    {
        var a = Sheet();
        a = a with { Modifiers = [new("will", AttributeKind.Will, ModifierLayer.Temporary, ModifierOperation.Override, 20)] };
        var state = Unconscious(Setup(a), unit: TickUnit.GlobalRound);
        state = Do(state, new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: [new(20, 11)]));
        state = Do(state, new(CombatAction.EndTurn, ActorId: B, PhysicalRolls: []));
        Assert.True(CombatValidation.Restricted(CombatValidation.Participant(Encounter(state), A), ActionRestriction.Body));
        state = Do(state, new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: [new(20, 12)]));
        Assert.False(CombatValidation.Restricted(CombatValidation.Participant(Encounter(state), A), ActionRestriction.Body));
        Assert.Equal(2, Encounter(state).Events!.Count(e => e.Kind == "awakening"));
    }

    [Fact]
    public void CombatMoribundUsesSurvivalWithoutSecondAwakeningRoll()
    {
        var state = Unconscious(Setup());
        var sheet = Character(state, A);
        state = state with
        {
            Characters = state.Characters.Select(c => c.Id == A ? c with
            {
                Sheet = sheet with
                {
                    CurrentHp = 0,
                    Resources = sheet.Resources! with { Health = sheet.Resources!.Health! with { Life = LifeState.Dying } }
                }
            } : c).ToList()
        };
        state = Do(state, new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: [new(20, 20)]));
        Assert.Single(Encounter(state).Events!, e => e.Kind == "death_save");
        Assert.DoesNotContain(Encounter(state).Events!, e => e.Kind == "awakening");
        Assert.True(CombatValidation.Restricted(CombatValidation.Participant(Encounter(state), A), ActionRestriction.Body));
    }

    [Fact]
    public void CombatHiddenUnconsciousnessDoesNotPublishAwakeningEvent()
    {
        var state = Unconscious(Setup(), false);
        var player = Guid.NewGuid();
        state = state with { Members = [new(player, CampaignRole.Player)], Access = [new(A, player, true)] };
        state = Do(state, new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: [new(20, 15)]));
        Assert.Single(Encounter(state).Events!, e => e.Kind == "awakening_hidden");
        Assert.DoesNotContain(CombatProjection.Project(state, player).Single().Events, e => e.Kind.Contains("awakening", StringComparison.Ordinal));
    }
    private static CampaignState TargetAsleep(CampaignState state, bool known = true) => Do(state,
        new(CombatAction.AddCondition, TargetId: B, Condition: new("sleep", "unconscious", "fixture", KnownToController: known)));

    private static CombatChange Aid(int roll) => new(CombatAction.AssistAwakening, ActorId: A, TargetId: B, PhysicalRolls: [new(20, roll)]);

    [Theory]
    [InlineData(8, false)]
    [InlineData(9, true)]
    public void CombatAssistUsesOnlyNaturalHelperRollAndRecipientWill(int helperRoll, bool success)
    {
        var helper = Sheet() with { Modifiers = [new("helper-will", AttributeKind.Will, ModifierLayer.Temporary, ModifierOperation.Override, 100)] };
        var target = Sheet() with { Modifiers = [new("target-will", AttributeKind.Will, ModifierLayer.Temporary, ModifierOperation.Override, 20)] };
        var state = TargetAsleep(Setup(helper, target));
        var cursor = Encounter(state).RandomCursor;
        var before = Character(state, B);
        Assert.True(CombatEngine.Validate(state, Aid(helperRoll)).IsSuccess);
        Assert.Equal(cursor, Encounter(state).RandomCursor);
        state = Do(state, Aid(helperRoll));
        Assert.False(Encounter(state).Turn!.MainAvailable);
        Assert.Equal(helperRoll, CombatValidation.Participant(Encounter(state), B).AwakeningAssist);
        Assert.Equal(cursor + 1, Encounter(state).RandomCursor);
        Assert.Equal(helperRoll, Assert.Single(Encounter(state).Events!, e => e.Kind == "awakening_assist").Natural);
        state = Do(state, new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: []));
        state = Do(state, new(CombatAction.EndTurn, ActorId: B, PhysicalRolls: [new(20, 3)]));
        var evt = Assert.Single(Encounter(state).Events!, e => e.Kind == "awakening");
        Assert.Equal(3 + CombatMath.Mod(before, AttributeKind.Will) + helperRoll, evt.AttackTotal);
        Assert.Equal(success, evt.Hit);
        Assert.Null(CombatValidation.Participant(Encounter(state), B).AwakeningAssist);
        Assert.Equal(before.CurrentHp, Character(state, B).CurrentHp);
        Assert.Equal(before.CurrentEnergy, Character(state, B).CurrentEnergy);
        Assert.Null(CombatValidation.Participant(Encounter(state), B).HelpedBy);
    }

    [Fact]
    public void CombatAssistDoesNotStackEvenOnExtraTurnAndFailureConsumesAid()
    {
        var state = Do(TargetAsleep(Setup()), Aid(1));
        Assert.False(CombatEngine.Validate(state, Aid(20)).IsSuccess);
        state = Do(state, new(CombatAction.ExtraTurn, TargetId: A));
        state = Do(state, new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: []));
        state = Do(state, Aid(20));
        Assert.Equal(1, CombatValidation.Participant(Encounter(state), B).AwakeningAssist);
        state = Do(state, new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: []));
        state = Do(state, new(CombatAction.EndTurn, ActorId: B, PhysicalRolls: [new(20, 13)]));
        Assert.False(Assert.Single(Encounter(state).Events!, e => e.Kind == "awakening").Hit);
        Assert.Null(CombatValidation.Participant(Encounter(state), B).AwakeningAssist);
    }

    [Fact]
    public void CombatAssistRejectsRemoteSelfAndIncapacitatedHelpers()
    {
        var state = TargetAsleep(Setup(pb: Profile(B, x: 3)));
        Assert.Equal("combat_target_out_of_range", CombatEngine.Validate(state, Aid(20)).Error);
        state = TargetAsleep(Setup());
        Assert.Equal("invalid_combat_target", CombatEngine.Validate(state, Aid(20) with { TargetId = A }).Error);
        state = Unconscious(state);
        Assert.False(CombatEngine.Validate(state, Aid(20)).IsSuccess);
    }

    [Fact]
    public void CombatAssistCannotProbeHiddenConditionOrCarryAidToAnotherEpisode()
    {
        var player = Guid.NewGuid();
        var state = Setup() with { Members = [new(player, CampaignRole.Player)], Access = [new(A, player, true)] };
        var awake = Do(state, Aid(15));
        var asleep = Do(TargetAsleep(state, false), Aid(15));
        Assert.Null(CombatValidation.Participant(Encounter(awake), B).AwakeningAssist);
        Assert.Equal(15, CombatValidation.Participant(Encounter(asleep), B).AwakeningAssist);
        Assert.Equal(CombatProjection.Project(awake, player).Single().Events,
            CombatProjection.Project(asleep, player).Single().Events);
        Assert.Null(CombatProjection.Project(asleep, player).Single().Private);
        asleep = Do(asleep, new(CombatAction.RemoveCondition, TargetId: B, ConditionId: "sleep"));
        Assert.Null(CombatValidation.Participant(Encounter(asleep), B).AwakeningAssist);
        asleep = TargetAsleep(asleep);
        Assert.Null(CombatValidation.Participant(Encounter(asleep), B).AwakeningAssist);
    }

    [Fact]
    public void CombatAssistDoesNotAffectSurvival()
    {
        var state = TargetAsleep(Setup());
        var sheet = Character(state, B);
        state = state with
        {
            Characters = state.Characters.Select(c => c.Id == B ? c with
            {
                Sheet = sheet with
                {
                    CurrentHp = 0,
                    Resources = sheet.Resources! with { Health = sheet.Resources!.Health! with { Life = LifeState.Dying } }
                }
            } : c).ToList()
        };
        state = Do(state, Aid(20));
        Assert.Null(CombatValidation.Participant(Encounter(state), B).AwakeningAssist);
        state = Do(state, new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: []));
        state = Do(state, new(CombatAction.EndTurn, ActorId: B, PhysicalRolls: [new(20, 2)]));
        Assert.Single(Encounter(state).Events!, e => e.Kind == "death_save");
        Assert.DoesNotContain(Encounter(state).Events!, e => e.Kind == "awakening");
    }
}
