using Dualidade.Domain;

namespace Dualidade.Rules;

public static class RegenerationRules
{
    public const string MasterDescription = "O usuário consegue direcionar precisamente sua regeneração para estruturas anatômicas específicas, reduzindo pela metade o custo adicional de reconstrução anatômica e permitindo a recuperação cerebral especializada.";
    public static decimal Reference(int level) => checked(1000 + 700m * (level - 1));
    public static decimal Fraction(bool pure, int rank, RegenerationMode mode) => rank is >= 0 and <= 5
        ? mode == RegenerationMode.Automatic || !pure ? .05m + .01m * rank : .1m + .02m * rank
        : throw new InvalidOperationException("regeneration_mastery_unavailable");
    public static RecoveryOrigin Origin(HealthParcel p) => p.Kind == HealthParcelKind.Solar || (p.Restrictions & HealingRestriction.NoRegeneration) != 0
        ? RecoveryOrigin.Solar : p.Recovery ?? p.Impact?.Source?.Recovery ?? (p.Impact?.Source?.Nature switch
        { DamageSourceNature.Divine => RecoveryOrigin.Divine, DamageSourceNature.Demonic => RecoveryOrigin.Conventional, _ => RecoveryOrigin.Unknown });
    public static bool Eligible(HealthParcel p) => p.Remaining > 0 && Origin(p) is RecoveryOrigin.Conventional or RecoveryOrigin.Divine
        && (p.Restrictions & (HealingRestriction.NoRegeneration | HealingRestriction.MasterDecision)) == 0;
    public static bool Eligible(InjuryRecord i) => !i.Neurological && i.Regeneration is { Reconstructed: false, Origin: RecoveryOrigin.Conventional or RecoveryOrigin.Divine };
    // A recuperação especializada nunca trata outras lesões neurológicas por inferência.
    public static bool CerebralAvailable(SheetState sheet, int rank, decimal at)
    {
        var status = sheet.Resources?.Imposition;
        if (rank != 5 || status is null || !ImpositionRules.Valid(status) || status.ActiveInstanceId is not null
            || sheet.Resources?.Health is not { Frozen: false, Life: LifeState.Alive } health) return false;
        if (status.InjuryId is { } id)
            return (health.Injuries ?? []).Count(i => i.Id == id) == 1
                && (health.Injuries ?? []).Any(i => i.Id == id && i.Neurological && i.Regeneration is null);
        return status.CooldownUntil > at;
    }
    public static decimal AnatomyCost(ReconstructionKind kind) => kind switch
    {
        ReconstructionKind.Superficial => .02m,
        ReconstructionKind.Fracture => .05m,
        ReconstructionKind.Muscle => .1m,
        ReconstructionKind.HandFoot => .15m,
        ReconstructionKind.Limb => .25m,
        ReconstructionKind.VitalOrgan => .4m,
        _ => throw new InvalidOperationException("regeneration_injury_requires_arbitration")
    };
    public static bool ValidDefinition(ManifestationDefinition d) => d.Category == ManifestationCategory.Racial
        && d.Origin == new ManifestationOrigin(EntityKind.Character) && d.Access is { RequiresRelease: false }
        && !string.IsNullOrWhiteSpace(d.Access.MasteryId)
        && d.Activation is { Kind: ActivationKind.Active, ActionCost: "bonus", Trigger: "", Recitation: "" }
        && d.Targeting == new ManifestationTargeting("self", Resolution: ResolutionKind.Automatic, Regeneration: true)
        && d.Duration == new ManifestationDuration(Unit: "event") && d.Effects is { Length: 0 }
        && (d.EnergyPolicyIds?.Length ?? 0) == 0 && (d.MaintenancePolicyIds?.Length ?? 0) == 0
        && d.MaximumUses is null && d.CooldownSeconds is null && string.IsNullOrEmpty(d.ResourceCosts);
    public static Result<int> Bind(CampaignState state, Encounter e, Guid actor, bool requireAccess = true)
    {
        var p = e.Participants.SingleOrDefault(p => p.Profile.CharacterId == actor);
        if (p?.Profile.Regeneration is not { } pin) return Result<int>.Fail("regeneration_unavailable");
        var d = (state.Assets?.Catalog?.Manifestations ?? []).SingleOrDefault(d => d.Id == pin.Id && d.Version == pin.Version);
        if (d is not { Verified: true, Access: { Known: true, Eligible: true } } || !AssetCatalogRules.ValidManifestation(d) || !ValidDefinition(d)
            || !(state.Assets?.Scopes ?? []).Any(s => s.Id == e.ScopeId && s.End is null && s.Pins.Contains(pin))
            || CapabilitySealRules.Blocked(state, actor, pin.Id)) return Result<int>.Fail("regeneration_unavailable");
        var sheet = CombatValidation.Sheet(state, actor); var access = RacialAccessRules.Inspect(sheet);
        if (requireAccess && (access.DemonicEnergy != RacialEligibility.Eligible || access.Form == RacialForm.ResurgenceDemonic))
            return Result<int>.Fail("regeneration_racial_access_required");
        var rank = CombatMath.Mastery(sheet, d.Access.MasteryId!);
        return rank is >= 0 and <= 5 ? Result<int>.Success(rank) : Result<int>.Fail("regeneration_mastery_unavailable");
    }
    private static EnergyPolicy Policy(string id, decimal reference, RegenerationMode mode, decimal? control) => new(
        id, "Regeneração", "L07-REG-1", EnergyCategory.Conventional, reference, ControlOverride: control,
        SurchargeApplies: mode != RegenerationMode.Automatic, Maintenance: mode == RegenerationMode.Automatic,
        Source: "Decisão autoral L07-REG", ManifestationId: id);
    public static Result<RegenerationQuote> Quote(SheetState sheet, int rank, string manifestation, RegenerationMode mode,
        RegenerationRequest? request, decimal? control = null, decimal? at = null, CampaignState? campaign = null)
    {
        try
        {
            var health = sheet.Resources?.Health;
            if (health is null || sheet.CurrentHp is null || sheet.CurrentEnergy is null) return Result<RegenerationQuote>.Fail("resources_not_initialized");
            if (!Enum.IsDefined(mode) || rank is < 0 or > 5) return Result<RegenerationQuote>.Fail("regeneration_mastery_unavailable");
            if (health.Frozen) return Result<RegenerationQuote>.Fail("regeneration_frozen_requires_arbitration");
            if (health.Life == LifeState.Dead) return Result<RegenerationQuote>.Fail("dead_no_revival");
            if (health.Life == LifeState.Unrecorded || health.RequiresArbitration) return Result<RegenerationQuote>.Fail("ledger_policy_pending");
            if (health.Life == LifeState.Dying && mode != RegenerationMode.Vital || mode == RegenerationMode.Vital && health.Life != LifeState.Dying)
                return Result<RegenerationQuote>.Fail("regeneration_vital_window_required");
            var access = RacialAccessRules.Inspect(sheet);
            var pure = sheet.RacialIdentity?.Origin == RacialOrigin.PureDemon;
            if (access.DemonicEnergy != RacialEligibility.Eligible || access.Form == RacialForm.ResurgenceDemonic || mode == RegenerationMode.Automatic && !pure)
                return Result<RegenerationQuote>.Fail("regeneration_racial_access_required");
            var max = SheetRules.HpMaximum(sheet); var cap = Numbers.Floor(max * (Fraction(pure, rank, mode) + (mode == RegenerationMode.Deliberate ? RacialTalents.Value(campaign, sheet, TalentEffectKind.RegenerationLimit) : 0)));
            if (request is null || request.ParcelIds is null || request.InjuryIds is null || request.Hp < 0 || request.Hp != Numbers.Floor(request.Hp)
                || request.ParcelIds.Length > 1000 || request.InjuryIds.Length > 100 || request.ParcelIds.Distinct().Count() != request.ParcelIds.Length
                || request.InjuryIds.Distinct().Count() != request.InjuryIds.Length) return Result<RegenerationQuote>.Fail("invalid_regeneration_request");
            var cerebral = request.Cerebral == true;
            if (cerebral && (mode != RegenerationMode.Deliberate || at is null || !CerebralAvailable(sheet, rank, at.Value)))
                return Result<RegenerationQuote>.Fail("regeneration_cerebral_unavailable");
            var parcels = (health.Parcels ?? []).ToArray();
            var chosen = mode == RegenerationMode.Automatic ? parcels.Where(Eligible).OrderBy(p => Origin(p) == RecoveryOrigin.Divine ? 3 : 1).ThenBy(p => p.GameTime).ThenBy(p => p.Id, StringComparer.Ordinal).ToArray()
                : request.ParcelIds.Select(id => parcels.SingleOrDefault(p => p.Id == id)).ToArray();
            if (chosen.Any(p => p is null || !Eligible(p))) return Result<RegenerationQuote>.Fail("regeneration_allocation_unavailable");
            var injuries = request.InjuryIds.Select(id => (health.Injuries ?? []).SingleOrDefault(i => i.Id == id)).ToArray();
            if (mode != RegenerationMode.Deliberate && injuries.Length > 0 || injuries.Any(i => i is null || !Eligible(i)))
                return Result<RegenerationQuote>.Fail("regeneration_injury_requires_arbitration");
            var reference = Reference(sheet.Level); var discount = (rank == 5 ? .5m : 1) * (1 - RacialTalents.Value(campaign, sheet, TalentEffectKind.AnatomySaving)); var share = 1 - RacialTalents.Value(campaign, sheet, TalentEffectKind.RegenerationSaving);
            var fixedCost = injuries.Sum(i => AnatomyCost(i!.Regeneration!.Kind) * reference * discount * (i.Regeneration.Origin == RecoveryOrigin.Divine ? 3 : 1))
                + (mode == RegenerationMode.Vital || cerebral ? AnatomyCost(ReconstructionKind.VitalOrgan) * reference * discount : 0);
            var derived = EnergyRules.Derive(campaign, sheet); if (!derived.IsSuccess) return Result<RegenerationQuote>.Fail(derived.Error!);
            var prototype = Policy(manifestation, 1, mode, control);
            if (EnergyRules.NeedsOverloadResolution(sheet.Resources!) && prototype.SurchargeApplies) return Result<RegenerationQuote>.Fail("manifestation_overload_resolution_required");
            decimal Cost(decimal amount) => EnergyRules.Cost(prototype with { ReferenceCost = amount }, derived.Value!, EnergyRules.OverloadFor(sheet.Resources!, prototype));
            var budget = Math.Min(sheet.CurrentEnergy.Value, derived.Value!.Limit);
            if (Cost(fixedCost) > budget) return Result<RegenerationQuote>.Fail("regeneration_fixed_cost_unaffordable");
            var wanted = Math.Min(Math.Min(request.Hp, cap), Math.Min(max - sheet.CurrentHp.Value, chosen.Sum(p => p!.Remaining)));
            RegenerationAllocation[] Allocate(decimal hp)
            {
                var list = new List<RegenerationAllocation>();
                foreach (var p in chosen)
                {
                    var amount = Math.Min(hp, p!.Remaining); if (amount > 0) list.Add(new(p.Id, amount, 1.5m * share * reference * amount / max * (Origin(p) == RecoveryOrigin.Divine ? 3 : 1))); hp -= amount;
                }
                return list.ToArray();
            }
            decimal Ref(decimal hp) => fixedCost + Allocate(hp).Sum(p => p.ReferenceCost);
            // HP integral, custo efetivo ceil no motor comum; busca monotônica sem aproximar a cobrança.
            decimal low = 0, high = Numbers.Floor(wanted);
            while (low < high) { var mid = Numbers.Floor((low + high + 1) / 2); if (Cost(Ref(mid)) <= budget) low = mid; else high = mid - 1; }
            // O motor comum também cura o resto fracionário quando o ledger/déficit termina antes de1HP.
            if (wanted > low && Cost(Ref(wanted)) <= budget) low = wanted;
            if (low == 0 && !cerebral && (injuries.Length == 0 || mode == RegenerationMode.Vital)) return Result<RegenerationQuote>.Fail("regeneration_nothing_recoverable");
            return Result<RegenerationQuote>.Success(new(request.Hp, cap, low, Ref(low), Cost(Ref(low)), Allocate(low), request.InjuryIds, mode, cerebral ? true : null));
        }
        catch (OverflowException) { return Result<RegenerationQuote>.Fail("numeric_overflow"); }
        catch (InvalidOperationException error) { return Result<RegenerationQuote>.Fail(error.Message); }
    }
    public static Result<SheetState> Apply(SheetState sheet, int rank, string manifestation, RegenerationMode mode,
        RegenerationRequest request, string id, decimal at, decimal? control = null, CampaignState? campaign = null)
    {
        if ((sheet.Resources?.Regeneration?.Receipts ?? []).Any(r => r.Id == id)) return Result<SheetState>.Fail("regeneration_already_resolved");
        var quote = Quote(sheet, rank, manifestation, mode, request, control, at, campaign); if (!quote.IsSuccess) return Result<SheetState>.Fail(quote.Error!);
        var q = quote.Value!;
        var paid = EnergyRules.PayRegeneration(sheet, Policy(manifestation, q.ReferenceCost, mode, control), at, mode == RegenerationMode.Vital, campaign);
        if (!paid.IsSuccess) return Result<SheetState>.Fail(paid.Error!);
        sheet = paid.Value!.Sheet;
        if (q.HealedHp > 0)
        {
            var healed = HealthRules.Apply(sheet, new(HealthAction.Heal, Numbers.Ceil(q.HealedHp), Method: HealingMethod.Regeneration, ParcelIds: q.Allocations.Select(p => p.ParcelId).ToArray()), id, at);
            if (!healed.IsSuccess) return healed; sheet = healed.Value!;
        }
        return Result<SheetState>.Success(sheet with
        {
            Resources = sheet.Resources! with
            {
                Health = sheet.Resources!.Health! with
                {
                    Injuries = (sheet.Resources.Health.Injuries ?? [])
                    .Where(i => q.Cerebral != true || i.Id != sheet.Resources.Imposition!.InjuryId)
                    .Select(i => q.InjuryIds.Contains(i.Id) ? i with { Regeneration = i.Regeneration! with { Reconstructed = true } } : i).ToArray()
                },
                Imposition = q.Cerebral == true ? sheet.Resources.Imposition! with { InjuryId = null, CooldownUntil = null } : sheet.Resources.Imposition,
                Regeneration = new([.. sheet.Resources.Regeneration?.Receipts ?? [], new(id, mode, at, q)])
            }
        });
    }
}
