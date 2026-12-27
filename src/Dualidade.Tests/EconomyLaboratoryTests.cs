using Dualidade.Domain;
using Dualidade.Rules;
using Xunit.Abstractions;

namespace Dualidade.Tests;

// Laboratório sintético do documento da economia (§15.1): um mercado, meses seguidos, só com as contas puras.
// Serve para ver espiral e sumiço de mercadoria antes de existir planejador. Não calibra número nenhum da campanha.
public sealed class EconomyLaboratoryTests(ITestOutputHelper output)
{

    [Theory]
    [InlineData("equilibrio", 600, 100, 100, 1)]
    [InlineData("excedente", 5000, 300, 100, 1)]
    [InlineData("escassez", 50, 20, 100, 1)]
    [InlineData("sem procura", 600, 100, 0, 1)]
    [InlineData("procura rigida", 50, 20, 100, 0)]
    [InlineData("procura muito elastica", 50, 20, 100, 3)]
    [InlineData("embargo do mes 12 ao 24", 600, 100, 100, 1)]
    public void TenYearsNeitherExplodeNorLoseGoods(string scenario, long stock, decimal rate, decimal demand, decimal elasticity) =>
        Run(scenario, stock, rate, demand, elasticity, 12);

    // Corrigir a sobra num mês só corta a produção até faltar mercadoria. Em doze meses o mesmo excedente quase não vira falta.
    [Fact]
    public void RushingToFixASurplusTurnsItIntoAShortage() =>
        Assert.True(Run("excedente", 5000, 300, 100, 1, 1) > 4 * Run("excedente", 5000, 300, 100, 1, 12));

    private decimal Run(string scenario, long stock, decimal rate, decimal demand, decimal elasticity, decimal horizon)
    {
        var line = new ProductionLine("linha", true, rate, 400); decimal? pressure = null; decimal price = 1000, high = 0, low = decimal.MaxValue, top = 0;
        long initial = stock, reserve = 0, made = 0, sold = 0;
        for (var month = 1; month <= 120; month++)
        {
            var wanted = EconomyRules.EffectiveDemand(demand, 1000, price, elasticity).Value;
            var plan = EconomyRules.PlanProduction(line, stock + reserve, wanted, 6, .1m, horizon).Value!; line = plan.Line; made += plan.Units;
            var blocked = scenario.StartsWith("embargo", StringComparison.Ordinal) && month is >= 12 and < 24;
            var route = EconomyRules.Distribute(plan.Units + reserve, 0, [new("mercado", 100, blocked ? 0 : null)]).Value!; reserve = route.Reserve;
            var sales = Math.Min(stock + route.Shipped["mercado"], (long)wanted);
            stock = EconomyRules.CloseStock(new(stock, route.Shipped["mercado"], Sales: sales)).Value; sold += sales;
            Assert.Equal(initial + made, stock + reserve + sold);
            pressure = EconomyRules.Scarcity(EconomyValue.Of(stock), EconomyValue.Of(wanted), 6, pressure, new(Smoothing: .5m)).Value!.Applied;
            price = EconomyRules.Price(new(EconomyValue.Of(1000), null, EconomyValue.NotApplicable, EconomyValue.Of(1), EconomyValue.Of(pressure.Value), EconomyValue.Of(1), EconomyValue.Of(1))).Value!.Credits;
            Assert.InRange(price, 500, 10_000);
            if (month > 24) top = Math.Max(top, price);
            if (month > 108) { high = Math.Max(high, price); low = Math.Min(low, price); }
            if (month is 1 or 12 or 24 or 60 or 120) output.WriteLine($"{scenario} mes={month} preco={price} estoque={stock} reserva={reserve} producao={line.MonthlyRate:F1} procura={wanted:F1}");
        }
        output.WriteLine($"{scenario} correcao={horizon} pico depois do mes 24: {top}");
        output.WriteLine($"{scenario} ultimo ano: {low} a {high}");
        return top;
    }
}
