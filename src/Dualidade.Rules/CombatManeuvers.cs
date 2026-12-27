using Dualidade.Domain;

namespace Dualidade.Rules;

public static class CombatManeuvers
{
    public static Result<bool> Validate(CampaignState state, Encounter e, CombatChange c)
    {
        if (c.Maneuver is null || !Enum.IsDefined(c.Maneuver.Value) || c.TargetId is null || !e.Participants.Any(p => p.Profile.CharacterId == c.TargetId)) return Result<bool>.Fail("invalid_combat_maneuver");
        var actor = CombatValidation.Participant(state, e, c.ActorId!.Value); var target = CombatValidation.Participant(state, e, c.TargetId.Value);
        // O tamanho e as mãos decidem sozinhos. A aprovação do mestre continua existindo só como exceção, para liberar o que a regra recusaria.
        if (!(actor.Profile.ManeuverApprovals ?? []).Any(a => a.Kind == c.Maneuver && a.TargetId == c.TargetId))
        {
            if (Bodily(c.Maneuver.Value) && !CreatureSizes.Manageable(state, e, c.ActorId.Value, c.TargetId.Value)) return Result<bool>.Fail("maneuver_target_too_large");
            if (c.Maneuver == ManeuverKind.Grapple && !FreeHand(state, actor.Profile)) return Result<bool>.Fail("maneuver_needs_free_hand");
        }
        var perk = PerkRules.ValidateManeuver(state, e, c); if (!perk.IsSuccess) return perk;
        var talent = TalentManeuvers.Validate(state, e, c); if (!talent.IsSuccess) return talent;
        var cost = CombatValidation.Cost(e.Turn!, actor, TalentManeuvers.Cost(c.Talent) ?? (c.UsePerk ? CombatCost.Bonus : ConventionalMasteryRules.ManeuverCost(e.Turn, c.TargetId, c.Maneuver))); if (!cost.IsSuccess) return cost;
        if (c.ManeuverAttribute is { } requested && (c.Maneuver != ManeuverKind.Escape || requested is not (AttributeKind.Strength or AttributeKind.Speed))) return Result<bool>.Fail("invalid_combat_maneuver");
        var sheet = CombatValidation.Sheet(state, c.ActorId.Value); var attr = c.Maneuver == ManeuverKind.Escape ? c.ManeuverAttribute ?? AttributeKind.Strength : c.Maneuver is ManeuverKind.Disarm or ManeuverKind.Feint ? AttributeKind.Precision : AttributeKind.Strength;
        if (!CombatMath.Available(sheet, attr) || !CombatValidation.Living(CombatValidation.Sheet(state, c.TargetId.Value)) || CombatMath.Distance(actor.Profile.Position, target.Profile.Position) > ItemMechanicsRules.Maneuver(state, actor.Profile, c.Maneuver.Value).Reach) return Result<bool>.Fail("combat_action_impossible");
        if (c.ActorId == c.TargetId && c.Maneuver != ManeuverKind.Escape) return Result<bool>.Fail("invalid_combat_target");
        if (c.Maneuver is ManeuverKind.Immobilize or ManeuverKind.Throw && !(target.Conditions ?? []).Any(x => x.DefinitionId == "grappled" && x.SourceCharacter == c.ActorId)) return Result<bool>.Fail("maneuver_requires_grapple");
        if (c.Maneuver == ManeuverKind.Escape && !(actor.Conditions ?? []).Any(x => x.DefinitionId is "grappled" or "immobilized" && x.SourceCharacter == c.TargetId)) return Result<bool>.Fail("not_grappled");
        if (c.Maneuver == ManeuverKind.Disarm && !target.Profile.Attacks.Any(a => a.WeaponId is not null && CombatValidation.Equipment(state, c.TargetId.Value, a.WeaponId, ItemKind.Weapon).IsSuccess)) return Result<bool>.Fail("combat_equipment_unavailable");
        if (c.Maneuver is ManeuverKind.Push or ManeuverKind.Pull or ManeuverKind.Throw || c.Projected)
        {
            // Sem alcance próprio no perfil, arremessar leva o corpo tão longe quanto empurrar.
            var range = c.Maneuver == ManeuverKind.Throw ? actor.Profile.ThrowRangeMetres ?? 2 : TalentManeuvers.Range(state, c) ?? 2;
            if (c.Destination is null || CombatMath.Distance(target.Profile.Position, c.Destination) > range) return Result<bool>.Fail("invalid_forced_destination");
            var before = CombatMath.Distance(actor.Profile.Position, target.Profile.Position); var after = CombatMath.Distance(actor.Profile.Position, c.Destination);
            if (c.Maneuver == ManeuverKind.Push && after <= before || c.Maneuver == ManeuverKind.Pull && after >= before) return Result<bool>.Fail("invalid_forced_destination");
            if (ArenaRules.Attached(state, e))
            {
                var scene = PerceptionService.Scene(state, e); var navigation = state.Arena!.Instance!.Profiles.Single(p => p.CharacterId == c.TargetId);
                if (!SpatialService.Segment(scene, navigation, target.Profile.Position, c.Destination, true)) return Result<bool>.Fail("invalid_forced_destination");
            }
        }
        return Result<bool>.Success(true);
    }
    // Manobra que move ou prende o corpo do outro. Fintar, desarmar e escapar não dependem do tamanho.
    internal static bool Bodily(ManeuverKind kind) => kind is not (ManeuverKind.Feint or ManeuverKind.Disarm or ManeuverKind.Escape);
    // Arma de duas mãos deixa soltar uma para agarrar. Duas peças em punho, não.
    private static bool FreeHand(CampaignState state, CombatProfile profile)
    {
        var held = profile.Attacks.Select(a => a.WeaponId).OfType<string>().Distinct().Count(id => CombatValidation.Equipment(state, profile.CharacterId, id, ItemKind.Weapon).IsSuccess);
        if (profile.ShieldId is { } shield && CombatValidation.Equipment(state, profile.CharacterId, shield, ItemKind.Shield).IsSuccess) held++;
        return held < 2;
    }
    internal static CombatChange Command(ActionPlan plan) => new(CombatAction.Maneuver, ActorId: plan.ActorId, TargetId: plan.TargetId, Maneuver: plan.Maneuver, Destination: plan.Destination, ManeuverAttribute: plan.ManeuverAttribute,
        UsePerk: plan.UsePerk, Talent: plan.Talent, Feint: plan.Feint, Unanswered: plan.Unanswered, Projected: plan.Projected);
    public static Result<bool> ValidateDefense(CampaignState state, Encounter e, ActionPlan plan, DefenseChoice choice)
    {
        var valid = Validate(state, e, Command(plan)); if (!valid.IsSuccess) return valid;
        var target = CombatValidation.Sheet(state, plan.TargetId!.Value);
        var attr = choice switch { DefenseChoice.Strength => AttributeKind.Strength, DefenseChoice.Speed => AttributeKind.Speed, DefenseChoice.Precision => AttributeKind.Precision, _ => AttributeKind.Intelligence };
        var allowed = plan.Maneuver == ManeuverKind.Feint ? choice == DefenseChoice.None : plan.Maneuver == ManeuverKind.Escape || plan.Talent == TalentManeuver.HeavyPush ? choice == DefenseChoice.Strength : plan.Maneuver == ManeuverKind.Disarm ? choice is DefenseChoice.Strength or DefenseChoice.Precision : choice is DefenseChoice.Strength or DefenseChoice.Speed;
        return allowed && CombatMath.Available(target, attr) ? Result<bool>.Success(true) : Result<bool>.Fail("invalid_maneuver_defense");
    }
    public static void Resolve(CombatSession s, ActionPlan plan, DefenseChoice defense, bool anchored = false)
    {
        s.Require(ValidateDefense(s.State, s.Encounter, plan, defense)); var maneuver = plan.Maneuver!.Value;
        var actorSheet = s.Sheet(plan.ActorId); var targetSheet = s.Sheet(plan.TargetId!.Value);
        var attr = maneuver == ManeuverKind.Escape ? plan.ManeuverAttribute ?? AttributeKind.Strength : maneuver is ManeuverKind.Feint or ManeuverKind.Disarm ? AttributeKind.Precision : AttributeKind.Strength;
        var skill = maneuver == ManeuverKind.Feint ? "deception" : maneuver == ManeuverKind.Disarm ? "sleight-of-hand" : attr == AttributeKind.Speed ? "acrobatics" : "athletics";
        var defenseAttr = maneuver == ManeuverKind.Feint ? AttributeKind.Intelligence : defense == DefenseChoice.Speed ? AttributeKind.Speed : defense == DefenseChoice.Precision ? AttributeKind.Precision : AttributeKind.Strength;
        var defenseSkill = maneuver == ManeuverKind.Feint ? "insight" : defense == DefenseChoice.Speed ? "acrobatics" : defense == DefenseChoice.Precision ? "sleight-of-hand" : "athletics";
        var attackAttributeModifier = CombatMath.Mod(actorSheet, attr);
        var attackSkillModifier = CombatMath.Skill(actorSheet, skill, s.State);
        var attackPenalty = attr <= AttributeKind.Precision
            ? (s.Participant(plan.ActorId).Conditions ?? []).Sum(c => c.PhysicalPenalty)
            : 0m;
        var opposedAttributeModifier = CombatMath.Mod(targetSheet, defenseAttr);
        var opposedSkillModifier = CombatMath.Skill(targetSheet, defenseSkill, s.State);
        var opposedPenalty = defenseAttr <= AttributeKind.Precision
            ? (s.Participant(plan.TargetId.Value).Conditions ?? []).Sum(c => c.PhysicalPenalty)
            : 0m;
        var kotwicaStability = 0m;
        if (s.Encounter.Pending?.RacialResponse is { Kind: RacialCapabilityKind.Kotwica } anchor && maneuver == ManeuverKind.Trip)
            kotwicaStability = anchor.StabilityBonus;

        var disarmed = maneuver == ManeuverKind.Disarm ? DisarmedWeapon(s, plan.TargetId.Value) : null;
        var weapon = ItemMechanicsRules.Maneuver(s.State, s.Participant(plan.ActorId).Profile, maneuver).Bonus;
        var perks = PerkRules.Maneuver(s, plan, anchored, disarmed);
        var hardship = maneuver == ManeuverKind.Escape ? TalentEffects.Value(s.State, targetSheet, TalentEffectKind.EscapeHardship) : 0;
        var giant = Bodily(maneuver) && CreatureSizes.Larger(s.State, s.Encounter, plan.TargetId.Value, plan.ActorId) ? TalentEffects.Value(s.State, actorSheet, TalentEffectKind.GiantManeuver) : 0;
        var rollStart = s.Dice.Rolls.Count;
        int attackNatural;
        int targetNatural;
        decimal attack;
        decimal opposed;
        do
        {
            attackNatural = s.Dice.Draw(20);
            targetNatural = s.Dice.Draw(20);
            attack = attackNatural + attackAttributeModifier + attackSkillModifier + attackPenalty + ConventionalMasteryRules.Maneuver(actorSheet, maneuver) + perks.Attack + weapon + giant;
            opposed = targetNatural + opposedAttributeModifier + opposedSkillModifier + opposedPenalty;
            opposed += kotwicaStability + perks.Opposed + hardship;
        } while (attack == opposed);

        var free = !plan.UsePerk && plan.Talent == TalentManeuver.None && ConventionalMasteryRules.FreeManeuver(s.Encounter.Turn, plan.TargetId, maneuver);
        s.Spend(TalentManeuvers.Cost(plan.Talent) ?? (plan.UsePerk ? CombatCost.Bonus : free ? CombatCost.Free : CombatCost.Main)); TalentManeuvers.Used(s, plan);
        if (free) s.Encounter = s.Encounter with { Turn = s.Encounter.Turn! with { ImpactUsed = true, ImpactOpening = null } };
        var success = attack > opposed;
        // Quem se ancora anda só uma parte do empurrão; as âncoras multiplicam entre si.
        var forced = (s.Encounter.Pending?.RacialResponse is { Kind: RacialCapabilityKind.Kotwica } held ? held.ForcedFraction : 1) * CyberneticsCombat.ForcedMovement(s, plan.TargetId.Value);
        Position3 Moved(Position3 from) => forced == 1 ? plan.Destination! : SpatialService.Lerp(from, plan.Destination!, forced);
        if (success)
        {
            var target = plan.TargetId.Value;
            if (maneuver == ManeuverKind.Grapple) { s.AddCondition(target, CombatSession.BuiltIn("grappled", plan.ActorId)); TalentManeuvers.Seized(s, plan); }
            else if (maneuver == ManeuverKind.Trip)
            {
                s.AddCondition(target, CombatSession.BuiltIn("prone", plan.ActorId));
                if (plan.Projected) s.SetParticipant(target, p => p with { Profile = p.Profile with { Position = Moved(p.Profile.Position) } });
                TalentManeuvers.Project(s, plan); TalentManeuvers.Recover(s, plan.ActorId);
            }
            else if (maneuver == ManeuverKind.Immobilize) s.AddCondition(target, CombatSession.BuiltIn("immobilized", plan.ActorId));
            else if (maneuver == ManeuverKind.Feint)
            {
                // Paga como ação bônus ou livre, a finta vale só neste turno.
                var turns = plan.Talent == TalentManeuver.None ? 2 : 1; TalentManeuvers.Feinted(s, plan, turns);
                if (plan.Feint == FeintUse.Accuracy)
                {
                    s.SetParticipant(target, p => p with { FeintedBy = plan.ActorId });
                    s.AddCondition(plan.ActorId, new("feint-duration", "feint-duration", "Baseline de finta", plan.ActorId, Remaining: turns));
                }
            }
            else if (maneuver == ManeuverKind.Escape) s.SetParticipant(plan.ActorId, p => p with { Conditions = (p.Conditions ?? []).Where(c => !(c.DefinitionId is "grappled" or "immobilized" && c.SourceCharacter == target)).ToArray() });
            else if (maneuver == ManeuverKind.Disarm)
            {
                s.ApplyAsset(new(AssetAction.MoveItem, Id: disarmed, Position: "chão", Reason: "Desarmamento em disputa de combate"));
            }
            else s.SetParticipant(target, p => p with { Profile = p.Profile with { Position = Moved(p.Profile.Position) } });
            if (maneuver == ManeuverKind.Push) TalentManeuvers.Slammed(s, plan);
        }
        if (success) PerkRules.ManeuverSucceeded(s, plan);
        s.Event("maneuver", plan.ActorId, plan.TargetId, success ? "Manobra bem sucedida." : "Defensor venceu a disputa.",
            new(0, s.CommandId, s.Time, "maneuver", Rolls: s.Dice.Rolls.Skip(rollStart).ToArray(), Natural: attackNatural, AttackTotal: attack, Hit: success));
    }
    private static string? DisarmedWeapon(CombatSession s, Guid target) => s.Participant(target).Profile.Attacks.First(a => a.WeaponId is not null && CombatValidation.Equipment(s.State, target, a.WeaponId, ItemKind.Weapon).IsSuccess).WeaponId;
}
