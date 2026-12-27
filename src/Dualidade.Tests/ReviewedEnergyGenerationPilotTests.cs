using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class ReviewedEnergyGenerationPilotTests
{
    private static readonly Guid Master = Guid.NewGuid();

    private static TalentDefinition[] Definitions() =>
        [.. ReviewedDefenseGenerationPilot.Definitions(), .. ReviewedStudyGenerationPilot.Definitions(), .. ReviewedMobilityGenerationPilot.Definitions(), .. ReviewedEnergyGenerationPilot.Definitions()];

    private static CampaignState Installed(bool authorize = true)
    {
        var state = CandidateTalentEligibilityTests.Campaign() with
        {
            Members = [new(Master, CampaignRole.GameMaster)],
            Assets = new(Souls: [new("soul", "Alma")], Techniques: [new("tech", "Técnica", "Fixture", "", "")],
                Ownership: [new("tech", "soul")], Relics: [new("relic", "Relíquia", "soul", "", "", "", "Forma original", 20, 100)]),
            TalentExecutorAuthorizations = []
        };
        var installed = ReviewedStarterTalents.Install(state, Master, "energy pilot fixture");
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
        var result = ReviewedEnergyGenerationPilot.Resolve(state, mastery, plan);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    [Fact]
    public void ThirtyNineEligibleOnlyInExplicitPilotAndPreviousPoolsRemainUnchanged()
    {
        var state = Installed();
        var mastery = CandidateTalentEligibilityTests.Masteries();
        var legacy = CandidateTalentAuthority.Resolve(state, mastery, ReviewedStarterTalents.Policies(state)).Value!;
        var previous = CandidateTalentAuthority.Resolve(state, mastery, ReviewedMobilityGenerationPilot.Policies(state)).Value!;
        var pilot = Resolve(state, mastery);
        Assert.Equal(24, ReviewedStarterTalents.Policies(state).Length);
        Assert.Equal(27, ReviewedDefenseGenerationPilot.Policies(state).Length);
        Assert.Equal(32, ReviewedStudyGenerationPilot.Policies(state).Length);
        Assert.Equal(35, ReviewedMobilityGenerationPilot.Policies(state).Length);
        Assert.Equal(39, ReviewedEnergyGenerationPilot.Policies(state).Length);
        Assert.Equal(24, CandidateTalentEligibility.Inspect(mastery, new(), legacy).Value!.Talents.Count(t => t.Eligible));
        Assert.Equal(35, CandidateTalentEligibility.Inspect(mastery, new(), previous).Value!.Talents.Count(t => t.Eligible));
        Assert.Equal(39, CandidateTalentEligibility.Inspect(mastery, new(), pilot).Value!.Talents.Count(t => t.Eligible));
        var seed = CandidateAttributeGenerationTests.Seed();
        Assert.Equal(ReviewedStarterTalents.ChooseRecipe(mastery, legacy, seed, 0).Value!.Preferences!.Keys.ToArray(),
            ReviewedStarterTalents.ChooseRecipe(mastery, pilot, seed, 0).Value!.Preferences!.Keys.ToArray());
        Assert.Equal(ReviewedMobilityGenerationPilot.ChooseRecipe(mastery, previous, seed, 0).Value!.Preferences!.Keys.ToArray(),
            ReviewedMobilityGenerationPilot.ChooseRecipe(mastery, pilot, seed, 0).Value!.Preferences!.Keys.ToArray());
        Assert.Equal("energy_pilot_context_unavailable", ReviewedEnergyGenerationPilot.ChooseRecipe(mastery, previous, seed, 0).Error);
        var ordinaryRecipe = ReviewedMobilityGenerationPilot.ChooseRecipe(mastery, previous, seed, 0).Value!;
        var noEnergy = CandidateTalentGeneration.Build(mastery, ordinaryRecipe, pilot);
        Assert.Equal(FiniteSearchStatus.ValidDomain, noEnergy.Status);
        Assert.DoesNotContain(noEnergy.Build!.Talents, t => t.Acquisition.Version == ReviewedEnergyFlow.Version);
    }

    [Fact]
    public void RealSupernaturalAvatarSixUsesClosedExactWidePackagesWithReplay()
    {
        var state = Installed();
        var (mastery, plan) = Avatar(state, 6);
        var context = Resolve(state, mastery, plan);
        var report = CandidateTalentEligibility.Inspect(mastery, new(), context).Value!;
        Assert.Equal(39, report.Talents.Count(t => t.Eligible));
        Assert.All(ReviewedEnergyGenerationPilot.Definitions(), definition =>
            Assert.Contains(report.Talents, t => t.Pin.Id == definition.Id && t.Eligible));
        var seed = CandidateAttributeGenerationTests.Seed();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (ulong slot = 0; slot < 64; slot++)
        {
            var recipe = ReviewedEnergyGenerationPilot.ChooseRecipe(mastery, context, seed, slot);
            Assert.True(recipe.IsSuccess, recipe.Error);
            var ids = recipe.Value!.Preferences!.Keys.ToArray();
            Assert.Equal(24, ids.Length);
            Assert.DoesNotContain("MB08", ids);
            Assert.DoesNotContain("MB10", ids);
            Assert.DoesNotContain("CJ05", ids);
            Assert.Equal(ids, ReviewedEnergyGenerationPilot.ChooseRecipe(mastery, context, seed, slot).Value!.Preferences!.Keys.ToArray());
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
        Assert.All(ReviewedEnergyGenerationPilot.Definitions(), d => Assert.Contains(d.Id, seen));
        Assert.Null(state.Assets!.Bonds);
    }

    [Theory]
    [InlineData("EN06", "EN06")]
    [InlineData("EN06", "EN07")]
    [InlineData("EN06", "EN08")]
    [InlineData("EN06", "EN09")]
    [InlineData("EN07", "EN07")]
    [InlineData("EN07", "EN09")]
    [InlineData("EN08", "EN08")]
    [InlineData("EN09", "EN09")]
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
        var recipe = ReviewedEnergyGenerationPilot.ChooseRecipe(mastery, context, CandidateAttributeGenerationTests.Seed(), 0);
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
        Assert.Empty(ReviewedEnergyGenerationPilot.Policies(state with { TalentExecutorAuthorizations = null }));
        Assert.All(ReviewedEnergyGenerationPilot.Definitions(), d => Assert.False(report.Talents.Single(t => t.Pin.Id == d.Id).Eligible));
    }

    [Fact]
    public void FullEnergyPackageUsesRealDerivedResourcesAndIsNoLongerBlockedByTheTalent()
    {
        var state = Installed();
        var before = JsonSerializer.Serialize(state);
        var attributes = CandidateAttributeGenerationTests.Value(CandidateAttributeGenerationTests.Build(new(1, FixedEnergyStock: 100000)));
        var skills = CandidateSkillGenerationTests.Value(CandidateSkillGenerationTests.Build(new(), attributes: attributes));
        var mastery = CandidateMasteryGenerationTests.Value(CandidateMasteryGenerationTests.Build(new(), skills: skills));
        var context = Resolve(state, mastery);
        var preferences = ReviewedEnergyGenerationPilot.Definitions().ToDictionary(d => d.Id,
            d => new TalentPreference(CandidateTalentPreference.Required, d.Version), StringComparer.Ordinal);
        var result = CandidateTalentGeneration.Build(mastery, new(preferences), context);
        Assert.Equal(FiniteSearchStatus.ValidDomain, result.Status);
        var build = Assert.IsType<CandidateTalentBuild>(result.Build);
        var bound = CandidateFoundation.Bind(mastery, build);
        Assert.True(bound.IsSuccess, bound.Error);
        var foundation = bound.Value!;
        var seed = CandidateAttributeGenerationTests.Seed();
        var equipment = CandidateEquipmentGeneration.Build(foundation, new([]), new(state, "npc", "fixture", [], [], 2), seed, "fixture", 0);
        Assert.True(equipment.IsSuccess, equipment.Error);
        var assembled = CandidateBuildPreviewRules.Assemble(foundation, equipment.Value!, new(), new([]),
            new(state, "npc", "fixture", [], []), seed, "fixture", 0);
        Assert.True(assembled.IsSuccess, assembled.Error);
        var preview = assembled.Value!;
        var baseSheet = SheetRules.Create() with
        {
            Level = attributes.Identity.Level,
            Attributes = attributes.Attributes.Select(a => a.Allocation).ToArray(),
            Skills = skills.Skills.Select(s => s.Allocation).ToArray(),
            Masteries = mastery.Masteries.Select(m => m.Progress).ToArray(),
            Secrets = new(Potential: attributes.Potential.Value!.Value, EnergyStock: attributes.EnergyStock.Value,
                Access: new(FirstEcho: false)),
            HistoricalClass = attributes.Identity.Class,
            RacialIdentity = attributes.Identity.RealIdentity
        };
        var conventional = EnergyRules.Derive(baseSheet).Value!;
        Assert.Equal(conventional with { Limit = decimal.Floor(conventional.Limit * 1.35m) }, build.Energy);
        Assert.Equal(build.Energy, preview.Resources.Energy);
        Assert.Equal(preview.Resources.Energy!.Reserve, preview.Resources.CurrentEnergy);
        Assert.Equal(4, build.Talents.Count);
        var projected = baseSheet with { Talents = build.Talents.Select(t => t.Acquisition).ToArray() };
        Assert.Equal(3, ReviewedEnergyFlow.ResistanceBonus(state, projected, ReviewedCheckContext.EnergyInterferenceResistance));
        // O talento autorizado já não barra a ficha (diretriz de 27/12). O que a barra aqui é o catálogo de maestria da fixture.
        Assert.Equal("generation_materialization_mastery_changed", CandidateCanonicalSheet.Materialize(preview, state, "npc").Error);
        Assert.True(CandidateReplaySeal.Capture(preview, state.Id, state.Revision, "npc", state).IsSuccess);
        var revoked = TalentExecutorRules.SetAuthorization(state, new("EN08", ReviewedEnergyFlow.Version), Master, "fixture", false).Value!;
        Assert.Equal("candidate_energy_authority_changed", CandidateReplaySeal.Capture(preview, state.Id, state.Revision, "npc", revoked).Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void DuplicateRootAuthorizationDoesNotEnterPilotAndOrdinaryGenerationStillRejectsEnergy()
    {
        var state = Installed();
        var root = state.TalentExecutorAuthorizations!.Single(a => a.Definition.Id == "EN06");
        var duplicate = state with { TalentExecutorAuthorizations = [.. state.TalentExecutorAuthorizations!, root] };
        var mastery = CandidateTalentEligibilityTests.Masteries();
        Assert.DoesNotContain(ReviewedEnergyGenerationPilot.Policies(duplicate), p => p.Definition.Id == "EN06");
        var context = Resolve(duplicate, mastery);
        var report = CandidateTalentEligibility.Inspect(mastery, new(), context).Value!;
        Assert.All(report.Talents.Where(t => t.Pin.Version == ReviewedEnergyFlow.Version), t => Assert.False(t.Eligible));
        var ordinary = CandidateTalentAuthority.Resolve(state, mastery, ReviewedEnergyGenerationPilot.Policies(state)).Value!;
        Assert.All(CandidateTalentEligibility.Inspect(mastery, new(), ordinary).Value!.Talents
            .Where(t => t.Pin.Version == ReviewedEnergyFlow.Version), t => Assert.False(t.Eligible));
    }

    [Fact]
    public void AvatarPlanAndLevelRemainMandatoryEvenWithExpandedCatalog()
    {
        var state = Installed();
        var (mastery, plan) = Avatar(state, 6);
        Assert.Equal("energy_prospective_identity_unavailable", ReviewedEnergyGenerationPilot.Resolve(state, mastery).Error);
        var unavailable = state with { Assets = new AssetState() };
        Assert.Equal("candidate_talent_avatar_plan_unverified", ReviewedEnergyGenerationPilot.Resolve(unavailable, mastery, plan).Error);
        var (higher, higherPlan) = Avatar(state, 7);
        Assert.Equal("energy_prospective_identity_unavailable", ReviewedEnergyGenerationPilot.Resolve(state, higher, higherPlan).Error);
    }
}
