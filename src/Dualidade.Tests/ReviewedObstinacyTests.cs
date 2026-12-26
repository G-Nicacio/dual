using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class ReviewedObstinacyTests
{
    private static CampaignState WithObstinacy(CampaignState state, Guid owner, string condition = "valid")
    {
        var root = ReviewedStarterTalents.Definitions().Single(d => d.Id == "DF16");
        var obstinacy = ReviewedObstinacy.Definition();
        state = state with { TalentCatalog = [root, obstinacy], TalentExecutorAuthorizations = [], TalentRevisionHistory = [] };
        foreach (var definition in state.TalentCatalog!)
        {
            var authorized = TalentExecutorRules.SetAuthorization(state, new(definition.Id, definition.Version), A, "fixture", true);
            Assert.True(authorized.IsSuccess, authorized.Error);
            state = authorized.Value!;
        }
        if (condition is "revoked-root" or "revoked-obstinacy")
        {
            var definition = condition == "revoked-root" ? root : obstinacy;
            var revoked = TalentExecutorRules.SetAuthorization(state, new(definition.Id, definition.Version), A, "fixture", false);
            Assert.True(revoked.IsSuccess, revoked.Error);
            state = revoked.Value!;
        }
        if (condition == "legacy") state = state with { TalentExecutorAuthorizations = null };
        var acquisitions = new[] { root, obstinacy }.Where(d => !(d.Id == root.Id && condition == "missing-root")
            && !(d.Id == obstinacy.Id && condition == "missing-obstinacy"))
            .Select(d => new TalentAcquisition(d.Id, d.Id == obstinacy.Id && condition == "wrong-version" ? "wrong" : d.Version, d.Cost)).ToArray();
        return state with
        {
            Characters = state.Characters.Select(c => c.Id == owner ? c with { Sheet = c.Sheet! with { Talents = acquisitions } } : c).ToList()
        };
    }

    private static CampaignState Downed(string condition, int failures)
    {
        var state = WithObstinacy(SurvivalRulesTests.Survivors(Setup()), A, condition);
        var down = HealthRules.Damage(Character(state, A), new(HealthAction.Damage, 1000, Origin: "fixture"), "down", 0).Value!;
        down = down with { Resources = down.Resources! with { Health = down.Resources!.Health! with { DeathFailures = failures } } };
        return state with { Characters = state.Characters.Select(c => c.Id == A ? c with { Sheet = down } : c).ToList() };
    }

    [Theory]
    [InlineData(2, 2, 3, LifeState.Dying, LifeState.Dead)]
    [InlineData(2, 1, 4, LifeState.Dead, LifeState.Dead)]
    public void ObstinacyChangesOnlyTheFailureLimit(int before, int natural, int failures, LifeState enabledLife, LifeState baselineLife)
    {
        var enabled = Do(Downed("valid", before), new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: [new(20, natural)]));
        var baseline = Do(Downed("missing-obstinacy", before), new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: [new(20, natural)]));
        var actual = Character(enabled, A).Resources!.Health!;
        var old = Character(baseline, A).Resources!.Health!;
        Assert.Equal(failures, actual.DeathFailures);
        Assert.Equal(failures, old.DeathFailures);
        Assert.Equal(enabledLife, actual.Life);
        Assert.Equal(baselineLife, old.Life);
        Assert.Equal(0m, Character(enabled, A).CurrentHp);
    }

    [Fact]
    public void AlreadyAtBaseLimitCanRollButFourthFailureStillKills()
    {
        var initial = Downed("valid", 3);
        var enabled = Do(initial, new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: [new(20, 2)]));
        Assert.Equal(LifeState.Dead, Character(enabled, A).Resources!.Health!.Life);
        Assert.Equal(4, Character(enabled, A).Resources!.Health!.DeathFailures);
        Assert.Single(Encounter(enabled).Events!, e => e.Kind == "death_save");
        var baseline = Do(Downed("missing-obstinacy", 3), new(CombatAction.EndTurn, ActorId: A));
        Assert.Equal(LifeState.Dead, Character(baseline, A).Resources!.Health!.Life);
        Assert.DoesNotContain(Encounter(baseline).Events!, e => e.Kind == "death_save");
    }

    [Theory]
    [InlineData(false, 3, LifeState.Dying)]
    [InlineData(true, 4, LifeState.Dead)]
    public void ResolvedDamageUsesTheSameLimitWithoutChangingFailureCount(bool critical, int failures, LifeState enabledLife)
    {
        var state = Downed("valid", 2);
        var sheet = Character(state, A);
        var damage = new DamageResolution(1, 1, 0, 1, 0, 1, [new(DamageType.Physical, 1)]);
        var actual = CombatImpactRules.ApplyResolved(sheet, damage, "impact", 0, critical, campaign: state);
        var baseline = CombatImpactRules.ApplyResolved(sheet, damage, "impact", 0, critical);
        Assert.True(actual.IsSuccess, actual.Error);
        Assert.True(baseline.IsSuccess, baseline.Error);
        Assert.Equal(failures, actual.Value!.Sheet.Resources!.Health!.DeathFailures);
        Assert.Equal(failures, baseline.Value!.Sheet.Resources!.Health!.DeathFailures);
        Assert.Equal(enabledLife, actual.Value!.Sheet.Resources!.Health!.Life);
        Assert.Equal(LifeState.Dead, baseline.Value!.Sheet.Resources!.Health!.Life);
        Assert.Equal(baseline.Value!.Applied, actual.Value!.Applied);
        Assert.Equal(baseline.Value!.Overkill, actual.Value!.Overkill);
        Assert.Equal(2, sheet.Resources!.Health!.DeathFailures);
    }

    [Fact]
    public void CombatImpactAdapterCarriesCampaignAuthority()
    {
        var state = Downed("valid", 2);
        var session = new CombatSession(state, Encounter(state), Guid.NewGuid(), null);
        var damage = new DamageResolution(1, 1, 0, 1, 0, 1, [new(DamageType.Physical, 1)]);
        CombatAttackResolution.ApplyDamage(session, A, damage, "impact");
        Assert.Equal(LifeState.Dying, session.Sheet(A).Resources!.Health!.Life);
        Assert.Equal(3, session.Sheet(A).Resources!.Health!.DeathFailures);
        CombatAttackResolution.ApplyDamage(session, A, damage, "next-impact");
        Assert.Equal(LifeState.Dead, session.Sheet(A).Resources!.Health!.Life);
        Assert.Equal(4, session.Sheet(A).Resources!.Health!.DeathFailures);
    }

    [Fact]
    public void VitalRegenerationWindowAndPhysicalSaveShareTheExtendedLimit()
    {
        CampaignState AtLimit(string condition)
        {
            var state = WithObstinacy(SurvivalRulesTests.Survivors(RegenerationTests.Ready(hp: 0)), A, condition);
            var sheet = Character(state, A);
            var failures = (int)CombatTurns.DeathFailureLimit(sheet);
            sheet = sheet with { Resources = sheet.Resources! with { Health = sheet.Resources!.Health! with { DeathFailures = failures } } };
            return state with { Characters = state.Characters.Select(c => c.Id == A ? c with { Sheet = sheet } : c).ToList() };
        }
        var baseline = Do(AtLimit("missing-obstinacy"), new(CombatAction.EndTurn, ActorId: A));
        Assert.Null(Encounter(baseline).RegenerationWindow);
        Assert.Equal(LifeState.Dead, Character(baseline, A).Resources!.Health!.Life);
        var initial = AtLimit("valid");
        var energy = Character(initial, A).CurrentEnergy;
        var enabled = Do(initial, new(CombatAction.EndTurn, ActorId: A));
        var window = Assert.IsType<RegenerationWindow>(Encounter(enabled).RegenerationWindow);
        Assert.Equal(RegenerationMode.Vital, window.Mode);
        Assert.DoesNotContain(Encounter(enabled).Events!, e => e.Kind == "death_save");
        enabled = Do(enabled, new(CombatAction.ResolveRegeneration, ActorId: A, RegenerationWindowId: window.Id,
            RegenerationAccepted: false, PhysicalRolls: [new(20, 2)]));
        Assert.Null(Encounter(enabled).RegenerationWindow);
        Assert.Single(Encounter(enabled).Events!, e => e.Kind == "death_save");
        Assert.Equal(LifeState.Dead, Character(enabled, A).Resources!.Health!.Life);
        Assert.Equal(energy, Character(enabled, A).CurrentEnergy);
    }

    [Theory]
    [InlineData("missing-root")]
    [InlineData("missing-obstinacy")]
    [InlineData("revoked-root")]
    [InlineData("revoked-obstinacy")]
    [InlineData("wrong-version")]
    [InlineData("legacy")]
    public void ObstinacyRequiresBothExactAcquisitionsAndAuthorizations(string condition)
    {
        var state = Downed(condition, 2);
        var sheet = Character(state, A);
        Assert.Equal(3m, CombatTurns.DeathFailureLimit(sheet, state));
        var result = Do(state, new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: [new(20, 2)]));
        Assert.Equal(LifeState.Dead, Character(result, A).Resources!.Health!.Life);
    }

    [Fact]
    public void ObstinacyAddsOneToExistingWillLimitAndRemainsExperimental()
    {
        var state = WithObstinacy(Setup(), A);
        var sheet = Character(state, A);
        sheet = sheet with { Attributes = sheet.Attributes.Select(a => a.Kind == AttributeKind.Will ? a with { NaturalValue = 80 } : a).ToArray() };
        Assert.Equal(CombatTurns.DeathFailureLimit(sheet) + 1, CombatTurns.DeathFailureLimit(sheet, state));
        var definition = ReviewedObstinacy.Definition();
        Assert.True(SheetCatalog.ValidateStandaloneTalent(definition).IsSuccess);
        Assert.False(SheetCatalog.ValidateStandaloneTalent(definition with { Effects = [new(TalentEffectKind.ReviewedObstinacy, definition.Description, 2)] }).IsSuccess);
        Assert.DoesNotContain(ReviewedStarterTalents.Definitions(), d => d.Id == "DF18");
        Assert.DoesNotContain(ReviewedStarterTalents.Policies(state), p => p.Definition.Id == "DF18");
    }
}
