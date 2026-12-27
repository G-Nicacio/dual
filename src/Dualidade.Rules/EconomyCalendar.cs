using System.Globalization;
using Dualidade.Domain;

namespace Dualidade.Rules;

// Um dia de campanha por vez, sempre na mesma ordem: eventos e entregas, semana, mês e ano.
// Por isso avançar um ano de uma vez dá exatamente o mesmo resultado que avançar dia por dia.
public static class EconomyCalendar
{
    public const int KeptPeriods = 2000;
    private const string Reserve = "~reserva";

    public static Result<EconomyState> Run(Guid campaignId, EconomyState economy, long target, ItemModel[]? models = null)
    {
        for (var day = checked(economy.ProcessedDay + 1); day <= target; day++)
        {
            var next = Day(campaignId, economy, day, models ?? []);
            if (!next.IsSuccess) return next;
            economy = next.Value! with { ProcessedDay = day };
        }
        return Result<EconomyState>.Success(economy);
    }

    private static Result<EconomyState> Day(Guid campaignId, EconomyState e, long day, ItemModel[] models)
    {
        var p = e.Parameters ?? new(); var log = new List<EconomyPeriodEntry>();
        void Log(EconomyPeriod period, string subject, string detail) => log.Add(new($"{day}-{period}-{subject}-{log.Count}", day, period, subject, detail));

        // Escândalo e sucesso trocam a faixa da marca uma vez, no dia marcado.
        foreach (var evt in (e.Events ?? []).Where(v => v is { Kind: EconomyEventKind.CorporationRange, Applied: false } && v.StartDay <= day).OrderBy(v => v.Id, StringComparer.Ordinal).ToArray())
        {
            var corporation = e.Corporations!.Single(c => c.Id == evt.TargetId);
            var refit = EconomyRules.RefitCorporation(corporation.Index, evt.Minimum!.Value, evt.Maximum!.Value); if (!refit.IsSuccess) return Fail(refit.Error!);
            e = e with { Corporations = EconomyEngine.Put(e.Corporations, corporation with { Index = refit.Value!.Index }, c => c.Id), Events = EconomyEngine.Put(e.Events, evt with { Applied = true }, v => v.Id) };
            Log(EconomyPeriod.Daily, corporation.Id, $"Faixa mudou por {evt.Name}; índice {Number(corporation.Index.Current)} foi para {Number(refit.Value.Index.Current)}");
        }
        foreach (var shipment in (e.Shipments ?? []).Where(s => s.DueDay <= day).OrderBy(s => s.Id, StringComparer.Ordinal).ToArray())
        {
            e = Deliver(e, shipment.MarketId, shipment.Units) with { Shipments = [.. e.Shipments!.Where(s => s.Id != shipment.Id)] };
            Log(EconomyPeriod.Daily, shipment.MarketId, $"Chegaram {shipment.Units} unidades");
        }
        if (day % p.DaysPerWeek == 0)
            foreach (var corporation in (e.Corporations ?? []).Where(c => c.Active).OrderBy(c => c.Id, StringComparer.Ordinal).ToArray())
            {
                var step = EconomyRules.StepCorporation(corporation.Index, e.Seed, campaignId, day / p.DaysPerWeek); if (!step.IsSuccess) return Fail(step.Error!);
                e = e with { Corporations = EconomyEngine.Put(e.Corporations, corporation with { Index = step.Value! }, c => c.Id) };
                Log(EconomyPeriod.Weekly, corporation.Id, $"Índice {Number(corporation.Index.Current)} foi para {Number(step.Value!.Current)}");
            }
        if (day % p.DaysPerMonth == 0)
        {
            var month = Month(e, day, models, p, Log); if (!month.IsSuccess) return month; e = month.Value!;
            // O ano só junta o que os meses já fizeram. Nada é aplicado de novo.
            if (day / p.DaysPerMonth % p.MonthsPerYear == 0)
                foreach (var index in e.Indexes ?? []) Log(EconomyPeriod.Yearly, index.CountryId, $"Nível de preços fechou o ano em {Number(index.PriceLevel)}");
        }
        if (log.Count > 0) e = e with { Periods = [.. (e.Periods ?? []).Concat(log).TakeLast(KeptPeriods)] };
        return Result<EconomyState>.Success(e);
    }

    // Mercado só anda sozinho quando tudo o que a conta usa foi informado. O incompleto fica como está, sem número inventado.
    private static bool Ready(EconomyMarket m) => m is { Stock.Amount: not null, Demand: not null, IdealCoverageMonths: not null, ReferencePrice: not null } && BaseDemand(m).IsSuccess;

    // A compra de organizações soma à da população, e uma pode existir sem a outra.
    private static Result<decimal> BaseDemand(EconomyMarket m)
    {
        var d = m.Demand!; var institutional = d.Institutional.Amount ?? 0;
        if (d.Population.State == EconomyValueState.NotApplicable) return d.Institutional.Amount is null ? Result<decimal>.Fail("economy_market_incomplete") : Result<decimal>.Success(institutional);
        var people = EconomyRules.BaseDemand(new(d.Population, d.Access, d.Interest, d.MonthlyFrequency, d.Circumstance));
        return people.IsSuccess ? Result<decimal>.Success(checked(people.Value + institutional)) : people;
    }

    private static Result<EconomyState> Month(EconomyState e, long day, ItemModel[] models, EconomyParameters p, Action<EconomyPeriod, string, string> log)
    {
        // 1. A fotografia do mês anterior: demanda sai do preço antigo, e ninguém vê o resultado do vizinho antes da hora.
        var demand = new SortedDictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var market in (e.Markets ?? []).Where(Ready))
        {
            var basis = BaseDemand(market).Value * EconomyEngine.Factor(e, EconomyEventKind.Demand, day, market);
            var effective = EconomyRules.EffectiveDemand(basis, market.ReferencePrice!.Value, market.LastPrice ?? market.ReferencePrice.Value, market.Elasticity,
                p.MinimumDemandRatio is { } low ? new(low, p.MaximumDemandRatio!.Value) : null);
            if (!effective.IsSuccess) return Fail(effective.Error!); demand[market.Id] = effective.Value;
        }

        // 2. Produção. Fábricas do mesmo produto dividem a conta pela capacidade, para duas não correrem atrás da mesma falta.
        var plans = new List<(EconomyFactory Factory, long Units)>();
        foreach (var group in (e.Factories ?? []).GroupBy(f => f.ProductId, StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var markets = (e.Markets ?? []).Where(m => m.ProductId == group.Key && demand.ContainsKey(m.Id)).ToArray(); if (markets.Length == 0) continue;
            var wanted = markets.Sum(m => demand[m.Id]);
            var supply = markets.Sum(m => m.Stock.Amount!.Value) + group.Sum(f => f.Reserve) + (e.Shipments ?? []).Where(s => markets.Any(m => m.Id == s.MarketId)).Sum(s => s.Units);
            var cover = wanted > 0 ? markets.Sum(m => m.IdealCoverageMonths!.Value * demand[m.Id]) / wanted : markets.Average(m => m.IdealCoverageMonths!.Value);
            var capacity = group.Where(f => f.Line.Active).Sum(f => f.Line.Capacity);
            foreach (var factory in group.OrderBy(f => f.Id, StringComparer.Ordinal))
            {
                if (!factory.Line.Active || capacity <= 0) { plans.Add((factory, 0)); continue; }
                var share = factory.Line.Capacity / capacity;
                var plan = EconomyRules.PlanProduction(factory.Line, supply * share, wanted * share, cover, p.CoverageTolerance, p.CorrectionMonths, p.MaximumProductionChange); if (!plan.IsSuccess) return Fail(plan.Error!);
                // Evento limita o que sai este mês sem apagar o ritmo da linha: passado o evento, ela volta de onde estava.
                var limit = EconomyEngine.Live(e, EconomyEventKind.Production, day).Where(v => v.TargetId == factory.Id).Aggregate(factory.Line.Capacity, (left, v) => left * v.Factor);
                var total = Math.Min(plan.Value!.Line.MonthlyRate, limit) + factory.Line.Residual; var units = (long)decimal.Floor(total);
                plans.Add((factory with { Line = plan.Value.Line with { Residual = total - units } }, units));
                log(EconomyPeriod.Monthly, factory.Id, plan.Value.NeedsRestart ? "Linha parada: precisa de um ritmo de retomada" : $"Produziu {units} unidades");
            }
        }

        // 3. Distribuição. Rota fechada, sem espaço ou sem percentual deixa a mercadoria na reserva da fábrica.
        foreach (var (factory, units) in plans)
        {
            var routes = (e.Routes ?? []).Where(r => r.FactoryId == factory.Id).OrderBy(r => r.Id, StringComparer.Ordinal).ToArray(); var stock = checked(factory.Reserve + units);
            var left = stock;
            if (routes.Length > 0 && stock > 0)
            {
                var closed = EconomyEngine.Live(e, EconomyEventKind.RouteClosed, day).Select(v => v.TargetId).ToHashSet(StringComparer.Ordinal);
                bool Receives(EconomyRoute r) => r.Open && !closed.Contains(r.Id) && e.Markets!.Single(m => m.Id == r.MarketId).Stock.Amount is not null;
                DistributionShare[] shares = [.. routes.Select(r => new DistributionShare(r.Id, r.Percent, Receives(r) ? r.Capacity : 0)), new(Reserve, 100 - routes.Sum(r => r.Percent), 0)];
                var sent = EconomyRules.Distribute(stock, 0, shares); if (!sent.IsSuccess) return Fail(sent.Error!);
                left = sent.Value!.Reserve;
                foreach (var route in routes.Where(r => sent.Value.Shipped[r.Id] > 0))
                    e = route.DelayDays == 0 ? Deliver(e, route.MarketId, sent.Value.Shipped[route.Id])
                        : e with { Shipments = [.. e.Shipments ?? [], new($"{route.Id}-{day}", route.Id, route.MarketId, sent.Value.Shipped[route.Id], checked(day + route.DelayDays))] };
            }
            e = e with { Factories = EconomyEngine.Put(e.Factories, factory with { Reserve = left }, f => f.Id) };
        }

        // 4 e 5. Vendas do público, dentro do que há na prateleira, e a pressão que sobrou. Demanda não atendida fica anotada e não se acumula.
        foreach (var (id, wanted) in demand)
        {
            var market = e.Markets!.Single(m => m.Id == id); var stock = (long)market.Stock.Amount!.Value; var due = wanted + market.SalesResidual;
            var sold = (long)Math.Min(stock, decimal.Floor(due)); var unmet = decimal.Floor(due) - sold; var left = stock - sold;
            var pressure = EconomyRules.Scarcity(EconomyValue.Of(left), EconomyValue.Of(wanted), market.IdealCoverageMonths!.Value, market.Scarcity, new(p.ScarcityFloor, p.ScarcityCeiling, p.ScarcitySmoothing));
            if (!pressure.IsSuccess) return Fail(pressure.Error!);
            e = e with { Markets = EconomyEngine.Put(e.Markets, market with { Stock = EconomyValue.Of(left), Scarcity = pressure.Value!.Applied, SalesResidual = due - decimal.Floor(due), LastSales = sold, LastUnmet = unmet, LastDemand = wanted }, m => m.Id) };
            log(EconomyPeriod.Monthly, id, $"Vendeu {sold} de {Number(wanted)} procuradas; restam {left}; pressão {Number(pressure.Value.Applied)}");
        }

        // 6. Inflação pela cesta. Evento encarece enquanto dura e devolve o custo depois.
        foreach (var index in (e.Indexes ?? []).OrderBy(i => i.CountryId, StringComparer.Ordinal).ToArray())
        {
            var country = e.Configuration.Countries.Single(c => c.Id == index.CountryId);
            var costs = index.Costs.Select(c => c with { Current = EconomyEngine.Live(e, EconomyEventKind.BasketCost, day).Where(v => v.TargetId == index.CountryId && v.Group == c.Group).Aggregate(c.Current, (cost, v) => cost * v.Factor) }).ToArray();
            var current = EconomyRules.BasketIndex(country.Basket!, costs, index.Link); if (!current.IsSuccess) return Fail(current.Error!);
            var level = EconomyRules.PriceLevel(country.InitialPriceLevel.Amount!.Value, index.InitialIndex, current.Value); var inflation = EconomyRules.InflationPercent(index.Index, current.Value);
            if (!level.IsSuccess || !inflation.IsSuccess) return Fail(level.Error ?? inflation.Error!);
            e = e with { Indexes = EconomyEngine.Put(e.Indexes, index with { Index = current.Value, PriceLevel = level.Value, InflationPercent = inflation.Value }, i => i.CountryId) };
            log(EconomyPeriod.Monthly, index.CountryId, $"Inflação {Number(inflation.Value)}%; nível de preços {Number(level.Value)}");
        }

        // 7. O preço que o próximo mês vai enxergar. Sem cotação possível, a demanda continua no de referência.
        foreach (var id in demand.Keys)
        {
            var market = e.Markets!.Single(m => m.Id == id); var quote = EconomyEngine.Quote(e, models, market, day, 1);
            if (quote.IsSuccess) e = e with { Markets = EconomyEngine.Put(e.Markets, market with { LastPrice = quote.Value!.UnitPrice }, m => m.Id) };
        }
        return Result<EconomyState>.Success(e);
    }

    private static EconomyState Deliver(EconomyState e, string marketId, long units)
    {
        var market = e.Markets!.Single(m => m.Id == marketId);
        return e with { Markets = EconomyEngine.Put(e.Markets, market with { Stock = EconomyValue.Of((market.Stock.Amount ?? 0) + units) }, m => m.Id) };
    }
    private static string Number(decimal value) => decimal.Round(value, 4).ToString("0.####", CultureInfo.InvariantCulture);
    private static Result<EconomyState> Fail(string error) => Result<EconomyState>.Fail(error);
}
