using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using static Dualidade.Tests.CandidateTalentEligibilityTests;

namespace Dualidade.Tests;

public sealed class CandidateBuildPreviewTests
{
    [Fact]
    public void IntegrationRecomputesResourcesFromRepairedAttributesAndPreservesPriorBuild()
    {
        var source = CandidateAttributeGenerationTests.Value(CandidateAttributeGenerationTests.Build(
            new(1, FixedEnergyStock: 15_000, Attributes: new Dictionary<AttributeKind, AttributePreference>
            {
                [AttributeKind.Will] = new(3),
                [AttributeKind.Constitution] = new(3),
                [AttributeKind.Intelligence] = new(Fixed: 10)
            })));
        var skills = CandidateSkillGenerationTests.Value(CandidateSkillGenerationTests.Build(
            new(new Dictionary<string, SkillPreference> { ["manipulation"] = new(Fixed: 8) }), attributes: source));
        var historic = new VerifiedMasteryHistory(new("a", 2, 70), "verified mastery history");
        var masteryAuthority = CandidateMasteryGenerationTests.Authority(history: [historic]);
        var masteries = CandidateMasteryGenerationTests.Value(CandidateMasteryGenerationTests.Build(
            new(new Dictionary<string, MasteryRankPreference> { ["a"] = new(Fixed: 2), ["b"] = new(Fixed: 2) }),
            masteryAuthority, skills));
        var modifier = Node("potential", 4) with { Effects = [new(TalentEffectKind.AttributeBudgetPotential, "fixture", 2)] };
        var campaign = Campaign(modifier) with
        {
            TalentExecutorAuthorizations = [new(new(modifier.Id, modifier.Version), TalentExecutorRules.Fingerprint(modifier),
                new Guid("00000000-0000-0000-0000-000000000009"), "synthetic")]
        };
        var talentPlan = CandidateTalentGeneration.Build(masteries, new(),
            Context(campaign) with { RepairedEligibilityContext = _ => "candidate-context" });
        Assert.Equal(FiniteSearchStatus.ValidDomain, talentPlan.Status);
        var foundation = Assert.IsType<CandidateFoundation>(CandidateFoundation.Bind(masteries, talentPlan.Build!).Value);
        var seed = CandidateAttributeGenerationTests.Seed();
        var old = CandidateResourceInitialization.Initialize(skills, new(), seed, "fixture", 0).Value!;
        var equipment = CandidateCapabilityGenerationTests.Equipment(foundation);
        var preview = Value(CandidateBuildPreviewRules.Assemble(foundation, equipment, new(), new([]),
            CandidateCapabilityGenerationTests.Authority(), seed, "fixture", 0));

        Assert.Same(masteries, preview.Foundation.Masteries);
        Assert.Same(skills, preview.Foundation.Skills);
        Assert.Equal(historic.Progress, preview.Foundation.Masteries.Masteries.Single(entry => entry.Progress.GroupId == "a").Progress);
        Assert.Equal(8, preview.Foundation.Skills.Skills.Single(entry => entry.Allocation.Id == "manipulation").Allocation.Points);
        Assert.Equal(new SheetSpent(240, 18, 2, 4), preview.Foundation.Spent);
        Assert.Equal(source.Potential, preview.Foundation.Attributes.Potential);
        Assert.Equal(source.EnergyStock, preview.Foundation.Attributes.EnergyStock);
        Assert.Equal(2m, preview.Foundation.Attributes.EffectivePotential);
        Assert.Equal(10m, preview.Foundation.Attributes.Attributes.Single(a => a.Allocation.Kind == AttributeKind.Intelligence).Derived.Base);
        Assert.True(preview.Resources.HpMaximum > old.HpMaximum);
        Assert.True(preview.Resources.Energy!.Reserve > old.Energy!.Reserve);
        Assert.Equal(talentPlan.Build!.HpMaximum, preview.Resources.HpMaximum);
        Assert.Equal(talentPlan.Build.Energy, preview.Resources.Energy);
        Assert.Equal(preview.Resources.HpMaximum, preview.Resources.CurrentHp);
        Assert.Equal(preview.Resources.Energy.Reserve, preview.Resources.CurrentEnergy);
    }

    [Fact]
    public void ComponentsCannotBeMixedBetweenIndependentCandidatesOrCampaignRevisions()
    {
        var first = CandidateEquipmentGenerationTests.Base();
        var other = CandidateEquipmentGenerationTests.Base();
        Assert.Equal("candidate_component_mismatch", CandidateFoundation.Bind(other.Masteries, first.Talents).Error);
        var seed = CandidateAttributeGenerationTests.Seed();
        Assert.Equal("candidate_component_mismatch", CandidateBuildPreviewRules.Assemble(other,
            CandidateCapabilityGenerationTests.Equipment(first), new(), new([]),
            CandidateCapabilityGenerationTests.Authority(), seed, "fixture", 0).Error);
        var authority = CandidateCapabilityGenerationTests.Authority();
        var stale = CandidateBuildPreviewRules.Assemble(first, CandidateCapabilityGenerationTests.Equipment(first),
            new(), new([]), authority with { Campaign = authority.Campaign with { Revision = 2 } }, seed, "fixture", 0);
        Assert.Equal("invalid_candidate_capability_evidence", stale.Error);
    }

    [Fact]
    public void MissingEvidenceSurfacesWithoutSeedingCampaignStateOrRestoringExistingResources()
    {
        var foundation = CandidateCapabilityGenerationTests.MakeFoundation(origin: RacialOrigin.PureGoddess);
        var existingSheet = SheetRules.Create() with
        {
            CurrentHp = 12,
            CurrentEnergy = 7,
            Resources = new(Counters: [new("counter", "fixture", 0, 1, RechargeKind.Long)])
        };
        var existing = new CharacterRecord(Guid.Parse("00000000-0000-0000-0000-000000000010"),
            "Existing", "", "", "", false, null, Sheet: existingSheet);
        var authority = CandidateCapabilityGenerationTests.Authority();
        authority = authority with { Campaign = authority.Campaign with { Characters = [existing] } };
        var before = JsonSerializer.Serialize(authority.Campaign);
        var result = Value(CandidateBuildPreviewRules.Assemble(foundation, CandidateCapabilityGenerationTests.Equipment(foundation),
            new(), new([]), authority, CandidateAttributeGenerationTests.Seed(), "fixture", 0));

        Assert.Contains(result.Pending, issue => issue.Code == "candidate_narrative_executor_unavailable");
        Assert.Equal(before, JsonSerializer.Serialize(authority.Campaign));
        var observed = CandidateResourceInitialization.ObserveExisting(existingSheet);
        Assert.Equal(12m, observed.CurrentHp);
        Assert.Equal(7m, observed.CurrentEnergy);
        Assert.Equal(0, Assert.Single(observed.Counters!).Value);
        Assert.Empty(authority.Campaign.Assets?.Instances ?? []);
        Assert.Null(result.Resources.InitialState.Arsenal);
    }

    [Fact]
    public void ExclusionAndNarrativeCoverageAreInformativeWhileUnsupportedRequiredUseBlocks()
    {
        var foundation = CandidateCapabilityGenerationTests.MakeFoundation(origin: RacialOrigin.PureGoddess);
        var vox = CandidateCapabilityGenerationTests.Vox();
        var authority = CandidateCapabilityGenerationTests.Authority(vox);
        var seed = CandidateAttributeGenerationTests.Seed();
        var equipment = CandidateCapabilityGenerationTests.Equipment(foundation);
        var pin = CandidateCapabilityGenerationTests.Pin(vox);
        var excluded = Value(CandidateBuildPreviewRules.Assemble(foundation, equipment, new(),
            new([new(pin, EquipmentPreference.Excluded)]), authority, seed, "fixture", 0));
        Assert.False(excluded.HasBlockingDiagnostics);
        Assert.Contains(excluded.Diagnostics, d => d.Kind == PreviewDiagnosticKind.DeliberateExclusion && !d.Blocking);
        Assert.DoesNotContain(excluded.Pending, d => d.Subject == pin.Id);
        Assert.Contains(excluded.Diagnostics, d => d.Kind == PreviewDiagnosticKind.PartialEvaluation && !d.Blocking);

        var required = Value(CandidateBuildPreviewRules.Assemble(foundation, equipment, new(),
            new([new(pin, Locked: true, RequireUsable: true)]), authority, seed, "fixture", 0));
        Assert.True(required.HasBlockingDiagnostics);
        Assert.Contains(required.Diagnostics, d => d.Issue.Subject == pin.Id && d.Blocking);
    }

    private static CandidateBuildPreview Value(Result<CandidateBuildPreview> result)
    {
        Assert.True(result.IsSuccess, result.Error);
        return Assert.IsType<CandidateBuildPreview>(result.Value);
    }
}
