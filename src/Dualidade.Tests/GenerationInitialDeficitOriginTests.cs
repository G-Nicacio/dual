using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules.Generation;
using Npgsql;

namespace Dualidade.Tests;

// D09-117: a consulta devolve o que foi declarado na criação, só ao mestre e só da ficha pedida.
[Collection("PostgreSQL")]
public sealed class GenerationInitialDeficitOriginTests
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid();
    private static readonly DateTimeOffset At = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }

    private static AuditEntry Audit(object? detail, string action = "ConfirmGeneration") =>
        new(Guid.NewGuid(), 1, Guid.NewGuid(), action, null, At, Detail: detail as string ?? JsonSerializer.Serialize(detail));
    private static object Deficit(Guid character, decimal amount, string source) =>
        new { CharacterId = character, CandidateId = "quick-0", Hp = new { Amount = amount, Source = source }, Energy = (object?)null };

    [Fact]
    public void OnlyTheRequestedSheetIsReadAndNothingElseOfTheConfirmationLeaves()
    {
        AuditEntry[] events =
        [
            Audit(new { Historical = new[] { new { CharacterId = A, Moment = "SEGREDO" } }, InitialDeficits = new[] { Deficit(A, 2.5m, "Fonte A"), Deficit(B, 3, "Fonte B") } }),
            Audit(new[] { new { CharacterId = A, HistoricalFirstEcho = "SEGREDO" } })
        ];
        var found = GenerationInitialDeficits.Find(events, A);
        Assert.True(found.IsSuccess, found.Error);
        Assert.Equal(new InitialDeficitRecord(At, new(2.5m, "Fonte A"), null), found.Value!.Record);
        var sent = JsonSerializer.Serialize(found.Value);
        Assert.DoesNotContain("SEGREDO", sent); Assert.DoesNotContain("Fonte B", sent);
        Assert.DoesNotContain("quick-0", sent); Assert.DoesNotContain("Energy", sent);
    }

    [Fact]
    public void AbsentRecordIsDifferentFromAnUnreadableOne()
    {
        AuditEntry[] none =
        [
            Audit(null) with { Detail = null }, Audit(new[] { new { CharacterId = A } }), Audit(new { Historical = (object?)null }),
            Audit(new { InitialDeficits = new[] { Deficit(B, 1, "Fonte B") } }), Audit(new { InitialDeficits = new[] { Deficit(A, 1, "Outra ação") } }, "Resources")
        ];
        Assert.Equal(new InitialDeficitView(null), GenerationInitialDeficits.Find(none, A).Value);

        var good = Audit(new { InitialDeficits = new[] { Deficit(A, 1, "Fonte") } });
        foreach (var bad in new AuditEntry[][]
        {
            [Audit("{")], [Audit(new { InitialDeficits = "texto" })], [Audit(new { InitialDeficits = (object?)null })],
            [Audit(new { InitialDeficits = new[] { Deficit(A, 0, "Fonte") } })], [Audit(new { InitialDeficits = new[] { Deficit(A, 1, "") } })],
            [Audit(new { InitialDeficits = new[] { new { CharacterId = A } } })], [good, good],
            // Entrada nula antes ou depois da válida, sem dono, de outro tipo ou com campos de outro tipo.
            [Audit(new { InitialDeficits = new[] { null, Deficit(A, 1, "Fonte") } })], [Audit(new { InitialDeficits = new[] { Deficit(A, 1, "Fonte"), null } })],
            [Audit(new { InitialDeficits = new object[] { new { Hp = new { Amount = 1, Source = "Fonte" } }, Deficit(A, 1, "Fonte") } })],
            [Audit(new { InitialDeficits = new object[] { 1, "x" } })], [Audit(new { InitialDeficits = new object[] { new object[0] } })],
            [Audit(new { InitialDeficits = new object[] { new { CharacterId = 7 } } })], [Audit(new { InitialDeficits = new object[] { new { CharacterId = A, Hp = "3" } } })],
            [Audit(new { InitialDeficits = new object[] { new { CharacterId = A, Hp = new { Source = "Fonte" } } } })],
            [Audit(new { InitialDeficits = new object[] { new { CharacterId = A, Hp = new { Amount = 1 } } } })],
            [Audit($$$"""{"InitialDeficits":[{"CharacterId":"{{{A}}}","Hp":{"Amount":1e99,"Source":"Fonte"}}]}""")],
            [Audit($$$"""{"InitialDeficits":[{"CharacterId":"{{{A}}}","Hp":{"Amount":1,"Source":"\ud800"}}]}""")]
        })
            Assert.Equal("generation_initial_deficit_unreadable", GenerationInitialDeficits.Find(bad, A).Error);
    }

    // Também usada por GenerationInitialNaturalOriginTests.
    internal sealed record Table(NpgsqlDataSource Db, UserIdentity Gm, CampaignStore Store, Guid Campaign, CampaignService Commands) : IAsyncDisposable
    {
        public static async Task<Table> Create()
        {
            var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
            await new PostgresStore(db).Migrate();
            var gm = await GenerationDraftPersistenceTests.User(db);
            var store = new CampaignStore(db);
            var table = new Table(db, gm, store, await store.Create(gm.Id, Guid.NewGuid(), "Deficit origin", default), new(store, new Codec(), TimeProvider.System));
            await table.Do(Command(CampaignAction.InstallReviewedStarterTalents) with { Reason = "fixture" });
            return table;
        }
        public static CampaignCommand Command(CampaignAction action) => new(Guid.Empty, 0, action);
        public Task<CampaignState> State() => GenerationDraftPersistenceTests.State(Store, Campaign);
        public async Task<CampaignCommand> Next(CampaignCommand command) => command with { CommandId = Guid.NewGuid(), ExpectedRevision = (await State()).Revision };
        public async Task<CampaignAck> Do(CampaignCommand command)
        {
            var result = await Commands.Execute(Campaign, Gm, await Next(command));
            Assert.True(result.IsSuccess, result.Error);
            return result.Value!;
        }
        // Loja nova a cada leitura, como depois de reabrir.
        public Task<Result<InitialNaturalView>?> ReadNaturals(UserIdentity actor, Guid character) => new CampaignStore(Db).InitialNaturals(Campaign, actor.Id, character, default);
        public Task<Result<InitialDeficitView>?> Read(UserIdentity actor, Guid character) => new CampaignStore(Db).InitialDeficits(Campaign, actor.Id, character, default);

        public Task<(Guid Draft, GenerationStarterRequest Selection)> Draft(params GenerationQuickInitialState?[] states) => Draft(states, null);
        public async Task<(Guid Draft, GenerationStarterRequest Selection)> Draft(GenerationQuickInitialState?[] states, GenerationQuickNaturalGrant[]? naturals)
        {
            var revision = (await State()).Revision;
            var id = Guid.NewGuid();
            var review = states.Select((state, slot) => new GenerationQuickReviewRow(slot, false, true, false, $"NPC {slot}", "Private", state)).ToArray();
            var saved = await new GenerationQuickDrafts(new GenerationDraftService(Store)).Save(Campaign, Gm, new(id, 0, GenerationQuickPreview.Version, 1,
                new(revision, "42", states.Length, 2, 1, 10000, .25m, InitialNaturals: naturals), review, Dualidade.Rules.SheetRules.MasteryBudgetVersion));
            Assert.True(saved.IsSuccess, saved.Error);
            return (id, new(1, revision, review));
        }
        public GenerationStarterConfirmation Starter => new(Store, TimeProvider.System);
        public Task<Guid[]> Confirm(params GenerationQuickInitialState?[] states) => Confirm(states, null);
        public async Task<Guid[]> Confirm(GenerationQuickInitialState?[] states, GenerationQuickNaturalGrant[]? naturals)
        {
            var (id, selection) = await Draft(states, naturals);
            var prepared = await Starter.Prepare(Campaign, Gm, id, selection);
            Assert.True(prepared.IsSuccess, prepared.Error);
            var confirmed = await Starter.Confirm(Campaign, Gm, id, new(Guid.NewGuid(), prepared.Value!.Seal, selection));
            Assert.True(confirmed.IsSuccess, confirmed.Error);
            return confirmed.Value!.Characters.Select(character => character.CharacterId).ToArray();
        }
        public async Task Change(TableChange change)
        {
            var command = await Next(Command(CampaignAction.Table) with { TableChange = change });
            var preview = await Commands.PreviewTable(Campaign, Gm, command);
            Assert.True(preview.IsSuccess, preview.Error);
            var done = await Commands.Execute(Campaign, Gm, command with { TableChange = change with { Approval = preview.Value!.Approval } });
            Assert.True(done.IsSuccess, done.Error);
        }
        // Só para montar o que nenhum comando do produto produz, no banco descartável.
        public async Task Sql(string sql, params object[] values)
        {
            await using var command = Db.CreateCommand(sql);
            foreach (var value in values) command.Parameters.AddWithValue(value);
            Assert.True(await command.ExecuteNonQueryAsync() > 0);
        }
        public Task Remove(Guid character) => Sql("UPDATE app_campaigns SET state=jsonb_set(state,'{Characters}',(SELECT jsonb_agg(c) FROM jsonb_array_elements(state->'Characters') c WHERE c->>'Id'<>$2)) WHERE id=$1",
            Campaign, character.ToString());
        public async Task StoreConfirmation(object detail)
        {
            var revision = (await State()).Revision + 1;
            var stored = new AuditEntry(Guid.NewGuid(), revision, Gm.Id, "ConfirmGeneration", null, At, Detail: JsonSerializer.Serialize(detail));
            await Sql("INSERT INTO campaign_events SELECT $1,campaign_id,$2,actor_id,$3,rule_version,game_time_seconds,$4::jsonb FROM campaign_events WHERE campaign_id=$5 AND sequence=0",
                stored.Id, revision, Guid.NewGuid(), JsonSerializer.Serialize(stored), Campaign);
            await Sql("UPDATE app_campaigns SET state=jsonb_set(state,'{Revision}',to_jsonb($2::bigint)) WHERE id=$1", Campaign, revision);
        }
        public ValueTask DisposeAsync() => Db.DisposeAsync();
    }

    private static readonly GenerationQuickInitialState Hurt = new(new(3.5m, "Emboscada, por decisão do mestre"), new(20, "Marcha forçada"));
    private static CampaignCommand Attribute(Guid character) => Table.Command(CampaignAction.Resources) with
    { TargetId = character, ResourceChange = new(ResourceAction.Health, Health: new(HealthAction.RegisterPriorWound, 3.5m, Origin: "Origem de hoje"), Reason: "Fixture") };
    private static decimal Unattributed(CampaignState state, Guid character) => state.Characters.Single(c => c.Id == character).Sheet!.Resources!.Health!.UnattributedDeficit;

    [PostgresFact]
    public async Task OnlyTheGameMasterReadsItAndItOutlivesTheRecentHistoryWithoutTouchingTheSheet()
    {
        await using var table = await Table.Create();
        var (gm, player, outsider) = (table.Gm, await GenerationDraftPersistenceTests.User(table.Db), await GenerationDraftPersistenceTests.User(table.Db));
        var invite = await table.Do(Table.Command(CampaignAction.CreateInvite) with { Email = player.Email });
        Assert.True((await table.Commands.Execute(table.Campaign, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.ProtectedInviteCode))).IsSuccess);
        var ids = await table.Confirm(Hurt, null);
        var (hurt, whole) = (ids[0], ids[1]);
        // Mesmo quem controla a ficha não recebe a fonte.
        await table.Do(Table.Command(CampaignAction.AssignCharacter) with { TargetId = hurt, UserId = player.Id });

        var before = JsonSerializer.Serialize(await table.State());
        var record = (await table.Read(gm, hurt))!.Value!.Record!;
        Assert.Equal((Hurt.Hp, Hurt.Energy), (record.Hp, record.Energy));
        Assert.Null((await table.Read(gm, whole))!.Value!.Record);
        Assert.Null(await table.Read(gm, Guid.NewGuid()));
        Assert.Null(await table.Read(outsider, hurt));
        Assert.Null(await table.Store.InitialDeficits(Guid.NewGuid(), gm.Id, hurt, default));
        // A mesma recusa para ficha que existe ou não: a resposta não confirma nada ao jogador.
        foreach (var character in new[] { hurt, whole, Guid.NewGuid() })
            Assert.Equal("forbidden", (await table.Read(player, character))!.Error);
        Assert.Equal(before, JsonSerializer.Serialize(await table.State()));
        foreach (var actor in new[] { player, gm })
            Assert.DoesNotContain("Emboscada", JsonSerializer.Serialize(await table.Store.Project(table.Campaign, actor.Id, default)));

        // Atribuir a origem depois muda a ficha, não o que foi declarado na criação.
        await table.Do(Attribute(hurt));
        Assert.Equal(0, Unattributed(await table.State(), hurt));
        // O estado da campanha guarda só os eventos recentes; a consulta continua achando o antigo.
        for (var i = 0; i < 101; i++) await table.Do(Table.Command(CampaignAction.RenameCampaign) with { Name = $"Nome {i}" });
        Assert.DoesNotContain((await table.State()).Audit, audit => audit.Action == "ConfirmGeneration");
        Assert.Equal(record, (await table.Read(gm, hurt))!.Value!.Record);
    }

    // A confirmação já é barreira da correção. Estes casos fixam essa regra; a consulta não a muda.
    [PostgresFact]
    public async Task CorrectionNeverCrossesTheConfirmationAndANewSheetNeverInheritsTheOldSource()
    {
        await using var table = await Table.Create();
        var other = (await table.Do(Table.Command(CampaignAction.CreateCharacter) with { Name = "Antiga" })).CreatedId!.Value;
        await table.Do(Table.Command(CampaignAction.ChangeSheet) with { TargetId = other, SheetChange = new(SheetAction.Initialize) });
        var earlier = Assert.Single((await table.Commands.TableCheckpoints(table.Campaign, table.Gm)).Value!).Revision;
        var (draft, selection) = await table.Draft(Hurt);
        var prepared = await table.Starter.Prepare(table.Campaign, table.Gm, draft, selection);
        var hurt = (await table.Starter.Confirm(table.Campaign, table.Gm, draft, new(Guid.NewGuid(), prepared.Value!.Seal, selection))).Value!.Characters[0].CharacterId;
        var record = (await table.Read(table.Gm, hurt))!.Value!.Record;
        Assert.Equal(Hurt.Hp, record!.Hp);

        var afterConfirmation = (await table.State()).Revision;
        await table.Do(Attribute(hurt));
        await table.Change(new(TableAction.Pause, "Pausa"));

        // Voltar para antes da confirmação: o ponto nem é oferecido, e pedir por ele é recusado sem mudar nada.
        var before = JsonSerializer.Serialize(await table.State());
        Assert.Equal([afterConfirmation], (await table.Commands.TableCheckpoints(table.Campaign, table.Gm)).Value!.Select(point => point.Revision));
        var crossing = await table.Next(Table.Command(CampaignAction.Table) with { TableChange = new(TableAction.Correct, "Antes do NPC", CheckpointRevision: earlier) });
        Assert.Equal("correction_barrier", (await table.Commands.PreviewTable(table.Campaign, table.Gm, crossing)).Error);
        Assert.Equal("correction_barrier", (await table.Commands.Execute(table.Campaign, table.Gm, crossing)).Error);
        Assert.Equal(before, JsonSerializer.Serialize(await table.State()));
        Assert.Equal(record, (await table.Read(table.Gm, hurt))!.Value!.Record);

        // Voltar para depois dela desfaz a atribuição de origem na ficha e mantém o registro.
        Assert.Equal(0, Unattributed(await table.State(), hurt));
        await table.Change(new(TableAction.Correct, "Desfazer atribuição", CheckpointRevision: afterConfirmation));
        Assert.Equal(3.5m, Unattributed(await table.State(), hurt));
        Assert.Equal(record, (await table.Read(table.Gm, hurt))!.Value!.Record);
        await table.Change(new(TableAction.Resume, "Retomada"));

        // O mesmo candidato não é confirmado de novo; NPC de outro rascunho, com o mesmo nome e seed, nasce sem a fonte antiga.
        var refreshed = await new GenerationQuickDrafts(new GenerationDraftService(table.Store)).Revalidate(table.Campaign, table.Gm, draft, new(1, (await table.State()).Revision));
        Assert.True(refreshed.IsSuccess, refreshed.Error);
        var again = await table.Starter.Prepare(table.Campaign, table.Gm, draft, selection with { ExpectedDraftRevision = 2, ExpectedCampaignRevision = (await table.State()).Revision });
        Assert.Equal("generation_candidate_already_confirmed", again.Error);
        var fresh = Assert.Single(await table.Confirm([null]));
        Assert.NotEqual(hurt, fresh);
        Assert.Null((await table.Read(table.Gm, fresh))!.Value!.Record);
        var another = Assert.Single(await table.Confirm(new GenerationQuickInitialState(new(1, "Outra fonte"))));
        Assert.Equal(new InitialResourceDeficit(1, "Outra fonte"), (await table.Read(table.Gm, another))!.Value!.Record!.Hp);
        Assert.Equal(record, (await table.Read(table.Gm, hurt))!.Value!.Record);
    }

    // Nenhum comando do produto chega a estes dois estados; o teste os monta direto no banco descartável.
    [PostgresFact]
    public async Task MissingSheetIsNotFoundAndADamagedStoredEventIsAControlledError()
    {
        await using var table = await Table.Create();
        var ids = await table.Confirm(Hurt, Hurt);
        // A ficha sai do estado e o evento dela fica: existência corrente decide, e o evento sozinho não responde nada.
        await table.Remove(ids[0]);
        Assert.Null(await table.Read(table.Gm, ids[0]));
        Assert.Equal(Hurt.Hp, (await table.Read(table.Gm, ids[1]))!.Value!.Record!.Hp);

        await table.StoreConfirmation(new { InitialDeficits = new[] { null, Deficit(ids[1], 1, "Fonte") } });
        Assert.Equal("generation_initial_deficit_unreadable", (await table.Read(table.Gm, ids[1]))!.Error);
    }
}
