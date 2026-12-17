using Dualidade.Domain;

namespace Dualidade.Rules;

public static class PropertyRules
{
    public static decimal? EffectiveWeight(SheetState sheet)
    {
        var effect = (sheet.PropertyOverlays ?? []).SingleOrDefault(p => p.Binding == PropertyBinding.Weight);
        return effect?.Unavailable == true ? null : effect?.WrittenValue ?? sheet.Profile.WeightKg;
    }
    public static decimal? ItemWeight(ItemInstance item)
    {
        var overlay = (item.Overlays ?? []).SingleOrDefault(p => p.Binding == PropertyBinding.Weight);
        return overlay?.Unavailable == true ? null : overlay?.WrittenValue ?? item.WeightKg;
    }
    public static decimal? Integrity(decimal original, PhysicalPropertyOverlay[]? overlays)
    {
        var effect = (overlays ?? []).SingleOrDefault(p => p.Binding == PropertyBinding.Integrity);
        return effect?.Unavailable == true ? null : effect?.WrittenValue ?? original;
    }
    public static Result<bool> ValidateReference(CampaignState state, EntityProperty p)
    {
        var assets = state.Assets!; var definition = (assets.Catalog?.Properties ?? []).FirstOrDefault(d => d.Key == p.DefinitionKey && d.Version == p.DefinitionVersion);
        if (definition is null || !definition.AppliesTo.Contains(p.EntityKind) || !Enum.IsDefined(p.Binding) || !Enum.IsDefined(p.Visibility)
            || !AssetCatalogRules.Text(p.Id, 100) || p.Written is not null || p.Erased || p.ExpiresAt is not null || p.ManualConsequence) return Result<bool>.Fail("invalid_property_reference");
        var exists = p.EntityKind switch
        {
            EntityKind.Character => Guid.TryParse(p.EntityId, out var id) && state.Characters.Any(c => c.Id == id && c.Sheet is not null),
            EntityKind.Item => (assets.Items ?? []).Any(i => i.Id == p.EntityId),
            EntityKind.Relic => (assets.Relics ?? []).Any(r => r.Id == p.EntityId),
            EntityKind.Manifestation => (assets.Instances ?? []).Any(i => i.Id == p.EntityId),
            _ => (assets.Entities ?? []).Any(e => e.Id == p.EntityId && e.Kind == p.EntityKind)
        };
        if (!exists) return Result<bool>.Fail("invalid_property_reference");
        var intrinsic = p.DefinitionKey.ToLowerInvariant() switch
        {
            "strength" => PropertyBinding.Strength,
            "speed" => PropertyBinding.Speed,
            "constitution" => PropertyBinding.Constitution,
            "precision" => PropertyBinding.Precision,
            "intelligence" => PropertyBinding.Intelligence,
            "will" => PropertyBinding.Will,
            "weight" => PropertyBinding.Weight,
            "integrity" => PropertyBinding.Integrity,
            _ => PropertyBinding.Independent
        };
        if (intrinsic != PropertyBinding.Independent && p.Binding != intrinsic) return Result<bool>.Fail("duplicate_property_source");
        if (p.Binding == PropertyBinding.Independent)
            return AssetCatalogRules.ValidValue(definition, p.Value) ? Result<bool>.Success(true) : Result<bool>.Fail("invalid_property_value");
        if (p.Value is not null || definition.Type != PropertyType.Number || (assets.Properties ?? []).Any(old => old.EntityKind == p.EntityKind && old.EntityId == p.EntityId && old.Binding == p.Binding))
            return Result<bool>.Fail("duplicate_property_source");
        var valid = p.EntityKind == EntityKind.Character && p.Binding is >= PropertyBinding.Strength and <= PropertyBinding.Weight
            || p.EntityKind == EntityKind.Item && p.Binding is PropertyBinding.Weight or PropertyBinding.Integrity
            || p.EntityKind == EntityKind.Relic && p.Binding == PropertyBinding.Integrity;
        return valid ? Result<bool>.Success(true) : Result<bool>.Fail("invalid_property_reference");
    }
    public static PropertyValue? Read(CampaignState state, EntityProperty property)
    {
        if (property.Binding == PropertyBinding.Independent) return VoxOriginalPassiveRules.Read(state, property) ?? VoxOriginalSustainedRules.Read(state, property) ?? property.Written ?? (property.Erased ? null : property.Value);
        if (property.EntityKind == EntityKind.Character)
        {
            var sheet = state.Characters.Single(c => c.Id == Guid.Parse(property.EntityId)).Sheet!;
            if (property.Binding == PropertyBinding.Weight) return EffectiveWeight(sheet) is { } weight ? new(Number: weight) : null;
            var attribute = SheetRules.Derive(sheet).Value!.Single(a => (int)a.Kind + 1 == (int)property.Binding);
            return attribute.Available ? new(Number: attribute.Effective) : null;
        }
        if (property.EntityKind == EntityKind.Item)
        {
            var item = state.Assets!.Items!.Single(i => i.Id == property.EntityId);
            var value = property.Binding == PropertyBinding.Weight ? ItemWeight(item) : InventoryRules.EffectiveIntegrity(item);
            return value is { } numeric ? new(Number: numeric) : null;
        }
        var relic = state.Assets!.Relics!.Single(r => r.Id == property.EntityId);
        return Integrity(relic.Integrity, relic.Overlays) is { } integrity ? new(Number: integrity) : null;
    }
    public static Result<CampaignState> Change(CampaignState state, string id, PropertyAction operation, PropertyValue? value, decimal? expiresAt, bool restore = false)
    {
        var assets = state.Assets!; var original = (assets.Properties ?? []).FirstOrDefault(p => p.Id == id);
        if (original is null) return Result<CampaignState>.Fail("property_unavailable");
        if (!restore && original.EntityKind == EntityKind.Item)
        {
            var item = assets.Items!.Single(i => i.Id == original.EntityId);
            var model = assets.Catalog!.Items!.Single(m => m.Id == item.ModelId && m.Version == item.ModelVersion);
            if (!InventoryRules.CanStack(model.Kind) && item.Quantity != 1) return Result<CampaignState>.Fail("equipment_stack_requires_separation");
        }
        var definition = assets.Catalog!.Properties!.Single(d => d.Key == original.DefinitionKey && d.Version == original.DefinitionVersion);
        if (!Enum.IsDefined(operation) || expiresAt <= (state.Timeline?.Seconds ?? 0)) return Result<CampaignState>.Fail("invalid_property_change");
        var erase = !restore && operation is PropertyAction.Erase or PropertyAction.EraseAndWrite;
        var written = restore ? null : operation is PropertyAction.Write or PropertyAction.EraseAndWrite ? value : definition.OnErase == EraseBehavior.DefaultValue ? definition.DefaultValue : null;
        if (!restore && operation is PropertyAction.Write or PropertyAction.EraseAndWrite && !AssetCatalogRules.ValidValue(definition, written)) return Result<CampaignState>.Fail("invalid_property_value");
        if (original.Binding is >= PropertyBinding.Strength and <= PropertyBinding.Will && written?.Number is <= 0) return Result<CampaignState>.Fail("invalid_property_value");
        if (original.Binding == PropertyBinding.Weight && written?.Number is < 0) return Result<CampaignState>.Fail("invalid_property_value");
        if (original.Binding == PropertyBinding.Integrity && written?.Number is { } number)
        {
            if (original.EntityKind == EntityKind.Item && InventoryRules.IsDestroyed(assets.Items!.Single(i => i.Id == original.EntityId))) return Result<CampaignState>.Fail("destroyed_item_no_repair");
            var max = original.EntityKind == EntityKind.Item ? assets.Catalog!.Items!.Single(m => { var i = assets.Items!.Single(i => i.Id == original.EntityId); return m.Id == i.ModelId && m.Version == i.ModelVersion; }).MaximumIntegrity
                : assets.Relics!.Single(r => r.Id == original.EntityId).MaximumIntegrity;
            if (number <= 0 || number > max) return Result<CampaignState>.Fail("invalid_property_value");
        }
        var next = original with
        {
            Erased = erase,
            Written = original.Binding == PropertyBinding.Independent ? written : null,
            ExpiresAt = restore ? null : expiresAt,
            ManualConsequence = !restore && erase && definition.OnErase == EraseBehavior.Manual
        };
        PhysicalPropertyOverlay[] ApplyOverlay(PhysicalPropertyOverlay[]? previous) => [.. (previous ?? []).Where(o => o.PropertyId != id),
            .. restore ? Array.Empty<PhysicalPropertyOverlay>() : [new PhysicalPropertyOverlay(id, original.Binding, erase && written is null, written?.Number)]];
        if (original.Binding != PropertyBinding.Independent)
        {
            if (original.EntityKind == EntityKind.Character)
            {
                state = state with { Characters = state.Characters.ToList() }; var c = state.Characters.Single(c => c.Id == Guid.Parse(original.EntityId)); var before = c.Sheet!;
                var after = before with { PropertyOverlays = ApplyOverlay(before.PropertyOverlays) };
                var derived = SheetRules.Derive(after); if (!derived.IsSuccess) return Result<CampaignState>.Fail(derived.Error!);
                var reconciled = EnergyRules.Reconcile(before, after, original.Binding == PropertyBinding.Constitution);
                if (!reconciled.IsSuccess) return Result<CampaignState>.Fail(reconciled.Error!);
                after = reconciled.Value!;
                if (after.Resources is null && after.CurrentHp > SheetRules.HpMaximum(after)) return Result<CampaignState>.Fail("resource_reconciliation_required");
                var valid = SheetRules.Validate(after, [.. SheetCatalog.Masteries, .. state.MasteryCatalog ?? []]); if (!valid.IsSuccess) return Result<CampaignState>.Fail(valid.Error!);
                state.Characters[state.Characters.IndexOf(c)] = c with { Sheet = after };
            }
            else if (original.EntityKind == EntityKind.Item) assets = assets with { Items = assets.Items!.Select(i => i.Id == original.EntityId ? InventoryRules.WithOverlays(i, ApplyOverlay(i.Overlays)) : i).ToArray() };
            else assets = assets with { Relics = assets.Relics!.Select(r => r.Id == original.EntityId ? r with { Overlays = ApplyOverlay(r.Overlays) } : r).ToArray() };
        }
        assets = assets with { Properties = assets.Properties!.Select(p => p.Id == id ? next : p).ToArray() };
        var timeline = state.Timeline ?? new();
        if (!restore && expiresAt is not null && (timeline.Effects ?? []).Any(e => e.Id == "property:" + id && e.PropertyId != id)) return Result<CampaignState>.Fail("invalid_timed_effect");
        timeline = timeline with { Effects = (timeline.Effects ?? []).Where(e => e.PropertyId != id).ToArray() };
        if (!restore && expiresAt is { } end) timeline = timeline with
        {
            Effects = [.. timeline.Effects ?? [],
            new TimedResourceEffect("property:" + id, original.EntityKind == EntityKind.Character ? Guid.Parse(original.EntityId) : Guid.Empty,
                TimedEffectKind.PropertyExpiry, end, Source: "Expiração de propriedade autorizada", PropertyId: id)]
        };
        return Result<CampaignState>.Success(state with { Assets = assets, Timeline = timeline });
    }
}
