using Dualidade.Domain;

namespace Dualidade.Rules;

public static class CombatMovement
{
    public static void Begin(CombatSession s, Guid actor, Position3 destination, Guid[]? resolved = null)
    {
        var p = s.Participant(actor); var reactors = resolved ?? [];
        if (!s.Encounter.Turn!.Disengaging)
        {
            foreach (var id in s.Encounter.Order.Where(id => id != actor && !reactors.Contains(id)))
            {
                var enemy = s.Participant(id); if (!CombatAttackResolution.CanReact(s, enemy)) continue;
                var melee = enemy.Profile.Attacks.Where(a => a.Melee && CombatValidation.Equipment(s.State, id, a.WeaponId, ItemKind.Weapon).IsSuccess).ToArray();
                var triggers = melee.Any(a => CombatMath.Distance(enemy.Profile.Position, p.Profile.Position) <= a.ReachMetres && CombatMath.Distance(enemy.Profile.Position, destination) > a.ReachMetres
                    || enemy.Profile.OpportunityOnEntry && CombatMath.Distance(enemy.Profile.Position, p.Profile.Position) > a.ReachMetres && CombatMath.Distance(enemy.Profile.Position, destination) <= a.ReachMetres);
                if (triggers)
                {
                    s.Encounter = s.Encounter with { Pending = new(new(s.CommandId.ToString("N") + ":move", actor, id, Destination: destination), id, "movement", reactors) };
                    s.Event("movement_paused", actor, id, "Movimento interrompido antes de sair/entrar no alcance relevante."); return;
                }
            }
        }
        var cost = CombatMath.Distance(p.Profile.Position, destination) * ((p.Conditions ?? []).Any(c => c.DefinitionId == "prone") ? 2 : 1);
        if (!CombatValidation.Living(s.Sheet(actor)) || CombatMath.Movement(s.Sheet(actor), p) == 0 || cost > s.Encounter.Turn.MovementRemaining)
        { s.Encounter = s.Encounter with { Pending = null }; s.Event("movement_cancelled", actor, message: "Estado após reação impede completar o movimento; eventos anteriores preservados."); return; }
        s.SetParticipant(actor, old => old with { Profile = old.Profile with { Position = destination } });
        s.Encounter = s.Encounter with { Turn = s.Encounter.Turn with { MovementRemaining = s.Encounter.Turn.MovementRemaining - cost, Acted = true }, Pending = null };
        s.Event("movement", actor, message: "Movimento headless confirmado em espaço manualmente aprovado.");
    }
    public static void Respond(CombatSession s, PendingResolution pending, CombatChange c)
    {
        var reactor = s.Participant(pending.ReactorId);
        if (c.Defense == DefenseChoice.Opportunity)
        {
            if (!CombatAttackResolution.CanReact(s, reactor)) throw new InvalidOperationException("combat_reaction_unavailable");
            var attack = reactor.Profile.Attacks.FirstOrDefault(a => a.Id == c.AttackId && a.Melee) ?? throw new InvalidOperationException("combat_attack_unavailable");
            var action = new ActionPlan(pending.Plan.Id + ":opportunity:" + pending.ReactorId.ToString("N"), pending.ReactorId, pending.Plan.ActorId, attack.Id);
            s.Require(CombatValidation.Attack(s.State, s.Encounter, action, true));
            s.SetParticipant(pending.ReactorId, p => p with { ReactionsUsed = p.ReactionsUsed + 1 });
            CombatAttackResolution.Resolve(s, action, DefenseChoice.None, opportunity: true);
        }
        s.Encounter = s.Encounter with { Pending = null };
        Begin(s, pending.Plan.ActorId, pending.Plan.Destination!, [.. pending.ResolvedReactors ?? [], pending.ReactorId]);
    }
}
