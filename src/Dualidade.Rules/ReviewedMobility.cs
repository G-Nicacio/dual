using Dualidade.Domain;

namespace Dualidade.Rules;

// Experimental, exact revisions only. No automatic import or starter generation.
public static class ReviewedMobility
{
    public const string Version = "g09-mobility-1";

    private static TalentDefinition Node(string id, string name, string text, int line, TalentEffectKind kind, decimal value, string[] prerequisites) =>
        new(id, name, "Mobilidade", 1, 1, prerequisites, text, $"C{line} SHA256:{ReviewedStarterTalents.SourceHash}", Version, true, true,
            Effects: [new(kind, text, value)]);

    public static TalentDefinition[] Definitions() =>
    [
        Node("MB06", "Passos Leves", "Terreno difícil custa 1,5× o deslocamento em vez de 2×.", 47958, TalentEffectKind.ReviewedDifficultTerrain, 1.5m, []),
        Node("MB07", "Acrobata", "+3 em testes de Acrobacia relacionados à movimentação.", 47959, TalentEffectKind.ReviewedContextualCheck, 3, ["MB06"]),
        Node("MB09", "Aterrissagem", "Reduz em 50% o dano de queda.", 47961, TalentEffectKind.ReviewedFallDamage, .5m, ["MB07"])
    ];

    private static readonly IReadOnlyDictionary<string, string> Fingerprints = Definitions().ToDictionary(d => d.Id, TalentExecutorRules.Fingerprint, StringComparer.Ordinal);

    public static bool ReservedRevision(TalentDefinition definition) => definition.Version == Version && Fingerprints.ContainsKey(definition.Id);
    public static bool IsExact(TalentDefinition definition) => Fingerprints.TryGetValue(definition.Id, out var expected) && expected == TalentExecutorRules.Fingerprint(definition);

    // Only a GM-classified conventional, nonblocking walking surcharge qualifies.
    // A legacy 2x multiplier, swim/climb volume or magical barrier is not inferred to be conventional.
    public static bool ConventionalTerrain(SpatialEntity entity) => entity.ConventionalDifficultTerrain
        && entity.TerrainMultiplier == 2 && !entity.BlocksMovement && entity.TerrainMode is null;

    // Always rederive from the current authorized acquisition, never from a client or saved profile.
    public static NavigationProfile Profile(CampaignState state, SheetState sheet, NavigationProfile profile) =>
        profile with { ReviewedLightSteps = ReviewedStarterTalents.HasAcquired(state, sheet, "MB06"), IgnoresDifficultTerrain = TalentEffects.Has(state, sheet, TalentEffectKind.IgnoresDifficultTerrain) };

    internal static decimal TerrainMultiplier(SpatialEntity entity, NavigationProfile profile, NavigationMode mode) =>
        mode != NavigationMode.Walk || !ConventionalTerrain(entity) ? entity.TerrainMultiplier
            : profile.IgnoresDifficultTerrain ? 1 : profile.ReviewedLightSteps ? 1.5m : entity.TerrainMultiplier;

    // Preserve the existing one-time floor and causal fall settlement; no new fall source.
    public static decimal FallDamage(CampaignState state, SheetState sheet, decimal metres) =>
        ReviewedStarterTalents.HasAcquired(state, sheet, "MB06") && ReviewedStarterTalents.HasAcquired(state, sheet, "MB07")
        && ReviewedStarterTalents.HasAcquired(state, sheet, "MB09")
            ? RacialFallRules.Damage(metres, SheetRules.HpMaximum(sheet) * .5m)
            : RacialFallRules.Damage(metres, SheetRules.HpMaximum(sheet));
}
