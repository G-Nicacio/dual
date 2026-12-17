using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed partial class ManifestationTransactionTests
{
    private sealed class Codec : IInviteCodec
    {
        public string Protect(string code) => code;
        public string Unprotect(string code) => code;
    }

    private sealed record Fixture(NpgsqlDataSource Db, CampaignStore Store, CampaignService Service,
        UserIdentity Master, UserIdentity Player, Guid Campaign, Guid Caster)
    {
        public async Task<CampaignState> Read()
        {
            await using var tx = await Store.Begin(Campaign, default);
            return tx.State;
        }

        public async Task<CampaignAck> Execute(CampaignAction action, Guid? target = null, Guid? user = null,
            SheetChange? sheet = null, ResourceChange? resource = null, AssetChange? asset = null, string? email = null)
        {
            var result = await Service.Execute(Campaign, Master, new(Guid.NewGuid(), (await Read()).Revision, action,
                TargetId: target, UserId: user, Name: "Fixture", SheetChange: sheet, ResourceChange: resource, AssetChange: asset, Email: email));
            Assert.True(result.IsSuccess, result.Error);
            return result.Value!;
        }

        public AssetChange Activation(string id) => new(AssetAction.RecordManifestation, Id: id,
            CharacterId: Caster, DefinitionId: "fixture", ScopeId: "scope", Reason: "Fixture");

        public async Task AssertRecords(Guid command, long expected)
        {
            await using var query = Db.CreateCommand("""
                SELECT (SELECT count(*) FROM campaign_receipts WHERE campaign_id=$1 AND command_id=$2),
                       (SELECT count(*) FROM campaign_events WHERE campaign_id=$1 AND command_id=$2),
                       (SELECT count(*) FROM campaign_outbox o JOIN campaign_events e ON e.event_id=o.event_id
                        WHERE o.campaign_id=$1 AND e.command_id=$2)
                """);
            query.Parameters.AddWithValue(Campaign);
            query.Parameters.AddWithValue(command);
            await using var reader = await query.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal(expected, reader.GetInt64(0));
            Assert.Equal(expected, reader.GetInt64(1));
            Assert.Equal(expected, reader.GetInt64(2));
        }
    }

    private static EnergyPolicy Policy(string id, decimal cost, bool maintenance = false) => new(id, id, "test-1",
        EnergyCategory.Conventional, cost, SurchargeApplies: false, Maintenance: maintenance, Source: "RESERVED_L01_FIXTURE", ManifestationId: "fixture");

    private static async Task<Fixture> Create(NpgsqlDataSource db, StructuredEffect[]? effects = null)
    {
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"manifestation-gm-{Guid.NewGuid():N}@dualidade.test", "Mestre sintético", "fixture_password_only_42!");
        var player = await accounts.Provision($"manifestation-a-{Guid.NewGuid():N}@dualidade.test", "Jogador sintético", "fixture_password_only_42!");
        var store = new CampaignStore(db);
        var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Fixture de manifestação", default);
        var f = new Fixture(db, store, service, gm, player, campaign, Guid.Empty);
        var invite = await f.Execute(CampaignAction.CreateInvite, email: player.Email);
        Assert.True((await service.Execute(campaign, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.ProtectedInviteCode))).IsSuccess);
        var caster = (await f.Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        f = f with { Caster = caster };
        await f.Execute(CampaignAction.AssignCharacter, caster, player.Id);
        await f.Execute(CampaignAction.ChangeSheet, caster, sheet: new(SheetAction.Initialize));
        await f.Execute(CampaignAction.ChangeSheet, caster, sheet: new(SheetAction.Configure, Secrets: new(EnergyStock: 10000), Reason: "Fixture"));
        await f.Execute(CampaignAction.ChangeSheet, caster, sheet: new(SheetAction.SetResourceSnapshot, CurrentHp: 23, CurrentEnergy: 100, Reason: "Fixture"));
        await f.Execute(CampaignAction.Resources, caster, resource: new(ResourceAction.Initialize,
            Configuration: new(ControlLevel: 4, Policies: [Policy("activate", 20), Policy("upkeep", 10, true)]), Reason: "Fixture"));
        var definition = new ManifestationDefinition("fixture", "test-1", "Fixture", "Fixture", "Fixture", ManifestationCategory.Special,
            new(EntityKind.Character), new([], Eligible: true, Known: true), new(ActivationKind.Active), new(), new(Seconds: 20, Unit: "seconds"),
            effects ?? [], "RESERVED_L01_FIXTURE", true, EnergyPolicyIds: ["activate"], MaintenancePolicyIds: ["upkeep"]);
        await f.Execute(CampaignAction.Assets, asset: new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [definition]), Reason: "Fixture"));
        await f.Execute(CampaignAction.Assets, asset: new(AssetAction.StartScope, Id: "scope", Reason: "Fixture"));
        return f;
    }

    private static string Snapshot(CampaignState state) => JsonSerializer.Serialize(state);
    private static decimal? Balance(CampaignState state) => state.Characters.Single().Sheet!.CurrentEnergy;
    private static ManifestationInstance Instance(CampaignState state) => Assert.Single(state.Assets!.Instances!);

    private static async Task RejectOutbox(Fixture f, CampaignCommand input, string before)
    {
        await using (var fail = f.Db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_manifestation_reject CHECK(false) NOT VALID"))
            await fail.ExecuteNonQueryAsync();
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => f.Service.Execute(f.Campaign, f.Master, input));
            Assert.Equal(before, Snapshot(await f.Read()));
            await f.AssertRecords(input.CommandId, 0);
        }
        finally
        {
            await using var remove = f.Db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_manifestation_reject");
            await remove.ExecuteNonQueryAsync();
        }
    }

    [PostgresFact]
    public async Task ManualActivationPreviewRollbackAndConcurrentConfirmationPersistExactlyOneTraceAndCharge()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        var f = await Create(db);
        var state = await f.Read();
        var before = Snapshot(state);
        var input = new CampaignCommand(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
            TargetId: f.Caster, AssetChange: f.Activation("instance"));
        var preview = await f.Service.PreviewAssets(f.Campaign, f.Master, input);
        Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(80m, preview.Value!.Characters.Single().Sheet!.CurrentEnergy);
        Assert.Equal(input.CommandId, Assert.Single(preview.Value.Assets!.Private!.Instances!).ActivationTrace!.CommandId);
        Assert.Equal(before, Snapshot(await f.Read()));
        Assert.Equal("forbidden", (await f.Service.PreviewAssets(f.Campaign, f.Player, input)).Error);
        Assert.Equal("forbidden", (await f.Service.Execute(f.Campaign, f.Player, input)).Error);
        await RejectOutbox(f, input, before);

        // Duas confirmações diferentes a partir da mesma revisão; somente uma vence.
        var competing = input with { CommandId = Guid.NewGuid(), AssetChange = f.Activation("competitor") };
        var race = await Task.WhenAll(f.Service.Execute(f.Campaign, f.Master, input), f.Service.Execute(f.Campaign, f.Master, competing));
        Assert.Single(race, r => r.IsSuccess);
        Assert.Single(race, r => r.Error == "stale_revision");
        var winner = race[0].IsSuccess ? input : competing;
        var loser = race[0].IsSuccess ? competing : input;
        var repeated = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => f.Service.Execute(f.Campaign, f.Master, winner)));
        Assert.All(repeated, r => Assert.True(r.IsSuccess, r.Error));
        state = await f.Read();
        Assert.Equal(input.ExpectedRevision + 1, state.Revision);
        Assert.Equal(80m, Balance(state));
        var instance = Instance(state);
        Assert.Equal(winner.AssetChange!.Id, instance.Id);
        Assert.Equal(winner.CommandId, instance.ActivationTrace!.CommandId);
        Assert.Equal(input.ExpectedRevision, instance.ActivationTrace.BaseRevision);
        Assert.Equal(f.Campaign, instance.ActivationTrace.CampaignId);
        Assert.Equal(20m, instance.OwnCostPaid);
        Assert.Single(state.Assets!.History!, h => h.CommandId == winner.CommandId);
        await f.AssertRecords(winner.CommandId, 1);
        await f.AssertRecords(loser.CommandId, 0);
        var stable = Snapshot(state);
        Assert.Equal("idempotency_conflict", (await f.Service.Execute(f.Campaign, f.Master, winner with { AssetChange = f.Activation("altered") })).Error);
        Assert.Equal(stable, Snapshot(await f.Read()));
        var player = await f.Store.WithProjection(f.Campaign, f.Player.Id, v => Task.FromResult(v), default);
        Assert.NotNull(player);
        Assert.Null(player.Assets!.Private);
        Assert.Empty(player.Assets.Instances);
        Assert.DoesNotContain("RESERVED_L01_FIXTURE", JsonSerializer.Serialize(player));
    }

    [PostgresFact]
    public async Task PersistedSyntheticScheduleUsesExistingClockTransactionWithoutDoubleMaintenanceOrExpiry()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        var f = await Create(db);
        var initial = await f.Read();
        var activationId = Guid.NewGuid();
        var prepared = ManifestationScheduleRules.Prepare(initial, initial.Revision, activationId, f.Activation("scheduled"), 5, 5);
        Assert.True(prepared.IsSuccess, prepared.Error);
        // Fixture de integração exclusivamente no banco descartável: o adaptador de ativação
        // automática ainda não é um comando de produção. Exercitar somente o relógio real.
        await using (var seed = db.CreateCommand("UPDATE app_campaigns SET state=$1::jsonb WHERE id=$2"))
        {
            seed.Parameters.AddWithValue(Snapshot(prepared.Value!));
            seed.Parameters.AddWithValue(f.Campaign);
            Assert.Equal(1, await seed.ExecuteNonQueryAsync());
        }
        var state = await f.Read();
        Assert.Equal(80m, Balance(state));
        Assert.Equal(activationId, Instance(state).ActivationTrace!.CommandId);
        Assert.Equal(5m, Assert.Single(state.Timeline!.Effects!).NextMaintenanceAt);
        var before = Snapshot(state);
        var advance = new CampaignCommand(Guid.NewGuid(), state.Revision, CampaignAction.Resources,
            ResourceChange: new(ResourceAction.AdvanceTime, Seconds: 5, Reason: "Fixture"));
        var preview = await f.Service.PreviewResources(f.Campaign, f.Master, advance);
        Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(70m, preview.Value!.Characters.Single().Sheet!.CurrentEnergy);
        Assert.Equal(before, Snapshot(await f.Read()));
        Assert.Equal("forbidden", (await f.Service.Execute(f.Campaign, f.Player, advance)).Error);
        await RejectOutbox(f, advance, before);
        var repeated = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => f.Service.Execute(f.Campaign, f.Master, advance)));
        Assert.All(repeated, r => Assert.True(r.IsSuccess, r.Error));
        state = await f.Read();
        Assert.Equal(advance.ExpectedRevision + 1, state.Revision);
        Assert.Equal(70m, Balance(state));
        Assert.Equal(5m, state.Timeline!.Seconds);
        Assert.Equal(10m, Assert.Single(state.Timeline.Effects!).NextMaintenanceAt);
        await f.AssertRecords(advance.CommandId, 1);
        Assert.Equal("stale_revision", (await f.Service.Execute(f.Campaign, f.Master, advance with { CommandId = Guid.NewGuid() })).Error);
        var expire = new CampaignCommand(Guid.NewGuid(), state.Revision, CampaignAction.Resources,
            ResourceChange: new(ResourceAction.AdvanceTime, Seconds: 15, Reason: "Fixture"));
        var result = await f.Service.Execute(f.Campaign, f.Master, expire);
        Assert.True(result.IsSuccess, result.Error);
        Assert.True((await f.Service.Execute(f.Campaign, f.Master, expire)).IsSuccess);
        state = await f.Read();
        Assert.Equal(50m, Balance(state));
        Assert.Equal(20m, state.Timeline!.Seconds);
        Assert.Empty(state.Timeline.Effects!);
        Assert.Equal(InstanceStatus.Ended, Instance(state).Status);
        Assert.Equal(20m, Instance(state).End);
        Assert.Equal(activationId, Instance(state).ActivationTrace!.CommandId);
        Assert.Equal(10m, Instance(state).Schedule!.MaintenancePolicy!.ReferenceCost);
        await f.AssertRecords(expire.CommandId, 1);
        var player = await f.Store.WithProjection(f.Campaign, f.Player.Id, v => Task.FromResult(v), default);
        Assert.NotNull(player);
        Assert.Null(player.Timeline!.Private);
        Assert.Null(player.Assets!.Private);
        Assert.DoesNotContain("RESERVED_L01_FIXTURE", JsonSerializer.Serialize(player));
    }

    [Fact]
    public void OptionalImmediateTargetsDoNotChangeLegacyCommandFingerprintShape()
    {
        var legacy = new AssetChange(AssetAction.RecordManifestation, Id: "legacy", Reason: "Fixture");
        var json = JsonSerializer.Serialize(legacy);
        Assert.DoesNotContain("ImmediateTargets", json);
        Assert.Equal(json, JsonSerializer.Serialize(JsonSerializer.Deserialize<AssetChange>(json)));
        Assert.Equal(json, JsonSerializer.Serialize(legacy with { ImmediateTargets = null }));
        Assert.NotEqual(json, JsonSerializer.Serialize(legacy with { ImmediateTargets = [] }));
    }

    [PostgresFact]
    public async Task ExplicitImmediateResolutionCommitsPaymentAndEffectsOnceAcrossCharacters()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        var f = await Create(db, [new(0, EffectOperation.Damage, "always", "Fixture", 3), new(1, EffectOperation.Energy, "always", "Fixture", -5)]);
        var target = (await f.Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        await f.Execute(CampaignAction.AssignCharacter, target, f.Player.Id);
        await f.Execute(CampaignAction.ChangeSheet, target, sheet: new(SheetAction.Initialize));
        await f.Execute(CampaignAction.ChangeSheet, target, sheet: new(SheetAction.Configure, Secrets: new(EnergyStock: 10000), Reason: "Fixture"));
        await f.Execute(CampaignAction.ChangeSheet, target, sheet: new(SheetAction.SetResourceSnapshot, CurrentHp: 23, CurrentEnergy: 100, Reason: "Fixture"));
        await f.Execute(CampaignAction.Resources, target, resource: new(ResourceAction.Initialize,
            Configuration: new(ControlLevel: 4), Reason: "Fixture"));
        var initial = await f.Read();
        var before = Snapshot(initial);
        var change = f.Activation("composed") with
        {
            Action = AssetAction.ResolveManifestationImmediate,
            Targets = [target],
            ImmediateTargets = [new(0, target), new(1, target)]
        };
        var input = new CampaignCommand(Guid.NewGuid(), initial.Revision, CampaignAction.Assets, TargetId: f.Caster, AssetChange: change);
        var preview = await f.Service.PreviewAssets(f.Campaign, f.Master, input);
        Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(80m, preview.Value!.Characters.Single(c => c.Id == f.Caster).Sheet!.CurrentEnergy);
        Assert.Equal(20m, preview.Value!.Characters.Single(c => c.Id == target).Sheet!.CurrentHp);
        Assert.Equal(95m, preview.Value!.Characters.Single(c => c.Id == target).Sheet!.CurrentEnergy);
        Assert.Equal(before, Snapshot(await f.Read()));
        Assert.Equal("forbidden", (await f.Service.PreviewAssets(f.Campaign, f.Player, input)).Error);
        Assert.Equal("forbidden", (await f.Service.Execute(f.Campaign, f.Player, input)).Error);
        var wrongCaster = input with { TargetId = target };
        Assert.Equal("invalid_asset_command", (await f.Service.PreviewAssets(f.Campaign, f.Master, wrongCaster)).Error);
        Assert.Equal("invalid_asset_command", (await f.Service.Execute(f.Campaign, f.Master, wrongCaster)).Error);
        var forged = input with { AssetChange = change with { Amount = 999 } };
        Assert.Equal("invalid_manifestation_commit", (await f.Service.PreviewAssets(f.Campaign, f.Master, forged)).Error);
        Assert.Equal("invalid_manifestation_commit", (await f.Service.Execute(f.Campaign, f.Master, forged)).Error);
        await RejectOutbox(f, input, before);
        var competing = input with { CommandId = Guid.NewGuid(), AssetChange = change with { Id = "competitor" } };
        var race = await Task.WhenAll(f.Service.Execute(f.Campaign, f.Master, input), f.Service.Execute(f.Campaign, f.Master, competing));
        Assert.Single(race, r => r.IsSuccess);
        Assert.Single(race, r => r.Error == "stale_revision");
        var winner = race[0].IsSuccess ? input : competing;
        var loser = race[0].IsSuccess ? competing : input;
        var replays = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => f.Service.Execute(f.Campaign, f.Master, winner)));
        Assert.All(replays, r => Assert.True(r.IsSuccess, r.Error));
        var after = await f.Read();
        Assert.Equal(initial.Revision + 1, after.Revision);
        Assert.Equal(80m, after.Characters.Single(c => c.Id == f.Caster).Sheet!.CurrentEnergy);
        Assert.Equal(20m, after.Characters.Single(c => c.Id == target).Sheet!.CurrentHp);
        Assert.Equal(95m, after.Characters.Single(c => c.Id == target).Sheet!.CurrentEnergy);
        foreach (var old in initial.Characters)
            Assert.Equal(old.Revision + 1, after.Characters.Single(c => c.Id == old.Id).Revision);
        var instance = Instance(after);
        Assert.Equal(winner.CommandId, instance.ActivationTrace!.CommandId);
        Assert.Equal(new[] { 0, 1 }, instance.AppliedEffectOrders);
        Assert.Equal(change.ImmediateTargets, instance.ImmediateTargets);
        Assert.Equal(3, after.Assets!.History!.Count(h => h.CommandId == winner.CommandId));
        Assert.Equal("ResolveManifestationImmediate", after.Audit.Last().Detail);
        await f.AssertRecords(winner.CommandId, 1);
        await f.AssertRecords(loser.CommandId, 0);
        Assert.Equal("idempotency_conflict", (await f.Service.Execute(f.Campaign, f.Master,
            winner with { AssetChange = winner.AssetChange! with { ImmediateTargets = [new(0, f.Caster), new(1, target)] } })).Error);
        Assert.Equal(Snapshot(after), Snapshot(await f.Read()));
        var player = await f.Store.WithProjection(f.Campaign, f.Player.Id, v => Task.FromResult(v), default);
        Assert.NotNull(player);
        Assert.Null(player.Assets!.Private);
        Assert.Empty(player.Assets.Instances);
        Assert.DoesNotContain("RESERVED_L01_FIXTURE", JsonSerializer.Serialize(player));
        Assert.DoesNotContain("ImmediateTargets", JsonSerializer.Serialize(player));
    }

    [PostgresFact]
    public async Task LateEffectFailureRejectsPreviewAndConfirmationWithoutPaymentDamageOrReceipt()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        var f = await Create(db, [new(0, EffectOperation.Damage, "always", "Fixture", 3), new(1, EffectOperation.Energy, "always", "Fixture", -81)]);
        var initial = await f.Read();
        var before = Snapshot(initial);
        var change = f.Activation("late-failure") with
        {
            Action = AssetAction.ResolveManifestationImmediate,
            ImmediateTargets = [new(0, f.Caster), new(1, f.Caster)]
        };
        var input = new CampaignCommand(Guid.NewGuid(), initial.Revision, CampaignAction.Assets, TargetId: f.Caster, AssetChange: change);
        Assert.Equal("insufficient_energy", (await f.Service.PreviewAssets(f.Campaign, f.Master, input)).Error);
        Assert.Equal("insufficient_energy", (await f.Service.Execute(f.Campaign, f.Master, input)).Error);
        Assert.Equal("invalid_asset_command", (await f.Service.Execute(f.Campaign, f.Master,
            input with { AssetChange = change with { Action = AssetAction.RecordManifestation } })).Error);
        Assert.Equal(before, Snapshot(await f.Read()));
        await f.AssertRecords(input.CommandId, 0);
    }
}
