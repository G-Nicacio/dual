using Dualidade.Domain;

namespace Dualidade.Rules;

public static class SpatialCombat
{
    public static bool LineOfEffect(CampaignState state, Encounter e, Guid actor, Guid target)
    {
        if (!ArenaRules.Attached(state, e)) return true;
        var scene = PerceptionService.Scene(state, e);
        return SpatialService.Ray(scene, scene.Tokens.Single(t => t.CharacterId == actor), scene.Tokens.Single(t => t.CharacterId == target));
    }
    public static Result<bool> Attack(CampaignState state, Encounter e, ActionPlan plan, CombatAttack attack)
    {
        var scene = PerceptionService.Scene(state, e); var actor = scene.Tokens.Single(t => t.CharacterId == plan.ActorId);
        var target = scene.Tokens.Single(t => t.CharacterId == plan.TargetId);
        if (plan.OpportunityPosition is { } at) target = target with { Position = at };
        if (SpatialService.Distance(actor.Position, actor.Body, target.Position, target.Body) > attack.ReachMetres) return Result<bool>.Fail("combat_target_out_of_range");
        return SpatialService.Ray(scene, actor, target) ? Result<bool>.Success(true) : Result<bool>.Fail("spatial_action_unavailable");
    }
    public static int Cover(CampaignState state, Encounter e, Guid actor, Guid target)
    {
        if (!ArenaRules.Attached(state, e)) return 0;
        var scene = PerceptionService.Scene(state, e);
        return SpatialService.Cover(scene, scene.Tokens.Single(t => t.CharacterId == actor), scene.Tokens.Single(t => t.CharacterId == target));
    }
}
