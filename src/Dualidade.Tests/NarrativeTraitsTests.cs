using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using Npgsql;

namespace Dualidade.Tests;

// D09-198: nome, idade, altura e peso saem só do que o mestre digitou.
[Collection("PostgreSQL")]
public sealed class NarrativeTraitsTests
{
    private static readonly GenerationSeed Seed = new(42, 1, "rules", "catalog", "template");
    private static readonly NarrativeBodyRange Child = new(new(8, 12), new(1.2m, 1.5m), new(25, 50), new(14, 22));
    private static readonly NarrativeBodyRange Adult = new(new(18, 60), new(1.5m, 2), new(45, 120), new(18.5m, 30));
    private static NarrativeRecipe Bodies(params NarrativeBodyRange[] bodies) => new(Bodies: bodies);
    private static NarrativeBody Body(NarrativeRecipe recipe, int slot, decimal? age = null)
    {
        var body = NarrativeTraits.Body(recipe, age, Seed, "r", (ulong)slot);
        Assert.True(body.IsSuccess, body.Error);
        return body.Value!;
    }

    [Fact]
    public void EveryBodyObeysItsAgeBandAndTheTypedRatio()
    {
        var drawn = Enumerable.Range(0, 4_000).Select(slot => Body(Bodies(Adult, Child), slot)).ToArray();
        Assert.All(drawn, body =>
        {
            var band = body.Age <= 12 ? Child : Adult;
            Assert.InRange(body.Age!.Value, band.Age!.Minimum, band.Age.Maximum);
            Assert.InRange(body.HeightMetres!.Value, band.HeightMetres!.Minimum, band.HeightMetres.Maximum);
            Assert.InRange(body.WeightKg!.Value, band.WeightKg!.Minimum, band.WeightKg.Maximum);
            Assert.InRange(body.WeightKg.Value / (body.HeightMetres.Value * body.HeightMetres.Value), band.WeightPerSquareMetre!.Minimum, band.WeightPerSquareMetre.Maximum);
            Assert.Equal((0, 0, 0), (body.Age.Value % 1, body.HeightMetres.Value % .01m, body.WeightKg.Value % .1m));
        });
        // Cada ano tem a mesma chance: 5 das 48 idades são da faixa menor, e as pontas saem.
        Assert.InRange(drawn.Count(body => body.Age <= 12), 330, 505);
        Assert.Equal(48, drawn.Select(body => body.Age).Distinct().Count());
        Assert.Equal([1.5m, 2m], new[] { drawn.Where(body => body.Age > 12).Min(body => body.HeightMetres!.Value), drawn.Max(body => body.HeightMetres!.Value) });
        // A mesma seed repete, e a ordem das faixas não conta.
        Assert.Equal(drawn[..50], Enumerable.Range(0, 50).Select(slot => Body(Bodies(Child, Adult), slot)));
    }

    [Fact]
    public void OnlyWhatWasAskedIsFilledAndTheFixedValueStays()
    {
        Assert.Equal(new(null, 1.7m, null), Body(Bodies(new NarrativeBodyRange(HeightMetres: new(1.7m, 1.7m))), 0));
        var only = Body(Bodies(new NarrativeBodyRange(WeightKg: new(50, 60))), 0, 700);
        Assert.Equal((null, null), (only.Age, only.HeightMetres));
        Assert.InRange(only.WeightKg!.Value, 50, 60);
        // Idade já fixada escolhe a faixa e não é sorteada de novo, mesmo fracionada.
        Assert.All(Enumerable.Range(0, 100), slot =>
        {
            var body = Body(Bodies(Child, Adult), slot, 10.5m);
            Assert.Equal(10.5m, body.Age);
            Assert.InRange(body.HeightMetres!.Value, 1.2m, 1.5m);
        });
        Assert.Equal("generation_narrative_age_fixed", NarrativeTraits.Body(Bodies(Child, Adult), 15, Seed, "r", 0).Error);
        // Altura sem nenhum peso possível nunca sai: aqui só 2,00 m aceita 80 kg com 20 kg/m².
        Assert.Equal(new(null, 2, 80), Body(Bodies(new NarrativeBodyRange(null, new(1.5m, 2), new(80, 80), new(20, 20))), 3));
    }

    [Fact]
    public void ImpossibleOrAmbiguousRequestsAreRefused()
    {
        void Refused(string error, NarrativeRecipe recipe)
        {
            Assert.Equal(error, NarrativeTraits.Error(recipe));
            Assert.Equal(error, NarrativeTraits.Body(recipe, null, Seed, "r", 0).Error);
        }
        Refused("generation_narrative_invalid", new());
        Refused("generation_narrative_invalid", new(UniqueNames: true, Bodies: [Adult]));
        foreach (var names in new string[][] { [], ["Ana", "ana"], [" Ana"], [""], ["a\nb"], [new('a', 101)], [null!], [.. Enumerable.Range(0, 501).Select(index => $"N{index}")] })
            Refused("generation_narrative_names_invalid", new(names));
        const string Wrong = "generation_narrative_body_invalid";
        foreach (var bodies in new NarrativeBodyRange[][] { [], [new()], [null!], [new(new(10, 9))], [new(new(-1, 9))], [new(new(1.5m, 9))], [new(new(1, 100_001))], [new(HeightMetres: new(0, 2))],
            [new(HeightMetres: new(1.555m, 2))], [new(HeightMetres: new(1, 101))], [new(WeightKg: new(0, 2))], [new(WeightKg: new(1.05m, 2))],
            // Altura e peso juntos exigem a relação, e a relação exige os dois.
            [Adult with { WeightPerSquareMetre = null }], [new(new(1, 2), WeightPerSquareMetre: new(18, 25))], [new(HeightMetres: new(1, 2), WeightPerSquareMetre: new(18, 25))],
            // Mais de uma faixa: idade em todas, sem sobreposição e com os mesmos campos.
            [Child, Adult with { Age = new(12, 60) }], [Child, Adult with { Age = null }], [Child, new(new(18, 60))],
            [.. Enumerable.Range(0, 11).Select(index => new NarrativeBodyRange(new(index, index)))] })
            Refused(Wrong, Bodies(bodies));
        Refused("generation_narrative_body_impossible", Bodies(Child, Adult with { WeightKg = new(200, 210) }));
        foreach (var json in new[] { """{"Races":[]}""", """{"Bodies":[{"Age":{"Minimum":3}}]}""", """{"Bodies":[{"Biography":"x"}]}""" })
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<NarrativeRecipe>(json));
    }

    [Fact]
    public void TypedNamesStayAndOnlyBlankOnesAreDrawn()
    {
        IReadOnlyDictionary<int, string> Names(NarrativeRecipe recipe, string[] taken, params (int, string?)[] rows)
        {
            var names = NarrativeTraits.Names(recipe, rows, taken, Seed, "r");
            Assert.True(names.IsSuccess, names.Error);
            return names.Value!;
        }
        var free = Names(new(["Ana", "Beto"]), ["Ana"], [(0, "Ana"), .. Enumerable.Range(1, 200).Select(slot => (slot, (string?)""))]);
        Assert.Equal("Ana", free[0]);
        Assert.InRange(free.Values.Count(name => name == "Beto"), 70, 130);
        // Sem repetir: fora os digitados e os que a campanha já usa, sem diferenciar maiúsculas.
        var unique = Names(new(["Ana", "Beto", "Caio", "Davi"], true), ["BETO"], (2, null), (0, "ana"), (5, " "));
        Assert.Equal(["ana", "Caio", "Davi"], unique.Values.Order(StringComparer.Ordinal).OrderBy(name => name.ToUpperInvariant(), StringComparer.Ordinal));
        // "Não repetir" é só do sorteio: digitado que conflita com a campanha ou com outro digitado fica como está.
        var conflict = Names(new(["Ana", "Beto", "Caio"], true), ["Ana"], (0, "Ana"), (1, "Beto"), (2, "beto"), (3, null));
        Assert.Equal(["Ana", "Beto", "beto", "Caio"], conflict.OrderBy(row => row.Key).Select(row => row.Value));
        Assert.Equal("generation_narrative_names_insufficient", NarrativeTraits.Names(new(["Ana"], true), [(0, null), (1, null)], [], Seed, "r").Error);
        Assert.Equal("generation_confirmation_name_required", NarrativeTraits.Names(Bodies(Adult), [(0, null)], [], Seed, "r").Error);
        Assert.Equal(Names(new(["Ana", "Beto"]), [], (3, null)), Names(new(["Ana", "Beto"]), [], (3, null)));
    }

    [PostgresFact]
    public async Task TheSheetReceivesTheTraitsAndWithoutThemNothingChanges()
    {
        await using var table = await GenerationInitialDeficitOriginTests.Table.Create();
        var (draft, typed) = await table.Draft(null, null, null);
        var plain = (await table.Starter.Prepare(table.Campaign, table.Gm, draft, typed)).Value!;
        Assert.DoesNotContain("Body", JsonSerializer.Serialize(plain));
        // Receita vazia é recusada, em vez de passar como se nada tivesse sido pedido.
        Assert.Equal("generation_narrative_invalid", (await table.Starter.Prepare(table.Campaign, table.Gm, draft, typed with { Narrative = new() })).Error);
        // Nome em branco só passa com lista.
        var id = Guid.NewGuid();
        GenerationQuickReviewRow[] review = [typed.Review[0], typed.Review[1] with { Name = "" }, typed.Review[2] with { Name = null }];
        Assert.True((await new GenerationQuickDrafts(new GenerationDraftService(table.Store)).Save(table.Campaign, table.Gm, new(id, 0, GenerationQuickPreview.Version, 1,
            new(typed.ExpectedCampaignRevision, "42", 3, 2, 1, 10000, .25m), review, SheetRules.MasteryBudgetVersion))).IsSuccess);
        var selection = typed with { Review = review };
        Task<Result<GenerationStarterPreview>> Prepare(NarrativeRecipe? recipe) => table.Starter.Prepare(table.Campaign, table.Gm, id, selection with { Narrative = recipe });
        Assert.Equal("generation_confirmation_name_required", (await Prepare(null)).Error);
        Assert.Equal("generation_confirmation_name_required", (await Prepare(Bodies(Adult))).Error);
        Assert.Equal("generation_narrative_names_insufficient", (await Prepare(new(["Ana"], true))).Error);
        Assert.Equal("generation_narrative_body_impossible", (await Prepare(new(["Ana"], Bodies: [Adult with { WeightKg = new(200, 210) }]))).Error);

        var recipe = new NarrativeRecipe(["Ana", "Beto"], true, [Adult]);
        var prepared = await Prepare(recipe);
        Assert.True(prepared.IsSuccess, prepared.Error);
        var rows = prepared.Value!.Candidates;
        Assert.Equal("NPC 0", rows[0].Name);
        Assert.Equal(["Ana", "Beto"], rows[1..].Select(row => row.Name).Order());
        // O resto da ficha é o mesmo que sairia sem nada disso.
        Assert.Equal(JsonSerializer.Serialize(plain.Candidates.Select(row => row with { Name = "" })), JsonSerializer.Serialize(rows.Select(row => row with { Name = "", Body = null })));
        var asked = selection with { Narrative = recipe };
        Assert.Equal("starter_confirmation_preview_changed", (await table.Starter.Confirm(table.Campaign, table.Gm, id,
            new(Guid.NewGuid(), prepared.Value.Seal, asked with { Narrative = recipe with { Bodies = [Adult with { Age = new(70, 80) }] } }))).Error);
        var confirmed = await table.Starter.Confirm(table.Campaign, table.Gm, id, new(Guid.NewGuid(), prepared.Value.Seal, asked));
        Assert.True(confirmed.IsSuccess, confirmed.Error);
        var characters = (await table.State()).Characters;
        foreach (var (row, made) in rows.Zip(confirmed.Value!.Characters))
        {
            var character = characters.Single(item => item.Id == made.CharacterId);
            Assert.Equal(row.Name, character.Name);
            Assert.Equal(row.Body, new NarrativeBody(character.Sheet!.Profile.Age, character.Sheet.Profile.HeightMetres, character.Sheet.Profile.WeightKg));
            Assert.Equal(("Humano", ""), (character.Sheet.Profile.ApparentRace, character.Sheet.Profile.Biography));
        }
    }

    [PostgresFact]
    public async Task AFrozenAgeIsNeverDrawnAgain()
    {
        await using var table = await GenerationInitialDeficitOriginTests.Table.Create();
        var revision = (await table.State()).Revision;
        InitialImmortal[] immortals = [new(0, "Momento A", "Fonte A", 25, true), new(1, "Momento B", "Fonte B", 9, true)];
        GenerationQuickReviewRow[] review = [new(0, false, true, false, "Imortal A", ""), new(1, false, true, false, "Imortal B", "")];
        var id = Guid.NewGuid();
        var saved = await new GenerationQuickDrafts(new GenerationDraftService(table.Store)).Save(table.Campaign, table.Gm, new(id, 0, GenerationQuickPreview.Version, 1,
            new(revision, "42", 2, 2, 1, 10000, .25m, InitialImmortals: immortals), review, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        Task<Result<GenerationStarterPreview>> Prepare(params NarrativeBodyRange[] bodies) => table.Starter.Prepare(table.Campaign, table.Gm, id, new(1, revision, review,
            InitialInnates: [new(0, "Inata A", "Conceito A"), new(1, "Inata B", "Conceito B")], InitialImmortals: immortals, ImmortalCommand: Guid.NewGuid(), Narrative: Bodies(bodies)));
        var prepared = await Prepare(Child, Adult);
        Assert.True(prepared.IsSuccess, prepared.Error);
        Assert.Equal([25m, 9m], prepared.Value!.Candidates.Select(row => row.Body!.Age!.Value));
        Assert.InRange(prepared.Value.Candidates[1].Body!.HeightMetres!.Value, 1.2m, 1.5m);
        Assert.Equal("generation_narrative_age_fixed", (await Prepare(Adult)).Error);
    }

    [PostgresFact]
    public async Task ASetKeepsItsVersionsPrivatelyAndApartFromTheOtherLibraries()
    {
        await using var table = await GenerationInitialDeficitOriginTests.Table.Create();
        var other = await GenerationDraftPersistenceTests.User(table.Db);
        var revision = (await table.State()).Revision;
        var sets = new GenerationNarrativeSets(table.Store);
        var id = Guid.NewGuid();
        var recipe = new NarrativeRecipe(["Ana", "Beto"], true, [Adult, Child]);
        Task<Result<NarrativeSetPin>> Save(long expected, NarrativeRecipe asked, string name = "Vila", UserIdentity? actor = null) =>
            sets.Save(table.Campaign, actor ?? table.Gm, new(id, expected, revision, name, asked));
        Assert.Equal("generation_narrative_body_invalid", (await Save(0, Bodies(Adult, Adult))).Error);
        Assert.Equal("invalid_narrative_set", (await Save(0, recipe, " Vila")).Error);
        Assert.Equal("not_found", (await Save(0, recipe, actor: other)).Error);
        Assert.Equal(new NarrativeSetPin(id, 1), (await Save(0, recipe)).Value);
        Assert.Equal("narrative_set_unchanged", (await Save(1, recipe with { Bodies = [Child, Adult] })).Error);
        Assert.Equal(2, (await Save(1, recipe with { Names = ["Caio"] })).Value!.Revision);
        var old = (await sets.Read(table.Campaign, table.Gm, id, 1, revision)).Value!;
        Assert.Equal(JsonSerializer.Serialize(recipe with { Bodies = [Child, Adult] }), JsonSerializer.Serialize(old.Recipe));
        Assert.Equal((1L, 2L, null), (old.Revision, old.LatestRevision, old.Problem));
        Assert.Equal("not_found", (await sets.List(table.Campaign, other)).Error);
        Assert.Equal(["Caio"], Assert.Single((await sets.List(table.Campaign, table.Gm)).Value!.Items).Recipe!.Names!);
        var talents = (await new GenerationTalentSets(table.Store).List(table.Campaign, table.Gm)).Value!;
        Assert.Equal((0, 0), (talents.Items.Length, talents.Unreadable));
        var drafts = (await new GenerationQuickDrafts(new GenerationDraftService(table.Store)).List(table.Campaign, table.Gm)).Value!;
        Assert.Empty(drafts.Items);
        Assert.Equal(revision, (await table.State()).Revision);
    }
}
