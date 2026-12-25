using Dualidade.Domain;

namespace Dualidade.Rules;

// Experimental explicit import/authorization only. No initial generation authority.
public static class ReviewedVoxStudy
{
    public const string Version = "g09-vox-study-1";
    // Structural storage bound, not permission to learn: conventional 28 plus 2 + 3 + 5.
    public const int MaximumStoredSlots = 38;

    private static TalentDefinition Node(string id, string name, string text, int line, int value, string[] prerequisites,
        TalentEffectKind kind = TalentEffectKind.ReviewedVoxLearningSlots) => new(id, name, "Conjuração", 1, 1, prerequisites, text,
        $"C{line} SHA256:{ReviewedStarterTalents.SourceHash}", Version, true, true, Effects: [new(kind, text, value)]);

    public static TalentDefinition[] Definitions() =>
    [
        Node("CJ01", "Estudioso Celestial", "+2 espaços de aprendizado de Vox.", 48045, 2, []),
        Node("CJ02", "Memória Arcana", "+3 espaços adicionais de aprendizado.", 48046, 3, ["CJ01"]),
        Node("CJ03", "Pesquisa Avançada", "+3 em testes de Conhecimento relacionados aos Vox.", 48047, 3, ["CJ01"], TalentEffectKind.ReviewedContextualCheck),
        Node("CJ04", "Erudito", "+5 espaços adicionais de aprendizado.", 48048, 5, ["CJ02", "CJ03"])
    ];

    private static readonly IReadOnlyDictionary<string, string> Fingerprints = Definitions().ToDictionary(d => d.Id, TalentExecutorRules.Fingerprint, StringComparer.Ordinal);

    public static bool IsExact(TalentDefinition definition) => Fingerprints.TryGetValue(definition.Id, out var expected)
        && expected == TalentExecutorRules.Fingerprint(definition);

    internal static int AdditionalSlots(CampaignState state, SheetState sheet)
    {
        if (RacialAccessRules.Inspect(sheet).Vox != RacialEligibility.Eligible || !ReviewedStarterTalents.HasAcquired(state, sheet, "CJ01")) return 0;
        var memory = ReviewedStarterTalents.HasAcquired(state, sheet, "CJ02");
        var scholar = memory && ReviewedStarterTalents.HasAcquired(state, sheet, "CJ03") && ReviewedStarterTalents.HasAcquired(state, sheet, "CJ04");
        return 2 + (memory ? 3 : 0) + (scholar ? 5 : 0);
    }
}
