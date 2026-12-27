using Dualidade.Domain;

namespace Dualidade.Rules;

public static class SpatialExecution
{
    private static MapInstance Map(CombatSession s) => s.State.Arena!.Instance!;
    private static void SetMap(CombatSession s, Func<MapInstance, MapInstance> update) => s.State = s.State with { Arena = s.State.Arena! with { Instance = update(Map(s)) } };
    private static void Trajectory(CombatSession s, SpatialTrajectory? trajectory) => SetMap(s, m => m with { Trajectory = trajectory });
    internal static void Interrupt(CombatSession s, Guid actor)
    {
        if (Map(s).Trajectory is { LastLegalPosition: { } safe } trajectory)
        {
            var scene = PerceptionService.Scene(s.State, s.Encounter); var profile = Map(s).Profiles.Single(p => p.CharacterId == actor);
            var dragged = SpatialMovement.Dragged(s.State, s.Encounter, actor, scene, Map(s).Profiles.Select(p => p.CharacterId).ToArray());
            if (!SpatialMovement.Destination(scene, profile, s.Participant(actor).Profile.Position, dragged))
            {
                SetPosition(s, actor, safe);
                s.Encounter = s.Encounter with { Turn = s.Encounter.Turn! with { MovementSpent = trajectory.LastLegalMovementSpent } };
            }
        }
        Trajectory(s, null); s.Encounter = s.Encounter with { Pending = null }; s.Event("spatial_interrupted", actor, message: "Ação interrompida pelo estado atual da cena. Reveja a situação antes de planejar outra ação.");
    }
    private static void SetPosition(CombatSession s, Guid actor, Position3 point)
    {
        var from = s.Participant(actor).Profile.Position;
        foreach (var dragged in s.Encounter.Participants.Where(p => (p.Conditions ?? []).Any(c => c.DefinitionId == "grappled" && c.SourceCharacter == actor)).ToArray())
        {
            var p = dragged.Profile.Position; s.SetParticipant(dragged.Profile.CharacterId, old => old with { Profile = old.Profile with { Position = new(p.X + point.X - from.X, p.Y + point.Y - from.Y, p.Z + point.Z - from.Z) } });
        }
        s.SetParticipant(actor, old => old with { Profile = old.Profile with { Position = point } });
    }
    private static void CommitStep(CombatSession s, Guid actor, Position3 point, decimal cost)
    {
        // Um deslocamento sem custo em metros também desfaz a mira.
        if (s.Encounter.Turn is { AimedAt: not null } turn && s.Participant(actor).Profile.Position != point) s.Encounter = s.Encounter with { Turn = turn with { AimedAt = null } };
        SetPosition(s, actor, point);
        s.Spend(CombatCost.Free); s.Encounter = s.Encounter with { Turn = s.Encounter.Turn! with { MovementSpent = checked(s.Encounter.Turn.MovementSpent + cost) } };
    }
    public static Result<CampaignState> Apply(CampaignState state, Guid commandId, ArenaChange change, SpatialPlan plan, string perceptionFingerprint)
    {
        try
        {
            if (change.PlanFingerprint != plan.Fingerprint) return Result<CampaignState>.Fail("spatial_plan_changed");
            if (!plan.CanComplete && !plan.Partial) return Result<CampaignState>.Fail("insufficient_movement");
            var e = CombatEngine.Find(state, state.Arena!.Instance!.EncounterId)!; var s = new CombatSession(state, e, commandId, null) { Rerolls = new() };
            var profile = Map(s).Profiles.Single(p => p.CharacterId == plan.ActorId);
            if (change.Action == ArenaAction.Teleport)
            {
                var scene = PerceptionService.Scene(s.State, s.Encounter);
                if (!SpatialService.Destination(scene, profile, plan.Path[^1]) || RacialArsenalEffects.TeleportBlocked(scene, profile, s.Participant(plan.ActorId).Profile.Position, plan.Path[^1])) Interrupt(s, plan.ActorId);
                else
                {
                    var paid = CombatValidation.Payment(s.Sheet(plan.ActorId), profile.TeleportEnergyPolicyIds, s.Participant(plan.ActorId).CrimsonRounds > 0, s.State);
                    if (!paid.IsSuccess) return Result<CampaignState>.Fail("spatial_teleport_unavailable");
                    s.SetSheet(plan.ActorId, paid.Value!);
                    s.Spend(profile.TeleportActionCost!.Value); CommitStep(s, plan.ActorId, plan.Path[^1], plan.Cost); s.Event("spatial_teleport", plan.ActorId);
                    foreach (var hazard in scene.Entities.Where(en => SpatialService.Enabled(en) && en.Trigger is not null && (!en.Trigger.Once || !en.Triggered)
                        && SpatialService.Overlap(SpatialService.Box(plan.Path[^1], profile.Body), SpatialService.Box(en.Position, en.Body))).OrderBy(en => en.Id, StringComparer.Ordinal))
                        if (CombatValidation.Living(s.Sheet(plan.ActorId))) ApplyHazard(s, plan.ActorId, hazard);
                }
                return Result<CampaignState>.Success(s.Finish());
            }
            var resolved = change.Action == ArenaAction.Continue ? Map(s).Trajectory?.ResolvedTriggers.Where(k => k.StartsWith("hazard:", StringComparison.Ordinal) || k.StartsWith("boundary:", StringComparison.Ordinal)).ToArray() ?? [] : [];
            var attack = s.Participant(plan.ActorId).Profile.Attacks.FirstOrDefault(a => a.Id == plan.AttackId);
            var paymentApproval = !plan.Partial && attack?.Strahl is not null
                ? CombatValidation.PaymentFingerprint(s.Sheet(plan.ActorId), attack, s.Participant(plan.ActorId).CrimsonRounds > 0, s.State, change.StrahlAmplified) : null;
            var conventionalApproval = !plan.Partial && attack is { Strahl: null, EnergyPolicyIds.Length: > 0 }
                ? CombatValidation.PaymentFingerprint(s.Sheet(plan.ActorId), attack, s.Participant(plan.ActorId).CrimsonRounds > 0, s.State) : null;
            if (conventionalApproval == "unavailable") return Result<CampaignState>.Fail("spatial_action_unavailable");
            var before = change.Action == ArenaAction.Continue ? Map(s).Trajectory : null; var path = plan.Path; Guid? passing = before?.Passing;
            if (change.Action == ArenaAction.Pass) { (path, var passed) = MovementTalents.Pass(s, plan, change.TargetId!.Value); passing = passed ? change.TargetId : null; }
            if (!plan.Partial) MovementTalents.Grant(s, plan.Cost);
            var airborne = before is { Jumping: true } or { Passing: not null };
            Trajectory(s, new(plan.ActorId, plan.Mode, path, 1, plan.Partial ? null : plan.TargetId, plan.Partial ? null : plan.AttackId, perceptionFingerprint, resolved,
                LastLegalPosition: airborne ? before!.LastLegalPosition : s.Participant(plan.ActorId).Profile.Position, LastLegalMovementSpent: airborne ? before!.LastLegalMovementSpent : s.Encounter.Turn!.MovementSpent, StrahlPaymentApproval: paymentApproval, StrahlAmplified: change.StrahlAmplified, ConventionalPaymentApproval: conventionalApproval,
                UsePerk: change.UsePerk || change.Action == ArenaAction.Continue && Map(s).Trajectory?.UsePerk == true,
                CyberId: change.Action == ArenaAction.Continue ? Map(s).Trajectory?.CyberId : change.CyberId, CyberEnergy: change.Action == ArenaAction.Continue ? Map(s).Trajectory?.CyberEnergy == true : change.CyberEnergy,
                Heavy: change.Action == ArenaAction.Continue ? Map(s).Trajectory?.Heavy ?? HeavyStrike.None : change.Heavy,
                Follow: change.Action == ArenaAction.Continue ? Map(s).Trajectory?.Follow ?? FollowStrike.None : change.Follow,
                Jumping: before?.Jumping ?? change.Action == ArenaAction.Jump, Passing: passing, Unthreatened: before is null ? MovementTalents.Unthreatened(s.State, s.Encounter, plan, passing) : before.Unthreatened));
            Run(s); return Result<CampaignState>.Success(s.Finish());
        }
        catch (OverflowException) { return Result<CampaignState>.Fail("numeric_overflow"); }
        catch (InvalidOperationException) { return Result<CampaignState>.Fail("spatial_action_unavailable"); }
    }
    internal static decimal? Crossing(SpatialToken mover, SpatialToken enemy, Position3 destination, decimal reach, bool entry)
    {
        decimal Distance(decimal t) => SpatialService.Distance(SpatialService.Lerp(mover.Position, destination, t), mover.Body, enemy.Position, enemy.Body);
        // A distância a um volume convexo é convexa ao longo de um segmento.
        decimal low = 0, high = 1;
        for (var i = 0; i < 56; i++) { var a = (2 * low + high) / 3; var b = (low + 2 * high) / 3; if (Distance(a) <= Distance(b)) high = b; else low = a; }
        var minimum = new[] { 0m, (low + high) / 2, 1m }.OrderBy(Distance).First(); if (Distance(minimum) > reach) return null;
        if (entry)
        {
            if (Distance(0) <= reach) return null; low = 0; high = minimum;
            for (var i = 0; i < 64; i++) { var mid = (low + high) / 2; if (Distance(mid) <= reach) high = mid; else low = mid; }
            return high;
        }
        if (Distance(1) <= reach) return null;
        low = Distance(0) <= reach ? 0 : minimum; high = 1;
        for (var i = 0; i < 64; i++) { var mid = (low + high) / 2; if (Distance(mid) <= reach) low = mid; else high = mid; }
        return low;
    }
    private static void Run(CombatSession s)
    {
        while (Map(s).Trajectory is { } trajectory)
        {
            var actor = trajectory.ActorId; var p = s.Participant(actor);
            if (!CombatValidation.Living(s.Sheet(actor))) { Interrupt(s, actor); return; }
            if (trajectory.Index >= trajectory.Path.Length)
            {
                Trajectory(s, null);
                if (trajectory.TargetId is { } target && trajectory.AttackId is { } attack)
                {
                    var declared = p.Profile.Attacks.Single(a => a.Id == attack);
                    var action = new ActionPlan(s.CommandId.ToString("N") + ":attack", actor, target, attack,
                        PaymentApproval: trajectory.StrahlPaymentApproval ?? trajectory.ConventionalPaymentApproval ?? CombatValidation.PaymentFingerprint(s.Sheet(actor), declared, p.CrimsonRounds > 0, s.State, trajectory.StrahlAmplified), StrahlAmplified: trajectory.StrahlAmplified, UsePerk: trajectory.UsePerk, CyberId: trajectory.CyberId, CyberEnergy: trajectory.CyberEnergy, Heavy: trajectory.Heavy, Follow: trajectory.Follow);
                    if (!CombatValidation.Attack(s.State, s.Encounter, action).IsSuccess) { Interrupt(s, actor); return; }
                    s.Event("attack_planned", actor, target);
                    action = TalentManeuvers.Deny(s, action); if (TalentManeuvers.Answerable(s, action)) s.Encounter = s.Encounter with { Pending = new(action, target, "attack") };
                    else DamageRerollRules.Strike(s, action);
                }
                else s.Event("spatial_movement", actor);
                return;
            }
            if (CombatValidation.Restricted(p, ActionRestriction.Body | ActionRestriction.Movement)) { Interrupt(s, actor); return; }
            var scene = PerceptionService.Scene(s.State, s.Encounter); var profile = ReviewedMobility.Profile(s.State, s.Sheet(actor), RacialCapabilityRules.FlightProfile(s.State, s.Encounter, Map(s).Profiles.Single(n => n.CharacterId == actor)));
            var open = MovementTalents.Without(scene, trajectory.Passing); var jumping = trajectory.Jumping;
            var dragged = SpatialMovement.Dragged(s.State, s.Encounter, actor, scene, Map(s).Profiles.Select(p => p.CharacterId).ToArray()); var movementScene = SpatialMovement.ForActor(open, profile, dragged);
            var from = p.Profile.Position; var to = trajectory.Path[trajectory.Index];
            if (from != to && RacialCapabilityRules.FlightLossNeedsArbitration(s.Encounter, profile, scene)) { Interrupt(s, actor); return; }
            if (!(jumping ? from.Z == to.Z : SpatialService.ModeValid(open, profile, from, to, trajectory.Mode)) || !SpatialMovement.DraggedSegments(scene, profile, from, to, dragged)) { Interrupt(s, actor); return; }
            var factor = NavigationService.ActorFactor(s.Encounter, actor); var cost = MovementTalents.Cost(scene, profile, from, to, jumping, factor, trajectory.Mode);
            if (cost > CombatMovement.Remaining(s.State, s.Encounter)) { Interrupt(s, actor); return; }
            var triggers = new List<(decimal T, int Order, Guid? Reactor, SpatialEntity? Hazard, string Key, string? AttackId)>();
            var mover = scene.Tokens.Single(t => t.CharacterId == actor);
            foreach (var obstacle in scene.Entities.Where(en => SpatialService.Enabled(en) && en.BlocksMovement && !(profile.IntangibleObstacleIds ?? []).Contains(en.Id)))
                if (SpatialService.Interval(from, to, SpatialService.Expanded(obstacle, profile.Body, -scene.Settings.Tolerance)) is { } span && span.Exit - span.Enter > scene.Settings.Tolerance)
                    triggers.Add((Math.Max(0, span.Enter - scene.Settings.Tolerance), -1, null, null, "collision", null));
            foreach (var token in movementScene.Tokens.Where(t => t.CharacterId != actor && (mover.Team is null || mover.Team != t.Team)))
                if (SpatialService.Interval(from, to, SpatialService.Expanded(new("token", "token", token.Position, token.Body), profile.Body, -scene.Settings.Tolerance)) is { } span && span.Exit - span.Enter > scene.Settings.Tolerance)
                    triggers.Add((Math.Max(0, span.Enter - scene.Settings.Tolerance), -1, null, null, "collision", null));
            if (!SpatialService.Segment(movementScene, profile, from, to) && !triggers.Any(t => t.Key == "collision")) triggers.Add((0, -1, null, null, "collision", null));
            if (!s.Encounter.Turn!.Disengaging)
                foreach (var enemyId in s.Encounter.Order.Where(id => id != actor && !dragged.Any(d => d.CharacterId == id)))
                {
                    var enemy = s.Participant(enemyId); if (p.Profile.Team is not null && p.Profile.Team == enemy.Profile.Team || (trajectory.Unthreatened ?? []).Contains(enemyId) || TalentManeuvers.Slipped(s.Encounter, p, enemyId, cost) || !CombatAttackResolution.CanReact(s, enemy)) continue;
                    var token = scene.Tokens.Single(t => t.CharacterId == enemyId);
                    foreach (var strahl in enemy.Profile.Attacks.Where(a => a.Strahl is not null))
                    {
                        var key = $"{trajectory.Index}:{enemyId}:True";
                        if (!trajectory.ResolvedTriggers.Contains(key) && Crossing(mover, token, to, StrahlMasterRules.EntryRange, true) is { } entry
                            && !(entry <= scene.Settings.Tolerance && trajectory.ResolvedTriggers.Contains($"boundary:{enemyId}:True"))
                            && StrahlMasterRules.Candidate(s.State, s.Encounter, enemyId, actor, strahl, SpatialService.Lerp(from, to, entry)))
                            triggers.Add((entry, Array.IndexOf(s.Encounter.Order, enemyId), enemyId, null, key, strahl.Id));
                    }
                    foreach (var attack in enemy.Profile.Attacks.Where(a => a.Melee && CombatValidation.Equipment(s.State, enemyId, a.WeaponId, ItemKind.Weapon).IsSuccess))
                        foreach (var entry in ConventionalMasteryRules.OpensOnEntry(enemy.Profile, attack) ? new[] { false, true } : new[] { false })
                        {
                            var key = $"{trajectory.Index}:{enemyId}:{entry}";
                            if (!trajectory.ResolvedTriggers.Contains(key) && Crossing(mover, token, to, attack.ReachMetres, entry) is { } t
                                && !(t <= scene.Settings.Tolerance && trajectory.ResolvedTriggers.Contains($"boundary:{enemyId}:{entry}")))
                            {
                                var check = new ActionPlan("opportunity-check", enemyId, actor, attack.Id, OpportunityPosition: SpatialService.Lerp(from, to, t));
                                if (CombatValidation.Attack(s.State, s.Encounter, check, true).IsSuccess) triggers.Add((t, Array.IndexOf(s.Encounter.Order, enemyId), enemyId, null, key, attack.Id));
                            }
                        }
                }
            // A região vigiada não olha se quem entra desengajou.
            foreach (var watcher in s.Encounter.Participants.Where(n => n.Profile.CharacterId != actor && n.Talents?.Vigil is not null && !trajectory.ResolvedTriggers.Contains($"{trajectory.Index}:{n.Profile.CharacterId}:Vigil") && !trajectory.ResolvedTriggers.Contains($"boundary:{n.Profile.CharacterId}:Vigil")))
                if (MovementTalents.Trespass(s, watcher, mover, to) is { } entry)
                    triggers.Add((entry.T, Array.IndexOf(s.Encounter.Order, watcher.Profile.CharacterId), watcher.Profile.CharacterId, null, $"{trajectory.Index}:{watcher.Profile.CharacterId}:Vigil", entry.AttackId));
            foreach (var hazard in scene.Entities.Where(e => SpatialService.Enabled(e) && e.Trigger is not null && (!e.Trigger.Once || !e.Triggered)))
            {
                var key = "hazard:" + hazard.Id;
                if (!trajectory.ResolvedTriggers.Contains(key) && !SpatialService.Overlap(SpatialService.Box(from, profile.Body), SpatialService.Box(hazard.Position, hazard.Body), scene.Settings.Tolerance)
                    && SpatialService.Interval(from, to, SpatialService.Expanded(hazard, profile.Body)) is { } interval && (!jumping || MovementTalents.Lands(hazard, profile, to)))
                    triggers.Add((jumping ? 1 : interval.Enter, int.MaxValue, null, hazard, key, null));
            }
            var trigger = triggers.OrderBy(t => t.T).ThenBy(t => t.Order).ThenBy(t => t.Key, StringComparer.Ordinal).FirstOrDefault();
            if (trigger.Key is not null)
            {
                var point = SpatialService.Lerp(from, to, trigger.T);
                // Ocupação final legal; se necessário aguarda imediatamente antes da fronteira.
                if (!SpatialMovement.Destination(open, profile, point, dragged)) point = SpatialService.Lerp(from, to, Math.Max(0, trigger.T - scene.Settings.Tolerance));
                if (!SpatialMovement.Destination(open, profile, point, dragged))
                {
                    Interrupt(s, actor); return;
                }
                CommitStep(s, actor, point, MovementTalents.Cost(scene, profile, from, point, jumping, factor, trajectory.Mode));
                if (trigger.Key == "collision") { Interrupt(s, actor); return; }
                var boundary = trigger.Reactor is { } boundaryActor ? "boundary:" + boundaryActor + ":" + trigger.Key.Split(':')[^1] : trigger.Key;
                Trajectory(s, trajectory with { ResolvedTriggers = [.. trajectory.ResolvedTriggers, trigger.Key, boundary], NeedsConfirmation = true });
                if (trigger.Reactor is { } reactor)
                {
                    var boundaryPoint = SpatialService.Lerp(from, to, trigger.T);
                    var eligible = triggers.Where(t => t.Reactor == reactor && t.Key == trigger.Key && t.AttackId is not null
                        && CombatMath.Distance(SpatialService.Lerp(from, to, t.T), boundaryPoint) <= scene.Settings.Tolerance)
                        .Select(t => t.AttackId!).Distinct().Order(StringComparer.Ordinal).ToArray();
                    s.Encounter = s.Encounter with { Pending = new(new(s.CommandId.ToString("N") + ":spatial", actor, reactor, Destination: to), reactor, "arena-movement", EligibleAttackIds: eligible) };
                    s.Event("spatial_reaction", actor, reactor, "Movimento pausado na fronteira de reação."); return;
                }
                ApplyHazard(s, actor, trigger.Hazard!);
                if (!CombatValidation.Living(s.Sheet(actor)) || CombatMovement.Maximum(s.State, s.Encounter, actor) == 0) Interrupt(s, actor);
                return;
            }
            if (trajectory.Index == trajectory.Path.Length - 1 && !SpatialMovement.Destination(scene, profile, to, dragged)) { Interrupt(s, actor); return; }
            CommitStep(s, actor, to, cost);
            var legal = SpatialMovement.Destination(scene, profile, to, dragged);
            Trajectory(s, trajectory with
            {
                Index = trajectory.Index + 1,
                ResolvedTriggers = trajectory.ResolvedTriggers.Where(k => !k.StartsWith("boundary:", StringComparison.Ordinal)).ToArray(),
                LastLegalPosition = legal ? to : trajectory.LastLegalPosition,
                LastLegalMovementSpent = legal ? s.Encounter.Turn!.MovementSpent : trajectory.LastLegalMovementSpent
            });
        }
    }
    internal static void ApplyHazard(CombatSession s, Guid actor, SpatialEntity entity)
    {
        var effect = entity.Trigger!; var p = s.Participant(actor);
        if (effect.Condition is { } condition) s.AddCondition(actor, condition with { Id = s.CommandId.ToString("N") + ":" + condition.Id });
        if (effect.Damage is { Length: > 0 } damage)
        {
            var resolved = BastionImpactRules.Resolve(s, actor, damage, p.Profile.Traits ?? [], HartowanieCombatRules.RequireMitigations(s, actor, damage.Any(c => c.Direct)), SheetRules.HpMaximum(s.Sheet(actor)));
            if (!resolved.IsSuccess) throw new InvalidOperationException(resolved.Error);
            CombatAttackResolution.ApplyDamage(s, actor, resolved.Value!, s.CommandId.ToString("N") + ":hazard:" + entity.Id);
        }
        SetMap(s, map => map with { DynamicEntities = [.. map.DynamicEntities.Where(e => e.Id != entity.Id), entity with { Triggered = true }] });
        s.Event("spatial_effect", target: actor, message: "Efeito da cena resolvido; reveja as condições antes de continuar.");
    }
    public static Result<bool> ValidateResponse(CampaignState state, Encounter e, PendingResolution pending, CombatChange c)
    {
        if (state.Arena?.Instance?.Trajectory is null) return Result<bool>.Fail("reaction_window_unavailable");
        if (c.Defense == DefenseChoice.None) return Result<bool>.Success(true);
        if (c.Defense != DefenseChoice.Opportunity) return Result<bool>.Fail("invalid_combat_defense");
        if (!(pending.EligibleAttackIds ?? []).Contains(c.AttackId)) return Result<bool>.Fail("combat_attack_unavailable");
        var session = new CombatSession(state, e, Guid.Empty, null); var p = session.Participant(pending.ReactorId);
        if (!CombatAttackResolution.CanReact(session, p)) return Result<bool>.Fail("combat_reaction_unavailable");
        var attack = p.Profile.Attacks.FirstOrDefault(a => a.Id == c.AttackId && (a.Melee || a.Strahl is not null || MovementTalents.Guards(p, a.Id))); if (attack is null) return Result<bool>.Fail("combat_attack_unavailable");
        return CombatValidation.Attack(state, e, StrahlMasterRules.Plan("opportunity", pending.ReactorId, pending.Plan.ActorId, attack, c.StrahlAmplified), true);
    }
    public static void Respond(CombatSession s, PendingResolution pending, CombatChange c)
    {
        s.Require(ValidateResponse(s.State, s.Encounter, pending, c));
        if (c.Defense == DefenseChoice.Opportunity)
        {
            s.SetParticipant(pending.ReactorId, p => p with { ReactionsUsed = checked(p.ReactionsUsed + 1) });
            var attack = s.Participant(pending.ReactorId).Profile.Attacks.Single(a => a.Id == c.AttackId);
            var vigil = !attack.Melee && attack.Strahl is null; var events = s.Encounter.Events?.Length ?? 0;
            CombatAttackResolution.Resolve(s, StrahlMasterRules.Plan(pending.Plan.Id + ":opportunity", pending.ReactorId, pending.Plan.ActorId, attack, c.StrahlAmplified), DefenseChoice.None, opportunity: true);
            GuardTalents.Twin(s, new(pending.Plan.Id + ":opportunity", pending.ReactorId, pending.Plan.ActorId, attack.Id), c.UseTalent);
            if (vigil && MovementTalents.Fired(s, pending.ReactorId, pending.Plan.ActorId, events)) { Interrupt(s, pending.Plan.ActorId); return; }
        }
        s.Encounter = s.Encounter with { Pending = null };
        if (!CombatValidation.Living(s.Sheet(pending.Plan.ActorId)) || CombatMovement.Maximum(s.State, s.Encounter, pending.Plan.ActorId) == 0) Interrupt(s, pending.Plan.ActorId);
        else { Trajectory(s, Map(s).Trajectory! with { NeedsConfirmation = true }); s.Event("spatial_confirmation", pending.Plan.ActorId, message: "Reação resolvida. Revise a continuação e confirme o trajeto atual."); }
    }
    public static CampaignState Cancel(CampaignState state, Guid command, Guid actor)
    {
        var map = state.Arena!.Instance!; var e = CombatEngine.Find(state, map.EncounterId)!;
        if (map.Trajectory?.ActorId != actor || e.Pending is not null || e.DamageReroll is not null) throw new InvalidOperationException("spatial_trajectory_pending");
        var s = new CombatSession(state, e, command, null);
        // Desistir no meio de um salto ou de uma passagem devolve ao último lugar em que dava para ficar.
        if (map.Trajectory is { Jumping: true } or { Passing: not null }) Interrupt(s, actor); else Trajectory(s, null); s.Event("spatial_cancelled", actor); return s.Finish();
    }
}
