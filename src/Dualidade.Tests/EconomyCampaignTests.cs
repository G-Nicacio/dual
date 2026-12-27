using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

// Etapas 2 a 4 da economia: cadastro, carteiras, comércio e calendário dentro da campanha. Todos os números daqui são sintéticos.
public sealed class EconomyCampaignTests
{
    internal static readonly Guid Buyer = Guid.Parse("00000000-0000-4000-8000-0000000000e1"), Other = Guid.Parse("00000000-0000-4000-8000-0000000000e2");
    internal const string V = "1";
    internal static readonly ItemModel Sword = new("sword", V, "Espada de teste", ItemKind.Weapon, "fixture", true, WeightKg: 1, Price: 50000, MaximumIntegrity: 1600, Rarity: 4, Weapon: new("Lâminas longas", [new(1, 10)], [AttributeKind.Strength], 1.5m, 1));
    private static readonly ItemModel Potion = new("potion", V, "Poção de teste", ItemKind.Consumable, "fixture", true, WeightKg: 1, Price: 20), Odd = new("odd", V, "Sem preço", ItemKind.Tool, "fixture", true, WeightKg: 1);

    private static EconomyValue Of(decimal v) => EconomyValue.Of(v);
    internal static EconomyMarket Shelf(string id = "loja", string product = "espada", decimal stock = 3) => new(id, "Loja " + id, "pais-1", product, "loja", TradeLegality.Legal, Of(stock), Of(1), Of(1.5m), Scarcity: 2);
    private static MarketDemand People(decimal monthly) => new(Of(1000), Of(1), Of(1), Of(monthly / 1000), Of(1), EconomyValue.Unset);

    internal static CampaignState Try(CampaignState s, EconomyChange c, string? error = null)
    {
        var before = JsonSerializer.Serialize(s); var r = EconomyEngine.Apply(s, Guid.NewGuid(), c with { Reason = c.Reason ?? "Fixture" });
        Assert.Equal(before, JsonSerializer.Serialize(s)); // Comando nenhum mexe no estado que recebeu.
        if (error is null) { Assert.True(r.IsSuccess, r.Error); return r.Value!; }
        Assert.Equal(error, r.Error); return s;
    }
    internal static CampaignState Campaign(params ItemModel[] more)
    {
        var s = new CampaignState(Guid.Parse("00000000-0000-4000-8000-0000000000ec"), "Economia", 0, [], [new(Buyer, "A", "", "", "", true, null), new(Other, "B", "", "", "", true, null)],
            [], [], [], [], [], [], [], Timeline: new(), Assets: new(Catalog: AssetCatalogRules.Import(new(), new([Sword, Potion, Odd, .. more])).Value));
        s = Try(s, new(EconomyAction.Enable, "semente"));
        s = Try(s, new(EconomyAction.SaveCountry, Country: s.Economy!.Configuration.Countries[1] with { InitialPriceLevel = Of(1.2m), Basket = [new("tudo", 100)] }));
        s = Try(s, new(EconomyAction.SaveCorporation, Corporation: new("marca", "Marca", new("marca", 2.5m, 2.7m, 2.6m, .05m, 0))));
        s = Try(s, new(EconomyAction.SaveProduct, Product: new("espada", "sword", V, "marca")));
        return Try(s, new(EconomyAction.SaveMarket, Market: Shelf()));
    }
    internal static CampaignState At(CampaignState s, long day) => s with { Timeline = s.Timeline! with { Seconds = day * EconomyEngine.SecondsPerDay } };
    private static EconomyWallet Wallet(CampaignState s, Guid who) => s.Economy!.Wallets!.Single(w => w.CharacterId == who);
    private static EconomyMarket Market(CampaignState s, string id = "loja") => s.Economy!.Markets!.Single(m => m.Id == id);
    internal static EconomyChange Purchase(long total, long physical = 0) => new(EconomyAction.Buy, CharacterId: Buyer, MarketId: "loja", ExpectedTotal: total, Physical: physical, Digital: total - physical);
    private static CampaignState Rich(CampaignState s) => Try(s, new(EconomyAction.AdjustWallet, CharacterId: Buyer, Physical: 100_000, Digital: 900_000));

    [Fact]
    public void WithoutTheSwitchTheCampaignHasNoEconomyAndSavesNothing()
    {
        var s = new CampaignState(Guid.NewGuid(), "Sem", 0, [], [], [], [], [], [], [], [], []);
        Assert.DoesNotContain("Economy", JsonSerializer.Serialize(s)); Assert.Null(EconomyEngine.Project(s, true, _ => true));
        Assert.Same(s, EconomyEngine.FollowClock(s)); Try(s, Purchase(1), "economy_not_enabled");
        var on = Try(s, new(EconomyAction.Enable, "semente")); Assert.Equal(7, on.Economy!.Configuration.Countries.Length); Assert.Equal(EconomyMode.Manual, on.Economy.Mode);
        Try(on, new(EconomyAction.Enable, "outra"), "economy_already_enabled");
        Assert.Equal(JsonSerializer.Serialize(on), JsonSerializer.Serialize(JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(on))));
    }

    [Fact]
    public void ThePriceTakesTheRarityOutOfTheCatalogBeforeApplyingIt()
    {
        var quote = EconomyEngine.Price(Campaign(), Purchase(0)).Value!;
        Assert.Equal((1000m, 50m, 468_000L), (quote.Base, quote.Rarity, quote.Total)); // O exemplo aprovado: 1.000 × 50 × 2,6 × 1,2 × 2 × 1 × 1,5.
    }

    [Fact]
    public void BuyingMovesMoneyItemAndShelfTogether()
    {
        var s = Rich(Campaign()); var bought = Try(s, Purchase(468_000, 68_000));
        Assert.Equal(new EconomyWallet(Buyer, 32_000, 500_000), Wallet(bought, Buyer)); Assert.Equal(2, Market(bought).Stock.Amount);
        var item = Assert.Single(bought.Assets!.Items!); Assert.Equal((Buyer, "sword", 1600m), (item.OwnerCharacterId, item.ModelId, item.Integrity));
        var paid = bought.Economy!.Transactions![^1]; Assert.Equal((EconomyTransactionKind.Purchase, -68_000L, -400_000L, item.Id, 468_000L), (paid.Kind, paid.Physical, paid.Digital, paid.ItemId, paid.Quote!.Total));
        // Mudar o preço depois não reescreve o que já foi pago.
        var later = Try(bought, new(EconomyAction.SaveMarket, Market: Market(bought) with { Scarcity = 4 })); Assert.Equal(468_000, later.Economy!.Transactions![^1].Quote!.Total);
        Try(later, Purchase(468_000), "economy_quote_changed");
    }

    [Fact]
    public void EveryRefusalLeavesMoneyShelfAndBagAlone()
    {
        var s = Rich(Campaign()); Try(Campaign(), Purchase(468_000), "economy_funds_short");
        Try(s, Purchase(468_000) with { Digital = 1 }, "economy_payment_mismatch"); Try(s, Purchase(468_000) with { ExpectedTotal = null }, "economy_quote_changed");
        Try(s, new(EconomyAction.Buy, CharacterId: Buyer, MarketId: "loja", Quantity: 2, ExpectedTotal: 936_000, Digital: 836_000, Physical: 100_000), "equipment_requires_individual_copy");
        CampaignState With(EconomyMarket m) => Try(s, new(EconomyAction.SaveMarket, Market: m));
        Try(With(Shelf(stock: 0)), Purchase(468_000), "economy_out_of_stock");
        Try(With(Shelf() with { Stock = EconomyValue.Unset }), Purchase(468_000), "economy_market_incomplete");
        Try(With(Shelf() with { Compliance = EconomyValue.Unset }), Purchase(468_000), "economy_missing_compliance");
        Try(With(Shelf() with { Legality = TradeLegality.Prohibited }), Purchase(468_000), "economy_trade_forbidden");
        Try(With(Shelf() with { Legality = TradeLegality.Excluded, Clandestine = true }), Purchase(468_000), "economy_trade_forbidden");
        Assert.Single(Try(With(Shelf() with { Legality = TradeLegality.Prohibited, Clandestine = true }), Purchase(468_000)).Assets!.Items!);
    }

    [Fact]
    public void UnknownPricelessAndNegotiatedAreThreeDifferentAnswers()
    {
        var s = Rich(Campaign());
        s = Try(s, new(EconomyAction.SaveProduct, Product: new("raro", "odd", V))); s = Try(s, new(EconomyAction.SaveMarket, Market: Shelf("b", "raro")));
        var ask = new EconomyChange(EconomyAction.Buy, CharacterId: Buyer, MarketId: "b", ExpectedTotal: 0); Try(s, ask, "economy_missing_base");
        Try(Try(s, new(EconomyAction.SaveProduct, Product: new("raro", "odd", V, Valuation: ValuationState.Priceless))), ask, "economy_priceless");
        var deal = Try(s, new(EconomyAction.SaveProduct, Product: new("raro", "odd", V, Valuation: ValuationState.Negotiated, NegotiatedPrice: 700)));
        Assert.True(EconomyEngine.Price(deal, ask).Value is { Total: 700, Negotiated: true });
        Try(s, new(EconomyAction.SaveProduct, Product: new("raro", "odd", V, Valuation: ValuationState.Negotiated)), "economy_product_invalid");
    }

    [Fact]
    public void RepairAndResaleUseThePriceOfANewOneAndTheRealCondition()
    {
        var s = Rich(Campaign()); s = Try(s, new(EconomyAction.SaveMarket, Market: Shelf() with { Logistics = Of(1), Scarcity = 1 }));
        s = Try(s, new(EconomyAction.SaveCorporation, Corporation: new("marca", "Marca", new("marca", 1, 1, 1, 0, 0))));
        s = Try(s, new(EconomyAction.SaveCountry, Country: s.Economy!.Configuration.Countries[1] with { InitialPriceLevel = Of(1) }));
        s = Try(s, Purchase(50_000)); var id = s.Assets!.Items![0].Id;
        CampaignState Worn(decimal integrity) => s with { Assets = s.Assets! with { Items = [s.Assets.Items![0] with { Integrity = integrity }] } };
        // Os dois exemplos do documento: reparar metade com artesão custa 5.000, revender a 60% para loja paga 15.000.
        var half = Worn(800); var repair = new EconomyChange(EconomyAction.Repair, CharacterId: Buyer, ItemId: id, MarketId: "loja", Restored: 800, Service: RepairService.Artisan, ExpectedTotal: 5000, Digital: 5000);
        var repaired = Try(half, repair); Assert.Equal(1600, repaired.Assets!.Items![0].Integrity); Assert.Equal(Wallet(half, Buyer).Digital - 5000, Wallet(repaired, Buyer).Digital);
        Try(half, repair with { Restored = 801 }, "economy_repair_invalid"); Try(Worn(0), repair, "economy_item_destroyed");
        var sale = new EconomyChange(EconomyAction.Sell, CharacterId: Buyer, ItemId: id, MarketId: "loja", Buyer: ResaleBuyer.Store, ExpectedTotal: 15000, Physical: 15000);
        var sold = Try(Worn(960), sale); Assert.Equal(115_000, Wallet(sold, Buyer).Physical); Assert.Equal((0, "vendido"), (sold.Assets!.Items![0].Quantity, sold.Assets.Items[0].Position));
        Assert.Equal(Market(half).Stock, Market(sold).Stock); Try(sold, sale, "item_unavailable"); Try(Worn(960), sale with { CharacterId = Other }, "item_unavailable");
        var lent = Try(Worn(960), new(EconomyAction.SaveLoan, Loan: new(id, "Guarda"))); Try(lent, sale, "economy_item_borrowed");
        var person = EconomyEngine.Project(lent, true, _ => true)!.People.Single(p => p.CharacterId == Buyer); Assert.Empty(person.Property); Assert.Equal("de Guarda", Assert.Single(person.Borrowed).Status);
    }

    [Fact]
    public void MoneyIsNeverCreatedByMovingItAndDebtIsAlwaysOnTheBooks()
    {
        var s = Rich(Campaign()); long Total(CampaignState n) => n.Economy!.Wallets!.Sum(w => w.Physical + w.Digital);
        var moved = Try(s, new(EconomyAction.Transfer, CharacterId: Buyer, CounterpartId: Other, Physical: 10, Digital: 20)); Assert.Equal(Total(s), Total(moved)); Assert.Equal(new EconomyWallet(Other, 10, 20), Wallet(moved, Other));
        Assert.Equal(Total(s), Total(Try(s, new(EconomyAction.Convert, CharacterId: Buyer, Physical: -50, Digital: 50))));
        Try(s, new(EconomyAction.Convert, CharacterId: Buyer, Physical: -50, Digital: 60), "economy_amount_invalid"); Try(s, new(EconomyAction.Transfer, CharacterId: Buyer, CounterpartId: Other, Physical: -10), "economy_amount_invalid");
        Try(s, new(EconomyAction.Transfer, CharacterId: Other, CounterpartId: Buyer, Physical: 1), "economy_funds_short"); Try(s, new(EconomyAction.Transfer, CharacterId: Buyer, CounterpartId: Buyer, Physical: 1), "economy_character_unknown");
        var owing = Try(s, new(EconomyAction.Borrow, CharacterId: Other, Physical: 60, Debt: new("d", Other, "Banco", 100, 100))); Assert.Equal(60, Wallet(owing, Other).Physical);
        Try(s, new(EconomyAction.Borrow, CharacterId: Other, Physical: 101, Debt: new("d", Other, "Banco", 100, 100)), "economy_amount_invalid");
        var paid = Try(owing, new(EconomyAction.PayDebt, "d", CharacterId: Other, Physical: 60)); Assert.Equal(40, Assert.Single(paid.Economy!.Debts!).Balance);
        Try(owing, new(EconomyAction.PayDebt, "d", CharacterId: Other, Physical: 101), "economy_debt_invalid"); Try(owing, new(EconomyAction.PayDebt, "d", CharacterId: Buyer, Physical: 1), "economy_debt_invalid");
        Assert.Equal([1L, 2, 3], moved.Economy!.Transactions!.Select(t => t.Sequence)); Try(s, new(EconomyAction.AdjustWallet, CharacterId: Buyer, Digital: long.MaxValue), "economy_overflow");
    }

    // Uma cadeia completa: fábrica, duas rotas (uma demora), procura, cesta e marca.
    private static CampaignState World()
    {
        var s = Campaign(); EconomyMarket Full(string id, decimal stock) => Shelf(id, stock: stock) with { Scarcity = 1, IdealCoverageMonths = 6, ReferencePrice = 234_000, Elasticity = 1, Demand = People(100) };
        s = Try(s, new(EconomyAction.SaveMarket, Market: Full("loja", 600))); s = Try(s, new(EconomyAction.SaveMarket, Market: Full("longe", 100)));
        s = Try(s, new(EconomyAction.SaveFactory, Factory: new("fab", "Fábrica", "espada", new("fab", true, 200, 400))));
        s = Try(s, new(EconomyAction.SaveRoute, Route: new("r1", "fab", "loja", 50))); s = Try(s, new(EconomyAction.SaveRoute, Route: new("r2", "fab", "longe", 40, DelayDays: 45)));
        s = Try(s, new(EconomyAction.SaveIndex, Index: new("pais-1", [new("tudo", 100, 100)], 1, 1, 1, 1)));
        return Try(s, new(EconomyAction.SetMode, Mode: EconomyMode.SemiAutomatic));
    }
    private static CampaignState Run(CampaignState s, long day) => Try(At(s, day), new(EconomyAction.Advance));

    [Fact]
    public void ManyMonthsAtOnceEqualDayByDayAndTheAutomaticClock()
    {
        var once = Run(World(), 400); var daily = World(); for (var day = 1; day <= 400; day++) daily = Run(daily, day);
        Assert.Equal(JsonSerializer.Serialize(once), JsonSerializer.Serialize(daily));
        var auto = Try(World(), new(EconomyAction.SetMode, Mode: EconomyMode.Automatic)); foreach (var day in new[] { 3, 29, 30, 31, 200, 400 }) auto = EconomyEngine.FollowClock(At(auto, day));
        Assert.Equal(JsonSerializer.Serialize(once.Economy! with { Mode = 0 }), JsonSerializer.Serialize(auto.Economy! with { Mode = 0 }));
        Assert.Same(auto, EconomyEngine.FollowClock(auto)); Try(once, new(EconomyAction.Advance), "economy_nothing_to_process"); Try(once, new(EconomyAction.Advance, Days: 1), "economy_nothing_to_process");
    }

    [Fact]
    public void GoodsAreConservedFromTheFactoryToTheShelf()
    {
        var s = World(); long made = 0, sold = 0; var before = 700m;
        for (var day = 30; day <= 720; day += 30)
        {
            s = Run(s, day); var e = s.Economy!;
            made += e.Periods!.Where(p => p.Day == day && p.Subject == "fab").Sum(p => long.Parse(p.Detail.Split(' ')[1])); sold += e.Markets!.Sum(m => m.LastSales);
            Assert.Equal(before + made - sold, e.Markets!.Sum(m => m.Stock.Amount!.Value) + e.Factories!.Sum(f => f.Reserve) + (e.Shipments ?? []).Sum(x => x.Units));
        }
        Assert.True(made > 0 && sold > 0); Assert.True(s.Economy!.Factories![0].Reserve > 0); // Os 10% sem rota ficam na fábrica.
    }

    [Fact]
    public void ManualModeRecordsTheDaysWithoutSimulatingThem()
    {
        var manual = Try(World(), new(EconomyAction.SetMode, Mode: EconomyMode.Manual)); var after = Run(manual, 90);
        Assert.Equal(90, after.Economy!.ProcessedDay); Assert.Equal(JsonSerializer.Serialize(manual.Economy! with { ProcessedDay = 90 }), JsonSerializer.Serialize(after.Economy));
        // Ligar o automático depois não refaz o passado.
        var on = Try(At(manual, 90), new(EconomyAction.SetMode, Mode: EconomyMode.Automatic)); Assert.Equal(90, on.Economy!.ProcessedDay); Assert.Equal(600, Market(EconomyEngine.FollowClock(on)).Stock.Amount);
    }

    [Fact]
    public void AnIncompleteMarketIsNeverFilledIn()
    {
        var s = World(); s = Try(s, new(EconomyAction.SaveMarket, Market: Market(s, "longe") with { Demand = People(100) with { Population = EconomyValue.Unset } }));
        var after = Run(s, 60); Assert.Null(Market(after, "longe").LastPrice); Assert.Null(Market(after, "longe").LastDemand); Assert.NotNull(Market(after).LastPrice);
        // Mercado de organizações funciona sem população.
        var guild = Try(s, new(EconomyAction.SaveMarket, Market: Market(s, "longe") with { Demand = new(EconomyValue.NotApplicable, EconomyValue.Unset, EconomyValue.Unset, EconomyValue.Unset, EconomyValue.Unset, Of(30)) }));
        Assert.Equal(30, Market(Run(guild, 30), "longe").LastDemand);
    }

    [Fact]
    public void InflationCountsOnceAndAnEventGivesTheCostBack()
    {
        var s = Try(World(), new(EconomyAction.SaveIndex, Index: new("pais-1", [new("tudo", 100, 103)], 1, 1, 1, 1))); CountryIndex Index(CampaignState n) => Assert.Single(n.Economy!.Indexes!);
        var first = Run(s, 30); Assert.Equal((1.236m, 3m), (Index(first).PriceLevel, Index(first).InflationPercent)); var second = Run(first, 60); Assert.Equal((1.236m, 0m), (Index(second).PriceLevel, Index(second).InflationPercent));
        var shock = Try(second, new(EconomyAction.SaveEvent, Event: new("seca", "Seca", "Fixture", EconomyEventKind.BasketCost, "pais-1", 61, 100, 2, "tudo")));
        Assert.Equal(2.472m, Index(Run(shock, 90)).PriceLevel); Assert.Equal(1.236m, Index(Run(shock, 120)).PriceLevel);
        Try(second, new(EconomyAction.SaveEvent, Event: new("ontem", "Atrasado", "Fixture", EconomyEventKind.BasketCost, "pais-1", 60, null, 2, "tudo")), "economy_event_invalid");
        // Trocar os pesos da cesta não vira inflação.
        var country = second.Economy!.Configuration.Countries[1]; var costs = Try(second, new(EconomyAction.SaveIndex, Index: Index(second) with { Costs = [new("tudo", 100, 103), new("luz", 100, 200)] }));
        Assert.Equal(1.236m, decimal.Round(Index(Run(Try(costs, new(EconomyAction.SaveCountry, Country: country with { Basket = [new("tudo", 50), new("luz", 50)] })), 90)).PriceLevel, 12));
    }

    [Fact]
    public void EventsTouchOnlyWhatTheyName()
    {
        var calm = Run(World(), 30); CampaignState With(EconomyEvent e) => Run(Try(World(), new(EconomyAction.SaveEvent, Event: e)), 30);
        var war = With(new("guerra", "Guerra", "Fixture", EconomyEventKind.Demand, "loja", 1, 60, 2)); Assert.Equal(200, Market(war).LastDemand); Assert.Equal(100, Market(war, "longe").LastDemand);
        var embargo = With(new("embargo", "Embargo", "Fixture", EconomyEventKind.RouteClosed, "r1", 1, null)); Assert.Equal(500, Market(embargo).Stock.Amount); Assert.True(embargo.Economy!.Factories![0].Reserve > calm.Economy!.Factories![0].Reserve);
        var fire = With(new("fogo", "Fogo", "Fixture", EconomyEventKind.Production, "fab", 1, 40, 0)); Assert.Equal(0, fire.Economy!.Factories![0].Reserve);
        Assert.True(fire.Economy.Factories[0].Line.MonthlyRate > 0); Assert.True(Market(Run(fire, 60)).Stock.Amount > Market(fire).Stock.Amount - 101); // A linha volta do ritmo em que parou.
        var scandal = With(new("escandalo", "Escândalo", "Fixture", EconomyEventKind.CorporationRange, "marca", 5, null, Minimum: .5m, Maximum: .75m)); Assert.InRange(scandal.Economy!.Corporations![0].Index.Current, .5m, .75m);
        var toll = With(new("pedagio", "Pedágio", "Fixture", EconomyEventKind.Logistics, "loja", 1, 40, 2)); Assert.Equal(2m, decimal.Round((decimal)Market(toll).LastPrice!.Value / Market(calm).LastPrice!.Value, 3));
        var ended = Try(war, new(EconomyAction.EndEvent, "guerra")); Assert.Equal(31, ended.Economy!.Events![0].EndDay); Assert.InRange(Market(Run(ended, 60)).LastDemand!.Value, 1, 199);
    }

    [Fact]
    public void AnotherCorporationDoesNotChangeTheLuckOfThisOneAndUnusedRecordsCanLeave()
    {
        var s = World(); var more = Try(s, new(EconomyAction.SaveCorporation, Corporation: new("a-nova", "Nova", new("a-nova", 1, 2, 1.5m, .2m, 0))));
        Assert.Equal(Run(s, 100).Economy!.Corporations![0], Run(more, 100).Economy!.Corporations!.Single(c => c.Id == "marca"));
        Assert.Single(Try(more, new(EconomyAction.Remove, "a-nova")).Economy!.Corporations!); Try(more, new(EconomyAction.Remove, "marca"), "economy_reference_in_use"); Try(more, new(EconomyAction.Remove, "loja"), "economy_reference_in_use");
        Try(s, new(EconomyAction.SaveRoute, Route: new("r3", "fab", "longe", 5)), "economy_route_invalid"); Try(s, new(EconomyAction.SaveRoute, Route: new("r1", "fab", "loja", 61)), "economy_route_invalid");
    }

    [Fact]
    public void AnImpossibleCalculationStopsTheEconomyAndNotTheClock()
    {
        var s = Try(World(), new(EconomyAction.SetMode, Mode: EconomyMode.Automatic)); s = s with { Economy = s.Economy! with { Corporations = [s.Economy.Corporations![0] with { Index = s.Economy.Corporations[0].Index with { Maximum = 1 } }] } };
        var stuck = EconomyEngine.FollowClock(At(s, 60)); Assert.Equal("economy_corporation_invalid", stuck.Economy!.PausedReason); Assert.Equal((0L, 60L), (stuck.Economy.ProcessedDay, EconomyEngine.Today(stuck)));
        Assert.Same(stuck, EconomyEngine.FollowClock(stuck));
    }

    [Fact]
    public void ThePlayerSeesTheirMoneyAndOpenShelvesAndNothingElse()
    {
        var s = Rich(Campaign()); Assert.Empty(EconomyEngine.Project(s, false, id => id == Buyer)!.Offers);
        s = Try(s, new(EconomyAction.SaveMarket, Market: Shelf() with { OpenToPlayers = true })); s = Try(s, new(EconomyAction.SaveMarket, Market: Shelf("secreta"))); s = Try(s, new(EconomyAction.AdjustWallet, CharacterId: Other, Digital: 777_123));
        var seen = EconomyEngine.Project(s, false, id => id == Buyer)!; Assert.Null(seen.Full); Assert.Equal(Buyer, Assert.Single(seen.People).CharacterId);
        var offer = Assert.Single(seen.Offers); Assert.Equal((468_000L, MarketAvailability.LowStock), (offer.Price, offer.Availability)); Assert.DoesNotContain("777123", JsonSerializer.Serialize(seen));
        var master = EconomyEngine.Project(s, true, _ => true)!; Assert.Equal(2, master.Offers.Length); Assert.DoesNotContain("semente", JsonSerializer.Serialize(master));
    }

    // A resposta ao pedido do jogador só pode depender da faixa: com 1 ou 9 unidades é a mesma, com 10 ou 500 também.
    [Fact]
    public void ThePlayerCannotCountTheShelfByAsking()
    {
        string? Ask(decimal stock, int quantity) => EconomyEngine.PlayerOrder(Try(Rich(Campaign()), new(EconomyAction.SaveMarket, Market: Shelf(stock: stock) with { OpenToPlayers = true })), new(EconomyAction.Buy, CharacterId: Buyer, MarketId: "loja", Quantity: quantity)).Error;
        foreach (var quantity in new[] { 1, 2, 9, 10, 11, 50 })
        {
            Assert.Equal(quantity == 1 ? null : "economy_order_needs_master", Assert.Single(new[] { 1, 2, 5, 9 }.Select(stock => Ask(stock, quantity)).Distinct()));
            Assert.Equal(quantity <= 10 ? null : "economy_order_needs_master", Assert.Single(new[] { 10, 11, 49, 500 }.Select(stock => Ask(stock, quantity)).Distinct()));
            Assert.Equal("economy_out_of_stock", Ask(0, quantity));
        }
    }
}
