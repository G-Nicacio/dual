using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class GenerationCompositeTests
{
    private static readonly Guid Master = Guid.NewGuid();
    private static CampaignState State() => CandidateTalentEligibilityTests.Campaign() with { Revision = 7, Members = [new(Master, CampaignRole.GameMaster)] };
    private static readonly GenerationTemplateRecipe Base = new(2, 1, 10000, .25m, 0, [], []);
    // Mínimo que nenhum orçamento desta faixa alcança: a parte falha sempre, seja qual for a seed.
    private static readonly GenerationTemplateRecipe Impossible = Base with { Limits = new([new(AttributeKind.Strength, Minimum: 5000)]) };
    private const string Infeasible = "generation_quick_limits_infeasible";
    private static GenerationCompositeRequest Request(params GenerationCompositeGroup[] groups) => new(7, "42", groups);
    private static GenerationCompositeResult Build(params GenerationCompositeGroup[] groups)
    {
        var built = GenerationComposites.Build(State(), Master, Request(groups));
        Assert.True(built.IsSuccess, built.Error);
        return built.Value!;
    }
    private static string Text<T>(T value) => JsonSerializer.Serialize(value);
    private static GenerationQuickRequest Ordinary(GenerationQuickResult preview) => new(preview.CampaignRevision, preview.Seed, preview.Candidates.Length, preview.Level,
        preview.Potential, preview.EnergyStock, preview.Variability, preview.Specialization, preview.Primary, preview.Secondary, SkillPriorities: preview.SkillPriorities,
        MasteryPriorities: preview.MasteryPriorities, Genetics: preview.Genetics, OriginPreset: preview.OriginPreset, Limits: preview.Limits, LevelChoices: preview.LevelChoices);

    [Fact]
    public void ExactCountsAlwaysHoldWhileWeightsOnlyInfluenceTheDraw()
    {
        var weighted = Base with { LevelChoices = [new(1, 1), new(3, 1)] };
        var seen = new HashSet<int>();
        for (var seed = 0; seed < 30; seed++)
        {
            var built = GenerationComposites.Build(State(), Master, new(7, seed.ToString(), [new("Exato", 5, weighted, [new(3, 2), new(1, 3)]), new("Por peso", 5, weighted)])).Value!;
            var exact = built.Groups[0];
            Assert.Equal((5, 5), (exact.Requested, exact.Generated));
            Assert.Equal([(1, 3), (3, 2)], exact.Parts.Select(part => (part.Level!.Value, part.Preview!.Candidates.Length)));
            // Cota exata não sobra como sorteio: o nível é o da parte, sem escolha por peso.
            Assert.All(exact.Parts, part => Assert.Equal((part.Level, true), (part.Preview!.Level, part.Preview.LevelChoices is null)));
            seen.Add(Assert.Single(built.Groups[1].Parts).Preview!.Candidates.Count(row => row.Level == 1));
        }
        Assert.True(seen.Count > 2, "O sorteio por peso deveria variar entre seeds.");
        var potentials = Build(new GenerationCompositeGroup("Dons", 4, Base with { Genetics = new([new(.5m, 1)], new(500, 1500)) }, Potentials: [new(2.0m, 1), new(.5m, 3)]));
        Assert.Equal([(.5m, 3), (2m, 1)], potentials.Groups[0].Parts.Select(part => (part.Potential!.Value, part.Preview!.Candidates.Length)));
        // A faixa de estoque continua sorteada: a cota é só do Potencial.
        Assert.All(potentials.Groups[0].Parts, part => Assert.Equal((null, new GenerationQuickStockRange(500, 1500)), (part.Preview!.Genetics!.PotentialChoices, part.Preview.Genetics.StockRange)));
    }

    [Fact]
    public void EveryPartIsAnOrdinaryBatchThatReplaysAlone()
    {
        var built = Build(new("Guardas", 3, Base, [new(1, 2), new(4, 1)]), new("Batedores", 2, Base with { SkillPriorities = ["stealth"], OriginPreset = "hybrid-demonic-unawareness" }));
        Assert.Equal((5, 5), (built.Requested, built.Generated));
        var previews = built.Groups.SelectMany(group => group.Parts).Select(part => part.Preview!).ToArray();
        Assert.Equal(3, previews.Select(preview => preview.Seed).Distinct().Count());
        Assert.All(previews, preview => Assert.Equal(Text(preview), Text(GenerationQuickPreview.Build(State(), Master, Ordinary(preview)).Value)));
        Assert.Equal(Text(built), Text(Build(new("Guardas", 3, Base, [new(1, 2), new(4, 1)]), new("Batedores", 2, Base with { SkillPriorities = ["stealth"], OriginPreset = "hybrid-demonic-unawareness" }))));
    }

    [Fact]
    public void OrderAdditionsRemovalsAndFailuresOfOtherGroupsNeverMoveAGroup()
    {
        var guards = new GenerationCompositeGroup("Guardas", 3, Base, [new(1, 2), new(3, 1)]);
        var scouts = new GenerationCompositeGroup("Batedores", 2, Base);
        string Of(GenerationCompositeResult result, string name) => Text(result.Groups.Single(group => group.Name == name));
        var alone = Build(guards);
        Assert.Equal(Of(alone, "Guardas"), Of(Build(guards, scouts), "Guardas"));
        Assert.Equal(Of(alone, "Guardas"), Of(Build(scouts, new("Gigantes", 4, Impossible), guards), "Guardas"));
        Assert.Equal(Of(alone, "Guardas"), Of(Build(guards with { Levels = [new(3, 1), new(1, 2)] }), "Guardas"));
        // Aumentar uma cota só acrescenta: o outro nível fica igual, e os dois que já existiam neste também.
        var larger = Build(guards with { Quantity = 5, Levels = [new(1, 4), new(3, 1)] }).Groups[0].Parts;
        Assert.Equal(Text(alone.Groups[0].Parts[1]), Text(larger[1]));
        Assert.Equal(Text(alone.Groups[0].Parts[0].Preview!.Candidates), Text(larger[0].Preview!.Candidates[..2]));
        // Receitas iguais com nomes diferentes são populações diferentes.
        var twins = Build(scouts, scouts with { Name = "Vigias" });
        Assert.NotEqual(Text(twins.Groups[0].Parts[0].Preview!.Candidates), Text(twins.Groups[1].Parts[0].Preview!.Candidates));
        Assert.NotEqual(Text(alone.Groups), Text(GenerationComposites.Build(State(), Master, Request(guards) with { Seed = "43" }).Value!.Groups));
    }

    [Fact]
    public void AnImpossiblePartStaysEmptyWithItsReasonAndIsNeverReplaced()
    {
        // 250 de FOR não cabe no orçamento do N1 e cabe no do N4: a mesma receita falha só num dos níveis.
        var split = Base with { Limits = new([new(AttributeKind.Strength, Minimum: 250)]) };
        var built = Build(new("Brutos", 5, split, [new(1, 3), new(4, 2)]), new("Gigantes", 4, Impossible), new("Guardas", 2, Base));
        Assert.Equal((11, 4), (built.Requested, built.Generated));
        Assert.Equal([(5, 2), (4, 0), (2, 2)], built.Groups.Select(group => (group.Requested, group.Generated)));
        Assert.Equal((Infeasible, true, 3), (built.Groups[0].Parts[0].Error, built.Groups[0].Parts[0].Preview is null, built.Groups[0].Parts[0].Requested));
        Assert.All(built.Groups[0].Parts[1].Preview!.Candidates, row => Assert.True(row.Attributes.Single(a => a.Kind == AttributeKind.Strength).Base >= 250));
        Assert.Equal(Infeasible, Assert.Single(built.Groups[1].Parts).Error);
        Assert.All(built.Groups.SelectMany(group => group.Parts), part => Assert.NotEqual(part.Preview is null, part.Error is null));
        // Receita fora da faixa também derruba só o próprio grupo, com o próprio motivo.
        var invalid = Build(new("Alto", 1, Base with { Level = 5 }), new("Guardas", 2, Base));
        Assert.Equal(("invalid_generation_quick_request", 2), (invalid.Groups[0].Parts[0].Error, invalid.Generated));
    }

    [Fact]
    public void AmbiguousOrMalformedRequestsAreRefusedWhole()
    {
        void Refused(string error, GenerationCompositeRequest request) => Assert.Equal(error, GenerationComposites.Build(State(), Master, request).Error);
        var ok = new GenerationCompositeGroup("Guardas", 3, Base);
        Assert.Equal("not_found", GenerationComposites.Build(State(), Guid.NewGuid(), Request(ok)).Error);
        Refused("stale_revision", Request(ok) with { ExpectedRevision = 6 });
        foreach (var seed in new[] { "", "-1", "x", "18446744073709551616" }) Refused("invalid_generation_composite", Request(ok) with { Seed = seed });
        Refused("invalid_generation_composite", Request());
        Refused("invalid_generation_composite", new(7, "42", null!));
        Refused("invalid_generation_composite", Request([null!]));
        Refused("invalid_generation_composite", Request(ok with { Recipe = null! }));
        Refused("invalid_generation_composite", Request(ok with { Quantity = 0 }));
        Refused("invalid_generation_composite", Request(ok, ok with { Name = "guardas" }));
        foreach (var name in new[] { null!, "", " Guardas", "Guar\ndas", new string('x', 61), "Sa\u0303o", "\ud800" }) Refused("invalid_generation_composite", Request(ok with { Name = name }));
        Refused("invalid_generation_composite", Request([.. Enumerable.Range(0, 9).Select(i => ok with { Name = $"G{i}", Quantity = 1 })]));
        Refused("generation_composite_candidate_limit", Request(ok with { Quantity = 20 }, ok with { Name = "Outro", Quantity = 1 }));
        Refused("generation_composite_candidate_limit", Request(ok with { Quantity = int.MaxValue }, ok with { Name = "Outro", Quantity = int.MaxValue }));
        // A soma das cotas nunca é ajustada para caber na quantidade.
        Refused("generation_composite_quota_mismatch", Request(ok with { Levels = [new(1, 1), new(2, 1)] }));
        Refused("generation_composite_quota_mismatch", Request(ok with { Potentials = [new(1, int.MaxValue), new(2, int.MaxValue)] }));
        Refused("generation_composite_quota_axes", Request(ok with { Levels = [new(1, 3)], Potentials = [new(1, 3)] }));
        foreach (var levels in new GenerationCompositeLevelCount[][] { [], [null!], [new(1, 0), new(2, 3)], [new(1, -1), new(2, 4)], [new(1, 1), new(1, 2)] })
            Refused("invalid_generation_composite_quota", Request(ok with { Levels = levels }));
        Refused("invalid_generation_composite_quota", Request(ok with { Potentials = [new(1, 1), new(1.0m, 2)] }));
        // Plano de um indivíduo não tem campo: Relíquia, Inata e aquisição nunca entram num lote composto.
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        foreach (var field in new[] { "initialRelics", "initialImmortals", "seedOverrides" })
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<GenerationCompositeGroup>(JsonSerializer.Serialize(ok, options)[..^1] + $",\"{field}\":[]}}", options));
    }

    [PostgresFact]
    public async Task PartsAreSavedReopenedAndConfirmedSeparatelyAndOnlyInTheirOwnCampaign()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var store = new CampaignStore(db);
        var gm = await GenerationDraftPersistenceTests.User(db);
        var outsider = await GenerationDraftPersistenceTests.User(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Composite fixture", default);
        var other = await store.Create(outsider.Id, Guid.NewGuid(), "Outra mesa", default);
        async Task<CampaignState> Current(Guid id) { await using var tx = await store.Begin(id, default); return tx.State; }
        var commands = new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), (await Current(campaign)).Revision, CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"))).IsSuccess);
        var state = await Current(campaign);
        GenerationCompositeGroup[] groups = [new("Guardas", 3, Base, [new(1, 2), new(3, 1)]), new("Gigantes", 2, Impossible)];
        Assert.Equal("not_found", GenerationComposites.Build(await Current(other), gm.Id, new(0, "42", groups)).Error);
        var built = GenerationComposites.Build(state, gm.Id, new(state.Revision, "42", groups)).Value!;
        // Pré-visualizar não grava nada.
        Assert.Equal(Text(state), Text(await Current(campaign)));
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var saved = new List<(Guid Id, GenerationQuickResult Preview, GenerationQuickReviewRow[] Review)>();
        foreach (var part in built.Groups.SelectMany(group => group.Parts).Where(part => part.Preview is not null))
        {
            var preview = part.Preview!;
            var review = preview.Candidates.Select(row => new GenerationQuickReviewRow(row.Slot, false, true, false, $"N{part.Level} {row.Slot + 1}")).ToArray();
            var draft = await drafts.Save(campaign, gm, new(Guid.NewGuid(), 0, preview.RecipeVersion, preview.AlgorithmVersion, Ordinary(preview), review, SheetRules.MasteryBudgetVersion));
            Assert.True(draft.IsSuccess, draft.Error);
            Assert.Equal(Text(preview), Text(draft.Value!.Preview));
            saved.Add((draft.Value.DraftId, preview, review));
        }
        Assert.Equal(2, saved.Count);
        var service = new GenerationStarterConfirmation(store, TimeProvider.System);
        async Task Confirm((Guid Id, GenerationQuickResult Preview, GenerationQuickReviewRow[] Review) item, long draftRevision)
        {
            var request = new GenerationStarterRequest(draftRevision, (await Current(campaign)).Revision, item.Review);
            var prepared = await service.Prepare(campaign, gm, item.Id, request);
            Assert.True(prepared.IsSuccess, prepared.Error);
            var confirmed = await service.Confirm(campaign, gm, item.Id, new(Guid.NewGuid(), prepared.Value!.Seal, request));
            Assert.True(confirmed.IsSuccess, confirmed.Error);
        }
        await Confirm(saved[0], 1);
        Assert.Equal(2, (await Current(campaign)).Characters.Count);
        // Confirmar uma parte muda a campanha: a outra continua guardada e só segue depois de revalidada, com os mesmos candidatos.
        var stale = (await drafts.Read(campaign, gm, saved[1].Id)).Value!;
        Assert.True(stale.RequiresRevalidation);
        var moved = await drafts.Revalidate(campaign, gm, saved[1].Id, new(stale.DraftRevision, (await Current(campaign)).Revision));
        Assert.True(moved.IsSuccess, moved.Error);
        Assert.Equal(Text(saved[1].Preview.Candidates), Text(moved.Value!.Preview.Candidates));
        await Confirm(saved[1], moved.Value.DraftRevision);
        Assert.Equal(["N1 1", "N1 2", "N3 1"], (await Current(campaign)).Characters.Select(c => c.Name).Order());
        Assert.Empty((await Current(other)).Characters);
    }
}
