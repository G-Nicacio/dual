using Dualidade.Domain;

namespace Dualidade.Rules;

// Canonical experimental revision of the existing L03 recitation adapter.
public static class ReviewedItinerant
{
    public const string Version = "g09-itinerant-1";
    private const string Text = "Permite recitar encantamentos utilizando a ação de movimento em vez da principal.";

    public static TalentDefinition Definition() => new("CJ05", "Conjurador Itinerante", "Conjuração", 1, 1, [], Text,
        $"C48049 SHA256:{ReviewedStarterTalents.SourceHash}", Version, true, true,
        Effects: [new(TalentEffectKind.ReviewedItinerantRecitation, Text)]);

    private static readonly string Fingerprint = TalentExecutorRules.Fingerprint(Definition());

    public static bool IsExact(TalentDefinition definition) => definition.Id == "CJ05" && TalentExecutorRules.Fingerprint(definition) == Fingerprint;

    internal static bool ReservedRevision(TalentDefinition definition) => definition.Id == "CJ05" && definition.Version == Version;
}
