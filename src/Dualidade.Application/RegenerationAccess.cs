using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

public static class RegenerationAccess
{
    public static DefinitionPin? KnownPin(CampaignState state, CombatProfile profile)
    {
        if (profile.Regeneration is not { } pin) return null;
        var definitions = state.Assets?.Catalog?.Manifestations ?? [];
        var d = definitions.SingleOrDefault(d => d.Id == pin.Id && d.Version == pin.Version);
        return d is { Verified: true, Access: { Known: true, Eligible: true } } && d.Visibility != AssetVisibility.MasterOnly
            && AssetCatalogRules.ValidManifestation(d) && RegenerationRules.ValidDefinition(d)
            && (d.InheritsId is null || definitions.Any(parent => parent.Id == d.InheritsId && parent.Version == d.InheritsVersion && parent.Visibility >= d.Visibility)) ? pin : null;
    }
    public static RegenerationView? Project(CampaignState state, Encounter e, Participant p, bool gm, bool controlled)
    {
        if ((gm ? p.Profile.Regeneration : controlled ? KnownPin(state, p.Profile) : null) is null) return null;
        var rank = RegenerationRules.Bind(state, e, p.Profile.CharacterId, false); if (!rank.IsSuccess) return null;
        var sheet = CombatValidation.Sheet(state, p.Profile.CharacterId); var pure = sheet.RacialIdentity?.Origin == RacialOrigin.PureDemon;
        var max = SheetRules.HpMaximum(sheet); var health = sheet.Resources!.Health!;
        var incoming = e.RegenerationWindow is { Mode: RegenerationMode.Expert } w && w.ActorId == p.Profile.CharacterId
            ? w.Damage!.Components.Select((c, i) => new HealthParcel(w.ImpactId + ":" + i,
                c.Type == DamageType.Solar ? HealthParcelKind.Solar : HealthParcelKind.Conventional, "", c.Amount, c.Amount, c.Restrictions, 0,
                new(w.ImpactId!, c.Type, c.Direct, w.Sources?[i])))
                .Where(RegenerationRules.Eligible).Select(p => new RegenerationParcelOption(p.Id, p.Remaining)).ToArray() : [];
        var available = RegenerationRules.Bind(state, e, p.Profile.CharacterId).IsSuccess;
        return new(rank.Value, pure ? Numbers.Floor(max * RegenerationRules.Fraction(true, rank.Value, RegenerationMode.Automatic)) : 0,
            Numbers.Floor(max * RegenerationRules.Fraction(pure, rank.Value, RegenerationMode.Deliberate)), RegenerationRules.Reference(sheet.Level),
            [.. (health.Parcels ?? []).Where(RegenerationRules.Eligible).Select(p => new RegenerationParcelOption(p.Id, p.Remaining)), .. incoming],
            (health.Injuries ?? []).Where(RegenerationRules.Eligible).Select(i => new RegenerationInjuryOption(i.Id, i.Region, i.Regeneration!.Kind)).ToArray(),
            pure, available, rank.Value == 5 ? RegenerationRules.MasterDescription : "",
            available && RegenerationRules.CerebralAvailable(sheet, rank.Value, state.Timeline?.Seconds ?? 0) ? true : null);
    }
    public static RegenerationWindowView? Window(CampaignState state, Encounter e, bool gm, Func<Guid, bool> control)
    {
        if (e.RegenerationWindow is not { } w) return null;
        var p = e.Participants.Single(p => p.Profile.CharacterId == w.ActorId);
        if (!gm && (!control(w.ActorId) || KnownPin(state, p.Profile) is null)) return null;
        var view = Project(state, e, p, gm, true);
        var c = new CombatChange(CombatAction.ResolveRegeneration, ActorId: w.ActorId, RegenerationWindowId: w.Id, RegenerationAccepted: true,
            Regeneration: new(view?.DeliberateLimit ?? 0, view?.Parcels.Select(p => p.Id).ToArray() ?? [], []));
        return new(w.Id, w.ActorId, w.Mode, view is not null && RegenerationCombatRules.Quote(state, e, c).IsSuccess);
    }
}
