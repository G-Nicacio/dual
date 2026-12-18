using Dualidade.Domain;

namespace Dualidade.Rules;

// Geometria dos adaptadores convencionais. Não infere área,
// alcance ou percepção a partir de texto livre. Sem arena, apenas distância XYZ.
internal static class VoxTargetingRules
{
    private static bool RequiresGeometry(ManifestationTargeting t) => t.RangeMetres is not null || t.LineOfSight || t.LineOfEffect;

    // Arbitragem não é autorização para ignorar parâmetros estruturados sem adaptador.
    // Targets permanece descritivo, exceto nos adaptadores que exigem alvo próprio.
    internal static bool Arbitrated(ManifestationTargeting t) => t.Resolution == ResolutionKind.Manual
        && !RequiresGeometry(t) && string.IsNullOrWhiteSpace(t.Area) && t.Attribute is null
        && t.Difficulty is null && string.IsNullOrWhiteSpace(t.Defense)
        && !t.VoxHalfDamageOnSave && !t.VoxSharedSave;

    internal static bool Typed(ManifestationDefinition d) => VoxHealingRules.Supported(d) || VoxHealingRules.SupportedReaction(d) || VoxDamageRules.Supported(d)
        || VoxIntegrityRules.Supported(d) || VoxConditionRules.Supported(d) || VoxCompositeRules.Supported(d);

    internal static Result<bool> Validate(CampaignState state, Guid casterId, Guid[] targets, ManifestationDefinition definition)
    {
        var targeting = definition.Targeting;
        if (!RequiresGeometry(targeting)) return Result<bool>.Success(true);
        if ((VoxDamageRules.Area(definition) || VoxConditionRules.Area(definition) || VoxHealingRules.Area(definition)) && targets.Length > 1)
        {
            foreach (var targetId in targets)
            {
                var valid = Validate(state, casterId, [targetId], definition);
                if (!valid.IsSuccess) return valid;
            }
            return Result<bool>.Success(true);
        }
        if (targets.Length != 1) return Result<bool>.Fail("vox_geometry_single_target_required");
        var encounter = (state.Encounters ?? []).SingleOrDefault(e => e.Started && !e.Ended);
        if (encounter is null || encounter.RuleVersion != CombatEngine.Version)
            return Result<bool>.Fail("vox_geometry_requires_encounter");
        var actor = encounter.Participants.SingleOrDefault(p => p.Profile.CharacterId == casterId);
        var target = encounter.Participants.SingleOrDefault(p => p.Profile.CharacterId == targets[0]);
        if (actor is null || target is null) return Result<bool>.Fail("vox_geometry_target_unavailable");
        if (!ArenaRules.Attached(state, encounter))
        {
            if (targeting.LineOfSight || targeting.LineOfEffect) return Result<bool>.Fail("vox_geometry_requires_arena");
            return targeting.RangeMetres is { } range && CombatMath.Distance(actor.Profile.Position, target.Profile.Position) > range
                ? Result<bool>.Fail("vox_target_out_of_range") : Result<bool>.Success(true);
        }
        var map = state.Arena!.Instance!;
        var scene = PerceptionService.Scene(state, encounter);
        var from = scene.Tokens.Single(t => t.CharacterId == casterId);
        var to = scene.Tokens.Single(t => t.CharacterId == targets[0]);
        var distance = SpatialService.Distance(from.Position, from.Body, to.Position, to.Body);
        if (targeting.RangeMetres is { } maximum && distance > maximum) return Result<bool>.Fail("vox_target_out_of_range");
        if (targeting.LineOfSight && casterId != targets[0])
        {
            var vision = map.Profiles.Single(p => p.CharacterId == casterId).VisionRange;
            if (vision is null || distance > vision.Value || (actor.Conditions ?? []).Any(c => c.DefinitionId is "blind" or "unconscious")
                || !SpatialService.Ray(scene, from, to, true)) return Result<bool>.Fail("vox_line_of_sight_unavailable");
        }
        if (targeting.LineOfEffect && casterId != targets[0] && !SpatialService.Ray(scene, from, to))
            return Result<bool>.Fail("vox_line_of_effect_unavailable");
        return Result<bool>.Success(true);
    }

    // The selected targets remain immutable. Only a legitimate geometric miss at resolution
    // is an exclusion; missing scope/definition/arena or invalid state still rejects the command.
    internal static Result<VoxAreaExclusion[]> AreaExclusions(CampaignState state, ManifestationInstance instance)
    {
        var exclusions = new List<VoxAreaExclusion>();
        foreach (var target in instance.Targets)
        {
            var result = ValidateInstance(state, instance with { Targets = [target] });
            if (result.IsSuccess) continue;
            if (result.Error is not ("vox_target_out_of_range" or "vox_line_of_sight_unavailable" or "vox_line_of_effect_unavailable"))
                return Result<VoxAreaExclusion[]>.Fail(result.Error!);
            exclusions.Add(new(target, result.Error!));
        }
        return Result<VoxAreaExclusion[]>.Success(exclusions.ToArray());
    }

    internal static Result<bool> ValidateInstance(CampaignState state, ManifestationInstance instance)
    {
        var definition = (state.Assets?.Catalog?.Manifestations ?? []).SingleOrDefault(d => d.Id == instance.DefinitionId && d.Version == instance.DefinitionVersion);
        if (definition is null || !Typed(definition)) return Result<bool>.Fail("vox_geometry_definition_unavailable");
        if (RequiresGeometry(definition.Targeting) && !(state.Encounters ?? []).Any(e => e.Started && !e.Ended && e.ScopeId == instance.ActivationTrace?.ScopeId))
            return Result<bool>.Fail("vox_geometry_requires_encounter");
        return Validate(state, instance.CasterId, instance.Targets, definition);
    }
}
