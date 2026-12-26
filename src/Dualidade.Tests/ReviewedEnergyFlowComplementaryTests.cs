using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;
using static Dualidade.Tests.CombatEngineTests;
using static Dualidade.Tests.ReviewedEnergyFlowFoundationTests;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class ReviewedEnergyFlowComplementaryTests
{
    private sealed class Codec : IInviteCodec
    {
        public string Protect(string code) => code;
        public string Unprotect(string code) => code;
    }

    private static CampaignState ReactorFlow(CampaignState state, decimal adjustment)
    {
        var originalA = Character(state, A);
        var originalB = Character(state, B);
        var authority = AttachRacialFlow(state, originalB with
        {
            Resources = originalB.Resources! with { LimitAdjustment = adjustment }
        });
        var entitled = Character(authority, A);
        return authority with
        {
            Characters = authority.Characters.Select(c => c.Id == A ? c with { Sheet = originalA }
                : c.Id == B ? c with { Sheet = entitled } : c).ToList()
        };
    }

    [PostgresFact]
    public async Task BastionReactionRechecksRevokedFlowWithoutSpendingOrClosingPendingAttack()
    {
        var fixture = ReactorFlow(RacialArsenalTests.Both(RacialArsenalTests.Ready()), -.12m);
        fixture = Do(fixture, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        Assert.InRange(EnergyRules.Derive(Character(fixture, B)).Value!.Limit, 741m, 999m);
        Assert.True(EnergyRules.Derive(fixture, Character(fixture, B)).Value!.Limit >= 1000);
        var change = RacialArsenalTests.Use(RacialCapabilityKind.Bastion, actor: B);
        var control = await PersistAndResolve(fixture, change, false);
        Assert.Equal(8000, Character(control, B).CurrentEnergy);
        Assert.Equal(1, Encounter(control).Participants.Single(p => p.Profile.CharacterId == B).ReactionsUsed);
        Assert.Equal(Encounter(fixture).RandomCursor, Encounter(control).RandomCursor);
        Assert.NotNull(Encounter(control).Pending);
        var revoked = await PersistAndResolve(fixture, change, true, "energy_limit_exceeded");
        Assert.Equal(9000, Character(revoked, B).CurrentEnergy);
        Assert.Equal(0, Encounter(revoked).Participants.Single(p => p.Profile.CharacterId == B).ReactionsUsed);
        Assert.NotNull(Encounter(revoked).Pending);
        Assert.Equal(Encounter(fixture).RandomCursor, Encounter(revoked).RandomCursor);
    }

    [PostgresFact]
    public async Task PrzeskokReactionRechecksFlowWithoutMovingOrSpendingOnRejection()
    {
        var fixture = ReactorFlow(RacialArsenalTests.Both(RacialArsenalTests.Ready()), -.1475m);
        fixture = Do(fixture, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        var map = RacialArsenalTests.Ready(map: true).Arena!;
        fixture = fixture with { Arena = map with { Instance = map.Instance! with { EncounterId = Encounter(fixture).Id } } };
        var change = RacialArsenalTests.Use(RacialCapabilityKind.Przeskok,
            new(RacialArsenalTests.Pin(RacialCapabilityKind.Przeskok), Destination: new(14)), B);
        Assert.True(EnergyRules.Derive(Character(fixture, B)).Value!.Limit < 500);
        Assert.True(EnergyRules.Derive(fixture, Character(fixture, B)).Value!.Limit >= 500);
        var control = await PersistAndResolve(fixture, change, false);
        Assert.Equal(8500, Character(control, B).CurrentEnergy);
        Assert.True(Encounter(control).Pending!.RacialResponse!.Evaded);
        Assert.Equal(1, Encounter(control).Participants.Single(p => p.Profile.CharacterId == B).ReactionsUsed);
        Assert.Equal(Encounter(fixture).RandomCursor, Encounter(control).RandomCursor);
        var revoked = await PersistAndResolve(fixture, change, true, "energy_limit_exceeded");
        Assert.Equal(9000, Character(revoked, B).CurrentEnergy);
        Assert.Equal(0, Encounter(revoked).Participants.Single(p => p.Profile.CharacterId == B).ReactionsUsed);
        Assert.Equal(Encounter(fixture).Participants.Single(p => p.Profile.CharacterId == B).Profile.Position,
            Encounter(revoked).Participants.Single(p => p.Profile.CharacterId == B).Profile.Position);
        Assert.Null(Encounter(revoked).Pending!.RacialResponse);
    }

    [PostgresFact]
    public async Task RozbicieContactRechecksRevokedFlowAndKeepsStructureAndScheduleIntact()
    {
        var fixture = RacialArsenalTests.Both(RacialArsenalTests.KlatkaDefinition(RacialArsenalTests.Ready(map: true)), x: 3.6m);
        fixture = ReactorFlow(fixture, -.09m);
        fixture = Do(fixture, RacialArsenalTests.Use(RacialCapabilityKind.Klatka,
            new(RacialArsenalTests.Pin(RacialCapabilityKind.Klatka), Destination: new(0))));
        var pending = Encounter(fixture).Pending!;
        Assert.Equal("racial-construction", pending.Kind);
        Assert.Equal(B, pending.ReactorId);
        var active = Assert.Single(Character(fixture, A).Resources!.Arsenal!.Active);
        var root = active.EntityId;
        var schedule = Assert.Single(fixture.Timeline!.Effects!, effect => effect.RacialInstanceId == active.Id);
        var originalMap = fixture.Arena!.Instance!;
        var originalParts = originalMap.DynamicEntities.Where(part => part.Id == root || (part.Properties ?? []).Contains("racial-root:" + root)).ToArray();
        Assert.Equal(7, originalParts.Length);
        Assert.All(originalParts, part => Assert.True(SpatialService.Enabled(part)));
        var scene = PerceptionService.Scene(fixture, Encounter(fixture));
        var from = scene.Tokens.Single(t => t.CharacterId == A);
        var to = scene.Tokens.Single(t => t.CharacterId == B);
        var profile = originalMap.Profiles.Single(n => n.CharacterId == A);
        var wall = new Position3(0, -3.05m);
        Assert.False(SpatialService.Ray(scene, from, to));
        Assert.False(SpatialService.Destination(scene, profile, wall));
        var change = RacialArsenalTests.Use(RacialCapabilityKind.Rozbicie,
            new(RacialArsenalTests.Pin(RacialCapabilityKind.Rozbicie), EntityId: root), B) with
        { PhysicalRolls = [new(20, 20)] };
        Assert.True(EnergyRules.Derive(Character(fixture, B)).Value!.Limit < 1563);
        Assert.True(EnergyRules.Derive(fixture, Character(fixture, B)).Value!.Limit >= 1563);
        var control = await PersistAndResolve(fixture, change, false);
        Assert.Equal(7437, Character(control, B).CurrentEnergy);
        Assert.Equal(1, Encounter(control).Participants.Single(p => p.Profile.CharacterId == B).ReactionsUsed);
        Assert.Equal(Encounter(fixture).RandomCursor + 1, Encounter(control).RandomCursor);
        Assert.Null(Encounter(control).Pending);
        Assert.Empty(Character(control, A).Resources!.Arsenal!.Active);
        var controlMap = control.Arena!.Instance!;
        var retained = controlMap.DynamicEntities.Where(part => part.Id == root || (part.Properties ?? []).Contains("racial-root:" + root)).ToArray();
        Assert.Equal(originalParts.Select(part => part.Id).OrderBy(id => id).ToArray(), retained.Select(part => part.Id).OrderBy(id => id).ToArray());
        Assert.All(retained, part =>
        {
            Assert.False(part.Active);
            Assert.False(SpatialService.Enabled(part));
        });
        Assert.Equal(originalMap.GeometryRevision + 1, controlMap.GeometryRevision);
        Assert.Null(RacialArsenalStructures.Find(control, root));
        Assert.DoesNotContain(control.Timeline!.Effects!, effect => effect.RacialInstanceId == active.Id);
        var controlScene = PerceptionService.Scene(control, Encounter(control));
        Assert.True(SpatialService.Ray(controlScene, from, to));
        Assert.True(SpatialService.Destination(controlScene, profile, wall));
        var revoked = await PersistAndResolve(fixture, change, true, "energy_limit_exceeded");
        Assert.Equal(9000, Character(revoked, B).CurrentEnergy);
        Assert.Equal(0, Encounter(revoked).Participants.Single(p => p.Profile.CharacterId == B).ReactionsUsed);
        Assert.Equal(root, Assert.Single(Character(revoked, A).Resources!.Arsenal!.Active).EntityId);
        Assert.Equal(root, Encounter(revoked).Pending!.Plan.RegionId);
        Assert.Equal(Encounter(fixture).RandomCursor, Encounter(revoked).RandomCursor);
        var revokedMap = revoked.Arena!.Instance!;
        Assert.Equal(originalMap.GeometryRevision, revokedMap.GeometryRevision);
        Assert.Equal(JsonSerializer.Serialize(originalMap.DynamicEntities), JsonSerializer.Serialize(revokedMap.DynamicEntities));
        var retainedSchedule = Assert.Single(revoked.Timeline!.Effects!, effect => effect.RacialInstanceId == active.Id);
        Assert.Equal(JsonSerializer.Serialize(schedule), JsonSerializer.Serialize(retainedSchedule));
        var revokedScene = PerceptionService.Scene(revoked, Encounter(revoked));
        Assert.False(SpatialService.Ray(revokedScene, from, to));
        Assert.False(SpatialService.Destination(revokedScene, profile, wall));
    }

    private static CampaignState RegenerationFixture(int rank, decimal hp, decimal adjustment)
    {
        var state = RegenerationTests.Ready(rank, hp);
        var sheet = Character(state, A);
        return AttachRacialFlow(state, sheet with { Resources = sheet.Resources! with { LimitAdjustment = adjustment } });
    }

    [PostgresFact]
    public async Task AutomaticRegenerationRecomputesPersistedFlowAndReplayCannotHealTwice()
    {
        var fixture = RegenerationFixture(4, 500, -.99m);
        var change = new CombatChange(CombatAction.EndTurn, ActorId: A, Reason: "Fixture");
        foreach (var revoke in new[] { false, true })
        {
            var done = await PersistAndResolve(fixture, change, revoke);
            var sheet = Character(done, A);
            var hp = revoke ? 66 : 90;
            var cost = revoke ? 99 : 135;
            Assert.Equal(500 + hp, sheet.CurrentHp);
            Assert.Equal(5000 - cost, sheet.CurrentEnergy);
            var receipt = Assert.Single(sheet.Resources!.Regeneration!.Receipts!);
            Assert.Equal(RegenerationMode.Automatic, receipt.Quote.Mode);
            Assert.Equal(hp, receipt.Quote.HealedHp);
            Assert.Equal(cost, receipt.Quote.EnergyCost);
            Assert.Single(Encounter(done).Events!, e => e.Kind == "regeneration_automatic");
        }
    }

    [PostgresFact]
    public async Task ExpertRegenerationRechecksPersistedWindowAndKeepsUnresolvedImpactOnRejection()
    {
        var fixture = RegenerationFixture(4, 500, -.16m);
        var encounter = Encounter(fixture);
        fixture = fixture with
        {
            Encounters = [encounter with
            {
                Turn = new(B), NextIndex = 2,
                Participants = encounter.Participants.Select(p => p.Profile.CharacterId == B ? p with
                {
                    Profile = p.Profile with { Attacks = [Attack(damage: 600, bonus: 50) with { Recovery = RecoveryOrigin.Conventional }] }
                } : p).ToArray()
            }]
        };
        fixture = Do(fixture, new(CombatAction.Attack, ActorId: B, TargetId: A, AttackId: "hit"));
        fixture = Do(fixture, new(CombatAction.React, ActorId: A, PhysicalRolls: [new(20, 15)]));
        var window = Assert.IsType<RegenerationWindow>(Encounter(fixture).RegenerationWindow);
        Assert.Equal(RegenerationMode.Expert, window.Mode);
        var change = new CombatChange(CombatAction.ResolveRegeneration, ActorId: A, RegenerationWindowId: window.Id,
            RegenerationAccepted: true, Regeneration: new(180, ["wound", window.ImpactId + ":0"], []), Reason: "Fixture");
        var quote = RegenerationCombatRules.Quote(fixture, Encounter(fixture), change);
        Assert.True(quote.IsSuccess, quote.Error);
        var control = await PersistAndResolve(fixture, change, false);
        var healed = Character(control, A);
        Assert.Equal(quote.Value!.HealedHp - 100, healed.CurrentHp);
        Assert.Equal(5000 - quote.Value.EnergyCost, healed.CurrentEnergy);
        Assert.Single(healed.Resources!.Regeneration!.Receipts!);
        Assert.Equal(1, Encounter(control).Participants.Single(p => p.Profile.CharacterId == A).ReactionsUsed);
        Assert.Null(Encounter(control).RegenerationWindow);
        var revoked = await PersistAndResolve(fixture, change, true, "regeneration_expert_insufficient");
        Assert.Equal(window.Id, Encounter(revoked).RegenerationWindow!.Id);
        Assert.Equal(Character(fixture, A).CurrentEnergy, Character(revoked, A).CurrentEnergy);
        Assert.Equal(Encounter(fixture).RandomCursor, Encounter(revoked).RandomCursor);
    }

    [PostgresFact]
    public async Task VitalRegenerationRechecksPersistedWindowAndFallsBackToExactlyOneSave()
    {
        var fixture = Do(SurvivalRulesTests.Survivors(RegenerationFixture(5, 0, -.157m)), new(CombatAction.EndTurn, ActorId: A));
        var window = Assert.IsType<RegenerationWindow>(Encounter(fixture).RegenerationWindow);
        Assert.Equal(RegenerationMode.Vital, window.Mode);
        var change = new CombatChange(CombatAction.ResolveRegeneration, ActorId: A, RegenerationWindowId: window.Id,
            RegenerationAccepted: true, Regeneration: new(100, ["wound"], []), Reason: "Fixture");
        var quote = RegenerationCombatRules.Quote(fixture, Encounter(fixture), change);
        Assert.True(quote.IsSuccess, quote.Error);
        var control = await PersistAndResolve(fixture, change, false);
        var healed = Character(control, A);
        Assert.Equal(quote.Value!.HealedHp, healed.CurrentHp);
        Assert.Equal(5000 - quote.Value.EnergyCost, healed.CurrentEnergy);
        Assert.Single(healed.Resources!.Regeneration!.Receipts!);
        Assert.DoesNotContain(Encounter(control).Events!, e => e.Kind == "death_save");
        var revoked = await PersistAndResolve(fixture, change with { PhysicalRolls = [new(20, 12)] }, true);
        var unpaid = Character(revoked, A);
        Assert.Equal(0, unpaid.CurrentHp);
        Assert.Equal(5000, unpaid.CurrentEnergy);
        Assert.Null(unpaid.Resources!.Regeneration);
        Assert.Null(Encounter(revoked).RegenerationWindow);
        Assert.Single(Encounter(revoked).Events!, e => e.Kind == "death_save");
    }

    private static async Task<CampaignState> PersistAndResolve(CampaignState fixture, CombatChange change, bool revoke, string? expectedError = null)
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"energy-flow-qa2-{Guid.NewGuid():N}@dualidade.test", "GM", "fixture_only_42!");
        var store = new CampaignStore(db);
        var id = await store.Create(gm.Id, Guid.NewGuid(), "Energia QA2 descartavel", default);
        async Task<CampaignState> Read()
        {
            await using var tx = await new CampaignStore(db).Begin(id, default);
            return tx.State;
        }
        async Task Persist(CampaignState state)
        {
            await using var connection = await db.OpenConnectionAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            await using var command = new NpgsqlCommand("UPDATE app_campaigns SET state=$1::jsonb WHERE id=$2", connection, transaction);
            command.Parameters.AddWithValue(JsonSerializer.Serialize(state));
            command.Parameters.AddWithValue(id);
            Assert.Equal(1, await command.ExecuteNonQueryAsync());
            await transaction.CommitAsync();
        }
        var initial = await Read();
        await Persist(fixture with { Id = id, Members = initial.Members, Audit = initial.Audit, Revision = initial.Revision });
        var loaded = await Read();
        if (revoke) await Persist(RevokeFlow(loaded, "EN06"));
        var current = await Read();
        var actor = change.ActorId!.Value;
        Assert.Equal(revoke ? 0m : .35m, ReviewedEnergyFlow.Fraction(current, Character(current, actor)));
        var service = new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System);
        var input = new CampaignCommand(Guid.NewGuid(), current.Revision, CampaignAction.Combat, TargetId: actor, CombatChange: change);
        var snapshot = JsonSerializer.Serialize(current);
        async Task<long> Count(string sql)
        {
            await using var command = db.CreateCommand(sql);
            command.Parameters.AddWithValue(id);
            command.Parameters.AddWithValue(input.CommandId);
            return (long)(await command.ExecuteScalarAsync())!;
        }
        const string receipts = "SELECT count(*) FROM campaign_receipts WHERE campaign_id=$1 AND command_id=$2";
        const string events = "SELECT count(*) FROM campaign_events WHERE campaign_id=$1 AND command_id=$2";
        if (expectedError is not null)
        {
            var result = await service.Execute(id, gm, input);
            Assert.Equal(expectedError, result.Error);
            Assert.Equal(snapshot, JsonSerializer.Serialize(await Read()));
            Assert.Equal(0L, await Count(receipts));
            Assert.Equal(0L, await Count(events));
        }
        else
        {
            var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(id, gm, input)));
            Assert.All(results, r => Assert.True(r.IsSuccess, r.Error));
            var done = await Read();
            Assert.Equal(current.Revision + 1, done.Revision);
            Assert.Equal(current.Audit.Count + 1, done.Audit.Count);
            Assert.Equal(1L, await Count(receipts));
            Assert.Equal(1L, await Count(events));
            var stable = JsonSerializer.Serialize(done);
            service = new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System);
            Assert.True((await service.Execute(id, gm, input)).IsSuccess);
            Assert.Equal(stable, JsonSerializer.Serialize(await Read()));
        }
        return await Read();
    }
}
