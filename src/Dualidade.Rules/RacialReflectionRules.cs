using Dualidade.Domain;

namespace Dualidade.Rules;

public static class RacialReflectionRules
{
    public static Result<RacialCapabilityQuote> Prepare(CampaignState state, Encounter e, CombatChange c, Guid command, ManifestationDefinition d)
    {
        Result<RacialCapabilityQuote> Fail(string error) => Result<RacialCapabilityQuote>.Fail(error);
        var actor = c.ActorId!.Value; var r = c.Racial!;
        if (e.Pending is not { Kind: "attack", ReflectedAttack: null } pending || pending.ReactorId != actor
            || pending.RacialResponse is not null || r != new RacialCapabilityRequest(r.Definition)) return Fail("racial_reaction_unavailable");
        var p = e.Participants.Single(p => p.Profile.CharacterId == actor); var sheet = CombatValidation.Sheet(state, actor);
        var attack = e.Participants.Single(p => p.Profile.CharacterId == pending.Plan.ActorId).Profile.Attacks.Single(a => a.Id == pending.Plan.AttackId);
        if (attack.Melee || attack.Area || attack.Strahl is null && attack.Reflectable != true
            || p.ReactionsUsed >= p.ReactionLimit || !CombatValidation.Living(sheet)
            || CombatValidation.Restricted(TrwanieRules.Effective(sheet, p), ActionRestriction.Body | ActionRestriction.Reaction)) return Fail("racial_reaction_unavailable");
        var rank = CombatMath.Mastery(sheet, d.Access.MasteryId); var target = c.TargetId ?? pending.Plan.ActorId;
        if (target == actor || !e.Participants.Any(p => p.Profile.CharacterId == target) || c.TargetId is not null && rank < 4) return Fail("racial_reaction_unavailable");
        if (CombatMath.Distance(p.Profile.Position, e.Participants.Single(p => p.Profile.CharacterId == target).Profile.Position) > attack.ReachMetres
            || !SpatialCombat.LineOfEffect(state, e, actor, target)) return Fail("racial_destination_unavailable");
        var attacker = CombatValidation.Sheet(state, pending.Plan.ActorId);
        var ids = attack.EnergyPolicyIds ?? [];
        if (ids.Length == 0 || ids.Any(id => !(attacker.Resources?.Policies ?? []).Any(p => p.Id == id))) return Fail("racial_opponent_cost_requires_definition");
        var opposing = ids.Select(id => attacker.Resources!.Policies!.Single(p => p.Id == id)).ToArray();
        if (opposing.Any(p => p.Origin != EnergyOrigin.Own) || opposing.Where(p => p.VitalPayment).Sum(p => EnergyRules.Cost(p, EnergyRules.Derive(state, attacker).Value!, EnergyRules.OverloadFor(attacker.Resources!, p))) > attacker.CurrentEnergy) return Fail("racial_vital_reflection_requires_arbitration");
        var adjustedReference = attack.Strahl is not null && pending.Plan.StrahlAmplified ? StrahlRules.ReferenceCost * 1.5m : opposing.Sum(p => p.ReferenceCost);
        var reference = Math.Max(400, adjustedReference * .6m) * (1 - RacialTalents.Value(state, sheet, TalentEffectKind.ReflectionSaving));
        var payment = RacialArsenalCommands.Payment(state, actor, d); if (!payment.IsSuccess) return Fail(payment.Error!);
        if (payment.Value!.Length != 1) return Fail("racial_payment_requires_definition");
        var paid = EnergyRules.Pay(state, sheet, [payment.Value[0] with { ReferenceCost = reference, ControlOverride = RacialCapabilityRules.ContextPolicy(sheet, p, payment.Value[0]).ControlOverride }], false, state.Timeline?.Seconds ?? 0);
        if (!paid.IsSuccess) return Fail(paid.Error!);
        var next = state with
        {
            Characters = state.Characters.Select(ch => ch.Id == actor ? ch with { Sheet = paid.Value!.Sheet } : ch).ToList(),
            Encounters = state.Encounters!.Select(n => n.Id == e.Id ? n with
            {
                Pending = pending with { RacialResponse = new(RacialCapabilityKind.Odbicie, actor, r.Definition, RedirectTarget: target) },
                Participants = n.Participants.Select(p => p.Profile.CharacterId == actor ? p with { ReactionsUsed = p.ReactionsUsed + 1 } : p).ToArray()
            } : n).ToArray()
        };
        return Result<RacialCapabilityQuote>.Success(new(next, d, null, paid.Value!.OwnCost, 0, true));
    }

    // Só depois da rolagem real do ataque, já pago, e antes de sortear seu dano.
    internal static bool TryReflect(CombatSession s, ActionPlan plan, CombatAttack attack, SheetState before, SheetState paid,
        PinnedAttackRoll roll, EnergyUseOutcome? strahl, StrahlBenefits? benefits)
    {
        if (s.Encounter.Pending?.RacialResponse is not { Kind: RacialCapabilityKind.Odbicie } response) return false;
        var d = (s.State.Assets?.Catalog?.Manifestations ?? []).Single(d => d.Id == response.Definition.Id && d.Version == response.Definition.Version);
        var rank = CombatMath.Mastery(s.Sheet(response.ActorId), d.Access.MasteryId);
        var natural = s.Dice.Draw(20); if (rank == 5) natural = Math.Max(natural, s.Dice.Draw(20));
        var total = natural + CombatMath.Mod(s.Sheet(response.ActorId), AttributeKind.Will) + rank
            + RacialCapabilityRules.TestBonus(s.Sheet(response.ActorId), RacialCapabilityKind.Odbicie);
        var success = total >= roll.Total;
        s.Event("racial_reflection_test", response.ActorId, message: "Reflexão resolvida uma vez.", details: new(0, s.CommandId, s.Time,
            "racial_reflection_test", Natural: natural, AttackTotal: total, Hit: success));
        if (!success) return false;
        var target = response.RedirectTarget!.Value;
        var reflected = new PaidReflectedAttack(attack, before, paid, roll, response.ActorId,
            s.Participant(response.ActorId).Profile.Position, strahl, benefits);
        // Quem se ofereceu pelo primeiro alvo não bloqueia pelo novo.
        var redirected = plan with { TargetId = target, Guardian = null };
        s.Encounter = s.Encounter with { Pending = new(redirected, target, "reflected-attack", ReflectedAttack: reflected) };
        s.Event("racial_reflected_attack_pending", response.ActorId, target, "Projétil redirecionado; defesa disponível antes do impacto.");
        return true;
    }

    public static Result<bool> ValidateDefense(CampaignState state, Encounter e, PendingResolution pending, DefenseChoice choice)
    {
        if (pending.ReflectedAttack is not { } reflected || pending.Plan.TargetId is not { } target
            || pending.ReactorId != target || !e.Participants.Any(p => p.Profile.CharacterId == target)) return Result<bool>.Fail("racial_reflection_unavailable");
        if (!SpatialCombat.LineOfEffect(state, e, reflected.ReflectorId, target)) return Result<bool>.Fail("racial_destination_unavailable");
        return CombatAttackResolution.ValidateDefenseForAttack(state, e, pending, choice, reflected.Attack);
    }

    public static void Resolve(CombatSession s, PendingResolution pending, DefenseChoice choice)
    {
        s.Require(ValidateDefense(s.State, s.Encounter, pending, choice)); var reflected = pending.ReflectedAttack!;
        MasteryLearningAwards.Exchange(s, pending.Plan, reflected.Attack, choice);
        CombatAttackResolution.ResolvePaidImpact(s, pending.Plan, choice, reflected.Attack, reflected.Before, reflected.Paid,
            reflected.Strahl, reflected.Benefits, pinnedRoll: reflected.Roll, reflector: reflected.ReflectorId);
        s.Encounter = s.Encounter with { Pending = null };
    }
}
