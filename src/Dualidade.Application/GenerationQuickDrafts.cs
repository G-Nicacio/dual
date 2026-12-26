using System.Text.Json;
using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

// Lesão que o NPC já traz (D09-117), descrita pelo mestre com a fonte. Vai para o mesmo registro de lesões da ficha.
// Não tira HP, não aplica penalidade e não diz como aconteceu. Neurológica é a marca que o motor já usa para limitar a regeneração.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record GenerationQuickInitialInjury([property: JsonRequired] string Region, [property: JsonRequired] string Condition,
    [property: JsonRequired] string Source, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Neurological = false);

// Déficit de HP ou Energy com que o NPC nasce (D09-116, D09-117), digitado pelo mestre com a fonte. Conta a partir do máximo
// da ficha integral, em número ou na porcentagem que resta; as duas formas não se somam no mesmo recurso. Não é lesão, evento, descanso nem recuperação, e não muda a prévia. Lesão é outro campo: um não implica o outro.
public sealed record GenerationQuickInitialState(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InitialResourceDeficit? Hp = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InitialResourceDeficit? Energy = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickInitialInjury[]? Injuries = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InitialResourceShare? HpShare = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InitialResourceShare? EnergyShare = null)
{
    public const int MaximumInjuries = 10;

    // A revisão do rascunho é comparada por valor, e uma lista só se compara por referência.
    public bool Equals(GenerationQuickInitialState? other) => other is not null && Hp == other.Hp && Energy == other.Energy
        && HpShare == other.HpShare && EnergyShare == other.EnergyShare
        && (Injuries is null ? other.Injuries is null : other.Injuries is not null && Injuries.SequenceEqual(other.Injuries));
    public override int GetHashCode() => HashCode.Combine(Hp, Energy, HpShare, EnergyShare, Injuries?.Length);

    // Teto e casas decimais são operacionais desta tela, não regra da ficha.
    internal static bool Valid(GenerationQuickInitialState? state) => state is null
        || ((state.Hp ?? state.Energy) is not null || (state.HpShare ?? state.EnergyShare) is not null || state.Injuries is not null)
            && Valid(state.Hp) && Valid(state.Energy) && ValidInjuries(state.Injuries)
            && Valid(state.HpShare, state.Hp) && state.HpShare?.Percent != 0 && Valid(state.EnergyShare, state.Energy);

    internal static bool ValidInjuries(GenerationQuickInitialInjury[]? injuries) => injuries is null
        || injuries.Length is > 0 and <= MaximumInjuries
            && injuries.All(injury => injury is not null && Text(injury.Region, 100) && Text(injury.Condition, 300) && Text(injury.Source, 300))
            && injuries.Select(injury => (injury.Region, injury.Condition)).Distinct().Count() == injuries.Length;

    // Identidade estável dentro da ficha: a ordem é a que o mestre digitou.
    internal static string InjuryId(int index) => $"initial-injury:{index + 1}";

    private static bool Valid(InitialResourceDeficit? deficit) => deficit is null
        || deficit.Amount is > 0 and <= 1_000_000_000m && decimal.Round(deficit.Amount, 4) == deficit.Amount
            && Text(deficit.Source, 300);
    private static bool Valid(InitialResourceShare? share, InitialResourceDeficit? deficit) => share is null
        || deficit is null && share.Percent is >= 0 and <= 100 && decimal.Round(share.Percent, 2) == share.Percent && Text(share.Source, 300);
    private static bool Text(string? text, int maximum) => text is { Length: > 0 } && text.Length <= maximum && text == text.Trim() && !text.Any(char.IsControl);
}
public sealed record GenerationQuickReviewRow(int Slot, bool Favorite, bool Selected, bool Discarded,
    string? Name = null, string? Description = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickInitialState? InitialState = null);
public sealed record GenerationQuickDraftRequest(Guid DraftId, long ExpectedDraftRevision,
    string RecipeVersion, int AlgorithmVersion, GenerationQuickRequest Recipe, GenerationQuickReviewRow[] Review,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? MasteryBudgetVersion = null);
public sealed record GenerationQuickRevalidationRequest(long ExpectedDraftRevision, long ExpectedCampaignRevision);
public sealed record GenerationQuickDraftSnapshot(string Kind, GenerationQuickResult Preview, GenerationQuickReviewRow[] Review);
public sealed record GenerationQuickDraftResult(Guid DraftId, long DraftRevision, long CurrentCampaignRevision,
    bool RequiresRevalidation, GenerationQuickResult Preview, GenerationQuickReviewRow[] Review,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? StaleReason = null);

public sealed record GenerationQuickDraftSummary(Guid DraftId, long DraftRevision, long CampaignRevision,
    bool RequiresRevalidation, int Level, string Seed, int Quantity, int Selected, int Favorites, int Discarded,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? StaleReason = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool LevelDrawn = false);
public sealed record GenerationQuickDraftPage(long CurrentCampaignRevision, GenerationQuickDraftSummary[] Items, Guid? Next);

// Only this partial, private document format is accepted here. It is deliberately not a confirmation replay.
public sealed class GenerationQuickDrafts(GenerationDraftService drafts)
{
    private const string Kind = "quick-partial-review-v1";
    private static readonly JsonSerializerOptions Options = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true
    };

    private static bool ValidReview(GenerationQuickReviewRow[]? review, GenerationQuickResult preview) =>
        review is not null && review.Length == preview.Candidates.Length
        && review.All(row => row is not null && (!row.Discarded || (!row.Selected && !row.Favorite))
            && (row.Name?.Length ?? 0) <= 120 && (row.Description?.Length ?? 0) <= 1000
            && GenerationQuickInitialState.Valid(row.InitialState))
        && review.Select(row => row.Slot).Order().SequenceEqual(preview.Candidates.Select(row => row.Slot).Order());

    internal static GenerationQuickDraftSnapshot? Decode(GenerationDraftDocument document)
    {
        try
        {
            var snapshot = JsonSerializer.Deserialize<GenerationQuickDraftSnapshot>(document.SnapshotJson, Options);
            if (snapshot is null || snapshot.Kind != Kind || snapshot.Preview is not { } preview
                || preview.CampaignRevision != document.CampaignRevision || preview.Candidates is not { Length: > 0 and <= 20 }
                || preview.Pending is null || !preview.Pending.Contains("confirmation") || !ValidReview(snapshot.Review, preview)
                || preview.InitialNaturals is { } naturals && (naturals.Length == 0
                    || preview.RelicPlans is not null || preview.ProfanePlans is not null || preview.AvatarPlans is not null
                    || preview.FirstEchoPlans is not null || preview.ImmortalPlans is not null
                    || !GenerationQuickPreview.ValidNaturals(naturals, preview.Candidates.Length))
                // Nível e orçamento por candidato existem juntos, e só quando o nível foi sorteado.
                || preview.Candidates.Any(row => (row.Level is null) != (preview.LevelChoices is null) || (row.Budget is null) != (preview.LevelChoices is null))
                || preview.LevelChoices is { } levels && (preview.InitialNaturals is not null
                    || preview.RelicPlans is not null || preview.ProfanePlans is not null || preview.AvatarPlans is not null
                    || preview.FirstEchoPlans is not null || preview.ImmortalPlans is not null
                    || QuickOriginRules.Resolve(preview.OriginPreset) is not { } origin || !GenerationQuickPreview.ValidLevels(levels, GenerationQuickPreview.DrawnLevelCap(origin))
                    || preview.Candidates.Any(row => !levels.Any(choice => choice.Level == row.Level)))
                || preview.Pending.Contains("immortal_materialization") != (preview.ImmortalPlans is not null)
                || preview.ImmortalPlans is { } immortals && (preview.Level is < 1 or > 6
                    || preview.RelicPlans is not null || preview.ProfanePlans is not null || preview.AvatarPlans is not null
                    || preview.FirstEchoPlans is not null || preview.RelicFailures is not null
                    || immortals.Any(plan => !InitialImmortalRules.ValidPlan(plan))
                    || !GenerationQuickPreview.ValidImmortalChoices(immortals.Select(plan => plan.Choice).ToArray(), preview.Candidates.Length, preview.OriginPreset)
                    || !immortals.Select(plan => plan.Choice.Slot).SequenceEqual(preview.Candidates.Select(row => row.Slot)))
                || preview.Pending.Contains("first_echo_materialization") != (preview.FirstEchoPlans is not null)
                || preview.FirstEchoPlans is { } echoes && (preview.Level is < 1 or > 6
                    || preview.RelicPlans is not null || preview.ProfanePlans is not null || preview.AvatarPlans is not null
                    || echoes.Any(plan => plan is null || plan.Choice is null)
                    || !GenerationQuickPreview.ValidFirstEchoChoices(echoes.Select(plan => plan.Choice).ToArray(), preview.Candidates.Length, preview.OriginPreset)
                    || !echoes.Select(plan => plan.Choice.Acquisition.Slot).SequenceEqual(preview.Candidates.Select(row => row.Slot))
                    || preview.Candidates.Any(row => row.ProvisionalResources.Control < .8m)
                    || echoes.Any(plan => plan.Choice.Relic is null ? plan.RelicPlan is not null
                        : plan.RelicPlan is null || plan.RelicPlan.Choice != plan.Choice.Relic
                            || plan.RelicPlan.Class != CharacterClass.Supernatural || plan.RelicPlan.Cap != 6
                            || !GenerationReplayCodec.Digest(plan.RelicPlan.Fingerprint)))
                || preview.Pending.Contains("avatar_materialization") != (preview.AvatarPlans is not null)
                || preview.AvatarPlans is { } avatars && (!QuickOriginRules.SupportsInitialRelic(preview.OriginPreset)
                    || preview.RelicPlans is not null || preview.ProfanePlans is not null
                    || avatars.Any(plan => plan is null || plan.Choice is null)
                    || !GenerationQuickPreview.ValidAvatarChoices(avatars.Select(plan => plan.Choice).ToArray(), preview.Candidates.Length)
                    || preview.Level < 1 || preview.Level > (avatars[0].Choice.Relic is null ? 6 : 10)
                    || !avatars.Select(plan => plan.Choice.Acquisition.Slot).SequenceEqual(preview.Candidates.Select(row => row.Slot))
                    || avatars.Any(plan => plan.Choice.Relic is null ? plan.RelicPlan is not null
                        : plan.RelicPlan is null || plan.RelicPlan.Choice != plan.Choice.Relic
                            || plan.RelicPlan.Class != CharacterClass.Supernatural || plan.RelicPlan.Cap != 6
                            || !GenerationReplayCodec.Digest(plan.RelicPlan.Fingerprint)))
                || (preview.OriginPreset == "profane-authored") != (preview.ProfanePlans is not null)
                || preview.Pending.Contains("profane_materialization") != (preview.ProfanePlans is not null)
                || preview.ProfanePlans is { } profanes && (preview.Level is < 1 or > 6 || preview.RelicPlans is not null
                    || profanes.Length != preview.Candidates.Length
                    || profanes.Any(plan => plan is null || !InitialProfaneRules.Valid(plan.Choice)
                        || plan.RelicPlan is null || plan.RelicPlan.Choice != plan.Choice.Relic
                        || plan.RelicPlan.Class != CharacterClass.Supernatural || plan.RelicPlan.Cap != 6
                        || !GenerationReplayCodec.Digest(plan.RelicPlan.Fingerprint))
                    || !profanes.Select(plan => plan.Choice.Slot).SequenceEqual(preview.Candidates.Select(row => row.Slot))
                    || profanes.Select(plan => plan.Choice.Relic.RelicId).Distinct(StringComparer.Ordinal).Count() != profanes.Length)
                || preview.RelicFailures is { } failures && ((preview.RelicPlans is null && preview.ProfanePlans is null && preview.AvatarPlans?.All(plan => plan.Choice.Relic is not null) != true && preview.FirstEchoPlans?.All(plan => plan.Choice.Relic is not null) != true) || failures.Length == 0
                    || failures.Any(failure => failure is null || !preview.Candidates.Any(row => row.Slot == failure.Slot)
                        || failure.Error is not ("generation_relic_unavailable" or "generation_relic_identity_unverified" or "generation_quick_draft_content_changed"))
                    || failures.Select(failure => failure.Slot).Distinct().Count() != failures.Length)
                || preview.Pending.Contains("relic_materialization") != (preview.RelicPlans is not null)
                || preview.RelicPlans is { } plans && (preview.Level is < 5 or > 6 || plans.Length != preview.Candidates.Length
                    || plans.Any(plan => plan is null || !Dualidade.Rules.Generation.InitialCandidateRelicRules.Valid(plan.Choice)
                        || plan.Class != CharacterClass.Supernatural || plan.Cap != 6 || !GenerationReplayCodec.Digest(plan.Fingerprint))
                    || !plans.Select(plan => plan.Choice.Slot).SequenceEqual(preview.Candidates.Select(row => row.Slot))
                    || plans.Select(plan => plan.Choice.RelicId).Distinct(StringComparer.Ordinal).Count() != plans.Length))
                return null;
            return snapshot;
        }
        catch (JsonException) { return null; }
    }

    private static string? StaleReason(GenerationQuickResult preview, long currentCampaignRevision)
    {
        if (preview.MasteryBudgetVersion != SheetRules.MasteryBudgetVersion) return "mastery_budget_version_changed";
        if (preview.RecipeVersion != GenerationQuickPreview.Version) return "recipe_version_changed";
        if (preview.AlgorithmVersion != GenerationSeed.CurrentAlgorithmVersion) return "algorithm_version_changed";
        if (preview.CampaignRevision != currentCampaignRevision) return "campaign_revision_changed";
        return null;
    }

    private static Result<GenerationQuickDraftResult> Project(Result<GenerationDraftRead> result)
    {
        if (!result.IsSuccess)
            return Result<GenerationQuickDraftResult>.Fail(result.Error!);
        var read = result.Value!;
        var snapshot = Decode(read.Document);
        if (snapshot is null)
            return Result<GenerationQuickDraftResult>.Fail("generation_quick_draft_format_invalid");
        var staleReason = StaleReason(snapshot.Preview, read.CurrentCampaignRevision);
        if (read.RequiresRevalidation && staleReason is null) staleReason = "campaign_revision_changed";
        return Result<GenerationQuickDraftResult>.Success(new(read.Document.DraftId, read.Document.Revision,
            read.CurrentCampaignRevision, read.RequiresRevalidation || staleReason is not null,
            snapshot.Preview, snapshot.Review, staleReason));
    }

    public Task<Result<GenerationQuickDraftPage>> List(Guid campaign, UserIdentity actor, Guid? after = null, int limit = 20,
        CancellationToken ct = default) => drafts.ListProjected(campaign, actor, after, limit,
        (tx, documents, _, next) =>
        {
            var revision = tx.State.Revision;
            var items = new List<GenerationQuickDraftSummary>();
            foreach (var document in documents)
            {
                if (Decode(document) is not { } snapshot)
                    continue;
                var preview = snapshot.Preview;
                var staleReason = StaleReason(preview, revision);
                items.Add(new(document.DraftId, document.Revision, document.CampaignRevision, staleReason is not null, preview.Level,
                    preview.Seed, preview.Candidates.Length, snapshot.Review.Count(row => row.Selected),
                    snapshot.Review.Count(row => row.Favorite), snapshot.Review.Count(row => row.Discarded), staleReason,
                    preview.LevelChoices is not null));
            }
            return Task.FromResult(new GenerationQuickDraftPage(revision, items.ToArray(), next));
        }, ct);

    public async Task<Result<GenerationQuickDraftResult>> Read(Guid campaign, UserIdentity actor, Guid draft, CancellationToken ct = default) =>
        Project(await drafts.Read(campaign, actor, draft, ct));

    // The result identifies the source revision, not a writable destination. The client
    // must start a new local draft and use the ordinary server-validated save operation.
    public Task<Result<GenerationQuickDraftResult>> PrepareRevisionCopy(Guid campaign, UserIdentity actor, Guid draft,
        long revision, long expectedCampaignRevision, CancellationToken ct = default) =>
        drafts.ReadRevisionProjected<GenerationQuickDraftResult>(campaign, actor, draft, revision, expectedCampaignRevision, async (tx, document) =>
        {
            var state = tx.State;
            if (Decode(document) is not { } snapshot)
                return Result<GenerationQuickDraftResult>.Fail("generation_quick_draft_format_invalid");
            var old = snapshot.Preview;
            if (old.MasteryBudgetVersion != SheetRules.MasteryBudgetVersion)
                return Result<GenerationQuickDraftResult>.Fail("generation_quick_draft_mastery_budget_version_invalid");
            if (old.RecipeVersion != GenerationQuickPreview.Version
                || old.AlgorithmVersion != GenerationSeed.CurrentAlgorithmVersion)
                return Result<GenerationQuickDraftResult>.Fail("generation_quick_draft_version_invalid");
            var recipe = new GenerationQuickRequest(state.Revision, old.Seed, old.Candidates.Length, old.Level,
                old.Potential, old.EnergyStock, old.Variability, old.Specialization, old.Primary, old.Secondary, old.SeedOverrides, old.SkillPriorities, old.MasteryPriorities, old.Genetics, old.OriginPreset,
                old.RelicPlans?.Select(plan => plan.Choice).ToArray(), old.ProfanePlans?.Select(plan => plan.Choice).ToArray(),
                    old.AvatarPlans?.Select(plan => plan.Choice).ToArray(),
                    old.FirstEchoPlans?.Select(plan => plan.Choice).ToArray(),
                    old.ImmortalPlans?.Select(plan => plan.Choice).ToArray(), old.Limits, LevelChoices: old.LevelChoices, VariabilityOverrides: old.VariabilityOverrides, ExtremeChance: old.ExtremeChance, Optimization: old.Optimization);
            // A concessão natural é de um indivíduo: a cópia seria outro, e precisa de uma nova decisão do mestre.
            if (old.InitialNaturals is not null)
                return Result<GenerationQuickDraftResult>.Fail("generation_natural_copy_requires_new_grant");
            // Copy creates a different draft ID and cannot carry consumed authority.
            if ((old.RelicPlans is not null || old.ProfanePlans is not null || old.AvatarPlans is not null || old.FirstEchoPlans is not null || old.ImmortalPlans is not null) && (await tx.ConfirmedCandidates(draft, ct)).Length > 0)
                return Result<GenerationQuickDraftResult>.Fail("generation_candidate_already_confirmed");
            var built = GenerationQuickPreview.Build(state, actor.Id, recipe);
            if (!built.IsSuccess)
                return Result<GenerationQuickDraftResult>.Fail(built.Error!);
            if (!SamePreview(old with { CampaignRevision = state.Revision }, built.Value!))
                return Result<GenerationQuickDraftResult>.Fail("generation_quick_draft_content_changed");
            return Result<GenerationQuickDraftResult>.Success(new(document.DraftId, document.Revision, state.Revision,
                false, built.Value!, snapshot.Review));
        }, ct);

    internal static bool SamePreview(GenerationQuickResult left, GenerationQuickResult right) =>
        JsonSerializer.Serialize(left, Options) == JsonSerializer.Serialize(right, Options);

    // Only the campaign revision may change in this operation. A changed mechanical preview
    // must not silently inherit names, favorites or selection by slot.
    public async Task<Result<GenerationQuickDraftResult>> Revalidate(Guid campaign, UserIdentity actor, Guid draft,
        GenerationQuickRevalidationRequest input, CancellationToken ct = default)
    {
        return Project(await drafts.SaveGenerated(campaign, actor, draft, input.ExpectedDraftRevision,
            input.ExpectedCampaignRevision, async (tx, previous) =>
            {
                var state = tx.State;
                if (previous is null)
                    return Result<string>.Fail("not_found");
                if (input.ExpectedDraftRevision < 1 || (previous.Revision != input.ExpectedDraftRevision
                    && previous.Revision != input.ExpectedDraftRevision + 1))
                    return Result<string>.Fail("stale_generation_draft_revision");
                var snapshot = Decode(previous)!;
                var old = snapshot.Preview;
                if (old.MasteryBudgetVersion != SheetRules.MasteryBudgetVersion)
                    return Result<string>.Fail("generation_quick_draft_mastery_budget_version_invalid");
                if (old.RecipeVersion != GenerationQuickPreview.Version
                    || old.AlgorithmVersion != GenerationSeed.CurrentAlgorithmVersion)
                    return Result<string>.Fail("generation_quick_draft_version_invalid");
                if (old.CampaignRevision == state.Revision && previous.Revision == input.ExpectedDraftRevision)
                    return Result<string>.Fail("generation_quick_draft_already_current");
                var recipe = new GenerationQuickRequest(state.Revision, old.Seed, old.Candidates.Length, old.Level,
                    old.Potential, old.EnergyStock, old.Variability, old.Specialization, old.Primary, old.Secondary, old.SeedOverrides, old.SkillPriorities, old.MasteryPriorities, old.Genetics, old.OriginPreset,
                    old.RelicPlans?.Select(plan => plan.Choice).ToArray(), old.ProfanePlans?.Select(plan => plan.Choice).ToArray(),
                    old.AvatarPlans?.Select(plan => plan.Choice).ToArray(),
                    old.FirstEchoPlans?.Select(plan => plan.Choice).ToArray(),
                    old.ImmortalPlans?.Select(plan => plan.Choice).ToArray(), old.Limits, old.InitialNaturals, old.LevelChoices, old.VariabilityOverrides, old.ExtremeChance, old.Optimization);
                var consumed = old.RelicPlans is null && old.ProfanePlans is null && old.AvatarPlans is null && old.FirstEchoPlans is null && old.ImmortalPlans is null ? null : (await tx.ConfirmedCandidates(draft, ct)).ToHashSet(StringComparer.Ordinal);
                var built = GenerationQuickPreview.BuildCore(state, actor.Id, recipe, null, old, consumed, isolateRelicFailures: true);
                if (!built.IsSuccess)
                    return Result<string>.Fail(built.Error!);
                if (!SamePreview(old with { CampaignRevision = state.Revision, RelicFailures = built.Value!.RelicFailures }, built.Value!))
                    return Result<string>.Fail("generation_quick_draft_content_changed");
                return Result<string>.Success(JsonSerializer.Serialize(snapshot with { Preview = built.Value! }, Options));
            }, previous => Decode(previous) is not null, ct));
    }

    public async Task<Result<GenerationQuickDraftResult>> Save(Guid campaign, UserIdentity actor, GenerationQuickDraftRequest input,
        CancellationToken ct = default)
    {
        // Authorize inside SaveGenerated before rebuilding. Only inputs and review metadata come from the client.
        return Project(await drafts.SaveGenerated(campaign, actor, input.DraftId, input.ExpectedDraftRevision,
            input.Recipe?.ExpectedRevision ?? -1, async (tx, previous) =>
            {
                var state = tx.State;
                if (input.Recipe is null || input.RecipeVersion != GenerationQuickPreview.Version
                    || input.AlgorithmVersion != GenerationSeed.CurrentAlgorithmVersion)
                    return Result<string>.Fail("generation_quick_draft_version_invalid");
                if (input.MasteryBudgetVersion != SheetRules.MasteryBudgetVersion)
                    return Result<string>.Fail("generation_quick_draft_mastery_budget_version_invalid");
                var previousSnapshot = previous is null ? null : Decode(previous);
                if (previous is not null && previousSnapshot is null)
                    return Result<string>.Fail("generation_quick_draft_format_invalid");
                if (previousSnapshot is not null && previousSnapshot.Preview.MasteryBudgetVersion != SheetRules.MasteryBudgetVersion)
                    return Result<string>.Fail("generation_quick_draft_mastery_budget_version_invalid");
                var historical = previousSnapshot?.Preview;
                var consumed = historical?.RelicPlans is null && historical?.ProfanePlans is null && historical?.AvatarPlans is null && historical?.FirstEchoPlans is null && historical?.ImmortalPlans is null ? null
                    : (await tx.ConfirmedCandidates(input.DraftId, ct)).ToHashSet(StringComparer.Ordinal);
                var built = GenerationQuickPreview.BuildCore(state, actor.Id, input.Recipe, null, historical, consumed, isolateRelicFailures: true);
                if (!built.IsSuccess)
                    return Result<string>.Fail(built.Error!);
                if (input.Review is { } rows && rows.Any(row => row is not null && !GenerationQuickInitialState.Valid(row.InitialState)))
                    return Result<string>.Fail(rows.All(row => row is null || GenerationQuickInitialState.ValidInjuries(row.InitialState?.Injuries))
                        ? "invalid_generation_initial_deficit" : "invalid_generation_initial_injury");
                if (!ValidReview(input.Review, built.Value!))
                    return Result<string>.Fail("invalid_generation_quick_review");
                if (previous is not null && Decode(previous) is { } old && !SamePreview(old.Preview, built.Value!))
                    return Result<string>.Fail("generation_quick_draft_revalidation_required");
                var snapshot = new GenerationQuickDraftSnapshot(Kind, built.Value!, input.Review.OrderBy(row => row.Slot).ToArray());
                return Result<string>.Success(JsonSerializer.Serialize(snapshot, Options));
            }, previous => Decode(previous) is not null, ct));
    }
}
