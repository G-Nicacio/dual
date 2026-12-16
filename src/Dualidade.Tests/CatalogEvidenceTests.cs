using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class CatalogEvidenceTests
{
    private static CampaignState Fixture() => new(Guid.NewGuid(), "Fixture", 7, [],
        [new(Guid.NewGuid(), "A", "", "", "", false, null, Sheet: SheetRules.Create() with { HistoricalClass = CharacterClass.Supernatural }),
            new(Guid.NewGuid(), "B", "", "", "", false, null, Sheet: SheetRules.Create())],
        [], [], [], [], [], [], [],
        TalentCatalog: [new("talent", "Rascunho", "fixture", 1, 1, [], "Descrição", "fixture", "test-1", false, false,
            TypedPrerequisites: [new(TalentRequirementKind.CharacterClass, "Sobrenatural", "fixture", CharacterClass.Supernatural),
                new(TalentRequirementKind.LearnedCapability, "Capacidade aprendida", "fixture", CapabilityName: "fixture"),
                new(TalentRequirementKind.UnspecifiedCapability, "Capacidade", "fixture", CapabilityName: "fixture")])],
        Assets: new(Catalog: new(Manifestations: [new("fixture", "test-1", "fixture", "", "", ManifestationCategory.Special,
            new(EntityKind.Character), new([], Eligible: true, Known: true), new(ActivationKind.Active), new(), new(), [], "fixture", true)])));

    private static CatalogDefinitionKey Key(CampaignState state, CatalogDefinitionKind kind) =>
        CatalogGateRules.Inspect(state).Value!.Single(r => r.Entry.Key.Kind == kind).Entry.Key;
    private static CatalogGateEvidence Evidence(CampaignState state) =>
        new(Key(state, CatalogDefinitionKind.Talent), CatalogGate.RecoveredSource, CatalogGateState.Confirmed, "synthetic source");
    private static CatalogRequirementBinding Binding(CampaignState state) =>
        new(Key(state, CatalogDefinitionKind.Talent), 1, Key(state, CatalogDefinitionKind.Manifestation), "synthetic reviewed link");
    private static CatalogRequirementReport Requirements(CampaignState state, int character, params CatalogRequirementBinding[] bindings)
    {
        var result = CatalogEvidenceRules.InspectRequirements(state, state.Characters[character].Id, bindings);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    [Fact]
    public void StaticEvidenceDoesNotAuthorizeUse()
    {
        var state = Fixture();
        var before = JsonSerializer.Serialize(state);
        var evidence = Evidence(state);
        var result = CatalogEvidenceRules.Inspect(state, [evidence]);
        Assert.True(result.IsSuccess, result.Error);
        var reports = result.Value!;
        var talent = reports.Single(r => r.Entry.Key == evidence.Key);
        Assert.Equal(CatalogGateState.Confirmed, talent.Gates[CatalogGate.RecoveredSource]);
        Assert.Equal(CatalogGateState.Unknown, talent.Gates[CatalogGate.AuthorRule]);
        Assert.Equal(CatalogGateState.Unknown, talent.Gates[CatalogGate.PlaytestBaseline]);
        Assert.Equal(CatalogGateState.Unknown, talent.Gates[CatalogGate.EligibilityAndKnowledge]);
        Assert.Equal(CatalogGateState.Blocked, talent.Gates[CatalogGate.AutomaticUse]);
        Assert.Equal(CatalogGateState.Blocked, talent.Gates[CatalogGate.AutomaticGeneration]);
        Assert.All(reports, r => Assert.False(r.HasAutomationEvidence || r.HasGenerationEvidence));
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Theory]
    [InlineData(CatalogGate.EligibilityAndKnowledge)]
    [InlineData(CatalogGate.AutomaticUse)]
    [InlineData(CatalogGate.AutomaticGeneration)]
    [InlineData((CatalogGate)99)]
    public void RegistryRejectsPrematureClaims(CatalogGate gate)
    {
        var state = Fixture();
        Assert.Equal("invalid_catalog_evidence", CatalogEvidenceRules.Inspect(state, [Evidence(state) with { Gate = gate }]).Error);
    }

    [Fact]
    public void RegistryRejectsMalformedOrForeignEvidence()
    {
        var state = Fixture();
        var e = Evidence(state);
        foreach (var invalid in new[] { e with { Reference = "" }, e with { Context = "forged" },
            e with { State = CatalogGateState.Unknown }, e with { Key = e.Key with { CampaignId = Guid.NewGuid() } } })
            Assert.Equal("invalid_catalog_evidence", CatalogEvidenceRules.Inspect(state, [invalid]).Error);
    }

    [Fact]
    public void DuplicateAndChangedContentNeverInheritApproval()
    {
        var state = Fixture();
        var e = Evidence(state);
        var duplicate = CatalogEvidenceRules.Inspect(state, [e, e]).Value!.Single(r => r.Entry.Key == e.Key);
        Assert.Equal(CatalogGateState.Blocked, duplicate.Gates[e.Gate]);
        var revised = state with { TalentCatalog = [state.TalentCatalog![0] with { Description = "Novo conteúdo" }] };
        var report = CatalogEvidenceRules.Inspect(revised, [e]).Value!.Single(r => r.Entry.Key.Kind == CatalogDefinitionKind.Talent);
        Assert.Equal(CatalogGateState.Unknown, report.Gates[e.Gate]);
    }

    [Fact]
    public void RequirementsUseActualCharacterAndHistoricalClass()
    {
        var state = Fixture();
        var before = JsonSerializer.Serialize(state);
        var a = Requirements(state, 0);
        var b = Requirements(state, 1);
        Assert.Equal(state.Id, a.CampaignId);
        Assert.Equal(state.Revision, a.Revision);
        Assert.NotEqual(a.CharacterId, b.CharacterId);
        Assert.Equal(TalentRequirementState.Satisfied, a.Requirements[0].State);
        Assert.Equal(TalentRequirementState.Unsatisfied, b.Requirements[0].State);
        Assert.Equal(TalentRequirementDiagnostic.BindingMissing, a.Requirements[1].Diagnostic);
        Assert.Equal(TalentRequirementDiagnostic.SemanticsPending, a.Requirements[2].Diagnostic);
        Assert.False(SheetCatalog.IsPublishedTalent(state.TalentCatalog![0]));
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void ExplicitLinkAndGlobalFlagsDoNotProveLearning()
    {
        var state = Fixture();
        var binding = Binding(state);
        var report = Requirements(state, 0, binding).Requirements[1];
        Assert.Equal(binding.Capability, report.BoundCapability);
        Assert.Equal(TalentRequirementDiagnostic.LearningEvidencePending, report.Diagnostic);
        Assert.Equal(TalentRequirementState.Unknown, report.State);
        Assert.Equal(TalentRequirementState.Unknown, Requirements(state, 1, binding).Requirements[1].State);
    }

    [Fact]
    public void AmbiguousOrStaleBindingsRemainUnknown()
    {
        var state = Fixture();
        var b = Binding(state);
        Assert.Equal(TalentRequirementDiagnostic.BindingAmbiguous, Requirements(state, 0, b, b).Requirements[1].Diagnostic);
        var stale = b with { Capability = b.Capability with { Version = "obsolete" } };
        Assert.Equal(TalentRequirementDiagnostic.BindingTargetUnavailable, Requirements(state, 0, stale).Requirements[1].Diagnostic);
        stale = b with { Talent = b.Talent with { Fingerprint = new string('F', 64) } };
        Assert.Equal(TalentRequirementDiagnostic.BindingMissing, Requirements(state, 0, stale).Requirements[1].Diagnostic);
    }

    [Fact]
    public void InvalidBindingsAndUnknownCharactersAreRejected()
    {
        var state = Fixture();
        var b = Binding(state);
        foreach (var invalid in new[] { b with { RequirementIndex = -1 }, b with { RequirementIndex = 0 },
            b with { RequirementIndex = 2 }, b with { RequirementIndex = 3 }, b with { Reference = "" },
            b with { Capability = b.Capability with { Kind = CatalogDefinitionKind.Item } },
            b with { Capability = b.Capability with { CampaignId = Guid.NewGuid() } } })
            Assert.Equal("invalid_catalog_binding", CatalogEvidenceRules.InspectRequirements(state, state.Characters[0].Id, [invalid]).Error);
        Assert.Equal("character_not_found", CatalogEvidenceRules.InspectRequirements(state, Guid.NewGuid(), []).Error);
    }

    [Fact]
    public void MissingSheetRemainsUnknown()
    {
        var state = Fixture();
        state.Characters[0] = state.Characters[0] with { Sheet = null };
        Assert.All(Requirements(state, 0, Binding(state)).Requirements, r =>
        {
            Assert.Equal(TalentRequirementState.Unknown, r.State);
            Assert.Equal(TalentRequirementDiagnostic.CharacterSheetUnavailable, r.Diagnostic);
        });
    }
}
