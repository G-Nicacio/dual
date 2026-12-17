using Dualidade.Domain;

namespace Dualidade.Rules;

// Referências de propriedades e cópias são fixadas na revisão autorizada, não no comando
// de resolução. Neste recorte somente personagens e seus itens podem ser afetados.
internal static class VoxOriginalEffectRules
{
    internal static bool FixedReference(StructuredEffect effect) => effect.Operation is EffectOperation.Property or EffectOperation.Integrity or EffectOperation.SealCapability;

    internal static bool ValidPropertyEffect(StructuredEffect effect) => effect.PropertyAction switch
    {
        PropertyAction.Erase => effect.PropertyValue is null,
        PropertyAction.Write or PropertyAction.EraseAndWrite => effect.PropertyValue is not null,
        _ => false
    };

    internal static Result<Guid> ValidateReference(CampaignState state, Guid casterId, Guid[] targets, StructuredEffect effect)
    {
        if (effect.Operation == EffectOperation.SealCapability)
            return CapabilitySealRules.ValidateReference(state, casterId, targets, effect);
        var assets = state.Assets;
        Guid? owner = null;
        if (effect.Operation == EffectOperation.Property)
        {
            if (!ValidPropertyEffect(effect)) return Result<Guid>.Fail("invalid_manifestation_effect");
            var property = (assets?.Properties ?? []).SingleOrDefault(p => p.Id == effect.ReferenceId);
            if (property is null) return Result<Guid>.Fail("property_unavailable");
            var definition = (assets?.Catalog?.Properties ?? []).SingleOrDefault(d => d.Key == property.DefinitionKey && d.Version == property.DefinitionVersion);
            if (definition is null) return Result<Guid>.Fail("property_unavailable");
            if (effect.PropertyAction is PropertyAction.Write or PropertyAction.EraseAndWrite
                && !AssetCatalogRules.ValidValue(definition, effect.PropertyValue))
                return Result<Guid>.Fail("invalid_property_value");
            // Não permitir que uma nova manifestação substitua silenciosamente uma escrita/apagamento vigente.
            if (property.Erased || property.Written is not null || property.ExpiresAt is not null || property.ManualConsequence
                || property.Binding != PropertyBinding.Independent && HasOverlay(state, property))
                return Result<Guid>.Fail("vox_original_property_already_modified");
            if (property.EntityKind == EntityKind.Character && Guid.TryParse(property.EntityId, out var characterId))
                owner = characterId;
            else if (property.EntityKind == EntityKind.Item)
                owner = (assets?.Items ?? []).SingleOrDefault(i => i.Id == property.EntityId)?.OwnerCharacterId;
            else return Result<Guid>.Fail("vox_original_reference_requires_adapter");
        }
        else if (effect.Operation == EffectOperation.Integrity)
        {
            if (effect.Amount is null or 0) return Result<Guid>.Fail("invalid_manifestation_effect");
            owner = (assets?.Items ?? []).SingleOrDefault(i => i.Id == effect.ReferenceId)?.OwnerCharacterId;
        }
        if (owner is not { } target || !state.Characters.Any(c => c.Id == target && c.Sheet is not null))
            return Result<Guid>.Fail("vox_original_reference_unavailable");
        if (target != casterId && !targets.Contains(target)) return Result<Guid>.Fail("invalid_manifestation_target");
        return Result<Guid>.Success(target);
    }

    private static bool HasOverlay(CampaignState state, EntityProperty property) => property.EntityKind switch
    {
        EntityKind.Character => state.Characters.Any(c => c.Id.ToString() == property.EntityId
            && (c.Sheet?.PropertyOverlays ?? []).Any(o => o.PropertyId == property.Id)),
        EntityKind.Item => (state.Assets?.Items ?? []).Any(i => i.Id == property.EntityId
            && (i.Overlays ?? []).Any(o => o.PropertyId == property.Id)),
        _ => false
    };
}
