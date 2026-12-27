using Dualidade.Domain;

namespace Dualidade.Rules;

// O cérebro e o relógio pertencem ao personagem, nunca à Relíquia. O RNG é
// exclusivamente do encontro e a prévia usa um candidato descartável.
public static class ImpositionRules
{
    public static bool Blocked(CampaignState state, Guid actor, ManifestationDefinition definition) =>
        definition.Origin.TechniqueId is not null && definition.Origin.RelicId is null
        && state.Characters.SingleOrDefault(c => c.Id == actor)?.Sheet?.Resources?.Imposition is { } status
        && (status.InjuryId is not null || status.CooldownUntil > (state.Timeline?.Seconds ?? 0));

    internal static bool Valid(ImpositionState? status) => status is null || status.Attempts >= 0
        && (status.ActiveInstanceId is null) == (status.ActiveCooldownRounds is null)
        && status.ActiveCooldownRounds is not <= 0 && status.CooldownUntil is not < 0
        && (status.ActiveInstanceId is null || status.InjuryId is null && status.CooldownUntil is null);

    private static CampaignState Set(CampaignState state, Guid actor, ImpositionState status) => state with
    {
        Characters = state.Characters.Select(c => c.Id == actor ? c with
        {
            Sheet = c.Sheet! with
            { Resources = c.Sheet!.Resources! with { Imposition = status } }
        } : c).ToList()
    };

    // O número da tentativa é fixado na abertura, mesmo se houver descanso longo
    // durante uma instância. Só o seu encerramento inicia o intervalo.
    internal static CampaignState ReconcileEnded(CampaignState state)
    {
        foreach (var c in state.Characters.ToArray())
        {
            if (c.Sheet?.Resources?.Imposition is not { ActiveInstanceId: { } id, ActiveCooldownRounds: { } rounds } status) continue;
            var instance = (state.Assets?.Instances ?? []).SingleOrDefault(i => i.Id == id && i.CasterId == c.Id);
            if (instance is not { Status: InstanceStatus.Ended, End: { } end }) continue;
            state = Set(state, c.Id, status with
            { ActiveInstanceId = null, ActiveCooldownRounds = null, CooldownUntil = checked(end + rounds * 10) });
        }
        return state;
    }

    public static Result<CampaignState> Preview(CampaignState original, Guid commandId, AssetChange change) => Execute(original, commandId, change, true);

    internal static Result<CampaignState> Execute(CampaignState original, Guid commandId, AssetChange change, bool preview = false)
    {
        try { return ExecuteCore(original, commandId, change, preview); }
        catch (OverflowException) { return Result<CampaignState>.Fail("numeric_overflow"); }
        catch (InvalidOperationException e) when (e.Message is "regeneration_boundary_requires_arbitration" or "invalid_physical_rolls")
        { return Result<CampaignState>.Fail(e.Message); }
        catch (InvalidOperationException) { return Result<CampaignState>.Fail("invalid_asset_reference"); }
    }

    private static Result<CampaignState> ExecuteCore(CampaignState original, Guid commandId, AssetChange change, bool preview)
    {
        if (commandId == Guid.Empty || change.CharacterId is not { } actor)
            return Result<CampaignState>.Fail("invalid_asset_command");
        var activation = new AssetChange(AssetAction.RecordManifestation, Id: change.Id, Reason: change.Reason,
            CharacterId: actor, DefinitionId: change.DefinitionId, DefinitionVersion: change.DefinitionVersion,
            Targets: change.Targets, Space: change.Space, Parameters: change.Parameters, ScopeId: change.ScopeId,
            ResolutionOutcome: change.ResolutionOutcome);
        if (change != (activation with { Action = AssetAction.ActivateImposition })
            || activation.ResolutionOutcome is not (null or "manual" or "success"))
            return Result<CampaignState>.Fail("invalid_asset_command");
        if (!TableRules.SafeBoundary(original) || (original.Encounters ?? []).Any(e => e.DivineMaintenance is not null))
            return Result<CampaignState>.Fail("combat_resolution_pending");
        var encounters = (original.Encounters ?? []).Where(e => e.Started && !e.Ended).ToArray();
        if (encounters.Length != 1) return Result<CampaignState>.Fail("encounter_unavailable");
        var encounter = encounters[0];
        var assets = original.Assets ?? new();
        var scope = (assets.Scopes ?? []).SingleOrDefault(s => s.Id == change.ScopeId && s.End is null);
        if (scope is null || encounter.ScopeId != scope.Id) return Result<CampaignState>.Fail("catalog_scope_unavailable");
        var pin = scope.Pins.SingleOrDefault(p => p.Id == activation.DefinitionId);
        if (activation.DefinitionVersion is not null && activation.DefinitionVersion != pin?.Version)
            return Result<CampaignState>.Fail("manifestation_revision_pinned");
        var definition = (assets.Catalog?.Manifestations ?? []).SingleOrDefault(d => d.Id == pin?.Id && d.Version == pin.Version);
        if (definition is null || definition.Category != ManifestationCategory.Expansion || !definition.Verified
            || !definition.ManualOnly || !definition.Access.Eligible || !definition.Access.Known
            || !AssetCatalogRules.ValidManifestation(definition) || definition.Activation.Kind != ActivationKind.Active
            || definition.Activation.ActionCost != "movement" || definition.CooldownSeconds is not null || definition.MaximumUses is not null)
            return Result<CampaignState>.Fail("imposition_executor_requires_definition");
        if (!TechniqueOriginRules.CanUse(assets, definition, actor)) return Result<CampaignState>.Fail("manifestation_access_denied");
        if (Blocked(original, actor, definition)) return Result<CampaignState>.Fail("imposition_neurological_block");
        var sheet = original.Characters.SingleOrDefault(c => c.Id == actor)?.Sheet;
        if (sheet?.Resources is null || sheet.Resurgence is { AwaitingAwakening: true } or { RemainingIntegrity: > 0 })
            return Result<CampaignState>.Fail("combat_action_impossible");
        var status = sheet.Resources.Imposition ?? new();
        if (!Valid(status)) return Result<CampaignState>.Fail("invalid_imposition_state");
        if (status.ActiveInstanceId is not null || (assets.Instances ?? []).Any(i => i.CasterId == actor && i.Status == InstanceStatus.Active
            && (assets.Catalog?.Manifestations ?? []).Any(d => d.Id == i.DefinitionId && d.Version == i.DefinitionVersion && d.Category == ManifestationCategory.Expansion)))
            return Result<CampaignState>.Fail("imposition_already_active");
        var terms = ImpositionAttemptRules.Quote(status.Attempts);
        if (!terms.IsSuccess) return Result<CampaignState>.Fail(terms.Error!);
        var now = original.Timeline?.Seconds ?? 0;
        var attemptTerms = terms.Value!;
        var cooldown = checked(now + attemptTerms.CooldownRounds * 10);
        var duration = definition.Duration;
        var finite = duration.Unit == "seconds" && duration.Seconds > 0 && definition.Effects.Length == 0;
        if (duration.SurvivesAccessLoss || (definition.MaintenancePolicyIds ?? []).Length != 0
            || !finite && !((duration.Unit is "manual" or "sustained") && duration.Seconds is null))
            return Result<CampaignState>.Fail("imposition_duration_requires_adapter");
        var ids = definition.EnergyPolicyIds ?? [];
        if (ids.Length == 0 || ids.Distinct(StringComparer.Ordinal).Count() != ids.Length
            || ids.Any(id => (sheet.Resources.Policies ?? []).Count(p => p.Id == id && p.Category == EnergyCategory.Conventional
                && p.Origin == EnergyOrigin.Own && !p.Maintenance && !p.VitalPayment && !p.EcoEligible) != 1
                || (sheet.Resources.Policies ?? []).Count(p => p.Id == id) != 1))
            return Result<CampaignState>.Fail("imposition_payment_requires_arbitration");
        if ((activation.Targets ?? []).Any(t => !encounter.Participants.Any(p => p.Profile.CharacterId == t)))
            return Result<CampaignState>.Fail("invalid_manifestation_target");
        var spent = CombatActionRules.PrepareTurnAction(original, original.Revision, encounter.Id, actor, CombatCost.Free);
        if (!spent.IsSuccess) return spent;
        var participant = CombatValidation.Participant(original, encounter, actor);
        if (CombatValidation.Restricted(participant, ActionRestriction.Movement | ActionRestriction.Body))
            return Result<CampaignState>.Fail("combat_action_unavailable");
        var cost = CombatMovement.Maximum(original, encounter, actor);
        var remaining = CombatMovement.Remaining(original, encounter);
        if (cost <= 0 || remaining < cost) return Result<CampaignState>.Fail("insufficient_movement");
        var moved = spent.Value! with
        {
            Encounters = spent.Value!.Encounters!.Select(e => e.Id == encounter.Id ? e with
            { Turn = e.Turn! with { ImpactOpening = null, MovementSpent = checked(e.Turn!.MovementSpent + cost), MovementRemaining = remaining - cost } } : e).ToArray()
        };
        // Validar todo o candidato antes do sorteio; uma tentativa inválida não gasta
        // Energy, ação, contador ou cursor. A ativação provisória nunca é publicada.
        var prepared = ManifestationLifecycleRules.PrepareImposition(moved, original.Revision, commandId, activation);
        if (!prepared.IsSuccess) return Result<CampaignState>.Fail(prepared.Error!);
        var candidate = prepared.Value!;
        var opened = finite ? ManifestationScheduleRules.AttachImposition(candidate) : Result<CampaignState>.Success(candidate.State);
        if (!opened.IsSuccess) return opened;
        // Pré-validar também o intervalo contado a partir da expiração nominal.
        if (candidate.Plan.NominalEndAt is { } end) _ = checked(end + attemptTerms.CooldownRounds * 10);
        // A prévia mostra apenas pagamento/movimento, nunca sorteia nem revela abertura/lesão.
        var paidOnly = moved with
        {
            Characters = moved.Characters.Select(c => c.Id == actor
            ? c with { Sheet = candidate.State.Characters.Single(n => n.Id == actor).Sheet } : c).ToList()
        };
        if (attemptTerms.InjuryChancePercent > 0)
            RegenerationCombatRules.GuardEndTurn(new CombatSession(paidOnly, paidOnly.Encounters!.Single(e => e.Id == encounter.Id), commandId, null));
        if (preview) return Result<CampaignState>.Success(paidOnly);
        var dice = new CombatDice(encounter.Seed, encounter.RandomCursor);
        int? face = attemptTerms.InjuryChancePercent is 0 or 100 ? null : dice.Draw(100);
        var decision = ImpositionAttemptRules.Evaluate(status.Attempts, face ?? (attemptTerms.InjuryChancePercent == 0 ? 100 : 1)).Value!;
        var openedState = opened.Value!;
        var instance = openedState.Assets!.Instances!.Single(i => i.Id == candidate.Plan.InstanceId);
        var nextStatus = status with
        {
            Attempts = decision.Terms.Attempt,
            LastAttempt = new(commandId, now, decision.Terms.Attempt, decision.Terms.InjuryChancePercent, face, decision.Injured, instance.OwnCostPaid)
        };
        if (!decision.Injured)
        {
            var next = Set(openedState, actor, nextStatus with
            { ActiveInstanceId = candidate.Plan.InstanceId, ActiveCooldownRounds = decision.Terms.CooldownRounds, CooldownUntil = null });
            var session = new CombatSession(next, next.Encounters!.Single(e => e.Id == encounter.Id) with { RandomCursor = dice.Cursor }, commandId, null);
            session.Event("imposition_opened", actor);
            return Result<CampaignState>.Success(RacialDeclarationRules.Open(session.Finish(), actor, commandId, candidate.Plan.InstanceId));
        }
        // Descartar instância, efeitos, histórico de ativação e demais mudanças do
        // candidato de sucesso. Conservar exclusivamente a cobrança validada.
        var payment = ManifestationPaymentRules.Prepare(moved, moved.Characters.Single(c => c.Id == actor).Sheet!, definition, now);
        if (!payment.IsSuccess) return Result<CampaignState>.Fail(payment.Error!);
        var paid = payment.Value!.Outcome.Sheet;
        var resources = paid.Resources!;
        var injury = new InjuryRecord("imposition:" + commandId.ToString("N"), "cérebro", "Lesão neurológica por Imposição", Neurological: true);
        paid = paid with
        {
            Resources = resources with
            {
                Imposition = nextStatus with { CooldownUntil = cooldown, InjuryId = injury.Id },
                Health = resources.Health! with { Injuries = [.. resources.Health!.Injuries ?? [], injury] }
            }
        };
        var failed = moved with { Characters = moved.Characters.Select(c => c.Id == actor ? c with { Sheet = paid } : c).ToList() };
        failed = AssetEngine.ReconcileImpositionAccess(failed);
        var current = failed.Encounters!.Single(e => e.Id == encounter.Id);
        var failedSession = new CombatSession(failed, current with
        {
            RandomCursor = dice.Cursor,
            Turn = current.Turn! with
            { ImpactOpening = null, MainAvailable = false, BonusAvailable = false, FreeInteractionAvailable = false, MovementSpent = CombatMovement.TotalAllowance(original, encounter), MovementRemaining = 0 }
        }, commandId, null);
        failedSession.Event("imposition_injury", actor);
        CombatTurns.EndTurn(failedSession);
        return Result<CampaignState>.Success(failedSession.Finish());
    }
}
