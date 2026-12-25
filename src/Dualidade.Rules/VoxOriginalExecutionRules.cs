using Dualidade.Domain;

namespace Dualidade.Rules;

// Primeiro adaptador de execução: somente autoria registrada, ação principal, resolução
// manual e política de Energy explícita. Nunca deduz uma regra do texto conceitual.
public static class VoxOriginalExecutionRules
{
    public static bool Supported(ManifestationDefinition d) => InstantSupported(d) || VoxOriginalSustainedRules.Supported(d);

    internal static bool InstantSupported(ManifestationDefinition d) => d.Category == ManifestationCategory.VoxZero
        && d.VoxOriginalCreatorId is not null && d.VoxGrade is null && d.Verified && d.ManualOnly
        && d.Visibility == AssetVisibility.MasterOnly && d.Access.Eligible && !d.Access.RequiresRelease
        && d.Access.Requirements.Length == 0 && d.Origin == new ManifestationOrigin(EntityKind.Character)
        && d.InheritsId is null && d.Activation.Kind == ActivationKind.Active && d.Activation.ActionCost == "main"
        && string.IsNullOrWhiteSpace(d.Activation.Recitation) && string.IsNullOrWhiteSpace(d.Activation.Trigger)
        && VoxTargetingRules.Arbitrated(d.Targeting) && d.Duration.Unit == "manual" && d.Duration.Seconds is null
        && (d.MaintenancePolicyIds ?? []).Length == 0 && d.MaximumUses is null && d.CooldownSeconds is null
        && d.Effects.All(e => (e.OnResult is "always" or "manual")
            && (e.Operation is EffectOperation.Manual or EffectOperation.Damage or EffectOperation.Heal
                or EffectOperation.Energy or EffectOperation.Anatomy or EffectOperation.Property or EffectOperation.Integrity or EffectOperation.SealCapability))
        && (d.EnergyPolicyIds ?? []).Length == 1;

    internal static Result<CampaignState> Prepare(CampaignState state, Guid commandId, AssetChange change, ManifestationDefinition d)
    {
        if (commandId == Guid.Empty || change.CharacterId is not { } casterId || change.DefinitionVersion != d.Version
            || change != new AssetChange(AssetAction.CastOriginalVox, Id: change.Id, Reason: change.Reason,
                CharacterId: casterId, DefinitionId: change.DefinitionId, DefinitionVersion: change.DefinitionVersion,
                Targets: change.Targets, Space: change.Space, Parameters: change.Parameters, ScopeId: change.ScopeId)
            || (change.Targets ?? []).Distinct().Count() != (change.Targets ?? []).Length)
            return Result<CampaignState>.Fail("invalid_vox_original_cast_command");
        if (!Supported(d)) return Result<CampaignState>.Fail("vox_original_requires_adapter");
        if (d.Targeting.Targets == "self" && (change.Targets is not { Length: 1 } selfTargets || selfTargets[0] != casterId))
            return Result<CampaignState>.Fail("invalid_manifestation_target");
        var sheet = state.Characters.Single(c => c.Id == casterId).Sheet!;
        if (!VoxRules.ValidKnowledge(sheet.VoxKnowledge) || sheet.VoxKnowledge?.Original is not { } original
            || original.CreatorId != casterId || d.VoxOriginalCreatorId != casterId
            || original.Definition != new DefinitionPin(d.Id, d.Version) || original.MasteryId != d.Access.MasteryId)
            return Result<CampaignState>.Fail("vox_original_access_denied");
        if (RacialAccessRules.Inspect(sheet).Vox != RacialEligibility.Eligible)
            return Result<CampaignState>.Fail("vox_racial_access_unavailable");
        if (VoxRecitationRules.Pending(state, casterId) is not null)
            return Result<CampaignState>.Fail("vox_recitation_in_progress");
        if (!CombatValidation.Living(sheet)
            || sheet.Resurgence is { AwaitingAwakening: true } or { RemainingIntegrity: > 0 })
            return Result<CampaignState>.Fail("combat_action_impossible");
        foreach (var effect in d.Effects.Where(VoxOriginalEffectRules.FixedReference))
        {
            var reference = VoxOriginalEffectRules.ValidateReference(state, casterId, change.Targets ?? [], effect);
            if (!reference.IsSuccess) return Result<CampaignState>.Fail(reference.Error!);
        }
        if (VoxOriginalSustainedRules.Supported(d))
        {
            var sustained = VoxOriginalSustainedRules.Validate(state, casterId, d, change.Targets ?? []);
            if (!sustained.IsSuccess) return Result<CampaignState>.Fail(sustained.Error!);
        }
        if (state.Table?.Paused == true) return Result<CampaignState>.Fail("session_paused");
        if (!TableRules.SafeBoundary(state)) return Result<CampaignState>.Fail("combat_resolution_pending");
        var active = (state.Encounters ?? []).Where(e => e.Started && !e.Ended).ToArray();
        if (active.Length == 0)
            return CombatAwakeningRules.CarryToEncounter(state, casterId).Length == 0
                ? Result<CampaignState>.Success(state) : Result<CampaignState>.Fail("combat_action_impossible");
        if (active.Length != 1 || active[0].ScopeId != change.ScopeId)
            return Result<CampaignState>.Fail("catalog_scope_unavailable");
        if ((change.Targets ?? []).Any(id => !active[0].Participants.Any(p => p.Profile.CharacterId == id)))
            return Result<CampaignState>.Fail("invalid_manifestation_target");
        return CombatActionRules.PrepareTurnAction(state, state.Revision, active[0].Id, casterId, CombatCost.Main);
    }

    internal static Result<ManifestationPaymentPlan> Payment(CampaignState state, SheetState sheet, ManifestationDefinition d, decimal time)
    {
        if (!Supported(d)) return Result<ManifestationPaymentPlan>.Fail("vox_original_requires_adapter");
        return OwnPayment(state, sheet, d, time);
    }

    internal static Result<ManifestationPaymentPlan> OwnPayment(CampaignState state, SheetState sheet, ManifestationDefinition d, decimal time)
    {
        var policy = (sheet.Resources?.Policies ?? []).SingleOrDefault(p => p.Id == d.EnergyPolicyIds![0]);
        if (policy is null) return Result<ManifestationPaymentPlan>.Fail("energy_policy_unavailable");
        if (policy.Category != EnergyCategory.Vox || policy.Origin != EnergyOrigin.Own || policy.ControlOverride is not null
            || !policy.SurchargeApplies || policy.Maintenance || policy.IgnoreLimit || policy.VitalPayment || policy.EcoEligible
            || policy.KnownToController || EnergyRules.Manifestation(policy) != d.Id)
            return Result<ManifestationPaymentPlan>.Fail("invalid_vox_energy_policy");
        return ManifestationPaymentRules.Prepare(state, sheet, d, time);
    }
}
