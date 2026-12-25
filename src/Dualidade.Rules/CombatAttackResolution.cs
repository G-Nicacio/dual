using Dualidade.Domain;

namespace Dualidade.Rules;

public static class CombatAttackResolution
{
    public static bool CanReact(CombatSession s, Participant p) => CombatValidation.Living(s.Sheet(p.Profile.CharacterId))
        && !CombatValidation.Restricted(TrwanieRules.Effective(s.Sheet(p.Profile.CharacterId), p), ActionRestriction.Reaction | ActionRestriction.Body) && p.ReactionsUsed < p.Profile.ReactionCapacity;
    public static Result<bool> ValidateDefense(CampaignState state, Encounter e, PendingResolution pending, DefenseChoice choice)
    {
        if (choice == DefenseChoice.None) return Result<bool>.Success(true);
        if (pending.RacialResponse is { Kind: RacialCapabilityKind.Bastion } guard && (guard.ActorId == pending.ReactorId || choice is not DefenseChoice.Dodge)) return Result<bool>.Fail("racial_absorption_order_requires_arbitration");
        if (pending.VoxReactionUsed || pending.TrwanieReactionUsed) return Result<bool>.Fail("combat_reaction_unavailable");
        var attack = CombatValidation.Participant(e, pending.Plan.ActorId).Profile.Attacks.Single(a => a.Id == pending.Plan.AttackId);
        return ValidateDefenseForAttack(state, e, pending, choice, attack);
    }
    internal static Result<bool> ValidateDefenseForAttack(CampaignState state, Encounter e, PendingResolution pending, DefenseChoice choice, CombatAttack attack)
    {
        if (choice == DefenseChoice.None) return Result<bool>.Success(true);
        if (pending.VoxReactionUsed || pending.TrwanieReactionUsed) return Result<bool>.Fail("combat_reaction_unavailable");
        var p = CombatValidation.Participant(e, pending.ReactorId); var sheet = CombatValidation.Sheet(state, pending.ReactorId);
        p = TrwanieRules.Effective(sheet, p);
        if (!CombatValidation.Living(sheet) || CombatValidation.Restricted(p, ActionRestriction.Reaction | ActionRestriction.Body) || p.ReactionsUsed >= p.Profile.ReactionCapacity) return Result<bool>.Fail("combat_reaction_unavailable");
        if (choice == DefenseChoice.Dodge && !CombatMath.Available(sheet, AttributeKind.Speed)
            || choice is DefenseChoice.Block or DefenseChoice.HalfBlock && !CombatMath.Available(sheet, AttributeKind.Constitution)
            || choice == DefenseChoice.Parry && !CombatMath.Available(sheet, AttributeKind.Precision)) return Result<bool>.Fail("combat_action_impossible");
        if (choice == DefenseChoice.Parry && (!attack.ParryCompatible || !attack.Melee || !(p.Conditions ?? []).Any(c => c.DefinitionId == "stance"))) return Result<bool>.Fail("parry_requires_stance");
        if (choice == DefenseChoice.Parry && p.Profile.CounterAttackId is null) return Result<bool>.Fail("combat_counter_definition_required");
        if (choice == DefenseChoice.HalfBlock && (!p.Profile.ShieldMasterHalfBlock || !CombatValidation.ShieldAvailable(state, p.Profile))) return Result<bool>.Fail("combat_defense_unavailable");
        return choice is DefenseChoice.Dodge or DefenseChoice.Block or DefenseChoice.Parry or DefenseChoice.HalfBlock ? Result<bool>.Success(true) : Result<bool>.Fail("invalid_combat_defense");
    }
    public static DefenseValues Defenses(CombatSession s, Guid target, Guid? actor = null, bool ignoreCover = false)
    {
        var p = s.Participant(target); var profile = p.Profile;
        var zero = (s.State.Assets?.Properties ?? []).Any(property => property.EntityKind == EntityKind.Character && property.EntityId == target.ToString()
            && property.DefinitionKey == "armor-class" && (s.State.Assets?.Conquests ?? []).Any(c => c.PropertyId == property.Id)
            && PropertyRules.Read(s.State, property)?.Number == 0);
        var armor = CombatValidation.Equipment(s.State, target, profile.ArmorId, ItemKind.Armor).IsSuccess ? profile.Armor : ArmorKind.None;
        var shield = CombatValidation.ShieldAvailable(s.State, profile);
        return CombatMath.Defense(s.Sheet(target), armor, profile.DefenseBonus + (!ignoreCover && actor is { } attacker ? SpatialCombat.Cover(s.State, s.Encounter, attacker, target) : 0), shield ? profile.BlockBonus : 0, profile.ParryBonus, zero, ReviewedStarterTalents.Bonuses(s.State, s.Sheet(target)));
    }
    private static decimal RegionPenalty(string? id) => id is null ? 0 : id.Contains("head", StringComparison.OrdinalIgnoreCase) || id.Contains("hand", StringComparison.OrdinalIgnoreCase) || id.Contains("foot", StringComparison.OrdinalIgnoreCase) ? -5 : id.Contains("torso", StringComparison.OrdinalIgnoreCase) ? -1 : -3;
    public static void Resolve(CombatSession s, ActionPlan plan, DefenseChoice defense, bool authorizeFirstEcho = false, bool opportunity = false)
    {
        s.Require(CombatValidation.Attack(s.State, s.Encounter, plan, plan.Counter || opportunity,
            ignoreRange: s.Encounter.Pending?.RacialResponse is { Kind: RacialCapabilityKind.Przeskok, Evaded: true }));
        var actor = s.Participant(plan.ActorId); var targetId = plan.TargetId!.Value;
        if (!plan.Counter && !opportunity) s.Require(ValidateDefense(s.State, s.Encounter, new(plan, targetId, "attack"), defense));
        var attack = actor.Profile.Attacks.Single(a => a.Id == plan.AttackId); var before = s.Sheet(plan.ActorId);
        EnergyUseOutcome? strahl = null;
        if (attack.Strahl is not null)
        {
            var bound = StrahlRules.Bind(s.State, plan.ActorId, attack, s.Encounter);
            if (!bound.IsSuccess) throw new InvalidOperationException(bound.Error);
            attack = bound.Value!;
            var prepared = StrahlRules.Prepare(before, attack, actor.CrimsonRounds > 0, s.Time, TalentExecutorRules.ExecutableRevisions(s.State), plan.StrahlAmplified);
            if (!prepared.IsSuccess) throw new InvalidOperationException(prepared.Error);
            strahl = prepared.Value!;
        }
        var payment = strahl is null ? CombatValidation.Payment(before, attack.EnergyPolicyIds, actor.CrimsonRounds > 0, s.State)
            : Result<SheetState>.Success(strahl.Sheet);
        if (!payment.IsSuccess) throw new InvalidOperationException(payment.Error);
        s.SetSheet(plan.ActorId, payment.Value!);
        if (strahl is not null) s.Event("strahl_energy_committed", plan.ActorId, message: $"Energy comprometida: {strahl.OwnCost}; sacrifício: {strahl.VitalCost}.");
        if (attack.RequiresAmmunition)
        {
            if (attack.AmmunitionItemId is { } ammunition) s.ApplyAsset(new(AssetAction.ConsumeItem, Id: ammunition, Reason: "Munição de ataque confirmado"));
            else s.State = s.State with { Assets = s.State.Assets! with { Items = s.State.Assets!.Items!.Select(i => i.Id == attack.WeaponId ? i with { Ammunition = i.Ammunition - 1, History = [.. i.History ?? [], "Disparo confirmado em combate"] } : i).ToArray() } };
        }
        if (!plan.Counter && !opportunity) s.Spend(attack.Cost);
        if (s.Encounter.Pending?.RacialResponse is { Kind: RacialCapabilityKind.Przeskok, Evaded: true })
        {
            // A ação validamente declarada foi evitada por uma reação: compromisso
            // normal, sem rolar um acerto agora impossível nem restaurar a ação.
            s.Event("attack_evaded", plan.ActorId, message: "Ataque evitado pelo deslocamento defensivo; compromisso preservado.");
            if (strahl is not null)
            {
                var settled = StrahlRules.Settle(s.Sheet(plan.ActorId), strahl.VitalCost, plan.Id, s.Time);
                if (!settled.IsSuccess) throw new InvalidOperationException(settled.Error); s.SetSheet(plan.ActorId, settled.Value!);
                s.Event("strahl_vital_settled", plan.ActorId);
            }
            return;
        }
        ResolvePaidImpact(s, plan, defense, attack, before, payment.Value!, strahl,
            strahl is null ? null : StrahlTalentRules.Benefits(s.State, s.Encounter, plan), authorizeFirstEcho, opportunity);
    }
    // Chamador já validou ação, pagamento e defesa. Compartilhado pelo candidato de salva;
    // esta fronteira não cobra Energy, ação ou DM04 novamente por impacto.
    internal static CombatImpactCandidate? ResolvePaidImpact(CombatSession s, ActionPlan plan, DefenseChoice defense, CombatAttack attack,
        SheetState before, SheetState paid, EnergyUseOutcome? strahl, StrahlBenefits? benefits,
        bool authorizeFirstEcho = false, bool opportunity = false, PinnedAttackRoll? pinnedRoll = null, Guid? reflector = null)
    {
        var actor = s.Participant(plan.ActorId); var targetId = plan.TargetId!.Value; var target = s.Participant(targetId);
        if (CombatEquipmentRules.MaterializedSource(s.State, attack) is not null) attack = attack with { Type = DamageType.Radiant, Recovery = RecoveryOrigin.Divine };
        if (defense != DefenseChoice.None) s.SetParticipant(targetId, p => p with { ReactionsUsed = checked(p.ReactionsUsed + 1) });
        var rollStart = s.Dice.Rolls.Count; var natural = pinnedRoll?.Natural ?? s.Dice.Draw(20);
        var actorSheet = s.Sheet(plan.ActorId); var rank = attack.MasteryRank;
        var penalty = attack.Attribute <= AttributeKind.Precision ? (actor.Conditions ?? []).Sum(c => c.PhysicalPenalty) : 0;
        var aimedPenalty = RegionPenalty(plan.RegionId);
        var advantageBonus = actor.HelpedBy is null ? 0 : 3;
        if (target.FeintedBy == plan.ActorId) advantageBonus += 3;
        var prone = (target.Conditions ?? []).Any(c => c.DefinitionId == "prone") ? attack.Melee ? 2 : -2 : 0;
        var riposte = plan.Counter && !opportunity ? ReviewedRiposte.Accuracy(s.State, actorSheet) : 0;
        var total = CombatMath.AttackTotal(natural, CombatMath.Mod(actorSheet, attack.Attribute), rank, attack.AccuracyBonus,
            (benefits?.AccuracyBonus ?? 0) + riposte, penalty, aimedPenalty, advantageBonus, prone);
        if (pinnedRoll is not null) total = pinnedRoll.Total;
        if (pinnedRoll is null && RacialReflectionRules.TryReflect(s, plan, attack, before, paid, new(natural, total), strahl, benefits)) return null;
        var defenses = Defenses(s, targetId, reflector ?? plan.ActorId, benefits?.IgnoresCover == true);
        var (hit, critical) = CombatMath.AttackOutcome(natural, total, defenses, defense, actor.CrimsonRounds > 0);
        var ownPolicies = (attack.EnergyPolicyIds ?? []).Select(id => before.Resources!.Policies!.Single(p => p.Id == id)).ToArray();
        var ownMaterialized = CombatEquipmentRules.MaterializedSource(s.State, attack)?.CreatorId == plan.ActorId;
        var eligible = critical && (attack.EchoEligible || ownMaterialized) && !attack.Area && actor.Profile.MortalPlane
            && (ownMaterialized || ownPolicies.Length > 0 && ownPolicies.All(p => p.Origin == EnergyOrigin.Own && p.EcoEligible && p.Category is EnergyCategory.Conventional or EnergyCategory.Relic));
        int? echoDie = null; var first = before.Secrets.Access?.FirstEcho != true;
        var echo = eligible && (first ? authorizeFirstEcho : (echoDie = s.Dice.Draw(4)) == 4);
        if (echo)
        {
            var derived = EnergyRules.Derive(before).Value!;
            var ownPaid = before.CurrentEnergy!.Value - paid.CurrentEnergy!.Value;
            var recalculated = ownPolicies.Sum(p => EnergyRules.Cost(p with { ControlOverride = 1 }, derived, EnergyRules.OverloadFor(before.Resources!, p)));
            var updated = s.Sheet(plan.ActorId);
            // Read the category before recording the first Echo; legacy baseline must not advance twice.
            if (first) updated = EnergyRules.FirstEchoControl(updated);
            updated = updated with
            {
                CurrentEnergy = Math.Min(derived.Reserve, updated.CurrentEnergy!.Value + Math.Max(0, ownPaid - recalculated)),
                Secrets = updated.Secrets with { Access = (updated.Secrets.Access ?? new()) with { FirstEcho = true } }
            };
            s.SetSheet(plan.ActorId, updated); s.SetParticipant(plan.ActorId, p => p with { CrimsonRounds = 3 });
            if (!updated.Resources!.Health!.Frozen)
                s.Encounter = s.Encounter with
                {
                    Recoveries = [.. (s.Encounter.Recoveries ?? []).Where(r => r.CharacterId != plan.ActorId || r.Source != "crimson"),
                    new(plan.Id + ":crimson", plan.ActorId, Numbers.Floor(.1m * SheetRules.HpMaximum(updated)), "crimson")]
                };
        }
        CombatImpactCandidate? impact = null;
        DamageResolution? resolved = null; decimal applied = 0, excess = 0; string? region = plan.RegionId; var protectedAnatomy = false;
        var deferredAnatomy = new List<DeferredAnatomy>();
        if (hit)
        {
            decimal diceTotal = 0;
            foreach (var term in attack.Dice) for (var n = 0; n < term.Count; n++) diceTotal = checked(diceTotal + s.Dice.Draw(term.Sides));
            var components = (attack.FixedDamage ?? []).ToList();
            if (benefits is not null) components = [new(DamageType.Cursed, benefits.GrossDamage)];
            if (attack.Dice.Length > 0) components.Add(CombatMath.AttackDiceDamage(attack, diceTotal, CombatMath.Attribute(actorSheet, attack.Attribute)));
            if (echo) components = components.Select(c => c with { Type = DamageType.Primordial }).ToList();
            var mitigation = HartowanieCombatRules.RequireMitigations(s, targetId, components.Any(c => c.Direct)).ToList();
            if (target.Profile.ArmorId is { } armorId && CombatValidation.Equipment(s.State, targetId, armorId, ItemKind.Armor).IsSuccess)
            {
                var armor = s.State.Assets!.Items!.Single(i => i.Id == armorId); var model = s.State.Assets.Catalog!.Items!.Single(m => m.Id == armor.ModelId && m.Version == armor.ModelVersion);
                if (model.Defense is { } d) mitigation.Add(new("armor:" + armorId, model.Source, d.MitigationFraction));
            }
            var result = BastionImpactRules.Resolve(s, targetId, components.ToArray(), target.Profile.Traits ?? [], mitigation.ToArray(), SheetRules.HpMaximum(s.Sheet(targetId)),
                total, defense == DefenseChoice.Block ? defenses.Block : null, defense == DefenseChoice.HalfBlock,
                critical ? CombatMath.CriticalMultiplier(actorSheet.Level, echo, target.Profile.CriticalExtraResistance) : 1, impactId: plan.Id);
            if (!result.IsSuccess) throw new InvalidOperationException(result.Error); resolved = result.Value!;
            if (attack.AnatomyCompatible && resolved.Final > 0 && (target.Anatomy?.Length ?? 0) > 0)
            {
                region ??= RandomRegion(s.Dice.Draw(20), target.Anatomy!);
                if (target.Profile.AnatomyProtection && target.Anatomy!.Any(r => r.Functional) && CombatValidation.Living(s.Sheet(targetId)) && !CombatValidation.Restricted(target, ActionRestriction.Body) && CombatMath.Available(s.Sheet(targetId), AttributeKind.Speed))
                {
                    var protection = s.Dice.Draw(20) + CombatMath.Mod(s.Sheet(targetId), AttributeKind.Speed) + CombatMath.Skill(s.Sheet(targetId), "reflexes");
                    if (protection > total - aimedPenalty)
                    {
                        var replacement = target.Anatomy!.FirstOrDefault(r => r.Functional && r.Id != region);
                        if (replacement is not null) { protectedAnatomy = true; if (attack.PenetratesProtection) Injury(s, targetId, region, resolved.Final, plan.RegionId is not null, deferredAnatomy); region = replacement.Id; }
                    }
                }
                Injury(s, targetId, region, resolved.Final, plan.RegionId is not null, deferredAnatomy);
            }
            impact = ApplyImpact(s, targetId, resolved, plan.Id, critical, new(CharacterId: plan.ActorId,
                DefinitionId: attack.Strahl?.Id, DefinitionVersion: attack.Strahl?.Version,
                Nature: attack.Strahl is not null ? DamageSourceNature.Demonic : CombatEquipmentRules.MaterializedSource(s.State, attack) is not null ? DamageSourceNature.Divine : DamageSourceNature.Unspecified, Recovery: attack.Recovery, ReflectorId: reflector), deferredAnatomy.ToArray());
            (applied, excess) = (impact?.Applied ?? 0, impact?.Overkill ?? 0);
            foreach (var condition in attack.OnHitConditions ?? []) s.AddCondition(targetId, condition with { Id = plan.Id + ":" + condition.Id, SourceCharacter = plan.ActorId });
        }
        s.SetParticipant(plan.ActorId, p => p with { HelpedBy = null }); s.SetParticipant(targetId, p => p with { FeintedBy = p.FeintedBy == plan.ActorId ? null : p.FeintedBy });
        s.Event(s.Encounter.RegenerationWindow?.ImpactId == plan.Id ? "attack_awaits_regeneration" : plan.Counter ? "counter_attack" : opportunity ? "opportunity_attack" : "attack", reflector ?? plan.ActorId, targetId, s.Encounter.RegenerationWindow?.ImpactId == plan.Id ? "Ataque acertou; impacto aguarda a decisão de regeneração." : hit ? "Ataque acertou." : "Ataque não acertou.",
            new(0, s.CommandId, s.Time, "attack", Rolls: s.Dice.Rolls.Skip(rollStart).ToArray(), Natural: natural, AttackTotal: total, Hit: hit, Critical: critical,
                Echo: echo, EchoDie: echoDie, Damage: resolved, Effective: applied, Overkill: excess, RegionId: region, AnatomyProtected: protectedAnatomy));
        if (strahl is not null)
        {
            var settled = StrahlRules.Settle(s.Sheet(plan.ActorId), strahl.VitalCost, plan.Id, s.Time);
            if (!settled.IsSuccess) throw new InvalidOperationException(settled.Error);
            s.SetSheet(plan.ActorId, settled.Value!);
            s.Event("strahl_vital_settled", plan.ActorId, message: $"Sacrifício liquidado: {strahl.VitalCost}; estado: {settled.Value!.Resources!.Health!.Life}.");
        }
        Wear(s, plan.ActorId, attack.WeaponId, actorSheet.Level);
        if (defense is DefenseChoice.Block or DefenseChoice.HalfBlock && target.Profile.ShieldId is { } shield && CombatValidation.ShieldAvailable(s.State, target.Profile))
            WearDefensive(s, targetId, shield, ItemKind.Shield, actorSheet.Level * (total > defenses.Block && defense != DefenseChoice.HalfBlock ? 2 : 1) * (target.Profile.ShieldExpert ? .5m : 1));
        if (hit && (applied > 0 || impact?.Deferred == true)) WearDefensive(s, targetId, target.Profile.ArmorId, ItemKind.Armor, actorSheet.Level);
        if (defense == DefenseChoice.Parry && !hit && !plan.Counter && natural != 20 && target.Profile.CounterAttackId is { } counter)
        {
            var counterPlan = new ActionPlan(plan.Id + ":counter", targetId, plan.ActorId, counter, Counter: true);
            if (CombatValidation.Attack(s.State, s.Encounter, counterPlan, true).IsSuccess) Resolve(s, counterPlan, DefenseChoice.None);
            else s.Event("counter_unavailable", targetId, plan.ActorId, "Contra-ataque impossível no estado atual; nenhuma rolagem adicional.");
        }
        return impact;
    }
    private static string RandomRegion(int value, AnatomyRegion[] anatomy)
    {
        var preferred = value <= 2 ? "head" : value <= 6 ? "torso" : value <= 10 ? "abdomen" : value <= 12 ? "right-arm" : value <= 14 ? "left-arm" : value <= 17 ? "right-leg" : "left-leg";
        return anatomy.FirstOrDefault(r => r.Id == preferred)?.Id ?? anatomy[(value - 1) % anatomy.Length].Id;
    }
    private static void Injury(CombatSession s, Guid target, string? region, decimal damage, bool aimed, List<DeferredAnatomy> deferred)
    {
        var max = SheetRules.HpMaximum(s.Sheet(target)); if (region is null || damage <= max * (aimed ? .25m : .5m)) return;
        var severity = damage > max ? 3 : damage > max * .75m ? 2 : 1;
        if (s.Sheet(target).Resources!.Health!.Frozen) { deferred.Add(new(region, severity, aimed, max)); return; }
        s.SetParticipant(target, p => p with { Anatomy = (p.Anatomy ?? []).Select(r => r.Id == region ? r with { Severity = Math.Max(r.Severity, severity), Functional = r.Functional && severity < 2 } : r).ToArray() });
        var result = HealthRules.Apply(s.Sheet(target), new(HealthAction.RecordInjury, Injury: new("combat:" + region, region, severity == 3 ? "destruída" : severity == 2 ? "incapacitada" : "comprometida")), "injury", s.Time);
        if (!result.IsSuccess) throw new InvalidOperationException(result.Error); s.SetSheet(target, result.Value!);
    }
    public static (decimal Applied, decimal Excess) ApplyDamage(CombatSession s, Guid target, DamageResolution damage, string id, bool critical = false, DamageComponentSource? source = null)
    {
        var impact = ApplyImpact(s, target, damage, id, critical, source);
        return (impact?.Applied ?? 0, impact?.Overkill ?? 0);
    }
    private static CombatImpactCandidate? ApplyImpact(CombatSession s, Guid target, DamageResolution damage, string id, bool critical, DamageComponentSource? source, DeferredAnatomy[]? anatomy = null)
    {
        if (damage.Final <= 0) return null;
        var sources = source is null ? null : damage.Components.Select(_ => (DamageComponentSource?)source).ToArray();
        if (RegenerationCombatRules.TryExpert(s, target, damage, id, critical, sources))
            return new(s.Sheet(target), id, s.Time, 0, 0, damage.Components.Select((c, i) => new AppliedImpactComponent(c, 0, sources?[i], true)).ToArray(), true);
        var result = CombatImpactRules.ApplyResolved(s.Sheet(target), damage, id, s.Time, critical, sources, anatomy, campaign: s.State);
        if (!result.IsSuccess) throw new InvalidOperationException(result.Error);
        var candidate = result.Value!;
        s.SetSheet(target, candidate.Sheet);
        return candidate;
    }
    private static void WearDefensive(CombatSession s, Guid owner, string? itemId, ItemKind kind, decimal amount) =>
        Wear(s, owner, itemId, amount * ReviewedDefensiveWear.Factor(s.State, s.Sheet(owner), owner, itemId, kind));

    public static void Wear(CombatSession s, Guid owner, string? itemId, decimal amount)
    {
        if (itemId is null || amount <= 0 || !(s.State.Assets?.Items ?? []).Any(i => i.Id == itemId && i.OwnerCharacterId == owner && !InventoryRules.IsDestroyed(i))) return;
        s.ApplyAsset(new(AssetAction.WearItem, Id: itemId, Amount: amount, Reason: "Desgaste relevante de combate"));
    }
}
