using Dualidade.Domain;

namespace Dualidade.Rules;

// A autoria usa a identidade do personagem na campanha, não o controlador nem o nome.
// Definições em catálogo são apenas candidatas; não conferem acesso por si mesmas.
public static class VoxOriginalRules
{
    private static bool Independent(ManifestationDefinition d) => d.Category == ManifestationCategory.VoxZero
        && d.VoxOriginalCreatorId is not null && d.VoxGrade is null && d.ManualOnly && d.Visibility == AssetVisibility.MasterOnly
        && d.Origin.EntityKind == EntityKind.Character && d.Origin.TechniqueId is null && d.Origin.RelicId is null
        && d.Origin.SourceId is null && d.InheritsId is null && !d.Access.RequiresRelease
        && AssetCatalogRules.Text(d.Access.MasteryId, 80) && !SheetCatalog.Masteries.Any(m => m.Id == d.Access.MasteryId);

    public static bool ValidCatalog(ManifestationDefinition[] definitions)
    {
        var originals = definitions.Where(d => d.VoxOriginalCreatorId is not null).ToArray();
        return originals.All(d => Independent(d)
            && definitions.Where(x => x.Id == d.Id).All(x => x.Category == d.Category
                && x.VoxOriginalCreatorId == d.VoxOriginalCreatorId && x.Access.MasteryId == d.Access.MasteryId)
            && definitions.Where(x => x.Access.MasteryId == d.Access.MasteryId).All(x => x.Id == d.Id)
            && !definitions.Any(x => x.InheritsId == d.Id));
    }

    // Chamado exclusivamente pela operação de ficha com motivo, permissão GM e fronteira segura.
    internal static Result<SheetState> Register(CampaignState state, Guid characterId, SheetState sheet,
        ManifestationDefinition? definition, DefinitionPin pin, string research)
    {
        if (sheet.VoxKnowledge?.Original is not null) return Result<SheetState>.Fail("vox_original_already_registered");
        if (definition is null || definition.Id != pin.Id || definition.Version != pin.Version || !definition.Verified
            || definition.VoxOriginalCreatorId != characterId || !Independent(definition))
            return Result<SheetState>.Fail("invalid_vox_original");
        var masteryId = definition.Access.MasteryId!;
        if (!ValidCatalog(state.Assets?.Catalog?.Manifestations ?? [])
            || (state.MasteryCatalog ?? []).Any(m => m.Id == masteryId)
            || state.Characters.Any(c => c.Sheet?.Masteries.Any(m => m.GroupId == masteryId) == true)
            || state.Characters.Any(c => c.Sheet?.VoxKnowledge?.Original is { } other
                && (other.CreatorId == characterId || other.Definition.Id == pin.Id || other.MasteryId == masteryId)))
            return Result<SheetState>.Fail("vox_original_identity_conflict");
        var result = VoxRules.PrepareOriginal(sheet, sheet.VoxKnowledge, characterId, definition, masteryId, research);
        return result.IsSuccess ? Result<SheetState>.Success(sheet with { VoxKnowledge = result.Value! })
            : Result<SheetState>.Fail(result.Error!);
    }
}
