using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

public static class TrwanieAccess
{
    public static DefinitionPin? KnownPin(CampaignState state, CombatProfile profile)
    {
        if (profile.Trwanie is not { } pin) return null;
        var definitions = state.Assets?.Catalog?.Manifestations ?? [];
        var d = definitions.SingleOrDefault(d => d.Id == pin.Id && d.Version == pin.Version);
        var policies = state.Characters.FirstOrDefault(c => c.Id == profile.CharacterId)?.Sheet?.Resources?.Policies ?? [];
        return d is { Verified: true, Access: { Known: true, Eligible: true } } && d.Visibility != AssetVisibility.MasterOnly
            && AssetCatalogRules.ValidManifestation(d) && d.Targeting.Trwanie
            && (d.InheritsId is null || definitions.Any(parent => parent.Id == d.InheritsId && parent.Version == d.InheritsVersion && parent.Visibility >= d.Visibility))
            && d.EnergyPolicyIds!.Concat(d.MaintenancePolicyIds!).All(id => policies.Any(p => p.Id == id && p.KnownToController)) ? pin : null;
    }

    public static TrwanieView? Project(CampaignState state, Encounter e, Participant p, bool gm, bool controlled)
    {
        var pin = gm ? p.Profile.Trwanie : controlled ? KnownPin(state, p.Profile) : null;
        if (pin is null) return null;
        var sheet = CombatValidation.Sheet(state, p.Profile.CharacterId);
        var definition = (state.Assets?.Catalog?.Manifestations ?? []).SingleOrDefault(d => d.Id == pin.Id && d.Version == pin.Version);
        if (definition is null) return null;
        var active = p.Trwanie;
        var rank = active?.Binding.Rank ?? CombatMath.Mastery(sheet, definition.Access.MasteryId!);
        var policy = (sheet.Resources?.Policies ?? []).SingleOrDefault(x => x.Id == definition.EnergyPolicyIds![0]);
        decimal? cost = policy is null ? null : EnergyRules.KnownCost(state, sheet, TrwanieCombatRules.ContextPolicy(sheet, p, policy));
        return new(rank, TrwanieCombatRules.Duration(state, sheet, rank) + (RacialCapabilityRules.Doskonalosc(sheet) ? 2 : 0), active is not null,
            active is null ? null : Math.Max(0, TrwanieCombatRules.EffectiveExpiry(sheet, active) - e.Round + 1),
            active is null || active.NextDueRound >= TrwanieCombatRules.EffectiveExpiry(sheet, active) ? null : active.StartedAt + 10 * (active.NextDueRound - active.StartRound + 1),
            cost, TrwanieCombatRules.Prepare(state, e, new(CombatAction.ActivateTrwanie, ActorId: p.Profile.CharacterId)).IsSuccess,
            active is not null && TrwanieCombatRules.Prepare(state, e, new(CombatAction.DeactivateTrwanie, ActorId: p.Profile.CharacterId)).IsSuccess,
            active?.Binding.Rank == 5, gm ? sheet.Resources?.Health?.Trwanie?.Impacts.Sum(i => i.Components.Sum(c => c.Amount)) : null);
    }
}
