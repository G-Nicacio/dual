using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using Npgsql;

namespace Dualidade.Tests;

// Diretriz de 27/12/2026, §1 e §2. Catálogo sintético: o da mesa é privado e tem o próprio teste fora do repositório.
public sealed class WholeCatalogGenerationTests
{
    private static TalentDefinition Node(string id, int cost, int level, string? needs = null, string? capability = null, TalentEffect[]? effects = null) =>
        new(id, $"Talento {id}", "Fixture", cost, level, needs is null ? [] : [needs], "Texto arbitrado pelo mestre.", "fixture", "1", true, true, Effects: effects,
            TypedPrerequisites: capability is null ? null : [new(TalentRequirementKind.LearnedCapability, $"Conhecer {capability}", "fixture", CapabilityName: capability)]);

    // Vinte famílias de quatro degraus: comum, nível 3, nível 6 e nível 9. Mais dois talentos presos a capacidades raciais.
    private static readonly TalentDefinition[] Catalog = [.. Enumerable.Range(0, 20).SelectMany(family => new[]
        {
            Node($"X{family}A", 1, 1), Node($"X{family}B", 1, 3, $"X{family}A"), Node($"X{family}C", 2, 6, $"X{family}B"), Node($"X{family}D", 3, 9, $"X{family}C")
        }), Node("RSTRAHL", 1, 1, capability: "Strahl"), Node("RREGEN", 1, 1, capability: "Regeneração"), Node("RTRWANIE", 1, 1, capability: "Trwanie")];

    private sealed record Table(CampaignStore Store, Guid Id, UserIdentity Gm, GenerationQuickDrafts Drafts, GenerationStarterConfirmation Starter)
    {
        internal Task<CampaignState> State() => GenerationDraftPersistenceTests.State(Store, Id);
    }

    private static async Task<Table> Open(NpgsqlDataSource db)
    {
        await new PostgresStore(db).Migrate();
        var gm = await GenerationDraftPersistenceTests.User(db);
        var store = new CampaignStore(db);
        var id = await store.Create(gm.Id, Guid.NewGuid(), "Catálogo", default);
        var service = new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System);
        var table = new Table(store, id, gm, new(new GenerationDraftService(store)), new(store, TimeProvider.System));
        var imported = await service.Execute(id, gm, new(Guid.NewGuid(), (await table.State()).Revision, CampaignAction.ImportTalents, TalentCatalog: Catalog, Reason: "fixture"));
        Assert.True(imported.IsSuccess, imported.Error);
        return table;
    }

    private static async Task<(GenerationQuickResult Preview, GenerationStarterPreview Ready)> Generate(Table table, GenerationQuickRequest request, bool confirm = false)
    {
        var state = await table.State();
        var rows = Enumerable.Range(0, request.Quantity).Select(slot => new GenerationQuickReviewRow(slot, false, true, false, $"P{Guid.NewGuid():N}"[..12])).ToArray();
        request = request with { ExpectedRevision = state.Revision };
        var pure = request.OriginPreset?.StartsWith("pure-", StringComparison.Ordinal) == true;
        if (pure && request.Level > 6)
            request = request with { InitialFirstEchoes = [.. rows.Select(row => new GenerationQuickFirstEchoChoice(new InitialFirstEcho(row.Slot, "Momento", "Fonte")))] };
        var draft = Guid.NewGuid();
        var saved = await table.Drafts.Save(table.Id, table.Gm, new(draft, 0, GenerationQuickPreview.Version, 1, request, rows, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var input = new GenerationStarterRequest(1, state.Revision, rows, InitialInnates: pure ? [.. rows.Select(row => new InitialNarrativeInnate(row.Slot, $"Inata {row.Slot}", "Conceito"))] : null, InitialFirstEchoes: request.InitialFirstEchoes);
        var ready = await table.Starter.Prepare(table.Id, table.Gm, draft, input);
        Assert.True(ready.IsSuccess, ready.Error);
        var again = await table.Starter.Prepare(table.Id, table.Gm, draft, input);
        Assert.Equal(ready.Value!.Candidates.Select(row => string.Join(",", row.Talents.Select(item => item.Id))), again.Value!.Candidates.Select(row => string.Join(",", row.Talents.Select(item => item.Id))));
        if (confirm)
        {
            var created = await table.Starter.Confirm(table.Id, table.Gm, draft, new(Guid.NewGuid(), ready.Value.Seal, input));
            Assert.True(created.IsSuccess, created.Error);
        }
        return (saved.Value!.Preview, ready.Value);
    }

    private static GenerationQuickRequest Request(int level, SpecializationRole role, string? preset = null, bool smart = true, GenerationQuickLimits? limits = null) =>
        new(0, "42", 3, level, 1, 100_000, .25m, OriginPreset: preset, Limits: (limits ?? new()) with { Role = role }, Optimization: smart ? new(100, 50) : null);

    [Fact]
    public async Task EveryPublishedTalentCanBeDrawnWithWholePackagesExactBudgetAndNoRacialLeak()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB") ?? throw new InvalidOperationException("DUALIDADE_TEST_DB is required"));
        var table = await Open(db);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var smart in new[] { false, true })
        {
            var (_, ready) = await Generate(table, Request(4, SpecializationRole.Generalist, smart: smart));
            foreach (var row in ready.Candidates)
            {
                var ids = row.Talents.Select(item => item.Id).ToHashSet(StringComparer.Ordinal);
                seen.UnionWith(ids);
                Assert.Equal(SheetRules.Budget(4).Talents, row.Spent.Talents);
                Assert.All(Catalog.Where(item => ids.Contains(item.Id)), item => Assert.All(item.Prerequisites, needed => Assert.Contains(needed, ids)));
                // Níveis 6 e 9 e capacidade racial ficam fora: nem o papel nem a otimização dispensam requisito.
                Assert.DoesNotContain(ids, id => id.EndsWith('C') || id.EndsWith('D') || id.StartsWith('R'));
                var reading = row.TalentPlan!.Catalog!;
                Assert.Equal((Catalog.Length, 40), (reading.Offered, reading.Eligible));
                Assert.All(reading.Chosen, item => Assert.Equal(smart, item.Utility is not null));
            }
        }
        Assert.DoesNotContain(seen, id => Catalog.All(item => item.Id != id));
    }

    [Theory]
    [InlineData("pure-demon", 7, "RSTRAHL", SpecializationRole.Artillery)]
    [InlineData("pure-demon", 8, "RREGEN", SpecializationRole.Tank)]
    [InlineData("pure-goddess", 9, "RTRWANIE", SpecializationRole.Support)]
    [InlineData("pure-goddess", 10, "RTRWANIE", SpecializationRole.Support)]
    public async Task HighLevelsGenerateWithTheFullBudgetAndTheRacialTalentOfWhatWasLearned(string preset, int level, string racial, SpecializationRole role)
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        var table = await Open(db);
        var (preview, ready) = await Generate(table, Request(level, role, preset));
        Assert.All(ready.Candidates, row =>
        {
            Assert.Equal(SheetRules.Budget(level).Talents, row.Spent.Talents);
            Assert.Equal(SheetRules.Budget(level).Masteries, row.Spent.Masteries);
            Assert.True(level >= 9 || row.Talents.All(item => !item.Id.EndsWith('D')));
            Assert.InRange(row.TalentPlan!.Catalog!.Eligible, level >= 9 ? 81 : 61, level >= 9 ? 83 : 63);
        });
        Assert.All(preview.Candidates, row => Assert.True(row.ProvisionalResources.Control >= .8m));
        // Saber a capacidade basta para o talento dela concorrer: o papel fez cada um aprender a sua.
        Assert.All(preview.Candidates, row => Assert.Contains(row.Racial!.Abilities, ability => ability.Central));
        Assert.Contains(ready.Candidates, row => row.TalentPlan!.Catalog!.Chosen.Any(item => item.Id == racial));
    }

    // Q09-09: o que a ficha confirmada NÃO recebe. Vale com o catálogo inteiro e em toda origem comum: excepcional só nasce de pedido do mestre.
    [Theory]
    [InlineData(null, 4)]
    [InlineData("hybrid-divine-coexistence", 4)]
    [InlineData("pure-demon", 6)]
    [InlineData("pure-goddess", 6)]
    public async Task ConfirmedOrdinarySheetsNeverReceiveVoxEchoImpositionLiberationOrAscension(string? preset, int level)
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        var table = await Open(db);
        var assets = (await table.State()).Assets;
        await Generate(table, Request(level, SpecializationRole.Controller, preset), confirm: true);
        var after = await table.State();
        Assert.Equal(3, after.Characters.Count);
        Assert.All(after.Characters.Select(character => character.Sheet!), sheet =>
        {
            Assert.True(sheet.VoxKnowledge is null or { Learned.Length: 0, Original: null });
            Assert.False(sheet.Secrets.Access is { FirstEcho: true } or { Avatar: true } or { Relic: true });
            Assert.Null(sheet.Resources!.Imposition);
            Assert.Null(sheet.AvatarAcquisition);
            Assert.Null(sheet.Immortality);
            Assert.Null(sheet.Resurgence);
            Assert.NotEqual(true, sheet.ConventionalAscensionActive);
            // Capacidade aprendida é registro na ficha: não vira técnica, efeito nem posto de Vox.
            Assert.DoesNotContain(sheet.Masteries, item => item.GroupId == "vox");
        });
        Assert.Equal((assets?.Bonds ?? []).Length, (after.Assets?.Bonds ?? []).Length);
        Assert.Empty(after.Assets?.Instances ?? []);
        Assert.Equal((assets?.Catalog?.Manifestations ?? []).Length, (after.Assets?.Catalog?.Manifestations ?? []).Length);
    }

    [Fact]
    public void ExactRanksAreKeptThroughTheSearchOrTheRecipeIsRefused()
    {
        var gm = Guid.NewGuid();
        var state = new CampaignState(Guid.NewGuid(), "Fixture", 1, [new(gm, CampaignRole.GameMaster)], [], [], [], [], [], [], [], []);
        Result<GenerationQuickResult> Build(GenerationQuickRequest request) => GenerationQuickPreview.Build(state, gm, request with { ExpectedRevision = 1 });
        int Rank(GenerationQuickRow row, string id) => row.Masteries!.SingleOrDefault(item => item.Id == id)?.Rank ?? 0;
        foreach (var smart in new[] { false, true })
        {
            var fixedMaster = Build(Request(4, SpecializationRole.Artillery, smart: smart, limits: new(Masteries: [new("flexible", 1, 5, 5)])));
            Assert.True(fixedMaster.IsSuccess, fixedMaster.Error);
            Assert.All(fixedMaster.Value!.Candidates, row => Assert.Equal((5, SheetRules.Budget(4).Masteries), (Rank(row, "flexible"), row.Masteries!.Sum(item => item.PurchasedPoints))));
            var range = Build(Request(4, SpecializationRole.Duelist, smart: smart, limits: new(Masteries: [new("bows", 1, 1, 2), new("blunt", 1, Maximum: 0)])));
            Assert.True(range.IsSuccess, range.Error);
            Assert.All(range.Value!.Candidates, row => { Assert.InRange(Rank(row, "bows"), 1, 2); Assert.Equal(0, Rank(row, "blunt")); });
        }
        // Dois Mestres não cabem no nível 4: a receita para, e não entrega Expert no lugar.
        Assert.Equal("generation_mastery_limits_infeasible", Build(Request(4, SpecializationRole.Generalist, limits: new(Masteries: [new("bows", 1, 5, 5), new("blunt", 1, 5, 5)]))).Error);
        foreach (var bad in new GenerationQuickMasteryLimit[] { new("bows", 1, 6), new("bows", 1, 3, 2), new("bows", 0, 3), new("racial-strahl", 1, 1, 3), new("inventada", 1, 2) })
            Assert.Equal("invalid_generation_quick_limits", Build(Request(4, SpecializationRole.Generalist, limits: new(Masteries: [bad]))).Error);
        // Posto racial exato: só para quem tem a natureza.
        var beam = Build(Request(6, SpecializationRole.Tank, "pure-demon", limits: new(Masteries: [new("racial-strahl", 1, 3, 3)])));
        Assert.True(beam.IsSuccess, beam.Error);
        Assert.All(beam.Value!.Candidates, row => Assert.Equal(3, Rank(row, "racial-strahl")));
        Assert.Equal("generation_mastery_limits_infeasible", Build(Request(6, SpecializationRole.Tank, "pure-goddess", limits: new(Masteries: [new("racial-strahl", 1, 3, 3)]))).Error);
        Assert.Equal("generation_mastery_limits_infeasible", Build(Request(4, SpecializationRole.Tank, limits: new(Masteries: [new("racial-strahl", 1, 3, 3)]))).Error);
    }

    [Fact]
    public void TheRoleDecidesWhatTheRaceDeepensAndTheAscensionWindowLimitsHowMuch()
    {
        var seed = new GenerationSeed(42, GenerationSeed.CurrentAlgorithmVersion, "rules", "catalog", "recipe");
        RacialSpecializationPlan? Plan(RacialOrigin origin, RacialEnergyNature nature, HybridStage? stage, SpecializationRole role, int points = 10, int level = 6) =>
            RacialSpecialization.Plan(new(origin, nature, stage, "Fixture"), level, role, points, 1, seed, "recipe", 0);
        Assert.Contains("racial-strahl", Plan(RacialOrigin.PureDemon, RacialEnergyNature.Demonic, null, SpecializationRole.Artillery)!.Ranks.Keys);
        Assert.Equal("racial-regeneration", Plan(RacialOrigin.PureDemon, RacialEnergyNature.Demonic, null, SpecializationRole.Tank)!.Ranks.MaxBy(pair => pair.Value).Key);
        Assert.Equal("racial-bastion", Plan(RacialOrigin.PureGoddess, RacialEnergyNature.Divine, null, SpecializationRole.Protector)!.Ranks.MaxBy(pair => pair.Value).Key);
        Assert.Equal("racial-klatka", Plan(RacialOrigin.PureGoddess, RacialEnergyNature.Divine, null, SpecializationRole.Controller)!.Ranks.MaxBy(pair => pair.Value).Key);
        Assert.Equal("racial-przeskok", Plan(RacialOrigin.PureGoddess, RacialEnergyNature.Divine, null, SpecializationRole.Skirmisher)!.Ranks.MaxBy(pair => pair.Value).Key);
        Assert.Equal([RacialAbility.Flight, RacialAbility.Przeskok], Plan(RacialOrigin.PureGoddess, RacialEnergyNature.Divine, null, SpecializationRole.Skirmisher)!.Central.Order());
        Assert.Null(Plan(RacialOrigin.Human, RacialEnergyNature.Human, null, SpecializationRole.Artillery));

        var stages = new[] { HybridStage.Conflict, HybridStage.Coexistence, HybridStage.Acceptance, HybridStage.Assimilation }.Select(stage => Plan(RacialOrigin.Hybrid, RacialEnergyNature.Divine, stage, SpecializationRole.Protector)!).ToArray();
        Assert.Equal([3, 6, 10, null], stages.Select(plan => plan.WindowRounds));
        Assert.Equal(stages.Select(plan => plan.Ranks.Values.Sum()).Order(), stages.Select(plan => plan.Ranks.Values.Sum()));
        Assert.True(stages[0].Learned.Length < stages[3].Learned.Length);
        var arbitrated = Plan(RacialOrigin.Hybrid, RacialEnergyNature.Divine, HybridStage.Unawareness, SpecializationRole.Protector)!;
        Assert.True(arbitrated.Arbitrated && arbitrated.Ranks.Count == 0 && arbitrated.Learned.Length == 0);
        // Ninguém recebe tudo o que a raça poderia dar, e sempre sobra ponto para a arma.
        foreach (var role in Enum.GetValues<SpecializationRole>())
            foreach (var level in Enumerable.Range(1, 10))
            {
                var plan = Plan(RacialOrigin.PureGoddess, RacialEnergyNature.Divine, null, role, SheetRules.Budget(level).Masteries, level)!;
                Assert.InRange(plan.Learned.Length, 1, 5);
                Assert.True(plan.Ranks.Values.Sum() < SheetRules.Budget(level).Masteries);
            }
    }

    // Energy de uma ficha já inicializada, com reserva e vazão do motor.
    private static SheetState Paying(decimal stock, int control = 4, int level = 6, decimal? hp = null, decimal? energy = null)
    {
        var sheet = SheetRules.Create();
        sheet = sheet with { Level = level, Secrets = sheet.Secrets with { EnergyStock = stock } };
        sheet = sheet with { CurrentHp = hp ?? SheetRules.HpMaximum(sheet), Resources = new(ControlLevel: control) };
        sheet = sheet with { CurrentEnergy = energy ?? EnergyRules.Derive(sheet).Value!.Reserve };
        return sheet with { Resources = sheet.Resources! with { Health = HealthRules.Initialize(sheet) } };
    }

    [Fact]
    public void CentralAbilitiesArePaidByTheEngineAndNotByAGuess()
    {
        // Trwanie com alguma Energy, mas menos que os 3.000 da ativação.
        var poor = Paying(5_000);
        Assert.InRange(EnergyRules.Derive(poor).Value!.Reserve, 1, 2_999);
        var trwanie = RacialPaymentCheck.Of(poor, RacialAbility.Trwanie);
        Assert.Equal((RacialPaymentStatus.Impossible, 3_000m), (trwanie.Status, trwanie.EnergyCost));
        // Reserva sobra e a vazão não chega: Trwanie respeita a vazão, Strahl não.
        var narrow = Paying(40_000);
        var energy = EnergyRules.Derive(narrow).Value!;
        Assert.True(energy.Reserve > 5_000 && energy.Limit < 3_000);
        Assert.Equal((RacialPaymentStatus.Impossible, "energy_limit_exceeded"), (RacialPaymentCheck.Of(narrow, RacialAbility.Trwanie).Status, RacialPaymentCheck.Of(narrow, RacialAbility.Trwanie).Reason));
        Assert.Equal(new(RacialAbility.Strahl, "Strahl", RacialPaymentStatus.Possible, 5_000), RacialPaymentCheck.Of(narrow, RacialAbility.Strahl));
        // Vazão e reserva de sobra: Trwanie passa. Controle em 50% dobra o preço.
        Assert.Equal(RacialPaymentStatus.Possible, RacialPaymentCheck.Of(Paying(400_000), RacialAbility.Trwanie).Status);
        Assert.Equal(6_000, RacialPaymentCheck.Of(Paying(40_000, control: 1), RacialAbility.Trwanie).EnergyCost);

        // Metade da Energy do disparo: a outra metade sai do HP máximo, e a ficha avisa quando isso custa a vida.
        var half = Paying(40_000, energy: 2_500);
        var vital = RacialPaymentCheck.Of(half, RacialAbility.Strahl);
        Assert.Equal((RacialPaymentStatus.Possible, Numbers.Ceil(SheetRules.HpMaximum(half) / 2), false), (vital.Status, vital.HpCost, vital.Lethal));
        Assert.True(RacialPaymentCheck.Of(Paying(40_000, energy: 2_500, hp: 1), RacialAbility.Strahl).Lethal);
        Assert.True(RacialPaymentCheck.Of(Paying(40_000, energy: 0), RacialAbility.Strahl).Lethal);
        Assert.False(half.Resources!.VitalPaymentEligible);

        // Preço que o motor não fixa não vira nem "dá" nem "não dá".
        foreach (var open in new[] { RacialAbility.Bastion, RacialAbility.Klatka, RacialAbility.Regeneration, RacialAbility.Zbrojownia })
            foreach (var sheet in new[] { poor, Paying(400_000) })
                Assert.Equal(new(open, RacialKnowledgeRules.Name(open), RacialPaymentStatus.Unverified), RacialPaymentCheck.Of(sheet, open));
        Assert.Equal((RacialPaymentStatus.Possible, 0m), (RacialPaymentCheck.Of(poor, RacialAbility.Flight).Status, RacialPaymentCheck.Of(poor, RacialAbility.Flight).EnergyCost));
    }

    [Theory]
    [InlineData("pure-goddess", SpecializationRole.Support, RacialAbility.Trwanie, RacialPaymentStatus.Impossible)]
    [InlineData("pure-demon", SpecializationRole.Artillery, RacialAbility.Strahl, RacialPaymentStatus.Possible)]
    public void TheGeneratedSheetSaysWhetherItsCentralAbilityCanBePaid(string origin, SpecializationRole role, RacialAbility central, RacialPaymentStatus expected)
    {
        var gm = Guid.NewGuid();
        var state = new CampaignState(Guid.NewGuid(), "Fixture", 1, [new(gm, CampaignRole.GameMaster)], [], [], [], [], [], [], [], []);
        var built = GenerationQuickPreview.Build(state, gm, Request(4, role, origin, smart: true) with { ExpectedRevision = 1 });
        Assert.True(built.IsSuccess, built.Error);
        Assert.All(built.Value!.Candidates, row =>
        {
            Assert.Equal(row.Racial!.Abilities.Where(item => item.Central).Select(item => item.Ability).Order(), row.Racial.Payments!.Select(item => item.Ability).Order());
            var payment = row.Racial.Payments!.Single(item => item.Ability == central);
            Assert.Equal(expected, payment.Status);
            var enough = payment.EnergyCost <= row.ProvisionalResources.CurrentEnergy;
            Assert.Equal(expected == RacialPaymentStatus.Possible && !enough, payment.HpCost > 0);
        });
    }
}
