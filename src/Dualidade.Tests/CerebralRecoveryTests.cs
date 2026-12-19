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
    private static CampaignState CerebralFixture(int attempts = 1, int rank = 5, decimal energy = 1000)
    {
        var state = ImpositionFixture(attempts, energy);
        var e = CombatEngineTests.Encounter(state);
        var assets = state.Assets!;
        var catalog = assets.Catalog!;
        return state with
        {
            Assets = assets with
            {
                Catalog = catalog with { Manifestations = [.. catalog.Manifestations!, RegenerationTests.Definition] },
                Scopes = assets.Scopes!.Select(s => s.Id == e.ScopeId ? s with { Pins = [.. s.Pins, RegenerationTests.Pin] } : s).ToArray()
            },
            Characters = state.Characters.Select(c => c.Id == A ? c with
            {
                Sheet = c.Sheet! with
                {
                    RacialIdentity = new(RacialOrigin.PureDemon, RacialEnergyNature.Demonic, null, "Fixture"),
                    Masteries = [new(RegenerationTests.Mastery, rank, 0)]
                }
            } : c).ToList(),
            Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == A
                ? p with { Profile = p.Profile with { Regeneration = RegenerationTests.Pin } } : p).ToArray() }]
        };
    }

    private static CombatChange RecoverCerebrum() => new(CombatAction.Regenerate, ActorId: A, Regeneration: new(0, [], [], Cerebral: true));

    private static CampaignState SecondImpositionInjury()
    {
        var state = CerebralFixture();
        var e = CombatEngineTests.Encounter(state);
        var seed = Enumerable.Range(0, 20000).Select(i => "cerebral-fixture-" + i).First(s =>
        {
            var dice = new CombatDice(s, e.RandomCursor);
            return dice.Draw(100) <= 5 && dice.Draw(100) is >= 6 and <= 10;
        });
        state = state with { Encounters = [e with { Seed = seed }] };
        var failed = Apply(state, Impose(state));
        var status = Neurology(failed);
        Assert.Equal(2, status.Attempts);
        Assert.Equal(5, status.LastAttempt!.RiskPercent);
        Assert.InRange(status.LastAttempt.Percentile!.Value, 1, 5);
        Assert.True(status.LastAttempt.Injured);
        Assert.NotNull(status.InjuryId);
        Assert.Equal(40m, status.CooldownUntil);
        Assert.Equal(B, CombatEngineTests.Encounter(failed).Turn!.CharacterId);
        return CombatEngineTests.Do(failed, new(CombatAction.EndTurn, ActorId: B));
    }

    [Fact]
    public void CerebralRecoveryAfterSecondInjuryPreservesThirdAttemptRisk()
    {
        var failed = SecondImpositionInjury();
        var before = Neurology(failed);
        var e = CombatEngineTests.Encounter(failed);
        Assert.Equal(A, e.Turn!.CharacterId);
        Assert.True(before.CooldownUntil > failed.Timeline!.Seconds);
        var sheet = CombatEngineTests.Character(failed, A);
        var hp = sheet.CurrentHp;
        var quote = RegenerationCombatRules.Quote(failed, e, RecoverCerebrum());
        Assert.True(quote.IsSuccess, quote.Error);
        Assert.Equal(200m, quote.Value!.EnergyCost);
        Assert.Equal(0m, quote.Value.HealedHp);
        Assert.True(quote.Value.Cerebral);
        var recovered = CombatEngineTests.Do(failed, RecoverCerebrum());
        var cured = CombatEngineTests.Character(recovered, A);
        Assert.Equal(before with { InjuryId = null, CooldownUntil = null }, Neurology(recovered));
        Assert.DoesNotContain(cured.Resources!.Health!.Injuries!, i => i.Id == before.InjuryId);
        Assert.Equal(hp, cured.CurrentHp);
        Assert.Equal(sheet.CurrentEnergy - 200m, cured.CurrentEnergy);
        Assert.False(CombatEngineTests.Encounter(recovered).Turn!.BonusAvailable);
        Assert.True(ImpositionRules.Blocked(failed, A, Innate()));
        Assert.False(ImpositionRules.Blocked(recovered, A, Innate()));
        Assert.True(AssetEngine.Apply(recovered, Guid.NewGuid(), InnateUse(recovered)).IsSuccess);
        var third = Apply(recovered, Impose(recovered) with { Id = "third-imposition" });
        var status = Neurology(third);
        Assert.Equal(3, status.Attempts);
        Assert.Equal(10, status.LastAttempt!.RiskPercent);
        Assert.InRange(status.LastAttempt.Percentile!.Value, 6, 10);
        Assert.True(status.LastAttempt.Injured);
        Assert.NotEqual(before.InjuryId, status.InjuryId);
        Assert.Equal((recovered.Timeline?.Seconds ?? 0) + 80m, status.CooldownUntil);
        Assert.Equal(B, CombatEngineTests.Encounter(third).Turn!.CharacterId);
    }

    [Fact]
    public void LongRestAfterSecondInjuryResetsCountButCannotRecoverBrain()
    {
        var failed = SecondImpositionInjury();
        var before = Neurology(failed);
        var outside = CombatEngineTests.Do(failed, new(CombatAction.End));
        var rest = ResourceEngine.Apply(outside, Guid.NewGuid(), null, new(ResourceAction.Rest, Reason: "Fixture",
            Rest: new(28800, [new(A, [new(0, 28800, ActivityKind.Sleep)], Eligibility: RestEligibility.Long, ApprovalReason: "Fixture")])));
        Assert.True(rest.IsSuccess, rest.Error);
        var rested = rest.Value!;
        Assert.Equal(before with { Attempts = 0 }, Neurology(rested));
        Assert.Contains(CombatEngineTests.Character(rested, A).Resources!.Health!.Injuries!, i => i.Id == before.InjuryId);
        Assert.True(ImpositionRules.Blocked(rested, A, Innate()));
        Assert.False(ImpositionRules.Blocked(rested, A, RelicDefinition()));
    }

    [Fact]
    public void CerebralRecoveryRequiresMasterDeliberateFullPaymentAndPreservesOtherInjuries()
    {
        var failed = SecondImpositionInjury();
        var original = CombatEngineTests.Character(failed, A);
        var status = Neurology(failed);
        var unrelated = new InjuryRecord("other-neurology", "cérebro", "Outra origem", Neurological: true);
        var sheet = original with
        {
            Resources = original.Resources! with
            {
                Health = original.Resources.Health! with
                { Injuries = [.. original.Resources.Health.Injuries!, unrelated] }
            }
        };
        var at = failed.Timeline!.Seconds;
        var request = RecoverCerebrum().Regeneration!;
        var snapshot = JsonSerializer.Serialize(sheet);
        Assert.Equal("regeneration_cerebral_unavailable", RegenerationRules.Quote(sheet, 4, RegenerationTests.Id, RegenerationMode.Deliberate, request, at: at).Error);
        Assert.Equal("regeneration_cerebral_unavailable", RegenerationRules.Quote(sheet, 5, RegenerationTests.Id, RegenerationMode.Automatic, request, at: at).Error);
        Assert.Equal("regeneration_cerebral_unavailable", RegenerationRules.Quote(sheet, 5, RegenerationTests.Id, RegenerationMode.Expert, request, at: at).Error);
        Assert.Equal("regeneration_fixed_cost_unaffordable", RegenerationRules.Apply(sheet with { CurrentEnergy = 199m }, 5, RegenerationTests.Id, RegenerationMode.Deliberate, request, "poor", at).Error);
        Assert.Equal("regeneration_injury_requires_arbitration", RegenerationRules.Quote(sheet, 5, RegenerationTests.Id, RegenerationMode.Deliberate, new(0, [], [status.InjuryId!]), at: at).Error);
        Assert.Equal(snapshot, JsonSerializer.Serialize(sheet));
        var recovery = RegenerationRules.Apply(sheet, 5, RegenerationTests.Id, RegenerationMode.Deliberate, request, "cure", at);
        Assert.True(recovery.IsSuccess, recovery.Error);
        Assert.Equal(unrelated, Assert.Single(recovery.Value!.Resources!.Health!.Injuries!));
        Assert.Equal(status with { InjuryId = null, CooldownUntil = null }, recovery.Value.Resources.Imposition);
        Assert.Equal("regeneration_already_resolved", RegenerationRules.Apply(recovery.Value, 5, RegenerationTests.Id, RegenerationMode.Deliberate, request, "cure", at).Error);
        Assert.Equal("regeneration_cerebral_unavailable", RegenerationRules.Quote(recovery.Value, 5, RegenerationTests.Id, RegenerationMode.Deliberate, request, at: at).Error);
    }

    [Fact]
    public void CerebralRecoveryCanClearCooldownWithoutInventingInjuryOrResettingCount()
    {
        var state = CerebralFixture(attempts: 0);
        var active = Apply(state, Impose(state));
        var ended = ImpositionEnd(active);
        var before = Neurology(ended);
        Assert.Equal(1, before.Attempts);
        Assert.Null(before.InjuryId);
        Assert.NotNull(before.CooldownUntil);
        var cured = CombatEngineTests.Do(ended, RecoverCerebrum());
        Assert.Equal(before with { CooldownUntil = null }, Neurology(cured));
        Assert.Empty(CombatEngineTests.Character(cured, A).Resources!.Health!.Injuries ?? []);
    }

    [PostgresFact]
    public async Task CerebralRecoveryTransactionPreservesThirdAttemptAndRejectsReplayAfterRevocation()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        async Task<UserIdentity> User() => await accounts.Provision($"cerebral-{Guid.NewGuid():N}@dualidade.test", "Fixture", "fixture_password_only_42!");
        var gm = await User(); var player = await User(); var other = await User(); var viewer = await User();
        var store = new CampaignStore(db); var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Fixture cerebral", default);
        // Estado sintético de uma segunda tentativa realmente resolvida pelo motor,
        // armazenado somente no banco de teste. Comandos sob teste usam o serviço real.
        var fixture = SecondImpositionInjury() with
        {
            Id = campaign,
            Members = [new(gm.Id, CampaignRole.GameMaster), new(player.Id, CampaignRole.Player), new(other.Id, CampaignRole.Player), new(viewer.Id, CampaignRole.Player)],
            Access = [new(A, player.Id, true), new(B, other.Id, true)],
            Grants = [new(A, viewer.Id)]
        };
        await using (var setup = db.CreateCommand("UPDATE app_campaigns SET state=$1::jsonb WHERE id=$2"))
        {
            setup.Parameters.AddWithValue(JsonSerializer.Serialize(fixture)); setup.Parameters.AddWithValue(campaign); await setup.ExecuteNonQueryAsync();
        }
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        var before = await Read(); var stable = JsonSerializer.Serialize(before);
        var command = new CampaignCommand(Guid.NewGuid(), CombatProjection.Revision(before, player.Id, null), CampaignAction.Combat, TargetId: A, CombatChange: RecoverCerebrum());
        Assert.True(RegenerationAccess.Project(before, CombatEngineTests.Encounter(before), CombatEngineTests.Encounter(before).Participants.Single(p => p.Profile.CharacterId == A), false, true)!.CerebralAvailable);
        Assert.Null(RegenerationAccess.Project(before, CombatEngineTests.Encounter(before), CombatEngineTests.Encounter(before).Participants.Single(p => p.Profile.CharacterId == A), false, false));
        // Uma ficha oculta não pode ser enumerada; uma ficha visível não concede controle.
        var bearer = before.Characters.Single(c => c.Id == A);
        Assert.False(AccessPolicy.CanView(before, other.Id, bearer));
        Assert.True(AccessPolicy.CanView(before, viewer.Id, bearer));
        Assert.False(AccessPolicy.CanControl(before, viewer.Id, A));
        Assert.Equal("not_found", (await service.PreviewCombat(campaign, other, command)).Error);
        Assert.Equal("not_found", (await service.Execute(campaign, other, command)).Error);
        Assert.Equal("forbidden", (await service.PreviewCombat(campaign, viewer, command)).Error);
        Assert.Equal("forbidden", (await service.Execute(campaign, viewer, command)).Error);
        Assert.Equal(stable, JsonSerializer.Serialize(await Read()));
        var preview = await service.PreviewCombat(campaign, player, command);
        Assert.True(preview.IsSuccess, preview.Error);
        Assert.True(preview.Value!.Regeneration!.Cerebral);
        Assert.Equal(200m, preview.Value.EnergyCost);
        Assert.Equal(stable, JsonSerializer.Serialize(await Read()));
        await using (var reject = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_cerebral_reject CHECK(false) NOT VALID")) await reject.ExecuteNonQueryAsync();
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, player, command));
            Assert.Equal(stable, JsonSerializer.Serialize(await Read()));
        }
        finally
        {
            await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_cerebral_reject"); await remove.ExecuteNonQueryAsync();
        }
        Assert.All(await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(campaign, player, command))), r => Assert.True(r.IsSuccess, r.Error));
        service = new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System);
        var recovered = await Read();
        Assert.Equal(before.Revision + 1, recovered.Revision);
        Assert.Equal(Neurology(before) with { InjuryId = null, CooldownUntil = null }, Neurology(recovered));
        Assert.Equal(CombatEngineTests.Character(before, A).CurrentEnergy - 200m, CombatEngineTests.Character(recovered, A).CurrentEnergy);
        Assert.Single(CombatEngineTests.Character(recovered, A).Resources!.Regeneration!.Receipts!);
        var third = new CampaignCommand(Guid.NewGuid(), recovered.Revision, CampaignAction.Assets, TargetId: A, AssetChange: Impose(recovered) with { Id = "third-imposition" });
        var result = await service.Execute(campaign, gm, third);
        Assert.True(result.IsSuccess, result.Error);
        var injuredAgain = await Read();
        Assert.Equal(3, Neurology(injuredAgain).Attempts);
        Assert.Equal(10, Neurology(injuredAgain).LastAttempt!.RiskPercent);
        Assert.True(Neurology(injuredAgain).LastAttempt!.Injured);
        Assert.True((await service.Execute(campaign, player, command)).IsSuccess);
        Assert.Equal(JsonSerializer.Serialize(injuredAgain), JsonSerializer.Serialize(await Read()));
        var revoked = await service.Execute(campaign, gm, new(Guid.NewGuid(), injuredAgain.Revision, CampaignAction.RevokeCharacter, TargetId: A, UserId: player.Id));
        Assert.True(revoked.IsSuccess, revoked.Error);
        var afterRevocation = await Read();
        Assert.False(AccessPolicy.CanView(afterRevocation, player.Id, afterRevocation.Characters.Single(c => c.Id == A)));
        Assert.False(AccessPolicy.CanControl(afterRevocation, player.Id, A));
        Assert.Equal("not_found", (await service.PreviewCombat(campaign, player, command)).Error);
        Assert.Equal("not_found", (await service.Execute(campaign, player, command)).Error);
        Assert.Equal(JsonSerializer.Serialize(afterRevocation), JsonSerializer.Serialize(await Read()));
    }
}
