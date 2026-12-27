using Dualidade.Domain;

namespace Dualidade.Rules;

public static class CombatMovement
{
    public static decimal TotalAllowance(CampaignState state, Encounter e) => e.Turn is { } turn
        ? Maximum(state, e, turn.CharacterId) is > 0 and var maximum
            // Corrida multiplica só o movimento normal; o que um perk soma ou tira entra uma vez, depois.
            ? Math.Max(0, checked(maximum * (1 + turn.ExtraMoves + turn.MovementGrants * ReviewedStarterTalents.DashGrant(state, CombatValidation.Sheet(state, turn.CharacterId)))
                + PerkRules.ExtraMovement(state, e, turn.CharacterId) + turn.PerkMovement + turn.TalentMovement)) : 0 : 0;
    public static decimal StandUpCost(CampaignState state, Encounter e, Guid actor) => Maximum(state, e, actor) * (CombatTalents.StandUpShare(state, actor) ?? .5m) * PerkRules.StandUpFactor(state, e, actor);
    public static decimal Remaining(CampaignState state, Encounter e) => e.Turn is { MovementForfeited: false } turn
        ? Math.Max(0, checked(TotalAllowance(state, e) - turn.MovementSpent)) : 0;
    public static decimal Maximum(CampaignState state, Encounter encounter, Guid actor)
    {
        var p = CombatValidation.Participant(state, encounter, actor); var sheet = CombatValidation.Sheet(state, actor);
        var carry = CyberneticsCombat.Carry(state, actor); var load = InventoryRules.Load(actor, sheet, state.Assets?.Items ?? []);
        var multiplier = load.Incomplete ? p.Profile.ApprovedLoadMultiplier ?? 0 : load.WeightKg > load.TransportKg * carry ? 0 : load.WeightKg > load.ComfortableKg * carry ? .5m : 1;
        var bonuses = ReviewedStarterTalents.Bonuses(state, sheet);
        if (encounter.Started && !encounter.Ended && encounter.Turn?.CharacterId == actor
            && !(encounter.Events ?? []).Any(ev => ev.Kind == "turn_ended" && ev.ActorId == actor))
            bonuses = bonuses with { MovementBeforeConditionMultiplier = bonuses.MovementBeforeConditionMultiplier + ReviewedStarterTalents.FirstTurnMovement(state, sheet) };
        return ItemMechanicsRules.Movement(state, sheet, p.Profile, CombatMath.Movement(sheet, p, bonuses)) * multiplier * CyberneticsCombat.Movement(state, encounter, actor);
    }
    public static decimal Cost(Encounter e, Guid actor, Position3 destination)
    {
        var p = CombatValidation.Participant(e, actor);
        var dragging = e.Participants.Any(other => (other.Conditions ?? []).Any(c => c.DefinitionId == "grappled" && c.SourceCharacter == actor));
        return CombatMath.Distance(p.Profile.Position, destination) * ((p.Conditions ?? []).Any(c => c.DefinitionId == "prone") || dragging ? 2 : 1);
    }
    public static void Begin(CombatSession s, Guid actor, Position3 destination, Guid[]? resolved = null)
    {
        var p = s.Participant(actor); var reactors = resolved ?? [];
        foreach (var id in s.Encounter.Order.Where(id => id != actor && !reactors.Contains(id)))
        {
            var enemy = s.Participant(id); if (p.Profile.Team is not null && p.Profile.Team == enemy.Profile.Team || !CombatAttackResolution.CanReact(s, enemy)) continue;
            // A região vigiada não olha se quem entra desengajou.
            var eligible = new List<string>(); if (MovementTalents.Trespass(s, enemy, new(actor, p.Profile.Position, new(0, 0, 0), p.Profile.Team), destination) is { } vigil) eligible.Add(vigil.AttackId);
            if (!s.Encounter.Turn!.Disengaging && !TalentManeuvers.Slipped(s.Encounter, p, id, Cost(s.Encounter, actor, destination)))
            {
                var (before, after) = (CombatMath.Distance(enemy.Profile.Position, p.Profile.Position), CombatMath.Distance(enemy.Profile.Position, destination));
                eligible.AddRange(enemy.Profile.Attacks.Where(a => a.Melee && CombatValidation.Equipment(s.State, id, a.WeaponId, ItemKind.Weapon).IsSuccess
                    && (before <= a.ReachMetres && after > a.ReachMetres || ConventionalMasteryRules.OpensOnEntry(enemy.Profile, a) && before > a.ReachMetres && after <= a.ReachMetres)).Select(a => a.Id));
                eligible.AddRange(enemy.Profile.Attacks.Where(a => a.Strahl is not null && Entry(p, enemy, destination) is { } t
                    && StrahlMasterRules.Candidate(s.State, s.Encounter, id, actor, a, SpatialService.Lerp(p.Profile.Position, destination, t))).Select(a => a.Id));
            }
            if (eligible.Count == 0) continue;
            s.Encounter = s.Encounter with { Pending = new(new(s.CommandId.ToString("N") + ":move", actor, id, Destination: destination), id, "movement", reactors, [.. eligible]) };
            s.Event("movement_paused", actor, id, "Movimento interrompido antes de sair/entrar no alcance relevante."); return;
        }
        var cost = Cost(s.Encounter, actor, destination);
        if (!CombatValidation.Living(s.Sheet(actor)) || Maximum(s.State, s.Encounter, actor) == 0 || cost > MovementTalents.HeadlessRemaining(s.State, s.Encounter, actor, destination))
        { s.Encounter = s.Encounter with { Pending = null }; s.Event("movement_cancelled", actor, message: "Estado após reação impede completar o movimento; eventos anteriores preservados."); return; }
        MovementTalents.Grant(s, cost);
        foreach (var dragged in s.Encounter.Participants.Where(other => (other.Conditions ?? []).Any(c => c.DefinitionId == "grappled" && c.SourceCharacter == actor)).ToArray())
        {
            var old = dragged.Profile.Position; var origin = p.Profile.Position;
            s.SetParticipant(dragged.Profile.CharacterId, other => other with { Profile = other.Profile with { Position = new(old.X + destination.X - origin.X, old.Y + destination.Y - origin.Y, old.Z + destination.Z - origin.Z) } });
        }
        s.SetParticipant(actor, old => old with { Profile = old.Profile with { Position = destination } });
        var actorSheet = s.Sheet(actor); s.SetSheet(actor, actorSheet with { Resources = actorSheet.Resources! with { ActedThisRound = true, PassiveWindowRound = null } });
        s.Encounter = s.Encounter with { Turn = s.Encounter.Turn! with { MovementSpent = checked(s.Encounter.Turn.MovementSpent + cost), Acted = true }, Pending = null };
        s.Event("movement", actor, message: "Movimento headless confirmado em espaço manualmente aprovado.");
    }
    private static decimal? Entry(Participant mover, Participant enemy, Position3 destination) => SpatialExecution.Crossing(
        new(mover.Profile.CharacterId, mover.Profile.Position, new(0, 0, 0), mover.Profile.Team),
        new(enemy.Profile.CharacterId, enemy.Profile.Position, new(0, 0, 0), enemy.Profile.Team), destination, StrahlMasterRules.EntryRange, true);
    public static Result<bool> ValidateResponse(CampaignState state, Encounter e, PendingResolution pending, CombatChange c)
    {
        if (c.Defense == DefenseChoice.None) return Result<bool>.Success(true);
        if (c.Defense != DefenseChoice.Opportunity) return Result<bool>.Fail("invalid_combat_defense");
        var reactor = CombatValidation.Participant(e, pending.ReactorId); var mover = CombatValidation.Participant(e, pending.Plan.ActorId);
        if (!CombatAttackResolution.CanReact(new(state, e, Guid.Empty, null), reactor)) return Result<bool>.Fail("combat_reaction_unavailable");
        var attack = reactor.Profile.Attacks.FirstOrDefault(a => a.Id == c.AttackId);
        if (attack is null || pending.EligibleAttackIds is { } eligible && !eligible.Contains(attack.Id)) return Result<bool>.Fail("combat_attack_unavailable");
        if (attack.Strahl is not null)
        {
            if (Entry(mover, reactor, pending.Plan.Destination!) is not { } t) return Result<bool>.Fail("combat_attack_unavailable");
            return CombatValidation.Attack(state, e, StrahlMasterRules.Plan("master", pending.ReactorId, pending.Plan.ActorId, attack, c.StrahlAmplified,
                SpatialService.Lerp(mover.Profile.Position, pending.Plan.Destination!, t)), true);
        }
        if (MovementTalents.Guards(reactor, attack.Id)) return MovementTalents.Trespass(new(state, e, Guid.Empty, null), reactor, new(mover.Profile.CharacterId, mover.Profile.Position, new(0, 0, 0), mover.Profile.Team), pending.Plan.Destination!) is not null
            ? Result<bool>.Success(true) : Result<bool>.Fail("combat_attack_unavailable");
        if (!attack.Melee) return Result<bool>.Fail("combat_attack_unavailable");
        var payment = CombatValidation.Payment(CombatValidation.Sheet(state, pending.ReactorId), attack.EnergyPolicyIds, reactor.CrimsonRounds > 0, state);
        return payment.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Fail(payment.Error!);
    }
    public static void Respond(CombatSession s, PendingResolution pending, CombatChange c)
    {
        s.Require(ValidateResponse(s.State, s.Encounter, pending, c));
        var reactor = s.Participant(pending.ReactorId);
        if (c.Defense == DefenseChoice.Opportunity)
        {
            if (!CombatAttackResolution.CanReact(s, reactor)) throw new InvalidOperationException("combat_reaction_unavailable");
            var attack = reactor.Profile.Attacks.FirstOrDefault(a => a.Id == c.AttackId && (a.Melee || a.Strahl is not null || MovementTalents.Guards(reactor, a.Id))) ?? throw new InvalidOperationException("combat_attack_unavailable");
            var mover = s.Participant(pending.Plan.ActorId).Profile.Position; var destination = pending.Plan.Destination!;
            var before = CombatMath.Distance(reactor.Profile.Position, mover); var after = CombatMath.Distance(reactor.Profile.Position, destination);
            var exits = before <= attack.ReachMetres && after > attack.ReachMetres;
            var enters = attack.Strahl is not null ? Entry(s.Participant(pending.Plan.ActorId), reactor, destination) is not null
                : ConventionalMasteryRules.OpensOnEntry(reactor.Profile, attack) && before > attack.ReachMetres && after <= attack.ReachMetres;
            var vigil = !attack.Melee && attack.Strahl is null ? MovementTalents.Trespass(s, reactor, new(pending.Plan.ActorId, mover, new(0, 0, 0), s.Participant(pending.Plan.ActorId).Profile.Team), destination) : null; var events = s.Encounter.Events?.Length ?? 0;
            if (vigil is not null) (exits, enters) = (true, false);
            if (!exits && !enters) throw new InvalidOperationException("combat_attack_unavailable");
            var impact = mover;
            if (enters)
            {
                decimal outside = 0, inside = 1;
                for (var i = 0; i < 64; i++)
                {
                    var t = (outside + inside) / 2; var point = new Position3(mover.X + (destination.X - mover.X) * t, mover.Y + (destination.Y - mover.Y) * t, mover.Z + (destination.Z - mover.Z) * t);
                    if (CombatMath.Distance(reactor.Profile.Position, point) <= (attack.Strahl is null ? attack.ReachMetres : StrahlMasterRules.EntryRange)) inside = t; else outside = t;
                }
                impact = new(mover.X + (destination.X - mover.X) * inside, mover.Y + (destination.Y - mover.Y) * inside, mover.Z + (destination.Z - mover.Z) * inside);
            }
            if (attack.Strahl is not null) impact = SpatialService.Lerp(mover, destination, Entry(s.Participant(pending.Plan.ActorId), reactor, destination)!.Value);
            if (vigil is { } zone) impact = SpatialService.Lerp(mover, destination, zone.T);
            var action = StrahlMasterRules.Plan(pending.Plan.Id + ":opportunity:" + pending.ReactorId.ToString("N"), pending.ReactorId, pending.Plan.ActorId, attack, c.StrahlAmplified, impact);
            s.Require(CombatValidation.Attack(s.State, s.Encounter, action, true));
            s.SetParticipant(pending.ReactorId, p => p with { ReactionsUsed = p.ReactionsUsed + 1 });
            CombatAttackResolution.Resolve(s, action, DefenseChoice.None, opportunity: true); GuardTalents.Twin(s, action, c.UseTalent);
            if (vigil is not null && MovementTalents.Fired(s, pending.ReactorId, pending.Plan.ActorId, events))
            {
                // Parou onde foi atingido, com os metros percorridos até ali.
                s.SetParticipant(pending.Plan.ActorId, p => p with { Profile = p.Profile with { Position = impact } });
                s.Encounter = s.Encounter with { Pending = null, Turn = s.Encounter.Turn! with { MovementSpent = checked(s.Encounter.Turn.MovementSpent + CombatMath.Distance(mover, impact)), Acted = true } }; return;
            }
        }
        s.Encounter = s.Encounter with { Pending = null };
        Begin(s, pending.Plan.ActorId, pending.Plan.Destination!, [.. pending.ResolvedReactors ?? [], pending.ReactorId]);
    }
}
