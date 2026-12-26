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
public sealed class ScenarioReadingTests
{
    private static ItemModel Weapon(string id, int rarity, AttributeKind[] attributes, string family = "swords") => new(id, "1", $"Arma {id}", ItemKind.Weapon, "Fixture", true, WeightKg: 3,
        MaximumIntegrity: 100, Rarity: rarity, Weapon: new(family, [new(1, 6)], attributes, 1, 1));
    private static readonly ItemModel Shield = new("shield", "1", "Escudo", ItemKind.Shield, "Fixture", true, WeightKg: 4, MaximumIntegrity: 60, Defense: new("shield", 0, 2, 0, 0));
    private static readonly ItemModel Armor = new("armor", "1", "Couro", ItemKind.Armor, "Fixture", true, WeightKg: 5, MaximumIntegrity: 60, Defense: new("light", 1, 0, 0, .1m));
    private static SheetState Fighter(int rank)
    {
        var sheet = SheetRules.Create();
        return sheet with
        {
            Attributes = [.. sheet.Attributes.Select(item => item with { InvestedPoints = item.Kind switch { AttributeKind.Strength => 27, AttributeKind.Speed => 9, _ => 0 } })],
            Masteries = rank == 0 ? [] : [new("swords", rank, 0, rank)]
        };
    }

    // Tudo contado de novo por fora: 20 faces, todas as somas dos dados, 19 não é crítico, 1 erra e 20 acerta sempre.
    [Theory]
    [InlineData(0, 0, 14)]
    [InlineData(1, 2, 14)]
    [InlineData(2, 0, 40)]
    [InlineData(2, 4, 0)]
    public void HitAndDamageMatchEveryFaceAndEveryDiceSumCountedByHand(int rank, int rarity, int defense)
    {
        var sheet = Fighter(rank);
        var weapon = Assert.Single(ScenarioReading.Read(sheet, [(EquipmentPlacement.PrimaryHand, Weapon("a", rarity, [AttributeKind.Strength]))], default, new(new(defense, 3))).Weapons!);
        var strength = SheetRules.Derive(sheet).Value!.Single(item => item.Kind == AttributeKind.Strength);
        var sums = new[] { 0 }.AsEnumerable();
        for (var die = 0; die < 1 + rank; die++)
            sums = sums.SelectMany(sum => Enumerable.Range(1, 6).Select(face => sum + face)).ToArray();
        decimal hits = 0, damage = 0, capped = 0;
        foreach (var face in Enumerable.Range(1, 20).Where(face => face == 20 || face != 1 && face + strength.Modifier + rank + rarity >= defense))
        {
            hits++;
            damage += sums.Average(sum => Math.Floor(sum * strength.Effective / 100 * (face == 20 ? 1.5m : 1)));
            capped += sums.Average(sum => Math.Min(3, Math.Floor(sum * strength.Effective / 100 * (face == 20 ? 1.5m : 1))));
        }
        Assert.Equal((hits / 20, .05m), (weapon.Hit!.Value, weapon.Critical!.Value));
        Assert.Equal(damage / 20, weapon.Expected!.Value, 9);
        Assert.Equal(capped / 20, weapon.ExpectedUpToHp!.Value, 9);
        Assert.Equal((sums.Min() * strength.Effective / 100, sums.Max() * strength.Effective / 100), (weapon.MinimumDamage!.Value, weapon.MaximumDamage!.Value));
        Assert.Null(weapon.Unavailable);
    }

    [Fact]
    public void EachWeaponKeepsItsOwnAttributesAndUnknownIsNeverZero()
    {
        var sheet = Fighter(0);
        var sword = Weapon("sword", 0, [AttributeKind.Speed, AttributeKind.Strength]);
        var bow = Weapon("bow", 1, [AttributeKind.Precision], "bows");
        var report = ScenarioReading.Read(sheet, [(EquipmentPlacement.SecondaryHand, bow), (EquipmentPlacement.PrimaryHand, sword), (EquipmentPlacement.Carried, sword with { Id = "spare" })], default, new(new(12)));
        // Um resultado por atributo permitido: quem escolhe o atributo é o mestre, na hora do golpe. Arma guardada não conta.
        Assert.Equal([("sword", AttributeKind.Strength), ("sword", AttributeKind.Speed), ("bow", AttributeKind.Precision)], report.Weapons!.Select(item => (item.ModelId, item.Attribute)));
        Assert.Equal([false, false, true], report.Weapons!.Select(item => item.NeedsAmmunition));
        Assert.All(report.Weapons!, item => Assert.Null(item.ExpectedUpToHp));
        Assert.True(report.Weapons![0].Expected > report.Weapons[1].Expected);
        // Sem alvo digitado não há conta de ataque; com alvo e sem arma, a lista vem vazia.
        Assert.Null(ScenarioReading.Read(sheet, [(EquipmentPlacement.PrimaryHand, sword)], default, new(IncomingAttack: 5)).Weapons);
        Assert.Empty(ScenarioReading.Read(sheet, [], default, new(new(12))).Weapons!);
        var odd = Assert.Single(ScenarioReading.Read(sheet, [(EquipmentPlacement.PrimaryHand, sword with { Weapon = sword.Weapon! with { Dice = [new(1, 6), new(1, 4)], AllowedAttributes = [AttributeKind.Strength] } })], default, new(new(12))).Weapons!);
        Assert.Equal((null, null, "weapon_profile_requires_arbitration"), (odd.Expected, odd.Hit, odd.Unavailable));
    }

    [Fact]
    public void DefensesUseTheCombatMathWithTalentsAndStopWhereTheProfileIsMissing()
    {
        var sheet = Fighter(0);
        var bonuses = new PassiveCombatBonuses(2, 3, 4, 5);
        ScenarioReport Read(int? incoming, params (EquipmentPlacement, ItemModel)[] equipped) => ScenarioReading.Read(sheet, equipped, bonuses, new(IncomingAttack: incoming, Target: new(1)));
        var expected = CombatMath.Defense(sheet, ArmorKind.None, passiveBonuses: bonuses);
        var bare = Read(3);
        Assert.Equal((expected.Passive, expected.Dodge, expected.Block, expected.Parry), (bare.Defenses!.Passive, bare.Defenses.Dodge, bare.Defenses.Block!.Value, bare.Defenses.Parry));
        decimal Evade(decimal defense) => Enumerable.Range(1, 20).Count(face => face == 1 || face != 20 && face + 3 < defense) / 20m;
        Assert.Equal(new ScenarioEvasion(Evade(expected.Passive), Evade(expected.Dodge), Evade(expected.Parry)), bare.Defenses.Evasion);
        Assert.Equal((SheetRules.HpMaximum(sheet), 5 + 9 + CombatMath.Mod(sheet, AttributeKind.Speed)), (bare.HpMaximum, bare.MovementMetres));
        Assert.Null(Read(null).Defenses!.Evasion);
        var guarded = Read(3, (EquipmentPlacement.ShieldHand, Shield));
        Assert.Null(guarded.Defenses!.Block);
        Assert.Equal(bare.Defenses.Dodge, guarded.Defenses.Dodge);
        var armored = Read(3, (EquipmentPlacement.WornArmor, Armor));
        Assert.Equal((null, ScenarioReading.ArmorUnknown), (armored.Defenses, armored.DefensesUnavailable));
        // D09-128: com os números do perfil digitados na peça, a conta é a do combate. O de uma peça não preenche o da outra.
        var (plate, wood) = (new EquipmentDefenseProfile(ArmorKind.Heavy, 1, 0), new EquipmentDefenseProfile(ArmorKind.None, 2, 5));
        (EquipmentPlacement, ItemModel)[] both = [(EquipmentPlacement.WornArmor, Armor), (EquipmentPlacement.ShieldHand, Shield)];
        var full = ScenarioReading.Read(sheet, both, bonuses, new(IncomingAttack: 3), plate, wood).Defenses!;
        var real = CombatMath.Defense(sheet, ArmorKind.Heavy, 3, 5, passiveBonuses: bonuses);
        Assert.Equal((real.Passive, real.Dodge, real.Block, real.Parry), (full.Passive, full.Dodge, full.Block!.Value, full.Parry));
        Assert.Null(ScenarioReading.Read(sheet, both, bonuses, new(IncomingAttack: 3), plate).Defenses!.Block);
        Assert.Null(ScenarioReading.Read(sheet, both, bonuses, new(IncomingAttack: 3), shield: wood).Defenses);
        Assert.Equal(bare.Defenses, ScenarioReading.Read(sheet, [], bonuses, new(IncomingAttack: 3), plate, wood).Defenses);
        // Armadura guardada não veste.
        Assert.Equal(bare.Defenses, Read(3, (EquipmentPlacement.Carried, Armor)).Defenses);
    }

    [Fact]
    public void OnlyTypedNumbersInsideTheTechnicalRangeAreRead()
    {
        foreach (var good in new ScenarioInput[] { new(new(0)), new(new(1_000_000, 1)), new(IncomingAttack: 0), new(IncomingAttack: -5), new(new(5, 1_000_000), 9) })
            Assert.True(ScenarioReading.Valid(good), good.ToString());
        foreach (var bad in new ScenarioInput?[] { null, new(), new(new(-1)), new(new(1_000_001)), new(new(5, 0)), new(new(5, 1_000_001)), new(new(5), 1_000_001), new(new(5), -1_000_001) })
            Assert.False(ScenarioReading.Valid(bad), bad?.ToString());
        var web = new JsonSerializerOptions(JsonSerializerDefaults.Web) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
        foreach (var text in new[] { """{"target":{}}""", """{"target":{"hp":5}}""", """{"target":{"defense":5,"armor":1}}""", """{"target":{"defense":5.5}}""", """{"target":{"defense":null}}""" })
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ScenarioInput>(text, web));
    }

    // D09-130: três golpes contra o mesmo HP, com todas as sequências de faces e dados contadas por fora.
    [Theory]
    [InlineData(1, 14, 3)]
    [InlineData(1, 14, 7)]
    [InlineData(2, 25, 12)]
    public void SeveralTurnsMatchEverySequenceCountedByHand(int rank, int defense, int hp)
    {
        var sheet = Fighter(rank);
        var item = (EquipmentPlacement.PrimaryHand, Weapon("a", 0, [AttributeKind.Strength]));
        var weapon = Assert.Single(ScenarioReading.Read(sheet, [item], default, new(new(defense, hp), Horizon: new(3))).Weapons!);
        var strength = SheetRules.Derive(sheet).Value!.Single(entry => entry.Kind == AttributeKind.Strength);
        var sums = new[] { 0 };
        for (var die = 0; die < 1 + rank; die++)
            sums = [.. sums.SelectMany(sum => Enumerable.Range(1, 6).Select(face => sum + face))];
        var blow = Enumerable.Range(1, 20).SelectMany(face => sums.Select(sum => face == 20 || face != 1 && face + strength.Modifier + rank >= defense
            ? (int)Math.Floor(sum * strength.Effective / 100 * (face == 20 ? 1.5m : 1)) : 0)).GroupBy(damage => damage).ToDictionary(group => group.Key, group => (decimal)group.Count() / (20 * sums.Length));
        var one = blow.Where(first => first.Key >= hp).Sum(first => first.Value);
        var two = blow.Sum(first => blow.Where(second => first.Key + second.Key >= hp).Sum(second => first.Value * second.Value));
        var three = blow.Sum(first => blow.Sum(second => blow.Where(third => first.Key + second.Key + third.Key >= hp).Sum(third => first.Value * second.Value * third.Value)));
        Assert.True(three is > 0 and < 1);
        Assert.Equal(3, weapon.Horizon!.Down!.Length);
        Assert.Equal(one, weapon.Horizon.Down[0], 9);
        Assert.Equal(two, weapon.Horizon.Down[1], 9);
        Assert.Equal(three, weapon.Horizon.Down[2], 9);
        Assert.Equal(3 * weapon.Expected!.Value, weapon.Horizon.Expected);
        // Sem HP digitado não há chance de derrubar. Sem turnos, a conta antiga não muda.
        Assert.Null(ScenarioReading.Read(sheet, [item], default, new(new(defense), Horizon: new(3))).Weapons![0].Horizon!.Down);
        Assert.Equal(weapon with { Horizon = null }, ScenarioReading.Read(sheet, [item], default, new(new(defense, hp))).Weapons![0]);
    }

    [Fact]
    public void EnergyByTurnIsPaidByTheRealEngineWithLimitControlAndOverload()
    {
        var sheet = SheetRules.Create();
        sheet = sheet with { Secrets = sheet.Secrets with { EnergyStock = 10000 }, Resources = new(Health: new(LifeState.Alive), ControlLevel: 2) };
        var energy = EnergyRules.Derive(sheet).Value!;
        sheet = sheet with { CurrentEnergy = energy.Reserve };
        ScenarioEnergy Read(int turns, ScenarioEnergyUse use) => ScenarioReading.Read(sheet, [], default, new(Horizon: new(turns, use))).Energy!;
        // Controle de 80%: 10 custa 13, e cada repetição seguida acrescenta 25% da referência.
        var read = Read(4, new(10, 8));
        Assert.Equal((energy.Reserve, null), (read.Start, read.Stop));
        Assert.Equal([13m, 16m, 19m, 22m], read.Turns.Select(turn => turn.Cost));
        Assert.Equal([0m, 10m, 10m, 10m], read.Turns.Select(turn => turn.Maintenance));
        Assert.Equal(energy.Reserve - 100, read.Turns[^1].Balance);
        // A manutenção sozinha não acumula sobrecarga.
        Assert.Equal([0m, 10m, 10m], Read(3, new(Maintenance: 8)).Turns.Select(turn => turn.Maintenance));
        // Para no motivo do motor, guardando só as rodadas pagas por inteiro.
        var over = Read(5, new((int)(energy.Limit * .8m)));
        Assert.Equal((1, "energy_limit_exceeded"), (over.Turns.Length, over.Stop));
        sheet = sheet with { CurrentEnergy = 30 };
        var brief = Read(5, new(10));
        Assert.Equal((2, "insufficient_energy", 1m), (brief.Turns.Length, brief.Stop, brief.Turns[^1].Balance));
        Assert.Equal(30, sheet.CurrentEnergy);
    }

    [Fact]
    public void HorizonNeedsTurnsAndSomethingToRepeat()
    {
        foreach (var good in new ScenarioInput[] { new(new(5), Horizon: new(1)), new(Horizon: new(20, new(1))), new(Horizon: new(2, new(Maintenance: 5))) })
            Assert.True(ScenarioReading.Valid(good), good.ToString());
        foreach (var bad in new ScenarioInput[] { new(Horizon: new(3)), new(IncomingAttack: 3, Horizon: new(3)), new(new(5), Horizon: new(0)), new(new(5), Horizon: new(21)), new(Horizon: new(3, new())),
            new(Horizon: new(3, new(0))), new(Horizon: new(3, new(-1))), new(Horizon: new(3, new(Maintenance: 0))), new(Horizon: new(3, new(1_000_001))) })
            Assert.False(ScenarioReading.Valid(bad), bad.ToString());
        // Combinações demais ficam sem chance, com motivo, e não com zero.
        var heavy = Weapon("a", 0, [AttributeKind.Strength]) with { Weapon = new("swords", [new(2, 1000)], [AttributeKind.Strength], 1, 1) };
        var read = ScenarioReading.Read(Fighter(0), [(EquipmentPlacement.PrimaryHand, heavy)], default, new(new(5, 1_000_000), Horizon: new(20))).Weapons![0];
        Assert.Equal((null, ScenarioReading.DownLimit), (read.Horizon!.Down, read.Horizon.DownUnavailable));
        // HP que nem todos os golpes no máximo alcançam: a chance é zero de verdade.
        var light = ScenarioReading.Read(Fighter(0), [(EquipmentPlacement.PrimaryHand, Weapon("b", 0, [AttributeKind.Strength]))], default, new(new(5, 1_000_000), Horizon: new(20))).Weapons![0];
        Assert.Equal(new decimal[20], light.Horizon!.Down);
    }

    [PostgresFact]
    public async Task TheReadingUsesThePreparedSheetsAndWritesNothing()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var store = new CampaignStore(db);
        var gm = await GenerationDraftPersistenceTests.User(db);
        var other = await GenerationDraftPersistenceTests.User(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Scenario fixture", default);
        async Task<CampaignState> State() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<string> Stored()
        {
            await using var query = db.CreateCommand("SELECT (SELECT md5(state::text) FROM app_campaigns WHERE id=$1) || (SELECT count(*) FROM campaign_events WHERE campaign_id=$1) || '/' || (SELECT count(*) FROM generation_draft_revisions WHERE campaign_id=$1)");
            query.Parameters.AddWithValue(campaign);
            return (string)(await query.ExecuteScalarAsync())!;
        }
        var commands = new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), (await State()).Revision, CampaignAction.Assets,
            AssetChange: new(AssetAction.ImportCatalog, Catalog: new(Items: [Weapon("sword", 1, [AttributeKind.Strength])]), Reason: "Fixture")))).IsSuccess);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), (await State()).Revision, CampaignAction.InstallReviewedStarterTalents, Reason: "Fixture"))).IsSuccess);
        var state = await State();
        var draft = Guid.NewGuid();
        GenerationQuickReviewRow[] review = [.. Enumerable.Range(0, 3).Select(slot => new GenerationQuickReviewRow(slot, true, slot != 1, false, $"NPC {slot}"))];
        var saved = await new GenerationQuickDrafts(new GenerationDraftService(store)).Save(campaign, gm, new(draft, 0, GenerationQuickPreview.Version,
            GenerationSeed.CurrentAlgorithmVersion, new(state.Revision, "42", 3, 3, 1, 10000, .25m), review, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var service = new GenerationStarterConfirmation(store, TimeProvider.System);
        var selection = new GenerationStarterRequest(1, state.Revision, review, [new("sword", "1", EquipmentPlacement.PrimaryHand)],
            TalentPreferences: [new("DF01", CandidateTalentPreference.Required), new("MB01", CandidateTalentPreference.Required)]);
        var preview = (await service.Prepare(campaign, gm, draft, selection)).Value!;
        var before = await Stored();
        var request = new GenerationStarterScenarioRequest(preview.Seal, selection, new(new(14, 20), 6, new(4, new(20, 10))));
        var read = await service.Evaluate(campaign, gm, draft, request);
        Assert.True(read.IsSuccess, read.Error);
        Assert.Equal((preview.Seal, request.Scenario), (read.Value!.Seal, read.Value.Scenario));
        Assert.Equal([0, 2], read.Value.Candidates.Select(row => row.Slot));
        Assert.Equal(JsonSerializer.Serialize(read.Value), JsonSerializer.Serialize((await service.Evaluate(campaign, gm, draft, request)).Value));

        Assert.Equal("not_found", (await service.Evaluate(campaign, other, draft, request with { Scenario = new() })).Error);
        Assert.Equal("invalid_generation_scenario", (await service.Evaluate(campaign, gm, draft, request with { Scenario = new() })).Error);
        Assert.Equal("starter_confirmation_preview_changed", (await service.Evaluate(campaign, gm, draft, request with { Selection = selection with { Equipment = null } })).Error);
        Assert.Equal("stale_revision", (await service.Evaluate(campaign, gm, draft, request with { Selection = selection with { ExpectedCampaignRevision = 0 } })).Error);
        Assert.Equal(before, await Stored());

        // As fichas criadas depois são exatamente as que foram lidas.
        Assert.True((await service.Confirm(campaign, gm, draft, new(Guid.NewGuid(), preview.Seal, selection))).IsSuccess);
        var after = await State();
        foreach (var row in read.Value.Candidates)
        {
            var sheet = after.Characters.Single(item => item.Name == row.Name).Sheet!;
            var bonuses = ReviewedStarterTalents.Bonuses(after, sheet);
            Assert.True(bonuses.Dodge > 0 && bonuses.MovementBeforeConditionMultiplier > 0);
            Assert.Equal(JsonSerializer.Serialize(row.Report), JsonSerializer.Serialize(ScenarioReading.Read(sheet, [(EquipmentPlacement.PrimaryHand, Weapon("sword", 1, [AttributeKind.Strength]))], bonuses, request.Scenario, campaign: after)));
        }
    }
}
