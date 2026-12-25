using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public enum DraftFieldKind { Natural, Investment, Skill, Mastery, Talent, Equipment, Capability, InitialResources }
// Null key means the entire category. Exact keys are ordinal; additions/removals are changes too.
public sealed record DraftField(DraftFieldKind Kind, string? Key = null);
public enum DraftRegenerationMode { Strict, Assisted }
public enum DraftRegenerationStatus { Ready, NeedsApproval, Blocked }
public sealed record DraftRegenerationProposal(DraftRegenerationStatus Status, IReadOnlyList<DraftField> Changes,
    IReadOnlyList<DraftField> RequiredUnlocks, string? Diagnostic)
{
    internal CandidateDraft? Owner { get; init; }
    internal CandidateBuildPreview? Alternative { get; init; }
}

// Only newly generated previews. Existing character edits must use canonical administrative commands.
// Trusted adapters rebuild/rebalance via the generators, then this guard checks the complete preview.
public sealed class CandidateDraft
{
    private sealed record Frame(CandidateBuildPreview Preview, IReadOnlyList<DraftField> Locks);
    private readonly Frame[] _frames;
    private readonly int _cursor;
    private CandidateDraft(Frame[] frames, int cursor) { _frames = frames; _cursor = cursor; }
    public CandidateBuildPreview Current => _frames[_cursor].Preview;
    public IReadOnlyList<DraftField> Locks => _frames[_cursor].Locks;
    public bool CanUndo => _cursor > 0;
    public bool CanRedo => _cursor + 1 < _frames.Length;

    public static Result<CandidateDraft> Create(CandidateBuildPreview preview, IReadOnlyList<DraftField> locks,
        bool existingCharacter = false)
    {
        ArgumentNullException.ThrowIfNull(preview);
        ArgumentNullException.ThrowIfNull(locks);
        if (existingCharacter)
            return Result<CandidateDraft>.Fail("existing_character_requires_administrative_edit");
        if (!CandidateRefinement.Legal(preview) || !ValidFields(locks))
            return Result<CandidateDraft>.Fail("invalid_candidate_draft");
        return Result<CandidateDraft>.Success(new([new(preview, Freeze(locks))], 0));
    }

    public Result<CandidateDraft> SetLocks(IReadOnlyList<DraftField> locks) => ValidFields(locks)
        ? Result<CandidateDraft>.Success(Append(new(Current, Freeze(locks))))
        : Result<CandidateDraft>.Fail("invalid_draft_locks");

    // Rebuild from a recipe prepared by a trusted editor, using the same four-budget pipeline as batch generation.
    // The editor chooses permitted inputs and the deterministic address; this method never unlocks a field itself.
    public DraftRegenerationProposal Rebuild(CandidateBatchSlot slot, CandidateBatchBuildInput input,
        IReadOnlyList<DraftField> scope, DraftRegenerationMode mode,
        Func<FiniteCombination, CandidateIdentityRequest, bool> honorsChoice, Func<CandidateBuildPreview, bool> honorsRecipe)
    {
        ArgumentNullException.ThrowIfNull(slot);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(honorsChoice);
        ArgumentNullException.ThrowIfNull(honorsRecipe);
        if (slot.CandidateId != Current.Foundation.CandidateId || !ValidFields(scope) || !Enum.IsDefined(mode))
            return new(DraftRegenerationStatus.Blocked, [], [], "draft_rebuild_address_or_scope_invalid");
        var rebuilt = CandidateBatchBuild.Build(slot, input, honorsChoice);
        return rebuilt.Status == BatchSlotStatus.Ready && rebuilt.Value is { } alternative
            ? Propose(alternative, scope, mode, honorsRecipe)
            : new(DraftRegenerationStatus.Blocked, [], [], $"draft_rebuild:{rebuilt.Status}:{string.Join(";", rebuilt.Diagnostics)}");
    }

    public DraftRegenerationProposal Propose(CandidateBuildPreview alternative, IReadOnlyList<DraftField> scope,
        DraftRegenerationMode mode, Func<CandidateBuildPreview, bool> honorsRecipe)
    {
        ArgumentNullException.ThrowIfNull(alternative);
        ArgumentNullException.ThrowIfNull(honorsRecipe);
        if (!Enum.IsDefined(mode) || !ValidFields(scope) || !CandidateRefinement.Legal(alternative)
            || !CandidateRefinement.Preserves(_frames[0].Preview, alternative)
            || !CandidateRefinement.Preserves(Current, alternative) || !honorsRecipe(alternative))
            return new(DraftRegenerationStatus.Blocked, [], [], "draft_hard_constraints_unmet");
        var before = Fields(Current);
        var after = Fields(alternative);
        var changes = Freeze(before.Keys.Union(after.Keys).Where(key => !before.TryGetValue(key, out var a)
            || !after.TryGetValue(key, out var b) || a != b).ToArray());
        if (changes.Any(change => !scope.Any(field => Covers(field, change))))
            return new(DraftRegenerationStatus.Blocked, changes, [], "draft_change_outside_scope");
        var conflicts = Freeze(Locks.Where(field => changes.Any(change => Covers(field, change))).ToArray());
        if (conflicts.Count > 0 && mode == DraftRegenerationMode.Strict)
            return new(DraftRegenerationStatus.Blocked, changes, conflicts, "draft_locked_fields");
        return new(conflicts.Count > 0 ? DraftRegenerationStatus.NeedsApproval : DraftRegenerationStatus.Ready,
            changes, conflicts, null)
        { Owner = this, Alternative = alternative };
    }

    public Result<CandidateDraft> Apply(DraftRegenerationProposal proposal, IReadOnlyList<DraftField> approvedUnlocks,
        Func<CandidateBuildPreview, bool> honorsRecipe)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        ArgumentNullException.ThrowIfNull(honorsRecipe);
        if (!ReferenceEquals(proposal.Owner, this) || proposal.Alternative is null || !ValidFields(approvedUnlocks))
            return Result<CandidateDraft>.Fail("draft_proposal_stale_or_invalid");
        // Recompute from trusted previews; do not trust the public record's editable display fields.
        var alternative = proposal.Alternative;
        var check = Propose(alternative, proposal.Changes, DraftRegenerationMode.Assisted, honorsRecipe);
        if (proposal.Status != check.Status || check.Status == DraftRegenerationStatus.Blocked
            || !check.Changes.SequenceEqual(proposal.Changes) || !check.RequiredUnlocks.SequenceEqual(proposal.RequiredUnlocks)
            || !approvedUnlocks.ToHashSet().SetEquals(check.RequiredUnlocks))
            return Result<CandidateDraft>.Fail("draft_unlock_approval_required");
        return Result<CandidateDraft>.Success(Append(new(alternative, Freeze(Locks.Except(approvedUnlocks).ToArray()))));
    }

    public Result<CandidateDraft> Undo() => CanUndo ? Result<CandidateDraft>.Success(new(_frames, _cursor - 1))
        : Result<CandidateDraft>.Fail("draft_no_undo");
    public Result<CandidateDraft> Redo() => CanRedo ? Result<CandidateDraft>.Success(new(_frames, _cursor + 1))
        : Result<CandidateDraft>.Fail("draft_no_redo");
    public CandidateDraft RestoreOriginal() => new(_frames, 0);

    private CandidateDraft Append(Frame frame) => new([.. _frames.Take(_cursor + 1), frame], _cursor + 1);
    private static bool Covers(DraftField field, DraftField change) => field.Kind == change.Kind
        && (field.Key is null || field.Key == change.Key);
    private static bool ValidFields(IReadOnlyList<DraftField>? fields) => fields is not null
        && fields.All(field => field is not null && Enum.IsDefined(field.Kind)
            && (field.Key is null || !string.IsNullOrWhiteSpace(field.Key))
            && (field.Kind != DraftFieldKind.InitialResources || field.Key is null))
        && fields.Distinct().Count() == fields.Count;
    private static IReadOnlyList<DraftField> Freeze(IEnumerable<DraftField> fields) => Array.AsReadOnly(fields
        .OrderBy(field => field.Kind).ThenBy(field => field.Key, StringComparer.Ordinal).ToArray());

    private static Dictionary<DraftField, string> Fields(CandidateBuildPreview preview)
    {
        var fields = new Dictionary<DraftField, string>();
        void Put(DraftFieldKind kind, string? key, object value) => fields.Add(new(kind, key), JsonSerializer.Serialize(value));
        foreach (var attribute in preview.Foundation.Attributes.Attributes)
        {
            var allocation = attribute.Allocation;
            Put(DraftFieldKind.Natural, allocation.Kind.ToString(), new { allocation.NaturalValue, allocation.NaturalBudgetCost, attribute.NaturalSource });
            Put(DraftFieldKind.Investment, allocation.Kind.ToString(), new { allocation.InvestedPoints, attribute.InvestmentSource });
        }
        foreach (var skill in preview.Foundation.Skills.Skills)
            Put(DraftFieldKind.Skill, skill.Allocation.Id, skill);
        foreach (var mastery in preview.Foundation.Masteries.Masteries)
            Put(DraftFieldKind.Mastery, mastery.Progress.GroupId, mastery);
        foreach (var talent in preview.Foundation.Talents.Talents)
            Put(DraftFieldKind.Talent, talent.Acquisition.DefinitionId, talent);
        foreach (var group in preview.Equipment.Selected!.Items.GroupBy(item => item.Slot, StringComparer.Ordinal))
            Put(DraftFieldKind.Equipment, group.Key, group.Select(item => new
            {
                item.Pin,
                item.Placement,
                item.Quantity,
                item.Integrity,
                item.ExclusiveStockKey,
                Chosen = item.OffensiveAttribute?.Chosen,
                Locked = item.OffensiveAttribute?.Locked
            }).ToArray());
        foreach (var capability in preview.Capabilities.Capabilities)
            Put(DraftFieldKind.Capability, $"{capability.Pin.Id.Length}:{capability.Pin.Id}/{capability.Pin.Version}",
                new { capability.Selected, capability.Known, capability.Learned, capability.Required, capability.UsabilityRequired, capability.DeliberatelyExcluded });
        Put(DraftFieldKind.Capability, null, new { preview.Capabilities.Knowledge, preview.Capabilities.Narrative });
        var resources = preview.Resources;
        // Derived maximums may change with the build; initial deficits and authorized state are separate inputs.
        Put(DraftFieldKind.InitialResources, null, new
        {
            HpDeficit = resources.HpMaximum - resources.CurrentHp,
            EnergyDeficit = resources.Energy is null || resources.CurrentEnergy is null ? (decimal?)null : resources.Energy.Reserve - resources.CurrentEnergy,
            resources.ControlCategory,
            resources.ControlSource,
            resources.HpSource,
            resources.EnergySource,
            State = resources.InitialState with
            {
                Health = resources.InitialState.Health is { } health ? health with { LastMaximum = 0 } : null
            },
            resources.Conditions,
            resources.Injuries,
            resources.PassivePreference
        });
        return fields;
    }
}
