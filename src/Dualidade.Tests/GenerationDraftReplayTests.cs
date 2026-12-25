using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using static Dualidade.Tests.CandidateTalentEligibilityTests;

namespace Dualidade.Tests;

public sealed class GenerationDraftReplayTests
{
    private static readonly UserIdentity Gm = new(Guid.Parse("00000000-0000-0000-0000-000000000099"), "gm@fixture.test", "GM");
    private static CampaignState State() => Campaign(Node("complete", 4)) with { Members = [new(Gm.Id, CampaignRole.GameMaster)] };
    private static string Hash(string json) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    private static CandidateBuildPreview Preview(decimal weight = 1, string id = "npc") => CandidateRefinementTests.Make(weight, candidateId: id);

    private static GenerationReplayEntry Entry(string entryId = "first", string candidateId = "npc", ulong slot = 0, decimal weight = 1)
    {
        var state = State();
        var seal = CandidateReplaySeal.Capture(Preview(weight, candidateId), state.Id, state.Revision, candidateId);
        Assert.True(seal.IsSuccess, seal.Error);
        return new(entryId, candidateId, "fixture", slot, 0, "fixture-v1", JsonSerializer.SerializeToElement(new { Weight = weight }), seal.Value!);
    }

    private static GenerationReplaySnapshot Snapshot(params GenerationReplayEntry[] entries)
    {
        var state = State();
        var seed = CandidateAttributeGenerationTests.Seed();
        return new(1, state.Id, state.Revision, "batch", new(seed.BatchSeed, seed.AlgorithmVersion,
            seed.RulesVersion, seed.CatalogVersion, seed.TemplateVersion), entries, SheetRules.MasteryBudgetVersion);
    }

    [Fact]
    public async Task LegacyReplaySnapshotRemainsReadableButCannotBeRebuiltOrReencoded()
    {
        var snapshot = Snapshot(Entry()) with { MasteryBudgetVersion = null };
        var legacyJson = JsonSerializer.Serialize(snapshot);
        var decoded = GenerationReplayCodec.Decode(legacyJson);
        Assert.True(decoded.IsSuccess, decoded.Error);
        Assert.Null(decoded.Value!.MasteryBudgetVersion);
        Assert.Equal("invalid_generation_replay_snapshot", GenerationReplayCodec.Encode(snapshot).Error);

        var state = State();
        var gm = new UserIdentity(state.Members.Single().UserId, "gm@fixture.test", "GM fixture");
        var draftId = Guid.NewGuid();
        var document = new GenerationDraftDocument(state.Id, draftId, 1, state.Revision, gm.Id, 1,
            legacyJson, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(legacyJson))));
        var store = new Store(state, document);
        var resolver = new Resolver((_, _) => throw new InvalidOperationException("Legacy replay must not invoke the resolver."));
        var service = new GenerationDraftReplayService(store, resolver);
        var result = await service.Prepare(state.Id, gm, new(draftId, 1, state.Revision, document.SnapshotHash, ["first"]));
        Assert.Equal("generation_replay_mastery_budget_version_invalid", result.Error);
        Assert.Equal(0, resolver.Calls);
        Assert.Equal(0, store.Writes);
        Assert.Equal(legacyJson, document.SnapshotJson);
    }

    [Fact]
    public void CodecPreservesRecipePinsSeedAndAlternativeIdentityWithoutTrustingSerializedPreview()
    {
        var snapshot = Snapshot(Entry(), Entry("alternative", weight: 20));
        var encoded = GenerationReplayCodec.Encode(snapshot);
        Assert.True(encoded.IsSuccess, encoded.Error);
        var decoded = GenerationReplayCodec.Decode(encoded.Value);
        Assert.True(decoded.IsSuccess, decoded.Error);
        Assert.Equal(snapshot.Seed, decoded.Value!.Seed);
        Assert.Equal(snapshot.CampaignId, decoded.Value!.CampaignId);
        Assert.Equal(snapshot.Entries.Select(e => e.PreviewHash), decoded.Value!.Entries.Select(e => e.PreviewHash));
        Assert.Equal(20m, decoded.Value!.Entries[1].Recipe.GetProperty("Weight").GetDecimal());
        Assert.Equal(encoded.Value, GenerationReplayCodec.Encode(decoded.Value!).Value);
        Assert.DoesNotContain("Weight", decoded.Value!.ToString());
    }

    [Fact]
    public void InvalidVersionsDuplicatePropertiesAndExtraFieldsFailClosed()
    {
        var snapshot = Snapshot(Entry());
        var json = GenerationReplayCodec.Encode(snapshot).Value!;
        Assert.False(GenerationReplayCodec.Decode("{}").IsSuccess);
        Assert.False(GenerationReplayCodec.Decode(json.Replace("\"FormatVersion\":1", "\"FormatVersion\":2")).IsSuccess);
        Assert.False(GenerationReplayCodec.Decode(json.Replace("\"FormatVersion\":1", "\"FormatVersion\":1,\"FormatVersion\":1")).IsSuccess);
        Assert.False(GenerationReplayCodec.Decode(json.Replace("\"Weight\":1", "\"Weight\":1,\"Weight\":2")).IsSuccess);
        Assert.False(GenerationReplayCodec.Decode(json.Insert(1, "\"UntrustedEvidence\":true,")).IsSuccess);
        Assert.False(GenerationReplayCodec.Encode(snapshot with { Seed = snapshot.Seed with { AlgorithmVersion = 99 } }).IsSuccess);
        Assert.False(GenerationReplayCodec.Encode(snapshot with { Entries = [Entry(), Entry()] }).IsSuccess);
        Assert.False(GenerationReplayCodec.Encode(Snapshot(Entry(), Entry("alias", "other"))).IsSuccess);
        Assert.False(GenerationReplayCodec.Decode(new string(' ', GenerationDraftService.MaximumSnapshotBytes + 1)).IsSuccess);
    }

    [Fact]
    public void SealIsRepeatableButRejectsTamperingAndWrongScope()
    {
        var state = State();
        var a = Preview();
        var first = CandidateReplaySeal.Capture(a, state.Id, state.Revision, "npc");
        Assert.True(first.IsSuccess, first.Error);
        Assert.Equal(first.Value, CandidateReplaySeal.Capture(Preview(), state.Id, state.Revision, "npc").Value);
        Assert.NotEqual(first.Value, CandidateReplaySeal.Capture(Preview(20), state.Id, state.Revision, "npc").Value);
        Assert.False(CandidateReplaySeal.Capture(a, state.Id, state.Revision + 1, "npc").IsSuccess);
        Assert.False(CandidateReplaySeal.Capture(a, Guid.NewGuid(), state.Revision, "npc").IsSuccess);
        Assert.False(CandidateReplaySeal.Capture(a, state.Id, state.Revision, "other").IsSuccess);
        Assert.False(CandidateReplaySeal.Capture(a with { Resources = a.Resources with { CurrentHp = 1 } }, state.Id, state.Revision, "npc").IsSuccess);
    }

    private sealed class Store(CampaignState state, GenerationDraftDocument document) : IGenerationDraftStore
    {
        public int Reads { get; private set; }
        public int Writes { get; private set; }
        public bool Locked { get; private set; }
        public Task<IGenerationDraftTransaction> BeginDraft(Guid campaign, CancellationToken ct)
        {
            if (campaign != state.Id)
                throw new KeyNotFoundException();
            Locked = true;
            return Task.FromResult<IGenerationDraftTransaction>(new Transaction(this, state, document));
        }

        private sealed class Transaction(Store owner, CampaignState state, GenerationDraftDocument document) : IGenerationDraftTransaction
        {
            public CampaignState State => state;
            public Task<GenerationDraftDocument?> ReadLatest(Guid draft, CancellationToken ct)
            {
                owner.Reads++;
                return Task.FromResult<GenerationDraftDocument?>(draft == document.DraftId ? document : null);
            }
            public Task<GenerationDraftDocument?> ReadRevision(Guid draft, long revision, CancellationToken ct) =>
                throw new NotSupportedException();

            public Task<GenerationDraftDocument[]> ReadLatestPage(Guid? after, int limit, int[] formats, bool inside, CancellationToken ct) =>
                throw new NotSupportedException();

            public Task<string[]> ConfirmedCandidates(Guid draft, CancellationToken ct) =>
                throw new NotSupportedException();

            public Task Append(GenerationDraftDocument document, CancellationToken ct)
            {
                owner.Writes++;
                throw new InvalidOperationException("Preparation must never append.");
            }
            public ValueTask DisposeAsync()
            {
                owner.Locked = false;
                return ValueTask.CompletedTask;
            }
        }
    }

    private sealed class Resolver(Func<CampaignState, GenerationReplayEntry, Result<CandidateBuildPreview>> build) : IGenerationReplayResolver
    {
        public int Calls { get; private set; }
        public Result<CandidateBuildPreview> Rebuild(CampaignState state, GenerationReplaySnapshot snapshot, GenerationReplayEntry entry)
        {
            Calls++;
            return build(state, entry);
        }
    }

    private static (GenerationDraftDocument Document, GenerationReplaySelection Request) Saved(GenerationReplaySnapshot snapshot, params string[] ids)
    {
        var encoded = GenerationReplayCodec.Encode(snapshot);
        Assert.True(encoded.IsSuccess, encoded.Error);
        var json = encoded.Value!;
        var document = new GenerationDraftDocument(snapshot.CampaignId, Guid.NewGuid(), 1, snapshot.CampaignRevision,
            Gm.Id, 1, json, Hash(json));
        return (document, new(document.DraftId, document.Revision, document.CampaignRevision, document.SnapshotHash, ids));
    }

    [Fact]
    public async Task PreparationRebuildsEverySelectedEntryUnderLockAndNeverWrites()
    {
        var state = State();
        var saved = Saved(Snapshot(Entry(), Entry("second", "other", 1)), "second", "first");
        var store = new Store(state, saved.Document);
        var before = JsonSerializer.Serialize(state);
        var resolver = new Resolver((locked, entry) =>
        {
            Assert.True(store.Locked);
            Assert.Same(state, locked);
            return Result<CandidateBuildPreview>.Success(Preview(entry.Recipe.GetProperty("Weight").GetDecimal(), entry.CandidateId));
        });
        var result = await new GenerationDraftReplayService(store, resolver).Prepare(state.Id, Gm, saved.Request);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(new[] { "second", "first" }, result.Value!.EntryIds);
        Assert.Equal(2, resolver.Calls);
        Assert.Equal(0, store.Writes);
        Assert.False(store.Locked);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public async Task UnauthorizedStaleAndCorruptRequestsNeverReachResolver()
    {
        var state = State();
        var saved = Saved(Snapshot(Entry()), "first");
        var store = new Store(state, saved.Document);
        var resolver = new Resolver((_, _) => throw new InvalidOperationException());
        var service = new GenerationDraftReplayService(store, resolver);
        var other = new UserIdentity(Guid.NewGuid(), "other@fixture.test", "Other");
        Assert.Equal("not_found", (await service.Prepare(state.Id, other, saved.Request)).Error);
        Assert.Equal(0, store.Reads);
        Assert.Equal("stale_generation_draft_revision", (await service.Prepare(state.Id, Gm, saved.Request with { DraftRevision = 2 })).Error);
        var stale = new GenerationDraftReplayService(new Store(state with { Revision = state.Revision + 1 }, saved.Document), resolver);
        Assert.Equal("stale_revision", (await stale.Prepare(state.Id, Gm, saved.Request)).Error);
        var corrupt = new GenerationDraftReplayService(new Store(state, saved.Document with { SnapshotJson = "{}" }), resolver);
        Assert.Equal("generation_draft_integrity_invalid", (await corrupt.Prepare(state.Id, Gm, saved.Request)).Error);
        Assert.Equal(0, resolver.Calls);
    }

    [Fact]
    public async Task SelectingTwoAlternativesOfOnePersonOrUnknownEntryIsRejectedBeforeRebuild()
    {
        var state = State();
        var saved = Saved(Snapshot(Entry(), Entry("alternative", weight: 20)), "first", "alternative");
        var resolver = new Resolver((_, _) => throw new InvalidOperationException());
        var service = new GenerationDraftReplayService(new Store(state, saved.Document), resolver);
        Assert.Equal("generation_replay_duplicate_individual", (await service.Prepare(state.Id, Gm, saved.Request)).Error);
        Assert.Equal("generation_replay_unknown_entry", (await service.Prepare(state.Id, Gm, saved.Request with { EntryIds = ["missing"] })).Error);
        Assert.Equal("invalid_generation_replay_selection", (await service.Prepare(state.Id, Gm, saved.Request with { EntryIds = ["first", "first"] })).Error);
        Assert.Equal(0, resolver.Calls);
    }

    [Fact]
    public async Task ChangedOrUnverifiableSecondCandidateRejectsWholeSelectionWithoutWrites()
    {
        var state = State();
        var saved = Saved(Snapshot(Entry(), Entry("second", "other", 1)), "first", "second");
        var store = new Store(state, saved.Document);
        var changed = new Resolver((_, entry) => Result<CandidateBuildPreview>.Success(Preview(entry.EntryId == "second" ? 20 : 1, entry.CandidateId)));
        var result = await new GenerationDraftReplayService(store, changed).Prepare(state.Id, Gm, saved.Request);
        Assert.Equal("generation_replay_preview_changed", result.Error);
        Assert.Null(result.Value);
        Assert.Equal(2, changed.Calls);
        var missing = new Resolver((_, _) => Result<CandidateBuildPreview>.Fail("fixture_missing_evidence"));
        Assert.Equal("generation_replay_revalidation_failed", (await new GenerationDraftReplayService(store, missing).Prepare(state.Id, Gm, saved.Request)).Error);
        Assert.Equal(0, store.Writes);
    }

    [Fact]
    public async Task StoredEnvelopeFromAnotherCampaignCannotBeRelabeled()
    {
        var state = State();
        var saved = Saved(Snapshot(Entry()) with { CampaignId = Guid.NewGuid() }, "first");
        var resolver = new Resolver((_, _) => throw new InvalidOperationException());
        var store = new Store(state, saved.Document with { CampaignId = state.Id });
        Assert.Equal("generation_replay_scope_mismatch", (await new GenerationDraftReplayService(store, resolver).Prepare(state.Id, Gm, saved.Request)).Error);
        Assert.Equal(0, resolver.Calls);
    }
}
