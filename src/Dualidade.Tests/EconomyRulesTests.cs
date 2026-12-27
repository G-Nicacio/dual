using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

// ECO-01 a 11 e 16, na parte que é conta pura. Os números são sintéticos ou exemplos do documento; nenhum é cânone de país ou corporação.
public sealed class EconomyRulesTests
{
    private static EconomyValue V(decimal amount) => EconomyValue.Of(amount);
    private static PriceFactors Sword(int? rarity = 4) => new(V(1000), rarity, V(2.6m), V(1.2m), V(2), V(1), V(1.5m));

    [Fact]
    public void SevenCountriesExistWithoutInventedDataAndKeepTheirIdWhenNamed()
    {
        var start = EconomyRules.Provisional();
        Assert.Null(EconomyRules.Validate(start));
        Assert.Equal(7, start.Countries.Length);
        Assert.Equal("pais-0", Assert.Single(start.Countries, country => country.Hyperpower).Id);
        Assert.All(start.Countries, country => Assert.Equal((EconomyValue.Unset, EconomyValue.Unset), (country.Population, country.InitialPriceLevel)));
        var named = EconomyRules.UpdateCountry(start, start.Countries[3] with { Name = "Nome de teste", Population = V(0) });
        Assert.True(named.IsSuccess, named.Error);
        Assert.Equal(start.Countries.Select(country => country.Id), named.Value!.Countries.Select(country => country.Id));
        Assert.Equal((V(0), 2, 2), (named.Value.Countries[3].Population, named.Value.Countries[3].Revision, named.Value.Revision));
        Assert.NotEqual(EconomyValue.Unset, named.Value.Countries[3].Population);
        Assert.Equal("economy_revision_changed", EconomyRules.UpdateCountry(named.Value, start.Countries[3]).Error);
        Assert.Equal("economy_country_unknown", EconomyRules.UpdateCountry(start, start.Countries[0] with { Id = "pais-9" }).Error);
        Assert.Equal("economy_country_invalid", EconomyRules.UpdateCountry(start, start.Countries[1] with { Hyperpower = true }).Error);
        Assert.Equal("economy_value_invalid", EconomyRules.UpdateCountry(start, start.Countries[1] with { Population = new(EconomyValueState.NotConfigured, 5) }).Error);
        Assert.Equal("economy_basket_invalid", EconomyRules.UpdateCountry(start, start.Countries[1] with { Basket = [new("moradia", 99)] }).Error);
        var restored = JsonSerializer.Deserialize<EconomyConfiguration>(JsonSerializer.Serialize(named.Value))!;
        Assert.Equal(JsonSerializer.Serialize(named.Value), JsonSerializer.Serialize(restored));
    }

    [Fact]
    public void TheApprovedExampleCostsWhatTheDocumentSays()
    {
        Assert.Equal(468_000, EconomyRules.Price(Sword()).Value!.Credits);
        Assert.Equal(50_000, EconomyRules.Price(new(V(1000), 4, EconomyValue.NotApplicable, V(1), V(1), V(1), V(1))).Value!.Credits);
        long[] byRarity = [1000, 2000, 5000, 15_000, 50_000];
        for (var rarity = 0; rarity < byRarity.Length; rarity++)
            Assert.Equal(byRarity[rarity], EconomyRules.Price(new(V(1000), rarity, EconomyValue.NotApplicable, V(1), V(1), V(1), V(1))).Value!.Credits);
        Assert.Equal(1000, EconomyRules.Price(new(V(1000), null, EconomyValue.NotApplicable, V(1), V(1), V(1), V(1))).Value!.Credits);
    }

    [Theory]
    [InlineData(2.5, 3)]
    [InlineData(2.49, 2)]
    [InlineData(0.01, 1)]
    public void PriceRoundsOnceAtTheEndAndNeverSellsForZero(double exact, long credits) =>
        Assert.Equal(credits, EconomyRules.Price(new(V((decimal)exact), null, EconomyValue.NotApplicable, V(1), V(1), V(1), V(1))).Value!.Credits);

    [Fact]
    public void AMissingFactorIsNamedAndNeverBecomesOneOrZero()
    {
        Assert.Equal("economy_missing_base", EconomyRules.Price(Sword() with { Base = EconomyValue.Unset }).Error);
        Assert.Equal("economy_missing_corporation", EconomyRules.Price(Sword() with { Corporation = EconomyValue.Unset }).Error);
        Assert.Equal("economy_missing_price_level", EconomyRules.Price(Sword() with { PriceLevel = EconomyValue.Unset }).Error);
        Assert.Equal("economy_missing_compliance", EconomyRules.Price(Sword() with { Compliance = EconomyValue.NotApplicable }).Error);
        Assert.Equal("economy_invalid_logistics", EconomyRules.Price(Sword() with { Logistics = V(0) }).Error);
        Assert.Equal("economy_invalid_scarcity", EconomyRules.Price(Sword() with { Scarcity = V(-1) }).Error);
        Assert.Equal("economy_rarity_invalid", EconomyRules.Price(Sword(5)).Error);
        Assert.Equal("economy_overflow", EconomyRules.Price(Sword() with { Base = V(decimal.MaxValue) }).Error);
        Assert.Equal("economy_overflow", EconomyRules.Price(Sword() with { Base = V(1e18m) }).Error);
    }

    [Fact]
    public void DemandNeedsEveryNumberAndAnswersToYesterdaysPrice()
    {
        var input = new DemandInput(V(1_000_000), V(.1m), V(.05m), V(.2m), V(1));
        Assert.Equal(1000, EconomyRules.BaseDemand(input).Value);
        Assert.Equal(0, EconomyRules.BaseDemand(input with { Population = V(0) }).Value);
        Assert.Equal("economy_missing_population", EconomyRules.BaseDemand(input with { Population = EconomyValue.Unset }).Error);
        Assert.Equal("economy_invalid_access", EconomyRules.BaseDemand(input with { Access = V(1.1m) }).Error);
        Assert.Equal(1000, EconomyRules.EffectiveDemand(1000, 100, 400, 0).Value);
        Assert.Equal(250, EconomyRules.EffectiveDemand(1000, 100, 400, 1).Value);
        Assert.Equal(500, decimal.Round(EconomyRules.EffectiveDemand(1000, 100, 400, .5m).Value, 12));
        Assert.Equal(2828.427124746190m, decimal.Round(EconomyRules.EffectiveDemand(1000, 200, 100, 1.5m).Value, 12));
        Assert.Equal(1500, EconomyRules.EffectiveDemand(1000, 400, 100, 1, new(.5m, 1.5m)).Value);
        Assert.Equal("economy_demand_invalid", EconomyRules.EffectiveDemand(1000, 0, 100, 1).Error);
        Assert.Equal("economy_demand_invalid", EconomyRules.EffectiveDemand(1000, 100, 0, 1).Error);
        Assert.Equal("economy_overflow", EconomyRules.EffectiveDemand(1000, 1_000_000, 1, 9).Error);
    }

    [Theory]
    [InlineData(24, 0.5)]
    [InlineData(12, 0.7071)]
    [InlineData(6, 1)]
    [InlineData(3, 1.4142)]
    [InlineData(1, 2.4495)]
    [InlineData(0.25, 4.899)]
    [InlineData(1000, 0.5)]
    [InlineData(0.001, 10)]
    public void ScarcityFollowsTheCoverageTable(double months, double expected)
    {
        var reading = EconomyRules.Scarcity(V((decimal)months * 100), V(100), 6, null).Value!;
        Assert.Equal((decimal)expected, decimal.Round(reading.Target, 4));
        Assert.True(reading.Available);
    }

    [Fact]
    public void EmptyShelfStopsSalesAtOnceAndSmoothingOnlyTouchesThePressure()
    {
        Assert.Equal(new(.5m, .5m, true, null), EconomyRules.Scarcity(V(10), V(0), 6, null).Value);
        Assert.Equal(new(10, 10, false, 0), EconomyRules.Scarcity(V(0), V(10), 6, null).Value);
        Assert.Equal(new(1, 1, false, null), EconomyRules.Scarcity(V(0), V(0), 6, null).Value);
        Assert.Equal("economy_market_incomplete", EconomyRules.Scarcity(EconomyValue.Unset, V(10), 6, null).Error);
        Assert.Equal("economy_market_incomplete", EconomyRules.Scarcity(V(10), EconomyValue.Unset, 6, null).Error);
        var laboratory = new ScarcityPolicy(Smoothing: .5m);
        var empty = EconomyRules.Scarcity(V(0), V(10), 6, 1, laboratory).Value!;
        Assert.Equal((10, 5.5m, false), (empty.Target, empty.Applied, empty.Available));
        var restocked = EconomyRules.Scarcity(V(60), V(10), 6, empty.Applied, laboratory).Value!;
        Assert.Equal((1, 3.25m, true), (restocked.Target, restocked.Applied, restocked.Available));
        Assert.Equal("economy_scarcity_invalid", EconomyRules.Scarcity(V(1), V(1), 0, null).Error);
    }

    [Fact]
    public void DistributionLosesNoUnitAndABlockedRouteKeepsTheGoodsInReserve()
    {
        DistributionShare[] shares = [new("b", 50), new("a", 50)];
        var one = EconomyRules.Distribute(1, 0, shares).Value!;
        Assert.Equal((1, 0, 0), (one.Shipped["a"], one.Shipped["b"], one.Reserve));
        Assert.Equal(one.Shipped, EconomyRules.Distribute(1, 0, [.. shares.Reverse()]).Value!.Shipped);
        var blocked = EconomyRules.Distribute(100, 10, [new("a", 60), new("b", 40, 0)]).Value!;
        Assert.Equal((54, 0, 46), (blocked.Shipped["a"], blocked.Shipped["b"], blocked.Reserve));
        for (var units = 0; units < 200; units++)
        {
            var result = EconomyRules.Distribute(units, units / 7, [new("a", 33.3m), new("b", 33.3m, 20), new("c", 33.4m)]).Value!;
            Assert.Equal(units, result.Shipped.Values.Sum() + result.Reserve);
        }
        Assert.Equal("economy_distribution_invalid", EconomyRules.Distribute(10, 0, [new("a", 99)]).Error);
        Assert.Equal("economy_distribution_invalid", EconomyRules.Distribute(10, 11, shares).Error);
        Assert.Equal(107, EconomyRules.CloseStock(new(100, 30, 5, 20, 3, 1)).Value);
        Assert.Equal("economy_stock_short", EconomyRules.CloseStock(new(5, Sales: 6)).Error);
        Assert.Equal("economy_overflow", EconomyRules.CloseStock(new(long.MaxValue, 1)).Error);
    }

    [Fact]
    public void ProductionMovesTenPercentAtMostAndNeverRestartsAlone()
    {
        var line = new ProductionLine("linha", true, 100, 105);
        Assert.Equal(105, EconomyRules.PlanProduction(line, 0, 200, 6, .1m).Value!.Line.MonthlyRate);
        Assert.Equal(110, EconomyRules.PlanProduction(line with { Capacity = 500 }, 0, 200, 6, .1m).Value!.Line.MonthlyRate);
        Assert.Equal(90, EconomyRules.PlanProduction(line, 5000, 10, 6, .1m).Value!.Line.MonthlyRate);
        Assert.Equal(100, EconomyRules.PlanProduction(line, 600, 100, 6, .1m).Value!.Line.MonthlyRate);
        var idle = EconomyRules.PlanProduction(line with { Active = false }, 0, 200, 6, .1m).Value!;
        Assert.Equal((0, 100, false), (idle.Units, idle.Line.MonthlyRate, idle.NeedsRestart));
        var zero = line with { MonthlyRate = 0 };
        Assert.True(EconomyRules.PlanProduction(zero, 0, 200, 6, .1m).Value is { Units: 0, NeedsRestart: true });
        Assert.Equal(3, EconomyRules.PlanProduction(zero with { RestartRate = 3 }, 0, 200, 6, .1m).Value!.Units);
        // Meia unidade por mês: o resíduo guarda a fração e dez meses dão cinco unidades.
        var slow = new ProductionLine("lenta", true, .5m, .5m); long made = 0;
        for (var month = 0; month < 10; month++) { var plan = EconomyRules.PlanProduction(slow, 0, 10, 6, .1m).Value!; slow = plan.Line; made += plan.Units; }
        Assert.Equal((5, 0), (made, slow.Residual));
        Assert.Equal("economy_production_invalid", EconomyRules.PlanProduction(line with { MonthlyRate = 106 }, 0, 1, 6, .1m).Error);
    }

    [Fact]
    public void InflationCountsOnceAndChangingTheWeightsIsNotInflation()
    {
        BasketWeight[] weights = [new("moradia", 50), new("energia", 50)];
        BasketCost[] start = [new("moradia", 100, 100), new("energia", 10, 10)], later = [new("moradia", 100, 106), new("energia", 10, 10)];
        var before = EconomyRules.BasketIndex(weights, start).Value; var after = EconomyRules.BasketIndex(weights, later).Value;
        Assert.Equal((1, 1.03m), (before, after));
        Assert.Equal(3, EconomyRules.InflationPercent(before, after).Value);
        Assert.Equal(1.236m, EconomyRules.PriceLevel(1.2m, before, after).Value);
        Assert.Equal(0, EconomyRules.InflationPercent(after, after).Value);
        Assert.Equal(1.236m, EconomyRules.PriceLevel(1.2m, before, after).Value);
        Assert.True(EconomyRules.InflationPercent(after, before).Value < 0);
        BasketWeight[] changed = [new("moradia", 20), new("energia", 80)];
        var link = EconomyRules.RelinkBasket(weights, changed, later).Value;
        Assert.Equal(after, decimal.Round(EconomyRules.BasketIndex(changed, later, link).Value, 20));
        Assert.Equal("economy_basket_invalid", EconomyRules.BasketIndex(weights, [start[0]]).Error);
        Assert.Equal("economy_index_invalid", EconomyRules.PriceLevel(1, 1, 0).Error);
    }

    [Fact]
    public void CorporationStaysInItsRangeAndItsLuckBelongsOnlyToItself()
    {
        var campaign = Guid.Parse("11111111-2222-3333-4444-555555555555");
        var index = new CorporationIndex("corp-a", 1.5m, 2, 1.75m, .1m, 0);
        CorporationIndex Walk(CorporationIndex value, string seed) => Enumerable.Range(0, 200).Aggregate(value, (current, week) =>
        {
            var next = EconomyRules.StepCorporation(current, seed, campaign, week).Value!;
            Assert.InRange(next.Current, next.Minimum, next.Maximum);
            return next;
        });
        Assert.Equal(Walk(index, "42"), Walk(index, "42"));
        Assert.NotEqual(Walk(index, "42").Current, Walk(index, "43").Current);
        Assert.NotEqual(Walk(index, "42").Current, Walk(index with { Id = "corp-b" }, "42").Current);
        // Valor fixado: mudar a receita sem mudar a versão quebraria toda campanha já simulada.
        Assert.Equal(1.675149186464m, decimal.Round(EconomyRules.StepCorporation(index, "42", campaign, 0).Value!.Current, 12));
        Assert.Equal(2, EconomyRules.StepCorporation(new("fixa", 2, 2, 2, 5, 1), "42", campaign, 0).Value!.Current);
        var scandal = EconomyRules.RefitCorporation(index, .5m, .75m).Value!;
        Assert.Equal((.75m, -1m), (scandal.Index.Current, scandal.Jump));
        Assert.Equal("economy_corporation_invalid", EconomyRules.StepCorporation(index with { Current = 3 }, "42", campaign, 0).Error);
        Assert.Equal("economy_algorithm_unsupported", EconomyRules.StepCorporation(index, "42", campaign, 0, 2).Error);
    }

    [Fact]
    public void RepairAndResaleMatchTheExamplesAndRefuseWhatHasNoAnswer()
    {
        Assert.Equal(5000, EconomyRules.RepairCost(V(50_000), 50, 100, 50, RepairService.Artisan).Value);
        Assert.Equal(15_000, EconomyRules.ResaleValue(V(50_000), 60, 100, ResaleBuyer.Store).Value);
        Assert.Equal(1, EconomyRules.RepairCost(V(1), 50, 100, 1, RepairService.Own).Value);
        Assert.Equal("economy_item_destroyed", EconomyRules.RepairCost(V(50_000), 0, 100, 50, RepairService.Artisan).Error);
        Assert.Equal("economy_item_destroyed", EconomyRules.ResaleValue(V(50_000), 0, 100, ResaleBuyer.Store).Error);
        Assert.Equal("economy_repair_invalid", EconomyRules.RepairCost(V(50_000), 50, 100, 0, RepairService.Artisan).Error);
        Assert.Equal("economy_repair_invalid", EconomyRules.RepairCost(V(50_000), 50, 100, 51, RepairService.Artisan).Error);
        Assert.Equal("economy_integrity_invalid", EconomyRules.ResaleValue(V(50_000), 0, 0, ResaleBuyer.Store).Error);
        Assert.Equal("economy_missing_price", EconomyRules.RepairCost(EconomyValue.Unset, 50, 100, 1, RepairService.Own).Error);
        Assert.Equal("economy_service_invalid", EconomyRules.RepairCost(V(50_000), 50, 100, 1, RepairService.Restricted).Error);
        Assert.Equal("economy_service_invalid", EconomyRules.RepairCost(V(50_000), 50, 100, 1, RepairService.Own, .01m).Error);
        Assert.Equal(45_000, EconomyRules.ResaleValue(V(50_000), 100, 100, ResaleBuyer.Exceptional, .9m).Value);
        Assert.Equal("economy_buyer_invalid", EconomyRules.ResaleValue(V(50_000), 100, 100, ResaleBuyer.Exceptional).Error);
    }
}
