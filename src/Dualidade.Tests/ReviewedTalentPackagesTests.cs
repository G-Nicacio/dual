using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class ReviewedTalentPackagesTests
{
    private static readonly Guid Master = Guid.NewGuid();

    private static CampaignState Installed()
    {
        var state = CandidateTalentEligibilityTests.Campaign() with
        {
            Members = [new(Master, CampaignRole.GameMaster)],
            TalentCatalog = [],
            TalentRevisionHistory = [],
            TalentExecutorAuthorizations = []
        };
        var installed = ReviewedStarterTalents.Install(state, Master, "extended fixture");
        Assert.True(installed.IsSuccess, installed.Error);
        return installed.Value!;
    }

    [Fact]
    public void ExpandedPackagesAreClosedExactDiverseAndDeterministic()
    {
        var state = Installed();
        var masteries = CandidateTalentEligibilityTests.Masteries();
        var resolved = CandidateTalentAuthority.Resolve(state, masteries, ReviewedStarterTalents.Policies(state));
        Assert.True(resolved.IsSuccess, resolved.Error);
        var context = resolved.Value!;
        var report = CandidateTalentEligibility.Inspect(masteries, new(), context).Value!;
        Assert.Equal(24, report.Talents.Count(t => t.Eligible));
        var seed = new GenerationSeed(42, GenerationSeed.CurrentAlgorithmVersion, SheetRules.GenerationSeedVersion,
            ReviewedStarterTalents.ExtendedContextVersion, "fixture");
        var packages = new HashSet<string>(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (ulong slot = 0; slot < 128; slot++)
        {
            var recipe = ReviewedStarterTalents.ChooseRecipe(masteries, context, seed, slot);
            Assert.True(recipe.IsSuccess, recipe.Error);
            var ids = recipe.Value!.Preferences!.Keys.Order(StringComparer.Ordinal).ToArray();
            Assert.Equal(4, ids.Length);
            var replay = ReviewedStarterTalents.ChooseRecipe(masteries, context, seed, slot);
            Assert.Equal(ids, replay.Value!.Preferences!.Keys.Order(StringComparer.Ordinal).ToArray());
            foreach (var definition in state.TalentCatalog!.Where(d => ids.Contains(d.Id)))
                Assert.All(definition.Prerequisites, required => Assert.Contains(required, ids));
            var actual = CandidateTalentGeneration.Build(masteries, recipe.Value!, context);
            Assert.Equal(FiniteSearchStatus.ValidDomain, actual.Status);
            Assert.Equal(4, actual.Build!.Talents.Sum(t => t.Acquisition.Cost));
            packages.Add(string.Join("/", ids));
            seen.UnionWith(ids);
        }
        Assert.True(packages.Count > 1);
        Assert.Contains(state.TalentCatalog!, d => d.Version == ReviewedStarterTalents.ExtendedContextVersion && seen.Contains(d.Id));
    }

    [Fact]
    public void NewContextualBonusesRequireTheirExplicitScopeAndDoNotGrantTests()
    {
        var state = Installed();
        var ids = new[] { "DF01", "DF03", "DF16", "MB16", "CJ15", "CJ16", "MT06", "MT07", "MT08", "MT09" };
        var sheet = SheetRules.Create() with
        {
            Talents = state.TalentCatalog!.Where(d => ids.Contains(d.Id))
                .Select(d => new TalentAcquisition(d.Id, d.Version, d.Cost)).ToArray()
        };
        Assert.Equal(0m, CombatMath.Skill(sheet, "reflexes", state));
        Assert.Equal(3m, CombatMath.Skill(sheet, "reflexes", state, ReviewedCheckContext.AreaAttackReflex));
        Assert.Equal(0m, CombatMath.Skill(sheet, "athletics", state, ReviewedCheckContext.AreaAttackReflex));
        Assert.Equal(3m, CombatMath.Skill(sheet, "investigation", state, ReviewedCheckContext.RitualRecords));
        Assert.Equal(0m, CombatMath.Skill(sheet, "investigation", state));
        Assert.Equal(3, ReviewedStarterTalents.ContextBonus(state, sheet, ReviewedCheckContext.PhysicalCondition, null));
        Assert.Equal(3, ReviewedStarterTalents.ContextBonus(state, sheet, ReviewedCheckContext.FallOrForcedMovement, null));
        Assert.Equal(2, ReviewedStarterTalents.ContextBonus(state, sheet, ReviewedCheckContext.MentalCondition, null));
        Assert.Equal(5, ReviewedStarterTalents.ContextBonus(state, sheet, ReviewedCheckContext.SupernaturalFear, null));
        Assert.Equal(3, ReviewedStarterTalents.ContextBonus(state, sheet, ReviewedCheckContext.MentalManipulation, null));
        Assert.Equal(5, ReviewedStarterTalents.ContextBonus(state, sheet, ReviewedCheckContext.MentalConditionRecovery, null));
        var revoked = TalentExecutorRules.SetAuthorization(state, new("MT07", ReviewedStarterTalents.ExtendedContextVersion), Master, "fixture", false).Value!;
        Assert.Equal(2, ReviewedStarterTalents.ContextBonus(revoked, sheet, ReviewedCheckContext.SupernaturalFear, null));
        Assert.Equal(5, ReviewedStarterTalents.ContextBonus(revoked, sheet, ReviewedCheckContext.MentalConditionRecovery, null));
        var stripped = sheet with { Talents = sheet.Talents.Where(t => t.DefinitionId != "MT06").ToArray() };
        Assert.Equal(0, ReviewedStarterTalents.ContextBonus(state, stripped, ReviewedCheckContext.SupernaturalFear, null));
        Assert.Equal(0, ReviewedStarterTalents.ContextBonus(state, stripped, ReviewedCheckContext.MentalConditionRecovery, null));
    }
}
