using Dualidade.Domain;

namespace Dualidade.Rules;

// Economia dentro da campanha: cadastro, carteiras e comércio. As contas estão em EconomyRules e a virada dos períodos em EconomyCalendar.
// Cada comando devolve um estado inteiro ou um erro; nunca há dinheiro debitado sem o item, nem item sem o dinheiro.
public static class EconomyEngine
{
    public const long SecondsPerDay = 86400;
    private const long Ceiling = 1_000_000_000_000_000;
    public static long Today(CampaignState state) => (long)decimal.Floor((state.Timeline?.Seconds ?? 0) / SecondsPerDay);

    public static Result<CampaignState> Apply(CampaignState state, Guid commandId, EconomyChange change)
    {
        if (!Text(change.Reason, 1000)) return Fail("reason_required");
        if (!Enum.IsDefined(change.Action)) return Fail("invalid_economy_command");
        try
        {
            if (change.Action == EconomyAction.Enable)
                return state.Economy is not null ? Fail("economy_already_enabled")
                    : Text(change.Id, 100) ? Ok(state with { Economy = new(EconomyRules.Provisional(), change.Id!, Today(state)) }) : Fail("economy_seed_required");
            if (state.Economy is not { } economy) return Fail("economy_not_enabled");
            return change.Action switch
            {
                EconomyAction.Advance => Advance(state, economy, change),
                EconomyAction.AdjustWallet or EconomyAction.Transfer or EconomyAction.Convert or EconomyAction.Borrow or EconomyAction.PayDebt => Money(state, economy, commandId, change),
                EconomyAction.Buy => Buy(state, economy, commandId, change),
                EconomyAction.Sell => Sell(state, economy, commandId, change),
                EconomyAction.Repair => Repair(state, economy, commandId, change),
                _ => Register(state, economy, change)
            };
        }
        catch (OverflowException) { return Fail("economy_overflow"); }
    }

    // O modo automático anda junto com o relógio da campanha. Uma conta impossível pausa a economia e diz por quê; o tempo da mesa não trava por ela.
    public static CampaignState FollowClock(CampaignState state)
    {
        if (state.Economy is not { Mode: EconomyMode.Automatic, PausedReason: null } economy || Today(state) <= economy.ProcessedDay) return state;
        try
        {
            var next = EconomyCalendar.Run(state.Id, economy, Today(state), state.Assets?.Catalog?.Items);
            return state with { Economy = next.IsSuccess ? next.Value! : economy with { PausedReason = next.Error } };
        }
        catch (OverflowException) { return state with { Economy = economy with { PausedReason = "economy_overflow" } }; }
    }

    private static Result<CampaignState> Advance(CampaignState state, EconomyState economy, EconomyChange change)
    {
        var target = change.Days is { } days ? checked(economy.ProcessedDay + days) : Today(state);
        // A economia nunca passa do calendário da campanha, e período já processado não volta.
        if (change.Days is <= 0 || target > Today(state) || target <= economy.ProcessedDay) return Fail("economy_nothing_to_process");
        if (economy.Mode == EconomyMode.Manual)
            // Manual não simula o passado: os dias só ficam registrados como vividos, com os números que o mestre digitou.
            return Ok(state with { Economy = economy with { ProcessedDay = target, PausedReason = null } });
        var next = EconomyCalendar.Run(state.Id, economy with { PausedReason = null }, target, state.Assets?.Catalog?.Items);
        return next.IsSuccess ? Ok(state with { Economy = next.Value! }) : Fail(next.Error!);
    }

    // ---- Cadastro ----
    private static Result<CampaignState> Register(CampaignState state, EconomyState e, EconomyChange c)
    {
        EconomyState next;
        switch (c.Action)
        {
            case EconomyAction.SetMode:
                if (c.Mode is not { } mode || !Enum.IsDefined(mode)) return Fail("invalid_economy_command");
                // Dias vividos no modo manual não são simulados depois, por mudança de modo.
                next = e with { Mode = mode, ProcessedDay = e.Mode == EconomyMode.Manual ? Math.Max(e.ProcessedDay, Today(state)) : e.ProcessedDay, PausedReason = null }; break;
            case EconomyAction.SaveParameters: if (c.Parameters is null) return Fail("invalid_economy_command"); next = e with { Parameters = c.Parameters }; break;
            case EconomyAction.SaveCountry:
                if (c.Country is null) return Fail("invalid_economy_command");
                var updated = EconomyRules.UpdateCountry(e.Configuration, c.Country); if (!updated.IsSuccess) return Fail(updated.Error!);
                next = e with { Configuration = updated.Value! };
                // Trocar os pesos encadeia o índice, para a troca não parecer inflação.
                if (Array.Find(e.Indexes ?? [], i => i.CountryId == c.Country.Id) is { } index && c.Country.Basket is { } basket)
                {
                    var old = e.Configuration.Countries.Single(x => x.Id == c.Country.Id).Basket!;
                    var link = EconomyRules.RelinkBasket(old, basket, index.Costs, index.Link); if (!link.IsSuccess) return Fail(link.Error!);
                    next = next with { Indexes = Put(next.Indexes, index with { Link = link.Value }, i => i.CountryId) };
                }
                break;
            case EconomyAction.SaveIndex:
                if (c.Index is not { } given || Array.Find(e.Configuration.Countries, x => x.Id == given.CountryId) is not { Basket: { } weights } country) return Fail("economy_basket_invalid");
                var before = Array.Find(e.Indexes ?? [], i => i.CountryId == given.CountryId);
                if (before is null)
                {
                    if (country.InitialPriceLevel.Amount is not { } level) return Fail("economy_missing_price_level");
                    var start = EconomyRules.BasketIndex(weights, given.Costs); if (!start.IsSuccess) return Fail(start.Error!);
                    before = new(given.CountryId, given.Costs, 1, start.Value, start.Value, level);
                }
                else
                {
                    // Só os custos mudam pela mão do mestre. Índice, nível e inflação saem da conta do mês.
                    if (EconomyRules.BasketIndex(weights, given.Costs, before.Link) is { IsSuccess: false } bad) return Fail(bad.Error!);
                    before = before with { Costs = given.Costs };
                }
                next = e with { Indexes = Put(e.Indexes, before, i => i.CountryId) }; break;
            case EconomyAction.SaveCorporation: if (c.Corporation is null) return Fail("invalid_economy_command"); next = e with { Corporations = Put(e.Corporations, c.Corporation, i => i.Id) }; break;
            case EconomyAction.SaveProduct: if (c.Product is null) return Fail("invalid_economy_command"); next = e with { Products = Put(e.Products, c.Product, i => i.Id) }; break;
            case EconomyAction.SaveFactory: if (c.Factory is null) return Fail("invalid_economy_command"); next = e with { Factories = Put(e.Factories, c.Factory, i => i.Id) }; break;
            case EconomyAction.SaveRoute: if (c.Route is null) return Fail("invalid_economy_command"); next = e with { Routes = Put(e.Routes, c.Route, i => i.Id) }; break;
            case EconomyAction.SaveMarket: if (c.Market is null) return Fail("invalid_economy_command"); next = e with { Markets = Put(e.Markets, c.Market, i => i.Id) }; break;
            case EconomyAction.SaveEvent:
                // Evento não reescreve período já fechado, e evento que já começou só pode ser encerrado.
                if (c.Event is null || c.Event.StartDay <= e.ProcessedDay || c.Event.Applied || (e.Events ?? []).Any(x => x.Id == c.Event.Id && x.StartDay <= e.ProcessedDay)) return Fail("economy_event_invalid");
                next = e with { Events = Put(e.Events, c.Event, i => i.Id) }; break;
            case EconomyAction.EndEvent:
                if (Array.Find(e.Events ?? [], x => x.Id == c.Id) is not { } ending || ending.EndDay is { } end && end <= e.ProcessedDay + 1) return Fail("economy_event_invalid");
                next = ending.StartDay > e.ProcessedDay ? e with { Events = [.. e.Events!.Where(x => x.Id != ending.Id)] }
                    : e with { Events = Put(e.Events, ending with { EndDay = e.ProcessedDay + 1 }, i => i.Id) }; break;
            case EconomyAction.SaveLoan:
                if (c.Loan is null || !Text(c.Loan.Owner, 100) || !(state.Assets?.Items ?? []).Any(i => i.Id == c.Loan.ItemId && i.Quantity > 0)) return Fail("item_unavailable");
                next = e with { Loans = Put(e.Loans, c.Loan, i => i.ItemId) }; break;
            case EconomyAction.EndLoan:
                if (!(e.Loans ?? []).Any(l => l.ItemId == c.Id)) return Fail("item_unavailable");
                next = e with { Loans = [.. e.Loans!.Where(l => l.ItemId != c.Id)] }; break;
            case EconomyAction.Remove:
                // Só sai o que ninguém usa e nunca foi negociado: o histórico continua apontando para algo que existe.
                if (Referenced(e, c.Id)) return Fail("economy_reference_in_use");
                next = e with
                {
                    Corporations = Without(e.Corporations, i => i.Id == c.Id),
                    Products = Without(e.Products, i => i.Id == c.Id),
                    Factories = Without(e.Factories, i => i.Id == c.Id && i.Reserve == 0),
                    Routes = Without(e.Routes, i => i.Id == c.Id),
                    Markets = Without(e.Markets, i => i.Id == c.Id && i.Stock.Amount is not > 0)
                };
                if (Count(next) == Count(e)) return Fail("economy_reference_in_use"); break;
            default: return Fail("invalid_economy_command");
        }
        return Validate(next, state) is { } error ? Fail(error) : Ok(state with { Economy = next });
    }

    private static int Count(EconomyState e) => (e.Corporations?.Length ?? 0) + (e.Products?.Length ?? 0) + (e.Factories?.Length ?? 0) + (e.Routes?.Length ?? 0) + (e.Markets?.Length ?? 0);
    private static T[]? Without<T>(T[]? items, Func<T, bool> gone) => items is null ? null : [.. items.Where(i => !gone(i))];
    private static bool Referenced(EconomyState e, string? id) => (e.Products ?? []).Any(p => p.CorporationId == id) || (e.Factories ?? []).Any(f => f.ProductId == id) || (e.Markets ?? []).Any(m => m.ProductId == id)
        || (e.Routes ?? []).Any(r => r.FactoryId == id || r.MarketId == id) || (e.Shipments ?? []).Any(s => s.RouteId == id || s.MarketId == id)
        || (e.Events ?? []).Any(v => v.TargetId == id) || (e.Transactions ?? []).Any(t => t.Quote?.MarketId == id);

    public static string? Validate(EconomyState e, CampaignState state)
    {
        if (EconomyRules.Validate(e.Configuration) is { } broken) return broken;
        var p = e.Parameters ?? new();
        if (p.DaysPerWeek is < 1 or > 60 || p.DaysPerMonth is < 1 or > 400 || p.MonthsPerYear is < 1 or > 60 || p.MaximumProductionChange is < 0 or > 1 || p.CoverageTolerance is < 0 or >= 1 || p.CorrectionMonths is < 1 or > 1200
            || p.ScarcityFloor is <= 0 or > 1 || p.ScarcityCeiling is < 1 or > 1000 || p.ScarcitySmoothing is <= 0 or > 1 || p.MinimumDemandRatio.HasValue != p.MaximumDemandRatio.HasValue
            || p.MinimumDemandRatio is < 0 || p.MaximumDemandRatio < p.MinimumDemandRatio) return "economy_parameters_invalid";
        var countries = e.Configuration.Countries.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        var corporations = e.Corporations ?? []; var products = e.Products ?? []; var factories = e.Factories ?? []; var routes = e.Routes ?? []; var markets = e.Markets ?? [];
        if (!Unique(corporations, c => c.Id) || corporations.Any(c => !Text(c.Name, 100) || c.Index?.Id != c.Id || EconomyRules.RefitCorporation(c.Index, c.Index.Minimum, c.Index.Maximum) is { IsSuccess: false }
            || c.CountryId is { } home && !countries.Contains(home))) return "economy_corporation_invalid";
        if (!Unique(products, c => c.Id) || products.GroupBy(c => (c.ModelId, c.ModelVersion, c.CorporationId)).Any(g => g.Count() > 1) || products.Any(c => !Enum.IsDefined(c.Valuation) || c.BasePrice is <= 0 or > Ceiling || c.NegotiatedPrice is <= 0 or > Ceiling
            || (c.Valuation == ValuationState.Negotiated) != c.NegotiatedPrice.HasValue || c.CorporationId is { } brand && corporations.All(x => x.Id != brand)
            || !(state.Assets?.Catalog?.Items ?? []).Any(m => m.Id == c.ModelId && m.Version == c.ModelVersion))) return "economy_product_invalid";
        if (!Unique(factories, f => f.Id) || factories.Any(f => !Text(f.Name, 100) || f.Reserve is < 0 or > Ceiling || products.All(x => x.Id != f.ProductId) || f.CountryId is { } place && !countries.Contains(place)
            || f.Line is null || f.Line.Id != f.Id || f.Line.MonthlyRate < 0 || f.Line.Capacity is < 0 or > Ceiling || f.Line.MonthlyRate > f.Line.Capacity || f.Line.Residual is < 0 or >= 1 || f.Line.RestartRate is <= 0)) return "economy_factory_invalid";
        if (!Unique(routes, r => r.Id) || routes.Any(r => r.Percent is < 0 or > 100 || r.Capacity is < 0 || r.DelayDays is < 0 or > 3650 || factories.All(f => f.Id != r.FactoryId) || markets.All(m => m.Id != r.MarketId)
                || factories.Single(f => f.Id == r.FactoryId).ProductId != markets.Single(m => m.Id == r.MarketId).ProductId)
            || routes.GroupBy(r => (r.FactoryId, r.MarketId)).Any(g => g.Count() > 1) || routes.GroupBy(r => r.FactoryId).Any(g => g.Sum(r => r.Percent) > 100)) return "economy_route_invalid";
        if (!Unique(markets, m => m.Id) || markets.Any(m => !Text(m.Name, 100) || !Text(m.Channel, 100) || !Enum.IsDefined(m.Legality) || !countries.Contains(m.CountryId) || products.All(x => x.Id != m.ProductId)
            || !Known(m.Stock, whole: true) || !Known(m.Compliance) || !Known(m.Logistics) || m.IdealCoverageMonths is <= 0 || m.ReferencePrice is <= 0 || m.Elasticity is < 0 or > 10 || m.Scarcity is <= 0
            || m.Demand is { } d && new[] { d.Population, d.Access, d.Interest, d.MonthlyFrequency, d.Circumstance, d.Institutional }.Any(v => !Known(v)))) return "economy_market_invalid";
        if (!Unique(e.Events ?? [], v => v.Id) || (e.Events ?? []).Any(v => !Text(v.Name, 100) || !Text(v.Reason, 1000) || !Enum.IsDefined(v.Kind) || v.EndDay <= v.StartDay || v.Factor is < 0 or > 1000 || !Target(e, v))) return "economy_event_invalid";
        return null;
    }

    private static bool Target(EconomyState e, EconomyEvent v) => v.Kind switch
    {
        EconomyEventKind.Demand or EconomyEventKind.Logistics => (e.Markets ?? []).Any(m => m.Id == v.TargetId || m.CountryId == v.TargetId) && (v.Kind == EconomyEventKind.Demand || v.Factor > 0),
        EconomyEventKind.Production => (e.Factories ?? []).Any(f => f.Id == v.TargetId),
        EconomyEventKind.RouteClosed => (e.Routes ?? []).Any(r => r.Id == v.TargetId),
        EconomyEventKind.BasketCost => v.Factor > 0 && (e.Indexes ?? []).Any(i => i.CountryId == v.TargetId && i.Costs.Any(c => c.Group == v.Group)),
        EconomyEventKind.CorporationRange => v.EndDay is null && v.Minimum > 0 && v.Maximum >= v.Minimum && (e.Corporations ?? []).Any(c => c.Id == v.TargetId),
        _ => false
    };
    private static bool Known(EconomyValue v, bool whole = false) => Enum.IsDefined(v.State) && (v.State == EconomyValueState.Known) == v.Amount.HasValue
        && v.Amount is null or (>= 0 and <= Ceiling) && (!whole || v.Amount is null || v.Amount == decimal.Truncate(v.Amount.Value));
    private static bool Unique<T>(T[] items, Func<T, string> id) => items.All(i => i is not null && Text(id(i), 100)) && items.Select(id).Distinct(StringComparer.Ordinal).Count() == items.Length;
    internal static T[] Put<T>(T[]? items, T item, Func<T, string> id)
    {
        var list = items ?? []; var at = Array.FindIndex(list, i => id(i) == id(item));
        return at < 0 ? [.. list, item] : [.. list.Select((i, n) => n == at ? item : i)];
    }

    // ---- Preço ----
    // Quem usa esta conta é o mercado, a cotação e o avanço do mês. Fator que falta é nomeado e nunca vira 1.
    internal static Result<EconomyQuote> Quote(EconomyState e, ItemModel[] models, EconomyMarket market, long day, int quantity, decimal? scarcity = null)
    {
        Result<EconomyQuote> No(string error) => Result<EconomyQuote>.Fail(error);
        if (quantity is < 1 or > 1_000_000) return No("economy_quantity_invalid");
        var product = (e.Products ?? []).Single(p => p.Id == market.ProductId); var model = Array.Find(models, m => m.Id == product.ModelId && m.Version == product.ModelVersion);
        if (model is null) return No("item_model_unavailable");
        if (product.Valuation == ValuationState.Negotiated)
            return Result<EconomyQuote>.Success(new(market.Id, model.Id, model.Version, day, product.NegotiatedPrice!.Value, checked(product.NegotiatedPrice.Value * quantity), quantity, product.NegotiatedPrice.Value, 1, 1, 1, 1, 1, 1, true));
        if (product.Valuation != ValuationState.Calculable) return No(product.Valuation == ValuationState.Priceless ? "economy_priceless" : "economy_missing_base");
        var rarity = EconomyRules.RarityFactor(model.Rarity); if (!rarity.IsSuccess) return No(rarity.Error!);
        // O catálogo já guarda o preço com a raridade. Tirá-la antes evita cobrar o fator duas vezes.
        if ((product.BasePrice ?? model.Price / rarity.Value) is not { } basePrice) return No("economy_missing_base");
        var brand = product.CorporationId is { } id ? EconomyValue.Of((e.Corporations ?? []).Single(c => c.Id == id).Index.Current) : EconomyValue.NotApplicable;
        var level = Array.Find(e.Indexes ?? [], i => i.CountryId == market.CountryId)?.PriceLevel ?? e.Configuration.Countries.Single(c => c.Id == market.CountryId).InitialPriceLevel.Amount;
        var logistics = market.Logistics.Amount is { } cost ? EconomyValue.Of(cost * Factor(e, EconomyEventKind.Logistics, day, market)) : market.Logistics;
        var pressure = scarcity ?? market.Scarcity;
        var price = EconomyRules.Price(new(EconomyValue.Of(basePrice), model.Rarity, brand, level is { } l ? EconomyValue.Of(l) : EconomyValue.Unset, pressure is { } s ? EconomyValue.Of(s) : EconomyValue.Unset, market.Compliance, logistics));
        return !price.IsSuccess ? No(price.Error!) : Result<EconomyQuote>.Success(new(market.Id, model.Id, model.Version, day, price.Value!.Credits, checked(price.Value.Credits * quantity), quantity,
            basePrice, rarity.Value, brand.Amount ?? 1, level!.Value, pressure!.Value, market.Compliance.Amount!.Value, logistics.Amount!.Value));
    }

    internal static decimal Factor(EconomyState e, EconomyEventKind kind, long day, EconomyMarket market) =>
        Live(e, kind, day).Where(v => v.TargetId == market.Id || v.TargetId == market.CountryId).Aggregate(1m, (product, v) => product * v.Factor);
    internal static IEnumerable<EconomyEvent> Live(EconomyState e, EconomyEventKind kind, long day) => (e.Events ?? []).Where(v => v.Kind == kind && v.StartDay <= day && (v.EndDay is null || day < v.EndDay));

    public static MarketAvailability Availability(EconomyMarket m) => m.Stock.State switch
    { EconomyValueState.NotConfigured => MarketAvailability.NotConfigured, EconomyValueState.NotApplicable => MarketAvailability.NotOffered, _ => m.Stock.Amount switch { >= PlentyFrom => MarketAvailability.InStock, > 0 => MarketAvailability.LowStock, _ => MarketAvailability.OutOfStock } };

    // Jogador lê o estoque em faixas (decisão do CCO de 27/12/2026). O pedido dele é respondido pela faixa, que já está à vista:
    // se dependesse da prateleira, tentar quantidades diferentes contaria as unidades. Pedido maior passa pelo mestre, que vê o número.
    public const int PlentyFrom = 10;
    public static Result<bool> PlayerOrder(CampaignState state, EconomyChange c)
    {
        if (c.Action != EconomyAction.Buy || Array.Find(state.Economy?.Markets ?? [], m => m.Id == c.MarketId) is not { } market) return Result<bool>.Success(true);
        return Availability(market) switch
        {
            MarketAvailability.InStock when c.Quantity > PlentyFrom => Result<bool>.Fail("economy_order_needs_master"),
            MarketAvailability.LowStock when c.Quantity > 1 => Result<bool>.Fail("economy_order_needs_master"),
            MarketAvailability.OutOfStock => Result<bool>.Fail("economy_out_of_stock"),
            _ => Result<bool>.Success(true)
        };
    }

    // ---- Dinheiro ----
    private static Result<CampaignState> Money(CampaignState state, EconomyState e, Guid commandId, EconomyChange c)
    {
        if (c.CharacterId is not { } who || state.Characters.All(x => x.Id != who)) return Fail("economy_character_unknown");
        switch (c.Action)
        {
            case EconomyAction.AdjustWallet:
                return c is { Physical: 0, Digital: 0 } ? Fail("economy_amount_invalid") : Post(state, e, commandId, EconomyTransactionKind.Adjustment, who, c.Physical, c.Digital, c.Reason!);
            case EconomyAction.Transfer:
                if (c.CounterpartId is not { } other || other == who || state.Characters.All(x => x.Id != other)) return Fail("economy_character_unknown");
                if (c.Physical < 0 || c.Digital < 0 || c is { Physical: 0, Digital: 0 }) return Fail("economy_amount_invalid");
                var sent = Post(state, e, commandId, EconomyTransactionKind.Transfer, who, -c.Physical, -c.Digital, c.Reason!, other);
                return sent.IsSuccess ? Post(sent.Value!, sent.Value!.Economy!, commandId, EconomyTransactionKind.Transfer, other, c.Physical, c.Digital, c.Reason!, who) : sent;
            case EconomyAction.Convert:
                // Depósito ou saque: a mesma quantia troca de bolso.
                return c.Physical == 0 || c.Digital != -c.Physical ? Fail("economy_amount_invalid") : Post(state, e, commandId, EconomyTransactionKind.Conversion, who, c.Physical, c.Digital, c.Reason!);
            case EconomyAction.Borrow:
                if (c.Debt is not { } debt || debt.CharacterId != who || !Text(debt.Id, 100) || !Text(debt.Creditor, 100) || debt.Principal <= 0 || debt.Principal > Ceiling || debt.Balance != debt.Principal
                    || debt.Terms is null || debt.Terms.Length > 1000 || (e.Debts ?? []).Any(d => d.Id == debt.Id)) return Fail("economy_debt_invalid");
                // Dívida pode ter vindo de dinheiro (entra na carteira) ou de um favor, de um serviço ou da história (não entra). O valor que entra é declarado e nunca passa do devido.
                if (c.Physical < 0 || c.Digital < 0 || checked(c.Physical + c.Digital) > debt.Principal) return Fail("economy_amount_invalid");
                return Post(state, e with { Debts = [.. e.Debts ?? [], debt] }, commandId, EconomyTransactionKind.Loan, who, c.Physical, c.Digital, c.Reason!, debtId: debt.Id);
            default:
                var owed = Array.Find(e.Debts ?? [], d => d.Id == c.Id && d.CharacterId == who); var paid = c.Physical < 0 || c.Digital < 0 ? 0 : checked(c.Physical + c.Digital);
                if (owed is null || paid <= 0 || paid > owed.Balance) return Fail("economy_debt_invalid");
                return Post(state, e with { Debts = Put(e.Debts, owed with { Balance = owed.Balance - paid }, d => d.Id) }, commandId, EconomyTransactionKind.DebtPayment, who, -c.Physical, -c.Digital, c.Reason!, debtId: owed.Id);
        }
    }

    private static Result<CampaignState> Post(CampaignState state, EconomyState e, Guid commandId, EconomyTransactionKind kind, Guid who, long physical, long digital, string reason,
        Guid? other = null, string? itemId = null, string? debtId = null, EconomyQuote? quote = null)
    {
        var wallet = Array.Find(e.Wallets ?? [], w => w.CharacterId == who) ?? new(who);
        wallet = wallet with { Physical = checked(wallet.Physical + physical), Digital = checked(wallet.Digital + digital) };
        if (wallet.Physical < 0 || wallet.Digital < 0) return Fail("economy_funds_short");
        if (wallet.Physical > Ceiling || wallet.Digital > Ceiling) return Fail("economy_overflow");
        var sequence = (e.Transactions is { Length: > 0 } all ? all[^1].Sequence : 0) + 1;
        return Ok(state with
        {
            Economy = e with
            {
                Wallets = [.. (e.Wallets ?? []).Where(w => w.CharacterId != who), wallet],
                Transactions = [.. e.Transactions ?? [], new($"{commandId:N}-{sequence}", sequence, Today(state), kind, who, physical, digital, reason, other, itemId, debtId, quote)]
            }
        });
    }

    // Quanto sai de cada bolso é escolha de quem paga, e a soma precisa bater com a cotação.
    private static string? Settles(EconomyChange c, long total) => c.ExpectedTotal != total ? "economy_quote_changed"
        : c.Physical < 0 || c.Digital < 0 || checked(c.Physical + c.Digital) != total ? "economy_payment_mismatch" : null;

    // ---- Comércio ----
    public static Result<EconomyQuote> Price(CampaignState state, EconomyChange c)
    {
        Result<EconomyQuote> No(string error) => Result<EconomyQuote>.Fail(error);
        if (state.Economy is not { } e) return No("economy_not_enabled");
        if (Array.Find(e.Markets ?? [], m => m.Id == c.MarketId) is not { } market) return No("economy_market_unknown");
        var models = state.Assets?.Catalog?.Items ?? [];
        try
        {
            if (c.Action == EconomyAction.Buy) return Quote(e, models, market, Today(state), c.Quantity);
            if (c.Action is not (EconomyAction.Sell or EconomyAction.Repair)) return No("invalid_economy_command");
            var item = Array.Find(state.Assets?.Items ?? [], i => i.Id == c.ItemId && i.Quantity > 0); if (item is null) return No("item_unavailable");
            var model = models.Single(m => m.Id == item.ModelId && m.Version == item.ModelVersion); var product = (e.Products ?? []).Single(p => p.Id == market.ProductId);
            // O preço de referência é o de uma unidade nova do mesmo modelo, no mercado escolhido, exista ou não unidade à venda.
            if (product.ModelId != model.Id || product.ModelVersion != model.Version) return No("economy_reference_mismatch");
            if (model.MaximumIntegrity <= 0 || InventoryRules.EffectiveIntegrity(item) is not { } integrity) return No("economy_condition_requires_arbitration");
            var fresh = Quote(e, models, market, Today(state), 1); if (!fresh.IsSuccess) return fresh;
            var price = EconomyValue.Of(fresh.Value!.UnitPrice);
            var total = c.Action == EconomyAction.Sell ? c.Buyer is { } buyer ? EconomyRules.ResaleValue(price, integrity, model.MaximumIntegrity, buyer, c.IndividualFactor) : Result<long>.Fail("economy_buyer_invalid")
                : c.Service is { } service ? EconomyRules.RepairCost(price, integrity, model.MaximumIntegrity, c.Restored ?? 0, service, c.IndividualFactor) : Result<long>.Fail("economy_service_invalid");
            return total.IsSuccess ? Result<EconomyQuote>.Success(fresh.Value with { Total = total.Value }) : No(total.Error!);
        }
        catch (OverflowException) { return No("economy_overflow"); }
    }

    private static Result<CampaignState> Buy(CampaignState state, EconomyState e, Guid commandId, EconomyChange c)
    {
        if (c.CharacterId is not { } who || state.Characters.All(x => x.Id != who)) return Fail("economy_character_unknown");
        if (Array.Find(e.Markets ?? [], m => m.Id == c.MarketId) is not { } market) return Fail("economy_market_unknown");
        if (market.Legality is TradeLegality.Excluded or TradeLegality.NotConfigured || market.Legality == TradeLegality.Prohibited && !market.Clandestine) return Fail("economy_trade_forbidden");
        if (market.Stock.Amount is not { } stock) return Fail("economy_market_incomplete");
        var quote = Price(state, c); if (!quote.IsSuccess) return Fail(quote.Error!);
        if (Settles(c, quote.Value!.Total) is { } error) return Fail(error);
        var wallet = Array.Find(e.Wallets ?? [], w => w.CharacterId == who); if ((wallet?.Physical ?? 0) < c.Physical || (wallet?.Digital ?? 0) < c.Digital) return Fail("economy_funds_short");
        if (stock < c.Quantity) return Fail("economy_out_of_stock");
        // Uma cópia por compra para o que tem integridade própria; munição e consumível podem vir em pilha.
        var itemId = $"compra-{commandId:N}";
        var created = AssetEngine.Apply(state, commandId, new(AssetAction.CreateItem, Id: itemId, Reason: c.Reason, CharacterId: who, ModelId: quote.Value.ModelId, ModelVersion: quote.Value.ModelVersion, Quantity: c.Quantity));
        if (!created.IsSuccess) return created;
        return Post(created.Value!, e with { Markets = Put(e.Markets, market with { Stock = EconomyValue.Of(stock - c.Quantity) }, m => m.Id) }, commandId, EconomyTransactionKind.Purchase, who, -c.Physical, -c.Digital, c.Reason!, itemId: itemId, quote: quote.Value);
    }

    private static Result<ItemInstance> Own(CampaignState state, EconomyState e, EconomyChange c)
    {
        var item = Array.Find(state.Assets?.Items ?? [], i => i.Id == c.ItemId && i.Quantity > 0);
        return item is null || item.OwnerCharacterId != c.CharacterId ? Result<ItemInstance>.Fail("item_unavailable")
            : c.Action == EconomyAction.Sell && (e.Loans ?? []).Any(l => l.ItemId == item.Id) ? Result<ItemInstance>.Fail("economy_item_borrowed")
            : (state.Encounters ?? []).Any(x => x.Started && !x.Ended && x.Participants.Any(p => p.Profile.CharacterId == item.OwnerCharacterId)) ? Result<ItemInstance>.Fail("use_combat_command") : Result<ItemInstance>.Success(item);
    }

    private static Result<CampaignState> Sell(CampaignState state, EconomyState e, Guid commandId, EconomyChange c)
    {
        var item = Own(state, e, c); if (!item.IsSuccess) return Fail(item.Error!); if (item.Value!.Quantity != 1 || c.Quantity != 1) return Fail("economy_quantity_invalid");
        var quote = Price(state, c); if (!quote.IsSuccess) return Fail(quote.Error!); if (Settles(c, quote.Value!.Total) is { } error) return Fail(error);
        // A cópia sai da mochila e fica no registro, para combates e histórico antigos continuarem sabendo qual era. Usada não volta ao estoque de novas.
        var sold = item.Value with { Quantity = 0, Position = "vendido", Slot = null, History = [.. item.Value.History ?? [], c.Reason!] };
        return Post(state with { Assets = state.Assets! with { Items = [.. state.Assets.Items!.Select(i => i.Id == sold.Id ? sold : i)] } }, e, commandId, EconomyTransactionKind.Sale, c.CharacterId!.Value, c.Physical, c.Digital, c.Reason!, itemId: sold.Id, quote: quote.Value);
    }

    private static Result<CampaignState> Repair(CampaignState state, EconomyState e, Guid commandId, EconomyChange c)
    {
        var item = Own(state, e, c); if (!item.IsSuccess) return Fail(item.Error!);
        var quote = Price(state, c); if (!quote.IsSuccess) return Fail(quote.Error!); if (Settles(c, quote.Value!.Total) is { } error) return Fail(error);
        var repaired = AssetEngine.Apply(state, commandId, new(AssetAction.RepairItem, Id: item.Value!.Id, Amount: c.Restored!.Value, Reason: c.Reason));
        return repaired.IsSuccess ? Post(repaired.Value!, e, commandId, EconomyTransactionKind.Repair, c.CharacterId!.Value, -c.Physical, -c.Digital, c.Reason!, itemId: item.Value.Id, quote: quote.Value) : repaired;
    }

    // ---- Leitura ----
    public static EconomyView? Project(CampaignState state, bool gm, Func<Guid, bool> own)
    {
        if (state.Economy is not { } e) return null;
        var models = state.Assets?.Catalog?.Items ?? []; var loans = (e.Loans ?? []).ToDictionary(l => l.ItemId, l => l.Owner, StringComparer.Ordinal);
        EconomyAssetLine Line(ItemInstance item)
        {
            var model = Array.Find(models, m => m.Id == item.ModelId && m.Version == item.ModelVersion);
            var product = (e.Products ?? []).FirstOrDefault(p => p.ModelId == item.ModelId && p.ModelVersion == item.ModelVersion);
            var priceless = product?.Valuation == ValuationState.Priceless;
            // Valor de catálogo por unidade nova. É referência de patrimônio, não promessa de venda; o que não tem preço continua sem preço.
            decimal? unit = priceless || InventoryRules.IsDestroyed(item) ? null : model?.Price is > 0 and <= Ceiling ? model.Price : null;
            long? value = unit is { } u && u * item.Quantity <= Ceiling ? (long)Numbers.RoundAway(u * item.Quantity) : null;
            return new(item.Id, item.Name, value, priceless ? "incalculável" : InventoryRules.IsDestroyed(item) ? "destruído" : value is null ? "sem valor definido" : loans.TryGetValue(item.Id, out var owner) ? "de " + owner : "valor de catálogo");
        }
        var people = state.Characters.Where(c => gm || own(c.Id)).Select(c =>
        {
            var wallet = Array.Find(e.Wallets ?? [], w => w.CharacterId == c.Id) ?? new(c.Id);
            var items = (state.Assets?.Items ?? []).Where(i => i.OwnerCharacterId == c.Id && i.Quantity > 0).ToArray();
            var property = items.Where(i => !loans.ContainsKey(i.Id)).Select(Line).ToArray();
            return new EconomyPerson(c.Id, wallet.Physical, wallet.Digital, (e.Debts ?? []).Where(d => d.CharacterId == c.Id).ToArray(), property, items.Where(i => loans.ContainsKey(i.Id)).Select(Line).ToArray(),
                property.Sum(p => p.Value ?? 0), property.Any(p => p.Value is null), (e.Transactions ?? []).Where(t => t.CharacterId == c.Id).Select(t => gm ? t : t with { Quote = null }).Reverse().Take(200).ToArray());
        }).ToArray();
        var offers = (e.Markets ?? []).Where(m => gm || m.OpenToPlayers).Select(m =>
        {
            var product = e.Products!.Single(p => p.Id == m.ProductId); var quote = Quote(e, models, m, Today(state), 1);
            return new EconomyOffer(m.Id, m.Name, e.Configuration.Countries.Single(c => c.Id == m.CountryId).Name, m.Channel, product.ModelId, product.ModelVersion, Array.Find(models, i => i.Id == product.ModelId && i.Version == product.ModelVersion)?.Name ?? product.ModelId,
                Availability(m), m.Legality, quote.IsSuccess ? quote.Value!.UnitPrice : null, gm ? quote.Error : quote.IsSuccess ? null : "economy_price_unavailable");
        }).ToArray();
        // A semente decide o futuro das corporações: nem o mestre precisa vê-la na tela.
        return new(Today(state), people, offers, gm ? e with { Seed = "", Transactions = null, Periods = [.. (e.Periods ?? []).Reverse().Take(300)] } : null);
    }

    private static bool Text(string? value, int maximum) => !string.IsNullOrWhiteSpace(value) && value.Length <= maximum;
    private static Result<CampaignState> Ok(CampaignState state) => Result<CampaignState>.Success(state);
    private static Result<CampaignState> Fail(string error) => Result<CampaignState>.Fail(error);
}
