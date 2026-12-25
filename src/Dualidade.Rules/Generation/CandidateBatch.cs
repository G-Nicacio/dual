using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public enum BatchSlotStatus { Ready, InvalidConfiguration, InfeasibleInContext, Inconclusive, ComputationalLimit, Blocked }
public enum BatchCompositionMode { Independent, Conditioned, ExactWitness }
public enum BatchFreeAxisPolicy { CanonicalWitness, ConditionalWeighted }

public sealed record CandidateBatchRecipe(string Id, int Quantity, ConditionedDomain? Domain = null,
    IReadOnlyList<ExactQuota>? Quotas = null, int CompositionAttemptLimit = ExactComposition.DefaultAttemptLimit,
    BatchFreeAxisPolicy FreeAxisPolicy = BatchFreeAxisPolicy.CanonicalWitness);

public sealed record CandidateBatchSlot(string BatchId, string RecipeId, ulong Slot, string CandidateId,
    GenerationSeed Seed, FiniteCombination? Choice);

public sealed record CandidateBatchAttempt<T>(BatchSlotStatus Status, T? Value, IReadOnlyList<string> Diagnostics) where T : class;
public sealed record CandidateBatchRow<T>(CandidateBatchSlot Slot, CandidateBatchAttempt<T> Attempt) where T : class;
public sealed record CandidateBatchComposition(string RecipeId, BatchCompositionMode Mode, int Requested,
    FiniteSearchStatus? PlanningStatus, IReadOnlyList<FiniteMarginal> Marginals, IReadOnlyList<ExactQuota> Quotas,
    int Attempts, string? Diagnostic, BatchFreeAxisPolicy FreeAxisPolicy = BatchFreeAxisPolicy.CanonicalWitness);
public sealed record CandidateBatchResult<T>(IReadOnlyList<CandidateBatchRow<T>> Rows,
    IReadOnlyList<CandidateBatchComposition> Compositions) where T : class
{
    public int Requested => Rows.Count;
    public int Ready => Rows.Count(row => row.Attempt.Status == BatchSlotStatus.Ready);
    public bool AllReady => Requested > 0 && Ready == Requested;
}

public static class CandidateBatch
{
    // This is a pure, serial coordinator. The trusted builder must be bounded and may not perform writes,
    // use combat RNG, or replace a slot's chosen identity. The cap controls slot count, not callback cost.
    public static Result<CandidateBatchResult<T>> Generate<T>(string batchId, GenerationSeed seed,
        IReadOnlyList<CandidateBatchRecipe> recipes, int slotLimit, Func<CandidateBatchSlot, CandidateBatchAttempt<T>> build) where T : class
    {
        ArgumentNullException.ThrowIfNull(seed);
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(build);
        if (string.IsNullOrWhiteSpace(batchId) || slotLimit < 1 || recipes.Count == 0
            || recipes.Any(recipe => recipe is null || string.IsNullOrWhiteSpace(recipe.Id) || recipe.Quantity < 1
                || recipe.CompositionAttemptLimit < 1 || !Enum.IsDefined(recipe.FreeAxisPolicy)
                || recipe.FreeAxisPolicy == BatchFreeAxisPolicy.ConditionalWeighted && recipe.Quotas is null
                || recipe.Quotas?.Count == 0 || recipe.Quotas?.Any(quota => quota is null) == true
                || recipe.Quotas is not null && recipe.Domain is null)
            || recipes.Select(recipe => recipe.Id).Distinct(StringComparer.Ordinal).Count() != recipes.Count)
            return Result<CandidateBatchResult<T>>.Fail("invalid_batch_recipe");
        if (recipes.Sum(recipe => (long)recipe.Quantity) > slotLimit)
            return Result<CandidateBatchResult<T>>.Fail("batch_slot_limit");

        try
        {
            GenerationSeed.ValidateIdentifier(batchId, nameof(batchId));
            foreach (var recipe in recipes)
                GenerationSeed.ValidateIdentifier(recipe.Id, nameof(recipes));
        }
        catch (ArgumentException)
        {
            return Result<CandidateBatchResult<T>>.Fail("invalid_batch_identifier");
        }

        var rows = new List<CandidateBatchRow<T>>();
        var plans = new List<CandidateBatchComposition>();
        foreach (var recipe in recipes.OrderBy(recipe => recipe.Id, StringComparer.Ordinal))
        {
            var domain = recipe.Domain;
            var quotas = recipe.Quotas;
            var exact = quotas is not null;
            var composition = exact ? ExactComposition.Solve(domain!, recipe.Quantity, quotas!, recipe.CompositionAttemptLimit) : null;
            var status = composition?.Status ?? domain?.Status;
            var diagnostic = composition?.Diagnostic ?? domain?.Diagnostic;
            var witness = composition?.Composition.ToArray();
            // Randomize the assignment of the canonical witness to stable slots, not the witness itself.
            // This is NOT uniform sampling over all feasible quota compositions.
            if (status == FiniteSearchStatus.ValidDomain && witness is not null)
            {
                var random = seed.CreateStream(recipe.Id, 0, "batch-exact-slot-permutation");
                if (!Permute(witness, random))
                {
                    status = FiniteSearchStatus.ComputationalLimit;
                    diagnostic = "batch_permutation_rejection_limit";
                }
            }
            var freeAxisSampler = status == FiniteSearchStatus.ValidDomain && witness is not null
                && recipe.FreeAxisPolicy == BatchFreeAxisPolicy.ConditionalWeighted
                ? new ExactFreeAxisSampler(domain!, quotas!) : null;
            plans.Add(new(recipe.Id, exact ? BatchCompositionMode.ExactWitness : domain is null
                ? BatchCompositionMode.Independent : BatchCompositionMode.Conditioned, recipe.Quantity, status,
                domain?.Marginals ?? [], Array.AsReadOnly(quotas?.ToArray() ?? []), composition?.Attempts ?? 0, diagnostic, recipe.FreeAxisPolicy));

            for (var index = 0; index < recipe.Quantity; index++)
            {
                var slot = (ulong)index;
                // Length prefix prevents collisions between logical recipe/batch identifiers containing separators.
                var candidateId = FormattableString.Invariant($"{batchId.Length}:{batchId}/{recipe.Id.Length}:{recipe.Id}/{slot}");
                var address = new CandidateBatchSlot(batchId, recipe.Id, slot, candidateId, seed, null);
                if (status is not null && status != FiniteSearchStatus.ValidDomain)
                {
                    rows.Add(new(address, new(Map(status.Value), null, [diagnostic ?? "batch_domain_unavailable"])));
                    continue;
                }

                FiniteCombination? choice;
                try
                {
                    choice = witness is not null ? witness[index]
                        : domain?.Sample(seed.CreateStream(recipe.Id, slot, "batch-joint-identity"));
                    if (freeAxisSampler is not null)
                        choice = freeAxisSampler.Sample(choice!, seed.CreateStream(recipe.Id, slot, "batch-exact-free-axes"));
                }
                catch (InvalidOperationException)
                {
                    rows.Add(new(address, new(BatchSlotStatus.ComputationalLimit, null, ["batch_identity_sampling_limit"])));
                    continue;
                }
                address = address with { Choice = choice };
                var attempt = build(address);
                if (attempt is null || !Enum.IsDefined(attempt.Status) || attempt.Diagnostics is null
                    || (attempt.Status == BatchSlotStatus.Ready) != (attempt.Value is not null))
                    return Result<CandidateBatchResult<T>>.Fail("invalid_batch_builder_result");
                rows.Add(new(address, attempt with { Diagnostics = Array.AsReadOnly(attempt.Diagnostics.ToArray()) }));
            }
        }
        return Result<CandidateBatchResult<T>>.Success(new(rows.AsReadOnly(), plans.AsReadOnly()));
    }

    internal static BatchSlotStatus Map(FiniteSearchStatus status) => status switch
    {
        FiniteSearchStatus.InvalidConfiguration => BatchSlotStatus.InvalidConfiguration,
        FiniteSearchStatus.ProvenInfeasible => BatchSlotStatus.InfeasibleInContext,
        FiniteSearchStatus.ComputationalLimit => BatchSlotStatus.ComputationalLimit,
        _ => BatchSlotStatus.Inconclusive
    };

    private static bool Permute(FiniteCombination[] values, GenerationRandom random)
    {
        for (var i = values.Length - 1; i > 0; i--)
        {
            var bound = (ulong)i + 1;
            var threshold = unchecked(0UL - bound) % bound;
            var accepted = false;
            for (var attempt = 0; attempt < 128; attempt++)
            {
                var value = random.NextUInt64();
                if (value < threshold)
                    continue;
                var j = (int)(value % bound);
                (values[i], values[j]) = (values[j], values[i]);
                accepted = true;
                break;
            }
            if (!accepted)
                return false;
        }
        return true;
    }
}

// Recipe and authoritative evidence are prepared by a trusted adapter for the individual slot.
public sealed record CandidateBatchBuildInput(CandidateIdentityRequest Identity, CandidateGeneticsRecipe Genetics,
    CandidateSkillRecipe Skills, CandidateMasteryRecipe Masteries, VerifiedMasteryContext MasteryAuthority,
    CandidateTalentRecipe Talents, VerifiedTalentContext TalentAuthority, CandidateEquipmentRecipe Equipment,
    VerifiedEquipmentContext EquipmentAuthority, CandidateResourceRecipe Resources, CandidateCapabilityRecipe Capabilities,
    VerifiedCapabilityContext CapabilityAuthority, VerifiedCandidateIdentity? IdentityAuthority = null,
    VerifiedNaturalAttributes? NaturalAuthority = null, VerifiedCandidateSkills? SkillAuthority = null,
    VerifiedInitialResources? ResourceAuthority = null);

public static class CandidateBatchBuild
{
    public static Result<CandidateBatchResult<CandidateBuildPreview>> Generate(string batchId, GenerationSeed seed,
        IReadOnlyList<CandidateBatchRecipe> recipes, int slotLimit, Func<CandidateBatchSlot, CandidateBatchBuildInput> inputFor,
        Func<FiniteCombination, CandidateIdentityRequest, bool> honorsChoice)
    {
        ArgumentNullException.ThrowIfNull(inputFor);
        ArgumentNullException.ThrowIfNull(honorsChoice);
        var batch = CandidateBatch.Generate<CandidateBuildPreview>(batchId, seed, recipes, slotLimit, slot => Build(slot, inputFor(slot), honorsChoice));
        if (!batch.IsSuccess)
            return batch;
        var result = batch.Value!;
        // A conflicting exclusive offer is not silently assigned to whichever slot happens to come first.
        // Keep all nonconflicting candidates and report the conflicting slots; real reservation belongs to G09-10.
        var conflicts = result.Rows.Where(row => row.Attempt.Status == BatchSlotStatus.Ready)
            .SelectMany(row => row.Attempt.Value!.Equipment.Selected!.Items.Where(item => item.ExclusiveStockKey is not null)
                .Select(item => (row.Slot.CandidateId, Key: item.ExclusiveStockKey!)))
            .GroupBy(item => item.Key, StringComparer.Ordinal)
            .Where(group => group.Select(item => item.CandidateId).Distinct(StringComparer.Ordinal).Count() > 1)
            .SelectMany(group => group.Select(item => item.CandidateId)).ToHashSet(StringComparer.Ordinal);
        if (conflicts.Count == 0)
            return batch;
        return Result<CandidateBatchResult<CandidateBuildPreview>>.Success(result with
        {
            Rows = Array.AsReadOnly(result.Rows.Select(row => conflicts.Contains(row.Slot.CandidateId)
                ? row with { Attempt = Fail(BatchSlotStatus.Blocked, "equipment", "batch_exclusive_stock_conflict") }
                : row).ToArray())
        });
    }

    // The adapter must map Choice to Identity; the coordinator never silently repairs a sampled identity.
    public static CandidateBatchAttempt<CandidateBuildPreview> Build(CandidateBatchSlot slot, CandidateBatchBuildInput input,
        Func<FiniteCombination, CandidateIdentityRequest, bool> honorsChoice)
    {
        ArgumentNullException.ThrowIfNull(slot);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(honorsChoice);
        if (input.Identity.CandidateId != slot.CandidateId || slot.Choice is { } choice && !honorsChoice(choice, input.Identity))
            return Fail(BatchSlotStatus.InvalidConfiguration, "identity", "batch_slot_identity_mismatch");
        var seed = slot.Seed;
        var id = slot.RecipeId;
        var index = slot.Slot;
        var attributes = CandidateAttributeGeneration.Build(input.Identity, input.Genetics, seed, id, index,
            identityEvidence: input.IdentityAuthority, naturalEvidence: input.NaturalAuthority);
        if (!attributes.IsSuccess)
            return Fail(BatchSlotStatus.Blocked, "attributes", attributes.Error);
        var skills = CandidateSkillGeneration.Build(attributes.Value!, input.Skills, seed, id, index, input.SkillAuthority);
        if (!skills.IsSuccess)
            return Fail(BatchSlotStatus.Blocked, "skills", skills.Error);
        var masteries = CandidateMasteryGeneration.Build(skills.Value!, input.Masteries, input.MasteryAuthority, seed, id, index);
        if (!masteries.IsSuccess)
            return Fail(BatchSlotStatus.Blocked, "masteries", masteries.Error);
        var talents = CandidateTalentGeneration.Build(masteries.Value!, input.Talents, input.TalentAuthority);
        if (talents.Status != FiniteSearchStatus.ValidDomain || talents.Build is null)
            return new(CandidateBatch.Map(talents.Status), null,
                Array.AsReadOnly(talents.Diagnostics.Select(issue => $"talents:{issue}").ToArray()));
        var foundation = CandidateFoundation.Bind(masteries.Value!, talents.Build!);
        if (!foundation.IsSuccess)
            return Fail(BatchSlotStatus.Blocked, "foundation", foundation.Error);
        var equipment = CandidateEquipmentGeneration.Build(foundation.Value!, input.Equipment, input.EquipmentAuthority, seed, id, index);
        if (!equipment.IsSuccess)
            return Fail(BatchSlotStatus.Blocked, "equipment", equipment.Error);
        if (equipment.Value!.Selected is null)
            return Fail(equipment.Value.Status == CandidateCheck.Inconclusive ? BatchSlotStatus.Inconclusive : BatchSlotStatus.Blocked,
                "equipment", equipment.Value.Domain.Diagnostic);
        var preview = CandidateBuildPreviewRules.Assemble(foundation.Value!, equipment.Value!, input.Resources, input.Capabilities,
            input.CapabilityAuthority, seed, id, index, input.ResourceAuthority);
        if (!preview.IsSuccess)
            return Fail(BatchSlotStatus.Blocked, "preview", preview.Error);
        if (!CandidateRefinement.Legal(preview.Value!))
            return new(BatchSlotStatus.Blocked, null, Array.AsReadOnly(preview.Value!.Pending.Select(issue => issue.Code)
                .Prepend("batch_preview_not_legal").ToArray()));
        return new(BatchSlotStatus.Ready, preview.Value, Array.AsReadOnly(preview.Value!.Pending.Select(issue => issue.Code).ToArray()));
    }

    // Use the same legal/preservation gates as refinement; no second independent identity is created.
    public static CandidateBatchAttempt<CandidateBuildPreview> Alternative(CandidateBuildPreview original,
        CandidateBuildPreview alternative, Func<CandidateBuildPreview, bool> honorsOriginalRecipe)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(alternative);
        ArgumentNullException.ThrowIfNull(honorsOriginalRecipe);
        return CandidateRefinement.Legal(original) && CandidateRefinement.Legal(alternative)
            && CandidateRefinement.Preserves(original, alternative) && honorsOriginalRecipe(original) && honorsOriginalRecipe(alternative)
            ? new(BatchSlotStatus.Ready, alternative, [])
            : Fail(BatchSlotStatus.Blocked, "alternative", "candidate_refinement_constraints_unmet");
    }

    private static CandidateBatchAttempt<CandidateBuildPreview> Fail(BatchSlotStatus status, string stage, string? issue) =>
        new(status, null, [$"{stage}:{issue ?? "unavailable"}"]);
}
