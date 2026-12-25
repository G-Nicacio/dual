using Dualidade.Domain;

namespace Dualidade.Rules;

// Experimental EN16: conventional repose only; broader rest and stacking remain unresolved.
public static class ReviewedReposeRecovery
{
    public const string Version = "g09-repose-recovery-1";
    private const string Text = "Aumenta em 20% a recuperação energética durante descanso.";

    public static TalentDefinition Definition() => new("EN16", "Respiração Controlada", "Energética", 1, 1, [], Text,
        $"C48012 SHA256:{ReviewedStarterTalents.SourceHash}", Version, true, true,
        Effects: [new(TalentEffectKind.ReviewedReposeRecovery, Text, 20)]);

    private static readonly string Fingerprint = TalentExecutorRules.Fingerprint(Definition());

    public static bool IsExact(TalentDefinition definition) => definition.Id == "EN16" && TalentExecutorRules.Fingerprint(definition) == Fingerprint;

    internal static decimal Factor(CampaignState state, SheetState sheet, ActivityInterval interval) =>
        (interval.Activity == ActivityKind.Repose || interval.Activity == ActivityKind.Watch && interval.WatchAs == ActivityKind.Repose)
        && ReviewedStarterTalents.HasAcquired(state, sheet, "EN16") ? 1.2m : 1m;
}
