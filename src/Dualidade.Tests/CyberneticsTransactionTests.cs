using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class CyberneticsTransactionTests
{
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }

    [PostgresFact]
    public async Task Cirurgia_e_do_mestre_e_quem_joga_so_usa_o_que_tem()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!); await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        async Task<UserIdentity> Person(string name) => await accounts.Provision($"cyber-{name}-{Guid.NewGuid():N}@dualidade.test", name, "fixture_password_only_42!");
        var gm = await Person("mestre"); var players = new[] { await Person("um"), await Person("dois") };
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System); var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Ciber", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<Result<CampaignAck>> Send(CampaignCommand c) => await service.Execute(campaign, gm, c with { CommandId = Guid.NewGuid(), ExpectedRevision = (await Read()).Revision });
        async Task<CampaignAck> Do(CampaignCommand c) { var r = await Send(c); Assert.True(r.IsSuccess, r.Error); return r.Value!; }
        var stable = JsonSerializer.Serialize(await Read()); Assert.DoesNotContain("Cybernetics", stable, StringComparison.OrdinalIgnoreCase);
        var people = new List<Guid>();
        foreach (var player in players)
        {
            var invite = await Do(new(default, 0, CampaignAction.CreateInvite, Email: player.Email)); Assert.True((await service.Execute(campaign, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.ProtectedInviteCode))).IsSuccess);
            var id = (await Do(new(default, 0, CampaignAction.CreateCharacter, Name: player.DisplayName))).CreatedId!.Value; people.Add(id); await Do(new(default, 0, CampaignAction.AssignCharacter, TargetId: id, UserId: player.Id)); await Do(new(default, 0, CampaignAction.ChangeSheet, TargetId: id, SheetChange: new(SheetAction.Initialize)));
        }
        CampaignCommand Cy(CyberChange c, Guid? target = null) => new(default, 0, CampaignAction.Cybernetics, TargetId: target ?? c.CharacterId, CyberChange: c);
        var catalog = new CyberCatalog([new("so", "1", "SO de teste", CyberKind.OperatingSystem, "fixture", [0], 100, 10, [], true, CyberArchitecture.Neutral, 100),
            new("kit", "1", "Kit de teste", CyberKind.Implant, "fixture", [0], 10, 10, [new(CyberPropertyKind.HealFraction, .1m, CyberPhase.Active)], true, Activation: new(CyberCost.Main, 30))], [new("falha", "1", "Falha oculta", "fixture", [new(CyberPropertyKind.SystemCost, .25m)])]);
        await Do(Cy(new(CyberAction.Import, "Fixture", Catalog: catalog)));
        foreach (var id in people) await Do(Cy(new(CyberAction.InstallSystem, "Fixture", id, ModelId: "so", ModelVersion: "1")));
        await Do(Cy(new(CyberAction.InstallImplant, "Fixture", people[0], ModelId: "kit", ModelVersion: "1")));
        var body = (await Read()).Cybernetics!.Bodies!.Single(b => b.CharacterId == people[0]); await Do(Cy(new(CyberAction.AddDefect, "Fixture", people[0], UnitId: body.System.Id, DefectId: "falha")));
        var kit = body.Implants!.Single().Id;

        async Task<Result<CampaignAck>> As(int who, CyberChange c) { var s = await Read(); return await service.Execute(campaign, players[who], Cy(c) with { CommandId = Guid.NewGuid(), ExpectedRevision = s.Characters.Single(x => x.Id == c.CharacterId).Revision }); }
        foreach (var forbidden in new CyberChange[] { new(CyberAction.InstallSystem, "x", people[0], ModelId: "so", ModelVersion: "1"), new(CyberAction.SetCharge, "x", people[0], Amount: 999), new(CyberAction.RemoveImplant, "x", people[0], UnitId: kit), new(CyberAction.Use, "x", people[0], UnitId: kit, Amount: 999) })
            Assert.Equal("forbidden", (await As(0, forbidden)).Error);
        Assert.Equal("forbidden", (await As(1, new(CyberAction.Use, "x", people[0], UnitId: kit))).Error);
        var used = await As(0, new(CyberAction.Use, "Curativo", people[0], UnitId: kit)); Assert.True(used.IsSuccess, used.Error); Assert.Equal(62.5m, (await Read()).Cybernetics!.Bodies!.Single(b => b.CharacterId == people[0]).Charge);

        // O jogador vê o próprio corpo, sem o defeito que ninguém revelou e sem o catálogo da mesa.
        var view = AccessPolicy.Project(await Read(), players[0].Id)!; Assert.Equal(people[0], Assert.Single(view.Cybernetics!.Bodies).CharacterId); Assert.Null(view.Cybernetics.Catalog); Assert.DoesNotContain("falha", JsonSerializer.Serialize(view), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(people[0].ToString(), JsonSerializer.Serialize(AccessPolicy.Project(await Read(), players[1].Id)!.Cybernetics)); Assert.Equal(2, AccessPolicy.Project(await Read(), gm.Id)!.Cybernetics!.Bodies.Length);
        // A carga volta com o relógio da mesa.
        await Do(new(default, 0, CampaignAction.Resources, ResourceChange: new(ResourceAction.AdvanceTime, Seconds: 120, Reason: "Pausa"))); Assert.Equal(82.5m, (await Read()).Cybernetics!.Bodies!.Single(b => b.CharacterId == people[0]).Charge);
    }
}
