using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

public static class HartowanieAccess
{
    public static DefinitionPin? KnownPin(CampaignState state, CombatProfile profile)
    {
        if (profile.Hartowanie is not { } pin) return null;
        var definitions = state.Assets?.Catalog?.Manifestations ?? [];
        var definition = definitions.SingleOrDefault(d => d.Id == pin.Id && d.Version == pin.Version);
        var policies = state.Characters.FirstOrDefault(c => c.Id == profile.CharacterId)?.Sheet?.Resources?.Policies ?? [];
        return definition is { Verified: true, Access: { Known: true, Eligible: true } } && definition.Visibility != AssetVisibility.MasterOnly
            && AssetCatalogRules.ValidManifestation(definition) && definition.Targeting.Hartowanie
            && (definition.InheritsId is null || definitions.Any(d => d.Id == definition.InheritsId && d.Version == definition.InheritsVersion && d.Visibility >= definition.Visibility))
            && definition.EnergyPolicyIds!.Concat(definition.MaintenancePolicyIds!).All(id => policies.Any(p => p.Id == id && p.KnownToController))
            ? pin : null;
    }

    public static bool CanActivate(CampaignState state, Guid viewer, CombatProfile profile) =>
        AccessPolicy.CanControl(state, viewer, profile.CharacterId) && KnownPin(state, profile) is not null;
}
