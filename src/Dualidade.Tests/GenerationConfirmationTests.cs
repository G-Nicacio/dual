using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using Microsoft.AspNetCore.Identity;
using Npgsql;
using static Dualidade.Tests.CandidateTalentEligibilityTests;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class GenerationConfirmationTests
{
    private static MasteryDefinition[] Definitions() => CandidateMasteryGenerationTests.Authority().Groups.Select(g => g.Definition).ToArray();

    private static CampaignState Catalog(CampaignState state) => state with
    {
        TalentCatalog = [Node("complete", 4)],
        TalentRevisionHistory = [],
        MasteryCatalog = Definitions()
    };

    private static CandidateBuildPreview Preview(CampaignState state, string id, ulong slot, bool equipped = false)
    {
        var seed = CandidateAttributeGenerationTests.Seed();
        var attrs = CandidateAttributeGenerationTests.Value(CandidateAttributeGeneration.Build(
            new(id, RacialOrigin.Human, CharacterClass.Martial, 1, "Human fixture"),
            new(1, FixedEnergyStock: 10_000), seed, "fixture", slot));
        var skills = CandidateSkillGenerationTests.Value(CandidateSkillGeneration.Build(attrs, new(), seed, "fixture", slot));
        var masteries = CandidateMasteryGenerationTests.Value(CandidateMasteryGeneration.Build(skills, new(),
            CandidateMasteryGenerationTests.Authority() with { CandidateId = id }, seed, "fixture", slot));
        var context = Context(state);
        context = context with
        {
            CandidateId = id,
            Evidence = context.Evidence.Select(e => e.Gate == CatalogGate.EligibilityAndKnowledge
                ? e with { Context = VerifiedTalentContext.Scope(state, id, "candidate-context") } : e).ToArray()
        };
        var talents = CandidateTalentGeneration.Build(masteries, new(), context);
        Assert.Equal(FiniteSearchStatus.ValidDomain, talents.Status);
        var foundation = Assert.IsType<CandidateFoundation>(CandidateFoundation.Bind(masteries, talents.Build!).Value);
        var equipmentAuthority = CandidateEquipmentGenerationTests.Authority() with { CandidateId = id, Campaign = state };
        var recipe = new CandidateEquipmentRecipe([]);
        if (equipped)
        {
            var tool = CandidateEquipmentGenerationTests.Model("tool", ItemKind.Tool);
            var fixture = CandidateEquipmentGenerationTests.Authority(tool);
            var equipmentState = state with { Assets = fixture.Campaign.Assets };
            var evidence = CatalogGateRules.Inspect(equipmentState).Value!.Where(item => item.Entry.Key.Kind == CatalogDefinitionKind.Item)
                .SelectMany(item => Enum.GetValues<CatalogGate>().Select(gate => new CatalogGateEvidence(item.Entry.Key, gate,
                    CatalogGateState.Confirmed, "fixture", gate == CatalogGate.EligibilityAndKnowledge
                        ? VerifiedTalentContext.Scope(equipmentState, id, "fixture") : null))).ToArray();
            equipmentAuthority = fixture with { CandidateId = id, Campaign = equipmentState, Evidence = evidence };
            recipe = new([new("tool", EquipmentPlacement.Carried, [new("item", CandidateEquipmentGenerationTests.Pin(tool))])]);
        }
        var equipment = CandidateEquipmentGeneration.Build(foundation, recipe, equipmentAuthority, seed, "fixture", slot);
        Assert.True(equipment.IsSuccess, equipment.Error);
        var result = CandidateBuildPreviewRules.Assemble(foundation, equipment.Value!, new(), new([]),
            CandidateCapabilityGenerationTests.Authority() with { CandidateId = id, Campaign = state }, seed, "fixture", slot);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    [Fact]
    public void MaterializationPreservesExactSheetAndRejectsChangedCatalogOrUnrepresentedLoadout()
    {
        var state = Catalog(Campaign());
        var preview = Preview(state, "npc", 0);
        var result = CandidateCanonicalSheet.Materialize(preview, state, "npc");
        Assert.True(result.IsSuccess, result.Error);
        var sheet = result.Value!;
        Assert.Equal(preview.Foundation.Spent, SheetRules.Spent(sheet));
        Assert.Equal(preview.Resources.CurrentHp, sheet.CurrentHp);
        Assert.Equal(preview.Resources.CurrentEnergy, sheet.CurrentEnergy);
        Assert.Equal(preview.Foundation.Attributes.EnergyStock.Value, sheet.Secrets.EnergyStock);
        Assert.Equal("Human fixture", sheet.Profile.ApparentRace);
        Assert.Equal(RacialOrigin.Human, sheet.RacialIdentity!.Origin);
        Assert.False(sheet.AllocationPending);
        Assert.Equal(SheetDisclosure.None, sheet.Disclosure);
        Assert.Equal("generation_materialization_mastery_changed", CandidateCanonicalSheet.Materialize(preview, state with { MasteryCatalog = [] }, "npc").Error);
        Assert.Equal("generation_materialization_talent_changed", CandidateCanonicalSheet.Materialize(preview, state with { TalentCatalog = [] }, "npc").Error);
        Assert.Equal("generation_materialization_mastery_policy_changed", CandidateCanonicalSheet.Materialize(preview,
            state with { MasteryRankCosts = [0, 1, 2, 3, 4, 5] }, "npc").Error);
        Assert.False(CandidateCanonicalSheet.Materialize(preview, state with { Revision = state.Revision + 1 }, "npc").IsSuccess);
        Assert.Equal("generation_materialization_unsupported", CandidateCanonicalSheet.Materialize(Preview(state, "npc", 0, true), state, "npc").Error);
    }

    private sealed class Resolver : IGenerationReplayResolver
    {
        public Result<CandidateBuildPreview> Rebuild(CampaignState state, GenerationReplaySnapshot snapshot, GenerationReplayEntry entry) =>
            Result<CandidateBuildPreview>.Success(Preview(state, entry.CandidateId, entry.Slot));
    }

    private static async Task<UserIdentity> User(NpgsqlDataSource db) =>
        await new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System)
            .Provision($"confirm-{Guid.NewGuid():N}@dualidade.test", "Confirmation fixture", "fixture_password_only_42!");

    private static async Task<CampaignState> Read(CampaignStore store, Guid campaign)
    {
        await using var tx = await store.Begin(campaign, default);
        return tx.State;
    }

    private static async Task<CampaignState> Fixture(NpgsqlDataSource db, CampaignStore store, UserIdentity gm, UserIdentity player)
    {
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Confirmation fixture", default);
        var state = Catalog(await Read(store, campaign));
        state.Members.Add(new(player.Id, CampaignRole.Player));
        // Isolated test fixture only; no production authorization or catalog admission is implied.
        await using var query = db.CreateCommand("UPDATE app_campaigns SET state=$1::jsonb WHERE id=$2");
        query.Parameters.AddWithValue(JsonSerializer.Serialize(state));
        query.Parameters.AddWithValue(campaign);
        await query.ExecuteNonQueryAsync();
        return await Read(store, campaign);
    }

    private static async Task<GenerationReplaySelection> Draft(CampaignStore store, CampaignState state, UserIdentity gm,
        Guid draft, long expectedRevision = 0, bool omitSecondName = false)
    {
        var seed = CandidateAttributeGenerationTests.Seed();
        var entries = new List<GenerationReplayEntry>();
        for (ulong slot = 0; slot < 2; slot++)
        {
            var id = $"person-{slot}";
            var seal = CandidateReplaySeal.Capture(Preview(state, id, slot), state.Id, state.Revision, id);
            Assert.True(seal.IsSuccess, seal.Error);
            var recipe = omitSecondName && slot == 1 ? JsonSerializer.SerializeToElement(new Dictionary<string, string>())
                : JsonSerializer.SerializeToElement(new { Name = id });
            entries.Add(new(id, id, "fixture", slot, 0, "fixture-v1", recipe, seal.Value!));
        }
        var snapshot = new GenerationReplaySnapshot(1, state.Id, state.Revision, "fixture-batch",
            new(seed.BatchSeed, seed.AlgorithmVersion, seed.RulesVersion, seed.CatalogVersion, seed.TemplateVersion), entries, SheetRules.MasteryBudgetVersion);
        var encoded = GenerationReplayCodec.Encode(snapshot);
        Assert.True(encoded.IsSuccess, encoded.Error);
        var saved = await new GenerationDraftService(store).Save(state.Id, gm, new(draft, expectedRevision, state.Revision, 1, encoded.Value!));
        Assert.True(saved.IsSuccess, saved.Error);
        var document = saved.Value!.Document;
        return new(draft, document.Revision, document.CampaignRevision, document.SnapshotHash, entries.Select(e => e.EntryId).ToArray());
    }

    private static async Task<long> Count(NpgsqlDataSource db, string table, Guid campaign)
    {
        await using var query = db.CreateCommand($"SELECT count(*) FROM {table} WHERE campaign_id=$1");
        query.Parameters.AddWithValue(campaign);
        return (long)(await query.ExecuteScalarAsync())!;
    }

    [PostgresFact]
    public async Task ConfirmationIsAtomicPrivateAndIdempotentAcrossConcurrentRetries()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        await new PostgresStore(db).Migrate();
        var store = new CampaignStore(db);
        var gm = await User(db);
        var player = await User(db);
        var state = await Fixture(db, store, gm, player);
        var before = JsonSerializer.Serialize(AccessPolicy.Project(state, player.Id));
        var request = await Draft(store, state, gm, Guid.NewGuid());
        var service = new GenerationConfirmationService(store, new Resolver(), TimeProvider.System);
        var command = Guid.NewGuid();
        Assert.Equal("not_found", (await service.Confirm(state.Id, player, command, request)).Error);
        var attempts = await Task.WhenAll(service.Confirm(state.Id, gm, command, request), service.Confirm(state.Id, gm, command, request));
        Assert.All(attempts, result => Assert.True(result.IsSuccess, result.Error));
        var first = attempts[0].Value!;
        Assert.Equal(JsonSerializer.Serialize(first), JsonSerializer.Serialize(attempts[1].Value));
        Assert.Equal(2, first.Characters.Length);
        var after = await Read(store, state.Id);
        Assert.Equal(state.Revision + 1, after.Revision);
        Assert.Equal(2, after.Characters.Count);
        Assert.All(after.Characters, c => { Assert.False(c.CampaignVisible); Assert.NotNull(c.Sheet); });
        Assert.Equal(before, JsonSerializer.Serialize(AccessPolicy.Project(after, player.Id)));
        Assert.Equal(2L, await Count(db, "campaign_events", state.Id));
        Assert.Equal(2L, await Count(db, "campaign_outbox", state.Id));
        Assert.Equal(1L, await Count(db, "generation_confirmation_receipts", state.Id));
        Assert.Equal(2L, await Count(db, "generation_confirmed_candidates", state.Id));
        Assert.Equal("idempotency_conflict", (await service.Confirm(state.Id, gm, command, request with { EntryIds = ["person-0"] })).Error);
        Assert.Equal("stale_revision", (await service.Confirm(state.Id, gm, Guid.NewGuid(), request)).Error);
        var refreshed = await Draft(store, after, gm, request.DraftId, request.DraftRevision);
        Assert.Equal("generation_candidate_already_confirmed", (await service.Confirm(state.Id, gm, Guid.NewGuid(), refreshed)).Error);
        Assert.Equal(2, (await Read(store, state.Id)).Characters.Count);
    }

    [PostgresFact]
    public async Task OptionalPlacementIsAtomicAndIdempotentWithConfirmation()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var store = new CampaignStore(db);
        var gm = await User(db);
        var player = await User(db);
        var state = GenerationPlacementTests.ArenaFixture(await Fixture(db, store, gm, player));
        await using (var query = db.CreateCommand("UPDATE app_campaigns SET state=$1::jsonb WHERE id=$2"))
        {
            query.Parameters.AddWithValue(JsonSerializer.Serialize(state));
            query.Parameters.AddWithValue(state.Id);
            await query.ExecuteNonQueryAsync();
        }
        state = await Read(store, state.Id);
        var before = JsonSerializer.Serialize(state);
        var playerBefore = JsonSerializer.Serialize(AccessPolicy.Project(state, player.Id));
        var request = await Draft(store, state, gm, Guid.NewGuid());
        var service = new GenerationConfirmationService(store, new Resolver(), TimeProvider.System);
        var command = Guid.NewGuid();
        var invalid = request with { Placement = GenerationPlacementTests.Plan(state, new(3, 3), new(6, 6)) };
        Assert.Equal("spatial_invalid_placement", (await service.Confirm(state.Id, gm, command, invalid)).Error);
        Assert.Equal(before, JsonSerializer.Serialize(await Read(store, state.Id)));
        Assert.Equal(0L, await Count(db, "generation_confirmation_receipts", state.Id));
        var valid = request with { Placement = GenerationPlacementTests.Plan(state, new(3, 3), new(8, 8)) };
        var result = await service.Confirm(state.Id, gm, command, valid);
        Assert.True(result.IsSuccess, result.Error);
        var after = await Read(store, state.Id);
        Assert.Equal(4, after.Characters.Count);
        Assert.Equal(4, after.Encounters!.Single().Participants.Length);
        Assert.Equal(state.Encounters!.Single().RandomCursor, after.Encounters!.Single().RandomCursor);
        Assert.Equal(state.Timeline?.Seconds, after.Timeline?.Seconds);
        Assert.Equal(playerBefore, JsonSerializer.Serialize(AccessPolicy.Project(after, player.Id)));
        Assert.Equal(JsonSerializer.Serialize(result.Value), JsonSerializer.Serialize((await service.Confirm(state.Id, gm, command, valid)).Value));
        Assert.Equal("idempotency_conflict", (await service.Confirm(state.Id, gm, command, request)).Error);
    }

    // A outbox é a última escrita da confirmação: recibo, candidatos, estado e evento já foram tentados quando ela falha.
    [PostgresFact]
    public async Task OutboxFailureDuringConfirmationRollsBackEveryWriteAndTheSameCommandCanRetry()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var store = new CampaignStore(db);
        var gm = await User(db);
        var state = await Fixture(db, store, gm, await User(db));
        var frozen = JsonSerializer.Serialize(state);
        var service = new GenerationConfirmationService(store, new Resolver(), TimeProvider.System);
        var request = await Draft(store, state, gm, Guid.NewGuid());
        var drafts = await Count(db, "generation_draft_revisions", state.Id);
        var command = Guid.NewGuid();
        await using (var fail = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_confirmation_outbox_reject CHECK(false) NOT VALID"))
            await fail.ExecuteNonQueryAsync();
        try
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() => service.Confirm(state.Id, gm, command, request));
            Assert.Equal("fixture_confirmation_outbox_reject", error.ConstraintName);
            Assert.Equal(frozen, JsonSerializer.Serialize(await Read(store, state.Id)));
            Assert.Equal(0L, await Count(db, "generation_confirmation_receipts", state.Id));
            Assert.Equal(0L, await Count(db, "generation_confirmed_candidates", state.Id));
            Assert.Equal(1L, await Count(db, "campaign_events", state.Id));
            Assert.Equal(1L, await Count(db, "campaign_outbox", state.Id));
            Assert.Equal(drafts, await Count(db, "generation_draft_revisions", state.Id));
        }
        finally
        {
            await using var cleanup = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_confirmation_outbox_reject");
            await cleanup.ExecuteNonQueryAsync();
        }
        var retry = await service.Confirm(state.Id, gm, command, request);
        Assert.True(retry.IsSuccess, retry.Error);
        Assert.Equal(2, (await Read(store, state.Id)).Characters.Count);
        Assert.Equal(2L, await Count(db, "campaign_outbox", state.Id));
    }

    [PostgresFact]
    public async Task InvalidSecondCandidateAndDatabaseFailureLeaveNoCanonicalWrites()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var store = new CampaignStore(db);
        var gm = await User(db);
        var player = await User(db);
        var state = await Fixture(db, store, gm, player);
        var frozen = JsonSerializer.Serialize(state);
        var service = new GenerationConfirmationService(store, new Resolver(), TimeProvider.System);
        var bad = await Draft(store, state, gm, Guid.NewGuid(), omitSecondName: true);
        Assert.Equal("generation_confirmation_name_required", (await service.Confirm(state.Id, gm, Guid.NewGuid(), bad)).Error);
        var valid = await Draft(store, state, gm, Guid.NewGuid());
        var command = Guid.NewGuid();
        // Reject the final event after receipt, candidate mapping and campaign UPDATE have been attempted.
        await using (var fail = db.CreateCommand("ALTER TABLE campaign_events ADD CONSTRAINT fixture_confirmation_reject CHECK (event->>'Action' <> 'ConfirmGeneration') NOT VALID"))
            await fail.ExecuteNonQueryAsync();
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => service.Confirm(state.Id, gm, command, valid));
            Assert.Equal(frozen, JsonSerializer.Serialize(await Read(store, state.Id)));
            Assert.Equal(0L, await Count(db, "generation_confirmation_receipts", state.Id));
            Assert.Equal(0L, await Count(db, "generation_confirmed_candidates", state.Id));
            Assert.Equal(1L, await Count(db, "campaign_events", state.Id));
            Assert.Equal(1L, await Count(db, "campaign_outbox", state.Id));
        }
        finally
        {
            await using var cleanup = db.CreateCommand("ALTER TABLE campaign_events DROP CONSTRAINT fixture_confirmation_reject");
            await cleanup.ExecuteNonQueryAsync();
        }
        var retry = await service.Confirm(state.Id, gm, command, valid);
        Assert.True(retry.IsSuccess, retry.Error);
        Assert.Equal(2, (await Read(store, state.Id)).Characters.Count);
    }

    private sealed class AdministrativeCodec : IInviteCodec
    {
        public string Protect(string code) => code;
        public string Unprotect(string code) => code;
    }

    [PostgresFact]
    public async Task AdministrativeRebalanceOfConfirmedNpcPreservesIdentityAndAppendsHistoryOnce()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var store = new CampaignStore(db);
        var gm = await User(db);
        var player = await User(db);
        var state = await Fixture(db, store, gm, player);
        var selection = await Draft(store, state, gm, Guid.NewGuid());
        var confirmed = await new GenerationConfirmationService(store, new Resolver(), TimeProvider.System)
            .Confirm(state.Id, gm, Guid.NewGuid(), selection);
        Assert.True(confirmed.IsSuccess, confirmed.Error);
        var id = confirmed.Value!.Characters[0].CharacterId;
        var before = await Read(store, state.Id);
        var character = before.Characters.Single(c => c.Id == id);
        var sheet = character.Sheet!;
        var source = sheet.Skills.First(s => s.Id != "manipulation" && s.Points > 0);
        var destination = sheet.Skills.First(s => s.Id != "manipulation" && s.Id != source.Id && s.Points < 10);
        var points = sheet.Skills.Select(s => new SkillInvestment(s.Id, s.Points + (s.Id == destination.Id ? 1 : s.Id == source.Id ? -1 : 0))).ToArray();
        var command = new CampaignCommand(Guid.NewGuid(), before.Revision, CampaignAction.ChangeSheet, TargetId: id,
            SheetChange: new(SheetAction.AdministrativeRebalance, Reason: "Fixture administrative correction", SkillPoints: points));
        var service = new CampaignService(store, new AdministrativeCodec(), TimeProvider.System);
        var frozen = JsonSerializer.Serialize(before);
        Assert.Equal("not_found", (await service.PreviewSheet(state.Id, player, command)).Error);
        Assert.Equal("not_found", (await service.Execute(state.Id, player, command)).Error);
        var preview = await service.PreviewSheet(state.Id, gm, command);
        Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(destination.Points + 1, preview.Value!.Skills.Single(s => s.Id == destination.Id).Points);
        Assert.Equal(frozen, JsonSerializer.Serialize(await Read(store, state.Id)));
        var attempts = await Task.WhenAll(service.Execute(state.Id, gm, command), service.Execute(state.Id, gm, command));
        Assert.All(attempts, attempt => Assert.True(attempt.IsSuccess, attempt.Error));
        var after = await Read(store, state.Id);
        var edited = after.Characters.Single(c => c.Id == id);
        var revised = edited.Sheet!;
        Assert.Equal(before.Revision + 1, after.Revision);
        Assert.Equal(character.Revision + 1, edited.Revision);
        Assert.Equal(before.Characters.Count, after.Characters.Count);
        Assert.False(edited.CampaignVisible);
        Assert.Equal(sheet.RacialIdentity, revised.RacialIdentity);
        Assert.Equal(sheet.CurrentHp, revised.CurrentHp);
        Assert.Equal(sheet.CurrentEnergy, revised.CurrentEnergy);
        Assert.Equal(sheet.Talents, revised.Talents);
        Assert.Equal(sheet.Masteries, revised.Masteries);
        Assert.Equal((sheet.History ?? []).Length + 1, revised.History!.Length);
        Assert.Equal(command.CommandId, revised.History![^1].CommandId);
        Assert.Equal("AdministrativeRebalance", revised.History![^1].Action);
        Assert.Equal(command.SheetChange!.Reason, after.Audit.Single(a => a.CommandId == command.CommandId).Reason);
        Assert.Equal(JsonSerializer.Serialize(AccessPolicy.Project(before, player.Id)), JsonSerializer.Serialize(AccessPolicy.Project(after, player.Id)));
        Assert.Equal("stale_revision", (await service.Execute(state.Id, gm, command with { CommandId = Guid.NewGuid() })).Error);
        Assert.Equal(JsonSerializer.Serialize(after), JsonSerializer.Serialize(await Read(store, state.Id)));
    }

}
