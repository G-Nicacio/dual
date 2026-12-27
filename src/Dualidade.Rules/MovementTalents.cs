using Dualidade.Domain;

namespace Dualidade.Rules;

// Salto (regra aprovada pelo CEO em 27/12/2026), passagem por dentro do adversário, perseguição, dança entre alvos e Vigilância.
public static class MovementTalents
{
    // ---- Salto: 3 m e mais 1 m por MOD de Força; metade sem ter corrido antes.

    public const decimal RunUp = 3;
    public static decimal JumpReach(CampaignState state, Encounter e, Guid actor)
    {
        var sheet = CombatValidation.Sheet(state, actor); var reach = Math.Max(0, 3 + CombatMath.Mod(sheet, AttributeKind.Strength));
        return reach * (e.Turn is { } turn && turn.CharacterId == actor && turn.MovementSpent >= RunUp ? 1 : .5m) * (1 + TalentEffects.Value(state, sheet, TalentEffectKind.JumpReach));
    }

    // ---- Trajetos em linha reta: o salto e a passagem não procuram caminho

    internal static Result<SpatialPlan> Direct(CampaignState state, Encounter e, ArenaChange c, SpatialScene scene, NavigationProfile profile)
    {
        var refused = Result<SpatialPlan>.Fail("spatial_action_unavailable"); var actor = c.ActorId!.Value; var resumed = c.Action == ArenaAction.Continue ? state.Arena!.Instance!.Trajectory : null;
        var jumping = resumed?.Jumping ?? c.Action == ArenaAction.Jump; var passing = resumed is null ? c.Action == ArenaAction.Pass ? c.TargetId : null : resumed.Passing;
        var p = CombatValidation.Participant(state, e, actor); var from = p.Profile.Position; if ((resumed?.Path[^1] ?? c.Destination) is not { } to) return Result<SpatialPlan>.Fail("spatial_invalid_plan");
        if (c.AttackId is not null || c.AllowPartial || c.Mode != NavigationMode.Walk || jumping && resumed is null && c.TargetId is not null) return Result<SpatialPlan>.Fail("invalid_arena_command");
        if (CombatValidation.Restricted(p, ActionRestriction.Body | ActionRestriction.Movement) || CombatMovement.Maximum(state, e, actor) <= 0 || !profile.Modes.Contains(NavigationMode.Walk)) return Result<SpatialPlan>.Fail("combat_action_impossible");
        // Caído ou arrastando alguém, não salta nem atravessa.
        if (NavigationService.ActorFactor(e, actor) != 1 || from.Z != to.Z || resumed is null && from == to) return refused;
        if (passing is { } foe && resumed is null)
        {
            if (!TalentEffects.Has(state, CombatValidation.Sheet(state, actor), TalentEffectKind.NarrowPassage)) return Result<SpatialPlan>.Fail("talent_use_unavailable");
            if ((e.Turn!.HeldPassages ?? []).Contains(foe) || scene.Tokens.FirstOrDefault(t => t.CharacterId == foe) is not { } token || p.Profile.Team is { } team && team == token.Team || Contact(scene, profile, from, to, token) is null) return refused;
        }
        if (passing is null && c.Action == ArenaAction.Pass) return refused;
        var open = Without(scene, passing);
        if (!SpatialService.Destination(scene, profile, to) || !(jumping ? SpatialService.Segment(open, profile, from, to) : SpatialService.ModeValid(open, profile, from, to, NavigationMode.Walk) && SpatialService.Segment(open, profile, from, to))) return Result<SpatialPlan>.Fail("spatial_no_route");
        if (jumping && resumed is null && CombatMath.Distance(from, to) > JumpReach(state, e, actor)) return Result<SpatialPlan>.Fail("jump_too_far");
        var cost = Cost(scene, profile, from, to, jumping, 1); var available = CombatMovement.Remaining(state, e); if (cost > available) return Result<SpatialPlan>.Fail("insufficient_movement");
        var risks = scene.Entities.Where(n => SpatialService.Enabled(n) && n.Trigger is not null && (jumping ? Lands(n, profile, to) : SpatialService.Interval(from, to, SpatialService.Expanded(n, profile.Body)) is not null)).Select(n => n.Name).Distinct().ToArray();
        return Result<SpatialPlan>.Success(new(actor, NavigationMode.Walk, [from, to], cost, available, true, false, null, null, risks,
            NavigationService.Fingerprint(new { Scene = NavigationService.SceneFingerprint(scene, profile), From = from, To = to, Jumping = jumping, Passing = passing, Cost = cost, Available = available })));
    }
    internal static SpatialScene Without(SpatialScene scene, Guid? passing) => passing is null ? scene : scene with { Tokens = [.. scene.Tokens.Where(t => t.CharacterId != passing)] };
    // No ar, o terreno não pesa e só a chegada toca o chão.
    internal static decimal Cost(SpatialScene scene, NavigationProfile profile, Position3 from, Position3 to, bool jumping, decimal factor, NavigationMode mode = NavigationMode.Walk) =>
        jumping ? CombatMath.Distance(from, to) * factor : SpatialService.Cost(scene, profile, from, to, mode, factor);
    internal static bool Lands(SpatialEntity entity, NavigationProfile profile, Position3 to) => SpatialService.Overlap(SpatialService.Box(to, profile.Body), SpatialService.Box(entity.Position, entity.Body));
    private static Position3? Contact(SpatialScene scene, NavigationProfile profile, Position3 from, Position3 to, SpatialToken foe) =>
        SpatialService.Interval(from, to, SpatialService.Expanded(new("token", "token", foe.Position, foe.Body), profile.Body, -scene.Settings.Tolerance)) is { } span && span.Exit - span.Enter > scene.Settings.Tolerance
            ? SpatialService.Lerp(from, to, Math.Max(0, span.Enter - scene.Settings.Tolerance)) : null;

    // Acrobacia contra Atletismo, no empate quem segura vence. Quem não passa para no contato e não tenta de novo com a mesma pessoa neste turno.
    internal static (Position3[] Path, bool Passed) Pass(CombatSession s, SpatialPlan plan, Guid foe)
    {
        var (mine, theirs) = (s.Sheet(plan.ActorId), s.Sheet(foe)); var start = s.Dice.Rolls.Count;
        var natural = s.Dice.Draw(20); var total = natural + CombatMath.Mod(mine, AttributeKind.Speed) + CombatMath.Skill(mine, "acrobatics", s.State);
        var passed = CombatValidation.Restricted(s.Participant(foe), ActionRestriction.Body) || !CombatValidation.Living(theirs) || total > s.Dice.Draw(20) + CombatMath.Mod(theirs, AttributeKind.Strength) + CombatMath.Skill(theirs, "athletics", s.State);
        s.Event("narrow_passage", plan.ActorId, foe, passed ? "Passagem estreita: atravessou o espaço do adversário." : "Passagem estreita: foi contido no contato.",
            new(0, s.CommandId, s.Time, "narrow_passage", Rolls: s.Dice.Rolls.Skip(start).ToArray(), Natural: natural, AttackTotal: total, Hit: passed));
        if (passed) return (plan.Path, true);
        s.Encounter = s.Encounter with { Turn = s.Encounter.Turn! with { HeldPassages = [.. s.Encounter.Turn.HeldPassages ?? [], foe] } };
        var scene = PerceptionService.Scene(s.State, s.Encounter); var profile = s.State.Arena!.Instance!.Profiles.Single(p => p.CharacterId == plan.ActorId);
        var contact = Contact(scene, profile, plan.Path[0], plan.Path[^1], scene.Tokens.Single(t => t.CharacterId == foe));
        return ([plan.Path[0], contact is not null && SpatialService.Destination(scene, profile, contact) ? contact : plan.Path[0]], false);
    }

    // ---- Quem não ganha oportunidade com este trajeto

    public static Guid[]? Unthreatened(CampaignState state, Encounter e, SpatialPlan plan, Guid? passed)
    {
        var sheet = CombatValidation.Sheet(state, plan.ActorId); var free = new List<Guid>();
        if (passed is { } foe && TalentEffects.Has(state, sheet, TalentEffectKind.SafePassage)) free.Add(foe);
        // Do último golpeado até outro alvo, por poucos metros e já com o ataque escolhido.
        if (plan is { TargetId: { } next, AttackId: not null, Partial: false } && e.Turn?.LastStrike is { } last && last.Target != next && plan.Cost <= TalentEffects.Value(state, sheet, TalentEffectKind.TargetDance)) free.Add(last.Target);
        return free.Count == 0 ? null : [.. free];
    }

    // ---- Perseguição: metros a mais numa Corrida que só aproxima

    internal static decimal Pursuit(CampaignState state, Encounter e, Guid actor) => e.Turn is { Pursued: false, MovementForfeited: false, MovementGrants: > 0 } turn && turn.CharacterId == actor
        && CombatMovement.Maximum(state, e, actor) > 0 ? TalentEffects.Value(state, CombatValidation.Sheet(state, actor), TalentEffectKind.PursuitMovement) : 0;
    internal static bool Approaches(Encounter e, Guid actor, Position3[] path, IEnumerable<Position3> foes) => path.Length > 1 && foes.Any(foe =>
        path.Zip(path.Skip(1)).All(step => CombatMath.Distance(step.Second, foe) <= CombatMath.Distance(step.First, foe)) && CombatMath.Distance(path[^1], foe) < CombatMath.Distance(path[0], foe));
    internal static IEnumerable<Position3> Foes(Participant actor, IEnumerable<(string? Team, Position3 At)> others) => others.Where(o => actor.Profile.Team is null || o.Team != actor.Profile.Team).Select(o => o.At);
    internal static decimal HeadlessRemaining(CampaignState state, Encounter e, Guid actor, Position3 to)
    {
        var remaining = CombatMovement.Remaining(state, e); var extra = Pursuit(state, e, actor); if (extra == 0) return remaining; var p = CombatValidation.Participant(e, actor);
        return Approaches(e, actor, [p.Profile.Position, to], Foes(p, e.Participants.Where(o => o.Profile.CharacterId != actor).Select(o => (o.Profile.Team, o.Profile.Position)))) ? remaining + extra : remaining;
    }
    // Só sai o que faltava, e uma vez por turno.
    internal static void Grant(CombatSession s, decimal cost)
    {
        var missing = cost - CombatMovement.Remaining(s.State, s.Encounter); if (missing <= 0) return;
        s.Encounter = s.Encounter with { Turn = s.Encounter.Turn! with { TalentMovement = s.Encounter.Turn.TalentMovement + missing, Pursued = true } };
    }

    // ---- Vigilância

    // Raio da região enquanto a mesa não define outro.
    public const decimal VigilRadius = 3;
    internal static Result<bool> ValidateWatch(CampaignState state, Encounter e, CombatChange c)
    {
        var p = CombatValidation.Participant(state, e, c.ActorId!.Value); var attack = p.Profile.Attacks.FirstOrDefault(a => a.Id == c.AttackId);
        if (!TalentEffects.Has(state, CombatValidation.Sheet(state, p.Profile.CharacterId), TalentEffectKind.Vigil)) return Result<bool>.Fail("talent_use_unavailable");
        if (c.Destination is not { } center || attack is not { Melee: false, Strahl: null, Area: false, Cost: CombatCost.Main }) return Result<bool>.Fail("combat_attack_unavailable");
        if (CombatMath.Distance(p.Profile.Position, center) > attack.ReachMetres) return Result<bool>.Fail("combat_target_out_of_range");
        var price = CombatTalents.ActionCost(state, p.Profile.CharacterId, CombatAction.Watch, c.AsBonus); return price.IsSuccess ? CombatValidation.Cost(e.Turn!, p, price.Value) : Result<bool>.Fail(price.Error!);
    }
    internal static void Watch(CombatSession s, Guid actor, CombatChange c)
    {
        CombatTalents.PayAction(s, actor, CombatAction.Watch, c.AsBonus); CombatTalents.Update(s, actor, t => t with { Vigil = new(c.Destination!, c.AttackId!) });
        s.Event("vigil", actor, message: "Vigilância: guarda um disparo para quem entrar na região até o próximo turno.");
    }
    // O ponto do segmento em que alguém entra na região vigiada, quando o disparo guardado ainda pode sair.
    internal static (decimal T, string AttackId)? Trespass(CombatSession s, Participant watcher, SpatialToken mover, Position3 to)
    {
        if (watcher.Talents?.Vigil is not { } zone || mover.Team is { } team && team == watcher.Profile.Team || !CombatAttackResolution.CanReact(s, watcher)
            || SpatialExecution.Crossing(mover, new(watcher.Profile.CharacterId, zone.Center, new(0, 0, 0), null), to, VigilRadius, true) is not { } t) return null;
        var shot = new ActionPlan("vigil-check", watcher.Profile.CharacterId, mover.CharacterId, zone.AttackId, OpportunityPosition: SpatialService.Lerp(mover.Position, to, t));
        return CombatValidation.Attack(s.State, s.Encounter, shot, true).IsSuccess ? (t, zone.AttackId) : null;
    }
    internal static bool Guards(Participant watcher, string? attack) => attack is not null && watcher.Talents?.Vigil?.AttackId == attack;
    // Disparou: a região deixa de ser vigiada. Diz se quem entrou perde o resto do movimento.
    internal static bool Fired(CombatSession s, Guid watcher, Guid mover, int events)
    {
        CombatTalents.Update(s, watcher, t => t with { Vigil = null });
        if (!TalentEffects.Has(s.State, s.Sheet(watcher), TalentEffectKind.VigilStops) || s.Encounter.Turn is not { } turn || turn.CharacterId != mover
            || !(s.Encounter.Events ?? []).Skip(events).Any(n => n.ActorId == watcher && n.TargetId == mover && n.Hit == true)) return false;
        s.Encounter = s.Encounter with { Turn = turn with { MovementForfeited = true } }; s.Event("vigil_stopped", watcher, mover, "Tiro interceptador: o movimento restante deste turno acabou."); return true;
    }
}
