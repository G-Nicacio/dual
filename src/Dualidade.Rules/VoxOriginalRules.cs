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

    // Não é um grupo global: somente a ficha que possui a criação pode usar esta definição.
    internal static MasteryDefinition[] WithMastery(SheetState sheet, MasteryDefinition[] definitions) =>
        sheet.VoxKnowledge?.Original is { } original
        && !definitions.Any(d => d.Id == original.MasteryId)
            ? [.. definitions, new(original.MasteryId, "Vox 0", Conventional: false, Shared: false)] : definitions;

    public static bool OwnMastery(SheetState sheet, string? id) =>
        sheet.VoxKnowledge?.Original is { } original && original.MasteryId == id;

    // Revisão editorial explicitamente aprovada, sem nova criação, transferência ou reset de maestria.
    internal static Result<SheetState> Revise(CampaignState state, Guid characterId, SheetState sheet,
        ManifestationDefinition? definition, DefinitionPin pin)
    {
        if (sheet.VoxKnowledge?.Original is not { } original || original.CreatorId != characterId
            || original.Definition.Id != pin.Id || original.Definition == pin || definition is null
            || definition.Id != pin.Id || definition.Version != pin.Version || !definition.Verified
            || !Independent(definition) || definition.VoxOriginalCreatorId != characterId
            || definition.Access.MasteryId != original.MasteryId
            || !ValidCatalog(state.Assets?.Catalog?.Manifestations ?? []))
            return Result<SheetState>.Fail("vox_original_revision_unavailable");
        return Result<SheetState>.Success(sheet with
        {
            VoxKnowledge = sheet.VoxKnowledge! with
            { Original = original with { Definition = pin } }
        });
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
