using Dualidade.Domain;

namespace Dualidade.Rules;

public static class RacialArsenalEffects
{
    public static bool TeleportBlocked(SpatialScene scene, NavigationProfile profile, Position3 from, Position3 to) => scene.Entities
        .Where(e => SpatialService.Enabled(e) && (e.Properties ?? []).Contains("blocks-teleport"))
        .Any(e => SpatialService.Overlap(SpatialService.Box(from, profile.Body), SpatialService.Box(e.Position, e.Body))
            != SpatialService.Overlap(SpatialService.Box(to, profile.Body), SpatialService.Box(e.Position, e.Body)));
    public static bool ValidAmplificationChoice(CampaignState state, Guid actor, RacialCapabilityRequest r)
    {
        var a = state.Assets ?? new();
        bool Own(string technique) => (a.Ownership ?? []).Any(o => o.TechniqueId == technique
            && (a.Souls ?? []).Any(s => s.Id == o.SoulId && s.CharacterId == actor))
            && !(a.Relics ?? []).Any(relic => (a.Ownership ?? []).Any(o => o.TechniqueId == technique && o.SoulId == relic.OriginalSoulId));
        bool Relic(string id) => (a.Bonds ?? []).Any(b => b.RelicId == id && b.BearerId == actor && b.End is null)
            && (a.Relics ?? []).Any(relic => relic.Id == id && relic.Integrity > 0);
        if (r.ChosenTechniqueId is { } own) return Own(own) && (a.Techniques ?? []).Any(t => t.Id == own && !t.Sealed);
        if (r.ChosenRelicId is { } relicId) return Relic(relicId);
        // Não conceder as duas amplificações omitindo a escolha.
        return !(a.Techniques ?? []).Any(t => !t.Sealed && Own(t.Id)) && !(a.Relics ?? []).Any(relic => Relic(relic.Id));
    }

    public static Result<CampaignState> Przeskok(CampaignState state, string encounter, Guid actor,
        ManifestationDefinition definition, Position3? destination, int rank, SpatialScene? perceived = null, decimal rangeMultiplier = 1)
    {
        var e = CombatEngine.Find(state, encounter)!; var p = e.Participants.Single(p => p.Profile.CharacterId == actor);
        if (destination is null || !ArenaRules.Attached(state, e)) return Result<CampaignState>.Fail("racial_geometry_requires_definition");
        if (e.Participants.Any(p => (p.Conditions ?? []).Any(c => c.DefinitionId == "grappled" && c.SourceCharacter == actor)))
            return Result<CampaignState>.Fail("racial_drag_requires_arbitration");
        var sheet = CombatValidation.Sheet(state, actor);
        var range = (2 + .2m * rank) * CombatMovement.Maximum(state, e, actor) * RacialCapabilityRules.Amplification(sheet, RacialCapabilityKind.Przeskok) * RacialTalents.Factor(state, sheet, TalentEffectKind.LeapReach) * rangeMultiplier;
        if (CombatMath.Distance(p.Profile.Position, destination) > range) return Result<CampaignState>.Fail("racial_destination_unavailable");
        var scene = perceived ?? PerceptionService.Scene(state, e);
        var profile = RacialCapabilityRules.FlightProfile(state, e, state.Arena!.Instance!.Profiles.Single(n => n.CharacterId == actor));
        if (!SpatialService.Destination(scene, profile, destination)
            || destination.Z != p.Profile.Position.Z && !profile.Modes.Contains(NavigationMode.Fly)) return Result<CampaignState>.Fail("racial_destination_unavailable");
        foreach (var entity in scene.Entities.Where(SpatialService.Enabled))
        {
            if ((entity.Properties ?? []).Contains("blocks-teleport"))
            {
                var from = SpatialService.Overlap(SpatialService.Box(p.Profile.Position, profile.Body), SpatialService.Box(entity.Position, entity.Body));
                var to = SpatialService.Overlap(SpatialService.Box(destination, profile.Body), SpatialService.Box(entity.Position, entity.Body));
                if (from != to) return Result<CampaignState>.Fail("racial_destination_unavailable");
            }
            if (entity.BlocksMovement && SpatialService.Interval(p.Profile.Position, destination, SpatialService.Expanded(entity, profile.Body)) is not null
                && (rank < 5 || !(entity.Properties ?? []).Contains("mundane"))) return Result<CampaignState>.Fail("racial_destination_unavailable");
        }
        var next = state with
        {
            Encounters = state.Encounters!.Select(n => n.Id == e.Id ? n with
            { Participants = n.Participants.Select(p => p.Profile.CharacterId == actor ? p with { Profile = p.Profile with { Position = destination } } : p).ToArray() } : n).ToArray()
        };
        var hazards = DestinationHazards(scene, profile, destination);
        var regeneration = RegenerationRules.Bind(state, e, actor);
        if (regeneration.IsSuccess && regeneration.Value >= 4 && sheet.Resources?.Health?.Frozen != true
            && hazards.Sum(en => (en.Trigger!.Damage ?? []).Sum(c => c.Amount)) >= sheet.CurrentHp)
            return Result<CampaignState>.Fail("regeneration_boundary_requires_arbitration");
        // A prévia apenas valida; o executor comum aplica os perigos no destino na confirmação.
        return Result<CampaignState>.Success(next);
    }

    internal static SpatialEntity[] DestinationHazards(SpatialScene scene, NavigationProfile profile, Position3 destination) => scene.Entities
        .Where(en => SpatialService.Enabled(en) && en.Trigger is not null && (!en.Trigger.Once || !en.Triggered)
            && SpatialService.Overlap(SpatialService.Box(destination, profile.Body), SpatialService.Box(en.Position, en.Body)))
        .OrderBy(en => en.Id, StringComparer.Ordinal).ToArray();

    public static Result<CampaignState> Materialize(CampaignState state, Guid actor, ManifestationDefinition definition,
        RacialCapabilityRequest r, string id)
    {
        var model = (state.Assets?.Catalog?.Items ?? []).SingleOrDefault(m => m.Id == r.ModelId && m.Version == r.ModelVersion && m.Verified);
        if (model is null || model.Kind is not (ItemKind.Weapon or ItemKind.Ammunition) || model.Kind == ItemKind.Weapon && model.Weapon is null || !AssetCatalogRules.ValidItem(model))
            return Result<CampaignState>.Fail("racial_equipment_requires_definition");
        var sheet = CombatValidation.Sheet(state, actor);
        var maximum = model.Kind == ItemKind.Weapon ? checked((200 + 5 * CombatMath.Attribute(sheet, AttributeKind.Will)) * RacialCapabilityRules.Amplification(sheet, RacialCapabilityKind.Zbrojownia) * RacialTalents.Factor(state, sheet, TalentEffectKind.ForgeIntegrity)) : model.MaximumIntegrity;
        var derived = model with { Id = "racial:" + id, Version = definition.Version, MaximumIntegrity = maximum, Source = definition.Source };
        var a = state.Assets!;
        if ((a.Items ?? []).Any(i => i.Id == id)) return Result<CampaignState>.Fail("racial_capability_unavailable");
        state = state with
        {
            Assets = a with
            {
                Catalog = a.Catalog! with { Items = [.. a.Catalog!.Items ?? [], derived] },
                Items = [.. a.Items ?? [], new(id, derived.Id, derived.Version, model.Name, actor, "inventário", null, maximum, Destroyed: false)],
            }
        };
        var resources = sheet.Resources!; var arsenal = resources.Arsenal ?? new([]);
        state = state with
        {
            Characters = state.Characters.Select(c => c.Id == actor ? c with
            {
                Sheet = c.Sheet! with
                {
                    Resources = c.Sheet.Resources! with
                    {
                        Arsenal = arsenal with
                        { Materializations = [.. arsenal.Materializations ?? [], new(id, actor, r.Definition, definition.Source)] }
                    }
                }
            } : c).ToList()
        };
        if (model.Kind == ItemKind.Weapon)
        {
            var family = model.Weapon!; var attacks = new List<CombatAttack>();
            foreach (var attribute in family.AllowedAttributes)
            {
                var ranged = family.Family is "bows" or "crossbows" or "firearms";
                var requested = new CombatAttack("racial:" + id + ":" + (int)attribute, model.Name, definition.Source, definition.Version,
                    attribute, [], WeaponId: id, Melee: !ranged, ParryCompatible: !ranged, KnownToController: true);
                var bound = CombatEquipmentRules.BindWeapon(state, actor, requested);
                if (!bound.IsSuccess) return Result<CampaignState>.Fail(bound.Error!); attacks.Add(bound.Value!);
            }
            state = state with
            {
                Encounters = (state.Encounters ?? []).Select(e => e.Started && !e.Ended ? e with
                {
                    Participants = e.Participants.Select(p => p.Profile.CharacterId == actor ? p with
                    {
                        Profile = p.Profile with
                        { Attacks = [.. p.Profile.Attacks, .. attacks] }
                    } : p).ToArray()
                } : e).ToArray()
            };
        }
        else
        {
            state = state with
            {
                Encounters = (state.Encounters ?? []).Select(e => e.Started && !e.Ended ? e with
                {
                    Participants = e.Participants.Select(p => p.Profile.CharacterId == actor ? p with
                    {
                        Profile = p.Profile with
                        {
                            Attacks = [.. p.Profile.Attacks, .. p.Profile.Attacks.Where(a => a.RequiresAmmunition && !a.Melee && a.WeaponId is not null && !a.Area)
                .GroupBy(a => a.WeaponId).Select(group => group.First() with { Id = "racial-ammo:" + id + ":" + group.Key,
                    AmmunitionItemId = id, Name = group.First().Name + " · " + model.Name, Type = DamageType.Radiant, Recovery = RecoveryOrigin.Divine })]
                        }
                    } : p).ToArray()
                } : e).ToArray()
            };
        }
        return Result<CampaignState>.Success(state);
    }

    public static decimal InterruptionBonus(SheetState sheet, decimal at) => (sheet.Resources?.Arsenal?.Active ?? [])
        .Where(a => a.Kind == RacialCapabilityKind.Cisza && (a.RemainingOwnTurns > 0 || a.ExpiresAt > at) && RacialCapabilityRules.HasNature(sheet, a.Kind))
        .Select(a => 2m + a.MasteryRank + RacialCapabilityRules.TestBonus(sheet, RacialCapabilityKind.Cisza)).DefaultIfEmpty(0).Max();
}
