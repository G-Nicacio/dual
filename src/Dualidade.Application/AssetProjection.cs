using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

public static class AssetProjection
{
    public static string CharacterFingerprint(CampaignState state, Guid characterId)
    {
        var hypothetical = state with { Members = [new(Guid.Empty, CampaignRole.Player)], Access = [new(characterId, Guid.Empty, true)], Grants = [] };
        return System.Text.Json.JsonSerializer.Serialize(Project(hypothetical, Guid.Empty, false));
    }
    public static AssetView Project(CampaignState state, Guid actor, bool gm)
    {
        var a = state.Assets ?? new(); var catalog = a.Catalog ?? new();
        bool Control(Guid id) => AccessPolicy.CanControl(state, actor, id);
        var controlled = state.Characters.Where(c => Control(c.Id)).Select(c => c.Id).ToArray();
        bool Visible(AssetVisibility visibility, bool control) => gm || visibility == AssetVisibility.Campaign || visibility == AssetVisibility.Controller && control;
        var techniques = (a.Techniques ?? []).Where(t => Visible(t.Visibility, controlled.Any(c => AssetEngine.TechniqueAccess(a, t.Id, c)))).Select(t =>
            new TechniqueView(t.Id, t.Name, t.Concept, t.Description, t.Limitations, controlled.Where(c => AssetEngine.TechniqueAccess(a, t.Id, c)).ToArray())).ToArray();
        var relics = (a.Relics ?? []).Where(r => Visible(r.Visibility, (a.Bonds ?? []).Any(b => b.RelicId == r.Id && b.End is null && Control(b.BearerId)))).Select(r =>
        {
            var bond = (a.Bonds ?? []).FirstOrDefault(b => b.RelicId == r.Id && b.End is null && (gm || Control(b.BearerId)));
            var techniqueId = (a.Ownership ?? []).FirstOrDefault(o => o.SoulId == r.OriginalSoulId)?.TechniqueId;
            return new RelicView(r.Id, r.Name, bond?.PersonalizedForm ?? r.Form, AssetEngine.IntegrityBand(PropertyRules.Integrity(r.Integrity, r.Overlays), r.MaximumIntegrity),
                bond?.Id, bond?.BearerId, bond?.Consent ?? false, bond?.Release ?? false, techniques.Any(t => t.Id == techniqueId) ? techniqueId : null);
        }).ToArray();
        var items = (a.Items ?? []).Where(i => gm || Control(i.OwnerCharacterId)).ToArray();
        var models = (catalog.Items ?? []).Where(m => gm || m.Verified && (m.Visibility == AssetVisibility.Campaign
            || m.Visibility == AssetVisibility.Controller && items.Any(i => i.ModelId == m.Id && i.ModelVersion == m.Version))).ToArray();
        // Não enviar definições com referências a fontes ocultas, nem mesmo para renderizar uma lista vazia.
        bool RelicKnown(ManifestationDefinition d) => (a.Bonds ?? []).Any(b => b.End is null && Control(b.BearerId)
            && (a.Relics ?? []).Any(r => r.Id == b.RelicId && r.Integrity > 0)
            && AssetEngine.RelicManifestationKnown(a, b, d));
        bool IndependentKnown(ManifestationDefinition d) => d.Duration.SurvivesAccessLoss && (a.Instances ?? []).Any(i => i.DefinitionId == d.Id && i.DefinitionVersion == d.Version && Control(i.CasterId) && i.Status == InstanceStatus.Active
            && (d.Origin.RelicId is null || (a.Bonds ?? []).Any(b => b.Id == i.BondId && b.BearerId == i.CasterId
                && AssetEngine.RelicManifestationKnown(a, b, d))));
        var knownSalvos = (state.Encounters ?? []).Where(e => !e.Ended).SelectMany(e => e.Participants)
            .Where(p => Control(p.Profile.CharacterId)).SelectMany(p => StrahlSalvoAccess.KnownPins(state, p.Profile)).ToHashSet();
        var knownVariants = (state.Encounters ?? []).Where(e => !e.Ended).SelectMany(e => e.Participants)
            .Where(p => Control(p.Profile.CharacterId)).SelectMany(p => StrahlVariantAccess.KnownPins(state, p.Profile)).ToHashSet();
        var knownHartowanie = (state.Encounters ?? []).Where(e => !e.Ended).SelectMany(e => e.Participants)
            .Where(p => Control(p.Profile.CharacterId)).Select(p => HartowanieAccess.KnownPin(state, p.Profile)).OfType<DefinitionPin>().ToHashSet();
        var knownTrwanie = (state.Encounters ?? []).Where(e => !e.Ended).SelectMany(e => e.Participants)
            .Where(p => Control(p.Profile.CharacterId)).Select(p => TrwanieAccess.KnownPin(state, p.Profile)).OfType<DefinitionPin>().ToHashSet();
        var knownRegeneration = (state.Encounters ?? []).Where(e => !e.Ended).SelectMany(e => e.Participants)
            .Where(p => Control(p.Profile.CharacterId)).Select(p => RegenerationAccess.KnownPin(state, p.Profile)).OfType<DefinitionPin>().ToHashSet();
        var knownRacial = (state.Encounters ?? []).Where(e => !e.Ended).SelectMany(e => e.Participants)
            .Where(p => Control(p.Profile.CharacterId)).SelectMany(p => p.Profile.RacialCapabilities ?? []).ToHashSet();
        var definitions = (catalog.Manifestations ?? []).Where(d => gm || d.Verified
            && Visible(d.Visibility, d.Origin.RelicId is null ? d.Access.Known && controlled.Any() : RelicKnown(d) || IndependentKnown(d))
            && (d.Origin.RelicId is null || RelicKnown(d) || IndependentKnown(d))
            && (d.Targeting.StrahlSalvo is null || d.Visibility == AssetVisibility.Campaign || knownSalvos.Contains(new(d.Id, d.Version)))
            && (d.Targeting.StrahlVariant is null || d.Visibility == AssetVisibility.Campaign || knownVariants.Contains(new(d.Id, d.Version)))
            && (!d.Targeting.Hartowanie || d.Visibility == AssetVisibility.Campaign || knownHartowanie.Contains(new(d.Id, d.Version)))
            && (!d.Targeting.Trwanie || d.Visibility == AssetVisibility.Campaign || knownTrwanie.Contains(new(d.Id, d.Version)))
            && (!d.Targeting.Regeneration || d.Visibility == AssetVisibility.Campaign || knownRegeneration.Contains(new(d.Id, d.Version)))
            && (d.Targeting.Racial is null || d.Visibility == AssetVisibility.Campaign || knownRacial.Contains(new(d.Id, d.Version)))
            && (d.Origin.TechniqueId is null || techniques.Any(t => t.Id == d.Origin.TechniqueId) || IndependentKnown(d)) && (d.Origin.RelicId is null || relics.Any(r => r.Id == d.Origin.RelicId) || IndependentKnown(d))
            && (d.InheritsId is null || (catalog.Manifestations ?? []).Any(p => p.Id == d.InheritsId && p.Version == d.InheritsVersion && p.Visibility >= d.Visibility)))
            .Select(d => !gm && d.Origin.RelicId is not null ? d with { InheritsId = null, InheritsVersion = null, ExplicitOverrides = null }
                : !gm && (d.Targeting.Regeneration || d.Targeting.Racial is not null) ? d with { Source = "", Mechanics = "", Targeting = d.Targeting with { Racial = d.Targeting.Racial is { } racial ? racial with { DurationSource = null, MaintenanceSource = null, AmplificationSource = null, Barrier = racial.Barrier is { } barrier ? barrier with { Source = "" } : null } : null } } : d).Select(d => gm ? d : d with { AmplifiableParameters = null }).ToArray();
        bool EntityVisible(EntityProperty p) => p.EntityKind switch
        {
            EntityKind.Character => Guid.TryParse(p.EntityId, out var id) && Control(id),
            EntityKind.Item => items.Any(i => i.Id == p.EntityId),
            EntityKind.Relic => relics.Any(r => r.Id == p.EntityId && r.BearerId is not null),
            EntityKind.Manifestation => (a.Instances ?? []).Any(i => i.Id == p.EntityId && Control(i.CasterId) && definitions.Any(d => d.Id == i.DefinitionId && d.Version == i.DefinitionVersion)),
            _ => (a.Entities ?? []).Any(e => e.Id == p.EntityId && Visible(e.Visibility, e.ControllerCharacterId is { } c && Control(c)))
        };
        var properties = (a.Properties ?? []).Where(p => gm || p.Binding != PropertyBinding.Integrity && EntityVisible(p) && Visible(p.Visibility, true))
            .Select(p => (Property: p, Definition: (catalog.Properties ?? []).Single(d => d.Key == p.DefinitionKey && d.Version == p.DefinitionVersion)))
            .Where(pair => gm || Visible(pair.Definition.Visibility, true)).ToArray();
        var instances = (a.Instances ?? []).Where(i => gm || Control(i.CasterId) && definitions.Any(d => d.Id == i.DefinitionId && d.Version == i.DefinitionVersion)).ToArray();
        var loads = state.Characters.Where(c => c.Sheet is not null && (gm || Control(c.Id))).Select(c => InventoryRules.Load(c.Id, c.Sheet!, a.Items ?? [])).ToArray();
        return new(models, definitions, (catalog.Properties ?? []).Where(d => gm || properties.Any(p => p.Definition.Key == d.Key && p.Definition.Version == d.Version)).ToArray(),
            items.Select(i => new ItemView(i.Id, i.Name, models.Any(m => m.Id == i.ModelId && m.Version == i.ModelVersion) ? i.ModelId : "",
                models.Any(m => m.Id == i.ModelId && m.Version == i.ModelVersion) ? i.ModelVersion : "", i.OwnerCharacterId, i.Position, i.Slot,
                AssetEngine.IntegrityBand(InventoryRules.EffectiveIntegrity(i), catalog.Items!.Single(m => m.Id == i.ModelId && m.Version == i.ModelVersion).MaximumIntegrity),
                i.Quantity, i.Ammunition, PropertyRules.ItemWeight(i), gm ? InventoryRules.EffectiveIntegrity(i) : null,
                catalog.Items!.Single(m => m.Id == i.ModelId && m.Version == i.ModelVersion) is { Kind: ItemKind.Weapon } weaponModel ? weaponModel.Rarity : null,
                InventoryRules.IsDestroyed(i), !InventoryRules.CanStack(catalog.Items!.Single(m => m.Id == i.ModelId && m.Version == i.ModelVersion).Kind) && i.Quantity != 1,
                gm ? i.Integrity : null, i.Loaded is { } round ? models.FirstOrDefault(m => m.Id == round.Id && m.Version == round.Version)?.Name : null)).ToArray(), techniques, relics,
            properties.Select(p => new PropertyView(p.Property.Id, p.Property.EntityId, p.Property.EntityKind, p.Definition.Name, p.Definition.Unit,
                PropertyRules.Read(state, p.Property), PropertyRules.Read(state, p.Property) is null, p.Property.ManualConsequence)).ToArray(),
            instances.Select(i => new ManifestationView(i.Id, i.DefinitionId, i.DefinitionVersion, i.CasterId, i.Status, i.Start, i.End)).ToArray(), loads, gm ? a : null,
            gm ? definitions.Where(VoxOriginalExecutionRules.Supported).Select(d => new DefinitionPin(d.Id, d.Version)).ToArray() : null,
            gm ? definitions.Where(VoxOriginalPassiveRules.Supported).Select(d => new DefinitionPin(d.Id, d.Version)).ToArray() : null,
            gm ? definitions.Where(VoxOriginalAutomaticRules.Supported).Select(d => new DefinitionPin(d.Id, d.Version)).ToArray() : null,
            gm ? definitions.Where(VoxInstantRules.Supported).Select(d => new DefinitionPin(d.Id, d.Version)).ToArray() : null,
            gm ? definitions.Where(VoxInstantRules.SupportedReaction).Select(d => new DefinitionPin(d.Id, d.Version)).ToArray() : null,
            gm ? state.Audit.Where(a => a.Arbitration is not null).Select(a => new ArbitrationAuditView(a.Id, a.Sequence, a.ActorId, a.Action, a.TargetId, a.At, a.Reason, a.Detail, a.Arbitration!, a.CommandId,
                a.CommandId is { } command ? (state.Table?.Corrections ?? []).Where(c => c.FromRevision < a.Sequence && a.Sequence <= c.ThroughRevision && c.InvalidatedCommands.Contains(command)).Select(c => c.CommandId).ToArray() : null)).ToArray() : null,
            Perks: (catalog.Perks ?? []).Where(p => gm || p.Visibility != AssetVisibility.MasterOnly && models.Any(m => m.Perk is { } pin && pin.Id == p.Id && pin.Version == p.Version)).ToArray() is { Length: > 0 } perks ? perks : null);
    }
}
