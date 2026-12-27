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
public enum MarketAvailability { NotConfigured, NotOffered, OutOfStock, InStock, LowStock }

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

// ---- Etapas 2 a 4: o que a campanha guarda. Sem este bloco a campanha não tem economia, e nada dela é presumido. ----

public enum EconomyMode { Manual, SemiAutomatic, Automatic }
public enum EconomyEventKind { Demand, Production, Logistics, BasketCost, CorporationRange, RouteClosed }
public enum EconomyPeriod { Daily, Weekly, Monthly, Yearly }

// Custo atual de cada grupo da cesta. Vem de quem mestra e dos eventos, nunca do preço calculado de um item.
public sealed record CountryIndex(string CountryId, BasketCost[] Costs, decimal Link, decimal InitialIndex, decimal Index, decimal PriceLevel, decimal InflationPercent = 0);
public sealed record EconomyCorporation(string Id, string Name, CorporationIndex Index, bool Active = true, string? CountryId = null);

// O mesmo modelo de item vendido por uma marca. BasePrice é o preço antes da raridade; vazio usa o do catálogo.
public sealed record EconomyProduct(string Id, string ModelId, string ModelVersion, string? CorporationId = null, ValuationState Valuation = ValuationState.Calculable,
    decimal? BasePrice = null, long? NegotiatedPrice = null);
public sealed record EconomyFactory(string Id, string Name, string ProductId, ProductionLine Line, long Reserve = 0, string? CountryId = null);
public sealed record EconomyRoute(string Id, string FactoryId, string MarketId, decimal Percent, long? Capacity = null, int DelayDays = 0, bool Open = true);
public sealed record MarketDemand(EconomyValue Population, EconomyValue Access, EconomyValue Interest, EconomyValue MonthlyFrequency, EconomyValue Circumstance, EconomyValue Institutional);
public sealed record EconomyMarket(string Id, string Name, string CountryId, string ProductId, string Channel, TradeLegality Legality, EconomyValue Stock,
    EconomyValue Compliance, EconomyValue Logistics, decimal? IdealCoverageMonths = null, MarketDemand? Demand = null, decimal? ReferencePrice = null, decimal Elasticity = 0,
    // OpenToPlayers mostra o mercado aos jogadores e deixa quem controla a ficha comprar. Clandestine libera o canal proibido, por escolha do mestre.
    bool OpenToPlayers = false, bool Clandestine = false,
    decimal? Scarcity = null, long? LastPrice = null, decimal SalesResidual = 0, long LastSales = 0, decimal LastUnmet = 0, decimal? LastDemand = null);
public sealed record EconomyShipment(string Id, string RouteId, string MarketId, long Units, long DueDay);

// Um evento vale de StartDay até a véspera de EndDay. Target é o ID do que ele afeta; Group só existe para a cesta.
public sealed record EconomyEvent(string Id, string Name, string Reason, EconomyEventKind Kind, string TargetId, long StartDay, long? EndDay, decimal Factor = 1,
    string? Group = null, decimal? Minimum = null, decimal? Maximum = null, bool Applied = false);

public sealed record EconomyWallet(Guid CharacterId, long Physical = 0, long Digital = 0);
public sealed record EconomyDebt(string Id, Guid CharacterId, string Creditor, long Principal, long Balance, string Terms = "");
// Peça que a pessoa usa e que pertence a outra: não entra no patrimônio dela.
public sealed record EconomyLoan(string ItemId, string Owner);

public enum EconomyTransactionKind { Purchase, Sale, Repair, Transfer, Conversion, Adjustment, Loan, DebtPayment }
public sealed record EconomyQuote(string? MarketId, string? ModelId, string? ModelVersion, long Day, long UnitPrice, long Total, int Quantity,
    decimal Base, decimal Rarity, decimal Corporation, decimal PriceLevel, decimal Scarcity, decimal Compliance, decimal Logistics, bool Negotiated = false);
public sealed record EconomyTransaction(string Id, long Sequence, long Day, EconomyTransactionKind Kind, Guid CharacterId, long Physical, long Digital, string Reason,
    Guid? CounterpartId = null, string? ItemId = null, string? DebtId = null, EconomyQuote? Quote = null);

public sealed record EconomyPeriodEntry(string Id, long Day, EconomyPeriod Period, string Subject, string Detail);

// Meses de 30 dias e ano de 12 meses, para o calendário não depender de um que ninguém escreveu. Todos os números daqui são de quem mestra.
public sealed record EconomyParameters(int DaysPerWeek = 7, int DaysPerMonth = 30, int MonthsPerYear = 12, decimal MaximumProductionChange = .1m, decimal CoverageTolerance = .1m,
    decimal CorrectionMonths = 12, decimal ScarcityFloor = .5m, decimal ScarcityCeiling = 10, decimal ScarcitySmoothing = .5m, decimal? MinimumDemandRatio = null, decimal? MaximumDemandRatio = null);

public sealed record EconomyState(EconomyConfiguration Configuration, string Seed, long ProcessedDay, EconomyMode Mode = EconomyMode.Manual, EconomyParameters? Parameters = null,
    CountryIndex[]? Indexes = null, EconomyCorporation[]? Corporations = null, EconomyProduct[]? Products = null, EconomyFactory[]? Factories = null, EconomyRoute[]? Routes = null,
    EconomyMarket[]? Markets = null, EconomyShipment[]? Shipments = null, EconomyEvent[]? Events = null, EconomyWallet[]? Wallets = null, EconomyDebt[]? Debts = null,
    EconomyLoan[]? Loans = null, EconomyTransaction[]? Transactions = null, EconomyPeriodEntry[]? Periods = null, string? PausedReason = null);

public enum EconomyAction
{
    Enable, SetMode, SaveParameters, SaveCountry, SaveIndex, SaveCorporation, SaveProduct, SaveFactory, SaveRoute, SaveMarket, SaveEvent, EndEvent,
    Advance, AdjustWallet, Transfer, Convert, Borrow, PayDebt, SaveLoan, EndLoan, Buy, Sell, Repair, Remove
}
public sealed record EconomyChange(EconomyAction Action, string? Id = null, string? Reason = null, EconomyMode? Mode = null, EconomyParameters? Parameters = null,
    EconomyCountry? Country = null, CountryIndex? Index = null, EconomyCorporation? Corporation = null, EconomyProduct? Product = null, EconomyFactory? Factory = null, EconomyRoute? Route = null,
    EconomyMarket? Market = null, EconomyEvent? Event = null, EconomyDebt? Debt = null, EconomyLoan? Loan = null,
    // Days no avanço; Physical e Digital são o que sai ou entra de cada bolso, sempre explícitos.
    long? Days = null, Guid? CharacterId = null, Guid? CounterpartId = null, long Physical = 0, long Digital = 0, int Quantity = 1, string? MarketId = null, string? ItemId = null,
    decimal? Restored = null, RepairService? Service = null, ResaleBuyer? Buyer = null, decimal? IndividualFactor = null, long? ExpectedTotal = null);

public sealed record EconomyAssetLine(string ItemId, string Name, long? Value, string Status);
public sealed record EconomyPerson(Guid CharacterId, long Physical, long Digital, EconomyDebt[] Debts, EconomyAssetLine[] Property, EconomyAssetLine[] Borrowed,
    long KnownPropertyValue, bool PropertyValueIncomplete, EconomyTransaction[] Transactions);
public sealed record EconomyOffer(string MarketId, string Market, string Country, string Channel, string ModelId, string ModelVersion, string Item, MarketAvailability Availability, TradeLegality Legality,
    long? Price, string? Error);
// Full só vai para o mestre. Jogador recebe as próprias finanças e as ofertas abertas a ele, sem estoque nem parâmetro.
public sealed record EconomyView(long Day, EconomyPerson[] People, EconomyOffer[] Offers, EconomyState? Full = null);
