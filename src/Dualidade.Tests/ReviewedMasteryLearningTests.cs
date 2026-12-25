using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class ReviewedMasteryLearningTests
{
    private static readonly Guid Actor = Guid.NewGuid();
    private static readonly string[] All = ["MT01", "MT02", "MT03", "MT04", "MT05"];

    private static CampaignState Fixture()
    {
        var definitions = ReviewedMasteryLearning.Definitions();
        var sheet = SheetRules.Create() with
        {
            Level = 6,
            Talents = definitions.Select(d => new TalentAcquisition(d.Id, d.Version, d.Cost)).ToArray(),
            Masteries = [new("short-blades", 2, 19, 2)]
        };
        return new CampaignState(Guid.NewGuid(), "Laboratory", 0, [], [new(Actor, "Fixture", "", "", "", false, null, Sheet: sheet)], [], [], [], [], [], [], [], Timeline: new()) with
        {
            TalentCatalog = definitions,
            TalentRevisionHistory = [],
            TalentExecutorAuthorizations = definitions.Select(d => new TalentExecutorAuthorization(new(d.Id, d.Version),
                TalentExecutorRules.Fingerprint(d), Actor, "Synthetic laboratory evidence")).ToArray()
        };
    }

    private static SheetState Sheet(CampaignState state) => state.Characters.Single().Sheet!;
    private static string[] Active(CampaignState state) => ReviewedMasteryLearning.ActiveIds(state, Sheet(state));

    [Theory]
    [InlineData("MT01", "Aprendiz Dedicado", 48098, 15, "")]
    [InlineData("MT02", "Assimilação Rápida", 48099, 15, "MT01")]
    [InlineData("MT03", "Conhecimento Transferível", 48100, 7, "MT01")]
    [InlineData("MT04", "Estudo Metódico", 48101, 25, "MT02")]
    [InlineData("MT05", "Polímata", 48102, 25, "MT03,MT04")]
    public void ExactDocumentaryRevisionsRemainUnpublishable(string id, string name, int line, int value, string prerequisites)
    {
        var state = Fixture();
        var definition = state.TalentCatalog!.Single(d => d.Id == id);
        Assert.Equal(name, definition.Name);
        Assert.Equal("Mental", definition.Category);
        Assert.Equal(1, definition.Cost);
        Assert.Equal(prerequisites.Split(',', StringSplitOptions.RemoveEmptyEntries), definition.Prerequisites);
        Assert.Equal($"C{line} SHA256:{ReviewedStarterTalents.SourceHash}", definition.Source);
        Assert.Equal(ReviewedMasteryLearning.Version, definition.Version);
        Assert.Equal<decimal?>(value, Assert.Single(definition.Effects!).Value);
        Assert.True(ReviewedMasteryLearning.IsExact(definition));
        Assert.False(SheetCatalog.IsPublishedTalent(definition));
        Assert.False(SheetCatalog.ValidateStandaloneTalent(definition).IsSuccess);
        Assert.False(SheetCatalog.ValidateTalents(state.TalentCatalog!).IsSuccess);
        Assert.False(SheetCatalog.PrepareImport(state with { TalentCatalog = [], Characters = [] }, state.TalentCatalog!).IsSuccess);
        Assert.True(TalentExecutorRules.NeedsAuthorization(definition));
        Assert.False(TalentExecutorRules.Authorized(state, definition));
        Assert.False(TalentExecutorRules.SetAuthorization(state, new(id, definition.Version), Actor, "Test", true).IsSuccess);
        Assert.DoesNotContain(TalentExecutorRules.ExecutableRevisions(state), d => d.Id == id);
        Assert.DoesNotContain(ReviewedStarterTalents.Policies(state), p => p.Definition.Id == id);
        Assert.DoesNotContain(Dualidade.Rules.Generation.ReviewedEnergyGenerationPilot.Policies(state), p => p.Definition.Id == id);
        Assert.False(CatalogGateRules.Inspect(state).IsSuccess);
    }

    [Fact]
    public void CompleteSyntheticClosureDoesNotChangeStateOrLaboratoryQuote()
    {
        var state = Fixture();
        var before = JsonSerializer.Serialize(state);
        var input = new MasteryLearningInput("short-blades", 2, 10, MasteryLearningOrigin.NaturalFormalTraining, [new("other", 5)]);
        var quote = MasteryLearningLaboratory.Quote(input).Value!;
        Assert.Equal(All, Active(state));
        Assert.Equal(quote, MasteryLearningLaboratory.Quote(input).Value);
        Assert.Equal<decimal?>(.25m, quote.TransferFraction);
        Assert.Equal<decimal?>(2.5m, quote.TransferIncrement);
        Assert.Equal(before, JsonSerializer.Serialize(state));
        Assert.Equal(new MasteryProgress("short-blades", 2, 19, 2), Assert.Single(Sheet(state).Masteries));
    }

    [Theory]
    [InlineData("MT01", "")]
    [InlineData("MT02", "MT01,MT03")]
    [InlineData("MT03", "MT01,MT02,MT04")]
    [InlineData("MT04", "MT01,MT02,MT03")]
    [InlineData("MT05", "MT01,MT02,MT03,MT04")]
    public void RevokedAuthorizationInvalidatesTransitiveDescendants(string id, string remaining)
    {
        var state = Fixture();
        var revoked = state with { TalentExecutorAuthorizations = state.TalentExecutorAuthorizations!.Where(a => a.Definition.Id != id).ToArray() };
        Assert.Equal(remaining.Split(',', StringSplitOptions.RemoveEmptyEntries), Active(revoked));
        Assert.Equal(All, Active(state));
    }

    [Theory]
    [InlineData("MT01", "")]
    [InlineData("MT02", "MT01,MT03")]
    [InlineData("MT03", "MT01,MT02,MT04")]
    [InlineData("MT04", "MT01,MT02,MT03")]
    [InlineData("MT05", "MT01,MT02,MT03,MT04")]
    public void MissingAcquisitionInvalidatesTransitiveDescendants(string id, string remaining)
    {
        var state = Fixture();
        var sheet = Sheet(state);
        Assert.Equal(remaining.Split(',', StringSplitOptions.RemoveEmptyEntries), ReviewedMasteryLearning.ActiveIds(state,
            sheet with { Talents = sheet.Talents.Where(t => t.DefinitionId != id).ToArray() }));
    }

    [Theory]
    [InlineData("cost")]
    [InlineData("version")]
    [InlineData("duplicate")]
    [InlineData("metadata")]
    public void IncorrectAcquisitionCannotEnableRoot(string alteration)
    {
        var state = Fixture();
        var sheet = Sheet(state);
        var root = sheet.Talents.Single(t => t.DefinitionId == "MT01");
        var rest = sheet.Talents.Where(t => t != root).ToArray();
        TalentAcquisition[] changed = alteration switch
        {
            "cost" => [.. rest, root with { Cost = 2 }],
            "version" => [.. rest, root with { Version = "other" }],
            "duplicate" => [.. sheet.Talents, root],
            _ => [.. rest, root with { BudgetPotential = 1 }]
        };
        Assert.Empty(ReviewedMasteryLearning.ActiveIds(state, sheet with { Talents = changed }));
    }

    [Theory]
    [InlineData("fingerprint")]
    [InlineData("duplicate")]
    [InlineData("actor")]
    [InlineData("reason")]
    [InlineData("legacy")]
    public void IncorrectAuthorityCannotEnableRoot(string alteration)
    {
        var state = Fixture();
        var approvals = state.TalentExecutorAuthorizations!;
        var root = approvals.Single(a => a.Definition.Id == "MT01");
        var rest = approvals.Where(a => a != root).ToArray();
        TalentExecutorAuthorization[]? changed = alteration switch
        {
            "fingerprint" => [.. rest, root with { Fingerprint = "other" }],
            "duplicate" => [.. approvals, root],
            "actor" => [.. rest, root with { ActorId = null }],
            "reason" => [.. rest, root with { Reason = " " }],
            _ => null
        };
        Assert.Empty(Active(state with { TalentExecutorAuthorizations = changed }));
    }

    [Theory]
    [InlineData("description")]
    [InlineData("value")]
    [InlineData("prerequisite")]
    [InlineData("duplicate")]
    [InlineData("history")]
    [InlineData("history-only")]
    public void IncorrectCurrentDefinitionCannotEnableRoot(string alteration)
    {
        var state = Fixture();
        var catalog = state.TalentCatalog!;
        var root = catalog.Single(d => d.Id == "MT01");
        var rest = catalog.Where(d => d != root).ToArray();
        var changed = alteration switch
        {
            "description" => state with { TalentCatalog = [.. rest, root with { Description = "other" }] },
            "value" => state with { TalentCatalog = [.. rest, root with { Effects = [new(TalentEffectKind.ReviewedMasteryLearning, root.Description, 99)] }] },
            "prerequisite" => state with { TalentCatalog = [.. rest, root with { Prerequisites = ["MT05"] }] },
            "duplicate" => state with { TalentCatalog = [.. catalog, root] },
            "history" => state with { TalentRevisionHistory = [root with { Description = "other" }] },
            _ => state with { TalentCatalog = rest, TalentRevisionHistory = [root] }
        };
        Assert.Empty(Active(changed));
    }

    [Fact]
    public void HistoricalStagingVersionStaysReservedAndCannotAuthorizeCorrectedRevision()
    {
        var state = Fixture();
        var current = state.TalentCatalog!;
        var root = current.Single(d => d.Id == "MT01");
        var old = root with { Version = "g09-mastery-learning-1", Category = "Maestrias" };
        var disguised = old with { Id = "other", Public = true, Effects = [] };
        Assert.True(ReviewedMasteryLearning.ReservedRevision(old));
        Assert.True(ReviewedMasteryLearning.ReservedRevision(disguised));
        Assert.False(ReviewedMasteryLearning.IsExact(old));
        Assert.False(SheetCatalog.IsPublishedTalent(disguised));
        Assert.False(SheetCatalog.ValidateStandaloneTalent(disguised).IsSuccess);
        Assert.False(TalentExecutorRules.Authorized(state, disguised));
        var historical = state with { TalentCatalog = current.Select(d => d.Id == "MT01" ? old : d).ToArray() };
        Assert.Empty(Active(historical));
        var sheet = Sheet(state);
        var acquiredOld = sheet with
        {
            Talents = sheet.Talents.Select(t => t.DefinitionId == "MT01" ? t with { Version = old.Version } : t).ToArray()
        };
        Assert.Empty(ReviewedMasteryLearning.ActiveIds(state, acquiredOld));
    }

    [Fact]
    public void ReservedVersionAndEffectCannotBeLaunderedIntoOperationalCatalogue()
    {
        var state = Fixture();
        var root = state.TalentCatalog![0];
        TalentDefinition[] changes =
        [
            root with { Public = true },
            root with { Id = "other", Effects = [] },
            root with { Id = "other", Version = "other", Public = true },
            root with { Effects = [new(TalentEffectKind.Manual, "other")] }
        ];
        foreach (var altered in changes)
        {
            Assert.True(ReviewedMasteryLearning.ReservedRevision(altered));
            Assert.False(ReviewedMasteryLearning.IsExact(altered));
            Assert.False(SheetCatalog.IsPublishedTalent(altered));
            Assert.False(SheetCatalog.ValidateStandaloneTalent(altered).IsSuccess);
            Assert.False(TalentExecutorRules.Authorized(state, altered));
        }
    }
}
