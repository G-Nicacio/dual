using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

public sealed record GenerationQuickReadinessRequest(long ExpectedDraftRevision, long ExpectedCampaignRevision,
    GenerationQuickReviewRow[] Review);
public sealed record GenerationQuickReadinessRow(int Slot, int TalentPointsRequired, string[] Blockers);
public sealed record GenerationQuickReadinessResult(Guid DraftId, long DraftRevision, long CampaignRevision,
    bool CanConfirm, string[] Pending, GenerationQuickReadinessRow[] Selected, string[] Blockers,
    int CurrentTalentDefinitions, int TalentDefinitionsWithGenerationEvidence);

// Diagnostic only: no write, receipt, canonical sheet or authority grant. Partial previews
// cannot be confirmed, even if the name and the three existing budgets are valid.
public sealed class GenerationQuickConfirmationReadiness(IGenerationDraftStore store)
{
    public async Task<Result<GenerationQuickReadinessResult>> Inspect(Guid campaign, UserIdentity actor, Guid draft,
        GenerationQuickReadinessRequest input, CancellationToken ct = default)
    {
        try
        {
            await using var tx = await store.BeginDraft(campaign, ct);
            var state = tx.State;
            if (!AccessPolicy.IsGameMaster(state, actor.Id))
                return Fail("not_found");
            var document = await tx.ReadLatest(draft, ct);
            if (document is null)
                return Fail("not_found");
            if (!GenerationDraftService.Valid(document, campaign, draft))
                return Fail("generation_draft_integrity_invalid");
            if (document.Revision != input.ExpectedDraftRevision)
                return Fail("stale_generation_draft_revision");
            if (state.Revision != input.ExpectedCampaignRevision || document.CampaignRevision != state.Revision)
                return Fail("stale_revision");
            if (GenerationQuickDrafts.Decode(document) is not { } snapshot)
                return Fail("generation_quick_draft_format_invalid");
            var old = snapshot.Preview;
            if (old.MasteryBudgetVersion != SheetRules.MasteryBudgetVersion)
                return Fail("generation_quick_draft_mastery_budget_version_invalid");
            if (old.RecipeVersion != GenerationQuickPreview.Version || old.AlgorithmVersion != GenerationSeed.CurrentAlgorithmVersion)
                return Fail("generation_quick_draft_version_invalid");
            // Compare the entire review, including hidden selections and manual descriptions.
            // Null and empty manual text have the same meaning in the existing UI.
            if (input.Review is null || input.Review.Length != snapshot.Review.Length || input.Review.Any(row => row is null)
                || !input.Review.OrderBy(row => row.Slot).Select(Normalize).SequenceEqual(snapshot.Review.OrderBy(row => row.Slot).Select(Normalize)))
                return Fail("generation_quick_readiness_unsaved_review");
            var recipe = new GenerationQuickRequest(state.Revision, old.Seed, old.Candidates.Length, old.Level,
                old.Potential, old.EnergyStock, old.Variability, old.Specialization, old.Primary, old.Secondary, old.SeedOverrides, old.SkillPriorities, old.MasteryPriorities, old.Genetics, old.OriginPreset,
                old.RelicPlans?.Select(plan => plan.Choice).ToArray(), old.ProfanePlans?.Select(plan => plan.Choice).ToArray(),
                old.AvatarPlans?.Select(plan => plan.Choice).ToArray(),
                old.FirstEchoPlans?.Select(plan => plan.Choice).ToArray(),
                old.ImmortalPlans?.Select(plan => plan.Choice).ToArray(), old.Limits, old.InitialNaturals, old.LevelChoices, old.VariabilityOverrides, old.ExtremeChance, old.Optimization);
            var consumed = old.RelicPlans is null && old.ProfanePlans is null && old.AvatarPlans is null && old.FirstEchoPlans is null && old.ImmortalPlans is null ? null : (await tx.ConfirmedCandidates(draft, ct)).ToHashSet(StringComparer.Ordinal);
            var built = GenerationQuickPreview.BuildCore(state, actor.Id, recipe, null, old, consumed, isolateRelicFailures: true);
            if (!built.IsSuccess)
                return Fail(built.Error!);
            if (!GenerationQuickDrafts.SamePreview(old, built.Value!))
                return Fail("generation_quick_draft_content_changed");
            var blockers = new List<string> { "partial_preview", "authoritative_replay_unavailable" };
            if (old.FirstEchoPlans is not null && old.Level > 6 && !CatalogTalentPolicies.Active(state))
                blockers.Add("generation_first_echo_materialization_pending");
            if (old.AvatarPlans is not null && old.Level > 6 && !CatalogTalentPolicies.Active(state))
                blockers.Add("generation_avatar_materialization_pending");
            if (!TableRules.SafeBoundary(state) || state.Revision == long.MaxValue)
                blockers.Add("unsafe_boundary");
            var current = state.TalentCatalog ?? [];
            var inventory = CatalogGateRules.Inspect(state);
            // Inspect has no production evidence resolver. Structure/Verified alone do not
            // authorize generation. Count only current revisions with all eight gates.
            var enabled = 0;
            if (!inventory.IsSuccess)
                blockers.Add("catalog_invalid");
            else
                enabled = inventory.Value!.Count(item => item.Entry.Key.Kind == CatalogDefinitionKind.Talent
                    && current.Any(node => node.Id == item.Entry.Key.Id && node.Version == item.Entry.Key.Version)
                    && item.HasGenerationEvidence);
            if (enabled == 0)
                blockers.Add("talent_generation_evidence_unavailable");
            var selected = snapshot.Review.Where(row => row.Selected && !row.Discarded).OrderBy(row => row.Slot).Select(row =>
            {
                var reasons = new List<string>();
                if (consumed?.Contains($"quick-{row.Slot}") == true)
                    reasons.Add("generation_candidate_already_confirmed");
                if (built.Value!.RelicFailures?.SingleOrDefault(failure => failure.Slot == row.Slot) is { } failed)
                    reasons.Add(failed.Error);
                if (row.Name is not { } name || string.IsNullOrWhiteSpace(name) || name.Length > 100 || name != name.Trim() || name.Any(char.IsControl))
                    reasons.Add("name_required_or_invalid");
                // The canonical adapter has no lossless description mapping yet.
                if (!string.IsNullOrEmpty(row.Description))
                    reasons.Add("description_mapping_unavailable");
                var talents = (old.Candidates.Single(candidate => candidate.Slot == row.Slot).Budget ?? old.Budget).Talents;
                if (talents > 0)
                    reasons.Add("talent_budget_unallocated");
                return new GenerationQuickReadinessRow(row.Slot, talents, reasons.ToArray());
            }).ToArray();
            if (selected.Length == 0)
                blockers.Add("selection_empty");
            return Result<GenerationQuickReadinessResult>.Success(new(draft, document.Revision, state.Revision,
                false, old.Pending, selected, blockers.ToArray(), current.Length, enabled));
        }
        catch (KeyNotFoundException) { return Fail("not_found"); }
    }

    private static GenerationQuickReviewRow Normalize(GenerationQuickReviewRow row) =>
        row with { Name = row.Name ?? "", Description = row.Description ?? "" };

    private static Result<GenerationQuickReadinessResult> Fail(string error) => Result<GenerationQuickReadinessResult>.Fail(error);
}
