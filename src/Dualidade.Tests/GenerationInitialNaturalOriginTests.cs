using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Table = Dualidade.Tests.GenerationInitialDeficitOriginTests.Table;

namespace Dualidade.Tests;

// D09-027: a consulta devolve a concessão declarada na criação, só ao mestre e só da ficha pedida. Valores de teste, fora do cânone.
[Collection("PostgreSQL")]
public sealed class GenerationInitialNaturalOriginTests
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid();
    private static readonly DateTimeOffset At = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    private static AuditEntry Audit(object detail, string action = "ConfirmGeneration") =>
        new(Guid.NewGuid(), 1, Guid.NewGuid(), action, null, At, Detail: detail as string ?? JsonSerializer.Serialize(detail));
    private static object Grant(object? kind, object? value, object? cost, string? source, Guid? id = null) =>
        new { Id = id ?? Guid.NewGuid(), Kind = kind, Value = value, BudgetCost = cost, Source = source };
    private static object Entry(Guid character, params object?[] attributes) => new { CharacterId = character, CandidateId = "quick-0", Attributes = attributes };
    private static object Detail(params object?[] entries) => new { Historical = (object?)null, InitialNaturals = entries };

    [Fact]
    public void OnlyTheRequestedSheetIsReadAndTheGrantIdentityStaysInside()
    {
        var id = Guid.NewGuid();
        var found = GenerationInitialNaturals.Find([Audit(new
        {
            Historical = new[] { new { CharacterId = A, Moment = "SEGREDO" } },
            InitialDeficits = new[] { new { CharacterId = A, Hp = new { Amount = 1, Source = "DEFICIT" } } },
            InitialNaturals = new[] { Entry(A, Grant(5, 777, 0, "Fonte A", id), Grant(0, 40, 3, "Fonte A2")), Entry(B, Grant(1, 50, 0, "Fonte B")) }
        })], A);
        Assert.True(found.IsSuccess, found.Error);
        Assert.Equal(At, found.Value!.Record!.RecordedAt);
        Assert.Equal([new(AttributeKind.Will, 777, 0, "Fonte A"), new(AttributeKind.Strength, 40, 3, "Fonte A2")], found.Value.Record.Attributes);
        Assert.DoesNotMatch($"SEGREDO|DEFICIT|Fonte B|quick-0|{id}", JsonSerializer.Serialize(found.Value));
    }

    [Fact]
    public void AbsentRecordIsDifferentFromAnUnreadableOneAndNothingMissingIsFilledIn()
    {
        AuditEntry[] none =
        [
            Audit("[]"), Audit(new { InitialDeficits = new[] { new { CharacterId = A } } }), Audit(Detail(Entry(B, Grant(5, 777, 0, "Fonte B")))),
            Audit(Detail(Entry(A, Grant(5, 777, 0, "Outra ação"))), "ChangeSheet")
        ];
        Assert.Equal(new InitialNaturalView((InitialNaturalRecord?)null), GenerationInitialNaturals.Find(none, A).Value);

        var good = Grant(5, 777, 0, "Fonte");
        var same = Guid.NewGuid();
        object?[] bad =
        [
            "{", new { InitialNaturals = "texto" }, new { InitialNaturals = (object?)null }, Detail(null, Entry(A, good)), Detail(Entry(A, good), null),
            Detail(new { Attributes = new[] { good } }, Entry(A, good)), Detail(1), Detail(Entry(A, good), Entry(A, good)),
            // Sem lista, lista vazia, item nulo ou de outro tipo.
            Detail(new { CharacterId = A }), Detail(Entry(A)), Detail(Entry(A, good, null)), Detail(Entry(A, "x")),
            // Campo ausente nunca vira FOR, zero ou fonte vazia.
            Detail(Entry(A, new { Id = same, Value = 777, BudgetCost = 0, Source = "Fonte" })), Detail(Entry(A, new { Id = same, Kind = 5, BudgetCost = 0, Source = "Fonte" })),
            Detail(Entry(A, new { Id = same, Kind = 5, Value = 777, Source = "Fonte" })), Detail(Entry(A, new { Id = same, Kind = 5, Value = 777, BudgetCost = 0 })),
            Detail(Entry(A, new { Kind = 5, Value = 777, BudgetCost = 0, Source = "Fonte" })),
            // Fora das regras da concessão.
            Detail(Entry(A, Grant(6, 777, 0, "Fonte"))), Detail(Entry(A, Grant(5, 10, 0, "Fonte"))), Detail(Entry(A, Grant(5, 777, -1, "Fonte"))),
            Detail(Entry(A, Grant(5, 777.5, 0, "Fonte"))), Detail(Entry(A, Grant(5, 777, 0, " "))), Detail(Entry(A, good, Grant(5, 50, 0, "Repetido"))),
            Detail(Entry(A, Grant(5, 777, 0, "Fonte", same), Grant(0, 50, 0, "Fonte", same)))
        ];
        foreach (var detail in bad)
            Assert.Equal("generation_initial_natural_unreadable", GenerationInitialNaturals.Find([Audit(detail!)], A).Error);
    }

    [PostgresFact]
    public async Task OnlyTheGameMasterReadsItAndLaterChangesOrCorrectionsNeverRewriteIt()
    {
        await using var table = await Table.Create();
        var (gm, player, outsider) = (table.Gm, await GenerationDraftPersistenceTests.User(table.Db), await GenerationDraftPersistenceTests.User(table.Db));
        var invite = await table.Do(Table.Command(CampaignAction.CreateInvite) with { Email = player.Email });
        Assert.True((await table.Commands.Execute(table.Campaign, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.ProtectedInviteCode))).IsSuccess);
        var other = (await table.Do(Table.Command(CampaignAction.CreateCharacter) with { Name = "Antiga" })).CreatedId!.Value;
        await table.Do(Table.Command(CampaignAction.ChangeSheet) with { TargetId = other, SheetChange = new(SheetAction.Initialize) });
        var earlier = Assert.Single((await table.Commands.TableCheckpoints(table.Campaign, gm)).Value!).Revision;

        const string source = "Concessão de teste do mestre";
        var ids = await table.Confirm([new(new(1, "Outra seção")), null], [new(Guid.NewGuid(), 1, AttributeKind.Will, 777, 3, source)]);
        var (common, granted) = (ids[0], ids[1]);
        await table.Do(Table.Command(CampaignAction.AssignCharacter) with { TargetId = granted, UserId = player.Id });
        var before = JsonSerializer.Serialize(await table.State());
        var record = (await table.ReadNaturals(gm, granted))!.Value!.Record!;
        Assert.Equal(new(AttributeKind.Will, 777, 3, source), Assert.Single(record.Attributes));
        // Cada consulta só responde pela própria seção do mesmo registro.
        Assert.Null((await table.ReadNaturals(gm, common))!.Value!.Record);
        Assert.Null((await table.Read(gm, granted))!.Value!.Record);
        Assert.Equal("Outra seção", (await table.Read(gm, common))!.Value!.Record!.Hp!.Source);
        Assert.Null(await table.ReadNaturals(gm, Guid.NewGuid()));
        Assert.Null(await table.ReadNaturals(outsider, granted));
        foreach (var character in new[] { granted, common, Guid.NewGuid() })
            Assert.Equal("forbidden", (await table.ReadNaturals(player, character))!.Error);
        Assert.Equal(before, JsonSerializer.Serialize(await table.State()));
        foreach (var actor in new[] { player, gm })
            Assert.DoesNotContain(source, JsonSerializer.Serialize(await table.Store.Project(table.Campaign, actor.Id, default)));

        async Task<AttributeAllocation> Will() => (await table.State()).Characters.Single(c => c.Id == granted).Sheet!.Attributes.Single(a => a.Kind == AttributeKind.Will);
        async Task Same()
        {
            var now = (await table.ReadNaturals(gm, granted))!.Value!.Record!;
            Assert.Equal((record.RecordedAt, record.Attributes[0]), (now.RecordedAt, Assert.Single(now.Attributes)));
        }
        // O mestre muda o natural hoje: a ficha muda, o registro não.
        var afterConfirmation = (await table.State()).Revision;
        var sheet = (await table.State()).Characters.Single(c => c.Id == granted).Sheet!;
        await table.Do(Table.Command(CampaignAction.ChangeSheet) with
        {
            TargetId = granted,
            SheetChange = new(SheetAction.Configure, Secrets: sheet.Secrets, Reason: "Decisão posterior",
                Attributes: sheet.Attributes.Select(a => a.Kind == AttributeKind.Will ? a with { NaturalValue = 600 } : a).ToArray())
        });
        Assert.Equal(600, (await Will()).NaturalValue);
        await Same();
        await table.Change(new(TableAction.Pause, "Pausa"));
        var crossing = await table.Next(Table.Command(CampaignAction.Table) with { TableChange = new(TableAction.Correct, "Antes do NPC", CheckpointRevision: earlier) });
        Assert.Equal("correction_barrier", (await table.Commands.Execute(table.Campaign, gm, crossing)).Error);
        await Same();
        await table.Change(new(TableAction.Correct, "Desfazer a decisão posterior", CheckpointRevision: afterConfirmation));
        Assert.Equal((777m, 3), ((await Will()).NaturalValue, (await Will()).NaturalBudgetCost));
        await Same();
        await table.Change(new(TableAction.Resume, "Retomada"));

        // NPC novo não herda.
        Assert.Null((await table.ReadNaturals(gm, Assert.Single(await table.Confirm([null]))))!.Value!.Record);
        await Same();
    }

    [PostgresFact]
    public async Task MissingSheetIsNotFoundAndADamagedStoredEventIsAControlledError()
    {
        await using var table = await Table.Create();
        var ids = await table.Confirm([null, null], [new(Guid.NewGuid(), 0, AttributeKind.Will, 777, 0, "Fonte"), new(Guid.NewGuid(), 1, AttributeKind.Will, 777, 0, "Fonte")]);
        await table.Remove(ids[0]);
        Assert.Null(await table.ReadNaturals(table.Gm, ids[0]));
        Assert.NotNull((await table.ReadNaturals(table.Gm, ids[1]))!.Value!.Record);
        await table.StoreConfirmation(Detail(null, Entry(ids[1], Grant(5, 777, 0, "Fonte"))));
        Assert.Equal("generation_initial_natural_unreadable", (await table.ReadNaturals(table.Gm, ids[1]))!.Error);
        // A outra seção não é afetada pelo dano nesta.
        Assert.Null((await table.Read(table.Gm, ids[1]))!.Value!.Record);
    }
}
