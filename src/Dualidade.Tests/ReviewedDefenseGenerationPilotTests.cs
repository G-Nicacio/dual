using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class ReviewedDefenseGenerationPilotTests
{
    private static readonly Guid Master = Guid.NewGuid();

    private static CampaignState Installed(bool authorize = true)
    {
        var state = CandidateTalentEligibilityTests.Campaign() with
        {
            Members = [new(Master, CampaignRole.GameMaster)],
            Assets = new(Souls: [new("soul", "Alma")], Techniques: [new("tech", "Técnica", "Fixture", "", "")],
                Ownership: [new("tech", "soul")], Relics: [new("relic", "Relíquia", "soul", "", "", "", "Forma original", 20, 100)]),
            TalentExecutorAuthorizations = []
        };
        var installed = ReviewedStarterTalents.Install(state, Master, "defense pilot fixture");
        Assert.True(installed.IsSuccess, installed.Error);
        state = installed.Value!;
        var incoming = state.TalentCatalog!.Concat(ReviewedDefenseGenerationPilot.Definitions()).ToArray();
        var imported = SheetCatalog.PrepareImport(state, incoming);
        Assert.True(imported.IsSuccess, imported.Error);
        state = state with { TalentCatalog = incoming, TalentRevisionHistory = SheetCatalog.HistoryAfterImport(state, incoming) };
        if (authorize)
            foreach (var definition in ReviewedDefenseGenerationPilot.Definitions())
            {
                var authorized = TalentExecutorRules.SetAuthorization(state, new(definition.Id, definition.Version), Master, "fixture", true);
                Assert.True(authorized.IsSuccess, authorized.Error);
                state = authorized.Value!;
            }
        return state;
    }

    private static (CandidateMasteries Masteries, InitialAvatarPlan Plan) Avatar(CampaignState state, int level)
    {
        var seed = CandidateAttributeGenerationTests.Seed();
        var built = InitialAvatarRules.BuildAttributes(state.Assets,
            new("quick-0", RacialOrigin.Human, CharacterClass.Supernatural, level, "Humano", Exceptions: CandidateIdentityException.Avatar),
            new(0, "Nascimento", "Aquisição autoral atestada"), Guid.NewGuid(), new(1, FixedEnergyStock: 1000), seed, "recipe",
            IdentitySelection.AuthorAssigned, new(0, "relic", "Forma", true, "Consentimento QA"));
        Assert.True(built.IsSuccess, built.Error);
        var value = built.Value!;
        var skills = CandidateSkillGeneration.Build(value.Attributes, new(), seed, "recipe", 0);
        Assert.True(skills.IsSuccess, skills.Error);
        var groups = SheetCatalog.Masteries.Where(m => m.Conventional).Select(m => new VerifiedMasteryGroup(m, m.Source, true, true)).ToArray();
        var mastery = CandidateMasteryGeneration.Build(skills.Value!, new(), new("quick-0", groups), seed, "recipe", 0);
        Assert.True(mastery.IsSuccess, mastery.Error);
        return (mastery.Value!, new(value.Choice, value.ProspectiveAcquisition, value.RelicPlan));
    }

    private static VerifiedTalentContext Resolve(CampaignState state, CandidateMasteries mastery, InitialAvatarPlan? plan = null)
    {
        var result = CandidateTalentAuthority.Resolve(state, mastery, ReviewedDefenseGenerationPilot.Policies(state), prospectiveAvatar: plan);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    [Fact]
    public void OrdinaryHumanPilotHasTwentySevenEligibleWithoutChangingStarterPolicy()
    {
        var state = Installed();
        var mastery = CandidateTalentEligibilityTests.Masteries();
        var legacy = CandidateTalentAuthority.Resolve(state, mastery, ReviewedStarterTalents.Policies(state)).Value!;
        var pilot = Resolve(state, mastery);
        Assert.Equal(24, ReviewedStarterTalents.Policies(state).Length);
        Assert.Equal(27, ReviewedDefenseGenerationPilot.Policies(state).Length);
        Assert.Equal(24, CandidateTalentEligibility.Inspect(mastery, new(), legacy).Value!.Talents.Count(t => t.Eligible));
        Assert.Equal(27, CandidateTalentEligibility.Inspect(mastery, new(), pilot).Value!.Talents.Count(t => t.Eligible));
        var seed = CandidateAttributeGenerationTests.Seed();
        var previous = ReviewedStarterTalents.ChooseRecipe(mastery, legacy, seed, 0).Value!;
        var current = ReviewedStarterTalents.ChooseRecipe(mastery, pilot, seed, 0).Value!;
        Assert.Equal(previous.Preferences!.Keys.ToArray(), current.Preferences!.Keys.ToArray());
        Assert.Equal(24, ReviewedStarterTalents.Definitions().Length);
    }

    [Fact]
    public void RealSupernaturalAvatarSixUsesClosedExactWidePackagesWithReplay()
    {
        var state = Installed();
        var (mastery, plan) = Avatar(state, 6);
        var context = Resolve(state, mastery, plan);
        var report = CandidateTalentEligibility.Inspect(mastery, new(), context).Value!;
        Assert.Equal(27, report.Talents.Count(t => t.Eligible));
        Assert.All(ReviewedDefenseGenerationPilot.Definitions(), definition =>
            Assert.Contains(report.Talents, t => t.Pin.Id == definition.Id && t.Eligible));
        var seed = CandidateAttributeGenerationTests.Seed();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (ulong slot = 0; slot < 32; slot++)
        {
            var recipe = ReviewedDefenseGenerationPilot.ChooseRecipe(mastery, context, seed, slot);
            Assert.True(recipe.IsSuccess, recipe.Error);
            var ids = recipe.Value!.Preferences!.Keys.ToArray();
            Assert.Equal(24, ids.Length);
            Assert.Equal(ids, ReviewedDefenseGenerationPilot.ChooseRecipe(mastery, context, seed, slot).Value!.Preferences!.Keys.ToArray());
            foreach (var definition in state.TalentCatalog!.Where(d => ids.Contains(d.Id)))
                Assert.All(definition.Prerequisites, required => Assert.Contains(required, ids));
            var actual = CandidateTalentGeneration.Build(mastery, recipe.Value!, context);
            Assert.Equal(FiniteSearchStatus.ValidDomain, actual.Status);
            var talents = Assert.IsType<CandidateTalentBuild>(actual.Build);
            Assert.Equal(24, talents.Talents.Sum(t => t.Acquisition.Cost));
            Assert.Equal(mastery.Skills.Attributes.Identity, talents.Attributes.Identity);
            var foundation = CandidateFoundation.Bind(mastery, talents);
            Assert.True(foundation.IsSuccess, foundation.Error);
            seen.UnionWith(ids);
        }
        Assert.All(ReviewedDefenseGenerationPilot.Definitions(), d => Assert.Contains(d.Id, seen));
        Assert.Null(state.Assets!.Bonds);
    }

    [Theory]
    [InlineData("DF06", "DF08")]
    [InlineData("DF11", "DF13")]
    [InlineData("DF16", "DF18")]
    [InlineData("DF08", "DF08")]
    [InlineData("DF13", "DF13")]
    [InlineData("DF18", "DF18")]
    public void RevokedRootOrExecutorRemovesRealEligibility(string revokedId, string excludedId)
    {
        var state = Installed();
        var definition = state.TalentCatalog!.Single(d => d.Id == revokedId);
        var revoked = TalentExecutorRules.SetAuthorization(state, new(definition.Id, definition.Version), Master, "fixture", false);
        Assert.True(revoked.IsSuccess, revoked.Error);
        var mastery = CandidateTalentEligibilityTests.Masteries();
        var context = Resolve(revoked.Value!, mastery);
        var report = CandidateTalentEligibility.Inspect(mastery, new(), context).Value!;
        Assert.False(report.Talents.Single(t => t.Pin.Id == excludedId).Eligible);
        var recipe = ReviewedDefenseGenerationPilot.ChooseRecipe(mastery, context, CandidateAttributeGenerationTests.Seed(), 0);
        Assert.True(recipe.IsSuccess, recipe.Error);
        Assert.DoesNotContain(excludedId, recipe.Value!.Preferences!.Keys);
    }

    [Fact]
    public void ImportAloneAndLegacyAuthorizationCannotEnablePilotNodes()
    {
        var state = Installed(authorize: false);
        var mastery = CandidateTalentEligibilityTests.Masteries();
        var report = CandidateTalentEligibility.Inspect(mastery, new(), Resolve(state, mastery)).Value!;
        Assert.Equal(24, report.Talents.Count(t => t.Eligible));
        Assert.Empty(ReviewedDefenseGenerationPilot.Policies(state with { TalentExecutorAuthorizations = null }));
        Assert.All(ReviewedDefenseGenerationPilot.Definitions(), d => Assert.False(report.Talents.Single(t => t.Pin.Id == d.Id).Eligible));
    }

    [Fact]
    public void AvatarPlanAndLevelRemainMandatoryEvenWithExpandedCatalog()
    {
        var state = Installed();
        var (mastery, _) = Avatar(state, 6);
        var context = Resolve(state, mastery);
        Assert.DoesNotContain(CandidateTalentEligibility.Inspect(mastery, new(), context).Value!.Talents, t => t.Eligible);
        Assert.Equal("starter_talent_budget_unavailable", ReviewedDefenseGenerationPilot.ChooseRecipe(mastery, context, CandidateAttributeGenerationTests.Seed(), 0).Error);
        var (higher, plan) = Avatar(state, 7);
        var higherContext = Resolve(state, higher, plan);
        Assert.DoesNotContain(CandidateTalentEligibility.Inspect(higher, new(), higherContext).Value!.Talents, t => t.Eligible);
        Assert.Equal("defense_pilot_context_unavailable", ReviewedDefenseGenerationPilot.ChooseRecipe(higher, higherContext, CandidateAttributeGenerationTests.Seed(), 0).Error);
    }
}
