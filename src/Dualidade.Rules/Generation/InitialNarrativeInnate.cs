using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Explicit GM declaration, never a manifestation, executor, cost or activation grant.
public sealed record InitialNarrativeInnate(int Slot, string Name, string Concept, string Description = "", string Limitations = "");

public static class InitialNarrativeInnateRules
{
    public static bool Valid(InitialNarrativeInnate? choice) => choice is not null && choice.Slot is >= 0 and < 20
        && AssetCatalogRules.Text(choice.Name, 100) && choice.Name == choice.Name.Trim() && !choice.Name.Any(char.IsControl)
        && AssetCatalogRules.Text(choice.Concept, 10000)
        && AssetCatalogRules.Text(choice.Description, 20000, false) && AssetCatalogRules.Text(choice.Limitations, 10000, false);

    // The new sheet and these three asset records are committed in the same transaction.
    // No synchronization of unrelated existing characters, no new manifestation definition.
    public static Result<AssetState> Register(AssetState assets, Guid character, string characterName,
        InitialNarrativeInnate choice, Guid command, decimal at)
    {
        if (!Valid(choice) || character == Guid.Empty || command == Guid.Empty || !AssetCatalogRules.Text(characterName, 100))
            return Result<AssetState>.Fail("generation_innate_invalid_plan");
        var soulId = $"g09-soul-{character:N}";
        var techniqueId = $"g09-innate-{character:N}";
        if ((assets.Souls ?? []).Any(s => s.Id == soulId || s.CharacterId == character)
            || (assets.Techniques ?? []).Any(t => t.Id == techniqueId)
            || (assets.Ownership ?? []).Any(o => o.SoulId == soulId || o.TechniqueId == techniqueId)
            || (assets.Relics ?? []).Any(r => r.OriginalSoulId == soulId)
            || (assets.Catalog?.Manifestations ?? []).Any(d => d.Origin.TechniqueId == techniqueId))
            return Result<AssetState>.Fail("generation_innate_identity_conflict");
        const string reason = "G09: registro narrativo de Inata inicial explicitamente aprovado pelo mestre; sem executor";
        return Result<AssetState>.Success(assets with
        {
            Souls = [.. assets.Souls ?? [], new(soulId, characterName, character)],
            Techniques = [.. assets.Techniques ?? [], new(techniqueId, choice.Name, choice.Concept, choice.Description,
                choice.Limitations, Visibility: AssetVisibility.MasterOnly)],
            Ownership = [.. assets.Ownership ?? [], new(techniqueId, soulId)],
            History = [.. assets.History ?? [], new(command, AssetAction.SaveSoul.ToString(), soulId, at, reason),
                new(command, AssetAction.SaveTechnique.ToString(), techniqueId, at, reason),
                new(command, AssetAction.AssignTechnique.ToString(), techniqueId, at, reason, new(techniqueId, null, soulId))]
        });
    }
}
