using Dualidade.Domain;

namespace Dualidade.Rules;

public sealed record StrahlVariantPrepared(Encounter Encounter, SheetState Before, CombatAttack Attack,
    StrahlVariantCandidate Variant, Guid[] Targets);

// Candidato conjunto compartilhado com StrahlVariantWindowRules. A declaração e o
// consentimento são controlados pelo adaptador, nunca pelos resultados informados pelo cliente.
public static class StrahlVariantCombatRules
{
    public static bool ValidDefinition(ManifestationDefinition d) => d.Targeting.StrahlVariant is { } kind && Enum.IsDefined(kind)
        && d.Targeting.StrahlSalvo is null && d.Category == ManifestationCategory.Racial && d.Origin == new ManifestationOrigin(EntityKind.Character)
        && d.Activation is { Kind: ActivationKind.Active, ActionCost: "main", Recitation: "", Trigger: "" }
        && d.Targeting is
        {
            RangeMetres: StrahlRules.RangeMetres, Resolution: ResolutionKind.Attack, Attribute: AttributeKind.Will,
            Difficulty: null, Defense: "", LineOfSight: false, LineOfEffect: true, VoxHalfDamageOnSave: false, VoxSharedSave: false
        }
        && d.Targeting.Area == (kind == StrahlVariantKind.Vernichtungsstrahl ? "cylinder" : "")
        && d.Targeting.Targets == (kind == StrahlVariantKind.Vernichtungsstrahl ? "multiple" : "one")
        && d.Access is { RequiresRelease: false } && !string.IsNullOrWhiteSpace(d.Access.MasteryId)
        && d.EnergyPolicyIds is { Length: 1 } && (d.MaintenancePolicyIds?.Length ?? 0) == 0
        && d.MaximumUses is null && d.CooldownSeconds is null && string.IsNullOrEmpty(d.ResourceCosts)
        && d.Duration is { Seconds: null, Tick: "" } && d.Duration.Unit is "seconds" or "event"
        && d.Effects is [
        {
            Operation: EffectOperation.Damage, DamageKind: HealthParcelKind.Cursed,
            OnResult: "success", ReferenceId: null, Restrictions: HealingRestriction.None
        } effect]
        && effect.Amount == (kind == StrahlVariantKind.Vernichtungsstrahl ? StrahlVariantRules.VernichtungDamage : StrahlVariantRules.LebensraubDamage);

    public static Result<ManifestationDefinition> Bind(CampaignState state, Guid actor, DefinitionPin pin)
    {
        var definition = (state.Assets?.Catalog?.Manifestations ?? []).SingleOrDefault(d => d.Id == pin.Id && d.Version == pin.Version);
        if (definition is not { Verified: true, Access: { Eligible: true, Known: true } } || !AssetCatalogRules.ValidManifestation(definition)
            || definition.Targeting.StrahlVariant is not { } kind)
            return Result<ManifestationDefinition>.Fail("strahl_definition_unavailable");
        var sheet = CombatValidation.Sheet(state, actor);
        var access = RacialAccessRules.Inspect(sheet);
        if (access.DemonicEnergy != RacialEligibility.Eligible || access.Form == RacialForm.ResurgenceDemonic)
            return Result<ManifestationDefinition>.Fail("strahl_racial_access_required");
        var policy = (sheet.Resources?.Policies ?? []).SingleOrDefault(p => p.Id == definition.EnergyPolicyIds![0]);
        if (policy is not
            {
                Category: EnergyCategory.Strahl, Origin: EnergyOrigin.Own, IgnoreLimit: true, VitalPayment: false,
                EcoEligible: false, Maintenance: false, SurchargeApplies: true
            }
            || policy.ReferenceCost != (kind == StrahlVariantKind.Vernichtungsstrahl ? StrahlVariantRules.VernichtungReference : StrahlVariantRules.LebensraubReference)
            || EnergyRules.Manifestation(policy) != pin.Id)
            return Result<ManifestationDefinition>.Fail("strahl_policy_unavailable");
        return Result<ManifestationDefinition>.Success(definition);
    }

    public static Result<StrahlVariantPrepared> Prepare(CampaignState original, long expectedRevision, string encounterId,
        Guid actorId, DefinitionPin pin, Guid? targetId, Position3? aim, bool amplified = false, bool controllerPreview = false, SpatialScene? perceivedScene = null)
    {
        try
        {
            if (pin is null) return Result<StrahlVariantPrepared>.Fail("invalid_strahl_variant");
            var action = CombatActionRules.PrepareTurnAction(original, expectedRevision, encounterId, actorId, CombatCost.Main);
            if (!action.IsSuccess) return Result<StrahlVariantPrepared>.Fail(action.Error!);
            if (!TableRules.SafeBoundary(original)) return Result<StrahlVariantPrepared>.Fail("combat_resolution_pending");
            var encounter = CombatEngine.Find(original, encounterId)!;
            var definitions = original.Assets?.Catalog?.Manifestations ?? [];
            var definition = definitions.SingleOrDefault(d => d.Id == pin.Id && d.Version == pin.Version);
            if (definition is not { Verified: true, Access: { Eligible: true, Known: true } }
                || !AssetCatalogRules.ValidManifestation(definition) || definition.Targeting.StrahlVariant is not { } kind)
                return Result<StrahlVariantPrepared>.Fail("strahl_definition_unavailable");
            if (!(original.Assets?.Scopes ?? []).Any(s => s.Id == encounter.ScopeId && s.End is null && s.Pins.Contains(pin)))
                return Result<StrahlVariantPrepared>.Fail("manifestation_revision_pinned");
            if (CapabilitySealRules.Blocked(original, actorId, pin.Id)) return Result<StrahlVariantPrepared>.Fail("capability_sealed");
            if (!definitions.Any(d => d.Id != pin.Id && d.Verified && AssetCatalogRules.ValidManifestation(d)
                && d.Category == ManifestationCategory.Racial && d.Origin == new ManifestationOrigin(EntityKind.Character)
                && d.Targeting is
                {
                    StrahlSalvo: null, StrahlVariant: null, RangeMetres: StrahlRules.RangeMetres,
                    Resolution: ResolutionKind.Attack, Attribute: AttributeKind.Will, Area: "", Targets: "one"
                }
                && d.Activation is { Kind: ActivationKind.Active, ActionCost: "main" }
                && d.Effects is [{ Operation: EffectOperation.Damage, Amount: StrahlRules.Damage, DamageKind: HealthParcelKind.Cursed }]
                && d.Access.MasteryId == definition.Access.MasteryId))
                return Result<StrahlVariantPrepared>.Fail("strahl_shared_mastery_required");
            var before = CombatValidation.Sheet(original, actorId);
            if (!CombatMath.Available(before, AttributeKind.Will)) return Result<StrahlVariantPrepared>.Fail("combat_action_impossible");
            var actor = CombatValidation.Participant(encounter, actorId);
            var candidate = StrahlVariantRules.Prepare(before, kind, definition.EnergyPolicyIds![0], pin.Id,
                original.Timeline?.Seconds ?? 0, TalentExecutorRules.ExecutableRevisions(original), amplified, actor.CrimsonRounds > 0, original);
            if (!candidate.IsSuccess) return Result<StrahlVariantPrepared>.Fail(candidate.Error!);
            var variant = candidate.Value!;
            var area = kind == StrahlVariantKind.Vernichtungsstrahl;
            var attack = new CombatAttack(pin.Id, definition.Name, definition.Source, definition.Version, AttributeKind.Will, [],
                [new(DamageType.Cursed, variant.Damage)], MasteryId: definition.Access.MasteryId, ReachMetres: StrahlRules.RangeMetres,
                Melee: false, ParryCompatible: false, Area: area, Type: DamageType.Cursed,
                MasteryRank: CombatMath.Mastery(before, definition.Access.MasteryId), Strahl: pin);
            Guid[] targets;
            if (area)
            {
                if (targetId is not null || aim is null) return Result<StrahlVariantPrepared>.Fail("invalid_strahl_direction");
                if (!ArenaRules.Attached(original, encounter)) return Result<StrahlVariantPrepared>.Fail("strahl_cylinder_requires_arena");
                var scene = controllerPreview ? perceivedScene : PerceptionService.Scene(original, encounter);
                if (scene is null) return Result<StrahlVariantPrepared>.Fail("not_found");
                var selection = StrahlCylinderRules.Targets(scene, actorId, aim);
                if (!selection.IsSuccess) return Result<StrahlVariantPrepared>.Fail(selection.Error!);
                // Mortos não recebem novas consequências. Congelados continuam bloqueados até L06.
                targets = controllerPreview ? selection.Value! : selection.Value!.Where(id => CombatValidation.Sheet(original, id).Resources?.Health?.Life != LifeState.Dead).ToArray();
            }
            else
            {
                if (aim is not null || targetId is not { } target || target == actorId
                    || !encounter.Participants.Any(p => p.Profile.CharacterId == target)) return Result<StrahlVariantPrepared>.Fail("invalid_combat_target");
                if (ArenaRules.Attached(original, encounter))
                {
                    var spatial = controllerPreview
                        ? StrahlSalvoCombatRules.PerceivedAttack(perceivedScene, actorId, target, attack.ReachMetres)
                        : SpatialCombat.Attack(original, encounter, new("variant-preview", actorId, target, pin.Id), attack);
                    if (!spatial.IsSuccess) return Result<StrahlVariantPrepared>.Fail(spatial.Error!);
                }
                else
                {
                    if (!controllerPreview && (!actor.Profile.ManualGeometryApproved || !CombatValidation.Participant(encounter, target).Profile.ManualGeometryApproved))
                        return Result<StrahlVariantPrepared>.Fail("spatial_action_unavailable");
                    if (CombatMath.Distance(actor.Profile.Position, CombatValidation.Participant(encounter, target).Profile.Position) > attack.ReachMetres)
                        return Result<StrahlVariantPrepared>.Fail("combat_target_out_of_range");
                }
                targets = [target];
            }
            if (!controllerPreview && targets.Any(id => CombatValidation.Sheet(original, id).Resources?.Health is not { Life: LifeState.Alive or LifeState.Dying }))
                return Result<StrahlVariantPrepared>.Fail("invalid_combat_target");
            return Result<StrahlVariantPrepared>.Success(new(encounter, before, attack, variant, targets));
        }
        catch (OverflowException) { return Result<StrahlVariantPrepared>.Fail("numeric_overflow"); }
        catch (InvalidOperationException error) { return Result<StrahlVariantPrepared>.Fail(error.Message); }
    }

    public static Result<CampaignState> Resolve(CampaignState original, long expectedRevision, Guid commandId, string encounterId,
        Guid actorId, DefinitionPin pin, Guid? targetId, Position3? aim, IReadOnlyDictionary<Guid, DefenseChoice> defenses,
        bool amplified = false, string[]? drainParcels = null, DiceRoll[]? physical = null)
    {
        try
        {
            if (commandId == Guid.Empty || defenses is null) return Result<CampaignState>.Fail("invalid_strahl_variant");
            var prepared = Prepare(original, expectedRevision, encounterId, actorId, pin, targetId, aim, amplified);
            if (!prepared.IsSuccess) return Result<CampaignState>.Fail(prepared.Error!);
            var (encounter, before, attack, variant, targets) = prepared.Value!;
            if ((encounter.Events ?? []).Any(e => e.CommandId == commandId)) return Result<CampaignState>.Fail("combat_command_already_applied");
            if (defenses.Count != targets.Length || targets.Any(id => !defenses.ContainsKey(id)))
                return Result<CampaignState>.Fail("invalid_strahl_defenses");
            if (drainParcels is not null && (attack.Area || drainParcels.Length == 0 || drainParcels.Distinct().Count() != drainParcels.Length
                || drainParcels.Any(id => !(before.Resources!.Health!.Parcels ?? []).Any(p => p.Id == id && p.Remaining > 0
                    && (p.Restrictions & (HealingRestriction.NoCure | HealingRestriction.MasterDecision)) == 0))))
                return Result<CampaignState>.Fail("healing_allocation_required");
            ActionPlan Plan(Guid id) => new(commandId.ToString("N") + ":variant:" + id.ToString("N"), actorId, id, attack.Id, StrahlAmplified: amplified, Unanswered: TalentManeuvers.Checkmated(encounter, actorId, id));
            foreach (var id in targets)
            {
                var valid = CombatAttackResolution.ValidateDefenseForAttack(original, encounter, new(Plan(id), id, "attack"), defenses[id], attack);
                if (!valid.IsSuccess) return Result<CampaignState>.Fail(valid.Error!);
            }
            var session = new CombatSession(original, encounter, commandId, physical);
            session.SetSheet(actorId, variant.Payment.Sheet);
            session.Spend(CombatCost.Main); CombatTalents.Attacked(session, actorId);
            session.Event("strahl_energy_committed", actorId, message: $"Energy comprometida: {variant.Payment.OwnCost}.");
            foreach (var id in targets)
            {
                var distance = StrahlTalentRules.Distance(session.State, session.Encounter, actorId, id);
                var rank = attack.MasteryRank;
                var benefits = new StrahlBenefits(rank, rank >= 4, false, variant.AccuracyBonus,
                    variant.Proximity ? StrahlTalentRules.Proximity(distance) : 1, variant.DamageAt(distance), null, amplified);
                MasteryLearningAwards.Exchange(session, Plan(id), attack, defenses[id]);
                var impact = CombatAttackResolution.ResolvePaidImpact(session, Plan(id), defenses[id], attack, before, variant.Payment.Sheet, null, benefits);
                if (variant.Kind != StrahlVariantKind.Lebensraubstrahl || impact is null) continue;
                var drain = StrahlVariantRules.Restore(session.Sheet(actorId), impact, drainParcels);
                if (!drain.IsSuccess) return Result<CampaignState>.Fail(drain.Error!);
                session.SetSheet(actorId, drain.Value!.Sheet);
                session.Event("strahl_drain_settled", actorId, message: $"Orçamento de cura: {drain.Value.Budget}; HP restaurado: {drain.Value.Restored}.");
            }
            if (!session.Dice.Complete) return Result<CampaignState>.Fail("invalid_physical_rolls");
            return Result<CampaignState>.Success(session.Finish());
        }
        catch (OverflowException) { return Result<CampaignState>.Fail("numeric_overflow"); }
        catch (InvalidOperationException error) { return Result<CampaignState>.Fail(error.Message); }
    }
}
