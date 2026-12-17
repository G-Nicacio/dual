using Dualidade.Domain;

namespace Dualidade.Rules;

// Candidato puro para arbitragem/adaptador confiável: ação, pagamento e impacto fixo
// resolvido. Não é comando HTTP, ataque, autorização, RNG ou habilitação por catálogo.
public static class ManifestationCombatRules
{
    public static Result<CampaignState> PrepareResolvedImpact(CampaignState original, long expectedRevision,
        Guid commandId, string encounterId, AssetChange activation, CombatCost cost, Guid target,
        DamageResolution damage, DamageSourceNature nature = DamageSourceNature.Unspecified,
        bool requiresBody = true, bool requiresSpeech = false)
    {
        if (original.Revision != expectedRevision) return Result<CampaignState>.Fail("stale_revision");
        if (commandId == Guid.Empty || activation.Action != AssetAction.RecordManifestation
            || activation.CharacterId is not { } caster || activation.Targets is not { Length: 1 }
            || activation.Targets[0] != target || damage is null || !Enum.IsDefined(nature)
            || activation.ResolutionOutcome is not (null or "manual" or "success"))
            return Result<CampaignState>.Fail("invalid_manifestation_commit");
        var action = CombatActionRules.PrepareTurnAction(original, expectedRevision, encounterId, caster, cost, requiresBody, requiresSpeech);
        if (!action.IsSuccess) return action;
        var encounter = action.Value!.Encounters!.Single(e => e.Id == encounterId);
        if (encounter.ScopeId is null || activation.ScopeId != encounter.ScopeId)
            return Result<CampaignState>.Fail("catalog_scope_unavailable");
        if (encounter.Participants.Count(p => p.Profile.CharacterId == target) != 1)
            return Result<CampaignState>.Fail("invalid_manifestation_target");

        // Usar a ativação existente, incluindo escopo, vínculo, pagamento e proveniência.
        // Qualquer falha posterior descarta a ação e a cobrança candidatas conjuntamente.
        var prepared = ManifestationLifecycleRules.Prepare(action.Value!, expectedRevision, commandId, activation);
        if (!prepared.IsSuccess) return Result<CampaignState>.Fail(prepared.Error!);
        var preparedCandidate = prepared.Value!;
        var candidate = preparedCandidate.State;
        var plan = preparedCandidate.Plan;
        var activatedAssets = candidate.Assets!;
        var instance = activatedAssets.Instances!.Single(i => i.Id == plan.InstanceId);
        var definition = activatedAssets.Catalog!.Manifestations!.Single(d => d.Id == plan.DefinitionId && d.Version == plan.DefinitionVersion);
        // Delimitação técnica deste recorte: fixture/arbitragem Special com um efeito fixo,
        // sem acesso racial, manutenção, limites de uso, cooldown, Eco ou pagamento vital.
        if (definition.Category != ManifestationCategory.Special || definition.Activation.Kind != ActivationKind.Active
            || definition.Targeting.Resolution != ResolutionKind.Manual || !definition.ManualOnly
            || definition.MaximumUses is not null || definition.CooldownSeconds is not null
            || definition.Duration.Seconds is not null || definition.Duration.Unit is not ("seconds" or "manual")
            || plan.MaintenancePolicies.Length != 0 || instance.Dependencies.Length != 0
            || instance.ActivationTrace!.PaymentPolicies.Any(p => p.Category != EnergyCategory.Conventional || p.Origin != EnergyOrigin.Own || p.VitalPayment || p.Maintenance || p.EcoEligible)
            || instance.Effects is not { Length: 1 } || instance.Effects[0].Operation != EffectOperation.Damage
            || !ManifestationEffects.Matches(instance.Effects[0], instance.ResolutionOutcome))
            return Result<CampaignState>.Fail("manifestation_commit_requires_arbitration");
        var order = instance.Effects[0].Order;
        var impact = AssetEngine.ApplyResolvedImpact(candidate, commandId,
            new(AssetAction.ApplyManifestationEffect, Id: instance.Id, Reason: activation.Reason, CharacterId: target, EffectOrder: order), damage, nature);
        if (!impact.IsSuccess) return impact;
        var next = impact.Value!;
        var assets = next.Assets!;
        return Result<CampaignState>.Success(next with
        {
            Assets = assets with { Instances = assets.Instances!.Select(i => i.Id == instance.Id ? i with { ImmediateTargets = [new(order, target)] } : i).ToArray() }
        });
    }
}
