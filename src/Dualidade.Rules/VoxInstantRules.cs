using System.Security.Cryptography;
using System.Text;
using Dualidade.Domain;

namespace Dualidade.Rules;

// Adaptador reservado de conjuração convencional. Os executores numéricos validam
// dados declarados pelo mestre; não interpretam texto nem habilitam Eco.
public static class VoxInstantRules
{
    public static bool Supported(ManifestationDefinition d) => SupportedManual(d) && (d.Activation.ActionCost is "main" or "bonus")
        && string.IsNullOrWhiteSpace(d.Activation.Trigger)
        && (!d.Targeting.VoxHalfDamageOnSave || VoxDamageRules.Supported(d))
        && (d.Targeting.Resolution == ResolutionKind.Manual && (VoxTargetingRules.Arbitrated(d.Targeting) && d.Effects.All(e => e.Operation == EffectOperation.Manual) || VoxHealingRules.Supported(d) || VoxIntegrityRules.Supported(d))
            || VoxDamageRules.Supported(d) || VoxConditionRules.Supported(d) || VoxCompositeRules.Supported(d));

    // Reação a algo que o combate não registra como janela: uma queda, um Vox sendo conjurado. O mestre declara o fato e aplica o efeito.
    public const string DeclaredEvent = "declared-event";

    public static bool SupportedReaction(ManifestationDefinition d) => SupportedManual(d)
        && !d.Targeting.VoxHalfDamageOnSave
        && d.Targeting.Resolution == ResolutionKind.Manual && d.Activation.ActionCost == "reaction" && (d.Activation.Trigger is "incoming-attack" or DeclaredEvent)
        && (VoxTargetingRules.Arbitrated(d.Targeting) && d.Effects.All(e => e.Operation == EffectOperation.Manual) || VoxHealingRules.SupportedReaction(d));

    private static bool SupportedManual(ManifestationDefinition d) => VoxLearningRules.Published(d)
        && d.ManualOnly && d.Access.Eligible && !d.Access.RequiresRelease && d.Access.Requirements.Length == 0
        && d.Activation.Kind == ActivationKind.Active
        && d.Duration.Seconds is null
        && (d.Duration.Unit is "manual" or "seconds")
        && (d.MaintenancePolicyIds ?? []).Length == 0 && d.MaximumUses is null && d.CooldownSeconds is null;

    internal static Result<CampaignState> PrepareAction(CampaignState state, Guid commandId, AssetChange change, ManifestationDefinition definition, bool recite = false, bool useMovement = false)
    {
        if ((useMovement && (!recite || change.VoxUseMasterBonus)) || commandId == Guid.Empty || change.CharacterId is not { } casterId || change.DefinitionVersion != definition.Version
            || change != new AssetChange(AssetAction.CastKnownVox, Id: change.Id, Reason: change.Reason,
                CharacterId: casterId, DefinitionId: change.DefinitionId, DefinitionVersion: change.DefinitionVersion,
                Targets: change.Targets, Space: change.Space, Parameters: change.Parameters, ScopeId: change.ScopeId,
                VoxUseMasterBonus: change.VoxUseMasterBonus)
            || (change.Targets ?? []).Distinct().Count() != (change.Targets ?? []).Length)
            return Result<CampaignState>.Fail("invalid_vox_cast_command");
        if (CapabilitySealRules.Blocked(state, casterId, definition.Id)) return Result<CampaignState>.Fail("capability_sealed");
        if (!Supported(definition)) return Result<CampaignState>.Fail("vox_cast_requires_adapter");
        var sheet = state.Characters.Single(c => c.Id == casterId).Sheet!;
        if (VoxCompositeRules.Supported(definition))
        {
            var eligible = VoxCompositeRules.ValidateTarget(state, casterId, change.Targets ?? [], definition);
            if (!eligible.IsSuccess) return Result<CampaignState>.Fail(eligible.Error!);
        }
        if (VoxDamageRules.Supported(definition))
        {
            var eligible = VoxDamageRules.ValidateTarget(state, casterId, change.Targets ?? [], definition);
            if (!eligible.IsSuccess) return Result<CampaignState>.Fail(eligible.Error!);
        }
        if (VoxConditionRules.Supported(definition))
        {
            var eligible = VoxConditionRules.ValidateTarget(state, casterId, change.Targets ?? [], definition);
            if (!eligible.IsSuccess) return Result<CampaignState>.Fail(eligible.Error!);
        }
        if (VoxIntegrityRules.Supported(definition))
        {
            var item = VoxIntegrityRules.ValidateTarget(state, change.Targets ?? [], change.Parameters);
            if (!item.IsSuccess) return Result<CampaignState>.Fail(item.Error!);
            if (!CombatMath.Available(sheet, AttributeKind.Intelligence) || CombatMath.Attribute(sheet, AttributeKind.Intelligence) <= 0)
                return Result<CampaignState>.Fail("vox_integrity_intelligence_unavailable");
        }
        if (VoxHealingRules.Supported(definition) && !VoxHealingRules.ValidTargets(state, change.Targets ?? [], definition))
            return Result<CampaignState>.Fail("vox_healing_single_target_required");
        if (VoxHealingRules.Supported(definition) && !CombatMath.Available(sheet, AttributeKind.Intelligence))
            return Result<CampaignState>.Fail("vox_healing_intelligence_unavailable");
        if (VoxTargetingRules.Typed(definition))
        {
            var geometry = VoxTargetingRules.Validate(state, casterId, change.Targets ?? [], definition);
            if (!geometry.IsSuccess) return Result<CampaignState>.Fail(geometry.Error!);
        }
        if (VoxRecitationRules.Pending(state, casterId) is { } pending
            && (recite || !VoxRecitationRules.AllowsConcurrentCast(state, sheet, pending, definition)))
            return Result<CampaignState>.Fail("vox_recitation_in_progress");
        if (!recite && (state.Assets?.Recitations ?? []).Any(r => r.Id == (change.Id ?? commandId.ToString("N"))))
            return Result<CampaignState>.Fail("manifestation_unavailable");
        var preparation = VoxRules.PrepareCast(sheet, sheet.VoxKnowledge, definition, recite, state);
        if (!preparation.IsSuccess) return Result<CampaignState>.Fail(preparation.Error!);
        if (!CombatValidation.Living(sheet)
            || sheet.Resurgence is { AwaitingAwakening: true } or { RemainingIntegrity: > 0 })
            return Result<CampaignState>.Fail("combat_action_impossible");
        // Quem já é ação bônus não gasta o uso especial do Mestre para virar o que já é.
        var bonus = definition.Activation.ActionCost == "bonus";
        var master = VoxRules.IsMaster(sheet) && definition.VoxGrade is >= 0 and <= 3 && !sheet.VoxMasterBonusUsed;
        // O uso do Mestre sai primeiro; sem ele, o talento que serve a este grau.
        var talent = change.VoxUseMasterBonus && !bonus && !master ? BonusTalent(state, casterId, sheet, definition) : null;
        if (change.VoxUseMasterBonus && (bonus || !master && talent is null))
            return Result<CampaignState>.Fail("vox_master_bonus_unavailable");
        if (state.Table?.Paused == true) return Result<CampaignState>.Fail("session_paused");
        if (!TableRules.SafeBoundary(state)) return Result<CampaignState>.Fail("combat_resolution_pending");
        var active = (state.Encounters ?? []).Where(e => e.Started && !e.Ended).ToArray();
        if (active.Length == 0 && change.VoxUseMasterBonus)
            return Result<CampaignState>.Fail("vox_master_bonus_requires_encounter");
        if (active.Length == 0)
            return CombatAwakeningRules.CarryToEncounter(state, casterId).Length == 0
                ? Result<CampaignState>.Success(state) : Result<CampaignState>.Fail("combat_action_impossible");
        if (active.Length != 1 || active[0].ScopeId != change.ScopeId)
            return Result<CampaignState>.Fail("catalog_scope_unavailable");
        if ((change.Targets ?? []).Any(id => !active[0].Participants.Any(p => p.Profile.CharacterId == id)))
            return Result<CampaignState>.Fail("invalid_manifestation_target");
        if (!useMovement)
        {
            var spent = CombatActionRules.PrepareTurnAction(state, state.Revision, active[0].Id, casterId,
                change.VoxUseMasterBonus || bonus ? CombatCost.Bonus : CombatCost.Main, requiresSpeech: recite);
            if (!spent.IsSuccess || !change.VoxUseMasterBonus) return spent;
            var next = spent.Value!;
            return Result<CampaignState>.Success(next with
            {
                Characters = next.Characters.Select(c => c.Id == casterId ? c with { Sheet = talent is null ? c.Sheet! with { VoxMasterBonusUsed = true } : c.Sheet! with { Talents = [.. c.Sheet.Talents.Select(t => t == talent ? t with { RemainingUses = t.RemainingUses - 1 } : t)] } } : c).ToList()
            });
        }
        var movement = VoxRecitationRules.PrepareMovementCost(state, active[0], casterId);
        if (!movement.IsSuccess) return Result<CampaignState>.Fail(movement.Error!);
        var candidate = CombatActionRules.PrepareTurnAction(state, state.Revision, active[0].Id, casterId, CombatCost.Free, requiresSpeech: true);
        if (!candidate.IsSuccess) return candidate;
        return Result<CampaignState>.Success(candidate.Value! with
        {
            Encounters = candidate.Value!.Encounters!.Select(e => e.Id == active[0].Id ? e with
            {
                Turn = e.Turn! with
                {
                    ImpactOpening = null,
                    MovementSpent = checked(e.Turn!.MovementSpent + movement.Value),
                    MovementRemaining = CombatMovement.Remaining(candidate.Value!, e) - movement.Value
                }
            } : e).ToArray()
        });
    }

    internal static Result<ManifestationPaymentPlan> PreparePayment(CampaignState state, SheetState sheet, ManifestationDefinition definition, decimal time)
    {
        if (!Supported(definition) && !SupportedReaction(definition)) return Result<ManifestationPaymentPlan>.Fail("vox_cast_requires_adapter");
        var policy = ResolvePaymentPolicy(sheet, definition);
        if (!policy.IsSuccess) return Result<ManifestationPaymentPlan>.Fail(policy.Error!);
        var result = EnergyRules.Pay(state, sheet, [policy.Value!], true, time);
        return result.IsSuccess ? Result<ManifestationPaymentPlan>.Success(new(result.Value!, [policy.Value!]))
            : Result<ManifestationPaymentPlan>.Fail(result.Error!);
    }

    // Policy inspection alone does not establish that a definition has a supported execution route.
    internal static Result<EnergyPolicy> ResolvePaymentPolicy(SheetState sheet, ManifestationDefinition definition)
    {
        var baseline = VoxRules.Baseline(definition.VoxGrade!.Value).Value!;
        var ids = definition.EnergyPolicyIds ?? [];
        EnergyPolicy policy;
        if (ids.Length == 0)
        {
            // Identidade estável entre revisões, sem limite artificial pelo tamanho do ID original.
            var key = "vox:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(definition.Id)));
            policy = new(key, definition.Name, definition.Version, EnergyCategory.Vox, baseline.ReferenceEnergy,
                Source: definition.Source, ManifestationId: definition.Id);
        }
        else
        {
            var matches = (sheet.Resources?.Policies ?? []).Where(p => ids.Contains(p.Id)).ToArray();
            if (ids.Length != 1 || matches.Length != 1) return Result<EnergyPolicy>.Fail("energy_policy_unavailable");
            policy = matches[0];
        }
        if (policy.Category != EnergyCategory.Vox || policy.Origin != EnergyOrigin.Own || policy.ControlOverride is not null
            || !policy.SurchargeApplies || policy.Maintenance || policy.IgnoreLimit || policy.VitalPayment || policy.EcoEligible
            || EnergyRules.Manifestation(policy) != definition.Id || (baseline.Grade == 0 ? policy.ReferenceCost != 0 : policy.ReferenceCost <= 0))
            return Result<EnergyPolicy>.Fail("invalid_vox_energy_policy");
        return Result<EnergyPolicy>.Success(policy);
    }

    // Conjuração acelerada, ou o Vox curto logo depois de acertar um ataque comum neste turno.
    public static TalentAcquisition? BonusTalent(CampaignState state, Guid caster, SheetState sheet, ManifestationDefinition definition)
    {
        if (definition.VoxGrade is not { } grade) return null;
        bool Reaches(TalentEffectKind kind) => TalentEffects.Value(state, sheet, kind) >= grade && TalentEffects.Has(state, sheet, kind);
        var struck = (state.Encounters ?? []).SingleOrDefault(e => e.Started && !e.Ended)?.Turn is { VoxOpening: true } turn && turn.CharacterId == caster;
        return struck && Reaches(TalentEffectKind.StrikeVox) && TalentEffects.Usable(state, sheet, TalentEffectKind.StrikeVox) is { } after ? after
            : Reaches(TalentEffectKind.QuickVox) ? TalentEffects.Usable(state, sheet, TalentEffectKind.QuickVox) : null;
    }
}
