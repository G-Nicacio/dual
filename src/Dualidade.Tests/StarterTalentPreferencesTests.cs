using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class StarterTalentPreferencesTests
{
    private const CandidateTalentPreference Required = CandidateTalentPreference.Required;
    private const CandidateTalentPreference Favored = CandidateTalentPreference.Favored;
    private const CandidateTalentPreference Disfavored = CandidateTalentPreference.Disfavored;
    private const CandidateTalentPreference Excluded = CandidateTalentPreference.Excluded;
    private static readonly GenerationSeed Seed = new(42, GenerationSeed.CurrentAlgorithmVersion, SheetRules.GenerationSeedVersion, "fixture", "fixture");

    // a; b exige a; c exige b; d; e exige d; f; g.
    private static readonly CandidateTalentAvailability[] Graph =
        [Node("a"), Node("b", "a"), Node("c", "a", "b"), Node("d"), Node("e", "d"), Node("f"), Node("g")];
    private static CandidateTalentAvailability Node(string id, params string[] needs) =>
        new(new(id, "1"), CandidateTalentPreference.Neutral, new Dictionary<CatalogGate, CatalogGateState>(), [.. needs, id], []);
    private static StarterTalentPreference[] Known(params StarterTalentPreference[] items) => StarterTalentPreferences.Canonical(items, Graph.Select(node => node.Pin.Id).ToArray())!;

    // Conta tudo na força bruta, com frações exatas, sem usar nada do sorteio.
    private static Dictionary<string, double> Expected(StarterTalentPreference[] preferences, int budget, out HashSet<string> packages)
    {
        var all = new List<(HashSet<string> Ids, BigInteger Numerator, BigInteger Denominator)>();
        for (var mask = 0; mask < 1 << Graph.Length; mask++)
        {
            var ids = Graph.Where((_, i) => (mask & 1 << i) != 0).Select(node => node.Pin.Id).ToHashSet();
            if (ids.Count != budget || Graph.Any(node => ids.Contains(node.Pin.Id) && !ids.IsSupersetOf(node.PrerequisitePackage))
                || preferences.Any(item => item.Mode == Required && !ids.Contains(item.Id) || item.Mode == Excluded && ids.Contains(item.Id)))
                continue;
            BigInteger up = 1, down = 1;
            foreach (var item in preferences.Where(item => ids.Contains(item.Id)))
                if (item.Mode == Favored) up *= item.Factor!.Value;
                else if (item.Mode == Disfavored) down *= item.Factor!.Value;
            all.Add((ids, up, down));
        }
        packages = all.Select(item => string.Join("", item.Ids.Order())).ToHashSet();
        var total = all.Sum(item => (double)item.Numerator / (double)item.Denominator);
        return Graph.ToDictionary(node => node.Pin.Id, node => all.Where(item => item.Ids.Contains(node.Pin.Id)).Sum(item => (double)item.Numerator / (double)item.Denominator) / total);
    }

    public static TheoryData<string> Cases() => new("a:quer", "c:quer", "g:veta", "b:mais:1000,f:menos:7", "e:menos:5,d:quer", "c:mais:1000,g:quer", "a:veta,f:mais:2,g:menos:2", "f:mais:1000,g:mais:1000,d:mais:1000");
    private static StarterTalentPreference[] Parse(string text) => Known([.. text.Split(',').Select(item => item.Split(':')).Select(item => new StarterTalentPreference(item[0],
        item[1] switch { "quer" => Required, "veta" => Excluded, "mais" => Favored, _ => Disfavored }, item.Length == 3 ? int.Parse(item[2]) : null))]);

    [Theory]
    [MemberData(nameof(Cases))]
    public void ChancesAndDrawsMatchEveryLegalPackageCountedByHand(string text)
    {
        var preferences = Parse(text);
        for (var budget = 2; budget <= 5; budget++)
        {
            var expected = Expected(preferences, budget, out var packages);
            var seen = Graph.ToDictionary(node => node.Pin.Id, _ => 0);
            const int Slots = 4000;
            for (ulong slot = 0; slot < Slots; slot++)
            {
                var draw = StarterTalentPreferences.Draw(Graph, preferences, budget, Seed, slot);
                if (packages.Count == 0)
                {
                    Assert.Equal(StarterTalentPreferences.Infeasible, draw.Error);
                    break;
                }
                Assert.Contains(string.Join("", draw.Value!.Recipe.Preferences!.Keys.Order()), packages);
                foreach (var id in draw.Value.Recipe.Preferences.Keys)
                    seen[id]++;
                if (slot == 0)
                    foreach (var (id, chance) in expected)
                        Assert.Equal(chance, draw.Value.Chances[id], 12);
            }
            if (packages.Count > 0)
                foreach (var (id, chance) in expected)
                    Assert.InRange(seen[id] / (double)Slots, chance - .035, chance + .035);
        }
    }

    [Fact]
    public void ImpossibleRequestsSayWhatFailedAndNeverDropAPreference()
    {
        string? Error(int budget, params StarterTalentPreference[] items) => StarterTalentPreferences.Draw(Graph, Known(items), budget, Seed, 0).Error;
        // Pré-requisito excluído de um talento obrigatório.
        Assert.Equal(StarterTalentPreferences.Infeasible, Error(4, new("c", Required), new("a", Excluded)));
        // Obrigatório que arrasta mais do que o orçamento.
        Assert.Equal(StarterTalentPreferences.Infeasible, Error(2, new StarterTalentPreference("c", Required)));
        Assert.Null(Error(3, new StarterTalentPreference("c", Required)));
        var fewer = Graph.Where(node => node.Pin.Id != "g").ToArray();
        Assert.Equal(StarterTalentPreferences.RequiredUnavailable, StarterTalentPreferences.Draw(fewer, Known(new StarterTalentPreference("g", Required)), 2, Seed, 0).Error);
        // Pré-requisito que o candidato não pode ter tira quem depende dele: não entra pacote incompleto.
        var orphans = Graph.Where(node => node.Pin.Id != "a").ToArray();
        Assert.Equal(StarterTalentPreferences.Infeasible, StarterTalentPreferences.Draw(orphans, Known(new StarterTalentPreference("b", Required)), 2, Seed, 0).Error);
        var rest = StarterTalentPreferences.Draw(orphans, Known(new StarterTalentPreference("f", Favored, 2)), 2, Seed, 0).Value!.Chances;
        Assert.Equal((0d, 0d), (rest["b"], rest["c"]));
        // Os outros modos não têm efeito num talento que o candidato já não poderia ter.
        foreach (var item in new StarterTalentPreference[] { new("g", Favored, 9), new("g", Disfavored, 9), new("g", Excluded) })
            Assert.Equal(1, StarterTalentPreferences.Draw(fewer, Known(item), 6, Seed, 0).Value!.Chances["f"]);
    }

    [Fact]
    public void OnlyWholeUnambiguousPreferencesAreAccepted()
    {
        string[] known = ["a", "b"];
        StarterTalentPreference[]? Read(params StarterTalentPreference[] items) => StarterTalentPreferences.Canonical(items, known);
        Assert.Equal(["a", "b"], Read(new("b", Favored, 2), new("a", Excluded))!.Select(item => item.Id));
        foreach (var wrong in new StarterTalentPreference[] { null!, new("z", Required), new("a", CandidateTalentPreference.Neutral), new("a", (CandidateTalentPreference)9), new("a", Required, 2), new("a", Excluded, 2),
            new("a", Favored), new("a", Disfavored), new("a", Favored, 1), new("a", Favored, 0), new("a", Favored, 1001) })
            Assert.Null(Read(wrong));
        Assert.Null(Read());
        Assert.Null(Read(new("a", Excluded), new("a", Required)));
        var web = new JsonSerializerOptions(JsonSerializerDefaults.Web) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
        Assert.Equal(new StarterTalentPreference("a", Favored, 2), JsonSerializer.Deserialize<StarterTalentPreference>("""{"id":"a","mode":2,"factor":2}""", web));
        foreach (var missing in new[] { """{"mode":1}""", """{"id":"a"}""", """{"id":"a","mode":1,"peso":2}""" })
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<StarterTalentPreference>(missing, web));
    }

    [PostgresFact]
    public async Task PreferencesReachTheSheetTheSealAndTheReplayAndTheirAbsenceChangesNothing()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var store = new CampaignStore(db);
        var gm = await GenerationDraftPersistenceTests.User(db);
        var other = await GenerationDraftPersistenceTests.User(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Talent fixture", default);
        async Task<CampaignState> State() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        var installed = await new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System)
            .Execute(campaign, gm, new(Guid.NewGuid(), (await State()).Revision, CampaignAction.InstallReviewedStarterTalents, Reason: "Fixture"));
        Assert.True(installed.IsSuccess, installed.Error);
        var state = await State();
        var draft = Guid.NewGuid();
        GenerationQuickReviewRow[] review = [.. Enumerable.Range(0, 6).Select(slot => new GenerationQuickReviewRow(slot, true, true, false, $"NPC {slot}"))];
        var saved = await new GenerationQuickDrafts(new GenerationDraftService(store)).Save(campaign, gm, new(draft, 0, GenerationQuickPreview.Version,
            GenerationSeed.CurrentAlgorithmVersion, new(state.Revision, "42", 6, 2, 1, 10000, .25m), review, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var service = new GenerationStarterConfirmation(store, TimeProvider.System);
        var plain = new GenerationStarterRequest(1, state.Revision, review);
        async Task<GenerationStarterPreview> Prepare(GenerationStarterRequest input)
        {
            var result = await service.Prepare(campaign, gm, draft, input);
            Assert.True(result.IsSuccess, result.Error);
            return result.Value!;
        }
        async Task<string?> Error(params StarterTalentPreference[] items) => (await service.Prepare(campaign, gm, draft, plain with { TalentPreferences = items })).Error;

        var before = await Prepare(plain);
        Assert.All(before.Candidates, row => Assert.Null(row.TalentPlan));
        Assert.DoesNotContain("alentPlan", JsonSerializer.Serialize(before));
        var request = plain with { TalentPreferences = [new("MT17", Required), new("DF01", Excluded), new("MB01", Favored, 50), new("DF16", Disfavored, 50)] };
        var preview = await Prepare(request);
        foreach (var row in preview.Candidates)
        {
            var ids = row.Talents.Select(talent => talent.Id).ToHashSet();
            Assert.Equal(8, ids.Count);
            // Obrigatório traz o pré-requisito; excluído leva embora quem dependia dele.
            Assert.True(ids.IsSupersetOf(["MT16", "MT17"]));
            Assert.Empty(ids.Intersect(["DF01", "DF03"]));
            var chances = row.TalentPlan!.Chances.ToDictionary(item => item.Id, item => item.Chance);
            Assert.Equal(24, chances.Count);
            Assert.Equal((1d, 1d, 0d, 0d), (chances["MT17"], chances["MT16"], chances["DF01"], chances["DF03"]));
            Assert.InRange(chances["MB01"], .9, .9999);
            Assert.InRange(chances["DF16"], .0001, .1);
            Assert.Equal(8, chances.Values.Sum(), 9);
        }
        Assert.Equal(preview.Seal, (await Prepare(request with { TalentPreferences = [.. request.TalentPreferences!.Reverse()] })).Seal);
        Assert.NotEqual(preview.Seal, (await Prepare(request with { TalentPreferences = [.. request.TalentPreferences![..3], new("DF16", Disfavored, 51)] })).Seal);
        Assert.Equal(before.Seal, (await Prepare(plain)).Seal);

        Assert.Equal(StarterTalentPreferences.Invalid, await Error());
        Assert.Equal(StarterTalentPreferences.Invalid, await Error(new StarterTalentPreference("EN06", Required)));
        Assert.Equal(StarterTalentPreferences.Infeasible, await Error(new("MT17", Required), new("MT16", Excluded)));
        Assert.Equal("not_found", (await service.Prepare(campaign, other, draft, request)).Error);

        var commit = new GenerationStarterCommit(Guid.NewGuid(), preview.Seal, request);
        Assert.Equal("starter_confirmation_preview_changed", (await service.Confirm(campaign, gm, draft, commit with { Selection = plain })).Error);
        Assert.Empty((await State()).Characters);
        var confirmed = await service.Confirm(campaign, gm, draft, commit);
        Assert.True(confirmed.IsSuccess, confirmed.Error);
        var after = await State();
        foreach (var row in preview.Candidates)
            Assert.Equal(row.Talents.Select(talent => (talent.Id, talent.Version)).Order(),
                after.Characters.Single(character => character.Name == row.Name).Sheet!.Talents.Select(talent => (talent.DefinitionId, talent.Version)).Order());
        Assert.Equal(JsonSerializer.Serialize(confirmed.Value), JsonSerializer.Serialize((await service.Confirm(campaign, gm, draft, commit)).Value));
    }
}
