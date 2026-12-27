using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

// O que só aparece com banco e várias pessoas: última unidade, repetição, permissão e falha no meio da gravação.
[Collection("PostgreSQL")]
public sealed class EconomyTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }

    [PostgresFact]
    public async Task TheLastUnitGoesToOneBuyerAndNothingIsHalfDone()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!); await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        async Task<UserIdentity> Person(string name) => await accounts.Provision($"eco-{name}-{Guid.NewGuid():N}@dualidade.test", name, "fixture_password_only_42!");
        var gm = await Person("mestre"); var players = new[] { await Person("um"), await Person("dois") };
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System); var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Economia", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<Result<CampaignAck>> Send(CampaignCommand c) => await service.Execute(campaign, gm, c with { CommandId = Guid.NewGuid(), ExpectedRevision = (await Read()).Revision });
        async Task<CampaignAck> Do(CampaignCommand c) { var r = await Send(c); Assert.True(r.IsSuccess, r.Error); return r.Value!; }
        async Task Eco(EconomyChange c) => await Do(new(default, 0, CampaignAction.Economy, EconomyChange: c with { Reason = "Fixture" }));
        var people = new List<Guid>();
        foreach (var player in players)
        {
            var invite = await Do(new(default, 0, CampaignAction.CreateInvite, Email: player.Email)); Assert.True((await service.Execute(campaign, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.ProtectedInviteCode))).IsSuccess);
            var id = (await Do(new(default, 0, CampaignAction.CreateCharacter, Name: player.DisplayName))).CreatedId!.Value; people.Add(id); await Do(new(default, 0, CampaignAction.AssignCharacter, TargetId: id, UserId: player.Id));
        }
        await Do(new(default, 0, CampaignAction.Assets, AssetChange: new(AssetAction.ImportCatalog, Catalog: new(Items: [EconomyCampaignTests.Sword]), Reason: "Fixture")));
        await Eco(new(EconomyAction.Enable, "semente"));
        await Eco(new(EconomyAction.SaveCountry, Country: (await Read()).Economy!.Configuration.Countries[1] with { InitialPriceLevel = EconomyValue.Of(1.2m) }));
        await Eco(new(EconomyAction.SaveProduct, Product: new("espada", "sword", "1"))); await Eco(new(EconomyAction.SaveMarket, Market: EconomyCampaignTests.Shelf(stock: 1)));
        foreach (var id in people) await Eco(new(EconomyAction.AdjustWallet, CharacterId: id, Digital: 200_000));

        async Task<CampaignCommand> Buy(int who, long total = 180_000) => new(Guid.NewGuid(), (await Read()).Characters.Single(c => c.Id == people[who]).Revision, CampaignAction.Economy, TargetId: people[who],
            EconomyChange: new(EconomyAction.Buy, CharacterId: people[who], MarketId: "loja", ExpectedTotal: total, Digital: total, Reason: "Compra"));
        // Mercado fechado ao jogador não existe para ele; aberto, a cotação chega sem a composição.
        Assert.Equal("economy_market_unknown", (await service.Execute(campaign, players[0], await Buy(0))).Error); await Eco(new(EconomyAction.SaveMarket, Market: EconomyCampaignTests.Shelf(stock: 1) with { OpenToPlayers = true }));
        var quote = await service.QuoteEconomy(campaign, players[0], await Buy(0)); Assert.Equal((180_000L, 0m, 0m), (quote.Value!.Total, quote.Value.Scarcity, quote.Value.Corporation));
        Assert.Equal("forbidden", (await service.QuoteEconomy(campaign, players[0], await Buy(1))).Error); Assert.Equal("forbidden", (await service.Execute(campaign, players[0], await Buy(1))).Error);
        Assert.Equal("forbidden", (await service.Execute(campaign, players[0], (await Buy(0)) with { EconomyChange = new(EconomyAction.AdjustWallet, CharacterId: people[0], Digital: 1, Reason: "Trapaça") })).Error);
        Assert.Equal("forbidden", (await service.PreviewEconomy(campaign, players[0], await Buy(0))).Error); Assert.Equal("economy_quote_changed", (await service.Execute(campaign, players[0], await Buy(0, 1))).Error);

        // Pedir quantidades ao acaso não conta a prateleira: a recusa vem da faixa que ele já vê, com ou sem unidades de sobra.
        foreach (var many in new[] { 2, 3, 50 })
        { var ask = await Buy(0, 180_000 * many); Assert.Equal("economy_order_needs_master", (await service.Execute(campaign, players[0], ask with { EconomyChange = ask.EconomyChange! with { Quantity = many } })).Error); }

        // Gravação que falha no fim não deixa saldo, prateleira nem item pela metade.
        var stable = JsonSerializer.Serialize(await Read()); var first = await Buy(0);
        await using (var fail = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_economy_reject CHECK(false) NOT VALID")) await fail.ExecuteNonQueryAsync();
        try { await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, players[0], first)); }
        finally { await using var restore = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_economy_reject"); await restore.ExecuteNonQueryAsync(); }
        Assert.Equal(stable, JsonSerializer.Serialize(await Read()));

        var second = await Buy(1);
        var race = await Task.WhenAll(Enumerable.Range(0, 12).Select(i => service.Execute(campaign, players[i % 2], i % 2 == 0 ? first : second)));
        var winner = race[0].IsSuccess ? 0 : 1; Assert.All(race.Where((_, i) => i % 2 == winner), r => Assert.True(r.IsSuccess, r.Error)); Assert.All(race.Where((_, i) => i % 2 != winner), r => Assert.Equal("economy_out_of_stock", r.Error));
        var s = await Read(); Assert.Equal(people[winner], Assert.Single(s.Assets!.Items!).OwnerCharacterId); Assert.Equal(0, s.Economy!.Markets![0].Stock.Amount);
        Assert.Equal([20_000L, 200_000L], s.Economy.Wallets!.Select(w => w.Digital).Order()); Assert.Single(s.Economy.Transactions!, t => t.Kind == EconomyTransactionKind.Purchase);

        // O relógio da mesa leva a economia automática junto, e o que o outro jogador tem não aparece.
        await Eco(new(EconomyAction.SetMode, Mode: EconomyMode.Automatic)); await Do(new(default, 0, CampaignAction.Resources, ResourceChange: new(ResourceAction.AdvanceTime, Seconds: 8 * 86400, Reason: "Uma semana")));
        s = await Read(); Assert.Equal(EconomyEngine.Today(s), s.Economy!.ProcessedDay); Assert.Equal(8, s.Economy.ProcessedDay);
        var view = AccessPolicy.Project(s, players[0].Id)!.Economy!; Assert.Null(view.Full); Assert.Equal(people[0], Assert.Single(view.People).CharacterId);
        Assert.Contains(s.Audit, a => a is { Action: "Economy", Detail: "Buy" } && a.TargetId == people[winner]);
    }
}
