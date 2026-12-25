using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using static Dualidade.Tests.CandidateTalentEligibilityTests;

namespace Dualidade.Tests;

public sealed class CandidateCapabilityGenerationTests
{
    [Fact]
    public void AuthorizedSyntheticVoxCanBeLearnedWithoutInventingAnExecutorOrSpendingEnergy()
    {
        var vox = Vox();
        var authority = Authority(vox);
        var foundation = MakeFoundation();
        var resources = Resources(foundation);
        var serialized = JsonSerializer.Serialize(authority.Campaign);
        var result = Build(foundation, authority, resources, [new(Pin(vox), Locked: true)]);
        var capability = Assert.Single(result.Capabilities);
        Assert.True(capability.Selected);
        Assert.True(capability.Learned);
        Assert.True(capability.Known);
        Assert.False(capability.ExecutorImplemented);
        Assert.False(capability.Active);
        Assert.True(capability.AutomaticGeneration);
        Assert.Equal(CandidateCheck.Compatible, capability.Energy.Status);
        Assert.Equal(200m, capability.Energy.Cost);
        Assert.Equal(Pin(vox), Assert.Single(result.Knowledge!.Learned));
        Assert.Empty(authority.Knowledge!.Learned);
        Assert.Equal(resources.Energy!.Reserve, resources.CurrentEnergy);
        Assert.Equal(serialized, JsonSerializer.Serialize(authority.Campaign));
        Assert.True(result.RequiredSatisfied);
    }

    [Fact]
    public void MissingScopeOrGateCannotBecomeAFreeLearningGrant()
    {
        var vox = Vox();
        var foundation = MakeFoundation();
        var authority = Authority(vox);
        var request = new CandidateCapabilityChoice(Pin(vox), Locked: true);
        var missing = authority with { Evidence = authority.Evidence.Where(item => item.Gate != CatalogGate.AutomaticGeneration).ToArray() };
        Assert.Equal(CandidateCheck.MissingEvidence, Assert.Single(Build(foundation, missing, Resources(foundation), [request]).Capabilities).Status);
        var stale = Build(foundation, authority with { EligibilityContext = "different candidate context" }, Resources(foundation), [request]);
        Assert.False(stale.RequiredSatisfied);
        Assert.Empty(stale.Knowledge!.Learned);
        var mismatch = CandidateCapabilityGeneration.Build(foundation, Equipment(foundation), Resources(foundation),
            new([request]), authority with { CandidateId = "other" }, CandidateAttributeGenerationTests.Seed(), "fixture", 0);
        Assert.Equal("invalid_candidate_capability_evidence", mismatch.Error);
    }

    [Fact]
    public void PureDemonCannotLearnConventionalVoxEvenIfApparentIdentityIsHuman()
    {
        var vox = Vox();
        var foundation = MakeFoundation(origin: RacialOrigin.PureDemon);
        var result = Build(foundation, Authority(vox), Resources(foundation), [new(Pin(vox), Locked: true)]);
        Assert.Equal("vox_racial_access_unavailable", Assert.Single(result.Capabilities).Diagnostic);
        Assert.Empty(result.Knowledge!.Learned);
    }

    [Fact]
    public void IntelligenceAndSlotsAreEnforcedSeparatelyAndUnusedSlotsAreAllowed()
    {
        var gradeNine = Vox("advanced", 9);
        var foundation = MakeFoundation();
        var result = Build(foundation, Authority(gradeNine), Resources(foundation), [new(Pin(gradeNine))]);
        Assert.Equal("vox_learning_intelligence_insufficient", Assert.Single(result.Capabilities).Diagnostic);
        Assert.Empty(result.Knowledge!.Learned);
        Assert.Equal(5, result.LearningSlots);

        var standard = Enumerable.Range(0, 6).Select(index => Vox($"vox-{index}")).ToArray();
        var authority = Authority(standard) with { Knowledge = new(standard.Take(5).Select(Pin).ToArray()) };
        var full = Build(foundation, authority, Resources(foundation), [new(Pin(standard[5]), Locked: true)]);
        Assert.Equal("vox_slots_full", Assert.Single(full.Capabilities).Diagnostic);
        Assert.Equal(5, full.Knowledge!.Learned.Length);
        Assert.False(full.RequiredSatisfied);
    }

    [Fact]
    public void LearnedVoxDistinguishesUnknownCostInsufficientBalanceAndInsufficientVazao()
    {
        var vox = Vox();
        var learned = Authority(vox) with { Knowledge = new([Pin(vox)]) };
        var foundation = MakeFoundation();
        var full = Resources(foundation);
        var lowBalance = Resources(foundation, new(EnergyDeficit: new(full.Energy!.Reserve - 199, "fixture deficit")));
        var first = Assert.Single(Build(foundation, learned, lowBalance, [new(Pin(vox))]).Capabilities);
        Assert.Equal("insufficient_energy", first.Energy.Diagnostic);
        Assert.True(first.Learned);
        Assert.True(first.Selected);

        var lowFlow = MakeFoundation(4000);
        var limit = Assert.Single(Build(lowFlow, learned, Resources(lowFlow), [new(Pin(vox))]).Capabilities);
        Assert.Equal("energy_limit_exceeded", limit.Energy.Diagnostic);

        var configured = vox with { EnergyPolicyIds = ["missing-policy"] };
        var unknown = Authority(configured) with { Knowledge = new([Pin(configured)]) };
        var cost = Assert.Single(Build(foundation, unknown, Resources(foundation), [new(Pin(configured))]).Capabilities);
        Assert.Equal(CandidateCheck.MissingEvidence, cost.Energy.Status);
        Assert.Null(cost.Energy.Cost);
    }

    [Fact]
    public void KnownVoxCanRemainInKnowledgeWhenSpeechOrRecitationIsUnavailable()
    {
        var vox = Vox() with { Activation = new(ActivationKind.Active, ActionCost: "main") };
        var authority = Authority(vox) with { Knowledge = new([Pin(vox)]) };
        var foundation = MakeFoundation();
        var result = Build(foundation, authority, Resources(foundation), [new(Pin(vox), Recite: true)]);
        var report = Assert.Single(result.Capabilities);
        Assert.True(report.Known);
        Assert.True(report.Learned);
        Assert.Equal("vox_recitation_unavailable", report.Diagnostic);
        Assert.Equal(Pin(vox), Assert.Single(result.Knowledge!.Learned));
    }

    [Fact]
    public void GradeZeroStaleRevisionAndManualOnlyAreNeverAutomaticallySelected()
    {
        var zero = Vox("zero", 0);
        var old = Vox("manual") with { ManualOnly = true };
        var foundation = MakeFoundation();
        var report = Build(foundation, Authority(zero, old), Resources(foundation),
            [new(Pin(zero)), new(new("manual", "v0"))]);
        Assert.Contains(report.Capabilities, item => item.Diagnostic == "candidate_vox_zero_excluded");
        Assert.Contains(report.Capabilities, item => item.Diagnostic == "candidate_capability_revision_unavailable");
        var manual = Assert.Single(Build(foundation, Authority(old), Resources(foundation), [new(Pin(old))]).Capabilities);
        Assert.Equal("candidate_capability_generation_gates", manual.Diagnostic);
        Assert.False(manual.Selected);
        Assert.True(manual.ExecutorImplemented);
    }

    [Fact]
    public void AssimilationPreservesNativeAccessAndNoAutomaticActivation()
    {
        var instinct = new ManifestationDefinition("instinct", "v1", "fixture", "", "", ManifestationCategory.Racial,
            new(EntityKind.Character), new([], Eligible: true, Known: true), new(ActivationKind.Passive, ActionCost: "free"),
            new(Racial: new(RacialCapabilityKind.Instinct)), new(), [], "fixture", Verified: true, ManualOnly: false);
        var foundation = MakeFoundation(origin: RacialOrigin.Hybrid);
        var result = Build(foundation, Authority(instinct), Resources(foundation), [new(Pin(instinct), RequireUsable: true)]);
        var report = Assert.Single(result.Capabilities);
        Assert.True(result.PermanentAssimilation);
        Assert.True(report.Selected);
        Assert.Equal(CandidateCheck.Compatible, report.Status);
        Assert.False(report.Active);
    }

    [Fact]
    public void NarrativeTechniqueHasNoFictitiousEffectOrExecutor()
    {
        var foundation = MakeFoundation(origin: RacialOrigin.PureGoddess);
        var authority = Authority() with
        {
            Profiles = [new(NarrativeCapabilityKind.Innate, "author profile", [NarrativeOrientation.Support])]
        };
        var result = Build(foundation, authority, Resources(foundation), []);
        var narrative = Assert.Single(result.Narrative);
        Assert.True(narrative.Facts.ExistsNarratively);
        Assert.False(narrative.Facts.ImplementedExecutor);
        Assert.False(narrative.Facts.AutomaticUseAuthorized);
        Assert.Equal(NarrativeOrientation.Support, Assert.Single(narrative.Profile!.Orientations));
        Assert.Empty(result.Capabilities);
    }

    internal static CandidateFoundation MakeFoundation(decimal stock = 50_000, RacialOrigin origin = RacialOrigin.Human)
    {
        var characterClass = origin is RacialOrigin.PureDemon or RacialOrigin.PureGoddess ? CharacterClass.Supernatural : CharacterClass.Martial;
        var request = new CandidateIdentityRequest("npc", origin, characterClass, 1, "human");
        VerifiedCandidateIdentity? evidence = null;
        if (origin == RacialOrigin.Hybrid)
        {
            request = request with { Stage = HybridStage.Assimilation, Nature = RacialEnergyNature.Demonic };
            evidence = new("npc", origin, "fixture", HybridStage: new(new(origin, RacialEnergyNature.Demonic, HybridStage.Assimilation, "fixture")));
        }
        var attributes = CandidateAttributeGenerationTests.Value(CandidateAttributeGeneration.Build(request, new(1, FixedEnergyStock: stock),
            CandidateAttributeGenerationTests.Seed(), "fixture", 0, identityEvidence: evidence));
        var skills = CandidateSkillGenerationTests.Value(CandidateSkillGenerationTests.Build(new(), attributes: attributes));
        return CandidateEquipmentGenerationTests.Base(CandidateMasteryGenerationTests.Value(CandidateMasteryGenerationTests.Build(new(), skills: skills)));
    }

    internal static CandidateEquipmentResult Equipment(CandidateFoundation foundation) =>
        CandidateEquipmentGenerationTests.Build(new([]), CandidateEquipmentGenerationTests.Authority(), foundation);

    internal static CandidateResourcePreview Resources(CandidateFoundation foundation, CandidateResourceRecipe? recipe = null)
    {
        var result = CandidateResourceInitialization.Initialize(foundation, recipe ?? new(), CandidateAttributeGenerationTests.Seed(), "fixture", 0, null);
        Assert.True(result.IsSuccess, result.Error);
        return Assert.IsType<CandidateResourcePreview>(result.Value);
    }

    internal static ManifestationDefinition Vox(string id = "vox", int grade = 1) =>
        new(id, "v1", id, "", "", ManifestationCategory.Vox, new(EntityKind.Character),
            new([], MasteryId: "vox", Eligible: true), new(ActivationKind.Active, ActionCost: "main", Recitation: "fixture"),
            new(), new(), [], "fixture", Verified: true, ManualOnly: false, Visibility: AssetVisibility.Campaign, VoxGrade: grade);

    internal static DefinitionPin Pin(ManifestationDefinition definition) => new(definition.Id, definition.Version);

    internal static VerifiedCapabilityContext Authority(params ManifestationDefinition[] definitions)
    {
        var campaign = Campaign() with { Assets = new(Catalog: new(Manifestations: definitions)) };
        var inspected = CatalogGateRules.Inspect(campaign);
        Assert.True(inspected.IsSuccess, inspected.Error);
        var scope = VerifiedTalentContext.Scope(campaign, "npc", "fixture");
        return new(campaign, "npc", "fixture", inspected.Value!.Where(item => item.Entry.Key.Kind == CatalogDefinitionKind.Manifestation)
            .SelectMany(item => Enum.GetValues<CatalogGate>().Select(gate => new CatalogGateEvidence(item.Entry.Key, gate,
                CatalogGateState.Confirmed, "fixture", gate == CatalogGate.EligibilityAndKnowledge ? scope : null))).ToArray(),
            definitions.Select(item => new VerifiedCapabilityOffer(Pin(item), "fixture", true, true, true, true,
                RequirementsSatisfied: true)).ToArray(), new([]));
    }

    private static CandidateCapabilityResult Build(CandidateFoundation foundation, VerifiedCapabilityContext authority,
        CandidateResourcePreview resources, CandidateCapabilityChoice[] choices)
    {
        var result = CandidateCapabilityGeneration.Build(foundation, Equipment(foundation), resources,
            new(choices), authority, CandidateAttributeGenerationTests.Seed(), "fixture", 0);
        Assert.True(result.IsSuccess, result.Error);
        return Assert.IsType<CandidateCapabilityResult>(result.Value);
    }
}
