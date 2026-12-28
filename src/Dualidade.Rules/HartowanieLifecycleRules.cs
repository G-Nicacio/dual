using Dualidade.Domain;

namespace Dualidade.Rules;

public sealed record HartowanieStep(CampaignState State, HartowanieActive? Active, decimal Paid = 0, string? EndReason = null);

// Candidatos internos: o chamador usa o pin individual aprovado pelo mestre.
// HartowanieCombatRules persiste estado/instância juntos; o serviço autoriza o controlador.
public static class HartowanieLifecycleRules
{
    public const decimal ActivationCost = 200, MaintenanceCost = 100;
    // Discriminador explícito aprovado no catálogo; não inferir por nome nem por custo.
    public static bool ValidDefinition(ManifestationDefinition d) => d.Category == ManifestationCategory.Racial
        && d.Origin == new ManifestationOrigin(EntityKind.Character)
        && d.Access is { RequiresRelease: false } && !string.IsNullOrWhiteSpace(d.Access.MasteryId)
        && d.Activation is { Kind: ActivationKind.Active, ActionCost: "bonus", Trigger: "", Recitation: "" }
        && d.Targeting is
        {
            Hartowanie: true, Targets: "self", Resolution: ResolutionKind.Automatic, RangeMetres: null,
            Area: "", Attribute: null, Difficulty: null, Defense: "", LineOfSight: false, LineOfEffect: false,
            StrahlSalvo: null, StrahlVariant: null, VoxHalfDamageOnSave: false, VoxSharedSave: false
        }
        && d.Duration is { Unit: "sustained", Seconds: null, SurvivesAccessLoss: false }
        && d.Effects is { Length: 0 } && d.EnergyPolicyIds is { Length: 1 } && d.MaintenancePolicyIds is { Length: 1 }
        && d.EnergyPolicyIds[0] != d.MaintenancePolicyIds[0]
        && d.MaximumUses is null && d.CooldownSeconds is null && string.IsNullOrEmpty(d.ResourceCosts);

    public static Result<HartowanieBinding> Bind(CampaignState state, Encounter encounter, Guid actor, DefinitionPin approvedPin)
    {
        var definitions = (state.Assets?.Catalog?.Manifestations ?? []).Where(d => d.Id == approvedPin.Id && d.Version == approvedPin.Version).ToArray();
        var definition = definitions.Length == 1 ? definitions[0] : null;
        if (definition is not { Verified: true } || !AssetCatalogRules.ValidManifestation(definition) || !ValidDefinition(definition)
            || !definition.Access.Eligible || !definition.Access.Known)
            return Result<HartowanieBinding>.Fail("hartowanie_definition_unavailable");
        if (!(state.Assets?.Scopes ?? []).Any(s => s.Id == encounter.ScopeId && s.End is null && s.Pins.Contains(approvedPin)))
            return Result<HartowanieBinding>.Fail("manifestation_revision_pinned");
        var sheet = state.Characters.SingleOrDefault(c => c.Id == actor)?.Sheet;
        if (sheet is null || !encounter.Participants.Any(p => p.Profile.CharacterId == actor))
            return Result<HartowanieBinding>.Fail("hartowanie_actor_unavailable");
        if (!HasConventionalAccess(state, sheet, actor, approvedPin))
            return Result<HartowanieBinding>.Fail("hartowanie_racial_access_required");
        if (definition.EnergyPolicyIds is not { Length: 1 } activationIds
            || definition.MaintenancePolicyIds is not { Length: 1 } maintenanceIds)
            return Result<HartowanieBinding>.Fail("hartowanie_definition_unavailable");
        var activation = FindPolicy(sheet, activationIds[0]);
        var maintenance = FindPolicy(sheet, maintenanceIds[0]);
        if (activation is not { ReferenceCost: ActivationCost, Maintenance: false, SurchargeApplies: true }
            || maintenance is not { ReferenceCost: MaintenanceCost, Maintenance: true }
            || !ValidPolicy(activation, approvedPin) || !ValidPolicy(maintenance, approvedPin))
            return Result<HartowanieBinding>.Fail("hartowanie_policy_unavailable");
        var rank = CombatMath.Mastery(sheet, definition.Access.MasteryId);
        var prepared = HartowanieFixtureRules.Prepare(rank);
        if (!prepared.IsSuccess) return Result<HartowanieBinding>.Fail(prepared.Error!);
        var profile = prepared.Value!;
        return Result<HartowanieBinding>.Success(new(approvedPin, activation,
            maintenance with { ReferenceCost = profile.MaintenanceReference }, rank,
            profile.Protection with { Id = approvedPin.Id, Source = definition.Source }));
    }

    private static EnergyPolicy? FindPolicy(SheetState sheet, string id)
    {
        var found = (sheet.Resources?.Policies ?? []).Where(p => p.Id == id).ToArray();
        return found.Length == 1 ? found[0] : null;
    }

    private static bool ValidPolicy(EnergyPolicy policy, DefinitionPin pin) => EnergyRules.ValidatePolicy(policy).IsSuccess
        && policy is { Category: EnergyCategory.Conventional, Origin: EnergyOrigin.Own, ControlOverride: null, IgnoreLimit: false, VitalPayment: false, EcoEligible: false }
        && EnergyRules.Manifestation(policy) == pin.Id;

    private static bool HasConventionalAccess(CampaignState state, SheetState sheet, Guid actor, DefinitionPin pin)
    {
        var access = RacialAccessRules.Inspect(sheet);
        return access.DivineEnergy == RacialEligibility.Eligible && access.Form != RacialForm.ResurgenceDivine
            && !CapabilitySealRules.Blocked(state, actor, pin.Id);
    }

    private static Encounter? FindEncounter(CampaignState state, string encounterId) =>
        (state.Encounters ?? []).SingleOrDefault(e => e.Id == encounterId);

    private static CampaignState WithSheet(CampaignState state, Guid actor, SheetState sheet) => state with
    {
        Characters = state.Characters.Select(c => c.Id == actor ? c with { Sheet = sheet } : c).ToList()
    };

    public static Result<HartowanieStep> Activate(CampaignState state, long expectedRevision, string encounterId,
        Guid actor, DefinitionPin approvedPin, HartowanieActive? existing)
    {
        if (existing is not null) return Result<HartowanieStep>.Fail("hartowanie_already_active");
        var encounter = FindEncounter(state, encounterId);
        if (encounter is null || encounter.Round is < 1 or >= int.MaxValue - 1)
            return Result<HartowanieStep>.Fail("encounter_unavailable");
        var bound = Bind(state, encounter, actor, approvedPin);
        if (!bound.IsSuccess) return Result<HartowanieStep>.Fail(bound.Error!);
        var sheet = CombatValidation.Sheet(state, actor);
        if (sheet.Resources?.Health is not { Life: LifeState.Alive })
            return Result<HartowanieStep>.Fail("combat_action_impossible");
        var valid = EnergyRules.Validate(sheet);
        if (!valid.IsSuccess) return Result<HartowanieStep>.Fail(valid.Error!);
        var action = CombatActionRules.PrepareTurnAction(state, expectedRevision, encounterId, actor, CombatCost.Bonus);
        if (!action.IsSuccess) return Result<HartowanieStep>.Fail(action.Error!);
        var binding = bound.Value!;
        var paid = EnergyRules.Pay(action.Value!, CombatValidation.Sheet(action.Value!, actor), [RacialCapabilityRules.ContextPolicy(sheet, encounter.Participants.Single(p => p.Profile.CharacterId == actor), binding.Activation)], false, state.Timeline?.Seconds ?? 0);
        if (!paid.IsSuccess) return Result<HartowanieStep>.Fail(paid.Error!);
        var payment = paid.Value!;
        return Result<HartowanieStep>.Success(new(WithSheet(action.Value!, actor, payment.Sheet),
            new(state.Id, encounterId, actor, binding, encounter.Round + 1), payment.OwnCost));
    }

    // Não cria relógio: o adaptador chamará uma vez por fronteira GLOBAL concluída,
    // após resolver a decisão temporal existente. Turnos extras não satisfazem o contrato.
    public static Result<HartowanieStep> AtGlobalBoundary(CampaignState state, HartowanieActive active)
    {
        var encounter = FindEncounter(state, active.EncounterId);
        if (state.Id != active.CampaignId || encounter is not { Started: true, Ended: false, RoundDue: true, Turn: null, Pending: null, RoundTargetTime: not null }
            || state.Table?.Paused == true || state.Timeline is not { Decision: null, ActiveRestId: null } timeline
            || timeline.Seconds < encounter.RoundTargetTime.Value || state.Arena?.Instance?.Trajectory is not null)
            return Result<HartowanieStep>.Fail("hartowanie_boundary_unavailable");
        var checkedAccess = Revalidate(state, active);
        if (!checkedAccess.IsSuccess || checkedAccess.Value!.Active is null) return checkedAccess;
        if (encounter.Round < active.NextDueRound) return checkedAccess;
        if (encounter.Round != active.NextDueRound || encounter.Round == int.MaxValue)
            return Result<HartowanieStep>.Fail("hartowanie_boundary_requires_arbitration");
        var sheet = CombatValidation.Sheet(state, active.ActorId);
        // Trwanie/fronteiras com outras consequências ainda dependem de arbitragem.
        if (sheet.Resources?.Health is not { Life: LifeState.Alive })
            return Result<HartowanieStep>.Fail("hartowanie_boundary_requires_arbitration");
        var valid = EnergyRules.Validate(sheet);
        if (!valid.IsSuccess) return Result<HartowanieStep>.Fail(valid.Error!);
        var paid = EnergyRules.Pay(state, sheet, [RacialCapabilityRules.ContextPolicy(sheet, encounter.Participants.Single(p => p.Profile.CharacterId == active.ActorId), active.Binding.Maintenance)], false, timeline.Seconds);
        if (!paid.IsSuccess)
            return paid.Error is "insufficient_energy" or "energy_limit_exceeded"
                ? Result<HartowanieStep>.Success(new(state, null, EndReason: paid.Error))
                : Result<HartowanieStep>.Fail(paid.Error!);
        var payment = paid.Value!;
        return Result<HartowanieStep>.Success(new(WithSheet(state, active.ActorId, payment.Sheet),
            active with { NextDueRound = encounter.Round + 1 }, payment.OwnCost));
    }

    public static Result<HartowanieStep> Revalidate(CampaignState state, HartowanieActive active)
    {
        if (state.Id != active.CampaignId) return Result<HartowanieStep>.Fail("hartowanie_actor_unavailable");
        var encounter = FindEncounter(state, active.EncounterId);
        var sheet = state.Characters.SingleOrDefault(c => c.Id == active.ActorId)?.Sheet;
        if (encounter is null || sheet is null || !encounter.Participants.Any(p => p.Profile.CharacterId == active.ActorId))
            return Result<HartowanieStep>.Fail("hartowanie_actor_unavailable");
        var access = RacialAccessRules.Inspect(sheet);
        if (CapabilitySealRules.Blocked(state, active.ActorId, active.Binding.Definition.Id))
            return Result<HartowanieStep>.Success(new(state, null, EndReason: "hartowanie_access_lost"));
        if (access.DivineEnergy == RacialEligibility.Unknown || access.Form == RacialForm.ResurgenceDivine
            || access.Form == RacialForm.Human && sheet.RacialIdentity?.Stage == HybridStage.Acceptance)
            return Result<HartowanieStep>.Fail("hartowanie_access_requires_arbitration");
        if (access.DivineEnergy == RacialEligibility.Ineligible)
            return Result<HartowanieStep>.Success(new(state, null, EndReason: "hartowanie_access_lost"));
        if (sheet.Resources?.Health?.Life == LifeState.Dead)
            return Result<HartowanieStep>.Success(new(state, null, EndReason: "hartowanie_actor_dead"));
        if (encounter.Ended || encounter.Round > active.NextDueRound)
            return Result<HartowanieStep>.Fail("hartowanie_boundary_requires_arbitration");
        var definition = (state.Assets?.Catalog?.Manifestations ?? []).SingleOrDefault(d =>
            d.Id == active.Binding.Definition.Id && d.Version == active.Binding.Definition.Version);
        if (definition is { Verified: true } && (!definition.Access.Known || !definition.Access.Eligible))
            return Result<HartowanieStep>.Success(new(state, null, EndReason: "hartowanie_access_lost"));
        // Não congelar números alterados nem escolher silenciosamente outra política/revisão.
        var bound = Bind(state, encounter, active.ActorId, active.Binding.Definition);
        if (!bound.IsSuccess || bound.Value != active.Binding)
            return Result<HartowanieStep>.Fail("hartowanie_binding_requires_arbitration");
        return Result<HartowanieStep>.Success(new(state, active));
    }

    // Consumidor futuro usa somente esta projeção revalidada, nunca a mitigação armazenada isoladamente.
    public static Result<MitigationPolicy[]> Protection(CampaignState state, HartowanieActive? active)
    {
        if (active is null) return Result<MitigationPolicy[]>.Success([]);
        var valid = Revalidate(state, active);
        if (!valid.IsSuccess) return Result<MitigationPolicy[]>.Fail(valid.Error!);
        if (valid.Value!.Active is not { } current) return Result<MitigationPolicy[]>.Success([]);
        var sheet = CombatValidation.Sheet(state, current.ActorId); var protection = current.Binding.Protection;
        if (RacialCapabilityRules.Doskonalosc(sheet))
        {
            protection = protection with { Reduction = Math.Min(1, protection.Reduction + .10m) };
        }
        // O limiar estrito de 5% permanece o da revisão original, sem amplificação.
        return Result<MitigationPolicy[]>.Success([protection]);
    }

    public static Result<HartowanieStep> End(CampaignState state, HartowanieActive active, Guid actor)
    {
        if (state.Id != active.CampaignId || actor != active.ActorId)
            return Result<HartowanieStep>.Fail("hartowanie_actor_unavailable");
        return Result<HartowanieStep>.Success(new(state, null, EndReason: "hartowanie_voluntary_end"));
    }
}
