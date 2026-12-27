using Dualidade.Domain;

namespace Dualidade.Rules;

public static class CombatAttackResolution
{
    public static bool CanReact(CombatSession s, Participant p) => CombatValidation.Living(s.Sheet(p.Profile.CharacterId))
        && !CombatValidation.Restricted(TrwanieRules.Effective(s.Sheet(p.Profile.CharacterId), p), ActionRestriction.Reaction | ActionRestriction.Body) && p.ReactionsUsed < p.ReactionLimit;
    public static Result<bool> ValidateDefense(CampaignState state, Encounter e, PendingResolution pending, DefenseChoice choice)
    {
        if (choice == DefenseChoice.None) return Result<bool>.Success(true);
        // Já tem quem bloqueie por ele: resta ao alvo só aceitar.
        if (pending.Plan.Guardian is not null) return Result<bool>.Fail("combat_defense_unavailable");
        if (pending.RacialResponse is { Kind: RacialCapabilityKind.Bastion } guard && (guard.ActorId == pending.ReactorId || choice is not DefenseChoice.Dodge)) return Result<bool>.Fail("racial_absorption_order_requires_arbitration");
        if (pending.VoxReactionUsed || pending.TrwanieReactionUsed) return Result<bool>.Fail("combat_reaction_unavailable");
        var attack = CombatValidation.Participant(e, pending.Plan.ActorId).Profile.Attacks.Single(a => a.Id == pending.Plan.AttackId);
        return ValidateDefenseForAttack(state, e, pending, choice, attack);
    }
    internal static Result<bool> ValidateDefenseForAttack(CampaignState state, Encounter e, PendingResolution pending, DefenseChoice choice, CombatAttack attack)
    {
        if (choice == DefenseChoice.None) return Result<bool>.Success(true);
        if (pending.VoxReactionUsed || pending.TrwanieReactionUsed || pending.Plan.Unanswered) return Result<bool>.Fail("combat_reaction_unavailable");
        var p = CombatValidation.Participant(e, pending.ReactorId); var sheet = CombatValidation.Sheet(state, pending.ReactorId);
        p = TrwanieRules.Effective(sheet, p);
        if (!CombatValidation.Living(sheet) || CombatValidation.Restricted(p, ActionRestriction.Reaction | ActionRestriction.Body) || p.ReactionsUsed >= p.ReactionLimit) return Result<bool>.Fail("combat_reaction_unavailable");
        if (choice == DefenseChoice.Dodge && !CombatMath.Available(sheet, AttributeKind.Speed)
            || choice is DefenseChoice.Block or DefenseChoice.HalfBlock && !CombatMath.Available(sheet, AttributeKind.Constitution)
            || choice == DefenseChoice.Parry && !CombatMath.Available(sheet, AttributeKind.Precision)) return Result<bool>.Fail("combat_action_impossible");
        if (choice == DefenseChoice.Parry && (!attack.ParryCompatible || !attack.Melee || !(p.Conditions ?? []).Any(c => c.DefinitionId == "stance"))) return Result<bool>.Fail("parry_requires_stance");
        if (choice == DefenseChoice.Parry && p.Profile.CounterAttackId is null) return Result<bool>.Fail("combat_counter_definition_required");
        if (choice == DefenseChoice.HalfBlock && (!p.Profile.ShieldMasterHalfBlock || !CombatValidation.ShieldAvailable(state, p.Profile))) return Result<bool>.Fail("combat_defense_unavailable");
        return choice is DefenseChoice.Dodge or DefenseChoice.Block or DefenseChoice.Parry or DefenseChoice.HalfBlock ? Result<bool>.Success(true) : Result<bool>.Fail("invalid_combat_defense");
    }
    public static DefenseValues Defenses(CombatSession s, Guid target, Guid? actor = null, bool ignoreCover = false, PhysicalForm? incoming = null, bool opportunity = false)
    {
        var p = s.Participant(target); var profile = p.Profile;
        var zero = (s.State.Assets?.Properties ?? []).Any(property => property.EntityKind == EntityKind.Character && property.EntityId == target.ToString()
            && property.DefinitionKey == "armor-class" && (s.State.Assets?.Conquests ?? []).Any(c => c.PropertyId == property.Id)
            && PropertyRules.Read(s.State, property)?.Number == 0);
        var armor = CombatValidation.Equipment(s.State, target, profile.ArmorId, ItemKind.Armor).IsSuccess ? profile.Armor : ArmorKind.None;
        var equipment = ItemMechanicsRules.Defense(s.State, s.Sheet(target), profile, incoming); armor = equipment.Armor ?? armor;
        var shield = CombatValidation.ShieldAvailable(s.State, profile);
        return CombatMath.Defense(s.Sheet(target), armor, profile.DefenseBonus + equipment.Passive + CyberneticsCombat.Defense(s.State, s.Encounter, target) + CombatTalents.PassiveGuard(p) + RacialTalents.Instinct(s.State, s.Sheet(target)) + (opportunity ? ConventionalMasteryRules.OpportunityDefense(s.State, profile) : 0) + (!ignoreCover && actor is { } attacker ? SpatialCombat.Cover(s.State, s.Encounter, attacker, target) : 0), (shield ? profile.BlockBonus : 0) + equipment.Block, profile.ParryBonus + equipment.Parry + FollowStrikes.DualGuard(s, p), zero, ReviewedStarterTalents.Bonuses(s.State, s.Sheet(target)));
    }
    private static decimal RegionPenalty(string? id) => id is null ? 0 : id.Contains("head", StringComparison.OrdinalIgnoreCase) || id.Contains("hand", StringComparison.OrdinalIgnoreCase) || id.Contains("foot", StringComparison.OrdinalIgnoreCase) ? -5 : id.Contains("torso", StringComparison.OrdinalIgnoreCase) ? -1 : -3;
    internal static void Load(CombatSession s, CombatAttack attack)
    {
        if (!attack.RequiresAmmunition) return;
        if (attack.AmmunitionItemId is { } ammunition) s.ApplyAsset(new(AssetAction.ConsumeItem, Id: ammunition, Reason: "Munição de ataque confirmado"));
        else s.State = s.State with { Assets = s.State.Assets! with { Items = s.State.Assets!.Items!.Select(i => i.Id == attack.WeaponId ? i with { Ammunition = i.Ammunition - 1, History = [.. i.History ?? [], "Disparo confirmado em combate"] } : i).ToArray() } };
    }
    public static void Resolve(CombatSession s, ActionPlan plan, DefenseChoice defense, bool authorizeFirstEcho = false, bool opportunity = false, bool parried = false, Position3? step = null)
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
            var prepared = StrahlRules.Prepare(before, attack, actor.CrimsonRounds > 0, s.Time, TalentExecutorRules.ExecutableRevisions(s.State), plan.StrahlAmplified, s.State);
            if (!prepared.IsSuccess) throw new InvalidOperationException(prepared.Error);
            strahl = prepared.Value!;
        }
        var payment = strahl is null ? CombatValidation.Payment(before, attack.EnergyPolicyIds, actor.CrimsonRounds > 0, s.State)
            : Result<SheetState>.Success(strahl.Sheet);
        if (!payment.IsSuccess) throw new InvalidOperationException(payment.Error);
        s.SetSheet(plan.ActorId, payment.Value!);
        if (strahl is not null) s.Event("strahl_energy_committed", plan.ActorId, message: $"Energy comprometida: {strahl.OwnCost}; sacrifício: {strahl.VitalCost}.");
        attack = ItemMechanicsRules.Chamber(s.State, attack); if (plan.Follow != FollowStrike.BurstSecond) Load(s, attack);
        CyberneticsCombat.PayStrike(s, plan, attack);
        if (!plan.Counter && !opportunity && !FollowStrikes.Pay(s, plan) && !PerkRules.Pay(s, plan, attack)) ConventionalMasteryRules.Spend(s, plan.ActorId, attack);
        MasteryLearningAwards.Exchange(s, plan, attack, defense);
        CombatTalents.Commit(s, plan, attack, opportunity);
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
            strahl is null ? null : StrahlTalentRules.Benefits(s.State, s.Encounter, plan), authorizeFirstEcho, opportunity, parried: parried, step: step);
    }
    // Chamador já validou ação, pagamento e defesa. Compartilhado pelo candidato de salva;
    // esta fronteira não cobra Energy, ação ou DM04 novamente por impacto.
    internal static CombatImpactCandidate? ResolvePaidImpact(CombatSession s, ActionPlan plan, DefenseChoice defense, CombatAttack attack,
        SheetState before, SheetState paid, EnergyUseOutcome? strahl, StrahlBenefits? benefits,
        bool authorizeFirstEcho = false, bool opportunity = false, PinnedAttackRoll? pinnedRoll = null, Guid? reflector = null, bool parried = false, Position3? step = null)
    {
        // Quem bloqueia no lugar do alvo já pagou a reação ao se oferecer.
        var guardian = defense == DefenseChoice.None ? plan.Guardian : null; if (guardian is not null) defense = DefenseChoice.Block; var bearer = guardian ?? plan.TargetId!.Value;
        var actor = s.Participant(plan.ActorId); var targetId = plan.TargetId!.Value; var target = s.Participant(targetId);
        if (CombatEquipmentRules.MaterializedSource(s.State, attack) is not null) attack = attack with { Type = DamageType.Radiant, Recovery = RecoveryOrigin.Divine };
        attack = ItemMechanicsRules.Geared(s.State, plan.ActorId, attack);
        var conventional = pinnedRoll is null && strahl is null && benefits is null && attack.Strahl is null;
        var talent = conventional ? CombatTalents.Before(s, plan, attack, defense, opportunity, parried) : new(WearFactor: 1);
        var follow = FollowStrikes.Before(s, plan, attack); talent = talent with { Accuracy = talent.Accuracy + follow.Accuracy, Dice = talent.Dice + follow.Dice };
        if (defense != DefenseChoice.None && guardian is null) s.SetParticipant(targetId, p => p with { ReactionsUsed = checked(p.ReactionsUsed + 1) });
        var rollStart = s.Dice.Rolls.Count; var natural = pinnedRoll?.Natural ?? s.Dice.Draw(20);
        var actorSheet = s.Sheet(plan.ActorId); var rank = attack.MasteryRank;
        var penalty = attack.Attribute <= AttributeKind.Precision ? (actor.Conditions ?? []).Sum(c => c.PhysicalPenalty) : 0;
        var perk = pinnedRoll is null && strahl is null ? PerkRules.Before(s, plan, attack, opportunity) : new();
        var cyber = pinnedRoll is null && strahl is null ? CyberneticsCombat.Strike(s, plan, attack) : new();
        var aimedPenalty = ConventionalMasteryRules.AimedPenalty(actor, attack, RegionPenalty(plan.RegionId)) * perk.AimedFactor * cyber.AimedFactor;
        var advantageBonus = actor.HelpedBy is null ? 0 : 3;
        if (target.FeintedBy == plan.ActorId) advantageBonus += Math.Max(3, (int)TalentEffects.Value(s.State, actorSheet, TalentEffectKind.FeintBonus));
        var prone = (target.Conditions ?? []).Any(c => c.DefinitionId == "prone") ? attack.Melee ? 2 : -2 : 0;
        var riposte = (parried && !opportunity ? ReviewedRiposte.Accuracy(s.State, actorSheet) : 0) + (reflector is null ? RacialTalents.Tracked(s, plan.ActorId, targetId) : 0);
        var shot = pinnedRoll is null && strahl is null && !plan.Counter && !opportunity ? MarksmanRules.Take(s, plan.ActorId, targetId, attack) : new();
        var situational = 0m;
        if (attack.AccuracyRules is not null || attack.MasteryRank >= ConventionalMasteryRules.Expert)
        {
            var distance = StrahlTalentRules.Distance(s.State, s.Encounter, plan.ActorId, targetId, plan.OpportunityPosition);
            var own = s.Encounter.Turn?.CharacterId == plan.ActorId && !plan.Counter && !opportunity;
            situational = ItemMechanicsRules.Accuracy(attack, distance, defense, opportunity, own && ItemMechanicsRules.Moved(s.State, s.Encounter, plan.ActorId), s.Encounter.Turn?.Struck != true, shot.Aimed) + ConventionalMasteryRules.Accuracy(attack, distance, opportunity) + ConventionalMasteryRules.BehindAccuracy(actor, target, attack);
        }
        if (s.Encounter.Turn is { Struck: false } turn && turn.CharacterId == plan.ActorId && !plan.Counter && !opportunity && ItemMechanicsRules.FavorsFirst(actor.Profile))
            s.Encounter = s.Encounter with { Turn = turn with { Struck = true } };
        var total = CombatMath.AttackTotal(natural, CombatMath.Mod(actorSheet, attack.Attribute), rank, attack.AccuracyBonus,
            (benefits?.AccuracyBonus ?? 0) + riposte + situational + shot.Accuracy + talent.Accuracy + perk.Accuracy + cyber.Accuracy, penalty, aimedPenalty, advantageBonus, prone);
        if (pinnedRoll is not null) total = pinnedRoll.Total;
        if (pinnedRoll is null && RacialReflectionRules.TryReflect(s, plan, attack, before, paid, new(natural, total), strahl, benefits)) return null;
        if (guardian is not null) MasteryLearningAwards.Guarded(s, guardian.Value);
        var defenses = Defenses(s, bearer, reflector ?? plan.ActorId, benefits?.IgnoresCover == true || shot.IgnoresCover, attack.Form, opportunity && !plan.Interruption);
        defenses = PerkRules.Defend(s, bearer, defense, defenses);
        if (pinnedRoll is null && GuardTalents.Supernatural(s.State, actorSheet, attack))
        {
            var again = GuardTalents.Retry(s, plan.ActorId, natural, CombatMath.AttackOutcome(natural, total, defenses, defense, actor.CrimsonRounds > 0).Hit, TalentEffectKind.SupernaturalRetry, "Execução calculada: o acerto da técnica foi rolado de novo.");
            (natural, total) = (again, total + again - natural);
        }
        var (hit, critical) = CombatMath.AttackOutcome(natural, total, defenses, defense, actor.CrimsonRounds > 0, ConventionalMasteryRules.CriticalMargin(actor, target, attack) + shot.Margin + talent.Margin + perk.Margin + cyber.Margin);
        // Garantido é o crítico, nunca o acerto: o natural continua o mesmo e quem errou continua errando.
        critical |= hit && cyber.Guaranteed;
        var ownPolicies = (attack.EnergyPolicyIds ?? []).Select(id => before.Resources!.Policies!.Single(p => p.Id == id)).ToArray();
        var ownMaterialized = CombatEquipmentRules.MaterializedSource(s.State, attack)?.CreatorId == plan.ActorId;
        var eligible = critical && (attack.EchoEligible || ownMaterialized) && !attack.Area && actor.Profile.MortalPlane
            && (ownMaterialized || ownPolicies.Length > 0 && ownPolicies.All(p => p.Origin == EnergyOrigin.Own && p.EcoEligible && p.Category is EnergyCategory.Conventional or EnergyCategory.Relic));
        int? echoDie = null; var first = before.Secrets.Access?.FirstEcho != true;
        var echo = eligible && (first ? authorizeFirstEcho : (echoDie = s.Dice.Draw(4)) == 4);
        if (echo)
        {
            var derived = EnergyRules.Derive(s.State, before).Value!;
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
        DamageResolution? resolved = null; decimal applied = 0, excess = 0; string? region = plan.RegionId;
        AnatomyProtectionWindow? wound = null; var protectable = false;
        if (hit)
        {
            attack = CombatTalents.With(attack, talent.Dice + CombatTalents.CriticalDice(s, plan.ActorId, attack, talent, critical));
            var diceTotal = DamageRerollRules.Roll(s, plan, attack, conventional);
            var components = (attack.FixedDamage ?? []).ToList();
            if (benefits is not null) components = [new(DamageType.Cursed, benefits.GrossDamage)];
            if (attack.Dice.Length > 0)
            {
                var weapon = CombatMath.AttackDiceDamage(attack, diceTotal, CombatMath.Attribute(actorSheet, attack.Attribute));
                var perkDamage = (strahl is null ? PerkRules.Damage(s, plan, attack, critical, opportunity) : 0) + talent.Damage;
                var boosted = cyber.Damage * (critical ? cyber.CriticalDamage : 1);
                components.Add(perkDamage == 0 && boosted == 1 && follow.Share == 1 && plan.Share is null ? weapon : weapon with { Amount = checked(weapon.Amount * (1 + perkDamage) * boosted * follow.Share * (plan.Share ?? 1)) });
            }
            components = Burn(components, attack);
            if (echo) components = components.Select(c => c with { Type = DamageType.Primordial }).ToList();
            var mitigation = HartowanieCombatRules.RequireMitigations(s, targetId, components.Any(c => c.Direct)).ToList();
            var penetration = perk.Pierce == 0 ? attack.ArmorPenetration : 1 - (1 - attack.ArmorPenetration) * (1 - perk.Pierce);
            var armor = ItemMechanicsRules.Armor(s.State, targetId, target.Profile.ArmorId, penetration);
            if (armor is not null) mitigation.Add(armor);
            mitigation.AddRange(PerkRules.Residual(s, bearer, attack, armor, defense, total, defenses.Block));
            mitigation.AddRange(CombatTalents.Residual(s, bearer, defense == DefenseChoice.HalfBlock || defense == DefenseChoice.Block && total <= defenses.Block));
            mitigation.AddRange(CombatTalents.Halve(s, targetId, plan, guardian is null && (defense == DefenseChoice.HalfBlock || defense == DefenseChoice.Block && total <= defenses.Block)));
            mitigation.AddRange(CyberneticsCombat.Residual(s.State, s.Encounter, targetId));
            var result = BastionImpactRules.Resolve(s, targetId, components.ToArray(), target.Profile.Traits ?? [], mitigation.ToArray(), SheetRules.HpMaximum(s.Sheet(targetId)),
                total, defense == DefenseChoice.Block ? defenses.Block : null, defense == DefenseChoice.HalfBlock,
                critical ? CombatMath.CriticalMultiplier(actorSheet.Level, echo, target.Profile.CriticalExtraResistance) : 1, impactId: plan.Id, blockPierce: talent.BlockPierce);
            if (!result.IsSuccess) throw new InvalidOperationException(result.Error); resolved = result.Value!;
            if (attack.AnatomyCompatible && resolved.Final > 0 && (target.Anatomy?.Length ?? 0) > 0)
            {
                region ??= RandomRegion(s.Dice.Draw(20), target.Anatomy!);
                var aimed = plan.RegionId is not null; var maximum = SheetRules.HpMaximum(s.Sheet(targetId));
                if (AnatomyProtectionRules.Severity(resolved.Final, maximum, aimed) is > 0 and var severity)
                {
                    wound = new(plan.Id + ":anatomy", targetId, plan.ActorId, plan.Id, region, severity, aimed, maximum, total - aimedPenalty,
                        AnatomyProtectionRules.Bonus(s.Sheet(targetId)), attack.PenetratesProtection);
                    protectable = AnatomyProtectionRules.CanAttempt(s, targetId, plan.ActorId, region);
                }
            }
            impact = ApplyImpact(s, targetId, resolved, plan.Id, critical, lethal: wound is { Severity: 3 } && AnatomyProtectionRules.CoreRegion(wound.RegionId), spare: attack.Round == AmmunitionEffect.NonLethal, source: new(CharacterId: plan.ActorId,
                DefinitionId: attack.Strahl?.Id, DefinitionVersion: attack.Strahl?.Version,
                Nature: attack.Strahl is not null ? DamageSourceNature.Demonic : CombatEquipmentRules.MaterializedSource(s.State, attack) is not null ? DamageSourceNature.Divine : DamageSourceNature.Unspecified, Recovery: attack.Recovery, ReflectorId: reflector));
            // HP primeiro, ferimento depois: a escolha do membro nunca muda o dano sofrido.
            // Regeneração de último instante ainda não liquidou o HP: o ferimento espera junto com ela.
            if (wound is not null && s.Encounter.RegenerationWindow is { } window && window.ImpactId == plan.Id)
                s.Encounter = s.Encounter with { RegenerationWindow = window with { Wound = wound, WoundProtectable = protectable } };
            else if (wound is not null) AnatomyProtectionRules.Settle(s, wound, protectable);
            (applied, excess) = (impact?.Applied ?? 0, impact?.Overkill ?? 0);
            if (ConventionalMasteryRules.Impact(attack, diceTotal, resolved.Final, plan.Id + ":impact", plan.ActorId) is { } slowed) s.AddCondition(targetId, slowed);
            ConventionalMasteryRules.Landed(s, plan, attack, diceTotal, resolved.Final);
            foreach (var condition in attack.OnHitConditions ?? []) s.AddCondition(targetId, condition with { Id = plan.Id + ":" + condition.Id, SourceCharacter = plan.ActorId });
        }
        var blocked = defense == DefenseChoice.HalfBlock || defense == DefenseChoice.Block && total <= defenses.Block;
        PerkRules.After(s, plan, attack, defense, hit, applied, blocked, opportunity);
        if (conventional) { CombatTalents.After(s, plan, attack, defense, hit, blocked, talent, opportunity); FollowStrikes.After(s, plan, attack, hit, talent.Sequence, opportunity); }
        EnergySense.Attacked(s, plan.ActorId, shot.Aimed, hit, targetId);
        if (hit && conventional && !plan.Counter && !opportunity && s.Encounter.Turn is { VoxOpening: false } striking && striking.CharacterId == plan.ActorId) s.Encounter = s.Encounter with { Turn = striking with { VoxOpening = true } };
        GuardTalents.Attacked(s, targetId); GuardTalents.Step(s, targetId, step, defense == DefenseChoice.Dodge && !hit);
        s.SetParticipant(plan.ActorId, p => p with { HelpedBy = null }); s.SetParticipant(targetId, p => p with { FeintedBy = p.FeintedBy == plan.ActorId ? null : p.FeintedBy });
        s.Event(s.Encounter.RegenerationWindow?.ImpactId == plan.Id ? "attack_awaits_regeneration" : plan.Counter ? "counter_attack" : plan.Interruption ? "interrupt_shot" : opportunity ? "opportunity_attack" : "attack", reflector ?? plan.ActorId, targetId, s.Encounter.RegenerationWindow?.ImpactId == plan.Id ? "Ataque acertou; impacto aguarda a decisão de regeneração." : hit ? "Ataque acertou." : "Ataque não acertou.",
            new(0, s.CommandId, s.Time, "attack", Rolls: s.Dice.Rolls.Skip(rollStart).ToArray(), Natural: natural, AttackTotal: total, Hit: hit, Critical: critical,
                Echo: echo, EchoDie: echoDie, Damage: resolved, Effective: applied, Overkill: excess, RegionId: region));
        if (strahl is not null)
        {
            var settled = StrahlRules.Settle(s.Sheet(plan.ActorId), strahl.VitalCost, plan.Id, s.Time);
            if (!settled.IsSuccess) throw new InvalidOperationException(settled.Error);
            s.SetSheet(plan.ActorId, settled.Value!);
            s.Event("strahl_vital_settled", plan.ActorId, message: $"Sacrifício liquidado: {strahl.VitalCost}; estado: {settled.Value!.Resources!.Health!.Life}.");
        }
        Wear(s, plan.ActorId, attack.WeaponId ?? attack.GearId, actorSheet.Level * CyberneticsCombat.WeaponWear(s, plan.ActorId));
        if (defense is DefenseChoice.Block or DefenseChoice.HalfBlock && s.Participant(bearer).Profile is { ShieldId: { } shield } held && CombatValidation.ShieldAvailable(s.State, held))
            WearDefensive(s, bearer, shield, ItemKind.Shield, actorSheet.Level * (total > defenses.Block && defense != DefenseChoice.HalfBlock ? 2 : 1) * (held.ShieldExpert ? .5m : 1) * (1 + attack.ExtraDefensiveWear) * talent.WearFactor, blocked);
        if (hit && (applied > 0 || impact?.Deferred == true)) WearDefensive(s, targetId, target.Profile.ArmorId, ItemKind.Armor, actorSheet.Level * (1 + attack.ExtraDefensiveWear) * talent.WearFactor);
        if (hit && applied > 0 && attack.Type == DamageType.Physical) CyberneticsCombat.WearDefenders(s, targetId, actorSheet.Level);
        if (defense == DefenseChoice.Parry && !hit) CombatTalents.RecoverParry(s, targetId);
        if (defense == DefenseChoice.Parry && !hit && !plan.Counter && natural != 20 && target.Profile.CounterAttackId is { } counter)
        {
            var counterPlan = new ActionPlan(plan.Id + ":counter", targetId, plan.ActorId, counter, Counter: true);
            if (CombatValidation.Attack(s.State, s.Encounter, counterPlan, true).IsSuccess) Resolve(s, counterPlan, DefenseChoice.None, parried: true);
            else s.Event("counter_unavailable", targetId, plan.ActorId, "Contra-ataque impossível no estado atual; nenhuma rolagem adicional.");
        }
        if (defense == DefenseChoice.Dodge && !hit && !plan.Counter && reflector is null
            && ConventionalMasteryRules.DodgeCounter(s.State, s.Encounter, target.Profile, plan.ActorId, plan.Id + ":counter") is { } reply)
            Resolve(s, new(plan.Id + ":counter", targetId, plan.ActorId, reply, Counter: true), DefenseChoice.None);
        return impact;
    }
    // Munição incendiária: um dos dados do disparo vira fogo. Fogo comum não tem tipo próprio no sistema, então entra como "outro".
    internal static List<DamageComponent> Burn(List<DamageComponent> components, CombatAttack attack)
    {
        if (attack.Round != AmmunitionEffect.Incendiary || attack.Dice.Sum(d => d.Count) is not (> 0 and var dice) || components.Count == 0) return components;
        var shot = components[^1]; var fire = shot.Amount / dice; return [.. components[..^1], .. dice == 1 ? Array.Empty<DamageComponent>() : [shot with { Amount = shot.Amount - fire }], new(DamageType.Other, fire, shot.Blockable)];
    }
    private static string RandomRegion(int value, AnatomyRegion[] anatomy)
    {
        var preferred = value <= 2 ? "head" : value <= 6 ? "torso" : value <= 10 ? "abdomen" : value <= 12 ? "right-arm" : value <= 14 ? "left-arm" : value <= 17 ? "right-leg" : "left-leg";
        return anatomy.FirstOrDefault(r => r.Id == preferred)?.Id ?? anatomy[(value - 1) % anatomy.Length].Id;
    }
    public static (decimal Applied, decimal Excess) ApplyDamage(CombatSession s, Guid target, DamageResolution damage, string id, bool critical = false, DamageComponentSource? source = null, bool spare = false)
    {
        var impact = ApplyImpact(s, target, damage, id, critical, source, spare: spare);
        return (impact?.Applied ?? 0, impact?.Overkill ?? 0);
    }
    private static CombatImpactCandidate? ApplyImpact(CombatSession s, Guid target, DamageResolution damage, string id, bool critical, DamageComponentSource? source, bool lethal = false, bool spare = false)
    {
        if (damage.Final <= 0)
        {
            if (damage.Stages is not null) s.SetSheet(target, VitalJournal.Prevented(s.Sheet(target), id, damage, source is null ? null : [source]));
            return null;
        }
        var sources = source is null ? null : damage.Components.Select(_ => (DamageComponentSource?)source).ToArray();
        if (RegenerationCombatRules.TryExpert(s, target, damage, id, critical, sources))
            return new(s.Sheet(target), id, s.Time, 0, 0, damage.Components.Select((c, i) => new AppliedImpactComponent(c, 0, sources?[i], true)).ToArray(), true);
        if (spare) damage = GuardTalents.Subdue(s, target, damage);
        damage = GuardTalents.Endure(s, target, damage, lethal); if (damage.Final <= 0) return null;
        sources = source is null ? null : damage.Components!.Select(_ => (DamageComponentSource?)source).ToArray();
        var result = CombatImpactRules.ApplyResolved(s.Sheet(target), damage, id, s.Time, critical, sources, campaign: s.State, receiver: target);
        if (!result.IsSuccess) throw new InvalidOperationException(result.Error);
        var candidate = result.Value!;
        s.SetSheet(target, candidate.Sheet);
        return candidate;
    }
    private static void WearDefensive(CombatSession s, Guid owner, string? itemId, ItemKind kind, decimal amount, bool blocked = false)
    {
        if (itemId is null) return;
        amount *= ReviewedDefensiveWear.Factor(s.State, s.Sheet(owner), owner, itemId, kind);
        Wear(s, owner, itemId, PerkRules.Wear(s, owner, itemId, amount, blocked));
    }

    public static void Wear(CombatSession s, Guid owner, string? itemId, decimal amount)
    {
        if (itemId is null || amount <= 0 || !(s.State.Assets?.Items ?? []).Any(i => i.Id == itemId && i.OwnerCharacterId == owner && !InventoryRules.IsDestroyed(i))) return;
        s.ApplyAsset(new(AssetAction.WearItem, Id: itemId, Amount: amount, Reason: "Desgaste relevante de combate"));
    }
}
