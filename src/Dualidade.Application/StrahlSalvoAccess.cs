using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

// Conhecimento projetável, não concessão de acesso racial nem autorização de execução.
public static class StrahlSalvoAccess
{
    public static DefinitionPin[] KnownPins(CampaignState state, CombatProfile profile)
    {
        var policies = state.Characters.FirstOrDefault(c => c.Id == profile.CharacterId)?.Sheet?.Resources?.Policies ?? [];
        var definitions = state.Assets?.Catalog?.Manifestations ?? [];
        return (profile.StrahlSalvos ?? []).Where(pin => definitions.Any(d => d.Id == pin.Id && d.Version == pin.Version
            && d.Verified && d.Visibility != AssetVisibility.MasterOnly && d.Access.Known && d.Access.Eligible
            && AssetCatalogRules.ValidManifestation(d) && d.Targeting.StrahlSalvo is not null
            && (d.InheritsId is null || definitions.Any(parent => parent.Id == d.InheritsId && parent.Version == d.InheritsVersion && parent.Visibility >= d.Visibility))
            && d.EnergyPolicyIds!.All(id => policies.Any(p => p.Id == id && p.KnownToController)))).ToArray();
    }

    public static bool CanDeclare(CampaignState state, Guid viewer, CombatProfile profile, DefinitionPin pin) =>
        AccessPolicy.CanControl(state, viewer, profile.CharacterId) && KnownPins(state, profile).Contains(pin);
}
