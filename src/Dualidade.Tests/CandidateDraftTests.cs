using Dualidade.Domain;
using Dualidade.Rules.Generation;
using static Dualidade.Tests.CandidateTalentEligibilityTests;

namespace Dualidade.Tests;

public sealed class CandidateDraftTests
{
    private static readonly DraftField Strength = new(DraftFieldKind.Investment, AttributeKind.Strength.ToString());
    private static DraftField[] FullScope() => Enum.GetValues<DraftFieldKind>().Select(kind => new DraftField(kind)).ToArray();
    private static CandidateBuildPreview Make(decimal weight) => CandidateRefinementTests.Make(weight);
    private static CandidateDraft Draft(CandidateBuildPreview preview, params DraftField[] locks) =>
        Assert.IsType<CandidateDraft>(CandidateDraft.Create(preview, locks).Value);

    [Fact]
    public void StrictModeCannotChangeLockedInvestmentOrCategory()
    {
        var a = Make(1);
        var b = Make(20);
        foreach (var field in new[] { Strength, new DraftField(DraftFieldKind.Investment) })
        {
            var draft = Draft(a, field);
            var proposal = draft.Propose(b, FullScope(), DraftRegenerationMode.Strict, _ => true);
            Assert.Equal(DraftRegenerationStatus.Blocked, proposal.Status);
            Assert.Equal("draft_locked_fields", proposal.Diagnostic);
            Assert.Contains(field, proposal.RequiredUnlocks);
            Assert.Same(a, draft.Current);
        }
    }

    [Fact]
    public void AssistedModeNeedsExactApprovalAndNeverMutatesOriginal()
    {
        var a = Make(1);
        var b = Make(20);
        var draft = Draft(a, Strength);
        var proposal = draft.Propose(b, FullScope(), DraftRegenerationMode.Assisted, _ => true);
        Assert.Equal(DraftRegenerationStatus.NeedsApproval, proposal.Status);
        Assert.Equal("draft_unlock_approval_required", draft.Apply(proposal, [], _ => true).Error);
        var accepted = draft.Apply(proposal, [Strength], _ => true).Value!;
        Assert.Same(b, accepted.Current);
        Assert.Empty(accepted.Locks);
        Assert.Same(a, draft.Current);
        Assert.Contains(Strength, draft.Locks);
        Assert.Equal(b.Foundation.Spent, a.Foundation.Spent);
    }

    [Fact]
    public void OutOfScopeChangesAndHardRecipeConstraintsCannotBeApprovedAway()
    {
        var draft = Draft(Make(1));
        var alternative = Make(20);
        Assert.Equal("draft_change_outside_scope", draft.Propose(alternative, [], DraftRegenerationMode.Assisted, _ => true).Diagnostic);
        Assert.Equal("draft_hard_constraints_unmet", draft.Propose(alternative, FullScope(), DraftRegenerationMode.Assisted, _ => false).Diagnostic);
        var proposal = draft.Propose(alternative, FullScope(), DraftRegenerationMode.Strict, _ => true);
        Assert.Equal("draft_unlock_approval_required", draft.Apply(proposal, [], _ => false).Error);
    }

    [Fact]
    public void UndoRedoRestoreOriginalAndBranchDoNotMutateOtherDrafts()
    {
        var a = Make(1);
        var b = Make(20);
        var original = Draft(a, Strength);
        var proposal = original.Propose(b, FullScope(), DraftRegenerationMode.Assisted, _ => true);
        var next = original.Apply(proposal, [Strength], _ => true).Value!;
        var undone = next.Undo().Value!;
        Assert.Same(a, undone.Current);
        Assert.Contains(Strength, undone.Locks);
        Assert.Same(b, undone.Redo().Value!.Current);
        Assert.Same(a, next.RestoreOriginal().Current);
        var branch = undone.SetLocks([]).Value!;
        Assert.False(branch.CanRedo);
        Assert.True(undone.CanRedo);
        Assert.Same(b, next.Current);
    }

    [Fact]
    public void StaleOrEditedProposalCannotCommitAndIdentityIsProtected()
    {
        var original = Make(1);
        var draft = Draft(original, Strength);
        var proposal = draft.Propose(Make(20), FullScope(), DraftRegenerationMode.Assisted, _ => true);
        Assert.Equal("draft_proposal_stale_or_invalid", draft.SetLocks([]).Value!.Apply(proposal, [Strength], _ => true).Error);
        Assert.Equal("draft_unlock_approval_required", draft.Apply(proposal with { RequiredUnlocks = [] }, [], _ => true).Error);
        var other = CandidateRefinementTests.Make(20, candidateId: "different");
        Assert.Equal("draft_hard_constraints_unmet", draft.Propose(other, FullScope(), DraftRegenerationMode.Assisted, _ => true).Diagnostic);
        var tampered = original with { Resources = original.Resources with { HpMaximum = 9999 } };
        Assert.Equal("draft_hard_constraints_unmet", draft.Propose(tampered, FullScope(), DraftRegenerationMode.Assisted, _ => true).Diagnostic);
    }

    [Fact]
    public void RebuildUsesTheExistingFourBudgetPipelineBeforeApproval()
    {
        var campaign = Campaign(Node("complete", 4));
        var seed = CandidateAttributeGenerationTests.Seed();
        var slot = new CandidateBatchSlot("batch", "fixture", 0, "npc", seed, null);
        var input = CandidateBatchTests.Input(slot, campaign);
        var initial = CandidateBatchBuild.Build(slot, input, (_, _) => true);
        Assert.Equal(BatchSlotStatus.Ready, initial.Status);
        var draft = Draft(initial.Value!, Strength);
        var modified = input with
        {
            Genetics = input.Genetics with
            {
                Attributes = new Dictionary<AttributeKind, AttributePreference> { [AttributeKind.Strength] = new(20) }
            }
        };
        var proposal = draft.Rebuild(slot, modified, FullScope(), DraftRegenerationMode.Assisted, (_, _) => true, _ => true);
        Assert.Equal(DraftRegenerationStatus.NeedsApproval, proposal.Status);
        var accepted = draft.Apply(proposal, [Strength], _ => true).Value!;
        Assert.Equal(initial.Value!.Foundation.Spent, accepted.Current.Foundation.Spent);
        Assert.Equal(accepted.Current.Resources.HpMaximum, accepted.Current.Resources.CurrentHp);
        Assert.Equal("draft_rebuild_address_or_scope_invalid", draft.Rebuild(slot with { CandidateId = "other" }, modified,
            FullScope(), DraftRegenerationMode.Assisted, (_, _) => true, _ => true).Diagnostic);
    }

    [Fact]
    public void ExistingCharacterMustUseAdministrativePathAndOriginalHardLocksSurvive()
    {
        var original = CandidateRefinementTests.Make(1, locked: true);
        Assert.Equal("existing_character_requires_administrative_edit", CandidateDraft.Create(original, [], existingCharacter: true).Error);
        var draft = Draft(original);
        Assert.Equal("draft_hard_constraints_unmet", draft.Propose(Make(20), FullScope(), DraftRegenerationMode.Assisted, _ => true).Diagnostic);
    }
}
