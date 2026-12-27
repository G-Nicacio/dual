using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules;

public static class AssetCatalogRules
{
    public static bool Text(string? value, int maximum = 1000, bool required = true) => (!required || !string.IsNullOrWhiteSpace(value)) && value?.Length <= maximum;
    public static bool ValidValue(PropertyDefinition definition, PropertyValue? value)
    {
        if (value is null) return false;
        return definition.Type switch
        {
            PropertyType.Number => value.Number is { } n && value.Text is null && value.Boolean is null && (definition.Minimum is null || n >= definition.Minimum) && (definition.Maximum is null || n <= definition.Maximum),
            PropertyType.Text => Text(value.Text, 1000) && value.Number is null && value.Boolean is null && (definition.AllowedText is null || definition.AllowedText.Contains(value.Text!)),
            PropertyType.Boolean => value.Boolean is not null && value.Text is null && value.Number is null,
            _ => false
        };
    }
    public static bool ValidProperty(PropertyDefinition p)
    {
        var forbidden = new[] { "id", "vivo", "alive", "owner", "ownerid", "permission", "permissions", "revision", "userid", "campaignid", "role", "morto", "dead" };
        return Text(p.Key, 100) && !forbidden.Contains(p.Key.ToLowerInvariant()) && !p.Key.Contains('.') && Text(p.Version, 100) && Text(p.Name, 100)
            && Text(p.Source) && Text(p.Unit, 100, false) && Enum.IsDefined(p.Type) && Enum.IsDefined(p.OnErase) && Enum.IsDefined(p.Visibility)
            && p.AppliesTo is { Length: > 0 and <= 6 } && p.AppliesTo.All(Enum.IsDefined) && p.AppliesTo.Distinct().Count() == p.AppliesTo.Length
            && !(p.Minimum > p.Maximum) && (p.OnErase != EraseBehavior.DefaultValue || ValidValue(p, p.DefaultValue))
            && (p.Key != "dimensionality" || p.Type == PropertyType.Number && p.OnErase == EraseBehavior.DefaultValue && p.DefaultValue == new PropertyValue(Number: 3));
    }
    public static bool ValidItem(ItemModel m) => Text(m.Id, 100) && Text(m.Version, 100) && Text(m.Name, 100) && Text(m.Source)
        && Enum.IsDefined(m.Kind) && Enum.IsDefined(m.Visibility) && m.WeightKg is not < 0 && m.Price is not < 0 && m.MaximumIntegrity > 0
        && m.Rarity is >= 0 and <= 4 && Text(m.Interaction, 1000, false) && Text(m.Description, 10000, false)
        && (m.Weapon is not { } w || Text(w.Family, 100) && w.Dice is { Length: > 0 and <= 100 } && w.Dice.All(d => d is not null && d.Count > 0 && d.Sides > 0)
            && w.AllowedAttributes is { Length: > 0 and <= 6 } && w.AllowedAttributes.All(Enum.IsDefined) && w.ReachMetres >= 0 && w.Hands is >= 1 and <= 2)
        && (m.Defense is not { } d || Text(d.Category, 100) && d.PassiveBonus >= 0 && d.BlockBonus >= 0 && d.ParryBonus >= 0 && d.MitigationFraction is >= 0 and <= 1)
        && ItemMechanicsRules.Valid(m);
    public static bool ValidManifestation(ManifestationDefinition d) => TechniqueAmplificationRules.Valid(d) && Text(d.Id, 100) && Text(d.Version, 100) && Text(d.Name, 100)
        && (d.Targeting.Racial is null || RacialCapabilityRules.ValidDefinition(d))
        && Text(d.Source) && Text(d.PublicDescription, 10000, false) && Text(d.Mechanics, 20000, false) && Enum.IsDefined(d.Category) && Enum.IsDefined(d.Visibility)
        && (d.VoxGrade is null || d.Category == ManifestationCategory.Vox && d.VoxGrade is >= 0 and <= 9)
        && (d.VoxOriginalCreatorId is null || d.Category == ManifestationCategory.VoxZero && d.VoxOriginalCreatorId != Guid.Empty && d.ManualOnly && d.Visibility == AssetVisibility.MasterOnly)
        && d.Origin is not null && Enum.IsDefined(d.Origin.EntityKind) && d.Access is not null && d.Access.Requirements is { Length: <= 100 }
        && TechniqueOriginRules.ValidShape(d)
        && (d.VoxGrade is null || d.Origin == new ManifestationOrigin(EntityKind.Character))
        && d.Access.Requirements.All(r => Text(r, 1000)) && d.Activation is not null && Enum.IsDefined(d.Activation.Kind)
        && d.Targeting is not null && Enum.IsDefined(d.Targeting.Resolution) && d.Targeting.RangeMetres is not < 0 && (d.Targeting.Attribute is null || Enum.IsDefined(d.Targeting.Attribute.Value))
        && (!d.Targeting.VoxHalfDamageOnSave || d.Category == ManifestationCategory.Vox && d.VoxGrade is not null
            && d.Origin.EntityKind == EntityKind.Character && d.Origin.TechniqueId is null && d.Origin.RelicId is null && d.Origin.SourceId is null
            && d.Targeting.Resolution == ResolutionKind.Save && d.Activation.Kind == ActivationKind.Active
            && d.Activation.ActionCost == "main" && d.Effects is { Length: 1 } && d.Effects[0] is not null
            && VoxDamageRules.Supported(d))
        && (!d.Targeting.VoxSharedSave || d.Category == ManifestationCategory.Vox && d.VoxGrade is not null
            && d.Origin.EntityKind == EntityKind.Character && d.Origin.TechniqueId is null && d.Origin.RelicId is null && d.Origin.SourceId is null
            && d.Activation.Kind == ActivationKind.Active && d.Activation.ActionCost == "main" && VoxCompositeRules.Supported(d))
        && (d.Targeting.StrahlSalvo is null || StrahlSalvoCombatRules.ValidDefinition(d))
        && (d.Targeting.StrahlVariant is null || StrahlVariantCombatRules.ValidDefinition(d))
        && (!d.Targeting.Hartowanie || HartowanieLifecycleRules.ValidDefinition(d))
        && (!d.Targeting.Trwanie || TrwanieCombatRules.ValidDefinition(d))
        && (!d.Targeting.Regeneration || RegenerationRules.ValidDefinition(d))
        && d.Duration is not null && d.Duration.Seconds is not < 0 && new[] { "seconds", "targetTurn", "globalRound", "event", "sustained", "manual" }.Contains(d.Duration.Unit)
        && d.Effects is { Length: <= 100 } && d.Effects.All(e => e is not null && e.Order >= 0 && Enum.IsDefined(e.Operation) && Text(e.Description, 10000) && ManifestationEffects.ValidOutcome(e.OnResult)
            && (e.DamageKind is null || Enum.IsDefined(e.DamageKind.Value)) && Enum.IsDefined(e.HealingMethod) && ((int)e.Restrictions & ~7) == 0
            && (e.PropertyAction is null || Enum.IsDefined(e.PropertyAction.Value))
            && (e.Operation == EffectOperation.SealCapability
                ? d.VoxOriginalCreatorId is not null && CapabilitySealRules.ValidEffect(e) : e.CapabilitySeal is null)
            && (e.TargetProperty is null || d.VoxOriginalCreatorId is not null && e.Operation == EffectOperation.Property
                && e.ReferenceId is null && Text(e.TargetProperty.DefinitionKey, 100) && Text(e.TargetProperty.DefinitionVersion, 100))
            && (e.PropertyDurationSeconds is null || d.VoxOriginalCreatorId is not null
                && e.Operation == EffectOperation.Property && e.PropertyDurationSeconds > 0)
            && (d.VoxOriginalCreatorId is null || e.Operation != EffectOperation.Property || !d.Verified
                || VoxOriginalEffectRules.ValidPropertyEffect(e))
            && (e.VoxCondition is null || d.Category == ManifestationCategory.Vox && d.VoxGrade is not null
                && d.Origin.EntityKind == EntityKind.Character && d.Origin.TechniqueId is null && d.Origin.RelicId is null && d.Origin.SourceId is null
                && VoxConditionRules.ValidEffect(e) && (!(e.VoxCondition.Remove || e.VoxCondition.BleedingGrade is not null || e.VoxCondition.PeriodicDamage is not null) || d.Activation.Kind == ActivationKind.Active
                    && d.Activation.ActionCost == "main" && VoxConditionRules.Supported(d)))
            && (e.VoxDamageType is null || e.VoxDice is not null && VoxDamageRules.ValidDiceEffect(e))
            && (e.VoxIntegrityRepair is null || VoxIntegrityRules.ValidDiceEffect(e))
            && (e.VoxDice is null || d.Category == ManifestationCategory.Vox && d.VoxGrade is not null
                && d.Origin.EntityKind == EntityKind.Character && d.Origin.TechniqueId is null && d.Origin.RelicId is null && d.Origin.SourceId is null
                && (VoxHealingRules.ValidDiceEffect(e) || VoxDamageRules.ValidDiceEffect(e) || VoxIntegrityRules.ValidDiceEffect(e)))
            && (!d.Verified || (e.Operation is not (EffectOperation.Damage or EffectOperation.Heal) || e.Amount > 0 || e.VoxDice is not null)
                && (e.Operation != EffectOperation.Energy || e.Amount is not null)
                && (e.Operation != EffectOperation.Integrity || e.Amount is not null and not 0 && Text(e.ReferenceId, 100) || VoxIntegrityRules.ValidDiceEffect(e))
                && (e.Operation != EffectOperation.Property || e.PropertyAction is not null && (Text(e.ReferenceId, 100) || e.TargetProperty is not null))))
        && d.Effects.Select(e => e.Order).Distinct().Count() == d.Effects.Length && d.MaximumUses is not < 0 && d.CooldownSeconds is not < 0
        && (d.EnergyPolicyIds ?? []).All(id => Text(id, 100)) && (d.MaintenancePolicyIds ?? []).All(id => Text(id, 100));
    private static T[] Merge<T>(T[] previous, T[] incoming, Func<T, string> key)
    {
        var result = previous.ToList();
        foreach (var value in incoming)
        {
            var old = result.FirstOrDefault(x => key(x) == key(value));
            if (old is not null)
            {
                if (JsonSerializer.Serialize(old) != JsonSerializer.Serialize(value)) throw new InvalidOperationException("catalog_revision_conflict");
            }
            else result.Add(value);
        }
        return result.ToArray();
    }
    public static Result<AssetCatalog> Import(AssetCatalog previous, AssetCatalog incoming)
    {
        try
        {
            var rawItems = incoming.Items ?? []; var perks = incoming.Perks ?? [];
            if (rawItems.Any(i => i is null || i.Rarity is < 0 or > 4 || i.MaximumIntegrity < 0)) return Result<AssetCatalog>.Fail("invalid_asset_catalog");
            var items = rawItems.Select(i => i.MaximumIntegrity == 0 ? i with { MaximumIntegrity = 100 * (1 << i.Rarity) } : i).ToArray();
            var definitions = incoming.Manifestations ?? []; var properties = incoming.Properties ?? [];
            if (items.Length + definitions.Length + properties.Length + perks.Length > 10000 || perks.Any(p => p is null || !PerkRules.ValidDefinition(p)) || perks.Select(p => (p.Id, p.Version)).Distinct().Count() != perks.Length || items.Any(i => i is null || !ValidItem(i))
                || properties.Any(p => p is null || !ValidProperty(p)) || definitions.Any(d => d is null
                    || d.Origin is null || d.Access is null || d.Access.Requirements is null || d.Activation is null
                    || d.Targeting is null || d.Duration is null || d.Effects is null)) return Result<AssetCatalog>.Fail("invalid_asset_catalog");
            if (items.Select(i => (i.Id, i.Version)).Distinct().Count() != items.Length || definitions.Select(d => (d.Id, d.Version)).Distinct().Count() != definitions.Length
                || properties.Select(p => (p.Key, p.Version)).Distinct().Count() != properties.Length) return Result<AssetCatalog>.Fail("invalid_asset_catalog");
            var resolved = new Dictionary<(string, string), ManifestationDefinition>(); var visiting = new HashSet<(string, string)>();
            ManifestationDefinition Resolve(ManifestationDefinition d)
            {
                var key = (d.Id, d.Version); if (resolved.TryGetValue(key, out var ready)) return ready;
                if (!visiting.Add(key)) throw new InvalidOperationException("catalog_dependency_cycle");
                if (d.InheritsId is not null)
                {
                    var parent = definitions.FirstOrDefault(p => p.Id == d.InheritsId && p.Version == d.InheritsVersion)
                        ?? (previous.Manifestations ?? []).FirstOrDefault(p => p.Id == d.InheritsId && p.Version == d.InheritsVersion)
                        ?? throw new InvalidOperationException("catalog_reference_missing");
                    parent = Resolve(parent);
                    if (d.Visibility > parent.Visibility) throw new InvalidOperationException("catalog_visibility_conflict");
                    var overrides = d.ExplicitOverrides ?? []; var allowed = new[] { "origin", "access", "activation", "targeting", "duration", "effects", "energyPolicyIds", "maintenancePolicyIds", "maximumUses", "cooldownSeconds", "resourceCosts", "presentation" };
                    if (overrides.Any(o => !allowed.Contains(o)) || overrides.Distinct().Count() != overrides.Length) throw new InvalidOperationException("invalid_asset_catalog");
                    bool Own(string name) => overrides.Contains(name);
                    d = d with
                    {
                        Origin = Own("origin") ? d.Origin : parent.Origin,
                        Access = Own("access") ? d.Access : parent.Access,
                        Activation = Own("activation") ? d.Activation : parent.Activation,
                        Targeting = Own("targeting") ? d.Targeting : parent.Targeting,
                        Duration = Own("duration") ? d.Duration : parent.Duration,
                        Effects = Own("effects") ? d.Effects : parent.Effects,
                        EnergyPolicyIds = Own("energyPolicyIds") ? d.EnergyPolicyIds : parent.EnergyPolicyIds,
                        MaintenancePolicyIds = Own("maintenancePolicyIds") ? d.MaintenancePolicyIds : parent.MaintenancePolicyIds,
                        MaximumUses = Own("maximumUses") ? d.MaximumUses : parent.MaximumUses,
                        CooldownSeconds = Own("cooldownSeconds") ? d.CooldownSeconds : parent.CooldownSeconds,
                        ResourceCosts = Own("resourceCosts") ? d.ResourceCosts : parent.ResourceCosts,
                        Presentation = Own("presentation") ? d.Presentation : parent.Presentation
                    };
                }
                if (!ValidManifestation(d)) throw new InvalidOperationException("invalid_asset_catalog");
                visiting.Remove(key); resolved[key] = d; return d;
            }
            var manifests = Merge(previous.Manifestations ?? [], definitions.Select(Resolve).ToArray(), m => m.Id + "\n" + m.Version);
            if (!VoxOriginalRules.ValidCatalog(manifests)) return Result<AssetCatalog>.Fail("invalid_vox_original_catalog");
            var library = Merge(previous.Perks ?? [], perks, p => p.Id + "\n" + p.Version);
            if (items.Any(i => !EquipmentAttributeRules.Valid(i))) return Result<AssetCatalog>.Fail("equipment_attribute_incompatible");
            foreach (var item in items.Where(i => i.Perk is not null))
            {
                if (library.FirstOrDefault(p => p.Id == item.Perk!.Id && p.Version == item.Perk.Version) is not { } perk) return Result<AssetCatalog>.Fail("catalog_reference_missing");
                if (!PerkRules.Fits(perk, item)) return Result<AssetCatalog>.Fail("perk_incompatible");
            }
            return Result<AssetCatalog>.Success(new(Merge(previous.Items ?? [], items, m => m.Id + "\n" + m.Version),
                manifests, Merge(previous.Properties ?? [], properties, p => p.Key + "\n" + p.Version), library.Length > 0 ? library : null));
        }
        catch (InvalidOperationException error) { return Result<AssetCatalog>.Fail(error.Message); }
    }
    // Restaura a união de revisões já publicadas sem normalizar valores, resolver
    // herança novamente ou reescrever o conteúdo histórico.
    public static Result<AssetCatalog> MergePublished(AssetCatalog saved, AssetCatalog current)
    {
        static Result<T[]?> Merge<T>(T[]? saved, T[]? current, Func<T, string> key) where T : class
        {
            if (saved is null && current is null) return Result<T[]?>.Success(null);
            var values = saved?.ToList() ?? [];
            if (values.Select(key).Distinct(StringComparer.Ordinal).Count() != values.Count
                || (current ?? []).Select(key).Distinct(StringComparer.Ordinal).Count() != (current?.Length ?? 0))
                return Result<T[]?>.Fail("catalog_revision_conflict");
            foreach (var value in current ?? [])
            {
                var matches = values.Where(old => key(old) == key(value)).ToArray();
                if (matches.Length > 1) return Result<T[]?>.Fail("catalog_revision_conflict");
                if (matches.Length == 1)
                {
                    if (JsonSerializer.Serialize(matches[0]) != JsonSerializer.Serialize(value))
                        return Result<T[]?>.Fail("catalog_revision_conflict");
                }
                else values.Add(value);
            }
            return Result<T[]?>.Success(values.ToArray());
        }

        var items = Merge(saved.Items, current.Items, item => item.Id + "\n" + item.Version);
        if (!items.IsSuccess) return Result<AssetCatalog>.Fail(items.Error!);
        var manifestations = Merge(saved.Manifestations, current.Manifestations, definition => definition.Id + "\n" + definition.Version);
        if (!manifestations.IsSuccess) return Result<AssetCatalog>.Fail(manifestations.Error!);
        var properties = Merge(saved.Properties, current.Properties, property => property.Key + "\n" + property.Version);
        if (!properties.IsSuccess) return Result<AssetCatalog>.Fail(properties.Error!);
        var perks = Merge(saved.Perks, current.Perks, perk => perk.Id + "\n" + perk.Version);
        if (!perks.IsSuccess) return Result<AssetCatalog>.Fail(perks.Error!);
        return Result<AssetCatalog>.Success(new(items.Value, manifestations.Value, properties.Value, perks.Value));
    }

}
