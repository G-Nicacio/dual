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
}
