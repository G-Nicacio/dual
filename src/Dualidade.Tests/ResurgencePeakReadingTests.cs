using System.Text.Json;
using System.Text.Json.Serialization;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class ResurgencePeakReadingTests
{
    private static readonly Guid Gm = Guid.NewGuid();
    private static readonly Guid Player = Guid.NewGuid();
    private static readonly Guid Hero = Guid.NewGuid();
    private static readonly int[] Typed = [4, 1, 1, 0, 1, 4];

    private static SheetState Sheet(CharacterClass kind = CharacterClass.Martial, RacialEnergyNature nature = RacialEnergyNature.Demonic)
    {
        var sheet = SheetRules.Create();
        return sheet with
        {
            Level = 3,
            HistoricalClass = kind,
            RacialIdentity = new(RacialOrigin.Hybrid, nature, HybridStage.Coexistence, "fixture"),
            Secrets = new(Potential: 1.2m, EnergyStock: 10001),
            Attributes = sheet.Attributes.Select(a => a.Kind == AttributeKind.Strength ? a with { NaturalValue = 25, NaturalBudgetCost = 10, InvestedPoints = 5 } : a).ToArray(),
            CurrentHp = 1,
            CurrentEnergy = 17,
            Resources = new(ControlLevel: 2, Health: new(Life: LifeState.Alive))
        };
    }

    private static CampaignState State(SheetState? sheet, params RelicBond[] bonds) => CandidateTalentEligibilityTests.Campaign() with
    {
        Members = [new(Gm, CampaignRole.GameMaster), new(Player, CampaignRole.Player)],
        Characters = [new(Hero, "Híbrido", "", "", "", true, null, Sheet: sheet)],
        Access = [new(Hero, Player, true)],
        Assets = new(Bonds: bonds)
    };

    private static PeakReadingRequest Request(CampaignState state, bool never = true, int[]? weights = null) =>
        new(state.Revision, never, (weights ?? Typed).Select((weight, index) => new PeakWeight((AttributeKind)index, weight)).ToArray());

    [Theory]
    [InlineData(CharacterClass.Martial, RacialEnergyNature.Demonic, 6)]
    [InlineData(CharacterClass.Supernatural, RacialEnergyNature.Divine, 10)]
    public void ReadsThePeakWithoutChangingAnythingAndIsRepeatable(CharacterClass kind, RacialEnergyNature nature, int level)
    {
        var state = State(Sheet(kind, nature));
        var before = JsonSerializer.Serialize(state);
        var result = ResurgencePeakReading.Build(state, Gm, Hero, Request(state));
        Assert.True(result.IsSuccess, result.Error);
        var reading = result.Value!;
        Assert.Equal((3, level, false), (reading.LevelNow, reading.LevelAtPeak, reading.ActivationAvailable));
        // O orçamento do ápice é gasto inteiro, os naturais ficam e peso zero não recebe ponto.
        Assert.Equal(reading.AttributeBudget, reading.Attributes.Sum(row => row.InvestedAtPeak) + state.Characters[0].Sheet!.Attributes.Sum(row => row.NaturalBudgetCost));
        Assert.Equal(25m, reading.Attributes.Single(row => row.Kind == AttributeKind.Strength).Natural);
        Assert.Equal(5, reading.Attributes.Single(row => row.Kind == AttributeKind.Strength).InvestedNow);
        Assert.Equal(0, reading.Attributes[3].InvestedAtPeak);
        Assert.Equal(Typed, reading.Attributes.Select(row => row.Weight));
        Assert.Equal((10001m, 501m, 9500m, 300m), (reading.EnergyStock, reading.ProtectedEnergy, reading.EnergyMaximumAtPeak, reading.ExperimentalIntegrity));
        Assert.Equal(SheetRules.HpMaximum(state.Characters[0].Sheet!), reading.HpMaximumNow);
        Assert.True(reading.HpMaximumAtPeak > reading.HpMaximumNow);
        Assert.Contains("resurgence_peak_and_bot_required", reading.Pending);
        Assert.Equal(JsonSerializer.Serialize(reading), JsonSerializer.Serialize(ResurgencePeakReading.Build(state, Gm, Hero, Request(state)).Value));
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void EveryFieldIsTheCoreResultAndTheOriginalSheetStaysOnTheServer()
    {
        var state = State(Sheet());
        var sheet = state.Characters[0].Sheet!;
        var reading = ResurgencePeakReading.Build(state, Gm, Hero, Request(state)).Value!;
        var core = ResurgencePeakGeneration.Build(sheet, new(state.Id, state.Revision, Hero, "outro-kit"), false,
            Typed.Select((weight, index) => (Kind: (AttributeKind)index, Weight: (decimal)weight)).ToDictionary(row => row.Kind, row => row.Weight), definitions: SheetCatalog.Masteries).Value!;
        var now = SheetRules.Derive(sheet).Value!;
        Assert.Equal((Hero, state.Revision, ResurgencePeakGeneration.Version, core.Class, core.OriginalLevel, core.PeakLevel, core.Potential, core.AttributeBudget),
            (reading.CharacterId, reading.CampaignRevision, reading.Version, reading.Class, reading.LevelNow, reading.LevelAtPeak, reading.Potential, reading.AttributeBudget));
        Assert.Equal((core.HpMaximum, core.EnergyStock, core.ProtectedEnergy, core.EnergyMaximum, core.ExperimentalIntegrity),
            (reading.HpMaximumAtPeak, reading.EnergyStock, reading.ProtectedEnergy, reading.EnergyMaximumAtPeak, reading.ExperimentalIntegrity));
        Assert.Equal(core.Pending, reading.Pending);
        Assert.Equal(core.PreservedSpent, reading.Preserved);
        Assert.Equal(core.Attributes.Select(row =>
        {
            var current = now.Single(value => value.Kind == row.Allocation.Kind);
            return new PeakAttributeReading(row.Allocation.Kind, row.Allocation.NaturalValue, sheet.Attributes.Single(value => value.Kind == row.Allocation.Kind).InvestedPoints,
                row.Allocation.InvestedPoints, current.Effective, row.Derived.Effective, current.Modifier, row.Derived.Modifier, (int)row.Weight);
        }), reading.Attributes);
        var sent = JsonSerializer.Serialize(reading);
        Assert.DoesNotContain(core.OriginalFingerprint, sent);
        Assert.DoesNotContain("OriginalSheet", sent);
    }

    [Fact]
    public void OnlyTheMasterReadsAndNothingAboutTheSheetLeaksThroughTheRefusal()
    {
        var state = State(Sheet());
        foreach (var actor in new[] { Player, Guid.NewGuid() })
            // Mesmo com pedido inválido ou velho, quem não é mestre só ouve que não existe.
            foreach (var request in new[] { Request(state), Request(state, false), Request(state) with { ExpectedRevision = 99 }, Request(state) with { Weights = [] } })
                Assert.Equal("not_found", ResurgencePeakReading.Build(state, actor, Hero, request).Error);
        Assert.Equal("not_found", ResurgencePeakReading.Build(state, Gm, Guid.NewGuid(), Request(state)).Error);
        Assert.Equal("stale_revision", ResurgencePeakReading.Build(state, Gm, Hero, Request(state) with { ExpectedRevision = state.Revision + 1 }).Error);
        Assert.Equal("resurgence_peak_sheet_required", ResurgencePeakReading.Build(State(null), Gm, Hero, Request(state)).Error);
    }

    [Fact]
    public void UnknownOrPriorUseOpenEffectsAndIneligibleOriginStopTheReading()
    {
        string? Error(SheetState sheet, bool never = true, params RelicBond[] bonds) { var state = State(sheet, bonds); return ResurgencePeakReading.Build(state, Gm, Hero, Request(state, never)).Error; }
        var sheet = Sheet();
        Assert.Equal("resurgence_usage_not_confirmed", Error(sheet, false));
        // A palavra do mestre não apaga um uso que o sistema registrou.
        Assert.Equal("resurgence_already_used_in_campaign", Error(sheet with { Resurgence = new(Guid.NewGuid(), "previous", 100, 0) }));
        Assert.Equal("resurgence_peak_identity_not_eligible", Error(sheet with { RacialIdentity = null }));
        Assert.Equal("resurgence_peak_effect_resolution_required", Error(sheet with { Modifiers = [new("temporary", AttributeKind.Strength, ModifierLayer.Temporary, ModifierOperation.Add, 10)] }));
        RelicBond Bond(Guid bearer, decimal? end, bool release) => new("bond", "relic", bearer, 0, end, "", [], true, release);
        Assert.Equal("resurgence_peak_effect_resolution_required", Error(sheet, true, Bond(Hero, null, true)));
        Assert.Null(Error(sheet, true, Bond(Hero, null, false)));
        Assert.Null(Error(sheet, true, Bond(Guid.NewGuid(), null, true)));
        Assert.Null(Error(sheet, true, Bond(Hero, 5, true)));
    }

    [Fact]
    public void WeightsAreOnlyWhatTheMasterTyped()
    {
        var state = State(Sheet());
        string? Error(params PeakWeight[] weights) => ResurgencePeakReading.Build(state, Gm, Hero, Request(state) with { Weights = weights }).Error;
        var whole = Request(state).Weights;
        Assert.Null(Error([.. whole.Reverse()]));
        foreach (var wrong in new PeakWeight[][] { [], whole[1..], [.. whole[1..], whole[1]], [.. whole, whole[0]], [.. whole[1..], new(AttributeKind.Strength, -1)], [.. whole[1..], new(AttributeKind.Strength, 1_000_001)],
            [.. whole[1..], new((AttributeKind)9, 1)], [.. whole[1..], null!], [.. whole.Select(row => row with { Weight = 0 })] })
            Assert.Equal("invalid_resurgence_peak_weights", Error(wrong));
        var web = new JsonSerializerOptions(JsonSerializerDefaults.Web) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
        const string Json = """{"expectedRevision":7,"neverUsedInCampaign":true,"weights":[{"kind":0,"weight":0}]}""";
        Assert.Equal(new PeakWeight(AttributeKind.Strength, 0), JsonSerializer.Deserialize<PeakReadingRequest>(Json, web)!.Weights[0]);
        foreach (var field in new[] { "\"expectedRevision\":7,", "\"neverUsedInCampaign\":true,", "\"kind\":0,", ",\"weight\":0", ",\"weights\":[{\"kind\":0,\"weight\":0}]" })
        {
            Assert.Contains(field, Json);
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<PeakReadingRequest>(Json.Replace(field, ""), web));
        }
    }
}
