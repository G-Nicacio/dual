using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class CatalogGateTests
{
    private static readonly CatalogDefinitionKey Key = new(CatalogDefinitionKind.Manifestation, "fixture", "test-1", Guid.NewGuid(), new string('A', 64));
    private static CatalogInventoryEntry Entry() => new(Key, "fixture", CatalogGateState.Confirmed, true);
    private static CatalogGateEvidence[] Evidence() => Enum.GetValues<CatalogGate>().Select(g => new CatalogGateEvidence(Key, g,
        CatalogGateState.Confirmed, "synthetic evidence", g == CatalogGate.EligibilityAndKnowledge ? "fixture-context" : null)).ToArray();

    [Fact]
    public void VerifiedSourceAndStructureDoNotProveAnyGate()
    {
        var report = CatalogGateRules.Assess(Entry(), []);
        Assert.Equal(8, report.Gates.Count);
        Assert.All(report.Gates.Values, state => Assert.Equal(CatalogGateState.Unknown, state));
        Assert.False(report.HasAutomationEvidence);
        Assert.False(report.HasGenerationEvidence);
    }

    [Theory]
    [InlineData(CatalogGate.RecoveredSource)]
    [InlineData(CatalogGate.AuthorRule)]
    [InlineData(CatalogGate.PlaytestBaseline)]
    [InlineData(CatalogGate.CompleteParameters)]
    [InlineData(CatalogGate.TestedExecutor)]
    [InlineData(CatalogGate.EligibilityAndKnowledge)]
    [InlineData(CatalogGate.AutomaticUse)]
    [InlineData(CatalogGate.AutomaticGeneration)]
    public void EveryGateIsIndependentAndRequiredForItsScope(CatalogGate missing)
    {
        var report = CatalogGateRules.Assess(Entry(), Evidence().Where(e => e.Gate != missing), "fixture-context");
        Assert.Equal(CatalogGateState.Unknown, report.Gates[missing]);
        Assert.Equal(missing == CatalogGate.AutomaticGeneration, report.HasAutomationEvidence);
        Assert.False(report.HasGenerationEvidence);
        var complete = CatalogGateRules.Assess(Entry(), Evidence(), "fixture-context");
        Assert.True(complete.HasAutomationEvidence);
        Assert.True(complete.HasGenerationEvidence);
    }

    [Fact]
    public void EvidenceNeverTransfersAcrossDefinitionRevisionKindCampaignContentOrContext()
    {
        var evidence = Evidence();
        foreach (var key in new[] { Key with { Version = "test-2" }, Key with { Kind = CatalogDefinitionKind.Item }, Key with { Id = "other" },
            Key with { CampaignId = Guid.NewGuid() }, Key with { Fingerprint = new string('B', 64) } })
        {
            var report = CatalogGateRules.Assess(Entry() with { Key = key }, evidence, "fixture-context");
            Assert.All(report.Gates.Values, state => Assert.Equal(CatalogGateState.Unknown, state));
            Assert.False(report.HasAutomationEvidence);
        }
        foreach (var context in new string?[] { null, "other-context" })
        {
            var report = CatalogGateRules.Assess(Entry(), evidence, context);
            Assert.Equal(CatalogGateState.Unknown, report.Gates[CatalogGate.EligibilityAndKnowledge]);
            Assert.False(report.HasAutomationEvidence);
        }
    }

    [Fact]
    public void ContradictoryOrUnreferencedEvidenceFailsClosed()
    {
        var evidence = Evidence();
        var report = CatalogGateRules.Assess(Entry(), [.. evidence, evidence[0] with { State = CatalogGateState.Blocked }], "fixture-context");
        Assert.Equal(CatalogGateState.Blocked, report.Gates[evidence[0].Gate]);
        Assert.False(report.HasAutomationEvidence);
        report = CatalogGateRules.Assess(Entry(), evidence.Select(e => e with { Reference = "" }), "fixture-context");
        Assert.All(report.Gates.Values, state => Assert.Equal(CatalogGateState.Blocked, state));
        Assert.False(report.HasGenerationEvidence);
    }

    [Fact]
    public void ManualDraftInvalidStructureAndUnversionedEntriesCannotBeReady()
    {
        foreach (var entry in new[] { Entry() with { ManualOnly = true }, Entry() with { LegacyVerified = false },
            Entry() with { Structure = CatalogGateState.Blocked }, Entry() with { Structure = CatalogGateState.Unknown }, Entry() with { Key = Key with { Version = null } },
            Entry() with { Key = Key with { CampaignId = Guid.Empty } }, Entry() with { Key = Key with { Fingerprint = "" } } })
        {
            var report = CatalogGateRules.Assess(entry, Evidence().Select(e => e with { Key = entry.Key }), "fixture-context");
            Assert.False(report.HasAutomationEvidence);
            Assert.False(report.HasGenerationEvidence);
        }
    }

    private static CampaignState Fixture() => new(Guid.NewGuid(), "Fixture", 0, [], [], [], [], [], [], [], [], [],
        TalentCatalog: [new("talent", "Talento sintético", "fixture", 1, 1, [], "Descrição", "fixture", "test-1", true, true)],
        Assets: new(Catalog: new(Items: [new("item", "test-1", "Item sintético", ItemKind.Tool, "fixture", true, MaximumIntegrity: 100)],
            Manifestations: [new("fixture", "test-1", "Manifestação sintética", "", "", ManifestationCategory.Special,
                new(EntityKind.Character), new([], Eligible: true, Known: true), new(ActivationKind.Active), new(), new(), [], "fixture", true)],
            Properties: [new("property", "test-1", "Propriedade sintética", PropertyType.Number, "", [EntityKind.Character], EraseBehavior.Unavailable, "fixture")])));

    [Fact]
    public void InspectionUsesExistingCatalogsWithoutMutatingOrEnablingThem()
    {
        var state = Fixture();
        var before = JsonSerializer.Serialize(state);
        var result = CatalogGateRules.Inspect(state);
        Assert.True(result.IsSuccess, result.Error);
        var reports = result.Value!;
        Assert.Equal(SheetCatalog.Masteries.Length + RacialKnowledgeRules.Masteries.Count() + 4, reports.Length);
        Assert.All(reports, r =>
        {
            Assert.False(r.HasAutomationEvidence);
            Assert.False(r.HasGenerationEvidence);
            Assert.All(r.Gates.Values, gate => Assert.Equal(CatalogGateState.Unknown, gate));
        });
        Assert.All(reports.Where(r => r.Entry.Key.Kind == CatalogDefinitionKind.Mastery), r =>
        {
            Assert.Null(r.Entry.Key.Version);
            Assert.Equal(CatalogGateState.Unknown, r.Entry.Structure);
        });
        Assert.Equal(before, JsonSerializer.Serialize(state));
        var original = reports.Single(r => r.Entry.Key.Kind == CatalogDefinitionKind.Talent).Entry.Key;
        var changed = CatalogGateRules.Inspect(state with { TalentCatalog = [state.TalentCatalog![0] with { Description = "Outra descrição" }] });
        Assert.True(changed.IsSuccess, changed.Error);
        Assert.NotEqual(original.Fingerprint, changed.Value!.Single(r => r.Entry.Key.Kind == CatalogDefinitionKind.Talent).Entry.Key.Fingerprint);
    }

    [Fact]
    public void InspectionRejectsInvalidExistingReferencesDuplicatesAndMissingSource()
    {
        var state = Fixture();
        var talent = state.TalentCatalog![0];
        Assert.False(CatalogGateRules.Inspect(state with { TalentCatalog = [talent, talent] }).IsSuccess);
        Assert.False(CatalogGateRules.Inspect(state with { TalentCatalog = [talent with { Prerequisites = ["absent"] }] }).IsSuccess);
        Assert.False(CatalogGateRules.Inspect(state with { TalentCatalog = [talent with { Source = "" }] }).IsSuccess);
        var assets = state.Assets!;
        var catalog = assets.Catalog!;
        var manifestation = catalog.Manifestations![0];
        Assert.False(CatalogGateRules.Inspect(state with
        {
            Assets = assets with
            {
                Catalog = catalog with
                { Manifestations = [manifestation with { InheritsId = "absent", InheritsVersion = "test-1" }] }
            }
        }).IsSuccess);
        Assert.False(CatalogGateRules.Inspect(state with
        {
            Assets = assets with
            {
                Catalog = catalog with
                { Manifestations = [manifestation with { Category = (ManifestationCategory)999 }] }
            }
        }).IsSuccess);
    }
}
