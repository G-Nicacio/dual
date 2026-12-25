using Dualidade.Domain;

namespace Dualidade.Rules;

// Experimental DF13, not part of the installed starter pool.
public static class ReviewedRiposte
{
    public const string Version = "g09-riposte-1";
    private const string Text = "Contra-ataques provenientes de Aparo recebem +3 no acerto.";

    public static TalentDefinition Definition() => new("DF13", "Riposte", "Defesa", 1, 1, ["DF11"], Text,
        $"C47909 SHA256:{ReviewedStarterTalents.SourceHash}", Version, true, true,
        Effects: [new(TalentEffectKind.ReviewedRiposte, Text, 3)]);

    private static readonly string Fingerprint = TalentExecutorRules.Fingerprint(Definition());

    public static bool IsExact(TalentDefinition definition) => definition.Id == "DF13" && TalentExecutorRules.Fingerprint(definition) == Fingerprint;

    // The only production caller is the engine-owned parry counter path, not a client flag.
    internal static decimal Accuracy(CampaignState state, SheetState sheet) =>
        ReviewedStarterTalents.HasAcquired(state, sheet, "DF11") && ReviewedStarterTalents.HasAcquired(state, sheet, "DF13") ? 3 : 0;
}
