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

    // D09-074: a chance de cada talento com pares continua exata, também quando o par liga grupos que eram independentes.
    [Fact]
    public void PairsWeighWholePackagesAndTheChanceStaysExact()
    {
        StarterTalentPair[] pairs = [new("b", "f", 5, true), new("d", "g", 3, false)];
        for (var budget = 2; budget <= 5; budget++)
        {
            Expected([], budget, out var packages);
            var weights = packages.ToDictionary(ids => ids, ids => (ids.Contains('b') && ids.Contains('f') ? 5d : 1) * (ids.Contains('d') && ids.Contains('g') ? 1 : 3));
            var draw = StarterTalentPreferences.Draw(Graph, [], budget, Seed, 0, null, pairs).Value!;
            foreach (var node in Graph)
                Assert.Equal(weights.Where(item => item.Key.Contains(node.Pin.Id)).Sum(item => item.Value) / weights.Values.Sum(), draw.Chances[node.Pin.Id], 12);
            var seen = weights.Keys.ToDictionary(ids => ids, _ => 0);
            const int Slots = 4000;
            for (ulong slot = 0; slot < Slots; slot++)
                seen[string.Join("", StarterTalentPreferences.Draw(Graph, [], budget, Seed, slot, null, pairs).Value!.Recipe.Preferences!.Keys.Order())]++;
            Assert.All(weights, item => Assert.InRange(seen[item.Key] / (double)Slots, item.Value / weights.Values.Sum() - .035, item.Value / weights.Values.Sum() + .035));
        }
        // Lista vazia, ou par com talento fora das opções, sorteia igual a antes.
        foreach (StarterTalentPair[] idle in new StarterTalentPair[][] { [], [new("a", "ausente", 9, true)] })
            Assert.Equal(StarterTalentPreferences.Draw(Graph, [], 4, Seed, 7).Value!.Recipe.Preferences!.Keys.Order(), StarterTalentPreferences.Draw(Graph, [], 4, Seed, 7, null, idle).Value!.Recipe.Preferences!.Keys.Order());
        Assert.Equal(StarterTalentPreferences.Invalid, StarterTalentPreferences.Draw(Graph, [], 4, Seed, 0, null, [new("a", "b", 1, true)]).Error);
    }

    [Fact]
    public void SynergyPushesApartReviewedTalentsThatShareTheSameGain()
    {
        // Ficha resistente e de poucos reflexos: esquivar e bloquear valem quase o mesmo, então cada talento sozinho ajuda e os dois juntos se repetem.
        static CandidateMasteries Sheet(int constitution, int reflexes) => CandidateMasteryGenerationTests.Value(CandidateMasteryGenerationTests.Build(new(), skills: CandidateSkillGenerationTests.Value(CandidateSkillGenerationTests.Build(
            new(new Dictionary<string, SkillPreference> { ["reflexes"] = new(Fixed: reflexes, Locked: true) }), attributes: CandidateAttributeGenerationTests.Value(CandidateAttributeGenerationTests.Build(
                new(1, Attributes: new Dictionary<AttributeKind, AttributePreference> { [AttributeKind.Constitution] = new(Fixed: constitution, Locked: true) })))))));
        var built = Sheet(46, 1);
        string[] offered = [.. ReviewedStarterTalents.Definitions().Select(definition => definition.Id)];
        StarterTalentPair[] Pairs(decimal quality, decimal synergy, params StarterTalentPreference[] own) =>
            ReviewedStarterTalents.SuggestPairs(built, offered, own, new(quality, 0, false, new(0, 1, 0, 0, 0)), new Dictionary<string, decimal>(), synergy).Value!;
        var full = Pairs(1, 1).Single();
        Assert.True(full is { First: "DF01", Second: "DF06", Together: false, Factor: >= 2 and <= ReviewedStarterTalents.MaximumSuggestion }, full.ToString());
        // A ficha ágil não tem esse conflito, porque ali o bloqueio não ajuda nem sozinho.
        Assert.Empty(ReviewedStarterTalents.SuggestPairs(Sheet(46, 5), offered, [], new(1, 0, false, new(0, 1, 0, 0, 0)), new Dictionary<string, decimal>(), 1).Value!);
        Assert.Empty(Pairs(1, 0));
        Assert.Empty(Pairs(0, 1));
        // O obrigatório do mestre conta, porque estará na ficha; o que ele marcou de outro jeito fica como está.
        Assert.Equal(full, Pairs(1, 1, new StarterTalentPreference("DF06", Required)).Single());
        Assert.Empty(Pairs(1, 1, new StarterTalentPreference("DF06", Excluded)));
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

    // Zero só para o impossível e um só para o garantido, por menor que seja a distância até eles.
    [Fact]
    public void ATinyChanceIsNeverShownAsImpossibleNorAnAlmostSureOneAsGuaranteed()
    {
        // Só {a,b,c} tem c; todos os outros pacotes de três pesam mais, até 1000^6 vezes.
        var draw = StarterTalentPreferences.Draw(Graph, Known(new("a", Disfavored, 1000), new("b", Disfavored, 1000), new("c", Disfavored, 1000),
            new("d", Favored, 1000), new("f", Favored, 1000), new("g", Favored, 1000), new("e", Excluded)), 3, Seed, 0).Value!;
        Assert.InRange(draw.Chances["c"], .99e-18, 1.01e-18);
        Assert.InRange(draw.Chances["b"], draw.Chances["c"], 1e-11);
        foreach (var id in new[] { "d", "f", "g" })
            Assert.InRange(draw.Chances[id], .999, Math.BitDecrement(1d));
        Assert.Equal(0, draw.Chances["e"]);
        // Sem d só fecha {a,b,c}, uma vez em 10^18: a divisão arredonda para 1, e só o garantido pode mostrar 1.
        var close = StarterTalentPreferences.Draw([Node("a"), Node("b", "a"), Node("c", "b"), Node("d"), Node("f", "d"), Node("g", "d")],
            Known(new("a", Disfavored, 1000), new("b", Disfavored, 1000), new("c", Disfavored, 1000), new("d", Favored, 1000), new("f", Favored, 1000), new("g", Favored, 1000)), 3, Seed, 0).Value!;
        Assert.InRange(close.Chances["c"], .99e-18, 1.01e-18);
        Assert.Equal(Math.BitDecrement(1d), close.Chances["d"]);
        Assert.Equal(1, StarterTalentPreferences.Draw([Node("a"), Node("b", "a")], Known(new StarterTalentPreference("a", Favored, 2)), 1, Seed, 0).Value!.Chances["a"]);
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

    // D09-072: profundidade e amplitude pesam os pacotes, sem cota. Conferido contando todos os pacotes por fora.
    [Theory]
    [InlineData(100, 10)]
    [InlineData(-100, 10)]
    [InlineData(50, 6)]
    [InlineData(-3, 1)]
    public void DepthWeighsTalentsThatContinueOthersAndBreadthTheLooseOnes(int depth, int factor)
    {
        Assert.Equal(factor, StarterTalentPreferences.DepthFactor(depth));
        // Uma corrente de três e três soltos; quatro pontos.
        CandidateTalentAvailability[] options = [Node("A"), Node("B", "A"), Node("C", "A", "B"), Node("X"), Node("Y"), Node("Z")];
        string[][] needs = [[], ["A"], ["A", "B"], [], [], []];
        var packages = Enumerable.Range(0, 64).Where(mask => int.PopCount(mask) == 4 && options.Select((option, at) => (at, option)).All(item => (mask >> item.at & 1) == 0
            || needs[item.at].All(id => (mask >> Array.FindIndex(options, other => other.Pin.Id == id) & 1) == 1))).ToArray();
        StarterTalentPreference[] own = [new("X", Favored, 2)];
        double Weight(int mask) => options.Select((_, at) => (mask >> at & 1) == 0 ? 1d : ((needs[at].Length > 0) == (depth > 0) ? factor : 1) * (at == 3 ? 2d : 1)).Aggregate((a, b) => a * b);
        var drawn = StarterTalentPreferences.Draw(options, own, 4, new(7, 1, "rules", "catalog", "recipe"), 0, depth);
        Assert.True(drawn.IsSuccess, drawn.Error);
        for (var at = 0; at < options.Length; at++)
            Assert.Equal(packages.Where(mask => (mask >> at & 1) == 1).Sum(Weight) / packages.Sum(Weight), drawn.Value!.Chances[options[at].Pin.Id], 9);
        foreach (var bad in new[] { 0, 101, -101 })
            Assert.Equal(StarterTalentPreferences.InvalidDepth, StarterTalentPreferences.Draw(options, own, 4, new(7, 1, "rules", "catalog", "recipe"), 0, bad).Error);
    }

    // Escolha inteligente nos talentos: um empurrão com teto, sempre visível, que nunca passa por cima do mestre.
    [PostgresFact]
    public async Task TheSmartChoiceFavorsUsefulTalentsWithoutTouchingWhatTheMasterDecided()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var store = new CampaignStore(db);
        var gm = await GenerationDraftPersistenceTests.User(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Smart talent fixture", default);
        async Task<CampaignState> State() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        Assert.True((await new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System)
            .Execute(campaign, gm, new(Guid.NewGuid(), (await State()).Revision, CampaignAction.InstallReviewedStarterTalents, Reason: "Fixture"))).IsSuccess);
        static ItemModel Blade(string id, int sides) => new(id, "1", id, ItemKind.Weapon, "Fixture", true, WeightKg: 1, MaximumIntegrity: 100,
            Weapon: new("swords", [new(1, sides)], [AttributeKind.Strength, AttributeKind.Speed], 1, 1));
        Assert.True((await new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System).Execute(campaign, gm, new(Guid.NewGuid(), (await State()).Revision,
            CampaignAction.Assets, AssetChange: new(AssetAction.ImportCatalog, Catalog: new(Items: [Blade("knife", 4), Blade("maul", 12)]), Reason: "Fixture")))).IsSuccess);
        var state = await State();
        ManualEquipmentChoice[] arms = [new("knife", "1", EquipmentPlacement.PrimaryHand), new("maul", "1", EquipmentPlacement.PrimaryHand)];
        GenerationQuickReviewRow[] review = [.. Enumerable.Range(0, 3).Select(slot => new GenerationQuickReviewRow(slot, true, true, false, $"NPC {slot}"))];
        var service = new GenerationStarterConfirmation(store, TimeProvider.System);
        async Task<(Guid Draft, GenerationStarterRequest Request, GenerationStarterPreview Preview)> Prepare(GenerationQuickOptimization? optimization, params StarterTalentPreference[] own)
        {
            var draft = Guid.NewGuid();
            var saved = await new GenerationQuickDrafts(new GenerationDraftService(store)).Save(campaign, gm, new(draft, 0, GenerationQuickPreview.Version, GenerationSeed.CurrentAlgorithmVersion,
                new(state.Revision, "42", 3, 2, 1, 10000, .25m, SkillPriorities: ["medicine"], VariabilityOverrides: new(), Optimization: optimization), review, SheetRules.MasteryBudgetVersion));
            Assert.True(saved.IsSuccess, saved.Error);
            var request = new GenerationStarterRequest(1, state.Revision, review, arms, AssistedEquipment: true, TalentPreferences: own.Length == 0 ? null : own);
            var result = await service.Prepare(campaign, gm, draft, request);
            Assert.True(result.IsSuccess, result.Error);
            return (draft, request, result.Value!);
        }

        // Sem a escolha, ou com qualidade zero, nada é sugerido.
        Assert.All((await Prepare(null)).Preview.Candidates.Concat((await Prepare(new(0, 50))).Preview.Candidates), row => Assert.Equal((null, null, null), (row.TalentPlan, row.Equipment!.Advice, row.Equipment.Chances)));
        var smart = await Prepare(new(100, 50, Focus: new(1, 3, 0, 1, 1)));
        foreach (var plan in smart.Preview.Candidates.Select(row => row.TalentPlan!))
        {
            Assert.Equal(plan.Suggested, plan.Preferences.Select(item => item.Id));
            Assert.All(plan.Preferences, item => Assert.True(item is { Mode: Favored, Factor: >= 2 and <= ReviewedStarterTalents.MaximumSuggestion }));
            // Esquiva ou movimento, conforme o que falta a cada ficha, e a cena ligada à perícia preferida ganham peso; aparo e cena sem perícia ligada, não.
            Assert.NotEmpty(plan.Suggested!.Intersect(["DF01", "MB01"]));
            Assert.Contains("MT14", plan.Suggested!);
            Assert.Empty(plan.Suggested!.Intersect(["DF11", "DF16", "MB02", "MT06", "CJ15"]));
            Assert.True(plan.Preferences.Max(item => item.Factor) == ReviewedStarterTalents.MaximumSuggestion);
            Assert.Equal(8, plan.Chances.Sum(item => item.Chance), 9);
        }
        Assert.All(smart.Preview.Candidates, row => Assert.Equal([new(EquipmentPlacement.PrimaryHand, "maul", "1", 10)], row.Equipment!.Advice!));
        // Sem sinergia pedida, o plano não fala de pares. Com ela, diz o que mediu, mesmo quando nenhum par muda nada nestas fichas.
        Assert.All(smart.Preview.Candidates, row => Assert.Null(row.TalentPlan!.Pairs));
        var combined = await Prepare(new(100, 50, Focus: new(1, 3, 0, 1, 1), Synergy: 100));
        Assert.All(combined.Preview.Candidates, row => Assert.All(row.TalentPlan!.Pairs!, pair => Assert.InRange(pair.Factor, 2, ReviewedStarterTalents.MaximumSuggestion)));
        var reasons = (await service.Explain(campaign, gm, combined.Draft, new(combined.Preview.Seal, combined.Request))).Value!;
        Assert.All(reasons.Candidates, row => Assert.All(row.Talents, fact => Assert.Equal(combined.Preview.Candidates[row.Slot].TalentPlan!.Chances.Single(item => item.Id == fact.Id).Chance, fact.Chance)));
        // Menos qualidade, empurrão menor.
        var light = await Prepare(new(25, 50, Focus: new(1, 3, 0, 1, 1)));
        Assert.All(light.Preview.Candidates, row => Assert.True(row.TalentPlan!.Preferences.Max(item => item.Factor) is 3));

        // O que o mestre marcou fica como ele marcou, inclusive onde a sugestão diria o contrário.
        var own = await Prepare(new(100, 50, Focus: new(1, 3, 0, 1, 1)), new StarterTalentPreference("MB01", Excluded), new StarterTalentPreference("MT14", Disfavored, 7));
        Assert.All(own.Preview.Candidates, row =>
        {
            Assert.DoesNotContain(row.Talents, talent => talent.Id == "MB01");
            Assert.Empty(row.TalentPlan!.Suggested!.Intersect(["MB01", "MT14"]));
            Assert.Equal(new StarterTalentPreference("MT14", Disfavored, 7), row.TalentPlan.Preferences.Single(item => item.Id == "MT14"));
        });
        var told = (await service.Explain(campaign, gm, own.Draft, new(own.Preview.Seal, own.Request))).Value!;
        Assert.All(told.Candidates, row => Assert.All(row.Talents, fact => Assert.Equal(own.Preview.Candidates[row.Slot].TalentPlan!.Suggested!.Contains(fact.Id), fact.Suggested)));
        // A explicação mostra a mesma chance que valeu no sorteio, já com o peso da escolha.
        Assert.All(told.Candidates, row => Assert.Equal(own.Preview.Candidates[row.Slot].Equipment!.Chances!.Single(item => item.ModelId == row.Equipment!.Single().ModelId).Chance, row.Equipment!.Single().Chance));
        var confirmed = await service.Confirm(campaign, gm, own.Draft, new(Guid.NewGuid(), own.Preview.Seal, own.Request));
        Assert.True(confirmed.IsSuccess, confirmed.Error);
        var after = await State();
        Assert.All(own.Preview.Candidates, row => Assert.Equal(row.Talents.Select(talent => talent.Id).Order(),
            after.Characters.Single(character => character.Name == row.Name).Sheet!.Talents.Select(talent => talent.DefinitionId).Order()));
    }

    // O mesmo caso no catálogo real: N1 gasta 4 pontos, e o pacote com MT14 pesa 1000 contra 1000^7 do pacote dos quatro preferidos.
    [PostgresFact]
    public async Task TheRealCatalogKeepsTinyChancesAndNamesAWithheldTalent()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var store = new CampaignStore(db);
        var gm = await GenerationDraftPersistenceTests.User(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Tiny chance fixture", default);
        var commands = new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System);
        var service = new GenerationStarterConfirmation(store, TimeProvider.System);
        async Task<CampaignState> State() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task Run(CampaignAction action, DefinitionPin? pin = null)
        {
            var done = await commands.Execute(campaign, gm, new(Guid.NewGuid(), (await State()).Revision, action, Reason: "Fixture", TalentPin: pin));
            Assert.True(done.IsSuccess, done.Error);
        }
        async Task<Result<GenerationStarterPreview>> Prepare(params StarterTalentPreference[] items)
        {
            var draft = Guid.NewGuid();
            var revision = (await State()).Revision;
            GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC")];
            var saved = await new GenerationQuickDrafts(new GenerationDraftService(store)).Save(campaign, gm, new(draft, 0, GenerationQuickPreview.Version,
                GenerationSeed.CurrentAlgorithmVersion, new(revision, "42", 1, 1, 1, 10000, .25m), review, SheetRules.MasteryBudgetVersion));
            Assert.True(saved.IsSuccess, saved.Error);
            return await service.Prepare(campaign, gm, draft, new(1, revision, review, TalentPreferences: items));
        }
        await Run(CampaignAction.InstallReviewedStarterTalents);
        string[] favored = ["DF01", "DF06", "DF11", "MB01"], chain = ["MT11", "MT12", "MT14"];
        var made = await Prepare([.. ReviewedStarterTalents.Definitions().Select(item => favored.Contains(item.Id) ? new StarterTalentPreference(item.Id, Favored, 1000)
            : chain.Contains(item.Id) ? new(item.Id, Disfavored, 1000) : new(item.Id, Excluded))]);
        Assert.True(made.IsSuccess, made.Error);
        var chances = Assert.Single(made.Value!.Candidates).TalentPlan!.Chances.ToDictionary(item => item.Id, item => item.Chance);
        Assert.InRange(chances["MT14"], 3.9e-18, 4.1e-18);
        Assert.All(favored, id => Assert.InRange(chances[id], .999, Math.BitDecrement(1d)));
        Assert.All(chances.Where(item => !favored.Contains(item.Key) && !chain.Contains(item.Key)), item => Assert.Equal(0, item.Value));
        // A resposta que chega à tela guarda a diferença.
        Assert.Equal(chances["MT14"], JsonSerializer.Deserialize<double>(JsonSerializer.Serialize(chances["MT14"])));

        await Run(CampaignAction.RevokeTalentExecutor, new("MB03", ReviewedStarterTalents.ExpansionVersion));
        Assert.Equal(StarterTalentPreferences.Withheld, (await Prepare(new StarterTalentPreference("MB03", Excluded))).Error);
        Assert.Equal(StarterTalentPreferences.Invalid, (await Prepare(new StarterTalentPreference("XX99", Excluded))).Error);
        var rest = Assert.Single((await Prepare(new StarterTalentPreference("DF01", Required))).Value!.Candidates);
        Assert.Equal(23, rest.TalentPlan!.Chances.Length);
        Assert.DoesNotContain(rest.TalentPlan.Chances, item => item.Id == "MB03");
    }
}
