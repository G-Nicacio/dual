using Dualidade.Domain;

namespace Dualidade.Rules;

// Finta, Desafio e as manobras que um golpe do próprio turno abre. O teste da manobra continua o de sempre: o talento muda o preço, a hora ou a consequência.
public static class TalentManeuvers
{
    private static readonly TalentEffectKind[] Remembering = [TalentEffectKind.UnarmedGrapple, TalentEffectKind.UnarmedTrip, TalentEffectKind.HeldTrip, TalentEffectKind.HeavyTrip, TalentEffectKind.HeavyPush, TalentEffectKind.Supremacy];
    private static bool Held(Participant target, Guid by) => (target.Conditions ?? []).Any(c => c.DefinitionId == "grappled" && c.SourceCharacter == by);

    public static CombatCost? Cost(TalentManeuver talent) => talent switch
    {
        TalentManeuver.None => null,
        TalentManeuver.QuickFeint or TalentManeuver.UnarmedGrapple or TalentManeuver.UnarmedTrip or TalentManeuver.HeavyTrip => CombatCost.Bonus,
        _ => CombatCost.Free
    };
    private static ManeuverKind Kind(TalentManeuver talent) => talent switch
    {
        TalentManeuver.QuickFeint or TalentManeuver.FreeFeint => ManeuverKind.Feint,
        TalentManeuver.UnarmedGrapple or TalentManeuver.SupremeGrapple => ManeuverKind.Grapple,
        TalentManeuver.HeavyPush => ManeuverKind.Push,
        _ => ManeuverKind.Trip
    };
    private static bool Offers(CampaignState state, Encounter e, Guid actor, Guid target, TalentManeuver talent)
    {
        if (e.Turn is not { } turn || turn.CharacterId != actor || target == actor) return false;
        var sheet = CombatValidation.Sheet(state, actor); var foe = CombatValidation.Participant(e, target); bool Has(TalentEffectKind kind) => TalentEffects.Has(state, sheet, kind);
        var hit = turn.LastHit is { } last && last.Target == target ? last : null;
        return talent switch
        {
            TalentManeuver.QuickFeint => Has(TalentEffectKind.QuickFeint),
            TalentManeuver.FreeFeint => !turn.FreeFeintUsed && Has(TalentEffectKind.FreeFeint) && (CombatValidation.Participant(e, actor).Talents?.Duel?.Before ?? []).Contains(target),
            TalentManeuver.UnarmedGrapple => hit is { Unarmed: true, Grappled: false } && Has(TalentEffectKind.UnarmedGrapple),
            TalentManeuver.UnarmedTrip => hit is { Unarmed: true, Tripped: false } && Has(TalentEffectKind.UnarmedTrip),
            TalentManeuver.HeldTrip => hit is { Unarmed: true, Tripped: false } && !turn.HeldTripUsed && Held(foe, actor) && Has(TalentEffectKind.HeldTrip),
            TalentManeuver.HeavyTrip => hit is { Heavy: true, Tripped: false } && Has(TalentEffectKind.HeavyTrip),
            // Quem bloqueou firme não é deslocado por aquele golpe.
            TalentManeuver.HeavyPush => hit is { Heavy: true, Pushed: false } && Has(TalentEffectKind.HeavyPush) && !(hit.Blocked && TalentEffects.Has(state, CombatValidation.Sheet(state, target), TalentEffectKind.BlockStands)),
            TalentManeuver.SupremeGrapple => hit is { Unarmed: true, Grappled: false, Supreme: false } && TalentEffects.Ready(state, sheet, TalentEffectKind.Supremacy),
            TalentManeuver.SupremeTrip => hit is { Supreme: true, Tripped: false } && Held(foe, actor),
            TalentManeuver.ImpactTrip => hit is { Slammed: true, Tripped: false } && Has(TalentEffectKind.ImpactTrip),
            _ => false
        };
    }
    internal static Result<bool> Validate(CampaignState state, Encounter e, CombatChange c)
    {
        var (actor, target) = (c.ActorId!.Value, c.TargetId!.Value); var sheet = CombatValidation.Sheet(state, actor); var refused = Result<bool>.Fail("talent_maneuver_unavailable");
        if (c.Talent != TalentManeuver.None && (!Enum.IsDefined(c.Talent) || c.UsePerk || c.Maneuver != Kind(c.Talent) || !Offers(state, e, actor, target, c.Talent))) return refused;
        if ((c.Feint != FeintUse.Accuracy || c.Unanswered) && c.Maneuver != ManeuverKind.Feint || !Enum.IsDefined(c.Feint)
            || c.Feint == FeintUse.Slip && !TalentEffects.Has(state, sheet, TalentEffectKind.FeintSlip) || c.Feint == FeintUse.Pierce && !TalentEffects.Has(state, sheet, TalentEffectKind.FeintPierce)
            || c.Unanswered && !TalentEffects.Ready(state, sheet, TalentEffectKind.FeintUnanswered)) return refused;
        return c.Projected && (c.Maneuver != ManeuverKind.Trip || !Held(CombatValidation.Participant(e, target), actor) || !TalentEffects.Has(state, sheet, TalentEffectKind.ProjectionThrow)) ? refused : Result<bool>.Success(true);
    }
    internal static decimal? Range(CampaignState state, CombatChange c) => (c.Projected ? TalentEffectKind.ProjectionThrow : c.Talent == TalentManeuver.HeavyPush ? TalentEffectKind.HeavyPush : (TalentEffectKind?)null) is { } kind
        ? TalentEffects.Value(state, CombatValidation.Sheet(state, c.ActorId!.Value), kind) : null;
    // O que dá para tentar agora. Alcance e aprovação do mestre continuam conferidos na revisão.
    public static ManeuverOption[] Options(CampaignState state, Encounter e, Guid actor)
    {
        if (e is not { Started: true, Ended: false, Pending: null, Turn: { } turn } || turn.CharacterId != actor || CombatValidation.Sheet(state, actor).Talents.Length == 0) return [];
        var bonus = turn.BonusAvailable || turn.ExtraBonus > 0; var found = new List<ManeuverOption>();
        foreach (var talent in Enum.GetValues<TalentManeuver>().Where(t => t != TalentManeuver.None && (Cost(t) == CombatCost.Free || bonus)))
        {
            var targets = e.Participants.Select(p => p.Profile.CharacterId).Where(id => Offers(state, e, actor, id, talent)).ToArray();
            // A finta rápida vale contra qualquer um: o alvo sai do formulário.
            if (talent == TalentManeuver.QuickFeint) { if (targets.Length > 0) found.Add(new(talent, Kind(talent))); }
            else found.AddRange(targets.Select(id => new ManeuverOption(talent, Kind(talent), id)));
        }
        return [.. found];
    }
    public static TalentEffectKind[] Extras(CampaignState state, Guid actor) => new[] { TalentEffectKind.FeintSlip, TalentEffectKind.FeintPierce, TalentEffectKind.FeintUnanswered, TalentEffectKind.ProjectionThrow, TalentEffectKind.Challenge }
        .Where(k => TalentEffects.Ready(state, CombatValidation.Sheet(state, actor), k)).ToArray();

    // Tentar já gasta a abertura, tenha dado certo ou não.
    internal static void Used(CombatSession s, ActionPlan plan)
    {
        if (plan.Talent == TalentManeuver.None) return;
        var turn = s.Encounter.Turn!; var hit = turn.LastHit;
        s.Encounter = s.Encounter with
        {
            Turn = turn with
            {
                FreeFeintUsed = turn.FreeFeintUsed || plan.Talent == TalentManeuver.FreeFeint,
                HeldTripUsed = turn.HeldTripUsed || plan.Talent == TalentManeuver.HeldTrip,
                LastHit = hit is null ? null : hit with
                {
                    Grappled = hit.Grappled || Kind(plan.Talent) == ManeuverKind.Grapple,
                    Tripped = hit.Tripped || Kind(plan.Talent) == ManeuverKind.Trip,
                    Pushed = hit.Pushed || Kind(plan.Talent) == ManeuverKind.Push,
                    Supreme = false
                }
            }
        };
        if (plan.Talent == TalentManeuver.SupremeGrapple) TalentEffects.Spend(s, plan.ActorId, TalentEffectKind.Supremacy);
    }
    // Agarrou: a derrubada vem em seguida ou não vem. Agarrar sem sucesso encerra a sequência.
    internal static void Seized(CombatSession s, ActionPlan plan)
    {
        if (plan.Talent == TalentManeuver.SupremeGrapple && s.Encounter.Turn is { LastHit: { } hit } turn) s.Encounter = s.Encounter with { Turn = turn with { LastHit = hit with { Supreme = true } } };
    }
    // Qualquer outra coisa que a pessoa faça no meio fecha a sequência. O que os outros fazem, não.
    internal static Encounter Interleaved(Encounter e, Guid actor) => e.Turn is { LastHit: { Supreme: true } hit } turn && turn.CharacterId == actor ? e with { Turn = turn with { LastHit = hit with { Supreme = false } } } : e;
    // Empurrado até a menos de meio metro de algo que não cede: a derrubada seguinte não custa ação.
    internal static void Slammed(CombatSession s, ActionPlan plan)
    {
        var (id, target) = (plan.ActorId, plan.TargetId!.Value); if (!ArenaRules.Attached(s.State, s.Encounter) || !TalentEffects.Has(s.State, s.Sheet(id), TalentEffectKind.ImpactTrip) || s.Encounter.Turn is not { } turn || turn.CharacterId != id) return;
        var at = s.Participant(target).Profile.Position; var from = s.Participant(id).Profile.Position; var length = CombatMath.Distance(from, at); if (length == 0) return;
        var scene = PerceptionService.Scene(s.State with { Encounters = s.State.Encounters!.Select(e => e.Id == s.Encounter.Id ? s.Encounter : e).ToArray() }, s.Encounter);
        var beyond = SpatialService.Lerp(from, at, (length + .5m) / length) with { Z = at.Z };
        var body = s.State.Arena!.Instance!.Profiles.Single(p => p.CharacterId == target).Body;
        if (!scene.Entities.Any(en => SpatialService.Enabled(en) && en.BlocksMovement && SpatialService.Overlap(SpatialService.Box(beyond, body), SpatialService.Box(en.Position, en.Body)))) return;
        s.Encounter = s.Encounter with { Turn = turn with { LastHit = (turn.LastHit is { } hit && hit.Target == target ? hit : new(target)) with { Slammed = true } } };
    }
    internal static void Landed(CombatSession s, ActionPlan plan, CombatAttack attack, bool hit, bool blocked, bool impulse, bool opportunity)
    {
        if (s.Encounter.Turn is not { } turn || turn.CharacterId != plan.ActorId || plan.Counter || opportunity) return;
        var (id, target) = (plan.ActorId, plan.TargetId!.Value); var sheet = s.Sheet(id); if (sheet.Talents.Length == 0) return;
        var kinds = TalentEffects.All(s.State, sheet).Select(x => x.Effect.Kind).ToHashSet();
        // O alvo secundário da varredura não toma o lugar do principal.
        if (kinds.Overlaps(Remembering) && plan.Follow is not (FollowStrike.Sweep or FollowStrike.SweepAll)) s.Encounter = s.Encounter with { Turn = turn with { LastHit = hit ? new(target, ItemMechanicsRules.Unarmed(attack), plan.Heavy != HeavyStrike.None, blocked) : null } };
        Step(s, id, target, attack, kinds);
        if (hit && !CombatValidation.Living(s.Sheet(target))) Recover(s, id);
        if (hit && impulse && kinds.Contains(TalentEffectKind.ImpulseSlip)) CombatTalents.Give(s, id, new(TalentOpeningKind.Slipped, target, 0, 1));
        if (kinds.Contains(TalentEffectKind.FreeFeint)) CombatTalents.Update(s, id, t => (t.Duel ?? new([], [])) is var duel && duel.Now.Contains(target) ? t : t with { Duel = duel with { Now = [.. duel.Now, target] } });
    }
    internal static void Feinted(CombatSession s, ActionPlan plan, int turns)
    {
        var (id, target) = (plan.ActorId, plan.TargetId!.Value);
        if (plan.Feint == FeintUse.Slip) CombatTalents.Give(s, id, new(TalentOpeningKind.Slipped, target, 0, 1));
        if (plan.Feint == FeintUse.Pierce) CombatTalents.Give(s, id, new(TalentOpeningKind.Pierce, target, TalentEffects.Value(s.State, s.Sheet(id), TalentEffectKind.FeintPierce), turns));
        if (plan.Unanswered) { CombatTalents.Give(s, id, new(TalentOpeningKind.Unanswered, target, 0, turns)); TalentEffects.Spend(s, id, TalentEffectKind.FeintUnanswered); }
    }
    // O benefício é só contra quem caiu na finta, com ataque convencional, Strahl ou Vox de ataque (decisão do CCO de 27/12/2026).
    // O Vox de ataque já rola contra a defesa passiva e não abre janela para o alvo: nele a marca só é gasta.
    internal static ActionPlan Deny(CombatSession s, ActionPlan plan) => Checkmated(s.Encounter, plan.ActorId, plan.TargetId!.Value) ? plan with { Unanswered = true } : plan;
    internal static bool Answerable(CombatSession s, ActionPlan plan) => !plan.Unanswered && CombatAttackResolution.CanReact(s, s.Participant(plan.TargetId!.Value)) || ReactionPriorityRules.HasThird(s.State, s.Encounter, new(plan, plan.TargetId!.Value, "attack"));
    internal static bool Checkmated(Encounter e, Guid actor, Guid target) => CombatTalents.Openings(CombatValidation.Participant(e, actor)).Any(o => o.Kind == TalentOpeningKind.Unanswered && o.Against == target);
    // Valor zero vale o turno todo. Outro valor é até onde o movimento gasto pode ir: o passo curto cobre só ele.
    internal static bool Slipped(Encounter e, Participant mover, Guid enemy, decimal cost) => CombatTalents.Openings(mover).Any(o => o.Kind == TalentOpeningKind.Slipped && o.Against == enemy
        && (o.Value == 0 || e.Turn is { } turn && turn.MovementSpent + cost <= o.Value));
    // Depois de atirar no próprio turno, com o movimento que sobrou.
    private static void Step(CombatSession s, Guid id, Guid target, CombatAttack attack, IReadOnlySet<TalentEffectKind> kinds)
    {
        if (!MarksmanRules.Ranged(attack) || !kinds.Contains(TalentEffectKind.RecoilStep)) return;
        CombatTalents.Give(s, id, new(TalentOpeningKind.Slipped, target, s.Encounter.Turn!.MovementSpent + TalentEffects.Value(s.State, s.Sheet(id), TalentEffectKind.RecoilStep), 1));
    }
    internal static void Recover(CombatSession s, Guid id)
    {
        if (s.Encounter.Turn is not { TalentMovement: 0, MovementSpent: > 0 } turn || turn.CharacterId != id || TalentEffects.Value(s.State, s.Sheet(id), TalentEffectKind.MovementRecovery) is not (> 0 and var share)) return;
        // Devolve no máximo o que já foi gasto: ninguém fica com mais do que o turno inteiro daria.
        var back = Math.Min(turn.MovementSpent, CombatMovement.Maximum(s.State, s.Encounter, id) * share); if (back <= 0) return;
        s.Encounter = s.Encounter with { Turn = turn with { TalentMovement = back } }; s.Event("movement_recovered", id, message: "Domínio territorial: parte do movimento voltou.");
    }

    // Caído e agarrado por quem imobiliza: só levanta depois de escapar.
    internal static bool HeldDown(CampaignState state, Participant p) => (p.Conditions ?? []) is var held && held.Any(c => c.DefinitionId == "prone")
        && held.Any(c => c.DefinitionId == "grappled" && c.SourceCharacter is { } by && by != Guid.Empty && (state.Characters.Any(x => x.Id == by && x.Sheet is not null))
            && TalentEffects.Has(state, CombatValidation.Sheet(state, by), TalentEffectKind.HeldStaysDown));
    // Derrubar quem já estava agarrado causa o dano de um golpe desarmado comum, sem acerto nem crítico.
    internal static void Project(CombatSession s, ActionPlan plan)
    {
        var (id, target) = (plan.ActorId, plan.TargetId!.Value); var sheet = s.Sheet(id);
        if (!Held(s.Participant(target), id) || !TalentEffects.Has(s.State, sheet, TalentEffectKind.ProjectionDamage)
            || s.Participant(id).Profile.Attacks.FirstOrDefault(a => ItemMechanicsRules.Unarmed(a) && a.Dice.Length > 0 && CombatMath.Available(sheet, a.Attribute)) is not { } attack) return;
        var foe = s.Participant(target); decimal rolled = 0; foreach (var term in attack.Dice) for (var n = 0; n < term.Count; n++) rolled += s.Dice.Draw(term.Sides);
        var mitigation = HartowanieCombatRules.RequireMitigations(s, target, false).ToList();
        if (ItemMechanicsRules.Armor(s.State, target, foe.Profile.ArmorId, attack.ArmorPenetration) is { } armor) mitigation.Add(armor);
        var damage = CombatMath.Damage([CombatMath.AttackDiceDamage(attack, rolled, CombatMath.Attribute(sheet, attack.Attribute))], foe.Profile.Traits ?? [], [.. mitigation], SheetRules.HpMaximum(s.Sheet(target))).Value!;
        var applied = CombatAttackResolution.ApplyDamage(s, target, damage, plan.Id + ":projection", source: new(CharacterId: id));
        s.Event("projection", id, target, "Projeção: dano de um golpe desarmado.", new(0, s.CommandId, s.Time, "projection", Damage: damage, Effective: applied.Applied, Overkill: applied.Excess));
    }

    // ---- Desafio: designar gasta a ação bônus; encerrar é livre.

    internal static Result<bool> ValidateChallenge(CampaignState state, Encounter e, CombatChange c)
    {
        var actor = c.ActorId!.Value; var p = CombatValidation.Participant(e, actor); var refused = Result<bool>.Fail("talent_maneuver_unavailable");
        if (c.TargetId is not { } target) return p.Talents?.Challenge is null ? refused : Result<bool>.Success(true);
        return target == actor || p.Talents?.Challenge == target || !TalentEffects.Has(state, CombatValidation.Sheet(state, actor), TalentEffectKind.Challenge) || !e.Participants.Any(x => x.Profile.CharacterId == target)
            ? refused : CombatValidation.Cost(e.Turn!, p, CombatCost.Bonus);
    }
    internal static void Challenge(CombatSession s, Guid actor, Guid? target)
    {
        if (target is not null) s.Spend(CombatCost.Bonus);
        CombatTalents.Update(s, actor, t => t with { Challenge = target });
        s.Event("challenge", actor, target, target is null ? "Desafio encerrado." : "Desafio declarado.");
    }
}
