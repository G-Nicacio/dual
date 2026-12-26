using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using Npgsql;

namespace Dualidade.Tests;

// D09-126, 128, 156, 169, 170, 195, 200 e 225: o índice de uma ficha inteira, preparada ou já criada.
[Collection("PostgreSQL")]
public sealed class SheetPowerReadingTests
{
    private static readonly Guid Master = Guid.NewGuid(), Player = Guid.NewGuid(), Other = Guid.NewGuid(), Hero = Guid.NewGuid();
    private static readonly PowerReference Reference = SheetPower.Standard(1);

    private static SheetState Fighter(params string[] talents)
    {
        var sheet = SheetRules.Create();
        return sheet with
        {
            Secrets = sheet.Secrets with { EnergyStock = 10_000 },
            Attributes = [.. sheet.Attributes.Select(item => item with { InvestedPoints = item.Kind switch { AttributeKind.Strength => 40, AttributeKind.Speed => 40, AttributeKind.Constitution => 40, _ => 0 } })],
            Masteries = [new("long-blades", 2, 0, 2)],
            Talents = [.. talents.Select(id => new TalentAcquisition(id, ReviewedStarterTalents.Definitions().Single(item => item.Id == id).Version, 1))]
        };
    }
    private static CampaignState State(SheetState sheet)
    {
        CampaignState state = new(Guid.NewGuid(), "Fixture", 7, [new(Master, CampaignRole.GameMaster), new(Player, CampaignRole.Player), new(Other, CampaignRole.Player)],
            [new(Hero, "Próprio", "", "", "", false, null, Sheet: sheet)], [new(Hero, Player, true)], [new(Hero, Other)], [], [], [], [], []);
        var installed = ReviewedStarterTalents.Install(state, Master, "fixture");
        Assert.True(installed.IsSuccess, installed.Error);
        return installed.Value!;
    }
    private static SheetPowerReport Read(SheetState sheet, SheetProtection? protection = null, PowerReference? reference = null, bool armed = false)
    {
        var read = SheetPowerReading.Read(State(sheet), sheet, reference ?? Reference, protection ?? new(), armed);
        Assert.True(read.IsSuccess, read.Error);
        return read.Value!;
    }
    private static SheetPowerDimension Of(SheetPowerReport report, OptimizationMeasure measure) => report.Dimensions.Single(item => item.Measure == measure);

    [Fact]
    public void EachSourceShowsItsShareAndTheSharesAddUpToTheIndex()
    {
        var plate = new EquipmentDefenseProfile(ArmorKind.Heavy, 0, 0);
        var report = Read(Fighter("DF01", "MB01"), new(plate));
        Assert.All(report.Dimensions, item =>
        {
            Assert.Equal(decimal.Round(100 * item.Value!.Value / item.Reference, 1, MidpointRounding.AwayFromZero), item.Index);
            Assert.Equal(item.Index, item.Sheet + item.Talents + item.Protection);
        });
        // Passadas Longas só mexe no deslocamento; Reflexo Defensivo, na resistência; a armadura, só na resistência.
        Assert.Equal([OptimizationMeasure.Endurance, OptimizationMeasure.Movement], report.Dimensions.Where(item => item.Talents != 0).Select(item => item.Measure));
        Assert.Equal([OptimizationMeasure.Endurance], report.Dimensions.Where(item => item.Protection != 0).Select(item => item.Measure));
        Assert.True(Of(report, OptimizationMeasure.Movement).Talents > 0 && Of(report, OptimizationMeasure.Endurance).Protection > 0);
        Assert.Equal(CombatMath.Movement(Fighter(), new(new(Guid.Empty, new(0), "", []))) + 2, Of(report, OptimizationMeasure.Movement).Value);
        // Bônus de perícia também é do talento.
        var watcher = ReviewedStarterTalents.Definitions().Single(item => item.Effects!.Single().Kind == TalentEffectKind.StarterObservation).Id;
        Assert.True(Of(Read(Fighter(watcher)), OptimizationMeasure.Skills).Talents > 0);
    }

    [Fact]
    public void TheIndexIsDeterministicAnswersEachChangeAndIgnoresNarrativeThreat()
    {
        var sheet = Fighter("DF01");
        var first = JsonSerializer.Serialize(Read(sheet));
        Assert.Equal(first, JsonSerializer.Serialize(Read(sheet)));
        // Nível de ameaça, raça e aspecto são narrativos: não entram na conta (separação do NA).
        Assert.Equal(first, JsonSerializer.Serialize(Read(sheet with { Secrets = sheet.Secrets with { Threat = "Calamidade", RealRace = "Outra", AvatarAspect = "Outro" } })));
        // Mais força aumenta o dano e nada além do que depende dela.
        var stronger = Read(sheet with { Attributes = [.. sheet.Attributes.Select(item => item.Kind == AttributeKind.Strength ? item with { InvestedPoints = 60 } : item)] });
        Assert.True(Of(stronger, OptimizationMeasure.Attack).Index > Of(Read(sheet), OptimizationMeasure.Attack).Index);
        foreach (var same in new[] { OptimizationMeasure.Endurance, OptimizationMeasure.Movement, OptimizationMeasure.Initiative, OptimizationMeasure.Skills })
            Assert.Equal(Of(Read(sheet), same), Of(stronger, same));
        // Referência mais forte, índice menor. A versão e a referência entram na identidade da leitura.
        Assert.True(Of(Read(sheet, reference: SheetPower.Standard(6)), OptimizationMeasure.Attack).Index < Of(Read(sheet), OptimizationMeasure.Attack).Index);
        Assert.Equal(SheetPowerReading.Fingerprint(new(3, 1, 10_000)), SheetPowerReading.Fingerprint(new(3, 1.00m, 10_000.0m)));
        Assert.Equal(4, new[] { new PowerReference(3, 1, 10_000), new(4, 1, 10_000), new(3, 2, 10_000), new(3, 1, 20_000) }.Select(SheetPowerReading.Fingerprint).Distinct().Count());
        Assert.Equal("invalid_power_reference", SheetPowerReading.Read(State(sheet), sheet, new(11, 1, 0), new(), false).Error);
    }

    [Fact]
    public void WhatTheSheetHasAndTheMathCannotSeeIsWrittenAndNeverZero()
    {
        Assert.Empty(Read(Fighter("DF01")).Gaps);
        var unknown = Read(Fighter(), new(ArmorUnknown: true, ShieldUnknown: true), armed: true);
        Assert.Equal([PowerGap.Weapon, PowerGap.ArmorNumbers, PowerGap.ShieldNumbers], unknown.Gaps);
        Assert.Equal((null, null), (Of(unknown, OptimizationMeasure.Endurance).Value, Of(unknown, OptimizationMeasure.Endurance).Index));
        Assert.NotNull(Of(unknown, OptimizationMeasure.Attack).Index);
        // MB02 vale na corrida, que esta conta não mede; MB01 já está nela.
        Assert.Equal([PowerGap.TalentEffects], Read(Fighter("MB01", "MB02")).Gaps);
        var sheet = Fighter();
        var special = Read(sheet with { Secrets = sheet.Secrets with { Access = new(Innate: true, Relic: true, FirstEcho: true, Avatar: true) } });
        Assert.Equal([PowerGap.Relic, PowerGap.FirstEcho, PowerGap.Avatar, PowerGap.NonconventionalNature], special.Gaps);
    }

    [Fact]
    public void AnOngoingEncounterLendsItsNumbersAndAWornPieceWithoutThemStaysUnknown()
    {
        var sheet = Fighter();
        ItemModel armor = new("armor", "1", "Couro", ItemKind.Armor, "Fixture", true, Defense: new("light", 1, 0, 0, .1m));
        var worn = State(sheet) with { Assets = new(new(Items: [armor]), Items: [new("a", "armor", "1", "Couro", Hero, "equipado", "armadura", 10)]) };
        Assert.Equal([PowerGap.ArmorNumbers], SheetPower.Master(worn, Master, Hero, Reference).Value!.Report.Gaps);
        // Guardada na mochila, não veste.
        Assert.Empty(SheetPower.Master(worn with { Assets = worn.Assets! with { Items = [worn.Assets.Items![0] with { Slot = null, Position = "mochila" }] } }, Master, Hero, Reference).Value!.Report.Gaps);
        var fighting = worn with { Encounters = [new("e", "Luta", "v", "42", 0, [new(new(Hero, new(0), "Fixture", [], Armor: ArmorKind.Light, DefenseBonus: 1))], [Hero])] };
        var read = SheetPower.Master(fighting, Master, Hero, Reference).Value!.Report;
        Assert.Empty(read.Gaps);
        Assert.Equal(JsonSerializer.Serialize(Read(sheet, new(new(ArmorKind.Light, 1, 0)))), JsonSerializer.Serialize(read));
        Assert.Equal([PowerGap.ArmorNumbers], SheetPower.Master(fighting with { Encounters = [fighting.Encounters![0] with { Ended = true }] }, Master, Hero, Reference).Value!.Report.Gaps);
    }

    [Fact]
    public void ThePlayerSeesOnlyTheirOwnIndexAndOnlyAfterTheMasterAllowsIt()
    {
        var sheet = Fighter("DF01") with { Secrets = new(RealRace: "Segredo", EnergyStock: 10_000, Access: new(Relic: true)) };
        var state = State(sheet);
        Assert.Empty(SheetPower.Own(state, Player, Hero).Value!);
        Assert.Equal("not_found", SheetPower.Master(state, Player, Hero, Reference).Error);
        Assert.Equal("not_found", SheetPower.Master(state, Master, Guid.NewGuid(), Reference).Error);
        CampaignState Set(CampaignState current, int level, bool enabled)
        {
            var change = GenerationPowerIndexDisclosures.Apply(current, Master, new(Guid.NewGuid(), current.Revision, CampaignAction.SetPowerIndexDisclosure, TargetId: Hero, UserId: Player,
                Reason: "Fixture", PowerIndexDisclosure: new(SheetPowerReading.Fingerprint(SheetPower.Standard(level)), enabled)));
            Assert.True(change.IsSuccess, change.Error);
            return change.Value!;
        }
        var allowed = Set(state, 3, true);
        var own = Assert.Single(SheetPower.Own(allowed, Player, Hero).Value!);
        Assert.Equal(SheetPower.Standard(3), own.Reference);
        var full = SheetPower.Master(allowed, Master, Hero, SheetPower.Standard(3)).Value!;
        Assert.Equal([Player], full.Grants);
        Assert.Empty(SheetPower.Master(allowed, Master, Hero, SheetPower.Standard(4)).Value!.Grants);
        Assert.Equal(full.Report.Dimensions.Select(item => (item.Measure, item.Index)), own.Dimensions.Select(item => (item.Measure, item.Index)));
        // Nem valores, nem fontes, nem a pista de que existe uma Relíquia.
        var sent = JsonSerializer.Serialize(own);
        Assert.All(new[] { "Gap", "Talents", "Value", "Segredo", "Relic" }, word => Assert.DoesNotContain(word, sent, StringComparison.OrdinalIgnoreCase));
        // Quem só tem leitura da ficha, quem não é da campanha e quem perdeu a liberação.
        Assert.Empty(SheetPower.Own(allowed, Other, Hero).Value!);
        Assert.Equal("not_found", SheetPower.Own(allowed, Guid.NewGuid(), Hero).Error);
        Assert.Empty(SheetPower.Own(Set(allowed, 3, false), Player, Hero).Value!);
    }

    [PostgresFact]
    public async Task ThePreparedReadingIsTheOneTheCreatedCharacterHas()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var store = new CampaignStore(db);
        var gm = await GenerationDraftPersistenceTests.User(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Power fixture", default);
        async Task<CampaignState> State() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        var commands = new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), (await State()).Revision, CampaignAction.InstallReviewedStarterTalents, Reason: "Fixture"))).IsSuccess);
        var state = await State();
        var draft = Guid.NewGuid();
        GenerationQuickReviewRow[] review = [.. Enumerable.Range(0, 2).Select(slot => new GenerationQuickReviewRow(slot, true, true, false, $"NPC {slot}"))];
        Assert.True((await new GenerationQuickDrafts(new GenerationDraftService(store)).Save(campaign, gm, new(draft, 0, GenerationQuickPreview.Version,
            GenerationSeed.CurrentAlgorithmVersion, new(state.Revision, "42", 2, 3, 1, 10000, .25m), review, SheetRules.MasteryBudgetVersion))).IsSuccess);
        var service = new GenerationStarterConfirmation(store, TimeProvider.System);
        var selection = new GenerationStarterRequest(1, state.Revision, review, TalentPreferences: [new("DF01", CandidateTalentPreference.Required), new("MB01", CandidateTalentPreference.Required)]);
        var preview = (await service.Prepare(campaign, gm, draft, selection)).Value!;
        var request = new GenerationStarterPowerRequest(preview.Seal, selection, SheetPower.Standard(3));
        var read = await service.Power(campaign, gm, draft, request);
        Assert.True(read.IsSuccess, read.Error);
        Assert.Equal([0, 1], read.Value!.Candidates.Select(row => row.Slot));
        Assert.All(read.Value.Candidates, row => Assert.True(Of(row.Report, OptimizationMeasure.Movement).Talents > 0));
        Assert.Equal("invalid_power_reference", (await service.Power(campaign, gm, draft, request with { Reference = new(0, 1, 0) })).Error);
        Assert.Equal("starter_confirmation_preview_changed", (await service.Power(campaign, gm, draft, request with { Seal = new('A', 64) })).Error);
        Assert.Equal("not_found", (await service.Power(campaign, await GenerationDraftPersistenceTests.User(db), draft, request)).Error);
        Assert.Equal(state.Revision, (await State()).Revision);

        Assert.True((await service.Confirm(campaign, gm, draft, new(Guid.NewGuid(), preview.Seal, selection))).IsSuccess);
        var after = await State();
        foreach (var row in read.Value.Candidates)
            Assert.Equal(JsonSerializer.Serialize(row.Report), JsonSerializer.Serialize(SheetPower.Master(after, gm.Id, after.Characters.Single(item => item.Name == row.Name).Id, request.Reference).Value!.Report));
    }
}
