using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Dualidade.Domain;

namespace Dualidade.Rules;

public readonly record struct VitalPaymentProvenance(Guid CampaignId, Guid ActorId, Guid CommandId)
{
    public string ParcelId(int ordinal)
    {
        if (CampaignId == Guid.Empty || ActorId == Guid.Empty || CommandId == Guid.Empty)
            throw new InvalidOperationException("invalid_vital_payment_identity");
        if (ordinal < 0) throw new ArgumentOutOfRangeException(nameof(ordinal));
        var material = $"dualidade:vital-payment:v1|{CampaignId:N}|{ActorId:N}|{CommandId:N}";
        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(material))).ToLowerInvariant();
        return $"vital-{digest}-{ordinal.ToString(CultureInfo.InvariantCulture)}";
    }
}

public static class EnergyRules
{
    // Legacy percentages remain evidence. Only exact historical categories can be interpreted.
    public static int? LegacyControl(decimal value) => value switch { .5m => 1, .8m => 2, .95m => 3, 1 => 4, _ => null };
    public static int? ControlLevel(SheetState sheet) => sheet.Resources?.ControlLevel
        ?? (sheet.Resources?.ControlOverride is { } legacy ? LegacyControl(legacy) : sheet.Secrets.Access?.FirstEcho == true ? 2 : 1);
    public static decimal ControlMultiplier(int? level) => level switch { 1 => .5m, 2 => .8m, 3 => .95m, 4 => 1, _ => 0 };
    public static SheetState FirstEchoControl(SheetState sheet)
    {
        var level = ControlLevel(sheet);
        return sheet with { Resources = sheet.Resources! with { ControlLevel = level is > 0 ? Math.Min(4, level.Value + 1) : level } };
    }
    public const decimal RecoveryDenominator = 3_600_000m;
    // A policy ID is the stable context of legacy/manual policies; explicit links join activation/upkeep.
    // Neither policy version nor instance/UI identity participates in this key.
    public static string Manifestation(EnergyPolicy policy) => policy.ManifestationId ?? policy.Id;
    public static bool NeedsOverloadResolution(ResourceState state) => state.Overload != 0 || state.PaidThisRound;
    // A dispensa preparada aparece já na prévia: quem pergunta o custo vê o valor que será cobrado.
    public static int OverloadFor(ResourceState state, EnergyPolicy policy) =>
        EnergyTalents.Waives(state.Prepared, policy) ? 0 : Accumulated(state, policy);
    public static int Accumulated(ResourceState state, EnergyPolicy policy) =>
        (state.ManifestationOverloads ?? []).FirstOrDefault(c => c.ManifestationId == Manifestation(policy))?.Accumulations ?? 0;
    public static bool IdentityMatches(ResourceState state, EnergyPolicy policy) =>
        !(state.PolicyBindings ?? []).Any(b => b.PolicyId == policy.Id && b.ManifestationId != Manifestation(policy));
    public static EnergyPolicyBinding[] BindPolicies(ResourceState state, EnergyPolicy[] policies) =>
        [.. (state.PolicyBindings ?? []).Concat(policies.Select(p => new EnergyPolicyBinding(p.Id, Manifestation(p)))).Distinct()];
    public static decimal? KnownCost(SheetState sheet, EnergyPolicy policy) => KnownCost(null, sheet, policy);

    public static decimal? KnownCost(CampaignState? campaign, SheetState sheet, EnergyPolicy policy)
    {
        if (sheet.Resources is not { } resources || !IdentityMatches(resources, policy) || NeedsOverloadResolution(resources) && policy.Origin == EnergyOrigin.Own && policy.SurchargeApplies && policy.ReferenceCost > 0) return null;
        var derived = Derive(campaign, sheet); if (!derived.IsSuccess) return null;
        try { return Cost(policy, derived.Value!, OverloadFor(resources, policy)); }
        catch (OverflowException) { return null; }
        catch (InvalidOperationException) { return null; }
    }
    public static ResourceState NextRound(ResourceState state) => state with
    {
        ManifestationOverloads = (state.ManifestationOverloads ?? []).Select(c => c with
        { Accumulations = c.UsedThisRound ? c.Accumulations : Math.Max(0, c.Accumulations - 1), UsedThisRound = false }).ToArray(),
        ActedThisRound = false,
        PassiveWindowRound = null
    };
    public static Result<EnergyDerived> Derive(SheetState sheet) => DeriveCore(sheet, default);

    // Campaign callers resolve authority from the current snapshot, never from a persisted limit adjustment.
    public static Result<EnergyDerived> Derive(CampaignState? campaign, SheetState sheet) =>
        campaign is null ? Derive(sheet) : ReviewedEnergyFlow.Derive(campaign, sheet);

    // The experimental adapter supplies only a server-resolved fraction, never a persisted adjustment.
    internal static Result<EnergyDerived> DeriveWithReviewedFlow(SheetState sheet, EnergyAdjustment adjustment) => DeriveCore(sheet, adjustment);

    private static Result<EnergyDerived> DeriveCore(SheetState sheet, EnergyAdjustment adjustment)
    {
        if (sheet.Secrets.EnergyStock is not { } stock || stock < 0) return Result<EnergyDerived>.Fail("energy_stock_not_recorded");
        var attributes = SheetRules.Derive(sheet); if (!attributes.IsSuccess) return Result<EnergyDerived>.Fail(attributes.Error!);
        try
        {
            decimal Base(AttributeKind kind) => attributes.Value!.Single(a => a.Kind == kind).Base;
            decimal Mod(AttributeKind kind) => Numbers.AttributeModifier(new(attributes.Value!.Single(a => a.Kind == kind).Available ? Base(kind) : null));
            var will = Mod(AttributeKind.Will);
            var con = Mod(AttributeKind.Constitution);
            var manipulation = sheet.Skills.Single(s => s.Id == "manipulation");
            var rate = Numbers.Clamp(.10m + .07m * (sheet.Level - 1) + .01m * checked(manipulation.Points + manipulation.ExternalBonus) + .005m * will, .05m, .95m);
            var protectedAmount = Numbers.Ceil(.05m * stock);
            var reserve = Math.Max(0, Math.Min(stock - protectedAmount, Numbers.Floor(stock * rate)));
            var limit = Numbers.Floor(reserve * Numbers.Clamp(.10m + .005m * Math.Max(con, will) + (sheet.Resources?.LimitAdjustment ?? 0), .01m, 1));
            var passive = Math.Min(protectedAmount, Numbers.Floor(.15m * (Base(AttributeKind.Strength) + Base(AttributeKind.Speed) + Base(AttributeKind.Constitution) + Base(AttributeKind.Precision))));
            var level = ControlLevel(sheet); var dosk = RacialCapabilityRules.Doskonalosc(sheet);
            var control = ControlMultiplier(dosk && level is > 0 ? Math.Min(4, level.Value + 1) : level);
            // The conventional original is already floored. Talent increments share that original;
            // Doskonalosc amplifies the combined limit without changing stock, reserve or control rules.
            if (dosk || adjustment.Flow != 0) limit = checked(Numbers.Floor(limit * (1 + adjustment.Flow) * (dosk ? 1.5m : 1)));
            if (sheet.Resources?.Prepared?.Effect == TalentEffectKind.DoubleLimit && !adjustment.PreparationLost) limit = checked(limit * 2);
            return Result<EnergyDerived>.Success(new(stock, protectedAmount, reserve, limit, control, passive, dosk ? 1 + (adjustment.Perfection ?? .25m) : 1, adjustment.Savings));
        }
        catch (OverflowException) { return Result<EnergyDerived>.Fail("numeric_overflow"); }
    }
    public static Result<bool> ValidatePolicy(EnergyPolicy policy)
    {
        if (string.IsNullOrWhiteSpace(policy.Id) || policy.Id.Length > 100 || string.IsNullOrWhiteSpace(policy.Name) || policy.Name.Length > 100
            || string.IsNullOrWhiteSpace(policy.Version) || string.IsNullOrWhiteSpace(policy.Source) || policy.Source.Length > 1000 || policy.ReferenceCost < 0
            || !Enum.IsDefined(policy.Category) || !Enum.IsDefined(policy.Origin) || policy.ControlOverride is <= 0 or > 1
            || policy.Category == EnergyCategory.Vox && (policy.IgnoreLimit || policy.VitalPayment || policy.EcoEligible)
            || policy.VitalPayment && policy.Category != EnergyCategory.Strahl
            || policy.Category == EnergyCategory.Strahl && (!policy.IgnoreLimit || policy.EcoEligible || policy.Maintenance || policy.Origin != EnergyOrigin.Own)
            || policy.Origin == EnergyOrigin.Ambient && (policy.VitalPayment || policy.EcoEligible)
            || policy.ManifestationId is not null && (string.IsNullOrWhiteSpace(policy.ManifestationId) || policy.ManifestationId.Length > 100)) return Result<bool>.Fail("invalid_energy_policy");
        return Result<bool>.Success(true);
    }
    public static decimal Cost(EnergyPolicy policy, EnergyDerived derived, int overload)
    {
        if (policy.ReferenceCost == 0) return 0;
        var control = policy.Origin == EnergyOrigin.Ambient ? 1 : policy.ControlOverride is { } legacy ? ControlMultiplier(LegacyControl(legacy)) : derived.Control;
        if (control <= 0) throw new InvalidOperationException("control_resolution_required");
        return checked(Numbers.Ceil(policy.ReferenceCost * EnergyTalents.CostShare(derived.Savings, policy) * (policy.Category == EnergyCategory.Vox ? 1 : derived.CapabilityCostMultiplier) * (1 + (policy.Origin == EnergyOrigin.Own && policy.SurchargeApplies ? EnergyTalents.SurchargeStep(derived.Savings, policy) * overload : 0)) / control));
    }
    public static Result<EnergyUseOutcome> Pay(SheetState original, EnergyPolicy[] policies, bool simultaneous, decimal time) =>
        PayCore(original, policies, simultaneous, time, false);
    public static Result<EnergyUseOutcome> Pay(CampaignState? campaign, SheetState original, EnergyPolicy[] policies, bool simultaneous, decimal time) =>
        campaign is null ? Pay(original, policies, simultaneous, time) : ReviewedEnergyFlow.Pay(campaign, original, policies, simultaneous, time);

    internal static Result<EnergyUseOutcome> Pay(CampaignState campaign, SheetState original, EnergyPolicy[] policies, bool simultaneous, decimal time, VitalPaymentProvenance provenance)
    {
        if (provenance.CampaignId == Guid.Empty || provenance.CampaignId != campaign.Id || provenance.ActorId == Guid.Empty || provenance.CommandId == Guid.Empty)
            return Result<EnergyUseOutcome>.Fail("invalid_vital_payment_identity");
        return ReviewedEnergyFlow.Pay(campaign, original, policies, simultaneous, time, provenance);
    }

    internal static Result<EnergyUseOutcome> PayWithReviewedFlow(SheetState original, EnergyPolicy[] policies, bool simultaneous, decimal time, EnergyAdjustment adjustment) =>
        PayCore(original, policies, simultaneous, time, false, adjustment: adjustment);
    internal static Result<EnergyUseOutcome> PayWithReviewedFlow(SheetState original, EnergyPolicy[] policies, bool simultaneous, decimal time,
        EnergyAdjustment adjustment, VitalPaymentProvenance provenance) =>
        PayCore(original, policies, simultaneous, time, false, adjustment: adjustment, provenance: provenance);
    // Candidato interno: somente executores conjuntos liquidam HP após o disparo. Nunca ResourceEngine.
    internal static Result<EnergyUseOutcome> PrepareJointStrahl(SheetState original, EnergyPolicy policy, decimal time, CampaignState? campaign = null) =>
        policy.Category == EnergyCategory.Strahl
            ? PayCore(original, [policy], false, time, true, adjustment: campaign is null ? default : ReviewedEnergyFlow.Adjust(campaign, original))
            : Result<EnergyUseOutcome>.Fail("invalid_energy_policy");
    internal static Result<EnergyUseOutcome> PayRegeneration(SheetState sheet, EnergyPolicy policy, decimal time, bool vital, CampaignState? campaign = null) =>
        PayCore(sheet, [policy], false, time, false, vital, campaign is null ? default : ReviewedEnergyFlow.Adjust(campaign, sheet));
    private static Result<EnergyUseOutcome> PayCore(SheetState original, EnergyPolicy[] policies, bool simultaneous, decimal time, bool deferVital,
        bool regenerationVital = false, EnergyAdjustment adjustment = default, VitalPaymentProvenance? provenance = null)
    {
        if (original.Resources is null || original.CurrentEnergy is null || policies.Length == 0 || policies.Length > 100) return Result<EnergyUseOutcome>.Fail("resources_not_initialized");
        if (policies.Any(p => p is null || !ValidatePolicy(p).IsSuccess)) return Result<EnergyUseOutcome>.Fail("invalid_energy_policy");
        if (original.Resources.Health?.Frozen == true && policies.Any(p => p.Category == EnergyCategory.Strahl))
            return Result<EnergyUseOutcome>.Fail("strahl_blocked_while_frozen");
        if (policies.Any(p => !IdentityMatches(original.Resources, p)) || policies.GroupBy(p => p.Id).Any(g => g.Select(Manifestation).Distinct().Count() > 1)) return Result<EnergyUseOutcome>.Fail("manifestation_identity_immutable");
        if (NeedsOverloadResolution(original.Resources) && policies.Any(p => p.Origin == EnergyOrigin.Own && p.SurchargeApplies && p.ReferenceCost > 0))
            return Result<EnergyUseOutcome>.Fail("manifestation_overload_resolution_required");
        try
        {
            if (adjustment.PreparationLost) original = original with { Resources = original.Resources with { Prepared = null } };
            var sheet = original with { Resources = original.Resources with { PolicyBindings = BindPolicies(original.Resources, policies) } };
            decimal own = 0, ambient = 0, vital = 0;
            var vitalParcelOrdinal = 0;
            var derived = DeriveCore(sheet with { Resources = sheet.Resources with { Prepared = null } }, adjustment); if (!derived.IsSuccess) return Result<EnergyUseOutcome>.Fail(derived.Error!);
            var (limit, covered) = EnergyTalents.Prepared(sheet.Resources, policies, simultaneous, derived.Value!);
            int Surcharge(ResourceState resources, EnergyPolicy policy) => covered == Manifestation(policy) && EnergyTalents.Waives(original.Resources.Prepared, policy) ? 0 : Accumulated(resources, policy);
            if (simultaneous)
            {
                var limitDemand = policies.Where(p => p.Origin == EnergyOrigin.Own && !p.IgnoreLimit).Sum(p => Cost(p, derived.Value!, Surcharge(sheet.Resources!, p)));
                if (limitDemand > limit) return Result<EnergyUseOutcome>.Fail("energy_limit_exceeded");
            }
            foreach (var policy in policies)
            {
                if (!policy.Maintenance && !(regenerationVital && sheet.Resources!.Health!.Life == LifeState.Dying) && sheet.Resources!.Health!.Life is LifeState.Dead or LifeState.Dying or LifeState.Unrecorded) return Result<EnergyUseOutcome>.Fail("health_state_blocks_use");
                var valid = ValidatePolicy(policy); if (!valid.IsSuccess) return Result<EnergyUseOutcome>.Fail(valid.Error!);
                var cost = Cost(policy, derived.Value!, Surcharge(simultaneous ? original.Resources : sheet.Resources!, policy));
                if (policy.Origin == EnergyOrigin.Ambient)
                {
                    if ((sheet.Resources!.AmbientIsolation ?? []).Any(boundary => policy.AmbientPosition is not { } at || RacialCapabilityRules.InsideBoundary(boundary.Position, boundary.Body, at) != boundary.Inside))
                        return Result<EnergyUseOutcome>.Fail("ambient_isolation_requires_resolution");
                    if (!policy.AmbientApproved) return Result<EnergyUseOutcome>.Fail("ambient_payment_requires_approval");
                    ambient += cost; sheet = sheet with { Resources = sheet.Resources! with { ActedThisRound = sheet.Resources!.ActedThisRound || !policy.Maintenance, PassiveWindowRound = policy.Maintenance ? sheet.Resources.PassiveWindowRound : null } }; continue;
                }
                if (!policy.IgnoreLimit && cost > limit) return Result<EnergyUseOutcome>.Fail("energy_limit_exceeded");
                var deficit = Math.Max(0, cost - sheet.CurrentEnergy!.Value);
                if (deficit > 0 && (!policy.VitalPayment || !sheet.Resources!.VitalPaymentEligible || policy.ReferenceCost <= 0)) return Result<EnergyUseOutcome>.Fail("insufficient_energy");
                var debit = Math.Min(cost, sheet.CurrentEnergy!.Value);
                var hpCost = deficit > 0 ? Numbers.Ceil(deficit / policy.ReferenceCost * SheetRules.HpMaximum(sheet)) : 0;
                if (hpCost > 0 && (sheet.CurrentHp is null || sheet.Resources!.Health?.Life is not LifeState.Alive)) return Result<EnergyUseOutcome>.Fail("vital_payment_unavailable");
                if (!deferVital && hpCost > 0 && hpCost == sheet.CurrentHp) return Result<EnergyUseOutcome>.Fail("vital_payment_boundary_pending");
                // Standalone payment cannot guarantee the required shot-before-death resolution.
                if (!deferVital && hpCost > sheet.CurrentHp) return Result<EnergyUseOutcome>.Fail("lethal_strahl_requires_joint_resolution");
                sheet = sheet with
                {
                    CurrentEnergy = sheet.CurrentEnergy - debit,
                    Resources = sheet.Resources! with
                    {
                        ManifestationOverloads = cost > 0 && !policy.Maintenance && policy.SurchargeApplies
                            ? UpdateOverload(sheet.Resources!, policy) : sheet.Resources!.ManifestationOverloads,
                        ActedThisRound = sheet.Resources.ActedThisRound || !policy.Maintenance,
                        PassiveWindowRound = policy.Maintenance ? sheet.Resources.PassiveWindowRound : null
                    }
                };
                if (cost > 0 && !policy.Maintenance && policy.SurchargeApplies && derived.Value!.Savings is { Relief: > 0 } savings) sheet = EnergyTalents.Alternate(sheet, Manifestation(policy), savings.Relief, time);
                if (hpCost > 0 && !deferVital)
                {
                    var parcelId = provenance is { } identity
                        ? identity.ParcelId(vitalParcelOrdinal)
                        : $"vital-{time}-{Manifestation(policy)}-{vital}";
                    var health = HealthRules.Damage(sheet, new(HealthAction.Damage, hpCost, HealthParcelKind.VitalCost, "Pagamento vital autorizado", HealingRestriction.None), parcelId, time);
                    if (!health.IsSuccess) return Result<EnergyUseOutcome>.Fail(health.Error!);
                    sheet = health.Value!;
                    vitalParcelOrdinal = checked(vitalParcelOrdinal + 1);
                }
                own += debit; vital += hpCost;
            }
            if (covered is not null) sheet = EnergyTalents.SpendPreparation(sheet);
            return Result<EnergyUseOutcome>.Success(new(sheet, own, ambient, vital));
        }
        catch (OverflowException) { return Result<EnergyUseOutcome>.Fail("numeric_overflow"); }
        catch (InvalidOperationException error) { return Result<EnergyUseOutcome>.Fail(error.Message); }
    }
    internal static ManifestationOverload[] UpdateOverload(ResourceState resources, EnergyPolicy policy)
    {
        var id = Manifestation(policy); var prior = (resources.ManifestationOverloads ?? []).FirstOrDefault(c => c.ManifestationId == id);
        return [.. (resources.ManifestationOverloads ?? []).Where(c => c.ManifestationId != id), new(id, checked((prior?.Accumulations ?? 0) + 1), true)];
    }
    public static Result<SheetState> Reconcile(SheetState before, SheetState after, bool temporaryConstitution)
    {
        if (after.Resources is null) return Result<SheetState>.Success(after);
        var derived = Derive(after); if (!derived.IsSuccess) return Result<SheetState>.Fail(derived.Error!);
        var balance = Math.Min(after.CurrentEnergy ?? 0, derived.Value!.Reserve);
        var sheet = after with
        {
            CurrentEnergy = balance,
            Resources = after.Resources with
            {
                RecoveryRemainder = balance >= derived.Value.Reserve ? 0 : after.Resources.RecoveryRemainder
            }
        };
        var health = HealthRules.ReconcileMaximum(before, sheet, temporaryConstitution);
        return health.IsSuccess ? Result<SheetState>.Success(CorrosionRules.Reconcile(before, health.Value!)) : health;
    }
    public static Result<bool> Validate(SheetState sheet)
    {
        if (sheet.Resources is not { } state) return Result<bool>.Success(true);
        var derived = Derive(sheet); if (!derived.IsSuccess) return Result<bool>.Fail(derived.Error!);
        if (!RacialCapabilityRules.ValidState(state.Arsenal) || !ImpositionRules.Valid(state.Imposition) || !RacialBoundaryRules.Valid(state.RacialEffects) || state.ControlLevel is < 0 or > 4 || state.ControlOverride is < 0 or > 1
            || sheet.CurrentEnergy is null || sheet.CurrentEnergy < 0 || sheet.CurrentEnergy > derived.Value!.Reserve || state.Overload < 0
            || state.RecoveryRemainder < 0 || state.RecoveryRemainder >= RecoveryDenominator || state.Health is null
            || (state.Passive ?? []).Any(a => a is null || a.Attribute is < AttributeKind.Strength or > AttributeKind.Precision || a.Amount < 0)
            || (state.Passive ?? []).Select(a => a.Attribute).Distinct().Count() != (state.Passive ?? []).Length
            || (state.Passive ?? []).Sum(a => a.Amount) > derived.Value.PassivePool
            || (state.Policies ?? []).Any(p => p is null || !ValidatePolicy(p).IsSuccess)
            || (state.Policies ?? []).Select(p => p.Id).Distinct().Count() != (state.Policies ?? []).Length
            || (state.ManifestationOverloads ?? []).Any(c => c is null || string.IsNullOrWhiteSpace(c.ManifestationId) || c.ManifestationId.Length > 100 || c.Accumulations < 0)
            || (state.ManifestationOverloads ?? []).Select(c => c.ManifestationId).Distinct().Count() != (state.ManifestationOverloads ?? []).Length
            || (state.PolicyBindings ?? []).Any(b => b is null || string.IsNullOrWhiteSpace(b.PolicyId) || b.PolicyId.Length > 100 || string.IsNullOrWhiteSpace(b.ManifestationId) || b.ManifestationId.Length > 100)
            || (state.PolicyBindings ?? []).Select(b => b.PolicyId).Distinct().Count() != (state.PolicyBindings ?? []).Length
            || (state.Policies ?? []).Any(p => !IdentityMatches(state, p))
            || (state.Counters ?? []).Any(c => c is null || string.IsNullOrWhiteSpace(c.Id) || c.Value < 0 || c.Maximum < 0 || c.Value > c.Maximum || !Enum.IsDefined(c.Recharge) || !Enum.IsDefined(c.Reset))
            || (state.Counters ?? []).Select(c => c.Id).Distinct().Count() != (state.Counters ?? []).Length) return Result<bool>.Fail("invalid_resource_state");
        return HealthRules.Validate(sheet);
    }
    public static ResourceView Project(SheetState sheet, bool gm, decimal time = 0) => Project(null, sheet, gm, time);

    public static ResourceView Project(CampaignState? campaign, SheetState sheet, bool gm, decimal time = 0)
    {
        var derived = Derive(campaign, sheet).Value!; var state = sheet.Resources!;
        return new(derived.Reserve, derived.Limit, derived.Control, 0, sheet.CurrentEnergy ?? 0,
            state.Passive ?? [], derived.PassivePool, state.PassiveWindowRound == decimal.Floor(time / 10) && !state.ActedThisRound,
            state.Health!.Life, (state.Policies ?? []).Where(p => gm || p.KnownToController).Select(p => new EnergyPolicyView(p.Id, p.Name, p.ReferenceCost, p.Maintenance,
                gm ? Manifestation(p) : null, NeedsOverloadResolution(state) && p.Origin == EnergyOrigin.Own && p.SurchargeApplies && p.ReferenceCost > 0 ? null : p.Origin == EnergyOrigin.Ambient ? 0 : Accumulated(state, p), KnownCost(campaign, sheet, p))).ToArray(),
            (state.Counters ?? []).Where(c => gm || c.KnownToController).ToArray(),
            gm ? new(derived.Stock, derived.Protected, state.Health, state.Policies ?? [], state.ControlOverride, state.LimitAdjustment, state.VitalPaymentEligible,
                state.ManifestationOverloads ?? [], NeedsOverloadResolution(state), state.Overload, state.PaidThisRound, state.RacialEffects, state.Imposition) : null,
            ControlLevel(sheet), ControlLevel(sheet) is null, state.Health.Frozen, state.Prepared?.Effect, campaign is null ? null : EnergyTalents.Available(campaign, sheet));
    }
}
