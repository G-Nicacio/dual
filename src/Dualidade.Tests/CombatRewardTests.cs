using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Npgsql;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class CombatRewardTests
{
    private static Result<CampaignState> Create(CombatReward? reward)
    {
        var s = Setup() with { Encounters = [], Assets = null };
        return CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.Create, Name: "Luta", Reason: "Fixture", Profiles: [Profile(A), Profile(B, x: 1)], Reward: reward));
    }

    [Theory]
    [InlineData(MasteryLearningUnit.PercentagePoints, "12.5")]
    [InlineData(MasteryLearningUnit.PercentagePoints, "250")]
    [InlineData(MasteryLearningUnit.RawExperience, "3000")]
    public void RewardIsKeptExactlyAsTheMasterWroteIt(MasteryLearningUnit unit, string amount)
    {
        var reward = new CombatReward(unit, decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture));
        var state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(Create(reward).Value!))!;
        Assert.Equal(reward, Encounter(state).Reward);
        state = Do(state, new(CombatAction.Start, PhysicalRolls: [new(20, 20), new(20, 1)])); Assert.Equal(reward, Encounter(state).Reward);
    }
    [Theory]
    [InlineData("0.1234567890123456789012345678")]
    [InlineData("9007199254740993")]
    [InlineData("79228162514264337593543950335")]
    [InlineData("12.50")]
    public void ExtremeAmountsKeepEveryDigitOnTheWireAndInStorage(string amount)
    {
        var reward = JsonSerializer.Deserialize<CombatReward>("{\"Unit\":0,\"Amount\":\"" + amount + "\"}")!; var saved = JsonSerializer.Serialize(reward);
        Assert.Contains("\"" + amount + "\"", saved); Assert.Equal(reward, JsonSerializer.Deserialize<CombatReward>(saved));
        // Número gravado pela primeira versão da F1 continua legível.
        Assert.Equal(reward, JsonSerializer.Deserialize<CombatReward>("{\"Unit\":0,\"Amount\":" + amount + "}"));
    }
    [Theory]
    [InlineData("1e-7", "0.0000001")]
    [InlineData("1.5e+21", "1500000000000000000000")]
    [InlineData("1.50E2", "150")]
    [InlineData("0e99999999999999999999", "0")]
    [InlineData("1e-29", null)]
    [InlineData("1.23456789012345678e-20", null)]
    [InlineData("1e29", null)]
    [InlineData("1e99999999999999999999", null)]
    public void OldNumericFormIsReadWithExponentOrRefusedNeverRounded(string amount, string? expected)
    {
        CombatReward Read() => JsonSerializer.Deserialize<CombatReward>("{\"Unit\":0,\"Amount\":" + amount + "}")!;
        if (expected is null) Assert.Throws<JsonException>(() => Read());
        else Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), Read().Amount);
    }
    [Theory]
    [InlineData("0.12345678901234567890123456789")]
    [InlineData("79228162514264337593543950336")]
    [InlineData("12345678901234567890.1234567890123")]
    [InlineData("1e3")]
    [InlineData("12,5")]
    [InlineData("")]
    public void AmountThatWouldChangeIsRefusedInsteadOfRounded(string amount) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<CombatReward>("{\"Unit\":0,\"Amount\":\"" + amount + "\"}"));
    [Fact]
    public void AbsentIsNotZeroAndInvalidOrLateRewardsAreRefused()
    {
        var none = Create(null).Value!; Assert.Null(Encounter(none).Reward); Assert.DoesNotContain("Reward", JsonSerializer.Serialize(none));
        foreach (var reward in new CombatReward[] { new(MasteryLearningUnit.PercentagePoints, 0), new(MasteryLearningUnit.RawExperience, -1), new((MasteryLearningUnit)9, 10) })
            Assert.Equal("invalid_combat_reward", Create(reward).Error);
        // Só na criação: nenhum outro comando define ou troca a recompensa.
        foreach (var action in Enum.GetValues<CombatAction>().Where(a => a != CombatAction.Create))
            Assert.Equal("invalid_combat_reward", CombatEngine.Validate(none, new(action, Reason: "Fixture", ActorId: A, Reward: new(MasteryLearningUnit.PercentagePoints, 10))).Error);
    }
}
public sealed partial class StabilityTests
{
    // A primeira F1 gravava o valor como número, e o recibo guarda o hash desse JSON. O texto aqui é montado à mão,
    // e não pela aplicação, para reproduzir o recibo como ele ficou no banco.
    [PostgresFact]
    public async Task ReceiptFromTheNumericFormatStillAnswersAndNothingElsePasses()
    {
        foreach (var amount in new[] { "12.5", "12.50", "0.1234567890123456789012345678" }) await CheckNumericReceipt(amount);
    }
    private static async Task CheckNumericReceipt(string amount)
    {
        await using var f = await Mesa.Create(); Guid[] ids = [await f.Character("Um"), await f.Character("Dois")];
        var value = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture); var reward = new CombatReward(MasteryLearningUnit.PercentagePoints, value);
        var create = Command(CampaignAction.Combat) with { ExpectedRevision = (await f.Read()).Revision, CombatChange = new(CombatAction.Create, Reason: "F", Name: "Duelo", Profiles: ids.Select((id, i) => Profile(id, x: i)).ToArray(), Reward: reward) };
        var ack = await f.As(f.Gm, create);
        var current = JsonSerializer.Serialize(create); var historical = current.Replace("\"Amount\":\"" + amount + "\"", "\"Amount\":" + amount, StringComparison.Ordinal); Assert.NotEqual(current, historical);
        await SetReceipt(f, create.CommandId, historical); var before = JsonSerializer.Serialize(await f.Read());

        // O pedido repetido chega como número (tela antiga) ou como texto (tela nova): é o mesmo comando.
        foreach (var json in new[] { historical, current })
            Assert.Equal(ack, await f.As(f.Gm, JsonSerializer.Deserialize<CampaignCommand>(json)!));
        CampaignCommand With(CombatChange change) => create with { CombatChange = change }; var c = create.CombatChange!;
        foreach (var other in new[] { With(c with { Reward = reward with { Amount = value + 1 } }), With(c with { Reward = reward with { Unit = MasteryLearningUnit.RawExperience } }), With(c with { Reward = null }), With(c with { Name = "Outro" }) })
            Assert.Equal("idempotency_conflict", (await f.Service.Execute(f.Id, f.Gm, other)).Error);
        Assert.Equal(before, JsonSerializer.Serialize(await f.Read()));

        // O formato antigo só vale para a criação com recompensa: o mesmo encontro sem ela continua exigindo o recibo exato.
        await SetReceipt(f, create.CommandId, JsonSerializer.Serialize(With(c with { Reward = null })));
        Assert.Equal("idempotency_conflict", (await f.Service.Execute(f.Id, f.Gm, create)).Error);
    }

    private static async Task SetReceipt(Mesa f, Guid command, string json)
    {
        await using var update = f.Db.CreateCommand("UPDATE campaign_receipts SET receipt=jsonb_set(receipt,'{Fingerprint}',to_jsonb($1::text)) WHERE campaign_id=$2 AND actor_id=$3 AND command_id=$4");
        foreach (var value in new object[] { Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(json))), f.Id, f.Gm.Id, command }) update.Parameters.AddWithValue(value);
        Assert.Equal(1, await update.ExecuteNonQueryAsync());
    }

    [PostgresFact]
    public async Task RewardIsPrivateIdempotentCorrectableAndNeverPaid()
    {
        await using var f = await Mesa.Create(); var player = await f.Player();
        Guid[] ids = [await f.Character("Um"), await f.Character("Dois")];
        await f.Master(Command(CampaignAction.AssignCharacter, ids[0]) with { UserId = player.Id });
        await f.Master(Command(CampaignAction.ChangeSheet, ids[0]) with { SheetChange = new(SheetAction.GrantMastery, MasteryId: "long-blades", Rank: 1, Reason: "Fixture") });
        async Task<string> Masteries() => JsonSerializer.Serialize((await f.Read()).Characters.Select(c => c.Sheet!.Masteries)); var masteries = await Masteries();
        var reward = new CombatReward(MasteryLearningUnit.PercentagePoints, 12.5m);
        CampaignCommand Create(CombatReward? value) => Command(CampaignAction.Combat) with { CombatChange = new(CombatAction.Create, Reason: "F", Name: "Duelo", Profiles: ids.Select((id, i) => Profile(id, x: i)).ToArray(), Reward: value) };

        var create = Create(reward) with { ExpectedRevision = (await f.Read()).Revision };
        var preview = await f.Service.PreviewCombat(f.Id, f.Gm, create); Assert.True(preview.IsSuccess, preview.Error); Assert.Contains("12,5%", preview.Value!.Summary);
        Assert.Contains("não configurada", (await f.Service.PreviewCombat(f.Id, f.Gm, create with { CombatChange = create.CombatChange! with { Reward = null } })).Value!.Summary);
        Assert.Empty((await f.Read()).Encounters ?? []);
        var first = await f.As(f.Gm, create); var revision = (await f.Read()).Revision;
        Assert.Equal(first, await f.As(f.Gm, create)); Assert.Equal(revision, (await f.Read()).Revision); Assert.Equal(reward, (await f.Read()).Encounters!.Single().Reward);
        // O mesmo identificador com outro valor não troca a recompensa.
        Assert.Equal("idempotency_conflict", (await f.Service.Execute(f.Id, f.Gm, create with { CombatChange = create.CombatChange! with { Reward = reward with { Amount = 50 } } })).Error);

        Assert.Contains("Reward", JsonSerializer.Serialize(AccessPolicy.Project(await f.Read(), f.Gm.Id)));
        Assert.DoesNotContain("Reward", JsonSerializer.Serialize(AccessPolicy.Project(await f.Read(), player.Id)));
        var react = Command(CampaignAction.Combat, ids[0]) with { ExpectedRevision = CombatProjection.Revision(await f.Read(), player.Id, null), CombatChange = new(CombatAction.EndTurn, ActorId: ids[0], Reward: reward) };
        Assert.Equal("forbidden", (await f.Service.Execute(f.Id, player, react)).Error);

        Task<CampaignAck> Combat(CombatAction action) => f.Master(Command(CampaignAction.Combat) with { CombatChange = new(action, Reason: "F") });
        await Combat(CombatAction.Start); await Combat(CombatAction.End);
        var ended = (await f.Read()).Encounters!.Single(); Assert.True(ended.Ended); Assert.Equal(reward, ended.Reward);
        Assert.Equal(masteries, await Masteries()); // encerrar não paga

        // Corrigir para antes da criação leva o encontro e a recompensa embora.
        await f.Table(new(TableAction.Pause, "F")); var before = (await f.Service.TableCheckpoints(f.Id, f.Gm)).Value!.Single(c => c.Revision == create.ExpectedRevision);
        await f.Table(new(TableAction.Correct, "Encontro criado por engano", CheckpointRevision: before.Revision));
        Assert.Empty((await f.Read()).Encounters ?? []); await f.Table(new(TableAction.Resume, "F"));
        var extreme = new CombatReward(MasteryLearningUnit.RawExperience, 12345678901234567890.12345678m);
        await f.Master(Create(extreme)); Assert.Equal(extreme, (await f.Read()).Encounters!.Single().Reward);
    }
}
