using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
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
    [PostgresFact]
    public async Task ScoreSurvivesRetentionUndoReplayAndReopenAndStaysPrivate()
    {
        await using var f = await Mesa.Create(); var player = await f.Player();
        Guid[] ids = [await f.Character("Um"), await f.Character("Dois")];
        await f.Master(Command(CampaignAction.AssignCharacter, ids[0]) with { UserId = player.Id });
        Task<CampaignAck> Combat(CombatChange change) => f.Master(Command(CampaignAction.Combat) with { CombatChange = change with { Reason = "F" } });
        await Combat(new(CombatAction.Create, Name: "Luta longa", Profiles: ids.Select((id, i) => Profile(id, Attack(damage: 1, bonus: 100), x: i)).ToArray()));
        await Combat(new(CombatAction.Start)); var hp = (await f.Read()).Characters.ToDictionary(c => c.Id, c => c.Sheet!.CurrentHp!.Value);
        void Closes(CampaignState state)
        {
            var score = state.Encounters!.Single().Score!; Assert.False(score.Incomplete); Assert.Empty(score.Milestones);
            Assert.All(score.Lines, l => { Assert.Equal(ScoreCategory.Damage, l.Category); Assert.NotEqual(l.TargetId, l.AuthorId); });
            foreach (var id in ids) Assert.Equal(hp[id] - state.Characters.Single(c => c.Id == id).Sheet!.CurrentHp, score.Lines.Where(l => l.TargetId == id).Sum(l => l.Amount));
        }
        async Task Step()
        {
            var e = (await f.Read()).Encounters!.Single(); var actor = e.Turn!.CharacterId;
            await Combat(e.Pending is not null ? new(CombatAction.React, ActorId: e.Pending.Plan.TargetId)
                : e.Turn.MainAvailable ? new(CombatAction.Attack, ActorId: actor, TargetId: ids.Single(i => i != actor), AttackId: "hit") : new(CombatAction.EndTurn, ActorId: actor));
        }
        for (var n = 0; n < 210; n++) await Step();
        var state = await f.Read(); var encounter = state.Encounters!.Single(); Closes(state);
        // O histórico vivo já perdeu o começo da luta; o placar não.
        var archived = (await f.Store.CombatHistory(f.Id, f.Gm.Id, encounter.Id, 0, default))!; Assert.NotEmpty(archived.Events);
        Assert.True(encounter.Events!.Sum(e => e.Effective) < encounter.Score!.Lines.Sum(l => l.Amount));
        Assert.True(encounter.Score.Lines.Length <= 2);

        // Outra instância do servidor lê o mesmo placar.
        await using (var reopened = await new CampaignStore(f.Db).Begin(f.Id, default))
            Assert.Equal(JsonSerializer.Serialize(encounter.Score), JsonSerializer.Serialize(reopened.State.Encounters!.Single().Score));

        // Resposta perdida: o mesmo comando devolve o recibo e não soma de novo.
        while ((await f.Read()).Encounters!.Single().Pending is null) await Step();
        var react = Command(CampaignAction.Combat) with { ExpectedRevision = (await f.Read()).Revision, CombatChange = new(CombatAction.React, ActorId: (await f.Read()).Encounters!.Single().Pending!.Plan.TargetId, Reason: "F", PhysicalRolls: [new(20, 15)]) };
        var total = (await f.Read()).Encounters!.Single().Score!.Lines.Sum(l => l.Amount);
        await f.As(f.Gm, react); var once = (await f.Read()).Encounters!.Single().Score; Assert.Equal(total + 1, once!.Lines.Sum(l => l.Amount));
        await f.As(f.Gm, react); Assert.Equal(JsonSerializer.Serialize(once), JsonSerializer.Serialize((await f.Read()).Encounters!.Single().Score));

        // Sigilo: nem jogador nem histórico recebem placar ou etapas de prevenção.
        foreach (var json in new[] { JsonSerializer.Serialize(AccessPolicy.Project(await f.Read(), player.Id)), JsonSerializer.Serialize(archived) })
        { Assert.DoesNotContain("\"Score\"", json); Assert.DoesNotContain("\"Stages\"", json); Assert.DoesNotContain("\"Journal\"", json); }

        // Desfazer mais do que a retenção guarda em eventos devolve o placar daquele ponto, e a luta segue certa.
        await f.Table(new(TableAction.Pause, "F")); var last = (await f.Service.TableCheckpoints(f.Id, f.Gm)).Value![^1];
        await using (var tx = await f.Store.Begin(f.Id, default)) state = (await tx.ReadCheckpoint(last.Revision, default))!;
        await f.Table(new(TableAction.Correct, "Voltar ao ponto mais antigo", CheckpointRevision: last.Revision));
        var undone = await f.Read(); Closes(undone); Assert.Equal(JsonSerializer.Serialize(state.Encounters!.Single().Score), JsonSerializer.Serialize(undone.Encounters!.Single().Score));
        Assert.True(undone.Encounters!.Single().Score!.Lines.Sum(l => l.Amount) < once.Lines.Sum(l => l.Amount));
        if ((await f.Read()).Table?.Paused == true) await f.Table(new(TableAction.Resume, "F"));
        for (var n = 0; n < 6; n++) await Step();
        Closes(await f.Read());

        // Luta gravada antes de existir placar: conta daqui em diante e avisa que está incompleta.
        await using (var old = f.Db.CreateCommand("UPDATE app_campaigns SET state=state #- '{Encounters,0,Score}' WHERE id=$1")) { old.Parameters.AddWithValue(f.Id); await old.ExecuteNonQueryAsync(); }
        Assert.Null((await f.Read()).Encounters!.Single().Score); for (var n = 0; n < 3; n++) await Step();
        Assert.True((await f.Read()).Encounters!.Single().Score!.Incomplete);
    }
    [PostgresFact]
    public async Task BlowThatKillsSomeoneAlreadyDownSurvivesReplayReopenAndUndo()
    {
        await using var f = await Mesa.Create(); Guid down = await f.Character("Derruba"), executes = await f.Character("Executa"), victim = await f.Character("Alvo");
        await f.Master(Command(CampaignAction.ChangeSheet, victim) with { SheetChange = new(SheetAction.SetSurvival, Reason: "Personagem de jogador", Survival: new(SurvivalCategory.Player)) });
        Task<CampaignAck> Combat(CombatChange change) => f.Master(Command(CampaignAction.Combat) with { CombatChange = change with { Reason = "F" } });
        await Combat(new(CombatAction.Create, Name: "Execução", Profiles: [Profile(down, Attack(damage: 9999, bonus: 100)), Profile(executes, Attack(damage: 40, bonus: 100), x: 1), Profile(victim, x: .5m)]));
        await Combat(new(CombatAction.Start));
        async Task<(LifeState Life, CombatScore Score)> Now() { var s = await f.Read(); return (s.Characters.Single(c => c.Id == victim).Sheet!.Resources!.Health!.Life, s.Encounters!.Single().Score!); }
        // A derruba, B bate até matar. Os dados do alvo sempre passam uma vez, para a morte vir do golpe.
        async Task<CampaignCommand> Next()
        {
            var state = await f.Read(); var e = state.Encounters!.Single(); var actor = e.Turn!.CharacterId; var life = state.Characters.Single(c => c.Id == victim).Sheet!.Resources!.Health!.Life;
            var strikes = e.Turn.MainAvailable && (actor == down && life == LifeState.Alive || actor == executes && life == LifeState.Dying);
            CombatChange change = e.Pending is not null ? new(CombatAction.React, ActorId: victim, PhysicalRolls: [new(20, e.Pending.Plan.ActorId == executes ? 20 : 15)])
                : strikes ? new(CombatAction.Attack, ActorId: actor, TargetId: victim, AttackId: "hit", PhysicalRolls: actor == executes ? [new(20, 20)] : null)
                : new(CombatAction.EndTurn, ActorId: actor, PhysicalRolls: life == LifeState.Dying && actor == victim ? [new(20, 12)] : null);
            return Command(CampaignAction.Combat) with { ExpectedRevision = state.Revision, CombatChange = change with { Reason = "F" } };
        }
        CampaignCommand last = null!; var beforeDeath = 0L;
        for (var n = 0; n < 60 && (await Now()).Life != LifeState.Dead; n++) { last = await Next(); beforeDeath = last.ExpectedRevision; await f.As(f.Gm, last); }
        var (dead, score) = await Now(); Assert.Equal(LifeState.Dead, dead); Assert.False(score.Incomplete);
        Assert.Equal([false, true], score.Milestones.Select(m => m.Death)); Assert.Equal(down, Assert.Single(score.Milestones[0].Impact!).AuthorId);
        var killing = Assert.Single(score.Milestones[1].Impact!); Assert.Equal((executes, 0m, VitalCause.Damage), (killing.AuthorId!.Value, killing.Effective, score.Milestones[1].Cause!.Value)); Assert.True(killing.Overkill > 0);
        var line = Assert.Single(score.Lines, l => l.AuthorId == executes); Assert.Equal(0, line.Amount); Assert.True(line.Overkill >= killing.Overkill);

        await f.As(f.Gm, last); Assert.Equal(JsonSerializer.Serialize(score), JsonSerializer.Serialize((await Now()).Score));
        await using (var reopened = await new CampaignStore(f.Db).Begin(f.Id, default)) Assert.Equal(JsonSerializer.Serialize(score), JsonSerializer.Serialize(reopened.State.Encounters!.Single().Score));
        await f.Table(new(TableAction.Pause, "F")); await f.Table(new(TableAction.Correct, "Desfazer a execução", CheckpointRevision: beforeDeath));
        var undone = await Now(); Assert.Equal(LifeState.Dying, undone.Life); Assert.False(Assert.Single(undone.Score.Milestones).Death);
        Assert.True((undone.Score.Lines.SingleOrDefault(l => l.AuthorId == executes)?.Overkill ?? 0) < line.Overkill);
    }
}
