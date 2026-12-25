using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Npgsql;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class CampaignRetentionTests
{
    private static CombatEvent[] Events(int count, Func<int, (string Kind, Guid Actor)> at) =>
        Enumerable.Range(1, count).Select(i => new CombatEvent(i, Guid.NewGuid(), 0, at(i).Kind, at(i).Actor)).ToArray();
    private static CampaignState With(CampaignState s, Func<Encounter, Encounter> change) => s with { Encounters = [change(Encounter(s))] };

    [Fact]
    public void TrimKeepsCurrentTurnAndOneTurnEndPerActorAndArchivesExactlyTheRest()
    {
        var s = With(Setup(), e => e with
        {
            Events = Events(1000, i => i switch { 3 or 900 => ("turn_ended", A), 5 or 7 => ("turn_ended", B), 700 => ("turn_started", B), _ => ("attack", A) })
        });
        var (next, archived) = CampaignRetention.Trim(s, null); var live = Encounter(next).Events!;
        Assert.Equal([7, .. Enumerable.Range(700, 301).Select(i => (long)i)], live.Select(e => e.Sequence).ToArray()); // turno longo não é cortado ao meio
        Assert.Equal(Enumerable.Range(1, 1000).Select(i => (long)i), live.Concat(archived.Select(a => a.Event)).Select(e => e.Sequence).Order());
        Assert.Equal(CombatMovement.Maximum(s, Encounter(s), B), CombatMovement.Maximum(next, Encounter(next), B));
        var again = CampaignRetention.Trim(next, null); Assert.Empty(again.Archived); Assert.Equal(live, Encounter(again.State).Events!);
        var ended = CampaignRetention.Trim(With(s, e => e with { Ended = true }), null);
        Assert.Equal(CampaignRetention.EndedCombatEvents, Encounter(ended.State).Events!.Length); Assert.Equal(960, ended.Archived.Length);
    }
    [Fact]
    public void AuditStaysFromTheOldestCheckpointAndUnknownSchemaIsRefused()
    {
        AuditEntry Entry(long sequence, string action) => new(Guid.NewGuid(), sequence, A, action, null, DateTimeOffset.UnixEpoch);
        var s = Setup() with { Revision = 500, Audit = [Entry(1, "ImportTalents"), .. Enumerable.Range(2, 499).Select(i => Entry(i, "Combat"))] };
        var kept = CampaignRetention.Trim(s, 300).State.Audit.Select(a => a.Sequence).ToArray();
        Assert.Equal([1, .. Enumerable.Range(301, 200).Select(i => (long)i)], kept);
        Assert.Equal(CampaignRetention.RecentAudit + 1, CampaignRetention.Trim(s, null).State.Audit.Count);
        var legacy = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(s))!; Assert.Null(legacy.SchemaVersion);
        Assert.Same(legacy, CampaignRetention.RequireKnownSchema(legacy));
        Assert.Equal("campaign_schema_unsupported", Assert.Throws<InvalidOperationException>(() => CampaignRetention.RequireKnownSchema(legacy with { SchemaVersion = CampaignRetention.SchemaVersion + 1 })).Message);
    }
}
public sealed partial class StabilityTests
{
    [PostgresFact]
    public async Task LongFightStaysBoundedWhileHistoryCorrectionAndSecrecySurvive()
    {
        await using var f = await Mesa.Create(); var player = await f.Player(); var outsider = await f.Accounts.Provision($"st-o-{Guid.NewGuid():N}@dualidade.test", "Fora", Password);
        Guid[] ids = [await f.Character("Um"), await f.Character("Dois"), await f.Character("Oculto")];
        await f.Master(Command(CampaignAction.AssignCharacter, ids[0]) with { UserId = player.Id });
        Task<CampaignAck> Combat(CombatChange change) => f.Master(Command(CampaignAction.Combat) with { CombatChange = change with { Reason = "F" } });
        await Combat(new(CombatAction.Create, Name: "Luta longa", Profiles: ids.Select((id, i) => Profile(id, Attack(damage: 0.01m), defense: 100, x: i * .1m)).ToArray()));
        await Combat(new(CombatAction.Start));
        for (var n = 0; n < 330; n++)
        {
            var e = (await f.Read()).Encounters!.Single(); var actor = e.Turn!.CharacterId;
            await Combat(e.Pending is not null ? new(CombatAction.React, ActorId: e.Pending.Plan.TargetId)
                : e.Turn.MainAvailable ? new(CombatAction.Attack, ActorId: actor, TargetId: ids.First(i => i != actor), AttackId: "hit") : new(CombatAction.EndTurn, ActorId: actor));
        }
        var state = await f.Read(); var encounter = state.Encounters!.Single();
        Assert.InRange(encounter.Events!.Length, 1, CampaignRetention.LiveCombatEvents + ids.Length);
        Assert.True(state.Audit.Count < 120); Assert.Equal(CampaignRetention.SchemaVersion, state.SchemaVersion);

        var history = new List<CombatEventView>();
        for (var page = 0; ; page++)
        {
            var part = (await f.Store.CombatHistory(f.Id, f.Gm.Id, encounter.Id, page, default))!; history.AddRange(part.Events);
            if (!part.More) break;
        }
        Assert.Equal(Enumerable.Range(1, (int)encounter.Events![^1].Sequence).Select(i => (long)i), history.Select(e => e.Sequence).Concat(encounter.Events.Select(e => e.Sequence)).Order());
        var seen = (await f.Store.CombatHistory(f.Id, player.Id, encounter.Id, 0, default))!;
        Assert.NotEmpty(seen.Events); Assert.All(seen.Events, e => Assert.True(e.ActorId == ids[0] || e.TargetId == ids[0]));
        Assert.DoesNotContain(ids[2].ToString(), JsonSerializer.Serialize(seen));
        Assert.Null(await f.Store.CombatHistory(f.Id, outsider.Id, encounter.Id, 0, default));

        var audit = (await f.Store.Audit(f.Id, f.Gm.Id, default))!;
        Assert.Equal(Enumerable.Range(0, (int)state.Revision + 1).Select(i => (long)i), audit.Value!.Select(a => a.Sequence));
        Assert.Equal("forbidden", (await f.Store.Audit(f.Id, player.Id, default))!.Error); Assert.Null(await f.Store.Audit(f.Id, outsider.Id, default));

        var points = (await f.Service.TableCheckpoints(f.Id, f.Gm)).Value!; Assert.Equal(CampaignRetention.Checkpoints, points.Length);
        if (!TableRules.SafeBoundary(state)) await Combat(new(CombatAction.React, ActorId: encounter.Pending!.Plan.TargetId));
        await f.Table(new(TableAction.Pause, "F")); var last = (await f.Service.TableCheckpoints(f.Id, f.Gm)).Value![^1];
        await f.Table(new(TableAction.Correct, "Voltar ao ponto mais antigo", CheckpointRevision: last.Revision));
        Assert.Contains((await f.Read()).Encounters!.Single().Events!, e => e.Kind == "correction");
    }
    [PostgresFact]
    public async Task RepeatedReactionReturnsItsReceiptUntilControlIsRevoked()
    {
        await using var f = await Mesa.Create(); var player = await f.Player();
        Guid[] ids = [await f.Character("Atacante"), await f.Character("Defensor")];
        await f.Master(Command(CampaignAction.AssignCharacter, ids[1]) with { UserId = player.Id });
        Task<CampaignAck> Combat(CombatChange change) => f.Master(Command(CampaignAction.Combat) with { CombatChange = change with { Reason = "F" } });
        await Combat(new(CombatAction.Create, Name: "Duelo", Profiles: ids.Select((id, i) => Profile(id, Attack(damage: 1), x: i)).ToArray()));
        await Combat(new(CombatAction.Start, PhysicalRolls: ids.Order().Select(id => new DiceRoll(20, id == ids[0] ? 20 : 1)).ToArray()));
        await Combat(new(CombatAction.Attack, ActorId: ids[0], TargetId: ids[1], AttackId: "hit"));
        var react = Command(CampaignAction.Combat, ids[1]) with { ExpectedRevision = CombatProjection.Revision(await f.Read(), player.Id, null), CombatChange = new(CombatAction.React, ActorId: ids[1]) };
        var first = await f.As(player, react); var after = (await f.Read()).Revision;
        Assert.Equal(first, await f.As(player, react)); Assert.Equal(after, (await f.Read()).Revision); // a resposta se perdeu na rede
        Assert.False((await f.Service.Execute(f.Id, player, react with { CombatChange = react.CombatChange! with { Defense = DefenseChoice.Dodge } })).IsSuccess);
        await f.Master(Command(CampaignAction.RevokeCharacter, ids[1]) with { UserId = player.Id });
        Assert.False((await f.Service.Execute(f.Id, player, react)).IsSuccess);
    }
    [PostgresFact]
    public async Task ArchivedHistoryNeverReadsPastTheAuthorizedSnapshot()
    {
        await using var f = await Mesa.Create(); var player = await f.Player();
        Guid[] ids = [await f.Character("Um"), await f.Character("Dois")];
        await f.Master(Command(CampaignAction.AssignCharacter, ids[0]) with { UserId = player.Id });
        Task<CampaignAck> Combat(CombatChange change) => f.Master(Command(CampaignAction.Combat) with { CombatChange = change with { Reason = "F" } });
        await Combat(new(CombatAction.Create, Name: "Duelo", Profiles: ids.Select((id, i) => Profile(id, x: i)).ToArray()));
        await Combat(new(CombatAction.Start)); var encounter = (await f.Read()).Encounters!.Single().Id;

        // A tabela do arquivo fica travada: a leitura para exatamente entre autorizar e buscar os eventos.
        await using var gate = await f.Db.OpenConnectionAsync(); await using var hold = await gate.BeginTransactionAsync();
        async Task<object?> Gate(string sql, params object[] values)
        {
            await using var command = new NpgsqlCommand(sql, gate, hold);
            foreach (var value in values) command.Parameters.AddWithValue(value);
            return await command.ExecuteScalarAsync();
        }
        await Gate("LOCK TABLE campaign_combat_events IN ACCESS EXCLUSIVE MODE");
        var reading = f.Store.CombatHistory(f.Id, player.Id, encounter, 0, default);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (!(bool)(await Gate("SELECT EXISTS (SELECT 1 FROM pg_locks WHERE NOT granted AND relation='campaign_combat_events'::regclass)"))!)
        { Assert.False(reading.IsCompleted); await Task.Delay(20, limit.Token); }

        // Revogar e criar um evento novo só pode acontecer antes ou depois da leitura inteira, nunca no meio.
        await Gate("SAVEPOINT writer"); await Gate("SET LOCAL lock_timeout='300ms'"); var wrote = true;
        try
        {
            await Gate("SELECT 1 FROM app_campaigns WHERE id=$1 FOR UPDATE", f.Id);
            await Gate("INSERT INTO campaign_combat_events VALUES ($1,$2,900001,$3::jsonb)", f.Id, encounter,
                JsonSerializer.Serialize(new CombatEvent(900001, Guid.NewGuid(), 0, "attack", ids[0], ids[0], "depois da revogação")));
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.LockNotAvailable) { wrote = false; await Gate("ROLLBACK TO SAVEPOINT writer"); }
        await hold.CommitAsync();
        Assert.Empty((await reading)!.Events); Assert.False(wrote);

        await f.Master(Command(CampaignAction.RevokeCharacter, ids[0]) with { UserId = player.Id }); // a trava foi solta com a leitura
        Assert.Empty((await f.Store.CombatHistory(f.Id, player.Id, encounter, 0, default))?.Events ?? []);
    }
}
