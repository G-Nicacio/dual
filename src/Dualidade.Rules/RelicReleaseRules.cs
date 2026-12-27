using Dualidade.Domain;

namespace Dualidade.Rules;

// Abertura e encerramento transacionais reutilizam o candidato puro, sem receber
// valores de Energy ou resultados do cliente. A autorização permanece no serviço.
public static class RelicReleaseRules
{
    internal static bool IsRoot(AssetState assets, ManifestationInstance instance) =>
        (assets.Catalog?.Manifestations ?? []).Any(d => d.Id == instance.DefinitionId
            && d.Version == instance.DefinitionVersion && AssetEngine.TypedRelease(d));

    internal static Result<CampaignState> Execute(CampaignState original, Guid commandId, AssetChange change)
    {
        if (change.CharacterId is not { } actor || commandId == Guid.Empty)
            return Result<CampaignState>.Fail("invalid_asset_command");
        var active = (original.Encounters ?? []).Where(e => e.Started && !e.Ended).ToArray();
        if (active.Length > 1) return Result<CampaignState>.Fail("encounter_unavailable");
        if (change.Action == AssetAction.EndRelicRelease)
        {
            if (change != new AssetChange(AssetAction.EndRelicRelease, Id: change.Id, CharacterId: actor, Reason: change.Reason))
                return Result<CampaignState>.Fail("invalid_asset_command");
            var assets = original.Assets ?? new();
            var root = (assets.Instances ?? []).SingleOrDefault(i => i.Id == change.Id && i.CasterId == actor
                && i.Status == InstanceStatus.Active && IsRoot(assets, i));
            if (root is null || !(assets.Bonds ?? []).Any(b => b.Id == root.BondId && b.End is null && b.Release))
                return Result<CampaignState>.Fail("relic_release_unavailable");
            if (!TableRules.SafeBoundary(original) || active.Any(e => e.DivineMaintenance is not null))
                return Result<CampaignState>.Fail("combat_resolution_pending");
            if (original.Table?.Paused == true) return Result<CampaignState>.Fail("session_paused");
            if (active.Length == 1 && active[0].Participants.Any(p => p.Profile.CharacterId == actor))
            {
                var valid = CombatActionRules.PrepareTurnAction(original, original.Revision, active[0].Id, actor, CombatCost.Free, requiresBody: false);
                if (!valid.IsSuccess) return Result<CampaignState>.Fail(valid.Error!);
            }
            // Validar o turno, mas não usar o candidato de ação: encerrar não compromete
            // movimento, ação, passiva, Energy nem abre uma nova janela de reação.
            return AssetEngine.EndLifecycleInstance(original, commandId, root.Id, change.Reason!);
        }
        if (active.Length != 1) return Result<CampaignState>.Fail("encounter_unavailable");
        var activation = new AssetChange(AssetAction.RecordManifestation, Id: change.Id, Reason: change.Reason,
            CharacterId: actor, DefinitionId: change.DefinitionId, DefinitionVersion: change.DefinitionVersion,
            BondId: change.BondId, Targets: change.Targets, Space: change.Space, Parameters: change.Parameters,
            ScopeId: change.ScopeId, ResolutionOutcome: change.ResolutionOutcome);
        if (change != (activation with { Action = AssetAction.ActivateRelicRelease, ScheduleRequest = change.ScheduleRequest, ImmediateTargets = change.ImmediateTargets }))
            return Result<CampaignState>.Fail("invalid_asset_command");
        var prepared = Prepare(original, original.Revision, commandId, active[0].Id, activation);
        if (!prepared.IsSuccess) return Result<CampaignState>.Fail(prepared.Error!);
        var candidate = prepared.Value!;
        var plan = candidate.Plan;
        // Somente ciclos explícitos implementados. Nunca abrir uma forma que deveria
        // cobrar ou resolver consequências sem fazê-lo.
        if (plan.Duration.SurvivesAccessLoss)
            return Result<CampaignState>.Fail("release_duration_requires_adapter");
        if (change.ImmediateTargets is not null && !(plan.Duration.Unit == "seconds" && plan.Duration.Seconds == 0))
            return Result<CampaignState>.Fail("invalid_asset_command");
        if ((plan.Duration.Unit is "manual" or "sustained") && plan.Duration.Seconds is null
            && plan.MaintenancePolicies.Length == 0 && change.ScheduleRequest is null)
            return Result<CampaignState>.Success(RacialDeclarationRules.Open(candidate.State, actor, commandId, plan.InstanceId));
        // Uma Liberação instantânea resolve consequências fixas explicitamente
        // arbitradas e encerra na mesma transação; sem janela de acesso intermediária.
        if (plan.Duration.Unit == "seconds" && plan.Duration.Seconds == 0)
        {
            if (plan.MaintenancePolicies.Length != 0 || change.ScheduleRequest is not null)
                return Result<CampaignState>.Fail("release_duration_requires_adapter");
            var targets = change.ImmediateTargets ?? [];
            if (targets.Any(t => t is null || !active[0].Participants.Any(p => p.Profile.CharacterId == t.CharacterId)))
                return Result<CampaignState>.Fail("invalid_manifestation_target");
            var resolved = ManifestationCommitRules.ResolveActivatedImmediate(candidate.State, commandId, activation, targets);
            if (!resolved.IsSuccess) return resolved;
            return AssetEngine.EndLifecycleInstance(resolved.Value!, commandId, plan.InstanceId, activation.Reason!);
        }
        var indefinite = plan.Duration.Unit == "sustained" && plan.Duration.Seconds is null && plan.MaintenancePolicies.Length >= 1;
        if ((!indefinite && (plan.Duration.Unit != "seconds" || plan.NominalEndAt is null))
            || plan.MaintenancePolicies.Any(p => p.Category != EnergyCategory.Relic || p.Origin != EnergyOrigin.Own
                || p.VitalPayment || p.EcoEligible))
            return Result<CampaignState>.Fail("release_duration_requires_adapter");
        var schedule = change.ScheduleRequest;
        return ManifestationScheduleRules.AttachRelease(candidate, schedule?.FirstMaintenanceAt, schedule?.IntervalSeconds);
    }

    public static Result<ManifestationLifecycleCandidate> Prepare(CampaignState original, long expectedRevision,
        Guid commandId, string encounterId, AssetChange activation)
    {
        try { return PrepareCore(original, expectedRevision, commandId, encounterId, activation); }
        catch (OverflowException) { return Result<ManifestationLifecycleCandidate>.Fail("numeric_overflow"); }
        catch (InvalidOperationException) { return Result<ManifestationLifecycleCandidate>.Fail("invalid_asset_reference"); }
    }

    private static Result<ManifestationLifecycleCandidate> PrepareCore(CampaignState original, long expectedRevision,
        Guid commandId, string encounterId, AssetChange activation)
    {
        if (original.Revision != expectedRevision) return Result<ManifestationLifecycleCandidate>.Fail("stale_revision");
        if (commandId == Guid.Empty || activation.Action != AssetAction.RecordManifestation
            || activation.CharacterId is not { } actor || activation.BondId is not { } bondId
            || activation.ImmediateTargets is not null || activation.ResolutionOutcome is not (null or "manual" or "success"))
            return Result<ManifestationLifecycleCandidate>.Fail("invalid_manifestation_commit");
        if (original.Table?.Paused == true) return Result<ManifestationLifecycleCandidate>.Fail("session_paused");
        if (!TableRules.SafeBoundary(original) || (original.Encounters ?? []).Any(e => e.DivineMaintenance is not null))
            return Result<ManifestationLifecycleCandidate>.Fail("combat_resolution_pending");
        var assets = original.Assets ?? new();
        var active = (original.Encounters ?? []).Where(e => e.Started && !e.Ended).ToArray();
        if (active.Length != 1 || active[0].Id != encounterId) return Result<ManifestationLifecycleCandidate>.Fail("encounter_unavailable");
        var encounter = active[0];
        var scope = (assets.Scopes ?? []).SingleOrDefault(s => s.Id == activation.ScopeId && s.End is null);
        if (scope is null || encounter.ScopeId != scope.Id) return Result<ManifestationLifecycleCandidate>.Fail("catalog_scope_unavailable");
        var pin = scope.Pins.SingleOrDefault(p => p.Id == activation.DefinitionId);
        if (activation.DefinitionVersion is not null && activation.DefinitionVersion != pin?.Version)
            return Result<ManifestationLifecycleCandidate>.Fail("manifestation_revision_pinned");
        var definition = (assets.Catalog?.Manifestations ?? []).SingleOrDefault(d => d.Id == pin?.Id && d.Version == pin.Version);
        if (definition is null || definition.Category != ManifestationCategory.Release || !definition.Verified
            || !definition.Access.Eligible || !definition.ManualOnly || !AssetCatalogRules.ValidManifestation(definition)
            || definition.Activation.Kind != ActivationKind.Active || definition.CooldownSeconds is not null || definition.MaximumUses is not null)
            return Result<ManifestationLifecycleCandidate>.Fail("release_executor_requires_definition");
        if (!TechniqueOriginRules.CanUse(assets, definition, actor)) return Result<ManifestationLifecycleCandidate>.Fail("manifestation_access_denied");
        var bonds = (assets.Bonds ?? []).Where(b => b.Id == bondId && b.BearerId == actor && b.RelicId == definition.Origin.RelicId && b.End is null).ToArray();
        if (bonds.Length != 1 || !(assets.Relics ?? []).Any(r => r.Id == bonds[0].RelicId && r.Integrity > 0)
            || (assets.Bonds ?? []).Count(b => b.End is null && (b.BearerId == actor || b.RelicId == bonds[0].RelicId)) != 1)
            return Result<ManifestationLifecycleCandidate>.Fail("relic_bond_unavailable");
        var bond = bonds[0];
        if (!bond.Consent) return Result<ManifestationLifecycleCandidate>.Fail("relic_consent_required");
        if ((assets.Relics ?? []).Single(r => r.Id == bond.RelicId).ReleaseConstraint is { } constraint
            && (assets.Bonds ?? []).Any(b => b.End is null && b.Release && b.RelicId != bond.RelicId
                && (assets.Relics ?? []).Any(r => r.Id == b.RelicId && r.ReleaseConstraint?.GroupId == constraint.GroupId)))
            return Result<ManifestationLifecycleCandidate>.Fail("release_incompatibility");
        if (bond.Release) return Result<ManifestationLifecycleCandidate>.Fail("relic_release_already_active");
        if (!AssetEngine.RelicManifestationKnown(assets, bond, definition)) return Result<ManifestationLifecycleCandidate>.Fail("manifestation_access_denied");
        if (CapabilitySealRules.Blocked(original, actor, definition.Id)) return Result<ManifestationLifecycleCandidate>.Fail("capability_sealed");
        var sheet = original.Characters.SingleOrDefault(c => c.Id == actor)?.Sheet;
        if (sheet is null || sheet.Resurgence is { AwaitingAwakening: true } or { RemainingIntegrity: > 0 })
            return Result<ManifestationLifecycleCandidate>.Fail("combat_action_impossible");
        if ((activation.Targets ?? []).Any(t => !encounter.Participants.Any(p => p.Profile.CharacterId == t)))
            return Result<ManifestationLifecycleCandidate>.Fail("invalid_manifestation_target");
        // Apenas custos explicitamente cadastrados. Sem deduzir ação pela relação narrativa,
        // preço pela maestria ou pagamento gratuito a partir de referência ausente.
        if (definition.Activation.ActionCost != "movement")
            return Result<ManifestationLifecycleCandidate>.Fail("release_action_requires_arbitration");
        var ids = definition.EnergyPolicyIds ?? [];
        if (ids.Length == 0 || ids.Distinct(StringComparer.Ordinal).Count() != ids.Length
            || ids.Any(id => (sheet.Resources?.Policies ?? []).Count(p => p.Id == id && p.Category == EnergyCategory.Relic
                && p.Origin == EnergyOrigin.Own && !p.Maintenance && !p.VitalPayment && !p.EcoEligible) != 1
                || (sheet.Resources?.Policies ?? []).Count(p => p.Id == id) != 1))
            return Result<ManifestationLifecycleCandidate>.Fail("release_payment_requires_arbitration");
        var spent = CombatActionRules.PrepareTurnAction(original, expectedRevision, encounterId, actor, CombatCost.Free);
        if (!spent.IsSuccess) return Result<ManifestationLifecycleCandidate>.Fail(spent.Error!);
        var participant = CombatValidation.Participant(original, encounter, actor);
        if (CombatValidation.Restricted(participant, ActionRestriction.Movement | ActionRestriction.Body))
            return Result<ManifestationLifecycleCandidate>.Fail("combat_action_unavailable");
        var cost = CombatMovement.Maximum(original, encounter, actor);
        var remaining = CombatMovement.Remaining(original, encounter);
        if (cost <= 0 || remaining < cost) return Result<ManifestationLifecycleCandidate>.Fail("insufficient_movement");
        var candidate = spent.Value! with
        {
            Encounters = spent.Value!.Encounters!.Select(e => e.Id == encounterId ? e with
            {
                Turn = e.Turn! with { ImpactOpening = null, MovementSpent = checked(e.Turn!.MovementSpent + cost), MovementRemaining = remaining - cost }
            } : e).ToArray()
        };
        // A flag e a instância paga existem apenas no candidato; falha de pagamento,
        // de alvo, de revisão ou de manutenção descarta ambos e a ação consumida.
        var opened = AssetEngine.ApplyReleaseStep(candidate, commandId, new(AssetAction.SetRelease, Id: bondId, Reason: activation.Reason, Release: true));
        if (!opened.IsSuccess) return Result<ManifestationLifecycleCandidate>.Fail(opened.Error!);
        return ManifestationLifecycleRules.PrepareRelease(opened.Value!, expectedRevision, commandId, activation);
    }
}
