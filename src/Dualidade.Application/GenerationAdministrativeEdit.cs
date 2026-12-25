using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

// Canonical administrative correction, not a generated replacement sheet. The campaign command
// pipeline supplies the current locked snapshot, handles revision checks, receipts and audit/history.
public static class GenerationAdministrativeEdit
{
    public static Result<SheetState> Prepare(CampaignState state, Guid characterId, SheetChange change, bool gm)
    {
        if (!gm)
            return Fail("forbidden");
        if (string.IsNullOrWhiteSpace(change.Reason) || change.Reason.Length > 1000
            || change != new SheetChange(SheetAction.AdministrativeRebalance, Reason: change.Reason,
                Investments: change.Investments, SkillPoints: change.SkillPoints)
            || change.Investments is null && change.SkillPoints is null)
            return Fail("invalid_administrative_rebalance");
        var character = state.Characters.FirstOrDefault(c => c.Id == characterId);
        if (character?.Sheet is not { } original)
            return Fail("sheet_not_initialized");
        if (state.Access.Any(a => a.CharacterId == characterId && a.Control
            && state.Members.Any(m => m.UserId == a.UserId && m.Role == CampaignRole.Player)))
            return Fail("administrative_rebalance_player_controlled");
        if (!TableRules.SafeBoundary(state) || (state.Encounters ?? []).Any(e => !e.Ended
            && e.Participants.Any(p => p.Profile.CharacterId == characterId)))
            return Fail("administrative_rebalance_unsafe_boundary");
        // First supported subset. Reject dependencies requiring a separate adapter rather than
        // silently changing equipment feasibility, active effects or exceptional character history.
        if (original.RacialIdentity?.Origin != RacialOrigin.Human || SheetRules.Class(original) != CharacterClass.Martial
            || original.AvatarAcquisition is not null || original.Secrets.Access is { FirstEcho: true } or { Avatar: true }
            || original.Resurgence is not null || original.ConventionalAscensionActive == true
            || original.Resources is not { Health: { Frozen: false }, RacialEffects: null, Arsenal: null, Imposition: null, Regeneration: null } || original.CurrentHp is null
            || (original.Resources.Health.MaximumNeutralizations ?? []).Length != 0
            || (original.PropertyOverlays ?? []).Length != 0 || original.Modifiers.Any(m => m.Active && m.Layer == ModifierLayer.Temporary)
            || original.VoxKnowledge is { } knowledge && (knowledge.Learned.Length != 0 || knowledge.Original is not null)
            || (state.Assets?.Items ?? []).Any(i => i.OwnerCharacterId == characterId)
            || (state.Assets?.Bonds ?? []).Any(b => b.BearerId == characterId && b.End is null)
            || (state.Assets?.Instances ?? []).Any(i => i.Status == InstanceStatus.Active && (i.CasterId == characterId || i.Targets.Contains(characterId)))
            || (state.Timeline?.Effects ?? []).Any(e => e.CharacterId == characterId))
            return Fail("administrative_rebalance_unsupported_context");
        var definitions = SheetCatalog.Masteries.Concat(state.MasteryCatalog ?? []).ToArray();
        var initial = SheetRules.Validate(original, definitions);
        if (!initial.IsSuccess)
            return Fail(initial.Error!);
        var investments = change.Investments;
        var skills = change.SkillPoints;
        if (investments is not null && (investments.Length != original.Attributes.Length
            || investments.Any(i => i is null || !Enum.IsDefined(i.Kind) || i.InvestedPoints < 0)
            || investments.Select(i => i.Kind).Distinct().Count() != original.Attributes.Length)
            || skills is not null && (skills.Length != original.Skills.Length
            || skills.Any(s => s is null || !SheetCatalog.Skills.Contains(s.Id) || s.Points is < 0 or > 10)
            || skills.Select(s => s.Id).Distinct(StringComparer.Ordinal).Count() != original.Skills.Length))
            return Fail("invalid_administrative_rebalance");
        try
        {
            var next = original with
            {
                Attributes = investments is null ? original.Attributes : original.Attributes.Select(a => a with
                {
                    InvestedPoints = investments.Single(i => i.Kind == a.Kind).InvestedPoints
                }).ToArray(),
                Skills = skills is null ? original.Skills : original.Skills.Select(s => s with
                {
                    Points = skills.Single(i => i.Id == s.Id).Points
                }).ToArray()
            };
            // Preserve expenditure, even on a legacy/pending sheet. Do not allocate new points,
            // reset the existing allocation lock or touch the other two budgets.
            if (SheetRules.Spent(next) != SheetRules.Spent(original))
                return Fail("administrative_rebalance_spend_changed");
            if (next.Attributes.SequenceEqual(original.Attributes) && next.Skills.SequenceEqual(original.Skills))
                return Fail("administrative_rebalance_no_change");
            var reconciled = EnergyRules.Reconcile(original, next, false);
            if (!reconciled.IsSuccess)
                return Fail(reconciled.Error!);
            var sheet = reconciled.Value!;
            var valid = SheetRules.Validate(sheet, definitions);
            return valid.IsSuccess ? Result<SheetState>.Success(sheet) : Fail(valid.Error!);
        }
        catch (OverflowException) { return Fail("numeric_overflow"); }
    }

    private static Result<SheetState> Fail(string error) => Result<SheetState>.Fail(error);
}
