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
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ImpositionPreviewNeverDrawsOrDisclosesTheUpcomingRisk(bool injury)
    {
        var state = ImpositionFixture(attempts: 1); var e = CombatEngineTests.Encounter(state);
        var seed = Enumerable.Range(0, 1000).Select(i => "qa-impose-" + i).First(s => (new CombatDice(s, e.RandomCursor).Draw(100) <= 5) == injury);
        state = state with { Encounters = [e with { Seed = seed }] }; var before = JsonSerializer.Serialize(state);
        var preview = ImpositionRules.Preview(state, Guid.NewGuid(), Impose(state)); Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(e.RandomCursor, CombatEngineTests.Encounter(preview.Value!).RandomCursor);
        Assert.Equal(1, Neurology(preview.Value!).Attempts); Assert.Null(Neurology(preview.Value!).LastAttempt);
        Assert.Empty(preview.Value!.Assets!.Instances ?? []); Assert.Equal(980, CombatEngineTests.Character(preview.Value!, A).CurrentEnergy);
        Assert.Equal(before, JsonSerializer.Serialize(state));
        var confirmed = Apply(state, Impose(state)); Assert.Equal(injury, Neurology(confirmed).LastAttempt!.Injured);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UnresolvedRegenerationBoundaryIsRejectedBeforeRiskRegardlessOfUpcomingFace(bool injury)
    {
        var state = CerebralFixture(); var e = CombatEngineTests.Encounter(state);
        var seed = Enumerable.Range(0, 1000).Select(i => "boundary-" + i).First(s => (new CombatDice(s, e.RandomCursor).Draw(100) <= 5) == injury);
        state = state with { Encounters = [e with { Seed = seed }] };
        state = CombatEngineTests.Do(state, new(CombatAction.AddCondition, TargetId: A,
            Condition: new("periodic", "bleed", "Fixture", PeriodicHpFraction: .01m)));
        var stable = JsonSerializer.Serialize(state);
        Assert.Equal("regeneration_boundary_requires_arbitration", ImpositionRules.Preview(state, Guid.NewGuid(), Impose(state)).Error);
        Assert.Equal("regeneration_boundary_requires_arbitration", AssetEngine.Apply(state, Guid.NewGuid(), Impose(state)).Error);
        Assert.Equal(stable, JsonSerializer.Serialize(state));
    }

    [Theory]
    [InlineData(94, false)]
    [InlineData(0, true)]
    public void ImpositionRejectsCooldownUnitOrAbsoluteTimeOverflowBeforeAnyPayment(int attempts, bool nearEndOfClock)
    {
        var state = ImpositionFixture(attempts);
        if (nearEndOfClock) state = state with { Timeline = state.Timeline! with { Seconds = decimal.MaxValue - 10 } };
        var stable = JsonSerializer.Serialize(state);
        Assert.Equal("numeric_overflow", ImpositionRules.Preview(state, Guid.NewGuid(), Impose(state)).Error);
        Assert.Equal("numeric_overflow", AssetEngine.Apply(state, Guid.NewGuid(), Impose(state)).Error);
        Assert.Equal(stable, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void ReleaseMaintenanceGroupPaysTogetherPinsRevisionsAndNeverPartPays()
    {
        var state = ReleaseFixture(maintenance: ["release-upkeep", "second"], duration: new(Unit: "sustained"), upkeep: Upkeep());
        var s = CombatEngineTests.Character(state, A); var second = Upkeep(15) with { Id = "second" };
        state = state with { Characters = state.Characters.Select(c => c.Id == A ? c with { Sheet = s with { Resources = s.Resources! with { Policies = [.. s.Resources!.Policies!, second] } } } : c).ToList() };
        var opened = Apply(state, OpenRelease(state) with { ScheduleRequest = new(5, 5) });
        Assert.Equal(2, Assert.Single(opened.Timeline!.Effects!).MaintenanceGroup!.Length);
        opened = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(opened))!;
        var changed = CombatEngineTests.Character(opened, A);
        opened = opened with { Characters = opened.Characters.Select(c => c.Id == A ? c with { Sheet = changed with { Resources = changed.Resources! with { Policies = [] } } } : c).ToList() };
        var next = ResourceTime.Advance(opened, 5, Guid.NewGuid()); Assert.True(next.IsSuccess, next.Error);
        Assert.Equal(955, CombatEngineTests.Character(next.Value!, A).CurrentEnergy);
        var unbound = Apply(next.Value!, new(AssetAction.EndBond, Id: "bond"));
        Assert.Empty(unbound.Timeline!.Effects!);
        var afterLoss = ResourceTime.Advance(unbound, 20, Guid.NewGuid()); Assert.True(afterLoss.IsSuccess, afterLoss.Error);
        Assert.Equal(955, CombatEngineTests.Character(afterLoss.Value!, A).CurrentEnergy);
        var poor = next.Value! with { Characters = next.Value!.Characters.Select(c => c.Id == A ? c with { Sheet = c.Sheet! with { CurrentEnergy = 20 } } : c).ToList() };
        var ended = ResourceTime.Advance(poor, 10, Guid.NewGuid()); Assert.True(ended.IsSuccess, ended.Error);
        Assert.Equal(20, CombatEngineTests.Character(ended.Value!, A).CurrentEnergy);
        Assert.False(Assert.Single(ended.Value!.Assets!.Bonds!).Release); Assert.Empty(ended.Value.Timeline!.Effects!);
    }

    [Fact]
    public void DeclaredReleaseIncompatibilityUsesStableIdentityNotDisplayNames()
    {
        var state = ReleaseFixture();
        foreach (var r in state.Assets!.Relics!) state = Apply(state, new(AssetAction.SaveRelic, Relic: r with { ReleaseConstraint = new("synthetic-pact", "Fixture, não cânone") }));
        state = Apply(state, new(AssetAction.BindRelic, Id: "bond-two", RelicId: "two", CharacterId: B, Consent: true));
        state = state with { Assets = state.Assets! with { Bonds = state.Assets!.Bonds!.Select(b => b.Id == "bond-two" ? b with { Release = true } : b).ToArray() } };
        var before = JsonSerializer.Serialize(state);
        Assert.Equal("release_incompatibility", AssetEngine.Apply(state, Guid.NewGuid(), OpenRelease(state)).Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
        state = Apply(state, new(AssetAction.SetRelease, Id: "bond-two", Release: false));
        Assert.True(AssetEngine.Apply(state, Guid.NewGuid(), OpenRelease(state)).IsSuccess);
    }

    [Fact]
    public void RestoreCannotEraseImpositionHistoryOrReopenRevokedRelicAccess()
    {
        var before = ImpositionFixture(); var opened = Apply(before, Impose(before));
        Assert.Equal("imposition_correction_barrier", L08RestorationRules.Barrier(opened, before));
        Assert.Throws<InvalidOperationException>(() => TableRules.Restore(opened, before, Guid.NewGuid(), [], "Fixture"));
        var relic = ReleaseFixture(); var revoked = Apply(relic, new(AssetAction.SetConsent, Id: "bond", Consent: false));
        Assert.Equal("relic_access_correction_barrier", L08RestorationRules.Barrier(revoked, relic));
        var unknown = ReleaseFixture(known: false);
        var revealed = Apply(unknown, new(AssetAction.RevealRelicManifestation, Id: "bond", DefinitionId: "release", DefinitionVersion: "1"));
        Assert.Equal("relic_access_correction_barrier", L08RestorationRules.Barrier(revealed, unknown));
        Assert.Null(L08RestorationRules.Barrier(relic, JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(relic))!));
    }

    [PostgresFact]
    public async Task ControllerImpositionValidatesWithoutRiskPeekAndPersistsOnceWithCurrentPermissions()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!); await new PostgresStore(db).Migrate();
        var users = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await users.Provision($"l08qa-gm-{Guid.NewGuid():N}@dualidade.test", "GM", "fixture_password_only_42!");
        var player = await users.Provision($"l08qa-player-{Guid.NewGuid():N}@dualidade.test", "Jogador", "fixture_password_only_42!");
        var other = await users.Provision($"l08qa-other-{Guid.NewGuid():N}@dualidade.test", "Outro", "fixture_password_only_42!");
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var id = await store.Create(gm.Id, Guid.NewGuid(), "L08 QA descartável", default);
        var fixture = ImpositionFixture(attempts: 1); var e = CombatEngineTests.Encounter(fixture);
        var seed = Enumerable.Range(0, 1000).Select(i => "qa-db-" + i).First(s => new CombatDice(s, e.RandomCursor).Draw(100) <= 5);
        fixture = fixture with
        {
            Id = id,
            Members = [new(gm.Id, CampaignRole.GameMaster), new(player.Id, CampaignRole.Player), new(other.Id, CampaignRole.Player)],
            Access = [new(A, player.Id, true), new(B, other.Id, true)],
            Encounters = [e with { Seed = seed }],
            Assets = fixture.Assets! with
            {
                Techniques = fixture.Assets!.Techniques!.Select(t => t.Id == "own" ? t with { Visibility = AssetVisibility.Controller } : t).ToArray(),
                Catalog = fixture.Assets.Catalog! with
                {
                    Manifestations = fixture.Assets.Catalog!.Manifestations!.Select(d => d.Category == ManifestationCategory.Expansion
                    ? d with { Visibility = AssetVisibility.Controller, Targeting = new("self") } : d).ToArray()
                }
            },
            Characters = fixture.Characters.Select(c => c.Id == A ? c with
            {
                Sheet = c.Sheet! with
                {
                    Resources = c.Sheet.Resources! with
                    { Policies = c.Sheet.Resources!.Policies!.Select(p => p.Id == "imposition-pay" ? p with { KnownToController = true } : p).ToArray() }
                }
            } : c).ToList()
        };
        await using (var setup = db.CreateCommand("UPDATE app_campaigns SET state=$1::jsonb WHERE id=$2"))
        { setup.Parameters.AddWithValue(JsonSerializer.Serialize(fixture)); setup.Parameters.AddWithValue(id); await setup.ExecuteNonQueryAsync(); }
        async Task<CampaignState> Read() { await using var tx = await store.Begin(id, default); return tx.State; }
        var before = await Read(); var stable = JsonSerializer.Serialize(before);
        var command = new CampaignCommand(Guid.NewGuid(), CombatProjection.Revision(before, player.Id, null), CampaignAction.Assets, TargetId: A,
            AssetChange: new(AssetAction.ActivateImposition, Id: "player-imposition", CharacterId: A, DefinitionId: "imposition", DefinitionVersion: "1", Reason: "Fixture"));
        Assert.Equal("forbidden", (await service.PreviewAssets(id, other, command)).Error);
        var preview = await service.PreviewAssets(id, player, command); Assert.True(preview.IsSuccess, preview.Error);
        Assert.DoesNotContain("Percentile", JsonSerializer.Serialize(preview.Value)); Assert.Empty(preview.Value!.Assets!.Instances);
        Assert.Equal(stable, JsonSerializer.Serialize(await Read()));
        var gmPreview = await service.PreviewAssets(id, gm, command with
        {
            ExpectedRevision = before.Revision,
            AssetChange = command.AssetChange! with { ScopeId = e.ScopeId, Targets = [A] }
        });
        Assert.True(gmPreview.IsSuccess, gmPreview.Error);
        Assert.Null(gmPreview.Value!.Characters.Single(c => c.Id == A).Sheet!.Resources!.Private!.Imposition!.LastAttempt);
        await using (var reject = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT l08_qa_reject CHECK(false) NOT VALID")) await reject.ExecuteNonQueryAsync();
        try { await Assert.ThrowsAsync<PostgresException>(() => service.Execute(id, player, command)); Assert.Equal(stable, JsonSerializer.Serialize(await Read())); }
        finally { await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT l08_qa_reject"); await remove.ExecuteNonQueryAsync(); }
        Assert.All(await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(id, player, command))), r => Assert.True(r.IsSuccess, r.Error));
        service = new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System);
        var failed = await Read(); Assert.Equal(2, Neurology(failed).Attempts); Assert.True(Neurology(failed).LastAttempt!.Injured);
        Assert.Equal(980, CombatEngineTests.Character(failed, A).CurrentEnergy); Assert.Empty(failed.Assets!.Instances ?? []);
        var pauseCommand = new CampaignCommand(Guid.NewGuid(), failed.Revision, CampaignAction.Table, TableChange: new(TableAction.Pause, "Fixture"));
        var pausePreview = await service.PreviewTable(id, gm, pauseCommand); Assert.True(pausePreview.IsSuccess, pausePreview.Error);
        var pause = await service.Execute(id, gm, pauseCommand with { TableChange = pauseCommand.TableChange! with { Approval = pausePreview.Value!.Approval } });
        Assert.True(pause.IsSuccess, pause.Error); var paused = await Read();
        var correction = await service.PreviewTable(id, gm, new(Guid.NewGuid(), paused.Revision, CampaignAction.Table,
            TableChange: new(TableAction.Correct, "Fixture", CheckpointRevision: 0)));
        Assert.Equal("imposition_correction_barrier", correction.Error);
        var revoke = await service.Execute(id, gm, new(Guid.NewGuid(), paused.Revision, CampaignAction.RevokeCharacter, TargetId: A, UserId: player.Id));
        Assert.True(revoke.IsSuccess, revoke.Error); Assert.Equal("forbidden", (await service.Execute(id, player, command)).Error);
    }
}
