using Dualidade.Domain;

namespace Dualidade.Rules;

public static class TrwanieCombatRules
{
    public const decimal ActivationCost = 3000, MaintenanceCost = 400;
    // A política de ativação que Bind exige, para quem ainda não tem uma registrada na ficha.
    internal static readonly EnergyPolicy ReferencePolicy = new("trwanie", "Trwanie", "reference", EnergyCategory.Conventional, ActivationCost, Source: "L06", ManifestationId: "trwanie");

    public static EnergyPolicy ContextPolicy(SheetState sheet, Participant p, EnergyPolicy policy) => p.CrimsonRounds > 0
        ? policy with { ControlOverride = Math.Max(EnergyRules.Derive(sheet).Value!.Control, RacialCapabilityRules.Doskonalosc(sheet) ? 1 : .95m) } : policy;
    public static int EffectiveExpiry(SheetState sheet, TrwanieActive active) => checked(active.ExpiryRound + (RacialCapabilityRules.Doskonalosc(sheet) ? 2 : 0));
    public static int Duration(CampaignState state, SheetState sheet, int rank) => Duration(rank) + (int)RacialTalents.Value(state, sheet, TalentEffectKind.SustainedRounds);
    public static int Duration(int rank) => rank is >= 0 and <= 5 ? Math.Min(2 + rank, 5) : throw new ArgumentOutOfRangeException(nameof(rank));
    public static bool ValidDefinition(ManifestationDefinition d) => d.Category == ManifestationCategory.Racial
        && d.Origin == new ManifestationOrigin(EntityKind.Character) && d.Access is { RequiresRelease: false }
        && !string.IsNullOrWhiteSpace(d.Access.MasteryId)
        && d.Activation is { Kind: ActivationKind.Active, ActionCost: "bonus", Trigger: "", Recitation: "" }
        && d.Targeting is
        {
            Trwanie: true, Hartowanie: false, Targets: "self", Resolution: ResolutionKind.Automatic,
            RangeMetres: null, Area: "", Attribute: null, Difficulty: null, Defense: "", LineOfSight: false, LineOfEffect: false,
            StrahlSalvo: null, StrahlVariant: null, VoxHalfDamageOnSave: false, VoxSharedSave: false
        }
        && d.Duration is { Unit: "globalRound", Seconds: null, SurvivesAccessLoss: false, Tick: "end" }
        && d.Duration.Termination is "encounter" or "manual"
        && d.Effects is { Length: 0 } && d.EnergyPolicyIds is { Length: 1 } && d.MaintenancePolicyIds is { Length: 1 }
        && d.EnergyPolicyIds[0] != d.MaintenancePolicyIds[0] && d.MaximumUses is null && d.CooldownSeconds is null && string.IsNullOrEmpty(d.ResourceCosts);

    public static Result<TrwanieBinding> Bind(CampaignState state, Encounter e, Guid actor, DefinitionPin pin)
    {
        var d = (state.Assets?.Catalog?.Manifestations ?? []).SingleOrDefault(d => d.Id == pin.Id && d.Version == pin.Version);
        if (d is not { Verified: true, Access: { Known: true, Eligible: true } } || !AssetCatalogRules.ValidManifestation(d) || !ValidDefinition(d))
            return Result<TrwanieBinding>.Fail("trwanie_definition_unavailable");
        if (!(state.Assets?.Scopes ?? []).Any(s => s.Id == e.ScopeId && s.End is null && s.Pins.Contains(pin)))
            return Result<TrwanieBinding>.Fail("manifestation_revision_pinned");
        var sheet = CombatValidation.Sheet(state, actor); var access = RacialAccessRules.Inspect(sheet);
        if (access.DivineEnergy != RacialEligibility.Eligible || CapabilitySealRules.Blocked(state, actor, pin.Id))
            return Result<TrwanieBinding>.Fail("trwanie_racial_access_required");
        EnergyPolicy? Policy(string id) => (sheet.Resources?.Policies ?? []).SingleOrDefault(p => p.Id == id);
        bool Valid(EnergyPolicy? p) => p is
        {
            Category: EnergyCategory.Conventional, Origin: EnergyOrigin.Own, ControlOverride: null,
            IgnoreLimit: false, VitalPayment: false, EcoEligible: false
        } && EnergyRules.ValidatePolicy(p).IsSuccess && EnergyRules.Manifestation(p) == pin.Id;
        var activation = Policy(d.EnergyPolicyIds![0]); var maintenance = Policy(d.MaintenancePolicyIds![0]);
        if (!Valid(activation) || !Valid(maintenance) || activation is not { ReferenceCost: ActivationCost, Maintenance: false, SurchargeApplies: true }
            || maintenance is not { ReferenceCost: MaintenanceCost, Maintenance: true }) return Result<TrwanieBinding>.Fail("trwanie_policy_unavailable");
        var rank = CombatMath.Mastery(sheet, d.Access.MasteryId!);
        if (rank is < 0 or > 5) return Result<TrwanieBinding>.Fail("trwanie_mastery_unavailable");
        return Result<TrwanieBinding>.Success(new(pin, activation, maintenance, rank, Duration(state, sheet, rank), d.Duration.Termination));
    }

    private static CampaignState Active(CampaignState state, string encounter, Guid actor, TrwanieActive? active) => state with
    { Encounters = state.Encounters!.Select(e => e.Id != encounter ? e : e with { Participants = e.Participants.Select(p => p.Profile.CharacterId != actor ? p : p with { Trwanie = active }).ToArray() }).ToArray() };

    public static Result<CampaignState> Prepare(CampaignState state, Encounter e, CombatChange c, string? activationId = null)
    {
        var reactive = c.Action == CombatAction.ActivateReactiveTrwanie;
        if (c.ActorId is not { } actor || c != new CombatChange(c.Action, Reason: c.Reason, EncounterId: c.EncounterId, ActorId: actor, TrwanieWindowId: c.TrwanieWindowId)
            || c.Action is not (CombatAction.ActivateTrwanie or CombatAction.DeactivateTrwanie or CombatAction.ActivateReactiveTrwanie)
            || !reactive && c.TrwanieWindowId is not null) return Result<CampaignState>.Fail("invalid_combat_command");
        if (!e.Started || e.Ended || e.RuleVersion != CombatEngine.Version || e.Round > int.MaxValue - 6) return Result<CampaignState>.Fail("encounter_unavailable");
        if (state.Table?.Paused == true) return Result<CampaignState>.Fail("session_paused");
        if (e.RoundDue || state.Timeline is { Decision: not null } or { ActiveRestId: not null }
            || !reactive && (e.Pending is not null || state.Arena?.Instance?.Trajectory is not null)) return Result<CampaignState>.Fail("combat_resolution_pending");
        var p = e.Participants.SingleOrDefault(p => p.Profile.CharacterId == actor);
        if (p?.Profile.Trwanie is not { } pin) return Result<CampaignState>.Fail("trwanie_definition_unavailable");
        var sheet = CombatValidation.Sheet(state, actor);
        if (!CombatValidation.Living(sheet)) return Result<CampaignState>.Fail("combat_action_impossible");
        if (c.Action == CombatAction.DeactivateTrwanie)
        {
            if (e.Turn?.CharacterId != actor) return Result<CampaignState>.Fail("not_your_turn");
            if (CombatValidation.Restricted(TrwanieRules.Effective(sheet, p), ActionRestriction.Body)) return Result<CampaignState>.Fail("combat_action_impossible");
            return End(state, e, actor, "trwanie_voluntary_end");
        }
        if (p.Trwanie is not null || sheet.Resources?.Health?.Frozen == true) return Result<CampaignState>.Fail("trwanie_already_active");
        var bound = Bind(state, e, actor, pin); if (!bound.IsSuccess) return Result<CampaignState>.Fail(bound.Error!);
        var binding = bound.Value!;
        CampaignState next;
        if (reactive)
        {
            if (binding.Rank < 4 || e.Pending is not { } pending || pending.ReactorId != actor || pending.Plan.TargetId != actor
                || pending.Plan.Id != c.TrwanieWindowId || pending.Kind is not ("attack" or StrahlSalvoWindowRules.Kind or StrahlVariantWindowRules.Kind)
                || pending.Plan.Counter || pending.Plan.StrahlReaction || pending.Plan.OpportunityPosition is not null
                || pending.VoxReactionUsed || pending.TrwanieReactionUsed || p.ReactionsUsed >= p.ReactionLimit
                || CombatValidation.Restricted(p, ActionRestriction.Reaction | ActionRestriction.Body)) return Result<CampaignState>.Fail("trwanie_reaction_unavailable");
            var reserved = pending.StrahlSalvo is { } salvo ? Enumerable.Range(0, salvo.BeamIndex).Count(i => salvo.Declaration.Targets[i] == actor && salvo.Choices[i] != DefenseChoice.None) : 0;
            if (p.ReactionsUsed + reserved >= p.ReactionLimit) return Result<CampaignState>.Fail("trwanie_reaction_unavailable");
            if (pending.Kind == "attack")
            {
                var incoming = CombatValidation.Attack(state, e, pending.Plan);
                if (!incoming.IsSuccess) return Result<CampaignState>.Fail("trwanie_reaction_unavailable");
            }
            next = state with
            {
                Encounters = state.Encounters!.Select(x => x.Id != e.Id ? x : x with
                { Pending = pending with { TrwanieReactionUsed = true }, Participants = x.Participants.Select(xp => xp.Profile.CharacterId != actor ? xp : xp with { ReactionsUsed = checked(xp.ReactionsUsed + 1) }).ToArray() }).ToArray()
            };
        }
        else
        {
            var spent = CombatActionRules.PrepareTurnAction(state, state.Revision, e.Id, actor, CombatCost.Bonus);
            if (!spent.IsSuccess) return Result<CampaignState>.Fail(spent.Error!); next = spent.Value!;
        }
        var paymentSheet = CombatValidation.Sheet(next, actor);
        var paid = EnergyRules.Pay(next, paymentSheet, [ContextPolicy(paymentSheet, p, binding.Activation)], false, state.Timeline?.Seconds ?? 0);
        if (!paid.IsSuccess) return Result<CampaignState>.Fail(paid.Error!);
        var begun = TrwanieRules.Begin(paid.Value!.Sheet, "Capacidade " + pin.Id + "@" + pin.Version, state.Timeline?.Seconds ?? 0);
        if (!begun.IsSuccess) return Result<CampaignState>.Fail(begun.Error!);
        var frozen = begun.Value!;
        frozen = frozen with { Resources = frozen.Resources! with { Health = frozen.Resources!.Health! with { Trwanie = frozen.Resources.Health.Trwanie! with { MasteryRank = binding.Rank } } } };
        next = TrwanieRules.Store(next, actor, frozen, false);
        return Result<CampaignState>.Success(Active(next, e.Id, actor, new(e.Id, actor, binding, e.Round, state.Timeline?.Seconds ?? 0, e.Round + 1, e.Round + binding.MaximumRounds - 1, activationId ?? "preview:" + state.Revision)));
    }

    internal static bool CanReactivate(CampaignState state, Encounter e, PendingResolution pending)
    {
        if (pending.Plan.Unanswered) return false;
        e = e with { Pending = pending };
        var candidate = state with { Encounters = state.Encounters!.Select(x => x.Id == e.Id ? e : x).ToArray() };
        return Prepare(candidate, e, new(CombatAction.ActivateReactiveTrwanie, ActorId: pending.ReactorId, TrwanieWindowId: pending.Plan.Id)).IsSuccess;
    }

    public static Result<CampaignState> End(CampaignState state, Encounter e, Guid actor, string reason, bool boundary = false)
    {
        if (boundary) state = CyberneticsCombat.BeforeRound(state, e, actor);
        if (e.Participants.Single(p => p.Profile.CharacterId == actor).Trwanie is not { } active) return Result<CampaignState>.Fail("trwanie_not_active");
        var id = "trwanie:" + active.ActivationId;
        var ended = TrwanieRules.End(CombatValidation.Sheet(state, actor), id, state.Timeline?.Seconds ?? 0);
        if (!ended.IsSuccess) return Result<CampaignState>.Fail(ended.Error!);
        var valid = EnergyRules.Validate(ended.Value!); if (!valid.IsSuccess) return Result<CampaignState>.Fail(valid.Error!);
        return Result<CampaignState>.Success(Active(TrwanieRules.Store(state, actor, ended.Value!, true), e.Id, actor, null));
    }

    // O fim do encontro sempre liquida Trwanie, inclusive definições antigas
    // com término manual. Frozen legado sem registro de Trwanie não é inferido.
    internal static Result<CampaignState> EndEncounter(CampaignState state, Encounter e)
    {
        if (state.Timeline?.Decision is not null && e.Participants.Any(p => p.Trwanie is not null
            || CombatValidation.Sheet(state, p.Profile.CharacterId).Resources?.Health is { Frozen: true, Trwanie: not null }))
            return Result<CampaignState>.Fail("trwanie_boundary_requires_arbitration");
        state = AttributeBonusRules.BeforeEncounterEnd(state, e);
        foreach (var p in e.Participants)
        {
            var actor = p.Profile.CharacterId;
            var sheet = CombatValidation.Sheet(state, actor);
            if (p.Trwanie is not null)
            {
                var ended = End(state, e, actor, "trwanie_encounter_end");
                if (!ended.IsSuccess) return ended;
                state = ended.Value!;
            }
            else if (sheet.Resources?.Health is { Frozen: true, Trwanie: not null })
            {
                var ended = TrwanieRules.End(sheet, "trwanie:encounter:" + e.Id + ":" + actor.ToString("N"), state.Timeline?.Seconds ?? 0);
                if (!ended.IsSuccess) return Result<CampaignState>.Fail(ended.Error!);
                var valid = EnergyRules.Validate(ended.Value!);
                if (!valid.IsSuccess) return Result<CampaignState>.Fail(valid.Error!);
                state = TrwanieRules.Store(state, actor, ended.Value!, true);
            }
        }
        return Result<CampaignState>.Success(state);
    }

    internal static void GuardBoundary(CombatSession s, decimal target)
    {
        foreach (var p in s.Encounter.Participants)
            if (p.Trwanie is { } a && (s.Encounter.Round >= a.NextDueRound || s.Encounter.Round >= EffectiveExpiry(s.Sheet(a.ActorId), a))
                && (s.State.Timeline?.Effects ?? []).Any(x => x.CharacterId == p.Profile.CharacterId
                    && (x.ExpiresAt == target || x.NextMaintenanceAt == target))) throw new InvalidOperationException("trwanie_boundary_requires_arbitration");
    }

    internal static void AtBoundary(CombatSession s)
    {
        var snapshot = s.State with { Encounters = s.State.Encounters!.Select(e => e.Id == s.Encounter.Id ? s.Encounter : e).ToArray() };
        var verified = Reconcile(snapshot);
        if (!verified.IsSuccess) throw new InvalidOperationException(verified.Error);
        s.State = verified.Value!; s.Encounter = CombatEngine.Find(s.State, s.Encounter.Id)!;
        foreach (var p in s.Encounter.Participants.ToArray())
        {
            if (p.Trwanie is not { } a) continue;
            if (p.Profile.Trwanie != a.Binding.Definition || s.Encounter.Round > EffectiveExpiry(s.Sheet(a.ActorId), a)) throw new InvalidOperationException("trwanie_binding_requires_arbitration");
            var state = s.State with { Encounters = s.State.Encounters!.Select(e => e.Id == s.Encounter.Id ? s.Encounter : e).ToArray() };
            string? end = null;
            if (s.Encounter.Round >= EffectiveExpiry(s.Sheet(a.ActorId), a)) end = "trwanie_duration_end";
            else if (s.Encounter.Round >= a.NextDueRound)
            {
                if (s.Encounter.Round != a.NextDueRound) throw new InvalidOperationException("trwanie_boundary_requires_arbitration");
                var paid = EnergyRules.Pay(state, s.Sheet(a.ActorId), [ContextPolicy(s.Sheet(a.ActorId), p, a.Binding.Maintenance)], false, s.Time);
                if (!paid.IsSuccess)
                {
                    if (paid.Error is not ("insufficient_energy" or "energy_limit_exceeded")) throw new InvalidOperationException(paid.Error);
                    end = "trwanie_maintenance_failed";
                }
                else
                {
                    state = Active(TrwanieRules.Store(state, a.ActorId, paid.Value!.Sheet, false), s.Encounter.Id, a.ActorId, a with { NextDueRound = a.NextDueRound + 1 });
                    // Store(false) descarta cura pendente, mas preserva fila e anatomia.
                }
            }
            if (end is not null)
            {
                var result = End(state, s.Encounter, a.ActorId, end, boundary: true); if (!result.IsSuccess) throw new InvalidOperationException(result.Error); state = result.Value!;
            }
            s.State = state; s.Encounter = CombatEngine.Find(state, s.Encounter.Id)!;
            if (end is not null) s.Event("trwanie_ended", a.ActorId, message: end);
            else if (s.Encounter.Round >= a.NextDueRound) s.Event("trwanie_upkeep", a.ActorId);
        }
    }

    public static Result<CampaignState> Reconcile(CampaignState state)
    {
        foreach (var e in state.Encounters ?? [])
            foreach (var p in e.Participants)
            {
                if (p.Trwanie is not { } a) continue;
                if (p.Profile.Trwanie != a.Binding.Definition) return Result<CampaignState>.Fail("trwanie_binding_requires_arbitration");
                var sheet = CombatValidation.Sheet(state, a.ActorId); var access = RacialAccessRules.Inspect(sheet);
                var d = (state.Assets?.Catalog?.Manifestations ?? []).SingleOrDefault(d => d.Id == a.Binding.Definition.Id && d.Version == a.Binding.Definition.Version);
                var lost = access.DivineEnergy == RacialEligibility.Ineligible || CapabilitySealRules.Blocked(state, a.ActorId, a.Binding.Definition.Id)
                    || d is { Access: { Known: false } } or { Access: { Eligible: false } };
                if (lost || e.Ended || e.Round > EffectiveExpiry(sheet, a))
                {
                    if (e.Pending is not null || state.Timeline?.Decision is not null) return Result<CampaignState>.Fail("trwanie_boundary_requires_arbitration");
                    var result = End(state, e, a.ActorId, "trwanie_access_or_encounter_end"); if (!result.IsSuccess) return result; state = result.Value!;
                }
                else
                {
                    var binding = Bind(state, e, a.ActorId, a.Binding.Definition);
                    if (!binding.IsSuccess || binding.Value != a.Binding) return Result<CampaignState>.Fail("trwanie_binding_requires_arbitration");
                }
            }
        return Result<CampaignState>.Success(state);
    }
}
