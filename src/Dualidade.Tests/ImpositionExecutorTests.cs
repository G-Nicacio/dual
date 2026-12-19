using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

public sealed partial class TechniqueOriginTests
{
    private static ManifestationDefinition ImpositionDefinition(decimal? seconds = null) => Innate("imposition") with
    {
        Category = ManifestationCategory.Expansion,
        Activation = new(ActivationKind.Active, ActionCost: "movement"),
        Duration = seconds is null ? new(Unit: "manual") : new(Seconds: seconds),
        EnergyPolicyIds = ["imposition-pay"]
    };
    private static EnergyPolicy ImpositionPolicy() => new("imposition-pay", "Fixture", "1", EnergyCategory.Conventional, 20,
        SurchargeApplies: false, IgnoreLimit: true, Source: "Fixture", ManifestationId: "imposition");
    private static CampaignState ImpositionFixture(int attempts = 0, decimal energy = 1000, decimal? seconds = null)
    {
        var state = ReleaseFixture(energy: energy, extra: [ImpositionDefinition(seconds), Innate(), RelicDefinition()]);
        var sheet = CombatEngineTests.Character(state, A);
        return state with
        {
            Characters = state.Characters.Select(c => c.Id != A ? c : c with
            {
                Sheet = sheet with
                { Resources = sheet.Resources! with { Policies = [.. sheet.Resources!.Policies ?? [], ImpositionPolicy()], Imposition = attempts == 0 ? null : new(Attempts: attempts) } }
            }).ToList()
        };
    }
    private static AssetChange Impose(CampaignState state) => new(AssetAction.ActivateImposition, Id: "imposition-instance", Reason: "Fixture",
        CharacterId: A, DefinitionId: "imposition", DefinitionVersion: "1", ScopeId: CombatEngineTests.Encounter(state).ScopeId);
    private static ImpositionState Neurology(CampaignState state, Guid? actor = null) => CombatEngineTests.Character(state, actor ?? A).Resources!.Imposition!;
    private static CampaignState ImpositionEnd(CampaignState state) => Apply(state, new(AssetAction.EndManifestation, Id: "imposition-instance"));
    private static AssetChange InnateUse(CampaignState state) => Use("innate-instance", "innate", A) with { ScopeId = CombatEngineTests.Encounter(state).ScopeId };

    [Fact]
    public void ImpositionSuccessSpendsMovementAfterOtherActionsAndStartsCooldownOnlyOnEnd()
    {
        var state = ImpositionFixture();
        var encounter = CombatEngineTests.Encounter(state);
        state = state with { Encounters = [encounter with { Turn = encounter.Turn! with { MainAvailable = false, BonusAvailable = false } }] };
        var stable = JsonSerializer.Serialize(state);
        var active = Apply(state, Impose(state));
        var turn = CombatEngineTests.Encounter(active).Turn!;
        Assert.Equal(A, turn.CharacterId);
        Assert.False(turn.MainAvailable); Assert.False(turn.BonusAvailable);
        Assert.Equal(0m, turn.MovementRemaining);
        Assert.Equal(980m, CombatEngineTests.Character(active, A).CurrentEnergy);
        var status = Neurology(active);
        Assert.Equal(1, status.Attempts); Assert.Equal("imposition-instance", status.ActiveInstanceId);
        Assert.Equal(2m, status.ActiveCooldownRounds); Assert.Null(status.CooldownUntil); Assert.Null(status.InjuryId);
        Assert.Equal("imposition_already_active", AssetEngine.Apply(active, Guid.NewGuid(), Impose(active) with { Id = "another" }).Error);
        Assert.Equal(stable, JsonSerializer.Serialize(state));
        active = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(active))!;
        var ended = ImpositionEnd(active);
        Assert.Equal((ended.Timeline?.Seconds ?? 0) + 20, Neurology(ended).CooldownUntil);
        Assert.Null(Neurology(ended).ActiveInstanceId);
        Assert.Equal("imposition_neurological_block", AssetEngine.Apply(ended, Guid.NewGuid(), InnateUse(ended)).Error);
        var relic = Use("relic-instance", "relic-use", A, "bond") with { ScopeId = encounter.ScopeId };
        Assert.True(AssetEngine.Apply(ended, Guid.NewGuid(), relic).IsSuccess);
        var later = ResourceTime.Advance(ended, Neurology(ended).CooldownUntil!.Value, Guid.NewGuid());
        Assert.True(later.IsSuccess, later.Error);
        Assert.True(AssetEngine.Apply(later.Value!, Guid.NewGuid(), InnateUse(later.Value!)).IsSuccess);
        Assert.Equal(1, Neurology(later.Value!).Attempts);
    }

    [Fact]
    public void ImpositionGuaranteedInjuryPaysAndEndsTurnWithoutOpeningOrSealingRelic()
    {
        var state = ImpositionFixture(attempts: 6);
        var stable = JsonSerializer.Serialize(state);
        var cursor = CombatEngineTests.Encounter(state).RandomCursor;
        var failed = Apply(state, Impose(state));
        var sheet = CombatEngineTests.Character(failed, A);
        var status = Neurology(failed);
        Assert.Equal(980m, sheet.CurrentEnergy); Assert.Equal(7, status.Attempts);
        Assert.Equal(1280m, status.CooldownUntil); Assert.Null(status.ActiveInstanceId);
        Assert.True(status.LastAttempt!.Injured); Assert.Null(status.LastAttempt!.Percentile);
        Assert.Equal(status.InjuryId, Assert.Single(sheet.Resources!.Health!.Injuries!).Id);
        Assert.Empty(failed.Assets!.Instances ?? []);
        Assert.Equal(B, CombatEngineTests.Encounter(failed).Turn!.CharacterId);
        Assert.Equal(cursor, CombatEngineTests.Encounter(failed).RandomCursor);
        Assert.Contains(CombatEngineTests.Encounter(failed).Events!, e => e.Kind == "turn_ended" && e.ActorId == A);
        Assert.Equal("imposition_neurological_block", AssetEngine.Apply(failed, Guid.NewGuid(), InnateUse(failed)).Error);
        failed = CombatEngineTests.Do(failed, new(CombatAction.EndTurn, ActorId: B));
        Assert.Equal(A, CombatEngineTests.Encounter(failed).Turn!.CharacterId);
        var released = Apply(failed, OpenRelease(failed));
        Assert.Equal(960m, CombatEngineTests.Character(released, A).CurrentEnergy);
        Assert.True(Assert.Single(released.Assets!.Bonds!).Release);
        Assert.Equal(status, Neurology(released));
        Assert.Equal(stable, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void ImpositionRiskDrawIsDeterministicAndInvalidAttemptDoesNotSpend()
    {
        var state = ImpositionFixture(attempts: 1);
        var encounter = CombatEngineTests.Encounter(state);
        var seed = Enumerable.Range(0, 1000).Select(i => "imposition-fixture-" + i)
            .First(s => new CombatDice(s, encounter.RandomCursor).Draw(100) <= 5);
        state = state with { Encounters = [encounter with { Seed = seed }] };
        var stable = JsonSerializer.Serialize(state);
        var id = Guid.NewGuid();
        var first = AssetEngine.Apply(state, id, Impose(state));
        var second = AssetEngine.Apply(state, id, Impose(state));
        Assert.True(first.IsSuccess, first.Error); Assert.True(second.IsSuccess, second.Error);
        Assert.Equal(JsonSerializer.Serialize(first.Value), JsonSerializer.Serialize(second.Value));
        Assert.InRange(Neurology(first.Value!).LastAttempt!.Percentile!.Value, 1, 5);
        Assert.Equal(encounter.RandomCursor + 1, CombatEngineTests.Encounter(first.Value!).RandomCursor);
        Assert.Equal(stable, JsonSerializer.Serialize(state));
        var empty = ImpositionFixture(attempts: 1, energy: 0);
        var before = JsonSerializer.Serialize(empty);
        Assert.Equal("insufficient_energy", AssetEngine.Apply(empty, id, Impose(empty)).Error);
        Assert.Equal(before, JsonSerializer.Serialize(empty));
    }

    [Fact]
    public void ImpositionTimedExpiryStartsCooldownAtActualExpiry()
    {
        var state = ImpositionFixture(seconds: 15);
        var active = Apply(state, Impose(state));
        Assert.Single(active.Timeline!.Effects!);
        var result = ResourceTime.Advance(active, 35, Guid.NewGuid());
        Assert.True(result.IsSuccess, result.Error);
        var ended = result.Value!;
        Assert.Equal(InstanceStatus.Ended, Assert.Single(ended.Assets!.Instances!).Status);
        Assert.Equal(15m, Assert.Single(ended.Assets.Instances!).End);
        Assert.Equal(35m, Neurology(ended).CooldownUntil);
        Assert.Empty(ended.Timeline!.Effects!);
        Assert.True(AssetEngine.Apply(ended, Guid.NewGuid(), InnateUse(ended)).IsSuccess);
    }

    [Fact]
    public void ImpositionLongRestResetsCountButNeverHealsInjuryAndCannotBeConfigured()
    {
        var state = ImpositionFixture(attempts: 6);
        var failed = Apply(state, Impose(state));
        var outside = CombatEngineTests.Do(failed, new(CombatAction.End));
        var original = Neurology(outside);
        var before = JsonSerializer.Serialize(outside);
        var forged = ResourceEngine.Apply(outside, Guid.NewGuid(), A, new(ResourceAction.Configure,
            Configuration: new(Imposition: new()), Reason: "Fixture"));
        Assert.Equal("invalid_resource_configuration", forged.Error);
        Assert.Equal(before, JsonSerializer.Serialize(outside));
        CampaignState RestFor(CampaignState state, decimal seconds, RestEligibility eligibility)
        {
            var r = ResourceEngine.Apply(state, Guid.NewGuid(), null, new(ResourceAction.Rest, Reason: "Fixture",
                Rest: new(seconds, [new(A, [new(0, seconds, ActivityKind.Sleep)], Eligibility: eligibility, ApprovalReason: "Fixture")])));
            Assert.True(r.IsSuccess, r.Error); return r.Value!;
        }
        var shortRest = RestFor(outside, 3600, RestEligibility.Short);
        Assert.Equal(original, Neurology(shortRest));
        var longRest = RestFor(shortRest, 28800, RestEligibility.Long);
        Assert.Equal(original with { Attempts = 0 }, Neurology(longRest));
        Assert.True(ImpositionRules.Blocked(longRest, A, Innate()));
        Assert.False(ImpositionRules.Blocked(longRest, A, RelicDefinition()));
        Assert.NotNull(EnergyRules.Project(CombatEngineTests.Character(longRest, A), true).Private!.Imposition);
        Assert.Null(EnergyRules.Project(CombatEngineTests.Character(longRest, A), false).Private);
    }

    [Fact]
    public async Task ImpositionPersistsExactlyOnceWithRealDatabase()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"imposition-gm-{Guid.NewGuid():N}@dualidade.test", "GM", "fixture_password_only_42!");
        var player = await accounts.Provision($"imposition-player-{Guid.NewGuid():N}@dualidade.test", "Jogador", "fixture_password_only_42!");
        var store = new CampaignStore(db);
        var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Fixture de Imposição", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<CampaignAck> Execute(CampaignAction action, Guid? target = null, SheetChange? sheet = null,
            ResourceChange? resource = null, AssetChange? asset = null, CombatChange? combat = null, Guid? user = null, string? email = null)
        {
            var result = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, action,
                Name: "Fixture", TargetId: target, SheetChange: sheet, ResourceChange: resource, AssetChange: asset,
                CombatChange: combat, UserId: user, Email: email));
            Assert.True(result.IsSuccess, result.Error); return result.Value!;
        }
        var a = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        var b = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        foreach (var actor in new[] { a, b })
        {
            await Execute(CampaignAction.ChangeSheet, actor, sheet: new(SheetAction.Initialize));
            await Execute(CampaignAction.ChangeSheet, actor, sheet: new(SheetAction.Configure, Secrets: new(EnergyStock: 100000),
                Attributes: CombatEngineTests.Sheet().Attributes, Reason: "Fixture"));
            await Execute(CampaignAction.ChangeSheet, actor, sheet: new(SheetAction.SetResourceSnapshot,
                CurrentHp: CombatEngineTests.Sheet().CurrentHp, CurrentEnergy: 1000, Reason: "Fixture"));
            await Execute(CampaignAction.Resources, actor, resource: new(ResourceAction.Initialize,
                Configuration: new(ControlLevel: 4, Policies: actor == a ? [ImpositionPolicy()] : []), Reason: "Fixture"));
        }
        foreach (var change in Setup(a)) await Execute(CampaignAction.Assets, asset: change with { Reason = "Fixture" });
        await Execute(CampaignAction.Assets, asset: Import(ImpositionDefinition()));
        var invite = await Execute(CampaignAction.CreateInvite, email: player.Email);
        Assert.True((await service.Execute(campaign, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.ProtectedInviteCode))).IsSuccess);
        await Execute(CampaignAction.AssignCharacter, a, user: player.Id);
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Create, Name: "Fixture", Reason: "Fixture",
            Profiles: [CombatEngineTests.Profile(a), CombatEngineTests.Profile(b, x: 1)]));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Start, Reason: "Fixture",
            PhysicalRolls: new[] { a, b }.Order().Select(actor => new DiceRoll(20, actor == a ? 20 : 1)).ToArray()));
        var before = await Read(); var stable = JsonSerializer.Serialize(before);
        var changeInput = Impose(before) with { CharacterId = a };
        var command = new CampaignCommand(Guid.NewGuid(), before.Revision, CampaignAction.Assets, TargetId: a, AssetChange: changeInput);
        Assert.Equal("forbidden", (await service.PreviewAssets(campaign, player, command)).Error);
        Assert.Equal("forbidden", (await service.Execute(campaign, player, command)).Error);
        Assert.True((await service.PreviewAssets(campaign, gm, command)).IsSuccess);
        Assert.Equal(stable, JsonSerializer.Serialize(await Read()));
        await using (var reject = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_imposition_reject CHECK(false) NOT VALID"))
            await reject.ExecuteNonQueryAsync();
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, gm, command));
            Assert.Equal(stable, JsonSerializer.Serialize(await Read()));
        }
        finally
        {
            await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_imposition_reject");
            await remove.ExecuteNonQueryAsync();
        }
        var replays = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(campaign, gm, command)));
        Assert.All(replays, r => Assert.True(r.IsSuccess, r.Error));
        var active = await Read();
        Assert.Equal(before.Revision + 1, active.Revision);
        Assert.Equal(980m, CombatEngineTests.Character(active, a).CurrentEnergy);
        Assert.Equal(1, Neurology(active, a).Attempts);
        Assert.Equal(command.CommandId, Neurology(active, a).LastAttempt!.CommandId);
        Assert.Single(active.Assets!.Instances!);
        await Execute(CampaignAction.Assets, asset: new(AssetAction.EndManifestation, Id: "imposition-instance", Reason: "Fixture"));
        var ended = await Read();
        Assert.Equal(20m, Neurology(ended, a).CooldownUntil);
        Assert.True((await service.Execute(campaign, gm, command)).IsSuccess);
        Assert.Equal(JsonSerializer.Serialize(ended), JsonSerializer.Serialize(await Read()));
    }
}
