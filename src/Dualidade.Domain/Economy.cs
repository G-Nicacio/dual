namespace Dualidade.Domain;

// Economia global (documento v1.0 do CEO e do CCO, 26/12/2026). Uma moeda só: Créditos, em valores inteiros.
// "Não configurado", "zero conhecido" e "não aplicável" são respostas diferentes, e só a segunda é um número.
public enum EconomyValueState { NotConfigured, Known, NotApplicable }
public readonly record struct EconomyValue(EconomyValueState State, decimal? Amount = null)
{
    public static readonly EconomyValue Unset = new(EconomyValueState.NotConfigured);
    public static readonly EconomyValue NotApplicable = new(EconomyValueState.NotApplicable);
    public static EconomyValue Of(decimal amount) => new(EconomyValueState.Known, amount);
}

// Valor, legalidade e disponibilidade são eixos independentes: um item pode ter preço e ser proibido, ou ser legal e não ter preço.
public enum ValuationState { NotConfigured, Calculable, Negotiated, Priceless, NotApplicable }
public enum TradeLegality { NotConfigured, Legal, Restricted, Prohibited, Excluded }
public enum MarketAvailability { NotConfigured, NotOffered, OutOfStock, InStock }

public sealed record BasketWeight(string Group, decimal Percent);
public sealed record BasketCost(string Group, decimal Reference, decimal Current);
public sealed record EconomyCountry(string Id, string Name, bool Hyperpower, EconomyValue Population, EconomyValue InitialPriceLevel,
    BasketWeight[]? Basket = null, string Description = "", int Revision = 1);
public sealed record EconomyConfiguration(EconomyCountry[] Countries, int Revision = 1);

public sealed record CorporationIndex(string Id, decimal Minimum, decimal Maximum, decimal Current, decimal WeeklyVolatility, decimal WeeklyTrend);
public sealed record ProductionLine(string Id, bool Active, decimal MonthlyRate, decimal Capacity, decimal Residual = 0, decimal? RestartRate = null);
public sealed record DistributionShare(string Id, decimal Percent, long? Capacity = null);

public enum RepairService { Own, Artisan, Certified, Corporate, Restricted }
public enum ResaleBuyer { Store, Specialist, Private, Exceptional }
