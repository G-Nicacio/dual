using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using static Dualidade.Tests.CandidateTalentEligibilityTests;

namespace Dualidade.Tests;

public sealed class CandidateEnergyProspectiveTests
{
    private static CampaignState State()
    {
        var definitions = ReviewedEnergyFlow.Definitions();
        return Campaign(definitions) with
        {
            TalentExecutorAuthorizations = definitions.Select(d => new TalentExecutorAuthorization(new(d.Id, d.Version),
                TalentExecutorRules.Fingerprint(d), Guid.NewGuid(), "synthetic prospective fixture")).ToArray()
        };
    }

    private static CandidateMasteries Mastery()
    {
        var attributes = CandidateAttributeGenerationTests.Value(CandidateAttributeGenerationTests.Build(new(1, FixedEnergyStock: 100000)));
        var skills = CandidateSkillGenerationTests.Value(CandidateSkillGenerationTests.Build(new(), attributes: attributes));
        return CandidateMasteryGenerationTests.Value(CandidateMasteryGenerationTests.Build(new(), skills: skills));
    }

    private static ReviewedTalentGenerationPolicy[] Policies(CampaignState state) => (state.TalentCatalog ?? []).Select(d =>
    {
        var key = new CatalogDefinitionKey(CatalogDefinitionKind.Talent, d.Id, d.Version, state.Id, TalentExecutorRules.Fingerprint(d));
        return new ReviewedTalentGenerationPolicy(key, Enum.GetValues<CatalogGate>().Where(g => g != CatalogGate.EligibilityAndKnowledge)
            .Select(g => new CatalogGateEvidence(key, g, CatalogGateState.Confirmed, "synthetic prospective fixture")).ToArray(), 1, 6, "fixture");
    }).ToArray();

    private static CampaignState Revoke(CampaignState state, string id) => state with
    {
        TalentExecutorAuthorizations = state.TalentExecutorAuthorizations!.Where(a => a.Definition.Id != id).ToArray()
    };

    private static CandidateFoundation Foundation(CampaignState state, CandidateMasteries mastery)
    {
        var context = CandidateTalentAuthority.ResolveProspectiveEnergy(state, mastery, Policies(state));
        Assert.True(context.IsSuccess, context.Error);
        var talent = CandidateTalentGeneration.Build(mastery, new(), context.Value!);
        Assert.Equal(FiniteSearchStatus.ValidDomain, talent.Status);
        var foundation = CandidateFoundation.Bind(mastery, talent.Build!);
        Assert.True(foundation.IsSuccess, foundation.Error);
        return foundation.Value!;
    }

    private static CandidateEquipmentResult Equipment(CampaignState state, CandidateFoundation foundation)
    {
        var equipment = CandidateEquipmentGeneration.Build(foundation, new([]), new(state, "npc", "fixture", [], [], 2),
            CandidateAttributeGenerationTests.Seed(), "fixture", 0);
        Assert.True(equipment.IsSuccess, equipment.Error);
        return equipment.Value!;
    }

    private static CandidateBuildPreview Preview(CampaignState state, CandidateFoundation foundation)
    {
        var preview = CandidateBuildPreviewRules.Assemble(foundation, Equipment(state, foundation), new(), new([]),
            new(state, "npc", "fixture", [], []), CandidateAttributeGenerationTests.Seed(), "fixture", 0);
        Assert.True(preview.IsSuccess, preview.Error);
        return preview.Value!;
    }

    [Fact]
    public void ExplicitExperimentUsesActualBudgetAndStillAnswersToTheMasteryCatalog()
    {
        var state = State();
        var mastery = Mastery();
        var before = JsonSerializer.Serialize(state);
        Assert.True(CatalogGateRules.Inspect(state).IsSuccess);
        var ordinaryContext = CandidateTalentAuthority.Resolve(state, mastery, Policies(state));
        Assert.True(ordinaryContext.IsSuccess, ordinaryContext.Error);
        Assert.Empty(ordinaryContext.Value!.Evidence);
        Assert.NotEqual(FiniteSearchStatus.ValidDomain, CandidateTalentGeneration.Build(mastery, new(), ordinaryContext.Value!).Status);
        var foundation = Foundation(state, mastery);
        Assert.Equal(4, foundation.Talents.Budget);
        Assert.Equal(new[] { "EN06", "EN07", "EN08", "EN09" }, foundation.Talents.Talents.Select(t => t.Acquisition.DefinitionId).Order(StringComparer.Ordinal));
        var preview = Preview(state, foundation);
        Assert.Equal(foundation.Talents.Energy, preview.Resources.Energy);
        var ordinaryState = Campaign(Node("complete", 4));
        var ordinary = CandidateTalentGeneration.Build(mastery, new(), Context(ordinaryState)).Build;
        Assert.NotNull(ordinary);
        var conventional = ordinary!.Energy!;
        Assert.Equal(conventional with { Limit = decimal.Floor(conventional.Limit * 1.35m) }, preview.Resources.Energy);
        Assert.Equal(preview.Resources.Energy!.Reserve, preview.Resources.CurrentEnergy);
        Assert.True(CandidateReplaySeal.Capture(preview, state.Id, state.Revision, "npc", state).IsSuccess);
        // O talento autorizado já não barra a ficha (diretriz de 27/12). O que a barra aqui é o catálogo de maestria da fixture.
        Assert.Equal("generation_materialization_mastery_changed", CandidateCanonicalSheet.Materialize(preview, state, "npc").Error);
        Assert.True(SheetCatalog.PrepareImport(state, state.TalentCatalog!).IsSuccess);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void ManualEnergyCatalogCannotSupplyOrdinaryGenerationEvenWithCompleteClaimedEvidence()
    {
        var state = State();
        state = state with { TalentCatalog = [.. state.TalentCatalog!, Node("complete", 4)] };
        var mastery = Mastery();
        var ordinary = CandidateTalentAuthority.Resolve(state, mastery, Policies(state));
        Assert.True(ordinary.IsSuccess, ordinary.Error);
        var context = ordinary.Value!;
        Assert.NotEmpty(context.Evidence);
        Assert.All(context.Evidence, e => Assert.Equal("complete", e.Key.Id));
        var scope = VerifiedTalentContext.Scope(state, context.CandidateId, context.EligibilityContext);
        var claimed = context with
        {
            Evidence = [.. context.Evidence, .. Policies(state).Where(p => p.Definition.Id != "complete")
                .SelectMany(p => p.StaticEvidence.Append(new(p.Definition, CatalogGate.EligibilityAndKnowledge,
                    CatalogGateState.Confirmed, "fixture claim", scope)))]
        };
        var inspected = CandidateTalentEligibility.Inspect(mastery, new(), claimed);
        Assert.True(inspected.IsSuccess, inspected.Error);
        var energy = inspected.Value!.Talents.Where(t => t.Pin.Version == ReviewedEnergyFlow.Version).ToArray();
        Assert.Equal(4, energy.Length);
        Assert.All(energy, talent =>
        {
            Assert.False(talent.Eligible);
            Assert.Equal(CatalogGateState.Blocked, talent.Gates[CatalogGate.AutomaticGeneration]);
            Assert.Contains("talent_energy_generation_not_promoted", talent.Diagnostics);
        });
        var result = CandidateTalentGeneration.Build(mastery, new(), claimed);
        Assert.Equal(FiniteSearchStatus.ValidDomain, result.Status);
        Assert.Equal("complete", Assert.Single(result.Build!.Talents).Acquisition.DefinitionId);
        var history = claimed with
        {
            History = [new(new("EN06", ReviewedEnergyFlow.Version, 1), "fixture")]
        };
        Assert.Equal("candidate_energy_generation_not_promoted", CandidateTalentEligibility.Inspect(mastery, new(), history).Error);
    }

    [Fact]
    public void ExperimentalCandidateWithoutEnergyTalentStillCannotMaterialize()
    {
        var state = State();
        state = state with { TalentCatalog = [.. state.TalentCatalog!, Node("complete", 4)] };
        var mastery = Mastery();
        var context = CandidateTalentAuthority.ResolveProspectiveEnergy(state, mastery, Policies(state));
        Assert.True(context.IsSuccess, context.Error);
        var recipe = new CandidateTalentRecipe(new Dictionary<string, TalentPreference>
        {
            ["complete"] = new(CandidateTalentPreference.Required),
            ["EN06"] = new(CandidateTalentPreference.Excluded),
            ["EN07"] = new(CandidateTalentPreference.Excluded),
            ["EN08"] = new(CandidateTalentPreference.Excluded),
            ["EN09"] = new(CandidateTalentPreference.Excluded)
        });
        var talents = CandidateTalentGeneration.Build(mastery, recipe, context.Value!);
        Assert.Equal(FiniteSearchStatus.ValidDomain, talents.Status);
        Assert.Equal("complete", Assert.Single(talents.Build!.Talents).Acquisition.DefinitionId);
        var foundation = CandidateFoundation.Bind(mastery, talents.Build!);
        Assert.True(foundation.IsSuccess, foundation.Error);
        var preview = Preview(state, foundation.Value!);
        Assert.True(CandidateReplaySeal.Capture(preview, state.Id, state.Revision, "npc", state).IsSuccess);
        Assert.Equal("candidate_energy_authority_changed", CandidateReplaySeal.Capture(preview, state.Id, state.Revision, "npc").Error);
        // O talento autorizado já não barra a ficha (diretriz de 27/12). O que a barra aqui é o catálogo de maestria da fixture.
        Assert.Equal("generation_materialization_mastery_changed", CandidateCanonicalSheet.Materialize(preview, state, "npc").Error);
    }

    [Theory]
    [InlineData("EN06")]
    [InlineData("EN07")]
    [InlineData("EN08")]
    [InlineData("EN09")]
    public void RevocationInvalidatesResourceAndSealEvenWithoutRevisionChange(string id)
    {
        var state = State();
        var foundation = Foundation(state, Mastery());
        var preview = Preview(state, foundation);
        var revoked = Revoke(state, id);
        Assert.Equal("candidate_energy_authority_changed", CandidateReplaySeal.Capture(preview, state.Id, state.Revision, "npc", revoked).Error);
        Assert.Equal("candidate_energy_authority_changed", CandidateResourceInitialization.Initialize(foundation, new(),
            CandidateAttributeGenerationTests.Seed(), "fixture", 0, null, revoked).Error);
        var context = CandidateTalentAuthority.ResolveProspectiveEnergy(revoked, foundation.Masteries, Policies(revoked));
        Assert.True(context.IsSuccess, context.Error);
        Assert.NotEqual(FiniteSearchStatus.ValidDomain, CandidateTalentGeneration.Build(foundation.Masteries, new(), context.Value!).Status);
    }

    [Fact]
    public void SealIsRepeatableAndRequiresFreshAuthorityButOrdinarySealIsUnchanged()
    {
        var state = State();
        var mastery = Mastery();
        var first = Preview(state, Foundation(state, mastery));
        var second = Preview(state, Foundation(state, mastery));
        var seal = CandidateReplaySeal.Capture(first, state.Id, state.Revision, "npc", state);
        Assert.True(seal.IsSuccess, seal.Error);
        Assert.Equal(seal.Value, CandidateReplaySeal.Capture(second, state.Id, state.Revision, "npc", state).Value);
        Assert.Equal("candidate_energy_authority_changed", CandidateReplaySeal.Capture(first, state.Id, state.Revision, "npc").Error);
        var ordinary = CandidateRefinementTests.Make(1);
        var regularState = Campaign(Node("complete", 4));
        var legacy = CandidateReplaySeal.Capture(ordinary, regularState.Id, regularState.Revision, "npc");
        Assert.True(legacy.IsSuccess, legacy.Error);
        Assert.Equal(legacy.Value, CandidateReplaySeal.Capture(ordinary, regularState.Id, regularState.Revision, "npc", regularState).Value);
    }

    [Fact]
    public void AlteredRevisionAndMissingEvidenceCannotEnterProspectiveGeneration()
    {
        var state = State();
        var mastery = Mastery();
        var altered = state with { TalentCatalog = state.TalentCatalog!.Select(d => d.Id == "EN08" ? d with { Description = "altered" } : d).ToArray() };
        Assert.False(CandidateTalentAuthority.ResolveProspectiveEnergy(altered, mastery, Policies(altered)).IsSuccess);
        var preview = Preview(state, Foundation(state, mastery));
        var duplicate = state with { TalentExecutorAuthorizations = [.. state.TalentExecutorAuthorizations!, state.TalentExecutorAuthorizations![0]] };
        Assert.Equal("candidate_energy_authority_changed", CandidateReplaySeal.Capture(preview, state.Id, state.Revision, "npc", duplicate).Error);
        Assert.Equal("candidate_energy_authority_changed", CandidateReplaySeal.Capture(preview, state.Id, state.Revision, "npc", altered).Error);
        var context = CandidateTalentAuthority.ResolveProspectiveEnergy(state, mastery, Policies(state).Where(p => p.Definition.Id != "EN08").ToArray());
        Assert.True(context.IsSuccess, context.Error);
        Assert.NotEqual(FiniteSearchStatus.ValidDomain, CandidateTalentGeneration.Build(mastery, new(), context.Value!).Status);
    }
}
