using Dualidade.Domain;

namespace Dualidade.Rules;

// Recorte passivo sem custo: presença derivada da autoria registrada, sem comando de
// conjuração. Escritas independentes são leituras derivadas, não alterações da origem.
public static class VoxOriginalPassiveRules
{
    public static bool Supported(ManifestationDefinition d) => d.Category == ManifestationCategory.VoxZero
        && d.VoxOriginalCreatorId is not null && d.VoxGrade is null && d.Verified && d.ManualOnly
        && d.Visibility == AssetVisibility.MasterOnly && d.Access.Eligible && !d.Access.RequiresRelease
        && d.Access.Requirements.Length == 0 && d.Origin == new ManifestationOrigin(EntityKind.Character)
        && d.InheritsId is null && d.Activation.Kind == ActivationKind.Passive && d.Activation.ActionCost == "none"
        && string.IsNullOrWhiteSpace(d.Activation.Recitation) && string.IsNullOrWhiteSpace(d.Activation.Trigger)
        && d.Targeting.Targets == "self" && d.Targeting.Resolution == ResolutionKind.Manual
        && d.Duration.Unit == "manual" && d.Duration.Seconds is null && !d.Duration.SurvivesAccessLoss
        && (d.EnergyPolicyIds ?? []).Length == 0 && (d.MaintenancePolicyIds ?? []).Length == 0
        && d.MaximumUses is null && d.CooldownSeconds is null
        && d.Effects.All(e => e.Operation == EffectOperation.Manual && (e.OnResult is "always" or "manual")
            || e.Operation == EffectOperation.Property && e.OnResult == "always" && e.PropertyAction == PropertyAction.Write
                && e.PropertyValue is not null && e.PropertyDurationSeconds is null && e.ReferenceId is not null && e.TargetProperty is null)
        && d.Effects.Where(e => e.Operation == EffectOperation.Property).Select(e => e.ReferenceId).Distinct().Count()
            == d.Effects.Count(e => e.Operation == EffectOperation.Property);

    internal static bool ReferenceAvailable(AssetState assets, Guid author, StructuredEffect effect)
    {
        var property = (assets.Properties ?? []).SingleOrDefault(p => p.Id == effect.ReferenceId);
        if (property is null || property.EntityKind != EntityKind.Character || property.Binding != PropertyBinding.Independent
            || !Guid.TryParse(property.EntityId, out var owner) || owner != author || property.Visibility != AssetVisibility.MasterOnly
            || property.Erased || property.Written is not null || property.ExpiresAt is not null || property.ManualConsequence
            || property.DefinitionKey == "armor-class") return false;
        var definition = (assets.Catalog?.Properties ?? []).SingleOrDefault(d => d.Key == property.DefinitionKey && d.Version == property.DefinitionVersion);
        return definition is not null && definition.Visibility == AssetVisibility.MasterOnly
            && AssetCatalogRules.ValidValue(definition, effect.PropertyValue);
    }

    private static ManifestationDefinition? Eligible(CampaignState state, Guid author)
    {
        var sheet = state.Characters.SingleOrDefault(c => c.Id == author)?.Sheet;
        if (sheet is null || !VoxRules.ValidKnowledge(sheet.VoxKnowledge) || sheet.VoxKnowledge?.Original is not { } original
            || original.CreatorId != author || !CombatValidation.Living(sheet) || sheet.Resources?.Health?.Frozen != false
            || sheet.Resurgence is { AwaitingAwakening: true } or { RemainingIntegrity: > 0 }
            || RacialAccessRules.Inspect(sheet).Vox != RacialEligibility.Eligible
            || CapabilitySealRules.Blocked(state, author, original.Definition.Id)) return null;
        var assets = state.Assets!;
        var definition = (assets.Catalog?.Manifestations ?? []).SingleOrDefault(d => d.Id == original.Definition.Id && d.Version == original.Definition.Version);
        return definition is not null && Supported(definition) && definition.VoxOriginalCreatorId == author
            && definition.Access.MasteryId == original.MasteryId
            && definition.Effects.Where(e => e.Operation == EffectOperation.Property).All(e => ReferenceAvailable(assets, author, e))
            ? definition : null;
    }

    public static CampaignState Reconcile(CampaignState state, Guid commandId)
    {
        state = VoxOriginalSustainedRules.Reconcile(state, commandId);
        if (state.Assets is not { } assets || commandId == Guid.Empty) return state;
        var instances = (assets.Instances ?? []).ToList();
        var history = (assets.History ?? []).ToList();
        var now = state.Timeline?.Seconds ?? 0;
        var changed = false;
        foreach (var author in state.Characters.Select(c => c.Id).Union(instances.Where(i => i.VoxOriginalPassive && i.Status == InstanceStatus.Active).Select(i => i.CasterId)).ToArray())
        {
            var definition = Eligible(state, author);
            var active = instances.Where(i => i.VoxOriginalPassive && i.CasterId == author && i.Status == InstanceStatus.Active).ToArray();
            var keep = active.FirstOrDefault(i => definition is not null && i.DefinitionId == definition.Id && i.DefinitionVersion == definition.Version);
            foreach (var old in active.Where(i => i != keep))
            {
                instances[instances.IndexOf(old)] = old with { End = now, Status = InstanceStatus.Ended };
                history.Add(new(commandId, "EndOriginalPassive", old.Id, now, "Acesso, revisão ou referência passiva indisponível."));
                changed = true;
            }
            if (definition is null || keep is not null) continue;
            var sheet = state.Characters.Single(c => c.Id == author).Sheet!;
            var id = $"passive:{commandId:N}:{author:N}:{instances.Count}";
            var effects = definition.Effects.OrderBy(e => e.Order).ToArray();
            instances.Add(new(id, definition.Id, definition.Version, author, null, [author], "self", "", 0, 0, 0,
                now, null, InstanceStatus.Active, [], effects, definition.Source, "Presença passiva derivada da autoria registrada.",
                AppliedEffectOrders: effects.Where(e => e.Operation == EffectOperation.Property).Select(e => e.Order).ToArray(),
                VoxOriginalMasteryRank: CombatMath.Mastery(sheet, definition.Access.MasteryId), VoxOriginalPassive: true));
            history.Add(new(commandId, "StartOriginalPassive", id, now, "Presença passiva sem ação ou pagamento."));
            changed = true;
        }
        return changed ? state with { Assets = assets with { Instances = instances.ToArray(), History = history.ToArray() } } : state;
    }

    internal static PropertyValue? Read(CampaignState state, EntityProperty property)
    {
        if (property.Binding != PropertyBinding.Independent || property.EntityKind != EntityKind.Character
            || !Guid.TryParse(property.EntityId, out var author) || state.Assets is not { } assets) return null;
        var active = (assets.Instances ?? []).FirstOrDefault(i => i.VoxOriginalPassive && i.CasterId == author && i.Status == InstanceStatus.Active);
        if (active is null) return null;
        var definition = Eligible(state, author);
        if (definition is null || active.DefinitionId != definition.Id || active.DefinitionVersion != definition.Version) return null;
        return active.Effects.SingleOrDefault(e => e.Operation == EffectOperation.Property && e.ReferenceId == property.Id)?.PropertyValue;
    }
}
