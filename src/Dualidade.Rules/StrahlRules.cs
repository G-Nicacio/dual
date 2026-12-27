using Dualidade.Domain;

namespace Dualidade.Rules;

// Mecânica convencional compartilhada pela fixture e pelo adaptador de combate.
// A identidade vem do catálogo aprovado da campanha, nunca de um ID canônico inventado.
public static class StrahlRules
{
    public const decimal ReferenceCost = 5000, RangeMetres = 60, Damage = 800;

    public static LifeState LifeAfter(SheetState sheet, decimal vital) => vital > sheet.CurrentHp ? LifeState.Dead
        : vital > 0 && vital == sheet.CurrentHp ? LifeState.Dying : sheet.Resources!.Health!.Life;

    internal static Result<SheetState> Settle(SheetState sheet, decimal vital, string impactId, decimal time)
    {
        if (vital == 0) return Result<SheetState>.Success(sheet);
        var life = LifeAfter(sheet, vital);
        var settled = HealthRules.Damage(sheet, new(HealthAction.Damage, vital, HealthParcelKind.VitalCost,
            "Sacrifício vital de Strahl convencional"), impactId + ":vital", time);
        if (!settled.IsSuccess) return settled;
        var result = settled.Value!;
        return Result<SheetState>.Success(life == LifeState.Dead
            ? VitalJournal.Amend(result with { Resources = result.Resources! with { Health = result.Resources.Health! with { Life = LifeState.Dead } } },
                impactId + ":vital", VitalCause.VitalCost, f => f with { Life = LifeState.Dead })
            : result);
    }

    public static Result<CombatAttack> Bind(CampaignState state, Guid characterId, CombatAttack attack, Encounter? encounter = null)
    {
        var pin = attack.Strahl;
        var definition = (state.Assets?.Catalog?.Manifestations ?? []).SingleOrDefault(d => d.Id == pin?.Id && d.Version == pin.Version);
        var sheet = CombatValidation.Sheet(state, characterId);
        if (pin is null || definition is not { Verified: true, Category: ManifestationCategory.Racial }
            || !AssetCatalogRules.ValidManifestation(definition)
            || !definition.Access.Eligible || !definition.Access.Known || definition.Access.RequiresRelease
            || definition.Origin.EntityKind != EntityKind.Character || definition.Origin.TechniqueId is not null || definition.Origin.RelicId is not null
            || definition.Activation is not { Kind: ActivationKind.Active, ActionCost: "main" }
            || definition.EnergyPolicyIds is not { Length: 1 } || definition.MaximumUses is not null || definition.CooldownSeconds is not null
            || (definition.MaintenancePolicyIds?.Length ?? 0) != 0 || !string.IsNullOrEmpty(definition.ResourceCosts)
            || !string.IsNullOrEmpty(definition.Targeting.Area) || definition.Targeting.StrahlSalvo is not null || definition.Targeting.StrahlVariant is not null || definition.Duration.Seconds is not null
            || definition.Targeting is not { RangeMetres: RangeMetres, Resolution: ResolutionKind.Attack, Attribute: AttributeKind.Will }
            || definition.Effects is not [{ Operation: EffectOperation.Damage, Amount: Damage, DamageKind: HealthParcelKind.Cursed, OnResult: "success", ReferenceId: null, Restrictions: HealingRestriction.None }]
            || string.IsNullOrWhiteSpace(definition.Access.MasteryId))
            return Result<CombatAttack>.Fail("strahl_definition_unavailable");
        if (encounter is not null && !(state.Assets?.Scopes ?? []).Any(s => s.Id == encounter.ScopeId && s.End is null
            && s.Pins.Contains(pin))) return Result<CombatAttack>.Fail("manifestation_revision_pinned");
        if (CapabilitySealRules.Blocked(state, characterId, pin.Id)) return Result<CombatAttack>.Fail("capability_sealed");
        // O perfil aprovado e a política individual são o vínculo explícito de acesso;
        // aptidão racial sozinha não cria conhecimento, política nem ataque.
        var access = RacialAccessRules.Inspect(sheet);
        if (access.DemonicEnergy != RacialEligibility.Eligible || access.Form == RacialForm.ResurgenceDemonic)
            return Result<CombatAttack>.Fail("strahl_racial_access_required");
        var policy = (sheet.Resources?.Policies ?? []).SingleOrDefault(p => p.Id == definition.EnergyPolicyIds[0]);
        if (policy is not
            {
                Category: EnergyCategory.Strahl, ReferenceCost: ReferenceCost, Origin: EnergyOrigin.Own,
                IgnoreLimit: true, VitalPayment: true, EcoEligible: false, Maintenance: false, SurchargeApplies: true
            }
            || EnergyRules.Manifestation(policy) != pin.Id)
            return Result<CombatAttack>.Fail("strahl_policy_unavailable");
        return Result<CombatAttack>.Success(new(attack.Id, definition.Name, definition.Source, definition.Version, AttributeKind.Will, [],
            [new(DamageType.Cursed, Damage)], MasteryId: definition.Access.MasteryId, ReachMetres: RangeMetres,
            Melee: false, ParryCompatible: false, EnergyPolicyIds: [policy.Id], KnownToController: attack.KnownToController,
            Type: DamageType.Cursed, MasteryRank: CombatMath.Mastery(sheet, definition.Access.MasteryId), Strahl: pin,
            StrahlAmplificationUses: StrahlTalentRules.Acquisition(sheet, TalentExecutorRules.ExecutableRevisions(state), TalentEffectKind.StrahlDevastation)?.RemainingUses));
    }

    // A política que Bind exige do Strahl convencional, para quem ainda não tem uma registrada na ficha.
    internal static readonly EnergyPolicy ReferencePolicy = new("strahl", "Strahl", "reference", EnergyCategory.Strahl, ReferenceCost,
        IgnoreLimit: true, VitalPayment: true, Source: "D04/ADR0016", ManifestationId: "strahl");

    // D04/ADR0016: o acesso legítimo convencional já prova a aptidão vital.
    // Não conceder nem persistir o antigo flag de arbitragem do pagamento avulso.
    internal static Result<EnergyUseOutcome> Payment(SheetState sheet, EnergyPolicy policy, decimal time, CampaignState? campaign = null) =>
        EnergyRules.PrepareJointStrahl(sheet with { Resources = sheet.Resources! with { VitalPaymentEligible = true } }, policy, time, campaign);

    public static Result<EnergyUseOutcome> Prepare(SheetState sheet, CombatAttack attack, bool crimson, decimal time,
        TalentDefinition[]? catalog = null, bool amplified = false, CampaignState? campaign = null)
    {
        var access = RacialAccessRules.Inspect(sheet);
        if (attack.Strahl is null || access.DemonicEnergy != RacialEligibility.Eligible || access.Form == RacialForm.ResurgenceDemonic)
            return Result<EnergyUseOutcome>.Fail("strahl_racial_access_required");
        var policy = (sheet.Resources?.Policies ?? []).SingleOrDefault(p => p.Id == attack.EnergyPolicyIds?.SingleOrDefault());
        if (policy is null) return Result<EnergyUseOutcome>.Fail("strahl_policy_unavailable");
        TalentAcquisition? use = null;
        if (amplified)
        {
            use = StrahlTalentRules.Acquisition(sheet, catalog, TalentEffectKind.StrahlDevastation);
            if (use?.RemainingUses is not > 0) return Result<EnergyUseOutcome>.Fail("strahl_amplification_unavailable");
            policy = policy with { ReferenceCost = ReferenceCost * 1.5m };
        }
        if (policy.ControlOverride is { } legacy ? EnergyRules.LegacyControl(legacy) is null or 0 : EnergyRules.ControlLevel(sheet) is null or 0)
            return Result<EnergyUseOutcome>.Fail("control_resolution_required");
        if (crimson) policy = policy with { ControlOverride = Math.Max(policy.ControlOverride ?? EnergyRules.Derive(sheet).Value!.Control, RacialCapabilityRules.Doskonalosc(sheet) ? 1 : .95m) };
        var prepared = Payment(sheet, policy, time, campaign);
        if (!prepared.IsSuccess) return prepared;
        var paid = prepared.Value!;
        return Result<EnergyUseOutcome>.Success(paid with
        {
            Sheet = paid.Sheet with
            {
                Talents = use is null ? paid.Sheet.Talents : paid.Sheet.Talents.Select(t => t == use ? t with { RemainingUses = t.RemainingUses - 1 } : t).ToArray(),
                Resources = paid.Sheet.Resources! with { VitalPaymentEligible = sheet.Resources!.VitalPaymentEligible }
            }
        });
    }
}
