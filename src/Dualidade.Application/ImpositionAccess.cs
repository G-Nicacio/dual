using Dualidade.Domain;

namespace Dualidade.Application;

public sealed partial class CampaignService
{
    private static string? ControllerImpositionPermission(CampaignState state, Guid actor, CampaignCommand command, AssetChange change)
    {
        if (change.CharacterId is not { } caster || command.TargetId != caster || !AccessPolicy.CanControl(state, actor, caster)
            || command.CommandId == Guid.Empty || command != new CampaignCommand(command.CommandId, command.ExpectedRevision, CampaignAction.Assets, TargetId: caster, AssetChange: change)
            || change != new AssetChange(AssetAction.ActivateImposition, Id: change.Id, CharacterId: caster, Reason: change.Reason,
                DefinitionId: change.DefinitionId, DefinitionVersion: change.DefinitionVersion)) return "forbidden";
        var view = AssetProjection.Project(state, actor, false);
        var d = view.Definitions.SingleOrDefault(d => d.Id == change.DefinitionId && d.Version == change.DefinitionVersion);
        var policies = state.Characters.Single(c => c.Id == caster).Sheet?.Resources?.Policies ?? [];
        return d is { Category: ManifestationCategory.Expansion, Targeting.Targets: "self", Effects.Length: 0 }
            && (d.MaintenancePolicyIds?.Length ?? 0) == 0 && (d.EnergyPolicyIds ?? []).All(id => policies.Any(p => p.Id == id && p.KnownToController))
            ? null : "forbidden";
    }
}
