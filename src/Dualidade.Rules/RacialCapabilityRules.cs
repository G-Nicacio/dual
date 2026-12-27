using Dualidade.Domain;

namespace Dualidade.Rules;

public static class RacialCapabilityRules
{
    public static EnergyPolicy ContextPolicy(SheetState sheet, Participant participant, EnergyPolicy policy) => participant.CrimsonRounds > 0 && policy.Origin == EnergyOrigin.Own
        ? policy with { ControlOverride = Math.Max(policy.ControlOverride ?? EnergyRules.Derive(sheet).Value!.Control, Doskonalosc(sheet) ? 1 : .95m) } : policy;

    public static RacialMaterialization? Materialized(CampaignState state, string id) => state.Characters
        .SelectMany(c => c.Sheet?.Resources?.Arsenal?.Materializations ?? []).SingleOrDefault(m => m.ItemId == id);
    public static bool ValidDefinition(ManifestationDefinition d)
    {
        if (d.Targeting.Racial is not { } spec || !Enum.IsDefined(spec.Kind) || d.Category != ManifestationCategory.Racial
            || d.Origin != new ManifestationOrigin(EntityKind.Character) || d.Access.RequiresRelease
            || d.Effects.Length != 0 || d.Targeting.Regeneration || d.Targeting.Hartowanie || d.Targeting.Trwanie
            || d.Targeting.StrahlSalvo is not null || d.Targeting.StrahlVariant is not null
            || spec.ApprovedDurationSeconds is <= 0 || spec.ApprovedDurationSeconds.HasValue && !AssetCatalogRules.Text(spec.DurationSource)
            || spec.ApprovedHartowanieReduction is < 0 or > 1 || spec.ApprovedHartowanieReduction.HasValue && !AssetCatalogRules.Text(spec.AmplificationSource)
            || d.MaximumUses is not null || d.CooldownSeconds is not null || !string.IsNullOrEmpty(d.ResourceCosts)
            || !string.IsNullOrEmpty(d.Targeting.Area) || d.Duration.Seconds is not null
            || (spec.RequiredRegions ?? []).Any(r => !AssetCatalogRules.Text(r, 100))
            || (spec.RequiredRegions ?? []).Distinct().Count() != (spec.RequiredRegions ?? []).Length) return false;
        if (spec.Kind == RacialCapabilityKind.Flight && spec.RequiredRegions is not { Length: > 0 }) return false;
        if (spec.Kind is (RacialCapabilityKind.Flight or RacialCapabilityKind.Instinct or RacialCapabilityKind.Zbrojownia) && d.Access.MasteryId is not null) return false;
        if (spec.Kind is not (RacialCapabilityKind.Flight or RacialCapabilityKind.Instinct or RacialCapabilityKind.Zbrojownia)
            && !AssetCatalogRules.Text(d.Access.MasteryId, 100)) return false;
        if (spec.Kind is RacialCapabilityKind.Flight or RacialCapabilityKind.Instinct)
            return d.Activation.Kind == ActivationKind.Passive && d.Activation.ActionCost == "free"
                && (d.EnergyPolicyIds?.Length ?? 0) == 0 && (d.MaintenancePolicyIds?.Length ?? 0) == 0;
        var action = spec.Kind is RacialCapabilityKind.Doskonalosc or RacialCapabilityKind.Przeskok ? "movement"
            : spec.Kind is RacialCapabilityKind.Blutspur or RacialCapabilityKind.Cisza ? "bonus"
            : spec.Kind is RacialCapabilityKind.Kotwica or RacialCapabilityKind.Bastion or RacialCapabilityKind.Hollenschrei or RacialCapabilityKind.Odbicie ? "reaction" : "main";
        return d.Activation.Kind == ActivationKind.Active && d.Activation.ActionCost == action;
    }

    public static bool HasNature(SheetState sheet, RacialCapabilityKind kind)
    {
        var a = RacialAccessRules.Inspect(sheet);
        if (a.Form is RacialForm.Unknown or RacialForm.ResurgenceDemonic or RacialForm.ResurgenceDivine) return false;
        var demonic = kind is RacialCapabilityKind.Instinct or RacialCapabilityKind.Blutspur or RacialCapabilityKind.Hollenschrei;
        if ((demonic ? a.DemonicEnergy : a.DivineEnergy) == RacialEligibility.Eligible) return true;
        return false; // Escolhas narrativas legadas não provam vínculo estável a uma revisão.
    }

    public static bool HasAccess(SheetState sheet, ManifestationDefinition d)
    {
        if (HasNature(sheet, d.Targeting.Racial!.Kind)) return true;
        if (RacialAccessRules.Inspect(sheet).Form != RacialForm.Human || d.Targeting.Racial.AcceptanceSelectionName is not { } selection) return false;
        var demonic = d.Targeting.Racial.Kind is RacialCapabilityKind.Instinct or RacialCapabilityKind.Blutspur or RacialCapabilityKind.Hollenschrei;
        if (sheet.RacialIdentity?.Nature != (demonic ? RacialEnergyNature.Demonic : RacialEnergyNature.Divine)) return false;
        var ids = d.EnergyPolicyIds ?? [];
        var policies = ids.Select(id => (sheet.Resources?.Policies ?? []).SingleOrDefault(p => p.Id == id)).ToArray();
        return policies.All(p => p is not null) && AcceptanceCapacityRules.AllowsReference(sheet, selection, policies.Sum(p => p!.ReferenceCost));
    }

    public static bool ValidState(RacialArsenalState? state) => state is null || state.Active is not null
        && state.Active.All(a => a is not null && AssetCatalogRules.Text(a.Id) && AssetCatalogRules.Text(a.Source)
            && AssetCatalogRules.Text(a.Definition.Id) && AssetCatalogRules.Text(a.Definition.Version) && Enum.IsDefined(a.Kind)
            && a.MasteryRank is >= 0 and <= 5 && a.Start >= 0 && (a.ExpiresAt is null || a.ExpiresAt > a.Start)
            && (a.Integrity is null && a.MaximumIntegrity is null || a.Integrity is >= 0 && a.MaximumIntegrity is >= 0 && a.Integrity <= a.MaximumIntegrity)
            && (a.Kind == RacialCapabilityKind.Blutspur) == a.TrackedTargetId.HasValue
            && (a.Kind == RacialCapabilityKind.Klatka) == (a.EntityId is not null))
        && state.Active.Select(a => a.Id).Distinct().Count() == state.Active.Length
        && (state.Materializations ?? []).All(m => m is not null && AssetCatalogRules.Text(m.ItemId) && m.CreatorId != Guid.Empty
            && AssetCatalogRules.Text(m.Source) && AssetCatalogRules.Text(m.Definition.Id) && AssetCatalogRules.Text(m.Definition.Version))
        && (state.Materializations ?? []).Select(m => m.ItemId).Distinct().Count() == (state.Materializations ?? []).Length;

    public static decimal InstinctBonus(SheetState sheet)
    {
        var a = RacialAccessRules.Inspect(sheet);
        return a.Form == RacialForm.Demonic && sheet.RacialIdentity?.Origin == RacialOrigin.PureDemon ? 6
            : a.Form is RacialForm.Demonic or RacialForm.AssimilatedDemonic && sheet.RacialIdentity?.Origin == RacialOrigin.Hybrid ? 3 : 0;
    }

    public static Result<ManifestationDefinition> Bind(CampaignState state, Encounter e, Guid actor, DefinitionPin pin, bool access = true)
    {
        var profile = e.Participants.SingleOrDefault(p => p.Profile.CharacterId == actor)?.Profile;
        var d = (state.Assets?.Catalog?.Manifestations ?? []).SingleOrDefault(d => d.Id == pin.Id && d.Version == pin.Version);
        if (profile is null || d is null || !ValidDefinition(d) || !AssetCatalogRules.ValidManifestation(d) || !d.Verified
            || !d.Access.Eligible || !d.Access.Known || !(profile.RacialCapabilities ?? []).Contains(pin)
            || !(state.Assets?.Scopes ?? []).Any(s => s.Id == e.ScopeId && s.End is null && s.Pins.Contains(pin))
            || CapabilitySealRules.Blocked(state, actor, d.Id)) return Result<ManifestationDefinition>.Fail("racial_capability_unavailable");
        var sheet = CombatValidation.Sheet(state, actor);
        if (access && !HasAccess(sheet, d)) return Result<ManifestationDefinition>.Fail("racial_capability_unavailable");
        if (CombatMath.Mastery(sheet, d.Access.MasteryId) is < 0 or > 5) return Result<ManifestationDefinition>.Fail("racial_capability_unavailable");
        var participant = TrwanieRules.Effective(sheet, e.Participants.Single(p => p.Profile.CharacterId == actor));
        if ((d.Targeting.Racial!.RequiredRegions ?? []).Any(id => !(participant.Anatomy ?? []).Any(r => r.Id == id && r.Functional)))
            return Result<ManifestationDefinition>.Fail("racial_capability_unavailable");
        return Result<ManifestationDefinition>.Success(d);
    }

    public static bool Doskonalosc(SheetState sheet) => sheet.Resources?.Health?.Life == LifeState.Alive && sheet.CurrentEnergy > 0
        && HasNature(sheet, RacialCapabilityKind.Doskonalosc)
        && (sheet.Resources?.Arsenal?.Active ?? []).Any(a => a.Kind == RacialCapabilityKind.Doskonalosc);

    public static decimal Amplification(SheetState sheet, RacialCapabilityKind kind) => !Doskonalosc(sheet) ? 1 : kind switch
    {
        RacialCapabilityKind.Zbrojownia or RacialCapabilityKind.Flight or RacialCapabilityKind.Przeskok
            or RacialCapabilityKind.Bastion or RacialCapabilityKind.Klatka => 1.5m,
        _ => 1
    };
    public static decimal TestBonus(SheetState sheet, RacialCapabilityKind kind) => Doskonalosc(sheet)
        && kind is RacialCapabilityKind.Cisza or RacialCapabilityKind.Odbicie or RacialCapabilityKind.Rozbicie ? 3 : 0;

    public static CampaignState Store(CampaignState state, Guid actor, RacialActiveCapability[] active, RacialMaterialization[]? materials = null) => state with
    {
        Characters = state.Characters.Select(c => c.Id == actor ? c with
        {
            Sheet = c.Sheet! with
            { Resources = c.Sheet.Resources! with { Arsenal = new(active, materials ?? c.Sheet.Resources.Arsenal?.Materializations) } }
        } : c).ToList()
    };

    public static CampaignState Reconcile(CampaignState state)
    {
        foreach (var c in state.Characters.Where(c => c.Sheet?.Resources?.Arsenal is not null).ToArray())
        {
            var sheet = c.Sheet!; var now = state.Timeline?.Seconds ?? 0;
            bool Available(RacialActiveCapability active) => (state.Assets?.Catalog?.Manifestations ?? []).SingleOrDefault(d => d.Id == active.Definition.Id && d.Version == active.Definition.Version)
                is { Verified: true, Access: { Known: true, Eligible: true } } definition && HasAccess(sheet, definition);
            var active = sheet.Resources!.Arsenal!.Active.Where(a => (a.ExpiresAt is null || a.ExpiresAt > now)
                && Available(a) && sheet.Resources.Health?.Life == LifeState.Alive
                && !CapabilitySealRules.Blocked(state, c.Id, a.Definition.Id)
                && (a.Kind != RacialCapabilityKind.Doskonalosc || sheet.CurrentEnergy > 0)).ToArray();
            foreach (var removed in sheet.Resources.Arsenal.Active.Where(a => !active.Contains(a)).ToArray()) state = RacialArsenalCommands.End(state, c.Id, removed.Id);
            foreach (var construction in active.Where(a => a.Kind == RacialCapabilityKind.Klatka && a.EntityId is not null))
            {
                var root = state.Arena?.Instance?.DynamicEntities.SingleOrDefault(en => en.Id == construction.EntityId);
                if (root is null || !SpatialService.Enabled(root)) state = RacialArsenalCommands.End(state, c.Id, construction.Id);
            }
        }
        return RefreshAmbientIsolation(state);
    }

    public static bool InsideBoundary(Position3 origin, BodyDimensions body, Position3 point) => point.X >= origin.X - body.Width / 2 && point.X <= origin.X + body.Width / 2
        && point.Y >= origin.Y - body.Depth / 2 && point.Y <= origin.Y + body.Depth / 2 && point.Z >= origin.Z && point.Z <= origin.Z + body.Height;

    public static CampaignState RefreshAmbientIsolation(CampaignState state)
    {
        var barriers = state.Characters.SelectMany(c => c.Sheet?.Resources?.Arsenal?.Active ?? []).Where(a => a.Kind == RacialCapabilityKind.Klatka && a.MasteryRank >= 4)
            .Select(a =>
            {
                var root = state.Arena?.Instance?.DynamicEntities.SingleOrDefault(en => en.Id == a.EntityId && SpatialService.Enabled(en));
                var spec = (state.Assets?.Catalog?.Manifestations ?? []).SingleOrDefault(d => d.Id == a.Definition.Id && d.Version == a.Definition.Version)?.Targeting.Racial?.Barrier;
                // O isolamento usa o volume útil; a espessura externa só existe para colisão.
                return root is null || spec is null ? null : root with { Position = root.Position with { Z = root.Position.Z + spec.Thickness }, Body = spec.Body };
            }).OfType<SpatialEntity>().ToArray();
        var e = state.Arena?.Instance is { } map ? CombatEngine.Find(state, map.EncounterId) : null;
        return state with
        {
            Characters = state.Characters.Select(c =>
            {
                if (c.Sheet?.Resources is not { } resource) return c;
                var p = e?.Participants.SingleOrDefault(p => p.Profile.CharacterId == c.Id);
                var isolation = p is null ? [] : barriers.Select(b => new AmbientIsolation(b.Id, b.Position, b.Body, InsideBoundary(b.Position, b.Body, p.Profile.Position))).ToArray();
                return c with { Sheet = c.Sheet with { Resources = resource with { AmbientIsolation = isolation.Length == 0 ? null : isolation } } };
            }).ToList()
        };
    }

    public static NavigationProfile FlightProfile(CampaignState state, Encounter e, NavigationProfile profile)
    {
        if (profile.RacialFlight is not { } pin) return profile;
        var bind = Bind(state, e, profile.CharacterId, pin);
        var allowed = bind.IsSuccess && bind.Value!.Targeting.Racial!.Kind == RacialCapabilityKind.Flight;
        return profile with { RacialFlightMultiplier = allowed ? Amplification(CombatValidation.Sheet(state, profile.CharacterId), RacialCapabilityKind.Flight) * RacialTalents.Factor(state, CombatValidation.Sheet(state, profile.CharacterId), TalentEffectKind.FlightMovement) : null, Modes = allowed ? profile.Modes.Append(NavigationMode.Fly).Distinct().ToArray() : profile.Modes.Where(m => m != NavigationMode.Fly).ToArray() };
    }

    public static bool FlightLossNeedsArbitration(Encounter e, NavigationProfile effective, SpatialScene scene) => effective.RacialFlight is not null
        && !effective.Modes.Contains(NavigationMode.Fly)
        && e.Participants.Single(p => p.Profile.CharacterId == effective.CharacterId).Profile.Position.Z > scene.Bounds.Minimum.Z + scene.Settings.Tolerance;
}
