using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class ReviewedRiposteTests
{
    private static CampaignState WithRiposte(CampaignState state, Guid owner, string condition = "valid")
    {
        var root = ReviewedStarterTalents.Definitions().Single(d => d.Id == "DF11");
        var riposte = ReviewedRiposte.Definition();
        state = state with { TalentCatalog = [root, riposte], TalentExecutorAuthorizations = [], TalentRevisionHistory = [] };
        foreach (var definition in state.TalentCatalog!)
        {
            var authorized = TalentExecutorRules.SetAuthorization(state, new(definition.Id, definition.Version), A, "fixture", true);
            Assert.True(authorized.IsSuccess, authorized.Error);
            state = authorized.Value!;
        }
        if (condition is "revoked-root" or "revoked-riposte")
        {
            var definition = condition == "revoked-root" ? root : riposte;
            var revoked = TalentExecutorRules.SetAuthorization(state, new(definition.Id, definition.Version), A, "fixture", false);
            Assert.True(revoked.IsSuccess, revoked.Error);
            state = revoked.Value!;
        }
        if (condition == "legacy") state = state with { TalentExecutorAuthorizations = null };
        var acquisitions = new[] { root, riposte }.Where(d => !(d.Id == root.Id && condition == "missing-root")
            && !(d.Id == riposte.Id && condition == "missing-riposte"))
            .Select(d => new TalentAcquisition(d.Id, d.Id == riposte.Id && condition == "wrong-version" ? "wrong" : d.Version, d.Cost)).ToArray();
        return state with
        {
            Characters = state.Characters.Select(c => c.Id == owner ? c with { Sheet = c.Sheet! with { Talents = acquisitions } } : c).ToList()
        };
    }

    private static CampaignState Counter(string condition, int natural = 9)
    {
        var state = WithRiposte(Setup(pb: Profile(B, Attack(damage: 1), x: 1) with { CounterAttackId = "hit" }), B, condition);
        state = Do(state, new(CombatAction.AddCondition, TargetId: B, Condition: new("stance", "stance", "fixture", Remaining: 2)));
        state = Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        return Do(state, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Parry, PhysicalRolls: [new(20, 2), new(20, natural)]));
    }

    [Fact]
    public void RiposteAddsExactlyThreeAndCanTurnCounterMissIntoHit()
    {
        var baseline = Counter("missing-riposte");
        var enabled = Counter("valid");
        var old = Encounter(baseline).Events!.Single(e => e.Kind == "counter_attack");
        var result = Encounter(enabled).Events!.Single(e => e.Kind == "counter_attack");
        Assert.Equal(old.Natural, result.Natural);
        Assert.Equal(old.AttackTotal!.Value + 3, result.AttackTotal!.Value);
        Assert.False(old.Hit);
        Assert.True(result.Hit);
        Assert.False(result.Critical);
        Assert.Equal(1m, result.Damage!.Final);
        Assert.Equal(Character(baseline, A).CurrentHp!.Value - 1, Character(enabled, A).CurrentHp!.Value);
        Assert.Equal(1, Encounter(enabled).Participants.Single(p => p.Profile.CharacterId == B).ReactionsUsed);
        Assert.Equal(0, Encounter(enabled).Participants.Single(p => p.Profile.CharacterId == A).ReactionsUsed);
        Assert.Null(Encounter(enabled).Pending);
    }

    [Theory]
    [InlineData("missing-root")]
    [InlineData("missing-riposte")]
    [InlineData("revoked-root")]
    [InlineData("revoked-riposte")]
    [InlineData("wrong-version")]
    [InlineData("legacy")]
    public void RiposteRequiresExactAcquisitionsAndBothAuthorizations(string condition)
    {
        var baseline = Counter("missing-riposte");
        var rejected = Counter(condition);
        var expected = Encounter(baseline).Events!.Single(e => e.Kind == "counter_attack");
        var actual = Encounter(rejected).Events!.Single(e => e.Kind == "counter_attack");
        Assert.Equal(expected.AttackTotal, actual.AttackTotal);
        Assert.False(actual.Hit);
        Assert.Equal(Character(baseline, A).CurrentHp, Character(rejected, A).CurrentHp);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RiposteDoesNotAffectOrdinaryOrOpportunityAttacks(bool opportunity)
    {
        CampaignState AttackWith(string condition)
        {
            var state = WithRiposte(Setup(), opportunity ? B : A, condition);
            if (opportunity)
            {
                state = Do(state, new(CombatAction.Move, ActorId: A, Destination: new(5)));
                return Do(state, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Opportunity, AttackId: "hit", PhysicalRolls: [new(20, 9)]));
            }
            state = Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
            return Do(state, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.None, PhysicalRolls: [new(20, 9)]));
        }
        var kind = opportunity ? "opportunity_attack" : "attack";
        var baseline = Encounter(AttackWith("missing-riposte")).Events!.Single(e => e.Kind == kind);
        var actual = Encounter(AttackWith("valid")).Events!.Single(e => e.Kind == kind);
        Assert.Equal(baseline.AttackTotal, actual.AttackTotal);
        Assert.Equal(baseline.Hit, actual.Hit);
    }

    [Fact]
    public void RiposteDoesNotOverrideNaturalOne()
    {
        var result = Encounter(Counter("valid", 1)).Events!.Single(e => e.Kind == "counter_attack");
        Assert.Equal(1, result.Natural);
        Assert.False(result.Hit);
        Assert.False(result.Critical);
    }

    [Fact]
    public void RiposteExactDefinitionIsNotPromotedToAutomaticGeneration()
    {
        var state = WithRiposte(Setup(), B);
        var definition = ReviewedRiposte.Definition();
        Assert.True(SheetCatalog.ValidateStandaloneTalent(definition).IsSuccess);
        Assert.False(SheetCatalog.ValidateStandaloneTalent(definition with { Effects = [new(TalentEffectKind.ReviewedRiposte, definition.Description, 4)] }).IsSuccess);
        Assert.DoesNotContain(ReviewedStarterTalents.Definitions(), d => d.Id == "DF13");
        Assert.DoesNotContain(ReviewedStarterTalents.Policies(state), p => p.Definition.Id == "DF13");
    }
}
