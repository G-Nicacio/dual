using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class EnergyPolicyRevisionIdentityTests
{
    private static readonly Guid Character = Guid.NewGuid();

    private sealed class Codec : IInviteCodec
    {
        public string Protect(string code) => code;
        public string Unprotect(string code) => code;
    }

    private static SheetState Fixture()
    {
        var sheet = SheetRules.Create() with
        {
            Level = 1,
            Experience = SheetRules.ExperienceToReach(1),
            Secrets = new(EnergyStock: 100000),
            CurrentEnergy = 10000,
            CurrentHp = 23
        };
        sheet = sheet with
        {
            Attributes = sheet.Attributes
                .Select(a => a with { NaturalValue = 10, NaturalBudgetCost = 0 })
                .ToArray()
        };
        return sheet with
        {
            Resources = new(
                ControlOverride: 1,
                Health: HealthRules.Initialize(sheet),
                Passive: [],
                Policies: [],
                Counters: [])
        };
    }

    private static CampaignState Campaign(SheetState sheet) =>
        new(Guid.NewGuid(), "P2-A fixture", 0, [],
            [new(Character, "Fixture", "", "", "", false, null, Sheet: sheet)],
            [], [], [], [], [], [], [], Timeline: new());

    private static SheetState Sheet(CampaignState state) =>
        state.Characters.Single(c => c.Id == Character).Sheet!;

    private static CampaignState ReplaceSheet(CampaignState state, SheetState sheet) =>
        state with
        {
            Characters = state.Characters
                .Select(c => c.Id == Character ? c with { Sheet = sheet } : c)
                .ToList()
        };

    private static EnergyPolicy Policy(
        string id,
        string version,
        decimal cost,
        string manifestation,
        bool known = false,
        bool maintenance = false,
        bool surcharge = true) =>
        new(
            id,
            $"Fixture {id}",
            version,
            EnergyCategory.Conventional,
            cost,
            KnownToController: known,
            Origin: EnergyOrigin.Own,
            SurchargeApplies: surcharge,
            Maintenance: maintenance,
            IgnoreLimit: true,
            Source: "P2-A fixture",
            ManifestationId: manifestation);

    private static Result<CampaignState> ConfigureRaw(CampaignState state, params EnergyPolicy[] policies) =>
        ResourceEngine.Apply(
            state,
            Guid.NewGuid(),
            Character,
            new(
                ResourceAction.Configure,
                Configuration: new(ControlLevel: 1, Policies: policies, Counters: []),
                Reason: "P2-A fixture"));

    private static CampaignState Configure(CampaignState state, params EnergyPolicy[] policies)
    {
        var result = ConfigureRaw(state, policies);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    private static CampaignState Apply(CampaignState state, ResourceChange change)
    {
        var result = ResourceEngine.Apply(state, Guid.NewGuid(), Character, change);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    [Fact]
    public void RemovedV1CannotBeReintroducedWithChangedCost()
    {
        var v1 = Policy("removed-v1", "V1", 100, "manifest-removed");
        var state = Configure(Campaign(Fixture()), v1);
        state = Configure(state);
        var before = JsonSerializer.Serialize(state);

        var result = ConfigureRaw(state, v1 with { ReferenceCost = 101 });

        if (!result.IsSuccess && result.Error != "catalog_revision_conflict")
            Assert.Fail($"P2A_CONTROL_FAILURE: expected catalog_revision_conflict after removing V1; actual={result.Error}.");
        Assert.True(!result.IsSuccess, "P2A_EXPECTED_RED catalog_revision_conflict: removed V1 was reintroduced with changed content.");
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void V1CannotBeReintroducedWithChangedCostAfterV2()
    {
        var v1 = Policy("revision-v1", "V1", 100, "manifest-revision");
        var v2 = v1 with { Version = "V2", ReferenceCost = 120 };
        var state = Configure(Campaign(Fixture()), v1);
        state = Configure(state, v2);
        var before = JsonSerializer.Serialize(state);

        var result = ConfigureRaw(state, v1 with { ReferenceCost = 101 });

        if (!result.IsSuccess && result.Error != "catalog_revision_conflict")
            Assert.Fail($"P2A_CONTROL_FAILURE: expected catalog_revision_conflict for archived V1 after V2; actual={result.Error}.");
        Assert.True(!result.IsSuccess, "P2A_EXPECTED_RED catalog_revision_conflict: archived V1 was reintroduced with changed content after V2.");
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void IdenticalRestoreVisibilityAndV2RemainAllowed()
    {
        var v1 = Policy("allowed-v1", "V1", 100, "manifest-allowed");
        var state = Configure(Campaign(Fixture()), v1);
        state = Configure(state);

        var restored = ConfigureRaw(state, v1);
        Assert.True(restored.IsSuccess, restored.Error);
        Assert.Equal(v1, Assert.Single(Sheet(restored.Value!).Resources!.Policies!));

        var visible = v1 with { KnownToController = true };
        var visibility = ConfigureRaw(restored.Value!, visible);
        Assert.True(visibility.IsSuccess, visibility.Error);
        Assert.Equal(visible, Assert.Single(Sheet(visibility.Value!).Resources!.Policies!));

        var v2 = visible with { Version = "V2", ReferenceCost = 120 };
        var revision = ConfigureRaw(visibility.Value!, v2);
        Assert.True(revision.IsSuccess, revision.Error);
        Assert.Equal(v2, Assert.Single(Sheet(revision.Value!).Resources!.Policies!));
    }

    [Fact]
    public void LockedEncounterStillBlocksPolicyRevision()
    {
        var v1 = Policy("locked-v1", "V1", 100, "manifest-locked");
        var v2 = v1 with { Version = "V2", ReferenceCost = 120 };
        var state = Configure(Campaign(Fixture()), v1);

        var lockResult = SheetRules.Change(
            Sheet(state),
            new(SheetAction.SetAllocationLock, Locked: true, Reason: "P2-A locked encounter fixture"),
            true,
            [],
            null);
        Assert.True(lockResult.IsSuccess, lockResult.Error);

        state = ReplaceSheet(state, lockResult.Value!);
        var before = JsonSerializer.Serialize(state);
        var result = ConfigureRaw(state, v2);

        Assert.Equal("energy_policy_revision_locked", result.Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void MaintenancePinAndOverloadSurvivePolicyRevision()
    {
        var paymentV1 = Policy("payment-v1", "V1", 100, "manifest-payment");
        var maintenanceV1 = Policy(
            "maintenance-v1", "V1", 50, "manifest-maintenance",
            maintenance: true, surcharge: false);

        var state = Configure(Campaign(Fixture()), paymentV1, maintenanceV1);
        state = Apply(state, new(ResourceAction.Pay, PolicyIds: [paymentV1.Id], Reason: "P2-A fixture"));

        var overloadBefore = Assert.Single(
            Sheet(state).Resources!.ManifestationOverloads!,
            x => x.ManifestationId == "manifest-payment");
        Assert.Equal(1, overloadBefore.Accumulations);

        state = Apply(state, new(
            ResourceAction.RegisterTimedEffect,
            Effect: new(
                "p2a-maintenance",
                Character,
                TimedEffectKind.Maintenance,
                30,
                10,
                10,
                maintenanceV1.Id,
                Source: "P2-A fixture"),
            Reason: "P2-A fixture"));

        var pinnedBefore = Assert.Single(state.Timeline!.Effects!, x => x.Id == "p2a-maintenance").PinnedPolicy;
        Assert.Equal(maintenanceV1, pinnedBefore);

        var paymentV2 = paymentV1 with { Version = "V2", ReferenceCost = 120 };
        var maintenanceV2 = maintenanceV1 with { Version = "V2", ReferenceCost = 60 };
        state = Configure(state, paymentV2, maintenanceV2);

        var pinnedAfter = Assert.Single(state.Timeline!.Effects!, x => x.Id == "p2a-maintenance").PinnedPolicy;
        Assert.Equal(maintenanceV1, pinnedAfter);
        Assert.Equal(
            overloadBefore,
            Assert.Single(Sheet(state).Resources!.ManifestationOverloads!,
                x => x.ManifestationId == "manifest-payment"));

        var energyBeforeMaintenance = Sheet(state).CurrentEnergy!.Value;
        var expectedPinnedCost = EnergyRules.Cost(
            maintenanceV1,
            EnergyRules.Derive(Sheet(state)).Value!,
            0);
        state = Apply(state, new(ResourceAction.AdvanceTime, Seconds: 10, Reason: "P2-A fixture"));
        Assert.Equal(energyBeforeMaintenance - expectedPinnedCost, Sheet(state).CurrentEnergy);
    }

    [PostgresFact]
    public async Task PostgresHistorySurvivesReconnectReplayAndConcurrentPublication()
    {
        var connectionString = Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!;
        UserIdentity user;
        Guid campaign;
        Guid character = Guid.Empty;
        CampaignCommand v2Command;
        CampaignAck v2Ack;

        var removedV1 = Policy("removed-v1", "V1", 100, "manifest-removed");
        var revisionV1 = Policy("revision-v1", "V1", 100, "manifest-revision");
        var restoreV1 = Policy("restore-v1", "V1", 100, "manifest-restore");
        var maintenanceV1 = Policy(
            "maintenance-v1", "V1", 50, "manifest-maintenance",
            maintenance: true, surcharge: false);
        var revisionV2 = revisionV1 with { Version = "V2", ReferenceCost = 120 };
        var maintenanceV2 = maintenanceV1 with { Version = "V2", ReferenceCost = 60 };

        await using (var first = NpgsqlDataSource.Create(connectionString))
        {
            var fixturePassword = $"P2A-{Guid.NewGuid():N}-Aa1!";
            user = await new AccountStore(first, new PasswordHasher<UserIdentity>(), TimeProvider.System)
                .Provision($"p2a-{Guid.NewGuid():N}@dualidade.test", "P2-A fixture", fixturePassword);

            var store = new CampaignStore(first);
            var service = new CampaignService(store, new Codec(), TimeProvider.System);
            campaign = await store.Create(user.Id, Guid.NewGuid(), "P2-A fixture", default);

            async Task<CampaignState> Read()
            {
                await using var tx = await store.Begin(campaign, default);
                return tx.State;
            }

            async Task<CampaignAck> ExecuteSheet(SheetChange change)
            {
                var state = await Read();
                var command = new CampaignCommand(
                    Guid.NewGuid(), state.Revision, CampaignAction.ChangeSheet,
                    Name: "P2-A fixture", TargetId: character, SheetChange: change);
                var result = await service.Execute(campaign, user, command);
                Assert.True(result.IsSuccess, result.Error);
                return result.Value!;
            }

            async Task<(CampaignCommand Command, CampaignAck Ack)> ExecuteResource(ResourceChange change)
            {
                var state = await Read();
                var command = new CampaignCommand(
                    Guid.NewGuid(), state.Revision, CampaignAction.Resources,
                    Name: "P2-A fixture", TargetId: character, ResourceChange: change);
                var result = await service.Execute(campaign, user, command);
                Assert.True(result.IsSuccess, result.Error);
                return (command, result.Value!);
            }

            var createState = await Read();
            var create = await service.Execute(campaign, user, new CampaignCommand(
                Guid.NewGuid(), createState.Revision, CampaignAction.CreateCharacter, Name: "P2-A fixture"));
            Assert.True(create.IsSuccess, create.Error);
            character = create.Value!.CreatedId!.Value;

            await ExecuteSheet(new(SheetAction.Initialize));
            await ExecuteSheet(new(SheetAction.Configure, Secrets: new(EnergyStock: 100000), Reason: "P2-A fixture"));
            await ExecuteSheet(new(SheetAction.SetResourceSnapshot, CurrentHp: 23, CurrentEnergy: 10000, Reason: "P2-A fixture"));

            await ExecuteResource(new(
                ResourceAction.Initialize,
                Configuration: new(ControlLevel: 1, Policies: [removedV1, revisionV1, restoreV1, maintenanceV1], Counters: []),
                Reason: "P2-A fixture"));

            await ExecuteResource(new(
                ResourceAction.Pay,
                PolicyIds: [removedV1.Id],
                Reason: "P2-A fixture"));

            await ExecuteResource(new(
                ResourceAction.RegisterTimedEffect,
                Effect: new(
                    "p2a-maintenance",
                    character,
                    TimedEffectKind.Maintenance,
                    30,
                    10,
                    10,
                    maintenanceV1.Id,
                    Source: "P2-A fixture"),
                Reason: "P2-A fixture"));

            await ExecuteResource(new(
                ResourceAction.Configure,
                Configuration: new(ControlLevel: 1, Policies: [revisionV1, maintenanceV1], Counters: []),
                Reason: "P2-A remove V1 fixture"));

            var v2 = await ExecuteResource(new(
                ResourceAction.Configure,
                Configuration: new(ControlLevel: 1, Policies: [revisionV2, maintenanceV1], Counters: []),
                Reason: "P2-A publish V2 fixture"));

            v2Command = v2.Command;
            v2Ack = v2.Ack;
        }

        var historicalIssues = new List<string>();
        var controlIssues = new List<string>();

        await using (var reconnected = NpgsqlDataSource.Create(connectionString))
        {
            var store = new CampaignStore(reconnected);
            var service = new CampaignService(store, new Codec(), TimeProvider.System);

            async Task<CampaignState> Read()
            {
                await using var tx = await store.Begin(campaign, default);
                return tx.State;
            }

            async Task<(long Events, long Receipts)> Counts(Guid commandId)
            {
                await using var command = reconnected.CreateCommand(
                    "SELECT (SELECT count(*) FROM campaign_events WHERE campaign_id=$1 AND command_id=$2), " +
                    "(SELECT count(*) FROM campaign_receipts WHERE campaign_id=$1 AND command_id=$2)");
                command.Parameters.AddWithValue(campaign);
                command.Parameters.AddWithValue(commandId);
                await using var reader = await command.ExecuteReaderAsync();
                Assert.True(await reader.ReadAsync());
                return (reader.GetInt64(0), reader.GetInt64(1));
            }

            async Task CheckHistoricalConflict(
                string label,
                Func<EnergyPolicy[], EnergyPolicy[]> transform)
            {
                var beforeState = await Read();
                var beforeJson = JsonSerializer.Serialize(beforeState);
                var currentPolicies = beforeState.Characters.Single(c => c.Id == character).Sheet!.Resources!.Policies ?? [];
                var nextPolicies = transform(currentPolicies);

                var command = new CampaignCommand(
                    Guid.NewGuid(),
                    beforeState.Revision,
                    CampaignAction.Resources,
                    Name: "P2-A fixture",
                    TargetId: character,
                    ResourceChange: new(
                        ResourceAction.Configure,
                        Configuration: new(ControlLevel: 1, Policies: nextPolicies, Counters: []),
                        Reason: "P2-A historical revision conflict fixture"));

                var result = await service.Execute(campaign, user, command);
                var afterJson = JsonSerializer.Serialize(await Read());
                var counts = await Counts(command.CommandId);
                var unchanged = beforeJson == afterJson;

                if (result.IsSuccess)
                {
                    historicalIssues.Add(
                        $"{label}: expected catalog_revision_conflict, actual=success, " +
                        $"unchanged={unchanged}, events={counts.Events}, receipts={counts.Receipts}");
                }
                else if (result.Error != "catalog_revision_conflict")
                {
                    controlIssues.Add(
                        $"{label}: P2A_CONTROL_FAILURE expected catalog_revision_conflict, actual={result.Error}.");
                }
                else if (!unchanged || counts.Events != 0 || counts.Receipts != 0)
                {
                    controlIssues.Add(
                        $"{label}: P2A_CONTROL_FAILURE catalog_revision_conflict mutated state/receipt; " +
                        $"unchanged={unchanged}, events={counts.Events}, receipts={counts.Receipts}");
                }
            }

            var beforeReplay = JsonSerializer.Serialize(await Read());
            var replay = await service.Execute(campaign, user, v2Command);
            var afterReplay = JsonSerializer.Serialize(await Read());
            var replayCounts = await Counts(v2Command.CommandId);
            var sameV2Ack = JsonSerializer.Serialize(replay.Value) == JsonSerializer.Serialize(v2Ack);
            if (!replay.IsSuccess || !sameV2Ack || beforeReplay != afterReplay ||
                replayCounts.Events != 1 || replayCounts.Receipts != 1)
            {
                controlIssues.Add(
                    $"V2 replay after reconnect: success={replay.IsSuccess}, sameAck={sameV2Ack}, " +
                    $"unchanged={beforeReplay == afterReplay}, events={replayCounts.Events}, receipts={replayCounts.Receipts}");
            }

            await CheckHistoricalConflict(
                "removed V1 reimport",
                policies => [.. policies, removedV1 with { ReferenceCost = 101 }]);

            await CheckHistoricalConflict(
                "V1 reimport after V2",
                policies => [.. policies.Select(p =>
                    p.Id == revisionV1.Id ? revisionV1 with { ReferenceCost = 101 } : p)]);

            var current = await Read();
            var currentPolicies = current.Characters.Single(c => c.Id == character).Sheet!.Resources!.Policies ?? [];
            var restoreCommand = new CampaignCommand(
                Guid.NewGuid(),
                current.Revision,
                CampaignAction.Resources,
                Name: "P2-A fixture",
                TargetId: character,
                ResourceChange: new(
                    ResourceAction.Configure,
                    Configuration: new(ControlLevel: 1, Policies: [.. currentPolicies, restoreV1], Counters: []),
                    Reason: "P2-A identical V1 restoration"));
            var restoreResult = await service.Execute(campaign, user, restoreCommand);
            if (!restoreResult.IsSuccess)
            {
                controlIssues.Add($"Identical V1 restoration: expected success, actual={restoreResult.Error}");
            }
            else
            {
                var restoreReplay = await service.Execute(campaign, user, restoreCommand);
                var restoreCounts = await Counts(restoreCommand.CommandId);
                var sameRestoreAck = JsonSerializer.Serialize(restoreReplay.Value) == JsonSerializer.Serialize(restoreResult.Value);
                if (!restoreReplay.IsSuccess || !sameRestoreAck ||
                    restoreCounts.Events != 1 || restoreCounts.Receipts != 1)
                {
                    controlIssues.Add(
                        $"Identical V1 replay: success={restoreReplay.IsSuccess}, " +
                        $"sameAck={sameRestoreAck}, events={restoreCounts.Events}, receipts={restoreCounts.Receipts}");
                }
            }

            current = await Read();
            currentPolicies = current.Characters.Single(c => c.Id == character).Sheet!.Resources!.Policies ?? [];
            var visibleRestore = restoreV1 with { KnownToController = true };
            var visibilityPolicies = currentPolicies
                .Select(p => p.Id == restoreV1.Id ? visibleRestore : p)
                .ToArray();
            var visibilityCommand = new CampaignCommand(
                Guid.NewGuid(),
                current.Revision,
                CampaignAction.Resources,
                Name: "P2-A fixture",
                TargetId: character,
                ResourceChange: new(
                    ResourceAction.Configure,
                    Configuration: new(ControlLevel: 1, Policies: visibilityPolicies, Counters: []),
                    Reason: "P2-A visibility-only correction"));
            var visibilityResult = await service.Execute(campaign, user, visibilityCommand);
            if (!visibilityResult.IsSuccess)
                controlIssues.Add($"Visibility-only correction: expected success, actual={visibilityResult.Error}");

            current = await Read();
            currentPolicies = current.Characters.Single(c => c.Id == character).Sheet!.Resources!.Policies ?? [];
            var maintenancePolicies = currentPolicies
                .Select(p => p.Id == maintenanceV1.Id ? maintenanceV2 : p)
                .ToArray();
            var maintenanceCommand = new CampaignCommand(
                Guid.NewGuid(),
                current.Revision,
                CampaignAction.Resources,
                Name: "P2-A fixture",
                TargetId: character,
                ResourceChange: new(
                    ResourceAction.Configure,
                    Configuration: new(ControlLevel: 1, Policies: maintenancePolicies, Counters: []),
                    Reason: "P2-A maintenance V2 fixture"));
            var maintenanceResult = await service.Execute(campaign, user, maintenanceCommand);
            if (!maintenanceResult.IsSuccess)
                controlIssues.Add($"Maintenance V2: expected success, actual={maintenanceResult.Error}");

            current = await Read();
            var currentSheet = current.Characters.Single(c => c.Id == character).Sheet!;
            var pinned = current.Timeline!.Effects!.Single(e => e.Id == "p2a-maintenance").PinnedPolicy;
            if (pinned != maintenanceV1)
                controlIssues.Add("Maintenance pin changed after policy V2.");
            var overload = (currentSheet.Resources!.ManifestationOverloads ?? [])
                .SingleOrDefault(x => x.ManifestationId == removedV1.ManifestationId);
            if (overload?.Accumulations != 1)
                controlIssues.Add($"Payment overload not preserved: actual={overload?.Accumulations ?? -1}.");

            var energyBefore = currentSheet.CurrentEnergy!.Value;
            var expectedPinnedCost = EnergyRules.Cost(
                maintenanceV1,
                EnergyRules.Derive(currentSheet).Value!,
                0);
            var advance = new CampaignCommand(
                Guid.NewGuid(),
                current.Revision,
                CampaignAction.Resources,
                Name: "P2-A fixture",
                ResourceChange: new(ResourceAction.AdvanceTime, Seconds: 10, Reason: "P2-A maintenance pin fixture"));
            var advanceResult = await service.Execute(campaign, user, advance);
            var afterAdvance = await Read();
            var energyAfter = afterAdvance.Characters.Single(c => c.Id == character).Sheet!.CurrentEnergy;
            if (!advanceResult.IsSuccess || energyAfter != energyBefore - expectedPinnedCost)
                controlIssues.Add($"Pinned maintenance cost: success={advanceResult.IsSuccess}, expectedDelta={expectedPinnedCost}, actualDelta={energyBefore - energyAfter}.");

            var beforeConcurrent = await Read();
            var basePolicies = beforeConcurrent.Characters.Single(c => c.Id == character).Sheet!.Resources!.Policies ?? [];
            var concurrentA = Policy("concurrent-v1", "V1", 100, "manifest-concurrent");
            var concurrentB = concurrentA with { ReferenceCost = 101 };
            var commandA = new CampaignCommand(
                Guid.NewGuid(), beforeConcurrent.Revision, CampaignAction.Resources,
                Name: "P2-A fixture", TargetId: character,
                ResourceChange: new(ResourceAction.Configure,
                    Configuration: new(ControlLevel: 1, Policies: [.. basePolicies, concurrentA], Counters: []),
                    Reason: "P2-A concurrent publication A"));
            var commandB = new CampaignCommand(
                Guid.NewGuid(), beforeConcurrent.Revision, CampaignAction.Resources,
                Name: "P2-A fixture", TargetId: character,
                ResourceChange: new(ResourceAction.Configure,
                    Configuration: new(ControlLevel: 1, Policies: [.. basePolicies, concurrentB], Counters: []),
                    Reason: "P2-A concurrent publication B"));

            var concurrentResults = await Task.WhenAll(
                service.Execute(campaign, user, commandA),
                service.Execute(campaign, user, commandB));

            var successes = concurrentResults.Count(x => x.IsSuccess);
            var stale = concurrentResults.Count(x => x.Error == "stale_revision");
            if (successes != 1 || stale != 1)
                controlIssues.Add($"Concurrent publication: expected 1 success/1 stale_revision, actual={successes}/{stale}.");
            else
            {
                var winnerCommand = concurrentResults[0].IsSuccess ? commandA : commandB;
                var loserCommand = concurrentResults[0].IsSuccess ? commandB : commandA;
                var winnerCounts = await Counts(winnerCommand.CommandId);
                var loserCounts = await Counts(loserCommand.CommandId);
                if (winnerCounts.Events != 1 || winnerCounts.Receipts != 1 ||
                    loserCounts.Events != 0 || loserCounts.Receipts != 0)
                {
                    controlIssues.Add(
                        $"Concurrent publication receipt boundary: winner={winnerCounts.Events}/{winnerCounts.Receipts}, " +
                        $"loser={loserCounts.Events}/{loserCounts.Receipts}.");
                }
            }

            current = await Read();
            currentPolicies = current.Characters.Single(c => c.Id == character).Sheet!.Resources!.Policies ?? [];
            var concurrentV3 = concurrentA with { ReferenceCost = 102 };
            EnergyPolicy[] concurrentRetryPolicies;
            if (currentPolicies.Any(p => p.Id == concurrentA.Id))
                concurrentRetryPolicies = currentPolicies.Select(p => p.Id == concurrentA.Id ? concurrentV3 : p).ToArray();
            else
                concurrentRetryPolicies = [.. currentPolicies, concurrentV3];
            var concurrentRetry = new CampaignCommand(
                Guid.NewGuid(), current.Revision, CampaignAction.Resources,
                Name: "P2-A fixture", TargetId: character,
                ResourceChange: new(ResourceAction.Configure,
                    Configuration: new(ControlLevel: 1, Policies: concurrentRetryPolicies, Counters: []),
                    Reason: "P2-A concurrent conflict retry"));
            var retryResult = await service.Execute(campaign, user, concurrentRetry);
            if (retryResult.Error != "catalog_revision_conflict")
                controlIssues.Add($"Concurrent retry: expected catalog_revision_conflict, actual={retryResult.Error ?? "success"}.");
        }

        Assert.True(
            controlIssues.Count == 0,
            "P2A_CONTROL_FAILURE: " + string.Join(Environment.NewLine, controlIssues));
        Assert.True(
            historicalIssues.Count == 0,
            "P2A_EXPECTED_RED catalog_revision_conflict: " + string.Join(Environment.NewLine, historicalIssues));
    }
}
