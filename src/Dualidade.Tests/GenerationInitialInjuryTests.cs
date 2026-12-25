using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

// D09-117: a lesão inicial é a que o mestre descreve. Sem sorteio, HP perdido, penalidade ou causa deduzida.
[Collection("PostgreSQL")]
public sealed class GenerationInitialInjuryTests
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid();
    private static readonly GenerationQuickInitialInjury Arm = new("braço esquerdo", "fratura mal curada", "Queda antiga, por decisão do mestre"), Nerve = new("cérebro", "tremor", "Ficha antiga", true);
    private static GenerationQuickInitialState Hurt(params GenerationQuickInitialInjury[] injuries) => new(Injuries: injuries);
    private static AuditEntry Audit(object detail) => new(Guid.NewGuid(), 1, Guid.NewGuid(), GenerationCreationRecords.AuditAction, null, DateTimeOffset.UnixEpoch, Detail: detail as string ?? JsonSerializer.Serialize(detail));

    [Fact]
    public void AMissingRecordIsNotAnUnreadableOne()
    {
        InitialInjuryRecord? Read(object detail) => GenerationInitialInjuries.Find([Audit(detail)], A).Value!.Record;
        var found = Read(new { InitialInjuries = new[] { new { CharacterId = B, Injuries = new[] { Nerve } }, new { CharacterId = A, Injuries = new[] { Arm, Nerve } } } })!;
        Assert.Equal([new("initial-injury:1", Arm.Region, Arm.Condition, false, Arm.Source), new("initial-injury:2", Nerve.Region, Nerve.Condition, true, Nerve.Source)], found.Injuries);
        Assert.Null(Read(new { InitialInjuries = new[] { new { CharacterId = B, Injuries = new[] { Nerve } } } }));
        Assert.Null(Read(new { InitialDeficits = new[] { new { CharacterId = A } } }));
        var whole = new { CharacterId = A, Injuries = new[] { Arm } };
        foreach (var bad in new object[]
        {
            "{", new { InitialInjuries = new object?[] { null } }, new { InitialInjuries = new[] { new { Injuries = new[] { Arm } } } }, new { InitialInjuries = new[] { whole, whole } },
            new { InitialInjuries = new[] { new { CharacterId = A } } }, new { InitialInjuries = new[] { new { CharacterId = A, Injuries = Array.Empty<object>() } } },
            new { InitialInjuries = new[] { new { CharacterId = A, Injuries = new object?[] { null } } } }, new { InitialInjuries = new[] { new { CharacterId = A, Injuries = new[] { Arm, Arm } } } },
            new { InitialInjuries = new[] { new { CharacterId = A, Injuries = new[] { new { Arm.Region, Arm.Condition } } } } }, new { InitialInjuries = new[] { new { CharacterId = A, Injuries = new[] { new { Arm.Region, Arm.Source } } } } },
            new { InitialInjuries = new[] { new { CharacterId = A, Injuries = new[] { new { Arm.Condition, Arm.Source } } } } }
        })
            Assert.Equal("generation_initial_injury_unreadable", GenerationInitialInjuries.Find([Audit(bad)], A).Error);
    }

    [Fact]
    public void ReviewsAreComparedByContentAndOldOnesKeepTheirShape()
    {
        Assert.Equal(Hurt(Arm, Nerve), Hurt(Arm with { }, Nerve with { }));
        Assert.Equal(Hurt(Arm).GetHashCode(), Hurt(Arm with { }).GetHashCode());
        foreach (var other in new GenerationQuickInitialState[] { Hurt(Arm), Hurt(Nerve, Arm), Hurt(Arm, Nerve with { Neurological = false }), Hurt(Arm, Nerve with { Source = "Outra" }), new(new(1, "Fonte")), new(new(1, "Fonte"), Injuries: [Arm, Nerve]) })
            Assert.NotEqual(Hurt(Arm, Nerve), other);
        Assert.Equal("""{"Hp":{"Amount":1,"Source":"Fonte"}}""", JsonSerializer.Serialize(new GenerationQuickInitialState(new(1, "Fonte"))));
        Assert.DoesNotContain("Neurological", JsonSerializer.Serialize(Arm));
        foreach (var missing in new[] { """{"Condition":"x","Source":"x"}""", """{"Region":"x","Source":"x"}""", """{"Region":"x","Condition":"x"}""", """{"Region":"x","Condition":"x","Source":"x","Severity":3}""" })
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<GenerationQuickInitialInjury>(missing));
    }

    [PostgresFact]
    public async Task TheDeclaredInjuryReachesTheSheetWithoutTakingHpOrInventingAnything()
    {
        await using var table = await GenerationInitialDeficitOriginTests.Table.Create();
        var player = await GenerationDraftPersistenceTests.User(table.Db);
        var invite = await table.Do(GenerationInitialDeficitOriginTests.Table.Command(CampaignAction.CreateInvite) with { Email = player.Email });
        Assert.True((await table.Commands.Execute(table.Campaign, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.ProtectedInviteCode))).IsSuccess);
        Task<Result<InitialInjuryView>?> Read(UserIdentity actor, Guid character) => table.Store.InitialInjuries(table.Campaign, actor.Id, character, default);

        var (plainDraft, plain) = await table.Draft(null, null, null);
        var before = (await table.Starter.Prepare(table.Campaign, table.Gm, plainDraft, plain)).Value!;
        var both = Hurt(Arm) with { Hp = new(3.5m, "Emboscada") };
        var (draft, selection) = await table.Draft(Hurt(Arm, Nerve), both, null);
        var reopened = (await new GenerationQuickDrafts(new GenerationDraftService(table.Store)).Read(table.Campaign, table.Gm, draft)).Value!;
        Assert.Equal([Hurt(Arm, Nerve), both, null], reopened.Review.Select(row => row.InitialState));
        var preview = (await table.Starter.Prepare(table.Campaign, table.Gm, draft, selection)).Value!;
        // Só o déficit digitado tira HP. A lesão sozinha não muda HP, Energy, talentos nem pontos.
        Assert.Equal([before.Candidates[0].Hp, before.Candidates[1].Hp - 3.5m, before.Candidates[2].Hp], preview.Candidates.Select(row => row.Hp));
        Assert.Equal(before.Candidates.Select(row => row.Energy), preview.Candidates.Select(row => row.Energy));
        Assert.Equal(JsonSerializer.Serialize(before.Candidates.Select(row => (row.Talents, row.Spent))), JsonSerializer.Serialize(preview.Candidates.Select(row => (row.Talents, row.Spent))));
        Assert.Equal(before.Candidates[2], preview.Candidates[2] with { Talents = before.Candidates[2].Talents, Spent = before.Candidates[2].Spent, Bonuses = before.Candidates[2].Bonuses });
        // Revisão diferente da salva não passa: a fonte também é conferida.
        var altered = selection with { Review = [selection.Review[0] with { InitialState = Hurt(Arm, Nerve with { Source = "Outra" }) }, .. selection.Review[1..]] };
        Assert.False((await table.Starter.Prepare(table.Campaign, table.Gm, draft, altered)).IsSuccess);

        var confirmed = await table.Starter.Confirm(table.Campaign, table.Gm, draft, new(Guid.NewGuid(), preview.Seal, selection));
        Assert.True(confirmed.IsSuccess, confirmed.Error);
        var ids = confirmed.Value!.Characters.Select(character => character.CharacterId).ToArray();
        async Task<HealthState> Health(Guid id) => (await table.State()).Characters.Single(character => character.Id == id).Sheet!.Resources!.Health!;
        var health = await Health(ids[0]);
        Assert.Equal([new InjuryRecord("initial-injury:1", Arm.Region, Arm.Condition), new InjuryRecord("initial-injury:2", Nerve.Region, Nerve.Condition, true)], health.Injuries!);
        Assert.Equal((LifeState.Alive, 0m, 0), (health.Life, health.UnattributedDeficit, health.Parcels!.Length));
        Assert.Equal((3.5m, 1), ((await Health(ids[1])).UnattributedDeficit, (await Health(ids[1])).Injuries!.Length));
        Assert.Empty((await Health(ids[2])).Injuries!);

        // Quem só tem lesão não ganha um registro de déficit vazio, que a outra consulta leria como ilegível.
        Assert.Null((await table.Read(table.Gm, ids[0]))!.Value!.Record);
        Assert.Equal(both.Hp, (await table.Read(table.Gm, ids[1]))!.Value!.Record!.Hp);
        Assert.Equal([Arm.Source, Nerve.Source], (await Read(table.Gm, ids[0]))!.Value!.Record!.Injuries.Select(injury => injury.Source));
        Assert.Null((await Read(table.Gm, ids[2]))!.Value!.Record);
        Assert.Null(await Read(table.Gm, Guid.NewGuid()));

        // Nem quem controla a ficha lê a fonte, e tratar hoje não reescreve o que foi declarado.
        await table.Do(GenerationInitialDeficitOriginTests.Table.Command(CampaignAction.AssignCharacter) with { TargetId = ids[0], UserId = player.Id });
        Assert.Equal("forbidden", (await Read(player, ids[0]))!.Error);
        foreach (var actor in new[] { player, table.Gm })
            Assert.DoesNotContain("Queda antiga", JsonSerializer.Serialize(await table.Store.Project(table.Campaign, actor.Id, default)));
        await table.Do(GenerationInitialDeficitOriginTests.Table.Command(CampaignAction.Resources) with
        { TargetId = ids[0], ResourceChange = new(ResourceAction.Health, Health: new(HealthAction.RecordInjury, Injury: new("initial-injury:1", Arm.Region, "curada")), Reason: "Fixture") });
        Assert.Contains((await Health(ids[0])).Injuries!, injury => injury is { Id: "initial-injury:1", Condition: "curada" });
        Assert.Equal(Arm.Condition, (await Read(table.Gm, ids[0]))!.Value!.Record!.Injuries[0].Condition);
    }

    [PostgresFact]
    public async Task AnIncompleteOrRepeatedInjuryHoldsTheDraft()
    {
        await using var table = await GenerationInitialDeficitOriginTests.Table.Create();
        var revision = (await table.State()).Revision;
        async Task<string?> Save(GenerationQuickInitialState state) => (await new GenerationQuickDrafts(new GenerationDraftService(table.Store)).Save(table.Campaign, table.Gm, new(Guid.NewGuid(), 0, GenerationQuickPreview.Version, 1,
            new(revision, "42", 1, 2, 1, 10000, .25m), [new(0, false, true, false, "NPC", "Private", state)], Dualidade.Rules.SheetRules.MasteryBudgetVersion))).Error;
        foreach (var wrong in new GenerationQuickInitialInjury[] { null!, Arm with { Region = "" }, Arm with { Region = " braço" }, Arm with { Region = new('a', 101) }, Arm with { Condition = "" }, Arm with { Condition = new('a', 301) },
            Arm with { Source = "" }, Arm with { Source = "a\nb" }, Arm with { Source = new('a', 301) }, Arm with { Region = null! }, Arm with { Condition = null! }, Arm with { Source = null! } })
            Assert.Equal("invalid_generation_initial_injury", await Save(Hurt(wrong)));
        Assert.Equal("invalid_generation_initial_injury", await Save(Hurt()));
        Assert.Equal("invalid_generation_initial_injury", await Save(Hurt(Arm, Arm with { Source = "Outra" })));
        Assert.Equal("invalid_generation_initial_injury", await Save(new(new(1, "Fonte"), Injuries: [Arm with { Source = "" }])));
        Assert.Equal("invalid_generation_initial_deficit", await Save(new(new(0, "Fonte"), Injuries: [Arm])));
        GenerationQuickInitialInjury[] many = [.. Enumerable.Range(0, 11).Select(index => Arm with { Region = $"região {index}" })];
        Assert.Equal("invalid_generation_initial_injury", await Save(Hurt(many)));
        Assert.Null(await Save(Hurt(many[..10])));
    }
}
