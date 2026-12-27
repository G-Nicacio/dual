using Dualidade.Domain;

namespace Dualidade.Rules;

public static class ResourceEngine
{
    public const string Version = "resources-3-control";
    public static bool IsGlobal(ResourceAction action) => action is ResourceAction.AdvanceTime or ResourceAction.Rest or ResourceAction.ContinueRest
        or ResourceAction.CancelRest or ResourceAction.ResolveDecision or ResourceAction.ApproveRestUses;
    public static Result<CampaignState> Apply(CampaignState original, Guid commandId, Guid? targetId, ResourceChange change) =>
        ApplyCore(original, commandId, targetId, change, null);

    public static Result<CampaignState> Apply(CampaignState original, Guid commandId, Guid? targetId, ResourceChange change,
        VitalPaymentProvenance provenance)
    {
        if (change.Action != ResourceAction.Pay || commandId == Guid.Empty || provenance.CampaignId == Guid.Empty || provenance.CampaignId != original.Id
            || provenance.ActorId == Guid.Empty || provenance.CommandId != commandId)
            return Result<CampaignState>.Fail("invalid_resource_command");
        return ApplyCore(original, commandId, targetId, change, provenance);
    }

    private static Result<CampaignState> ApplyCore(CampaignState original, Guid commandId, Guid? targetId, ResourceChange change,
        VitalPaymentProvenance? provenance)
    {
        if (!Enum.IsDefined(change.Action) || change.Reason?.Length > 1000) return Result<CampaignState>.Fail("invalid_resource_command");
        if (change.Exposure is not null && change.Action != ResourceAction.SetSolarExposure) return Result<CampaignState>.Fail("invalid_resource_command");
        if (change.Prepare is not null && change.Action != ResourceAction.PrepareEnergy) return Result<CampaignState>.Fail("invalid_resource_command");
        var state = original with { Characters = original.Characters.ToList(), Timeline = original.Timeline ?? new() };
        try
        {
            if (!EnergyPolicyRevisionRules.ValidHistory(state)) return Result<CampaignState>.Fail("invalid_energy_policy_history");
            if (IsGlobal(change.Action))
            {
                if (state.Table?.Paused == true) return Result<CampaignState>.Fail("session_paused");
                foreach (var trackedCharacter in state.Characters.Where(c => c.Sheet?.Resources is not null).ToArray())
                {
                    var observed = EnergyPolicyRevisionRules.Observe(state, trackedCharacter.Id, trackedCharacter.Sheet!.Resources);
                    if (!observed.IsSuccess) return Result<CampaignState>.Fail(observed.Error!);
                    state = observed.Value!;
                }
                var advanced = ResourceTime.Apply(state, commandId, change);
                if (!advanced.IsSuccess) return advanced;
                foreach (var c in advanced.Value!.Characters.Where(c => c.Sheet?.Resources is not null))
                {
                    var validState = EnergyRules.Validate(c.Sheet!); if (!validState.IsSuccess) return Result<CampaignState>.Fail(validState.Error!);
                }
                return advanced;
            }
            var character = state.Characters.Find(c => c.Id == targetId);
            if (character?.Sheet is not { } sheet) return Result<CampaignState>.Fail("sheet_not_initialized");
            var before = sheet; var time = state.Timeline.Seconds;
            if (state.Table?.Paused == true && change.Action is ResourceAction.Pay or ResourceAction.AllocatePassive or ResourceAction.PrepareEnergy && string.IsNullOrWhiteSpace(change.Reason))
                return Result<CampaignState>.Fail("session_paused");
            if (change.Action is not ResourceAction.Pay and not ResourceAction.AllocatePassive and not ResourceAction.PrepareEnergy && string.IsNullOrWhiteSpace(change.Reason)) return Result<CampaignState>.Fail("reason_required");
            if (change.Action != ResourceAction.Initialize && sheet.Resources is null) return Result<CampaignState>.Fail("resources_not_initialized");
            var observedResources = EnergyPolicyRevisionRules.Observe(state, character.Id, sheet.Resources);
            if (!observedResources.IsSuccess) return Result<CampaignState>.Fail(observedResources.Error!);
            state = observedResources.Value!;
            switch (change.Action)
            {
                case ResourceAction.Initialize:
                case ResourceAction.Configure:
                    if (change.Action == ResourceAction.Initialize && sheet.Resources is not null) return Result<CampaignState>.Fail("resources_already_initialized");
                    var input = change.Configuration ?? new();
                    if (input.Prepared is not null || input.Rhythm is not null || input.AmbientIsolation is not null || input.Arsenal is not null || input.Imposition is not null || input.Regeneration is not null || input.RacialEffects is not null || input.Health is not null || input.Overload != 0 || input.RecoveryRemainder != 0 || input.PaidThisRound || input.ActedThisRound || input.PassiveWindowRound is not null || (input.Passive?.Length ?? 0) != 0 || input.ManifestationOverloads is not null || input.PolicyBindings is not null)
                        return Result<CampaignState>.Fail("invalid_resource_configuration");
                    var current = sheet.Resources ?? new(Health: HealthRules.Initialize(sheet));
                    var knownBindings = EnergyPolicyRevisionRules.WithKnownBindings(state, character.Id, current);
                    if (!knownBindings.IsSuccess) return Result<CampaignState>.Fail(knownBindings.Error!);
                    current = knownBindings.Value!;
                    if (input.ControlLevel is < 0 or > 4 || input.ControlOverride is { } requestedControl && requestedControl != current.ControlOverride && EnergyRules.LegacyControl(requestedControl) is null)
                        return Result<CampaignState>.Fail("invalid_control");
                    if (input.Policies?.Any(p => p is null) == true) return Result<CampaignState>.Fail("invalid_energy_policy");
                    if ((current.Policies ?? []).Any(old => (input.Policies ?? []).Any(next => next.Id == old.Id && next.Version == old.Version
                        && System.Text.Json.JsonSerializer.Serialize(next with { KnownToController = old.KnownToController }) != System.Text.Json.JsonSerializer.Serialize(old)))) return Result<CampaignState>.Fail("catalog_revision_conflict");
                    if ((current.Policies ?? []).Any(old => (input.Policies ?? []).Any(next => next.Id == old.Id && EnergyRules.Manifestation(next) != EnergyRules.Manifestation(old))))
                        return Result<CampaignState>.Fail("manifestation_identity_immutable");
                    if ((input.Policies ?? []).Any(next => !EnergyRules.IdentityMatches(current, next))) return Result<CampaignState>.Fail("manifestation_identity_immutable");
                    if (sheet.AllocationLocked && System.Text.Json.JsonSerializer.Serialize(input.Policies ?? []) != System.Text.Json.JsonSerializer.Serialize(current.Policies ?? [])) return Result<CampaignState>.Fail("energy_policy_revision_locked");
                    var revisions = EnergyPolicyRevisionRules.Configure(state, character.Id, current, input.Policies ?? []);
                    if (!revisions.IsSuccess) return Result<CampaignState>.Fail(revisions.Error!);
                    state = revisions.Value!;
                    sheet = sheet with
                    {
                        Resources = current with
                        {
                            ControlOverride = input.ControlOverride ?? current.ControlOverride,
                            ControlLevel = input.ControlLevel ?? (input.ControlOverride is { } changed && changed != current.ControlOverride ? EnergyRules.LegacyControl(changed) : current.ControlLevel),
                            LimitAdjustment = input.LimitAdjustment,
                            VitalPaymentEligible = input.VitalPaymentEligible,
                            Policies = input.Policies ?? [],
                            PolicyBindings = EnergyRules.BindPolicies(current, [.. current.Policies ?? [], .. input.Policies ?? []]),
                            Counters = input.Counters ?? []
                        },
                        CurrentEnergy = sheet.CurrentEnergy ?? 0
                    };
                    break;
                case ResourceAction.Pay:
                    if (change.PolicyIds is null || change.PolicyIds.Length == 0) return Result<CampaignState>.Fail("energy_policy_unavailable");
                    var policies = new List<EnergyPolicy>();
                    foreach (var id in change.PolicyIds)
                    {
                        var policy = (sheet.Resources!.Policies ?? []).FirstOrDefault(p => p.Id == id);
                        if (policy is null) return Result<CampaignState>.Fail("energy_policy_unavailable"); policies.Add(policy);
                    }
                    var payment = provenance is { } identity
                        ? EnergyRules.Pay(state, sheet, policies.ToArray(), change.Simultaneous, time, identity)
                        : EnergyRules.Pay(state, sheet, policies.ToArray(), change.Simultaneous, time);
                    if (!payment.IsSuccess) return Result<CampaignState>.Fail(payment.Error!);
                    sheet = payment.Value!.Sheet; break;
                case ResourceAction.PrepareEnergy:
                    // Escolher e desistir são livres: o uso do talento só sai quando o pagamento aproveita o efeito.
                    if (change.Prepare is { } chosen)
                    {
                        if (!EnergyTalents.Preparable(chosen) || !TalentEffects.Ready(state, sheet, chosen)) return Result<CampaignState>.Fail("talent_unavailable");
                        sheet = sheet with { Resources = sheet.Resources! with { Prepared = new(chosen, TalentEffects.Find(state, sheet, chosen)!.Value.Own.DefinitionId) } };
                    }
                    else sheet = sheet with { Resources = sheet.Resources! with { Prepared = null } };
                    break;
                case ResourceAction.AllocatePassive:
                    if (sheet.Resources!.PassiveWindowRound != decimal.Floor(time / 10) || sheet.Resources.ActedThisRound) return Result<CampaignState>.Fail("passive_window_closed");
                    if (change.Passive is null) return Result<CampaignState>.Fail("invalid_resource_command");
                    sheet = sheet with { Resources = sheet.Resources with { Passive = change.Passive } }; break;
                case ResourceAction.OpenPassiveWindow:
                    if (sheet.Resources!.ActedThisRound) return Result<CampaignState>.Fail("passive_window_closed");
                    sheet = sheet with { Resources = sheet.Resources with { PassiveWindowRound = decimal.Floor(time / 10) } }; break;
                case ResourceAction.ClosePassiveWindow:
                    sheet = sheet with { Resources = sheet.Resources! with { PassiveWindowRound = null, ActedThisRound = true } }; break;
                case ResourceAction.Health:
                    if (change.Health is { Action: HealthAction.BeginTrwanie or HealthAction.EndTrwanie } transition)
                        return TrwanieRules.Transition(state, character.Id, transition, commandId.ToString("N"));
                    if (change.Health is null) return Result<CampaignState>.Fail("invalid_health_command");
                    var health = HealthRules.Apply(sheet, change.Health, commandId.ToString("N"), time);
                    if (!health.IsSuccess) return Result<CampaignState>.Fail(health.Error!);
                    sheet = health.Value!; break;
                case ResourceAction.SetBalance:
                    var available = EnergyRules.Derive(sheet);
                    if (!available.IsSuccess || change.Balance is null || change.Balance < 0 || change.Balance > available.Value!.Reserve) return Result<CampaignState>.Fail("invalid_energy_balance");
                    sheet = sheet with { CurrentEnergy = change.Balance, Resources = sheet.Resources! with { RecoveryRemainder = 0 } }; break;
                case ResourceAction.ResolveOverloads:
                    if (!EnergyRules.NeedsOverloadResolution(sheet.Resources!) || change.Overloads is null || change.Overloads.Length > 1000)
                        return Result<CampaignState>.Fail("legacy_overload_resolution_unavailable");
                    // Explicit GM reconstruction only; never copy the global count to every manifestation.
                    var knownContexts = (sheet.Resources!.Policies ?? []).Select(EnergyRules.Manifestation)
                        .Concat((sheet.Resources.ManifestationOverloads ?? []).Select(c => c.ManifestationId)).ToHashSet();
                    if (change.Overloads.Any(c => c is null || !knownContexts.Contains(c.ManifestationId))
                        || (sheet.Resources.ManifestationOverloads ?? []).Any(c => !change.Overloads.Contains(c)))
                        return Result<CampaignState>.Fail("invalid_overload_resolution");
                    sheet = sheet with { Resources = sheet.Resources with { Overload = 0, PaidThisRound = false, ManifestationOverloads = change.Overloads } }; break;
                case ResourceAction.SetSolarExposure:
                    if (change.Exposure is not { } exposure || !Enum.IsDefined(exposure.Incidence) || !AssetCatalogRules.Text(exposure.Source)
                        || change != new ResourceChange(ResourceAction.SetSolarExposure, Reason: change.Reason, Exposure: exposure)) return Result<CampaignState>.Fail("invalid_solar_exposure");
                    sheet = sheet with { Resources = sheet.Resources! with { RacialEffects = (sheet.Resources.RacialEffects ?? new()) with { Exposure = exposure } } };
                    break;
                case ResourceAction.RegisterTimedEffect:
                    if (change.Effect is not { } effect || effect.CharacterId != character.Id || string.IsNullOrWhiteSpace(effect.Id) || string.IsNullOrWhiteSpace(effect.Source)
                        || !Enum.IsDefined(effect.Kind) || effect.Kind is TimedEffectKind.PropertyExpiry or TimedEffectKind.ManifestationExpiry || effect.ManifestationInstanceId is not null || effect.MaintenanceGroup is not null || effect.RacialInstanceId is not null || effect.PropertyId is not null || effect.ExpiresAt is null || effect.ExpiresAt < time || effect.NextMaintenanceAt < time || effect.IntervalSeconds <= 0
                        || (state.Timeline!.Effects ?? []).Any(e => e.Id == effect.Id)) return Result<CampaignState>.Fail("invalid_timed_effect");
                    if (effect.Kind == TimedEffectKind.Maintenance && (effect.NextMaintenanceAt is null || !(sheet.Resources!.Policies ?? []).Any(p => p.Id == effect.PolicyId && p.Maintenance))) return Result<CampaignState>.Fail("invalid_timed_effect");
                    if (effect.Kind == TimedEffectKind.ModifierExpiry && !sheet.Modifiers.Any(m => m.Id == effect.ModifierId && m.Layer == ModifierLayer.Temporary && m.Active)) return Result<CampaignState>.Fail("invalid_timed_effect");
                    if (effect.PinnedPolicy is not null) return Result<CampaignState>.Fail("invalid_timed_effect");
                    var pinned = effect.Kind == TimedEffectKind.Maintenance ? (sheet.Resources!.Policies ?? []).Single(p => p.Id == effect.PolicyId) : null;
                    state = state with { Timeline = state.Timeline with { Effects = [.. state.Timeline.Effects ?? [], effect with { PinnedPolicy = pinned }] } }; break;
                case ResourceAction.CancelTimedEffect:
                    if ((state.Timeline!.Effects ?? []).Any(e => e.Id == change.EffectId && e.RacialInstanceId is not null)) return Result<CampaignState>.Fail("racial_end_required");
                    if (!(state.Timeline.Effects ?? []).Any(e => e.Id == change.EffectId && e.CharacterId == character.Id && e.ManifestationInstanceId is null)) return Result<CampaignState>.Fail("invalid_timed_effect");
                    state = state with
                    {
                        Timeline = state.Timeline with
                        {
                            Effects = (state.Timeline.Effects ?? []).Where(e => e.Id != change.EffectId).ToArray(),
                            Decision = state.Timeline.Decision?.EffectId == change.EffectId ? null : state.Timeline.Decision
                        }
                    }; break;
                default: return Result<CampaignState>.Fail("invalid_resource_command");
            }
            var reconciled = EnergyRules.Reconcile(before, sheet, change.Action == ResourceAction.AllocatePassive);
            if (!reconciled.IsSuccess) return Result<CampaignState>.Fail(reconciled.Error!);
            sheet = reconciled.Value!;
            var valid = EnergyRules.Validate(sheet); if (!valid.IsSuccess) return Result<CampaignState>.Fail(valid.Error!);
            state.Characters[state.Characters.IndexOf(character)] = character with { Sheet = sheet };
            return Result<CampaignState>.Success(VoxOriginalPassiveRules.Reconcile(state, commandId));
        }
        catch (OverflowException) { return Result<CampaignState>.Fail("numeric_overflow"); }
    }
}
