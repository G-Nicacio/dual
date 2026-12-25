using Dualidade.Domain;

namespace Dualidade.Rules;

// Experimental DF18; not part of the installed starter pool.
public static class ReviewedObstinacy
{
    public const string Version = "g09-obstinacy-1";
    private const string Text = "+1 no limite de falhas dos testes de sobrevivência.";

    public static TalentDefinition Definition() => new("DF18", "Obstinação", "Defesa", 1, 1, ["DF16"], Text,
        $"C47914 SHA256:{ReviewedStarterTalents.SourceHash}", Version, true, true,
        Effects: [new(TalentEffectKind.ReviewedObstinacy, Text, 1)]);

    private static readonly string Fingerprint = TalentExecutorRules.Fingerprint(Definition());

    public static bool IsExact(TalentDefinition definition) => definition.Id == "DF18" && TalentExecutorRules.Fingerprint(definition) == Fingerprint;

    internal static int AdditionalFailures(CampaignState state, SheetState sheet) =>
        ReviewedStarterTalents.HasAcquired(state, sheet, "DF16") && ReviewedStarterTalents.HasAcquired(state, sheet, "DF18") ? 1 : 0;
}
