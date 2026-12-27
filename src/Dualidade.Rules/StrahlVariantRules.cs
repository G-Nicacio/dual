using Dualidade.Domain;

namespace Dualidade.Rules;

// Candidatos internos de C3a. Não constituem definição, aprendizado ou comando de combate.
public sealed record StrahlVariantCandidate(StrahlVariantKind Kind, decimal ReferenceCost, decimal Damage, int AccuracyBonus,
    bool Proximity, bool Amplified, EnergyUseOutcome Payment)
{
    public decimal DamageAt(decimal distance) => Damage * (Proximity ? StrahlTalentRules.Proximity(distance) : 1);
}
public sealed record StrahlDrainCandidate(SheetState Sheet, decimal Budget, decimal Restored);

public static class StrahlVariantRules
{
    public const decimal VernichtungReference = 10000, VernichtungDamage = 1200, CylinderLength = 60, CylinderDiameter = 6;
    public const decimal LebensraubReference = 6500, LebensraubDamage = 600, DrainFraction = .5m;

    public static Result<StrahlVariantCandidate> Prepare(SheetState sheet, StrahlVariantKind kind, string policyId,
        string manifestationId, decimal time, TalentDefinition[]? catalog = null, bool amplified = false, bool crimson = false, CampaignState? campaign = null)
    {
        if (!Enum.IsDefined(kind) || string.IsNullOrWhiteSpace(manifestationId) || string.IsNullOrWhiteSpace(policyId) || time < 0)
            return Result<StrahlVariantCandidate>.Fail("invalid_strahl_variant");
        var access = RacialAccessRules.Inspect(sheet);
        if (access.DemonicEnergy != RacialEligibility.Eligible || access.Form == RacialForm.ResurgenceDemonic)
            return Result<StrahlVariantCandidate>.Fail("strahl_racial_access_required");
        if (sheet.Resources is not { Health: not null } resources || sheet.CurrentEnergy is null)
            return Result<StrahlVariantCandidate>.Fail("resources_not_initialized");
        var valid = EnergyRules.Validate(sheet);
        if (!valid.IsSuccess) return Result<StrahlVariantCandidate>.Fail(valid.Error!);
        var area = kind == StrahlVariantKind.Vernichtungsstrahl;
        var reference = area ? VernichtungReference : LebensraubReference;
        var policy = (resources.Policies ?? []).SingleOrDefault(p => p.Id == policyId);
        if (policy is not
            {
                Category: EnergyCategory.Strahl, Origin: EnergyOrigin.Own, IgnoreLimit: true,
                VitalPayment: false, EcoEligible: false, Maintenance: false, SurchargeApplies: true
            }
            || policy.ReferenceCost != reference || EnergyRules.Manifestation(policy) != manifestationId)
            return Result<StrahlVariantCandidate>.Fail("strahl_policy_unavailable");
        var control = policy.ControlOverride is { } legacy ? EnergyRules.LegacyControl(legacy) : EnergyRules.ControlLevel(sheet);
        if (control is null or 0) return Result<StrahlVariantCandidate>.Fail("control_resolution_required");
        TalentAcquisition? use = null;
        if (amplified)
        {
            use = StrahlTalentRules.Acquisition(sheet, catalog, TalentEffectKind.StrahlDevastation);
            if (use?.RemainingUses is not > 0) return Result<StrahlVariantCandidate>.Fail("strahl_amplification_unavailable");
            reference *= 1.5m;
        }
        policy = policy with { ReferenceCost = reference };
        if (crimson) policy = policy with { ControlOverride = Math.Max(EnergyRules.ControlMultiplier(control), RacialCapabilityRules.Doskonalosc(sheet) ? 1 : .95m) };
        var payment = EnergyRules.Pay(campaign, sheet, [policy], false, time);
        if (!payment.IsSuccess) return Result<StrahlVariantCandidate>.Fail(payment.Error!);
        var paid = payment.Value!;
        if (use is not null)
        {
            paid = paid with
            {
                Sheet = paid.Sheet with
                {
                    Talents = paid.Sheet.Talents.Select(t => t == use ? t with { RemainingUses = t.RemainingUses - 1 } : t).ToArray()
                }
            };
        }
        var damage = (area ? VernichtungDamage : LebensraubDamage) * (amplified ? 1.5m : 1)
            * (area && StrahlTalentRules.Has(sheet, catalog, TalentEffectKind.StrahlConcentratedDamage) ? 1.15m : 1);
        return Result<StrahlVariantCandidate>.Success(new(kind, reference, damage,
            StrahlTalentRules.Has(sheet, catalog, TalentEffectKind.StrahlProjection) ? 2 : 0,
            StrahlTalentRules.Has(sheet, catalog, TalentEffectKind.StrahlProximity), amplified, paid));
    }

    // O impacto precisa vir do motor comum, depois de mitigação e clamp de HP. Não usar dano bruto,
    // overkill, parcelas periódicas ou valor informado por um cliente. O orçamento não é HP restaurado.
    internal static decimal DrainBudget(CombatImpactCandidate impact) => Numbers.Floor(impact.Components
        .Where(c => c.Resolved.Direct && c.Resolved.Type == DamageType.Cursed).Sum(c => c.Applied) * DrainFraction);

    // A cura tem alocação explícita. O adaptador de janelas valida a alocação antes do
    // compromisso; a resolução conjunta usa este candidato após o impacto real.
    public static Result<StrahlDrainCandidate> Restore(SheetState caster, CombatImpactCandidate impact, string[]? parcelIds)
    {
        var budget = DrainBudget(impact);
        if (caster.Resources?.Health is not { } health || caster.CurrentHp is not { } hp)
            return Result<StrahlDrainCandidate>.Fail("health_not_recorded");
        if (budget == 0 || health.Frozen || health.Life != LifeState.Alive || hp >= SheetRules.HpMaximum(caster))
            return Result<StrahlDrainCandidate>.Success(new(caster, budget, 0));
        if (health.RequiresArbitration) return Result<StrahlDrainCandidate>.Fail("ledger_policy_pending");
        if (!(health.Parcels ?? []).Any(p => p.Remaining > 0 && (p.Restrictions & (HealingRestriction.NoCure | HealingRestriction.MasterDecision)) == 0))
            return Result<StrahlDrainCandidate>.Success(new(caster, budget, 0));
        // A drenagem mantém a escolha própria: a ordem automática é só da cura comum.
        if (parcelIds is not { Length: > 0 }) return Result<StrahlDrainCandidate>.Fail("healing_allocation_required");
        var healed = HealthRules.Apply(caster, new(HealthAction.Heal, budget, Method: HealingMethod.Cure, ParcelIds: parcelIds) { OwnAllocation = true },
            impact.ImpactId + ":drain", impact.At);
        if (!healed.IsSuccess) return Result<StrahlDrainCandidate>.Fail(healed.Error!);
        // Drenar cura quem disparou, com o próprio golpe.
        var next = VitalJournal.Amend(healed.Value!, impact.ImpactId + ":drain", VitalCause.Healing, f => f with { Self = true });
        return Result<StrahlDrainCandidate>.Success(new(next, budget, next.CurrentHp!.Value - hp));
    }
}
