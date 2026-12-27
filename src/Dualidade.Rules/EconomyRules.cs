using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Dualidade.Domain;

namespace Dualidade.Rules;

// Fator ausente é recusado pelo nome. Neutro é 1 digitado por alguém, nunca presumido; só raridade e corporação podem não se aplicar.
public sealed record PriceFactors(EconomyValue Base, int? Rarity, EconomyValue Corporation, EconomyValue PriceLevel,
    EconomyValue Scarcity, EconomyValue Compliance, EconomyValue Logistics);
public sealed record PriceCalculation(decimal Exact, long Credits);
public sealed record DemandInput(EconomyValue Population, EconomyValue Access, EconomyValue Interest, EconomyValue MonthlyFrequency, EconomyValue Circumstance);
public sealed record DemandLimits(decimal MinimumRatio, decimal MaximumRatio);
public sealed record ScarcityPolicy(decimal Floor = .5m, decimal Ceiling = 10, decimal Smoothing = 1);
public sealed record ScarcityReading(decimal Target, decimal Applied, bool Available, decimal? CoverageMonths);
public sealed record StockMovement(long Initial, long Entries = 0, long Exits = 0, long Sales = 0, long Returns = 0, long Withdrawals = 0);
public sealed record DistributionResult(IReadOnlyDictionary<string, long> Shipped, long Reserve);
public sealed record ProductionPlan(ProductionLine Line, long Units, bool NeedsRestart);
public sealed record CorporationRefit(CorporationIndex Index, decimal Jump);

// Contas puras da economia. Nada aqui lê ou grava campanha, estoque, carteira ou relógio, e nenhum preço altera poder de combate.
public static class EconomyRules
{
    public const int CorporationAlgorithm = 1;
    private static readonly decimal[] Rarities = [1, 2, 5, 15, 50];

    // Os sete países existem com identidade fixa e o resto por configurar. Só a hiperpotência é cânone.
    public static EconomyConfiguration Provisional() => new([.. Enumerable.Range(0, 7).Select(index =>
        new EconomyCountry($"pais-{index}", $"País {index}", index == 0, EconomyValue.Unset, EconomyValue.Unset))]);

    public static string? Validate(EconomyConfiguration? configuration)
    {
        if (configuration?.Countries is not { Length: > 0 } countries || countries.Any(country => country is null)) return "economy_configuration_invalid";
        if (configuration.Revision < 1 || countries.Any(country => string.IsNullOrWhiteSpace(country.Id) || string.IsNullOrWhiteSpace(country.Name) || country.Revision < 1)
            || countries.Select(country => country.Id).Distinct(StringComparer.Ordinal).Count() != countries.Length
            || countries.Count(country => country.Hyperpower) != 1) return "economy_country_invalid";
        if (countries.Any(country => !Valid(country.Population) || country.Population.Amount is { } people && (people < 0 || people != decimal.Truncate(people))
            || !Valid(country.InitialPriceLevel) || country.InitialPriceLevel.Amount is <= 0)) return "economy_value_invalid";
        return countries.Any(country => country.Basket is { } basket && !ValidBasket(basket)) ? "economy_basket_invalid" : null;
    }

    // Trocar nome, população ou cesta mantém o ID: é ele que amarra o histórico.
    public static Result<EconomyConfiguration> UpdateCountry(EconomyConfiguration configuration, EconomyCountry country)
    {
        if (Validate(configuration) is { } broken) return Result<EconomyConfiguration>.Fail(broken);
        var current = configuration.Countries.SingleOrDefault(item => item.Id == country.Id);
        if (current is null) return Result<EconomyConfiguration>.Fail("economy_country_unknown");
        if (current.Revision != country.Revision) return Result<EconomyConfiguration>.Fail("economy_revision_changed");
        var next = configuration with
        {
            Revision = configuration.Revision + 1,
            Countries = [.. configuration.Countries.Select(item => item.Id == country.Id ? country with { Revision = country.Revision + 1 } : item)]
        };
        return Validate(next) is { } error ? Result<EconomyConfiguration>.Fail(error) : Result<EconomyConfiguration>.Success(next);
    }

    public static Result<decimal> RarityFactor(int? rarity) => rarity is null ? Result<decimal>.Success(1)
        : rarity >= 0 && rarity < Rarities.Length ? Result<decimal>.Success(Rarities[rarity.Value]) : Result<decimal>.Fail("economy_rarity_invalid");

    public static Result<PriceCalculation> Price(PriceFactors factors)
    {
        var rarity = RarityFactor(factors.Rarity);
        if (!rarity.IsSuccess) return Result<PriceCalculation>.Fail(rarity.Error!);
        if (factors.Corporation.State != EconomyValueState.NotApplicable && Positive(factors.Corporation, "corporation") is { } corporation)
            return Result<PriceCalculation>.Fail(corporation);
        foreach (var (value, name) in new[] { (factors.Base, "base"), (factors.PriceLevel, "price_level"), (factors.Scarcity, "scarcity"),
            (factors.Compliance, "compliance"), (factors.Logistics, "logistics") })
            if (Positive(value, name) is { } error) return Result<PriceCalculation>.Fail(error);
        return Guard(() =>
        {
            var exact = factors.Base.Amount!.Value * rarity.Value * (factors.Corporation.Amount ?? 1) * factors.PriceLevel.Amount!.Value
                * factors.Scarcity.Amount!.Value * factors.Compliance.Amount!.Value * factors.Logistics.Amount!.Value;
            return new PriceCalculation(exact, Math.Max(1, Credits(exact)));
        });
    }

    public static Result<decimal> BaseDemand(DemandInput input)
    {
        foreach (var (value, name, fraction) in new[] { (input.Population, "population", false), (input.Access, "access", true), (input.Interest, "interest", true),
            (input.MonthlyFrequency, "frequency", false), (input.Circumstance, "circumstance", false) })
        {
            if (value.State != EconomyValueState.Known || value.Amount is null) return Result<decimal>.Fail($"economy_missing_{name}");
            if (value.Amount < 0 || fraction && value.Amount > 1) return Result<decimal>.Fail($"economy_invalid_{name}");
        }
        return Guard(() => input.Population.Amount!.Value * input.Access.Amount!.Value * input.Interest.Amount!.Value
            * input.MonthlyFrequency.Amount!.Value * input.Circumstance.Amount!.Value);
    }

    // O preço é o do período anterior: usar o de agora fecharia um círculo com a própria demanda.
    public static Result<decimal> EffectiveDemand(decimal demand, decimal referencePrice, decimal previousPrice, decimal elasticity, DemandLimits? limits = null)
    {
        if (demand < 0 || referencePrice <= 0 || previousPrice <= 0 || elasticity < 0
            || limits is not null && (limits.MinimumRatio < 0 || limits.MaximumRatio < limits.MinimumRatio)) return Result<decimal>.Fail("economy_demand_invalid");
        return Guard(() =>
        {
            var ratio = EconomyMath.Power(referencePrice / previousPrice, elasticity);
            return demand * (limits is null ? ratio : Math.Clamp(ratio, limits.MinimumRatio, limits.MaximumRatio));
        });
    }

    // Estoque zero tira o item de venda na hora. A pressão calculada continua servindo de estimativa, nunca de preço comprável.
    public static Result<ScarcityReading> Scarcity(EconomyValue stock, EconomyValue monthlyDemand, decimal idealCoverageMonths, decimal? previous, ScarcityPolicy? policy = null)
    {
        policy ??= new();
        if (stock is not { State: EconomyValueState.Known, Amount: { } units } || monthlyDemand is not { State: EconomyValueState.Known, Amount: { } demand })
            return Result<ScarcityReading>.Fail("economy_market_incomplete");
        if (units < 0 || demand < 0 || idealCoverageMonths <= 0 || previous is <= 0 || policy.Floor <= 0 || policy.Floor > 1 || policy.Ceiling < 1
            || policy.Smoothing is <= 0 or > 1) return Result<ScarcityReading>.Fail("economy_scarcity_invalid");
        return Guard(() =>
        {
            var target = (units, demand) switch
            {
                (0, 0) => 1,
                (0, _) => policy.Ceiling,
                (_, 0) => policy.Floor,
                // Raiz é a única função que o IEEE 754 obriga a ser igual em toda máquina.
                _ => Math.Clamp((decimal)Math.Sqrt((double)(idealCoverageMonths * demand / units)), policy.Floor, policy.Ceiling)
            };
            var applied = previous is { } before ? Math.Clamp((1 - policy.Smoothing) * before + policy.Smoothing * target, policy.Floor, policy.Ceiling) : target;
            return new ScarcityReading(target, applied, units > 0, demand > 0 ? units / demand : null);
        });
    }

    public static Result<long> CloseStock(StockMovement movement)
    {
        if (movement is not { Initial: >= 0, Entries: >= 0, Exits: >= 0, Sales: >= 0, Returns: >= 0, Withdrawals: >= 0 }) return Result<long>.Fail("economy_stock_invalid");
        return Guard(() => checked(movement.Initial + movement.Entries + movement.Returns - movement.Exits - movement.Sales - movement.Withdrawals)) is { IsSuccess: true } closed
            ? closed.Value >= 0 ? closed : Result<long>.Fail("economy_stock_short") : Result<long>.Fail("economy_overflow");
    }

    // Maiores restos, com desempate pelo ID. O que uma rota não comporta fica na reserva e nunca é repassado a outra sem política.
    public static Result<DistributionResult> Distribute(long units, long reserve, IReadOnlyCollection<DistributionShare> shares)
    {
        if (units < 0 || reserve < 0 || reserve > units || shares.Count == 0 || shares.Any(share => share.Percent < 0 || share.Capacity is < 0 || string.IsNullOrWhiteSpace(share.Id))
            || shares.Select(share => share.Id).Distinct(StringComparer.Ordinal).Count() != shares.Count || shares.Any(share => share.Percent > 100)
            || shares.Sum(share => share.Percent) != 100) return Result<DistributionResult>.Fail("economy_distribution_invalid");
        var available = units - reserve;
        var rows = shares.Select(share => (Share: share, Exact: available * share.Percent / 100)).OrderByDescending(row => row.Exact - decimal.Floor(row.Exact))
            .ThenBy(row => row.Share.Id, StringComparer.Ordinal).ToArray();
        var left = available - rows.Sum(row => (long)decimal.Floor(row.Exact));
        var shipped = new SortedDictionary<string, long>(StringComparer.Ordinal);
        foreach (var (share, exact) in rows)
        {
            var due = (long)decimal.Floor(exact) + (left > 0 ? 1 : 0);
            if (left > 0) left--;
            shipped[share.Id] = Math.Min(due, share.Capacity ?? long.MaxValue);
        }
        return Result<DistributionResult>.Success(new(shipped, units - shipped.Values.Sum()));
    }

    // Produção muda no máximo a fração autorizada por mês, na direção do que repõe a cobertura. Fábrica inativa não volta sozinha.
    // correctionMonths é em quantos meses a fábrica pretende zerar a diferença: pressa demais faz a sobra virar falta.
    public static Result<ProductionPlan> PlanProduction(ProductionLine line, decimal stock, decimal monthlyDemand, decimal idealCoverageMonths, decimal tolerance, decimal correctionMonths = 1, decimal maximumChange = .1m)
    {
        if (line.MonthlyRate < 0 || line.Capacity < 0 || line.MonthlyRate > line.Capacity || line.Residual is < 0 or >= 1 || line.RestartRate is <= 0
            || stock < 0 || monthlyDemand < 0 || idealCoverageMonths <= 0 || tolerance is < 0 or >= 1 || correctionMonths < 1 || maximumChange is < 0 or > 1) return Result<ProductionPlan>.Fail("economy_production_invalid");
        if (!line.Active) return Result<ProductionPlan>.Success(new(line, 0, false));
        return Guard(() =>
        {
            decimal ideal = idealCoverageMonths * monthlyDemand, wanted = Math.Clamp(monthlyDemand + (ideal - stock) / correctionMonths, 0, line.Capacity), rate = line.MonthlyRate;
            var needsRestart = false;
            if (stock < ideal * (1 - tolerance))
            {
                // Crescer 10% de zero é zero: a linha parada só volta com o arranque que alguém informou.
                if (rate == 0) { needsRestart = line.RestartRate is null; rate = Math.Min(line.RestartRate ?? 0, wanted); }
                else rate = Math.Max(rate, Math.Min(rate * (1 + maximumChange), wanted));
            }
            else if (stock > ideal * (1 + tolerance)) rate = Math.Min(rate, Math.Max(rate * (1 - maximumChange), wanted));
            var total = rate + line.Residual; var units = decimal.Floor(total);
            return new ProductionPlan(line with { MonthlyRate = rate, Residual = total - units }, checked((long)units), needsRestart);
        });
    }

    // Link encadeia a cesta quando os pesos mudam. Sem troca de pesos é 1.
    public static Result<decimal> BasketIndex(IReadOnlyCollection<BasketWeight> weights, IReadOnlyCollection<BasketCost> costs, decimal link = 1)
    {
        if (!ValidBasket(weights) || link <= 0 || costs.Any(cost => cost.Reference <= 0 || cost.Current <= 0) || costs.Select(cost => cost.Group).Distinct(StringComparer.Ordinal).Count() != costs.Count
            || weights.Any(weight => costs.All(cost => cost.Group != weight.Group))) return Result<decimal>.Fail("economy_basket_invalid");
        return Guard(() => link * weights.Sum(weight => { var cost = costs.Single(item => item.Group == weight.Group); return weight.Percent / 100 * cost.Current / cost.Reference; }));
    }

    // Trocar a metodologia não pode parecer inflação: o novo elo faz as duas cestas valerem o mesmo no dia da troca.
    public static Result<decimal> RelinkBasket(IReadOnlyCollection<BasketWeight> before, IReadOnlyCollection<BasketWeight> after, IReadOnlyCollection<BasketCost> costs, decimal link = 1)
    {
        var old = BasketIndex(before, costs, link); var fresh = BasketIndex(after, costs);
        return !old.IsSuccess ? old : !fresh.IsSuccess ? fresh : Guard(() => old.Value / fresh.Value);
    }

    public static Result<decimal> InflationPercent(decimal previousIndex, decimal currentIndex) => previousIndex <= 0 || currentIndex <= 0
        ? Result<decimal>.Fail("economy_index_invalid") : Guard(() => 100 * (currentIndex / previousIndex - 1));

    // Sempre a partir da base: atualizar o nível já corrigido contaria a mesma alta duas vezes.
    public static Result<decimal> PriceLevel(decimal initialLevel, decimal initialIndex, decimal currentIndex) => initialLevel <= 0 || initialIndex <= 0 || currentIndex <= 0
        ? Result<decimal>.Fail("economy_index_invalid") : Guard(() => initialLevel * currentIndex / initialIndex);

    // A sorte sai de campanha, corporação, semana e versão. Cadastrar outra corporação não muda a de ninguém.
    public static Result<CorporationIndex> StepCorporation(CorporationIndex index, string seed, Guid campaignId, long week, int algorithm = CorporationAlgorithm)
    {
        if (Broken(index) || string.IsNullOrWhiteSpace(seed) || week < 0) return Result<CorporationIndex>.Fail("economy_corporation_invalid");
        if (algorithm != CorporationAlgorithm) return Result<CorporationIndex>.Fail("economy_algorithm_unsupported");
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"dualidade-economy-corporation|{algorithm}|{seed.Length}:{seed}|{campaignId:N}|{index.Id.Length}:{index.Id}|{week}"));
        var draw = 2m * BinaryPrimitives.ReadUInt64BigEndian(bytes) / ulong.MaxValue - 1;
        return Guard(() => index with { Current = Math.Clamp(index.Current + index.WeeklyTrend + index.WeeklyVolatility * draw, index.Minimum, index.Maximum) });
    }

    public static Result<CorporationRefit> RefitCorporation(CorporationIndex index, decimal minimum, decimal maximum)
    {
        if (Broken(index) || minimum <= 0 || maximum < minimum) return Result<CorporationRefit>.Fail("economy_corporation_invalid");
        var current = Math.Clamp(index.Current, minimum, maximum);
        return Result<CorporationRefit>.Success(new(index with { Minimum = minimum, Maximum = maximum, Current = current }, current - index.Current));
    }

    public static Result<long> RepairCost(EconomyValue newPrice, decimal integrity, decimal maximumIntegrity, decimal restored, RepairService service, decimal? individual = null)
    {
        if (Positive(newPrice, "price") is { } missing) return Result<long>.Fail(missing);
        if (integrity < 0 || maximumIntegrity <= 0 || integrity > maximumIntegrity) return Result<long>.Fail("economy_integrity_invalid");
        if (integrity == 0) return Result<long>.Fail("economy_item_destroyed");
        if (restored <= 0 || restored > maximumIntegrity - integrity) return Result<long>.Fail("economy_repair_invalid");
        decimal? factor = service switch { RepairService.Own => .1m, RepairService.Artisan => .2m, RepairService.Certified => .3m, RepairService.Corporate => .4m, RepairService.Restricted => individual, _ => null };
        // Uma fração digitada para serviço tabelado seria um desconto escondido.
        if (factor is not > 0 || service != RepairService.Restricted && individual is not null) return Result<long>.Fail("economy_service_invalid");
        return Guard(() => checked((long)decimal.Ceiling(newPrice.Amount!.Value * restored * factor.Value / maximumIntegrity)));
    }

    public static Result<long> ResaleValue(EconomyValue newPrice, decimal integrity, decimal maximumIntegrity, ResaleBuyer buyer, decimal? individual = null)
    {
        if (Positive(newPrice, "price") is { } missing) return Result<long>.Fail(missing);
        if (integrity < 0 || maximumIntegrity <= 0 || integrity > maximumIntegrity) return Result<long>.Fail("economy_integrity_invalid");
        if (integrity == 0) return Result<long>.Fail("economy_item_destroyed");
        decimal? factor = buyer switch { ResaleBuyer.Store => .5m, ResaleBuyer.Specialist => .65m, ResaleBuyer.Private => .8m, ResaleBuyer.Exceptional => individual, _ => null };
        if (factor is not > 0 || buyer != ResaleBuyer.Exceptional && individual is not null) return Result<long>.Fail("economy_buyer_invalid");
        return Guard(() => Math.Max(1, Credits(newPrice.Amount!.Value * integrity * factor.Value / maximumIntegrity)));
    }

    // Um arredondamento só, no fim, com empate para cima.
    private static long Credits(decimal exact) => checked((long)Numbers.RoundAway(exact));
    private static bool Valid(EconomyValue value) => Enum.IsDefined(value.State) && (value.State == EconomyValueState.Known) == value.Amount.HasValue;
    private static string? Positive(EconomyValue value, string name) => value.State != EconomyValueState.Known || value.Amount is null ? $"economy_missing_{name}"
        : value.Amount <= 0 ? $"economy_invalid_{name}" : null;
    private static bool ValidBasket(IReadOnlyCollection<BasketWeight> weights) => weights.Count > 0 && weights.All(weight => !string.IsNullOrWhiteSpace(weight.Group) && weight.Percent is >= 0 and <= 100)
        && weights.Select(weight => weight.Group).Distinct(StringComparer.Ordinal).Count() == weights.Count && weights.Sum(weight => weight.Percent) == 100;
    private static bool Broken(CorporationIndex index) => string.IsNullOrWhiteSpace(index.Id) || index.Minimum <= 0 || index.Maximum < index.Minimum
        || index.Current < index.Minimum || index.Current > index.Maximum || index.WeeklyVolatility < 0;

    private static Result<T> Guard<T>(Func<T> calculation)
    {
        try { return Result<T>.Success(calculation()); }
        catch (OverflowException) { return Result<T>.Fail("economy_overflow"); }
    }
}
