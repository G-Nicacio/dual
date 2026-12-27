using Dualidade.Domain;

namespace Dualidade.Rules;

public static class CombatValidation
{
    public static string PaymentFingerprint(SheetState sheet, CombatAttack attack, bool crimson, CampaignState? state = null, bool amplified = false)
    {
        if (attack.Strahl is not null)
        {
            var strahl = StrahlRules.Prepare(sheet, attack, crimson, 0, state is null ? null : TalentExecutorRules.ExecutableRevisions(state), amplified, state);
            return !strahl.IsSuccess ? "unavailable" : System.Text.Json.JsonSerializer.Serialize(new
            {
                attack.Cost,
                attack.Strahl,
                Amplified = amplified,
                Uses = amplified ? StrahlTalentRules.Acquisition(sheet, state?.TalentCatalog, TalentEffectKind.StrahlDevastation)?.RemainingUses : null,
                Own = strahl.Value!.OwnCost,
                strahl.Value.VitalCost,
                sheet.CurrentHp,
                Maximum = SheetRules.HpMaximum(sheet),
                Life = StrahlRules.LifeAfter(sheet, strahl.Value.VitalCost)
            });
        }
        return PolicyPaymentFingerprint(sheet, attack.EnergyPolicyIds, crimson, attack.Cost, state);
    }
    public static string PolicyPaymentFingerprint(SheetState sheet, string[]? ids, bool crimson, CombatCost cost, CampaignState? state = null)
    {
        var paid = Payment(sheet, ids, crimson, state); if (!paid.IsSuccess) return "unavailable";
        var derived = EnergyRules.Derive(state, sheet).Value!;
        var ambient = (ids ?? []).Select(id => sheet.Resources!.Policies!.Single(p => p.Id == id)).Where(p => p.Origin == EnergyOrigin.Ambient)
            .Sum(p => EnergyRules.Cost(p, derived, EnergyRules.OverloadFor(sheet.Resources!, p)));
        return System.Text.Json.JsonSerializer.Serialize(new { Cost = cost, Own = sheet.CurrentEnergy - paid.Value!.CurrentEnergy, Ambient = ambient });
    }
    public static SheetState Sheet(CampaignState state, Guid character) => state.Characters.Single(c => c.Id == character).Sheet!;
    public static Participant Participant(Encounter encounter, Guid character) => encounter.Participants.Single(p => p.Profile.CharacterId == character);
    public static Participant Participant(CampaignState state, Encounter encounter, Guid character) => TrwanieRules.Effective(Sheet(state, character), Participant(encounter, character));
    public static bool Living(SheetState sheet) => sheet.Resources?.Health?.Life == LifeState.Alive && sheet.CurrentHp > 0;
    public static bool Restricted(Participant p, ActionRestriction mask) => (p.Conditions ?? []).Any(c => (c.Restrictions & mask) != 0);
    public static bool ShieldAvailable(CampaignState state, CombatProfile profile) => profile.ShieldId is { } id
        && Equipment(state, profile.CharacterId, id, ItemKind.Shield).IsSuccess;
    public static Result<bool> Equipment(CampaignState state, Guid character, string? id, ItemKind kind)
    {
        if (id is null) return Result<bool>.Success(true);
        var item = (state.Assets?.Items ?? []).FirstOrDefault(i => i.Id == id && i.OwnerCharacterId == character);
        if (item is null || item.Quantity != 1 || InventoryRules.EffectiveIntegrity(item) is not > 0 || item.Position is "chão" or "ground" or "mochila") return Result<bool>.Fail("combat_equipment_unavailable");
        var model = (state.Assets?.Catalog?.Items ?? []).FirstOrDefault(m => m.Id == item.ModelId && m.Version == item.ModelVersion && m.Verified);
        return model?.Kind == kind ? Result<bool>.Success(true) : Result<bool>.Fail("combat_equipment_unavailable");
    }
    public static Result<CombatProfile[]> Profiles(CampaignState state, CombatProfile[]? profiles)
    {
        if (profiles is not { Length: >= 2 and <= 100 } || profiles.Any(p => p is null) || profiles.Select(p => p.CharacterId).Distinct().Count() != profiles.Length) return Result<CombatProfile[]>.Fail("invalid_combat_profiles");
        var pinned = new List<CombatProfile>();
        foreach (var p in profiles)
        {
            var sheet = state.Characters.FirstOrDefault(c => c.Id == p.CharacterId)?.Sheet;
            if (sheet?.Resources?.Health is null || sheet.Resources.Health.Life is LifeState.Unrecorded or LifeState.Dead
                || !AssetCatalogRules.Text(p.Source) || p.Position is null || !p.ManualGeometryApproved || !Enum.IsDefined(p.Armor) || p.ReactionCapacity < 0
                || p.CriticalExtraResistance is < 0 or > 1 || p.ApprovedLoadMultiplier is < 0 or > 1 || p.StanceNormalTurns is <= 0 or int.MaxValue
                || p.ThrowRangeMetres is <= 0 || (p.ManeuverApprovals ?? []).Any(a => a is null || !Enum.IsDefined(a.Kind) || !profiles.Any(target => target.CharacterId == a.TargetId) || !AssetCatalogRules.Text(a.Source))
                || p.Attacks is not { Length: > 0 and <= 100 } || p.Attacks.Any(a => a is null)
                || p.Attacks.Select(a => a.Id).Distinct().Count() != p.Attacks.Length || p.InitiativeSkill is not ("reflexes" or "instinct")) return Result<CombatProfile[]>.Fail("invalid_combat_profiles");
            foreach (var equipment in new[] { Equipment(state, p.CharacterId, p.ArmorId, ItemKind.Armor), Equipment(state, p.CharacterId, p.ShieldId, ItemKind.Shield) })
                if (!equipment.IsSuccess) return Result<CombatProfile[]>.Fail(equipment.Error!);
            if ((p.Anatomy ?? []).Any(r => r is null || !AssetCatalogRules.Text(r.Id, 100) || r.Severity is < 0 or > 3 || r.TemporaryReconstruction) || (p.Anatomy ?? []).Select(r => r.Id).Distinct().Count() != (p.Anatomy ?? []).Length
                || (p.Traits ?? []).Any(t => t is null || !Enum.IsDefined(t.Type)) || (p.Mitigations ?? []).Any(m => m is null || !AssetCatalogRules.Text(m.Id, 100) || !AssetCatalogRules.Text(m.Source)
                    || m.FlatReduction < 0 || m.Reduction is < 0 or > 1 || m.NullBelowAmount < 0 || m.NullBelowHpFraction is < 0 or > 1)) return Result<CombatProfile[]>.Fail("invalid_combat_profiles");
            if (p.Regeneration is { } regeneration && (!AssetCatalogRules.Text(regeneration.Id, 100) || !AssetCatalogRules.Text(regeneration.Version, 100)
                || !(state.Assets?.Catalog?.Manifestations ?? []).Any(d => d.Id == regeneration.Id && d.Version == regeneration.Version && d.Verified && d.Access.Eligible && d.Access.Known && AssetCatalogRules.ValidManifestation(d) && RegenerationRules.ValidDefinition(d))))
                return Result<CombatProfile[]>.Fail("regeneration_unavailable");
            if ((p.RacialCapabilities ?? []).Any(pin => pin is null || !(state.Assets?.Catalog?.Manifestations ?? []).Any(d => d.Id == pin.Id && d.Version == pin.Version && d.Verified && RacialCapabilityRules.ValidDefinition(d)))
                || (p.RacialCapabilities ?? []).Distinct().Count() != (p.RacialCapabilities ?? []).Length) return Result<CombatProfile[]>.Fail("racial_capability_unavailable");
            var attacks = new List<CombatAttack>();
            // As armas embutidas são relidas do corpo; o que o pedido trouxer delas é descartado.
            foreach (var attack in p.Attacks.Where(a => a.ImplantId is null && a.Id?.StartsWith(CyberneticsCombat.AttackPrefix, StringComparison.Ordinal) != true))
            {
                if (attack.Strahl is not null)
                {
                    if (!AssetCatalogRules.Text(attack.Id, 100)) return Result<CombatProfile[]>.Fail("invalid_combat_attack");
                    var bound = StrahlRules.Bind(state, p.CharacterId, attack);
                    if (!bound.IsSuccess) return Result<CombatProfile[]>.Fail(bound.Error!);
                    attacks.Add(bound.Value!); continue;
                }
                if (attack.Recovery is { } recovery && !Enum.IsDefined(recovery) || !AssetCatalogRules.Text(attack.Id, 100) || !AssetCatalogRules.Text(attack.Name, 100) || !AssetCatalogRules.Text(attack.Source) || !AssetCatalogRules.Text(attack.Version, 100)
                    || !Enum.IsDefined(attack.Attribute) || !Enum.IsDefined(attack.Cost) || !Enum.IsDefined(attack.Type) || attack.Form is { } form && !Enum.IsDefined(form) || attack.ReachMetres < 0 || attack.Dice is null
                    || attack.Dice.Length > 32 || attack.Dice.Any(d => d is null || d.Count is <= 0 or > 1000 || d.Sides <= 0)
                    || (attack.FixedDamage ?? []).Any(d => d is null || d.Amount < 0 || !Enum.IsDefined(d.Type)) || (attack.FixedDamage?.Length ?? 0) > 32
                    || attack.WeaponId is null && attack.Dice.Length == 0 && (attack.FixedDamage?.Length ?? 0) == 0
                    || (attack.OnHitConditions ?? []).Any(c => !Condition(c))) return Result<CombatProfile[]>.Fail("invalid_combat_attack");
                if (attack.WeaponId is { } weapon)
                {
                    var bound = CombatEquipmentRules.BindWeapon(state, p.CharacterId, attack);
                    if (!bound.IsSuccess) return Result<CombatProfile[]>.Fail(bound.Error!);
                    if (bound.Value!.TwoHanded && p.ShieldId is not null) return Result<CombatProfile[]>.Fail("combat_two_hands_required");
                    attacks.Add(ConventionalMasteryRules.Bind(bound.Value!));
                }
                else if (ItemMechanicsRules.ValidGear(state, p.CharacterId, attack) is { IsSuccess: false } gear) return Result<CombatProfile[]>.Fail(gear.Error!);
                else attacks.Add(attack with { MasteryRank = CombatMath.Mastery(sheet, attack.MasteryId), TwoHanded = false, DamageBonus = 0, ArmorPenetration = 0, ExtraDefensiveWear = 0, AccuracyRules = null, GearForm = ItemMechanicsRules.GivesForm(state, p.CharacterId, attack), BareForm = null });
            }
            attacks.AddRange(CyberneticsCombat.Weapons(state, sheet, p.CharacterId, [.. attacks]));
            if (p.CounterAttackId is not null && !attacks.Any(a => a.Id == p.CounterAttackId)) return Result<CombatProfile[]>.Fail("invalid_combat_attack");
            if ((p.Heals ?? []).Any(h => h is null || !AssetCatalogRules.Text(h.Id, 100) || !AssetCatalogRules.Text(h.Name, 100) || !AssetCatalogRules.Text(h.Source)
                || h.MasteryId is { } trained && !MasteryLearningAwards.Known(state, trained) || h.Amount <= 0 || h.RangeMetres < 0 || !Enum.IsDefined(h.Cost) || !Enum.IsDefined(h.Method)) || (p.Heals ?? []).Select(h => h.Id).Distinct().Count() != (p.Heals ?? []).Length) return Result<CombatProfile[]>.Fail("invalid_combat_heal");
            if (p.StrahlSalvos is { } salvos)
            {
                if (salvos.Length > 100 || salvos.Any(pin => pin is null || !AssetCatalogRules.Text(pin.Id, 100) || !AssetCatalogRules.Text(pin.Version, 100))
                    || salvos.Select(pin => pin.Id).Distinct().Count() != salvos.Length) return Result<CombatProfile[]>.Fail("invalid_combat_profiles");
                foreach (var pin in salvos)
                {
                    var bound = StrahlSalvoCombatRules.Bind(state, p.CharacterId, pin);
                    if (!bound.IsSuccess) return Result<CombatProfile[]>.Fail(bound.Error!);
                }
            }
            if (p.StrahlVariants is { } variants)
            {
                if (variants.Length > 100 || variants.Any(pin => pin is null || !AssetCatalogRules.Text(pin.Id, 100) || !AssetCatalogRules.Text(pin.Version, 100))
                    || variants.Select(pin => pin.Id).Distinct().Count() != variants.Length) return Result<CombatProfile[]>.Fail("invalid_combat_profiles");
                foreach (var pin in variants)
                {
                    var bound = StrahlVariantCombatRules.Bind(state, p.CharacterId, pin);
                    if (!bound.IsSuccess) return Result<CombatProfile[]>.Fail(bound.Error!);
                }
            }
            if (p.Hartowanie is { } hart && (!AssetCatalogRules.Text(hart.Id, 100) || !AssetCatalogRules.Text(hart.Version, 100)
                || !(state.Assets?.Catalog?.Manifestations ?? []).Any(d => d.Id == hart.Id && d.Version == hart.Version
                    && d.Verified && d.Access.Eligible && d.Access.Known && AssetCatalogRules.ValidManifestation(d) && d.Targeting.Hartowanie)
                || (p.Mitigations ?? []).Any(m => m.Id == hart.Id))) return Result<CombatProfile[]>.Fail("hartowanie_definition_unavailable");
            if (p.Trwanie is { } trwanie && !(state.Assets?.Catalog?.Manifestations ?? []).Any(d => d.Id == trwanie.Id && d.Version == trwanie.Version
                && d.Verified && d.Access.Known && d.Access.Eligible && AssetCatalogRules.ValidManifestation(d) && d.Targeting.Trwanie))
                return Result<CombatProfile[]>.Fail("trwanie_definition_unavailable");
            pinned.Add(ConventionalMasteryRules.Bind(sheet, p) with { Attacks = attacks.ToArray() });
        }
        return Result<CombatProfile[]>.Success(pinned.ToArray());
    }
    public static bool Condition(ConditionInstance c, bool allowVoxPeriodic = false) => c is not null && AssetCatalogRules.Text(c.Id, 100) && c.Id != CombatResurgenceRules.AwakeningConditionId && AssetCatalogRules.Text(c.DefinitionId, 100)
        && AssetCatalogRules.Text(c.Source) && c.Grade is >= 1 and <= 3 && c.Remaining > 0 && Enum.IsDefined(c.Unit) && ((int)c.Restrictions & ~63) == 0
        && c.MovementMultiplier is >= 0 and <= 1 && c.PeriodicHpFraction is >= 0 and <= 1 && Enum.IsDefined(c.PeriodicType) && Enum.IsDefined(c.Nature)
        && (c.DefinitionId == "vox-periodic-damage"
            ? allowVoxPeriodic && c.VoxPeriodicMagnitude is > 0 && c.PeriodicHpFraction == 0 && c.Unit == TickUnit.TargetTurn
                && !c.Independent && !c.TickOnExtraTurn && c.Remaining < int.MaxValue
                && c.PeriodicType is DamageType.Physical or DamageType.Radiant or DamageType.Other
            : c.VoxPeriodicMagnitude is null);
    public static Result<SheetState> Payment(SheetState sheet, string[]? ids, bool crimson = false, CampaignState? state = null)
    {
        if ((ids?.Length ?? 0) == 0) return Result<SheetState>.Success(sheet);
        var policies = ids!.Select(id => (sheet.Resources?.Policies ?? []).FirstOrDefault(p => p.Id == id)).ToArray();
        if (ids!.Distinct().Count() != ids!.Length || policies.Any(p => p is null || p.Maintenance || p.Category is EnergyCategory.Strahl)) return Result<SheetState>.Fail("combat_energy_policy_unavailable");
        if (policies.Any(p => p!.Origin == EnergyOrigin.Own && p.ReferenceCost > 0 && (p.ControlOverride is { } legacy ? EnergyRules.LegacyControl(legacy) is null or 0 : EnergyRules.ControlLevel(sheet) is null or 0)))
            return Result<SheetState>.Fail("control_resolution_required");
        var paid = EnergyRules.Pay(state, sheet, policies.Select(p => crimson && p!.Origin == EnergyOrigin.Own ? p! with { ControlOverride = Math.Max(p!.ControlOverride ?? EnergyRules.Derive(sheet).Value!.Control, RacialCapabilityRules.Doskonalosc(sheet) ? 1 : .95m) } : p!).ToArray(), true, 0);
        return paid.IsSuccess ? Result<SheetState>.Success(paid.Value!.Sheet) : Result<SheetState>.Fail(paid.Error!);
    }
    public static Result<bool> Cost(TurnState turn, Participant participant, CombatCost cost, bool requiresBody = true)
    {
        if (requiresBody && Restricted(participant, ActionRestriction.Body) || cost == CombatCost.Main && (!turn.MainAvailable && turn.ExtraMain == 0 || Restricted(participant, ActionRestriction.Main))
            || cost == CombatCost.Bonus && (!turn.BonusAvailable && turn.ExtraBonus == 0 || Restricted(participant, ActionRestriction.Bonus))) return Result<bool>.Fail("combat_action_unavailable");
        return Result<bool>.Success(true);
    }
    // A arma na mão, as mãos livres que ela pede e a munição do disparo.
    internal static Result<bool> Weaponry(CampaignState state, Encounter encounter, Guid actor, CombatAttack attack)
    {
        var weapon = Equipment(state, actor, attack.WeaponId, ItemKind.Weapon); if (!weapon.IsSuccess) return weapon;
        if (attack.WeaponId is { } weaponId)
        {
            var instance = state.Assets!.Items!.Single(i => i.Id == weaponId);
            var hands = state.Assets.Catalog!.Items!.Single(m => m.Id == instance.ModelId && m.Version == instance.ModelVersion).Weapon!.Hands;
            if ((hands > 1 || attack.TwoHanded) && encounter.Participants.Any(p => (p.Conditions ?? []).Any(c => c.DefinitionId == "grappled" && c.SourceCharacter == actor))) return Result<bool>.Fail("combat_hands_occupied");
        }
        if (attack.RequiresAmmunition)
        {
            var ammo = (state.Assets?.Items ?? []).FirstOrDefault(i => i.Id == attack.AmmunitionItemId && i.OwnerCharacterId == actor && i.Quantity > 0 && InventoryRules.EffectiveIntegrity(i) > 0);
            if (attack.AmmunitionItemId is not null && (ammo is null || !(state.Assets!.Catalog!.Items ?? []).Any(m => m.Id == ammo.ModelId && m.Version == ammo.ModelVersion && m.Kind == ItemKind.Ammunition))
                || attack.AmmunitionItemId is null && !(state.Assets?.Items ?? []).Any(i => i.Id == attack.WeaponId && i.OwnerCharacterId == actor && i.Ammunition > 0)) return Result<bool>.Fail("combat_ammunition_unavailable");
        }
        return Result<bool>.Success(true);
    }
    public static Result<bool> Attack(CampaignState state, Encounter encounter, ActionPlan plan, bool reaction = false, bool ignoreRange = false)
    {
        var actor = encounter.Participants.FirstOrDefault(p => p.Profile.CharacterId == plan.ActorId); var target = encounter.Participants.FirstOrDefault(p => p.Profile.CharacterId == plan.TargetId);
        if (actor is null || target is null || plan.ActorId == plan.TargetId) return Result<bool>.Fail("invalid_combat_target");
        var attack = actor.Profile.Attacks.FirstOrDefault(a => a.Id == plan.AttackId); if (attack is null) return Result<bool>.Fail("combat_attack_unavailable");
        var sheet = Sheet(state, plan.ActorId); var victim = Sheet(state, target.Profile.CharacterId);
        actor = TrwanieRules.Effective(sheet, actor); target = TrwanieRules.Effective(victim, target);
        if (attack.Strahl is not null)
        {
            if (plan.Counter || reaction && (!plan.StrahlReaction || CombatMath.Mastery(sheet, attack.MasteryId) != 5)) return Result<bool>.Fail("strahl_main_action_required");
            if (plan.StrahlReaction && !StrahlMasterRules.Perceived(state, encounter, plan.ActorId, target.Profile.CharacterId, plan.OpportunityPosition))
                return Result<bool>.Fail("combat_action_impossible");
            var bound = StrahlRules.Bind(state, plan.ActorId, attack, encounter);
            if (!bound.IsSuccess) return Result<bool>.Fail(bound.Error!);
            attack = bound.Value!;
            if (sheet.Resources?.Health?.Frozen == true) return Result<bool>.Fail("strahl_blocked_while_frozen");
        }
        if (!Living(sheet) || victim.Resources?.Health?.Life is LifeState.Dead or LifeState.Unrecorded || !CombatMath.Available(sheet, attack.Attribute)
            || attack.RequiresBody && Restricted(actor, ActionRestriction.Body) || attack.RequiresSpeech && Restricted(actor, ActionRestriction.Speech)
            || (attack.RequiredRegions ?? []).Any(id => !(actor.Anatomy ?? []).Any(r => r.Id == id && r.Functional))) return Result<bool>.Fail("combat_action_impossible");
        if (!reaction)
        {
            if (encounter.Turn?.CharacterId != plan.ActorId) return Result<bool>.Fail("not_your_turn");
            var follow = FollowStrikes.Validate(state, encounter, plan, attack); if (!follow.IsSuccess) return follow;
            var cost = Cost(encounter.Turn, actor, PerkRules.Cost(state, plan, attack), attack.RequiresBody); if (!cost.IsSuccess && !ConventionalMasteryRules.FollowUp(encounter.Turn, actor, attack)) return cost;
        }
        else if (plan.Follow != FollowStrike.None) return Result<bool>.Fail("follow_strike_unavailable");
        var perk = PerkRules.ValidateDeclared(state, encounter, plan, attack, reaction); if (!perk.IsSuccess) return perk;
        var cyber = CyberneticsCombat.ValidateStrike(state, encounter, plan, attack); if (!cyber.IsSuccess) return cyber;
        var heavy = CombatTalents.ValidateHeavy(state, encounter, plan, attack, reaction); if (!heavy.IsSuccess) return heavy;
        if (BlastRules.AreaOnly(state, attack)) return Result<bool>.Fail("weapon_requires_area");
        // A segunda metade da rajada é o mesmo disparo.
        var ready = Weaponry(state, encounter, plan.ActorId, plan.Follow == FollowStrike.BurstSecond ? attack with { RequiresAmmunition = false } : attack); if (!ready.IsSuccess) return ready;
        if (!ignoreRange && !ArenaRules.Attached(state, encounter) && CombatMath.Distance(actor.Profile.Position, plan.OpportunityPosition ?? target.Profile.Position) > attack.ReachMetres) return Result<bool>.Fail("combat_target_out_of_range");
        if (plan.RegionId is { } region && !(target.Anatomy ?? []).Any(r => r.Id == region)) return Result<bool>.Fail("invalid_anatomy_region");
        if (!ignoreRange && ArenaRules.Attached(state, encounter)) { var spatial = SpatialCombat.Attack(state, encounter, plan, attack); if (!spatial.IsSuccess) return spatial; }
        if (attack.Strahl is not null)
        {
            var payment = StrahlRules.Prepare(sheet, attack, actor.CrimsonRounds > 0, state.Timeline?.Seconds ?? 0, TalentExecutorRules.ExecutableRevisions(state), plan.StrahlAmplified, state);
            if (!payment.IsSuccess) return Result<bool>.Fail(payment.Error!);
        }
        else
        {
            var payment = Payment(sheet, attack.EnergyPolicyIds, actor.CrimsonRounds > 0, state);
            if (!payment.IsSuccess) return Result<bool>.Fail(payment.Error!);
        }
        if (plan.StrahlAmplified && attack.Strahl is null) return Result<bool>.Fail("invalid_strahl_choice");
        if (plan.PaymentApproval is not null && plan.PaymentApproval != PaymentFingerprint(sheet, attack, actor.CrimsonRounds > 0, state, plan.StrahlAmplified)) return Result<bool>.Fail("combat_cost_changed");
        return Result<bool>.Success(true);
    }
}
