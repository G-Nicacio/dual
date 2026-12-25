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
        await f.Master(Create(new(MasteryLearningUnit.RawExperience, 3000))); Assert.Equal(new(MasteryLearningUnit.RawExperience, 3000), (await f.Read()).Encounters!.Single().Reward);
    }
}
