using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class ReviewedStudyGenerationPilotTests
{
    private static readonly Guid Master = Guid.NewGuid();

    private static TalentDefinition[] Definitions() =>
        [.. ReviewedDefenseGenerationPilot.Definitions(), .. ReviewedStudyGenerationPilot.Definitions(), ReviewedItinerant.Definition()];

    private static CampaignState Installed(bool authorize = true)
    {
        var state = CandidateTalentEligibilityTests.Campaign() with
        {
            Members = [new(Master, CampaignRole.GameMaster)],
            Assets = new(Souls: [new("soul", "Alma")], Techniques: [new("tech", "Técnica", "Fixture", "", "")],
                Ownership: [new("tech", "soul")], Relics: [new("relic", "Relíquia", "soul", "", "", "", "Forma original", 20, 100)]),
            TalentExecutorAuthorizations = []
        };
        var installed = ReviewedStarterTalents.Install(state, Master, "study pilot fixture");
        Assert.True(installed.IsSuccess, installed.Error);
        state = installed.Value!;
        var incoming = state.TalentCatalog!.Concat(Definitions()).ToArray();
        var imported = SheetCatalog.PrepareImport(state, incoming);
        Assert.True(imported.IsSuccess, imported.Error);
        state = state with { TalentCatalog = incoming, TalentRevisionHistory = SheetCatalog.HistoryAfterImport(state, incoming) };
        if (authorize)
            foreach (var definition in Definitions())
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
        var result = CandidateTalentAuthority.Resolve(state, mastery, ReviewedStudyGenerationPilot.Policies(state), prospectiveAvatar: plan);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    [Fact]
    public void StudyPoliciesAddFiveWithoutChangingLegacyOrEnablingRecitation()
    {
        var state = Installed();
        var mastery = CandidateTalentEligibilityTests.Masteries();
        var report = CandidateTalentEligibility.Inspect(mastery, new(), Resolve(state, mastery)).Value!;
        Assert.Equal(24, ReviewedStarterTalents.Policies(state).Length);
        Assert.Equal(27, ReviewedDefenseGenerationPilot.Policies(state).Length);
        Assert.Equal(32, ReviewedStudyGenerationPilot.Policies(state).Length);
        Assert.Equal(32, report.Talents.Count(t => t.Eligible));
        Assert.False(report.Talents.Single(t => t.Pin.Id == "CJ05").Eligible);
        Assert.Equal(24, CandidateTalentEligibility.Inspect(mastery, new(),
            CandidateTalentAuthority.Resolve(state, mastery, ReviewedStarterTalents.Policies(state)).Value!).Value!.Talents.Count(t => t.Eligible));
    }

    [Fact]
    public void SupernaturalAvatarSixSamplesClosedPackagesWithoutLearningVox()
    {
        var state = Installed();
        var (mastery, plan) = Avatar(state, 6);
        var context = Resolve(state, mastery, plan);
        var report = CandidateTalentEligibility.Inspect(mastery, new(), context).Value!;
        Assert.Equal(32, report.Talents.Count(t => t.Eligible));
        var seed = CandidateAttributeGenerationTests.Seed();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (ulong slot = 0; slot < 32; slot++)
        {
            var recipe = ReviewedStudyGenerationPilot.ChooseRecipe(mastery, context, seed, slot);
            Assert.True(recipe.IsSuccess, recipe.Error);
            var ids = recipe.Value!.Preferences!.Keys.ToArray();
            Assert.Equal(24, ids.Length);
            Assert.Equal(ids, ReviewedStudyGenerationPilot.ChooseRecipe(mastery, context, seed, slot).Value!.Preferences!.Keys.ToArray());
            Assert.DoesNotContain("CJ05", ids);
            foreach (var definition in state.TalentCatalog!.Where(d => ids.Contains(d.Id)))
                Assert.All(definition.Prerequisites, required => Assert.Contains(required, ids));
            var actual = CandidateTalentGeneration.Build(mastery, recipe.Value!, context);
            Assert.Equal(FiniteSearchStatus.ValidDomain, actual.Status);
            var talents = Assert.IsType<CandidateTalentBuild>(actual.Build);
            Assert.Equal(24, talents.Talents.Sum(t => t.Acquisition.Cost));
            Assert.Equal(mastery.Skills.Attributes.Identity, talents.Attributes.Identity);
            Assert.True(CandidateFoundation.Bind(mastery, talents).IsSuccess);
            seen.UnionWith(ids);
        }
        Assert.All(ReviewedStudyGenerationPilot.Definitions(), d => Assert.Contains(d.Id, seen));
        Assert.Null(state.Assets!.Bonds);
    }

    [Fact]
    public void ExactStudyPackageAddsCapacityNotKnowledgeOrGenericSkillBonus()
    {
        var state = Installed();
        var (mastery, plan) = Avatar(state, 1);
        var context = Resolve(state, mastery, plan);
        var preferences = ReviewedVoxStudy.Definitions().ToDictionary(d => d.Id,
            d => new TalentPreference(CandidateTalentPreference.Required, d.Version), StringComparer.Ordinal);
        var result = CandidateTalentGeneration.Build(mastery, new(preferences), context);
        Assert.Equal(FiniteSearchStatus.ValidDomain, result.Status);
        var build = Assert.IsType<CandidateTalentBuild>(result.Build);
        Assert.True(CandidateFoundation.Bind(mastery, build).IsSuccess);
        var sheet = SheetRules.Create() with
        {
            Level = build.Attributes.Identity.Level,
            RacialIdentity = build.Attributes.Identity.RealIdentity,
            Attributes = build.Attributes.Attributes.Select(a => a.Allocation).ToArray(),
            Masteries = mastery.Masteries.Select(m => m.Progress).ToArray(),
            Talents = build.Talents.Select(t => t.Acquisition).ToArray()
        };
        Assert.Equal(4, sheet.Talents.Length);
        Assert.Null(sheet.VoxKnowledge);
        Assert.Equal(VoxRules.LearningSlots(sheet).Value + 10, VoxRules.LearningSlots(sheet, state).Value);
        Assert.Equal(3, ReviewedStarterTalents.ContextBonus(state, sheet, ReviewedCheckContext.VoxResearch, "knowledge"));
        Assert.Equal(0, ReviewedStarterTalents.ContextBonus(state, sheet, ReviewedCheckContext.VoxResearch, "investigation"));
        Assert.Equal(CombatMath.Skill(sheet, "knowledge", state) + 3m,
            CombatMath.Skill(sheet, "knowledge", state, ReviewedCheckContext.VoxResearch));
        Assert.Equal(CombatMath.Skill(sheet, "knowledge"), CombatMath.Skill(sheet, "knowledge", state));
        Assert.Null(sheet.VoxKnowledge);
    }

    [Theory]
    [InlineData(RacialOrigin.PureDemon, false)]
    [InlineData(RacialOrigin.PureGoddess, true)]
    public void StudyGateChecksRacialEligibilityEvenWithExplicitPurePolicy(RacialOrigin origin, bool eligible)
    {
        var state = Installed();
        var seed = CandidateAttributeGenerationTests.Seed();
        var attributes = CandidateAttributeGeneration.Build(new("quick-0", origin, CharacterClass.Supernatural, 6),
            new(1, FixedEnergyStock: 1000), seed, "recipe", 0, IdentitySelection.AuthorAssigned,
            new("quick-0", origin, "fixture"));
        Assert.True(attributes.IsSuccess, attributes.Error);
        var skills = CandidateSkillGeneration.Build(attributes.Value!, new(), seed, "recipe", 0);
        Assert.True(skills.IsSuccess, skills.Error);
        var groups = SheetCatalog.Masteries.Where(m => m.Conventional).Select(m => new VerifiedMasteryGroup(m, m.Source, true, true)).ToArray();
        var mastery = CandidateMasteryGeneration.Build(skills.Value!, new(), new("quick-0", groups), seed, "recipe", 0);
        Assert.True(mastery.IsSuccess, mastery.Error);
        // Independent authority regression; this opt-in is not supplied by the pilot itself.
        var policies = ReviewedStudyGenerationPilot.Policies(state).Select(p => p with { AllowPureNarrativeInnate = true }).ToArray();
        var resolved = CandidateTalentAuthority.Resolve(state, mastery.Value!, policies);
        Assert.True(resolved.IsSuccess, resolved.Error);
        var report = CandidateTalentEligibility.Inspect(mastery.Value!, new(), resolved.Value!).Value!;
        Assert.True(report.Talents.Single(t => t.Pin.Id == "EN16").Eligible);
        Assert.All(ReviewedVoxStudy.Definitions(), d => Assert.Equal(eligible, report.Talents.Single(t => t.Pin.Id == d.Id).Eligible));
        Assert.Equal("study_pilot_context_unavailable", ReviewedStudyGenerationPilot.ChooseRecipe(mastery.Value!, resolved.Value!, seed, 0).Error);
    }

    [Theory]
    [InlineData("CJ01", "CJ01")]
    [InlineData("CJ01", "CJ04")]
    [InlineData("CJ02", "CJ04")]
    [InlineData("CJ03", "CJ04")]
    [InlineData("CJ04", "CJ04")]
    [InlineData("EN16", "EN16")]
    public void RevocationRemovesTalentOrDependentPackage(string revokedId, string excludedId)
    {
        var state = Installed();
        var definition = state.TalentCatalog!.Single(d => d.Id == revokedId);
        var revoked = TalentExecutorRules.SetAuthorization(state, new(definition.Id, definition.Version), Master, "fixture", false);
        Assert.True(revoked.IsSuccess, revoked.Error);
        var mastery = CandidateTalentEligibilityTests.Masteries();
        var context = Resolve(revoked.Value!, mastery);
        var report = CandidateTalentEligibility.Inspect(mastery, new(), context).Value!;
        Assert.False(report.Talents.Single(t => t.Pin.Id == excludedId).Eligible);
        var recipe = ReviewedStudyGenerationPilot.ChooseRecipe(mastery, context, CandidateAttributeGenerationTests.Seed(), 0);
        Assert.True(recipe.IsSuccess, recipe.Error);
        Assert.DoesNotContain(excludedId, recipe.Value!.Preferences!.Keys);
    }

    [Fact]
    public void ImportAloneCannotEnableStudyAndRest()
    {
        var state = Installed(authorize: false);
        var mastery = CandidateTalentEligibilityTests.Masteries();
        var report = CandidateTalentEligibility.Inspect(mastery, new(), Resolve(state, mastery)).Value!;
        Assert.Equal(24, report.Talents.Count(t => t.Eligible));
        Assert.Empty(ReviewedStudyGenerationPilot.Policies(state with { TalentExecutorAuthorizations = null }));
        Assert.All(Definitions(), d => Assert.False(report.Talents.Single(t => t.Pin.Id == d.Id).Eligible));
    }

    [Fact]
    public void MissingAvatarPlanAndHigherLevelStayBlocked()
    {
        var state = Installed();
        var (mastery, _) = Avatar(state, 6);
        var context = Resolve(state, mastery);
        Assert.DoesNotContain(CandidateTalentEligibility.Inspect(mastery, new(), context).Value!.Talents, t => t.Eligible);
        Assert.Equal("starter_talent_budget_unavailable", ReviewedStudyGenerationPilot.ChooseRecipe(mastery, context, CandidateAttributeGenerationTests.Seed(), 0).Error);
        var (higher, plan) = Avatar(state, 7);
        var higherContext = Resolve(state, higher, plan);
        Assert.DoesNotContain(CandidateTalentEligibility.Inspect(higher, new(), higherContext).Value!.Talents, t => t.Eligible);
        Assert.Equal("study_pilot_context_unavailable", ReviewedStudyGenerationPilot.ChooseRecipe(higher, higherContext, CandidateAttributeGenerationTests.Seed(), 0).Error);
    }
}
