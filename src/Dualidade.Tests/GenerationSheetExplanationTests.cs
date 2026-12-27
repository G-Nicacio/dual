using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using Npgsql;

namespace Dualidade.Tests;

// D09-137 na ficha integral: o que é chamado de definido não varia, e a chance é a do sorteio que fez a ficha.
[Collection("PostgreSQL")]
public sealed class GenerationSheetExplanationTests
{
    private const GenerationSheetChoiceOrigin Master = GenerationSheetChoiceOrigin.Master;
    private const GenerationSheetChoiceOrigin Determined = GenerationSheetChoiceOrigin.Determined;
    private const GenerationSheetChoiceOrigin Drawn = GenerationSheetChoiceOrigin.Drawn;
    private static ItemModel Sword(string id, int rarity, decimal weight = 1) => new(id, "1", $"Espada {id}", ItemKind.Weapon, "Fixture", true, WeightKg: weight,
        MaximumIntegrity: 100, Rarity: rarity, Weapon: new("swords", [new(1, 6)], [AttributeKind.Strength], 1, 1));
    private static readonly ItemModel Pack = new("pack", "1", "Mochila", ItemKind.Consumable, "Fixture", true, WeightKg: 1, MaximumIntegrity: 10);
    private static ManualEquipmentChoice Hand(string id) => new(id, "1", EquipmentPlacement.PrimaryHand);

    private sealed record Table(NpgsqlDataSource Db, CampaignStore Store, UserIdentity Gm, Guid Campaign) : IAsyncDisposable
    {
        public GenerationStarterConfirmation Service => new(Store, TimeProvider.System);
        public async Task<CampaignState> State() { await using var tx = await Store.Begin(Campaign, default); return tx.State; }
        public async Task<(Guid Draft, GenerationStarterRequest Request)> Draft(int quantity, int level, string seed = "42", Func<int, GenerationQuickInitialState?>? initial = null, GenerationQuickLimits? limits = null)
        {
            var (state, draft) = (await State(), Guid.NewGuid());
            GenerationQuickReviewRow[] review = [.. Enumerable.Range(0, quantity).Select(slot => new GenerationQuickReviewRow(slot, true, true, false, $"NPC {slot}", InitialState: initial?.Invoke(slot)))];
            var saved = await new GenerationQuickDrafts(new GenerationDraftService(Store)).Save(Campaign, Gm, new(draft, 0, GenerationQuickPreview.Version,
                GenerationSeed.CurrentAlgorithmVersion, new(state.Revision, seed, quantity, level, 1, 10000, .25m, Limits: limits), review, SheetRules.MasteryBudgetVersion));
            Assert.True(saved.IsSuccess, saved.Error);
            return (draft, new(1, state.Revision, review));
        }
        public async Task<(GenerationStarterPreview Preview, GenerationSheetExplanationRow[] Rows)> Explain(Guid draft, GenerationStarterRequest request)
        {
            var preview = await Service.Prepare(Campaign, Gm, draft, request);
            Assert.True(preview.IsSuccess, preview.Error);
            var read = await Service.Explain(Campaign, Gm, draft, new(preview.Value!.Seal, request));
            Assert.True(read.IsSuccess, read.Error);
            Assert.Equal(preview.Value.Seal, read.Value!.Seal);
            Assert.Equal(preview.Value.Candidates.Select(row => row.Slot), read.Value.Candidates.Select(row => row.Slot));
            return (preview.Value, read.Value.Candidates);
        }
        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    private static async Task<Table> Open()
    {
        var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var store = new CampaignStore(db);
        var gm = await GenerationDraftPersistenceTests.User(db);
        var table = new Table(db, store, gm, await store.Create(gm.Id, Guid.NewGuid(), "Explanation fixture", default));
        var commands = new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System);
        Assert.True((await commands.Execute(table.Campaign, gm, new(Guid.NewGuid(), (await table.State()).Revision, CampaignAction.Assets,
            AssetChange: new(AssetAction.ImportCatalog, Catalog: new(Items: [Sword("common", 0), Sword("legend", 4), Sword("anvil", 0, 9000), Pack]), Reason: "Fixture")))).IsSuccess);
        Assert.True((await commands.Execute(table.Campaign, gm, new(Guid.NewGuid(), (await table.State()).Revision, CampaignAction.InstallReviewedStarterTalents, Reason: "Fixture"))).IsSuccess);
        return table;
    }

    [PostgresFact]
    public async Task TalentChancesAreThoseOfTheDrawThatMadeTheSheet()
    {
        await using var table = await Open();
        var rows = new List<GenerationSheetExplanationRow>();
        foreach (var seed in new[] { "42", "43", "44", "45", "46" })
        {
            var (draft, request) = await table.Draft(20, 3, seed);
            var (preview, explained) = await table.Explain(draft, request);
            Assert.All(explained, row => Assert.Equal(preview.Candidates[row.Slot].Talents.Select(item => item.Id).Order(StringComparer.Ordinal),
                row.Talents.Where(item => item.Present).Select(item => item.Id)));
            rows.AddRange(explained);
        }
        Assert.All(rows, row =>
        {
            // Todo pacote gasta os 12 pontos, então as chances somam 12.
            Assert.Equal(12, row.Talents.Sum(item => item.Chance!.Value), 9);
            Assert.All(row.Talents, item =>
            {
                Assert.Null(item.Preference);
                Assert.Equal(item.Chance is 0 or 1 ? Determined : Drawn, item.Origin);
                Assert.True(item.Chance > 0 || !item.Present); Assert.True(item.Chance < 1 || item.Present);
            });
        });
        // Quantas fichas saíram com cada talento contra o que as chances preveem: cinco desvios de folga.
        foreach (var id in rows[0].Talents.Select(item => item.Id))
        {
            var facts = rows.Select(row => row.Talents.Single(item => item.Id == id)).ToArray();
            var spread = Math.Sqrt(facts.Sum(item => item.Chance!.Value * (1 - item.Chance!.Value)));
            Assert.True(Math.Abs(facts.Count(item => item.Present) - facts.Sum(item => item.Chance!.Value)) <= 5 * spread + 1e-9, id);
        }
        // Quem é exigido está na ficha, e quem exige também.
        var catalog = (await table.State()).TalentCatalog!;
        Assert.Contains(rows, row => row.Talents.Any(item => item.RequiredBy.Length > 0));
        Assert.All(rows, row => Assert.All(row.Talents, item =>
        {
            var expected = row.Talents.Where(other => other.Present && other.Id != item.Id && Needs(other.Id).Contains(item.Id)).Select(other => other.Id);
            Assert.Equal(item.Present ? expected.Order(StringComparer.Ordinal) : [], item.RequiredBy);
        }));
        HashSet<string> Needs(string id)
        {
            var found = new HashSet<string>();
            var open = new Stack<string>([id]);
            while (open.TryPop(out var next))
                foreach (var need in catalog.Single(item => item.Id == next).Prerequisites)
                    if (found.Add(need)) open.Push(need);
            return found;
        }
    }

    [PostgresFact]
    public async Task WhatTheMasterAskedIsNeverCalledADraw()
    {
        await using var table = await Open();
        var (draft, request) = await table.Draft(3, 2);
        StarterTalentPreference[] asked = [new("MB03", CandidateTalentPreference.Required), new("DF03", CandidateTalentPreference.Excluded), new("MB02", CandidateTalentPreference.Favored, 7)];
        var (preview, rows) = await table.Explain(draft, request with { TalentPreferences = asked });
        foreach (var row in rows)
        {
            GenerationSheetTalentFact Fact(string id) => row.Talents.Single(item => item.Id == id);
            Assert.Equal((true, Master, 1d), (Fact("MB03").Present, Fact("MB03").Origin, Fact("MB03").Chance));
            Assert.Equal((false, Master, 0d), (Fact("DF03").Present, Fact("DF03").Origin, Fact("DF03").Chance));
            Assert.Equal((asked[2], Drawn), (Fact("MB02").Preference, Fact("MB02").Origin));
            // As mesmas chances que a ficha preparada já mostra.
            Assert.Equal(preview.Candidates[row.Slot].TalentPlan!.Chances.Select(item => (item.Id, item.Chance)), row.Talents.Select(item => (item.Id, item.Chance!.Value)));
            // Pré-requisito de um obrigatório não foi pedido pelo nome: é consequência, com chance 1.
            Assert.All(row.Talents.Where(item => item.RequiredBy.Contains("MB03") && item.Preference is null), item => Assert.Equal((Determined, 1d), (item.Origin, item.Chance)));
        }
    }

    [PostgresFact]
    public async Task ResourcesAndEquipmentAddUpAndNothingIsWritten()
    {
        await using var table = await Open();
        var (draft, request) = await table.Draft(6, 3, initial: slot => slot == 1 ? new(Hp: new(7.5m, "Queda"), Energy: new(100, "Ritual")) : null);
        var other = await GenerationDraftPersistenceTests.User(table.Db);
        async Task<string> Stored()
        {
            await using var query = table.Db.CreateCommand("SELECT (SELECT md5(state::text) FROM app_campaigns WHERE id=$1) || (SELECT count(*) FROM campaign_events WHERE campaign_id=$1) || '/' || (SELECT count(*) FROM generation_draft_revisions WHERE campaign_id=$1)");
            query.Parameters.AddWithValue(table.Campaign);
            return (string)(await query.ExecuteScalarAsync())!;
        }
        var before = await Stored();
        // Sem equipamento pedido não há o que explicar, e isso não vira mochila vazia.
        var (bare, plain) = await table.Explain(draft, request);
        Assert.All(plain, row => Assert.Null(row.Equipment));
        foreach (var row in plain)
        {
            Assert.Equal(2 * Numbers.RoundAway(20 * 1.5m * 1.5m), row.Hp.FromLevel);
            Assert.Equal((3 * row.Hp.Constitution, 0m), (row.Hp.FromConstitution, row.Hp.Other));
            Assert.Equal(row.Hp.FromLevel + row.Hp.FromConstitution + row.Hp.Other, row.Hp.Maximum);
            Assert.Equal((row.Slot == 1 ? 7.5m : 0m, bare.Candidates[row.Slot].Hp!.Value, row.Hp.Current), (row.Hp.Deficit, row.Hp.Current, row.Hp.Maximum - row.Hp.Deficit));
            Assert.Equal((10000m, 500m), (row.Energy!.Stock, row.Energy.Protected));
            Assert.Equal((row.Slot == 1 ? 100m : 0m, bare.Candidates[row.Slot].Energy!.Value, row.Energy.Current), (row.Energy.Deficit, row.Energy.Current, row.Energy.Reserve - row.Energy.Deficit));
        }

        var (_, manual) = await table.Explain(draft, request with { Equipment = [Hand("legend"), new("pack", "1", EquipmentPlacement.Carried, 2)] });
        Assert.All(manual, row => Assert.All(row.Equipment!, item => Assert.Equal((Master, null), (item.Origin, item.Chance))));

        // Sem pesos digitados a ficha não traz chances, mas a explicação conta o mesmo sorteio. A bigorna não cabe na carga de ninguém.
        var pool = request with { AssistedEquipment = true, Equipment = [Hand("common"), Hand("legend"), Hand("anvil"), new("pack", "1", EquipmentPlacement.Carried)] };
        var (assisted, drawn) = await table.Explain(draft, pool);
        Assert.All(assisted.Candidates, row => Assert.Null(row.Equipment!.Chances));
        var state = await table.State();
        var quick = GenerationQuickPreview.Build(state, table.Gm.Id, new(state.Revision, "42", 6, 3, 1, 10000, .25m)).Value!;
        double Rank(int slot, string family) => quick.Candidates[slot].Masteries!.SingleOrDefault(item => item.Id == family)?.Rank ?? 0;
        foreach (var row in drawn)
        {
            Assert.Equal((Master, "pack"), (row.Equipment![0].Origin, row.Equipment[0].ModelId));
            var hand = row.Equipment[1];
            Assert.Equal(assisted.Candidates[row.Slot].Equipment!.Items.SingleOrDefault(item => item.Placement == EquipmentPlacement.PrimaryHand)?.ModelId, hand.ModelId);
            var (swords, unarmed) = (1 + Rank(row.Slot, "swords"), 1 + Rank(row.Slot, "martial-arts"));
            var weight = new Dictionary<string, double> { ["common"] = swords, ["legend"] = swords / 25, [""] = unarmed };
            Assert.Equal(Drawn, hand.Origin);
            Assert.Equal(weight[hand.ModelId ?? ""] / weight.Values.Sum(), hand.Chance!.Value, 9);
        }
        // Peso zero em tudo deixa só a posição vazia: não houve sorteio de fato.
        var (_, empty) = await table.Explain(draft, pool with { Equipment = [Hand("common")], AssistedRarityWeights = [new(0, 0)] });
        Assert.All(empty, row => Assert.Equal(new(EquipmentPlacement.PrimaryHand, Determined, Chance: 1), Assert.Single(row.Equipment!)));

        var input = new GenerationSheetExplanationRequest(bare.Seal, request);
        Assert.Equal("not_found", (await table.Service.Explain(table.Campaign, other, draft, input)).Error);
        Assert.Equal("starter_confirmation_preview_changed", (await table.Service.Explain(table.Campaign, table.Gm, draft, input with { Selection = pool })).Error);
        Assert.Equal("stale_revision", (await table.Service.Explain(table.Campaign, table.Gm, draft, input with { Selection = request with { ExpectedCampaignRevision = 0 } })).Error);
        Assert.Equal(before, await Stored());
    }

    // D09-190 e D09-120: o resumo lido antes de confirmar é o da ficha criada, e os contadores nascem cheios ou sem registro, nunca adivinhados.
    [PostgresFact]
    public async Task TheSummaryIsTheSheetThatEntersTheCampaignWithFreshCounters()
    {
        await using var table = await Open();
        var (draft, request) = await table.Draft(3, 3, initial: slot => slot == 1 ? new(Hp: new(7.5m, "Queda"), Energy: new(100, "Ritual")) : null, limits: new(VoxRank: 2));
        var (preview, rows) = await table.Explain(draft, request);
        var created = await table.Service.Confirm(table.Campaign, table.Gm, draft, new(Guid.NewGuid(), preview.Seal, request));
        Assert.True(created.IsSuccess, created.Error);
        var state = await table.State();
        foreach (var (entry, row) in created.Value!.Characters.Zip(rows))
        {
            var sheet = state.Characters.Single(item => item.Id == entry.CharacterId).Sheet!;
            var view = SheetRules.Project(sheet, true, campaign: state);
            Assert.Equal(JsonSerializer.Serialize(new GenerationSheetSummary(view.Budget, view.Spent, view.Attributes, view.Skills, view.Masteries, view.HpMaximum, view.CurrentHp, view.CurrentEnergy, view.TalentSkillBonuses)),
                JsonSerializer.Serialize(row.Summary));
            Assert.NotEmpty(sheet.Talents);
            // D09-061: o posto de Vox chega à ficha pago pelo mesmo orçamento.
            Assert.Equal((2, 2), (sheet.Masteries.Single(item => item.GroupId == "vox").Rank, sheet.Masteries.Single(item => item.GroupId == "vox").PurchasedPoints));
            Assert.Equal(view.Budget.Masteries, view.Spent.Masteries);
            Assert.All(sheet.Talents, item => Assert.Equal(item.MaxUses, item.RemainingUses));
            Assert.All(sheet.Resources?.Counters ?? [], counter => Assert.Equal(counter.Maximum, counter.Value));
            Assert.False(sheet.VoxMasterBonusUsed);
            Assert.Null(sheet.AscensionRound);
            Assert.Null(sheet.Resurgence);
            // História que ninguém contou não vira uso gasto nem uso disponível.
            var observed = CandidateResourceInitialization.ObserveExisting(sheet);
            Assert.Equal(sheet.Resources?.Counters is null, observed.Counters is null);
        }
    }

    // D09-162: a posição travada não muda com outra seed, e o que muda continua saindo do sorteio.
    [PostgresFact]
    public async Task ALockedPieceSurvivesAnotherSeedAndIsTheMastersChoice()
    {
        await using var table = await Open();
        ManualEquipmentChoice[] pool = [Hand("common"), Hand("legend"), Hand("anvil"), new("pack", "1", EquipmentPlacement.Carried)];
        var (draft, request) = await table.Draft(20, 3);
        request = request with { AssistedEquipment = true, Equipment = pool };
        var first = (await table.Explain(draft, request)).Preview.Candidates;
        string? Held(GenerationStarterRow row) => row.Equipment!.Items.SingleOrDefault(item => item.Placement == EquipmentPlacement.PrimaryHand)?.ModelId;
        EquipmentLock[] locks = [.. first.Take(10).Select(row => new EquipmentLock(row.Slot, EquipmentPlacement.PrimaryHand, Held(row), Held(row) is null ? null : "1"))];
        Assert.Contains(locks, item => item.ModelId is null);
        Assert.Contains(locks, item => item.ModelId is not null);

        var (other, moved) = await table.Draft(20, 3, "43");
        moved = moved with { AssistedEquipment = true, Equipment = pool };
        var free = (await table.Explain(other, moved)).Preview.Candidates;
        // Peso zero digitado depois também não tira a peça travada.
        var (kept, facts) = await table.Explain(other, moved with { EquipmentLocks = locks, AssistedRarityWeights = [new(0, 0), new(4, 0)] });
        var (loose, _) = await table.Explain(other, moved with { EquipmentLocks = locks });
        Assert.Contains(locks, item => Held(free[item.Slot]) != item.ModelId);
        Assert.All(locks, item =>
        {
            Assert.Equal((item.ModelId, item.ModelId), (Held(kept.Candidates[item.Slot]), Held(loose.Candidates[item.Slot])));
            var fact = facts[item.Slot].Equipment!.Single(piece => piece.Placement == EquipmentPlacement.PrimaryHand);
            Assert.Equal((Master, item.ModelId, null), (fact.Origin, fact.ModelId, fact.Chance));
        });
        // Quem não tem trava continua com o mesmo sorteio de antes.
        Assert.Equal(JsonSerializer.Serialize(free[10..]), JsonSerializer.Serialize(loose.Candidates[10..]));

        async Task<string?> Refused(EquipmentLock[] bad, GenerationStarterRequest? from = null) => (await table.Service.Prepare(table.Campaign, table.Gm, other, (from ?? moved) with { EquipmentLocks = bad })).Error;
        foreach (var bad in new EquipmentLock[][] { [], [new(99, EquipmentPlacement.PrimaryHand)], [new(0, EquipmentPlacement.Carried, "pack", "1")], [new(0, EquipmentPlacement.PrimaryHand, "pack", "1")],
            [new(0, EquipmentPlacement.WornArmor)], [new(0, EquipmentPlacement.PrimaryHand, "common")], [locks[0], locks[0]] })
            Assert.Equal("generation_equipment_lock_invalid", await Refused(bad));
        Assert.Equal("generation_equipment_lock_invalid", await Refused([new(0, EquipmentPlacement.PrimaryHand)], moved with { AssistedEquipment = false, Equipment = [Hand("common")] }));
        // A bigorna não cabe na carga de ninguém: travá-la é recusado, e não trocado em silêncio.
        Assert.Equal("generation_equipment_lock_unfit", await Refused([new(0, EquipmentPlacement.PrimaryHand, "anvil", "1")]));
    }

    // D09-153: a preparação do lote é recusada inteira, e a conferência diz exatamente quem não fecha sozinho.
    [PostgresFact]
    public async Task TheCheckNamesOnlyWhoCannotCloseAndTheOthersStillPrepare()
    {
        await using var table = await Open();
        var hard = VoxLearningTests.Definition("vox-hard", grade: 3);
        var commands = new CampaignService(table.Store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System);
        Assert.True((await commands.Execute(table.Campaign, table.Gm, new(Guid.NewGuid(), (await table.State()).Revision, CampaignAction.Assets,
            AssetChange: new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [hard]), Reason: "Fixture")))).IsSuccess);
        var (draft, request) = await table.Draft(12, 3);
        var state = await table.State();
        // Quem alcança a INT 40 do Grau 3, contado direto na prévia.
        var able = GenerationQuickPreview.Build(state, table.Gm.Id, new(state.Revision, "42", 12, 3, 1, 10000, .25m)).Value!.Candidates
            .Where(row => row.Attributes.Single(item => item.Kind == AttributeKind.Intelligence).Base >= 40).Select(row => row.Slot).ToArray();
        Assert.True(able.Length is > 0 and < 12, string.Join(",", GenerationQuickPreview.Build(state, table.Gm.Id, new(state.Revision, "42", 12, 3, 1, 10000, .25m)).Value!.Candidates.Select(row => row.Attributes[4].Base)));
        var asked = request with { InitialVox = [new(hard.Id, hard.Version)] };
        Assert.Equal("vox_learning_intelligence_insufficient", (await table.Service.Prepare(table.Campaign, table.Gm, draft, asked)).Error);
        var before = JsonSerializer.Serialize(await table.State());
        var check = await table.Service.Check(table.Campaign, table.Gm, draft, asked);
        Assert.True(check.IsSuccess, check.Error);
        Assert.Equal(Enumerable.Range(0, 12).Select(slot => (slot, able.Contains(slot) ? null : "vox_learning_intelligence_insufficient")), check.Value!.Candidates.Select(row => (row.Slot, row.Error)));
        Assert.All((await table.Service.Check(table.Campaign, table.Gm, draft, request)).Value!.Candidates, row => Assert.Null(row.Error));
        Assert.Equal(before, JsonSerializer.Serialize(await table.State()));

        // Só com os que cabem, o mesmo pedido fecha.
        GenerationQuickReviewRow[] review = [.. request.Review.Select(row => row with { Selected = able.Contains(row.Slot) })];
        var saved = await new GenerationQuickDrafts(new GenerationDraftService(table.Store)).Save(table.Campaign, table.Gm, new(draft, 1, GenerationQuickPreview.Version,
            GenerationSeed.CurrentAlgorithmVersion, new(state.Revision, "42", 12, 3, 1, 10000, .25m), review, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var ready = await table.Service.Prepare(table.Campaign, table.Gm, draft, asked with { ExpectedDraftRevision = 2, Review = review });
        Assert.Equal(able, ready.Value!.Candidates.Select(row => row.Slot));

        var other = await GenerationDraftPersistenceTests.User(table.Db);
        Assert.Equal("not_found", (await table.Service.Check(table.Campaign, other, draft, asked)).Error);
        Assert.Equal("stale_generation_draft_revision", (await table.Service.Check(table.Campaign, table.Gm, draft, asked)).Error);
        Assert.Equal("generation_quick_readiness_unsaved_review", (await table.Service.Check(table.Campaign, table.Gm, draft, asked with { ExpectedDraftRevision = 2 })).Error);
    }

    // Quatro Vox no alcance de todos e um que ninguém aprende: a chance de cada um é a parte dos elegíveis que coube na lista.
    [PostgresFact]
    public async Task EachVoxSaysWhetherTheMasterChoseItOrTheListWasDrawn()
    {
        await using var table = await Open();
        var pins = new[] { "a", "b", "c", "d" }.Select(id => new DefinitionPin($"vox-{id}", "1")).ToArray();
        var commands = new CampaignService(table.Store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System);
        var definitions = pins.Select(pin => VoxLearningTests.Definition(pin.Id)).Append(VoxLearningTests.Definition("vox-high", grade: 9)).ToArray();
        pins = [.. definitions.Select(item => new DefinitionPin(item.Id, item.Version))];
        var imported = await commands.Execute(table.Campaign, table.Gm, new(Guid.NewGuid(), (await table.State()).Revision, CampaignAction.Assets,
            AssetChange: new(AssetAction.ImportCatalog, Catalog: new(Manifestations: definitions), Reason: "Fixture")));
        Assert.True(imported.IsSuccess, imported.Error);
        var (draft, request) = await table.Draft(20, 3);
        Assert.All((await table.Explain(draft, request)).Rows, row => Assert.Null(row.Vox));

        var (_, manual) = await table.Explain(draft, request with { InitialVox = pins[..2] });
        Assert.All(manual, row => Assert.Equal([(pins[0].Id, Master, null), (pins[1].Id, Master, null)], row.Vox!.Spells.Select(item => (item.Id, item.Origin, item.Chance))));

        var (made, drawn) = await table.Explain(draft, request with { InitialVox = pins, AssistedVoxLimit = 1 });
        Assert.All(drawn, row =>
        {
            Assert.Equal(made.Candidates[row.Slot].Vox!.Learned.Select(item => item.Pin.Id), row.Vox!.Spells.Select(item => item.Id));
            var spell = Assert.Single(row.Vox.Spells);
            Assert.Equal((Drawn, 1d / made.Candidates[row.Slot].Vox!.Assisted!.Eligible), (spell.Origin, spell.Chance));
        });
        Assert.All(made.Candidates, row => Assert.Equal(4, row.Vox!.Assisted!.Eligible));
        // Em 20 fichas com chance de 1 em 4, os quatro aparecem.
        Assert.Equal(4, drawn.Select(row => row.Vox!.Spells[0].Id).Distinct().Count());

        // Cabem todos os que a ficha poderia aprender: indicados pelo mestre, mas sem alternativa no sorteio.
        var (_, all) = await table.Explain(draft, request with { InitialVox = [.. pins[..2], pins[4]], AssistedVoxLimit = 2 });
        Assert.All(all, row => Assert.All(row.Vox!.Spells, item => Assert.Equal((Determined, 1d), (item.Origin, item.Chance))));

        var (_, some) = await table.Explain(draft, request with { InitialVox = pins[..2], VoxPercent = 50 });
        Assert.All(some, row => Assert.Equal(50m, row.Vox!.Percent));
        Assert.Contains(some, row => row.Vox!.Known);
        Assert.Contains(some, row => row.Vox is { Known: false, Spells.Length: 0 });
    }
}
