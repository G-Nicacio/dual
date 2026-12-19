using Dualidade.Domain;

namespace Dualidade.Rules;

// Acesso genérico à técnica não prova a origem da manifestação.
public static class TechniqueOriginRules
{
    public static bool ValidShape(ManifestationDefinition definition)
    {
        var origin = definition.Origin;
        if (origin is null || definition.Access is null) return false;
        if (definition.Category is ManifestationCategory.Innate or ManifestationCategory.Expansion)
            return origin.EntityKind == EntityKind.Character && origin.TechniqueId is not null
                && origin.RelicId is null && !definition.Access.RequiresRelease;
        if (definition.Category is ManifestationCategory.Relic or ManifestationCategory.Release
            || definition.Access.RequiresRelease || origin.RelicId is not null || origin.EntityKind == EntityKind.Relic)
            return origin.EntityKind == EntityKind.Relic && origin.RelicId is not null;
        return origin.TechniqueId is null || origin.EntityKind == EntityKind.Character;
    }

    public static bool MatchesOwnership(AssetState assets, ManifestationDefinition definition)
    {
        if (!ValidShape(definition)) return false;
        var origin = definition.Origin;
        var relics = (assets.Relics ?? []).Where(r => r.Id == origin.RelicId).ToArray();
        if (origin.RelicId is not null && relics.Length != 1) return false;
        // Registros legados de Relíquia sem TechniqueId explícito continuam vinculados
        // à Relíquia indicada; não inferir nem gravar uma técnica em seu lugar.
        if (origin.TechniqueId is not { } techniqueId) return true;
        var owners = (assets.Ownership ?? []).Where(o => o.TechniqueId == techniqueId).ToArray();
        if (owners.Length != 1 || !(assets.Techniques ?? []).Any(t => t.Id == techniqueId)) return false;
        var souls = (assets.Souls ?? []).Where(s => s.Id == owners[0].SoulId).ToArray();
        if (souls.Length != 1) return false;
        var soul = souls[0];
        return origin.RelicId is not null
            ? soul.CharacterId is null && relics[0].OriginalSoulId == soul.Id
            : soul.CharacterId is not null && !(assets.Relics ?? []).Any(r => r.OriginalSoulId == soul.Id);
    }

    public static bool CanUse(AssetState assets, ManifestationDefinition definition, Guid characterId)
    {
        if (!MatchesOwnership(assets, definition)) return false;
        if (definition.Origin.TechniqueId is not { } techniqueId) return true;
        if (!(assets.Techniques ?? []).Any(t => t.Id == techniqueId && !t.Sealed)) return false;
        var owner = (assets.Ownership ?? []).Single(o => o.TechniqueId == techniqueId);
        if (definition.Origin.RelicId is { } relicId)
            return (assets.Relics ?? []).Any(r => r.Id == relicId && r.Integrity > 0)
                && (assets.Bonds ?? []).Any(b => b.RelicId == relicId && b.BearerId == characterId && b.End is null);
        return (assets.Souls ?? []).Any(s => s.Id == owner.SoulId && s.CharacterId == characterId);
    }
}
