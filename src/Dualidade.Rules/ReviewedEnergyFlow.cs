using Dualidade.Domain;

namespace Dualidade.Rules;

// Exact revisions may be manually imported and authorized by the GM. Automatic generation
// remains separately blocked; importing or authorizing a revision never grants an acquisition.
public static class ReviewedEnergyFlow
{
    public const string Version = "g09-energy-flow-1";

    private static TalentDefinition Node(string id, string name, string text, int line, TalentEffectKind kind, decimal value, string[] prerequisites) =>
        new(id, name, "Energética", 1, 1, prerequisites, text, $"C{line} SHA256:{ReviewedStarterTalents.SourceHash}", Version, true, true,
            Effects: [new(kind, text, value)]);

    public static TalentDefinition[] Definitions() =>
    [
        Node("EN06", "Canalização", "Aumenta a vazão energética em 10% sobre seu valor calculado.", 48002, TalentEffectKind.ReviewedEnergyFlow, 10, []),
        Node("EN07", "Circulação", "Aumenta a vazão em mais 10% do valor original.", 48003, TalentEffectKind.ReviewedEnergyFlow, 10, ["EN06"]),
        Node("EN08", "Manipulação Precisa", "+3 em testes de resistência contra interferências externas na própria energia.", 48004, TalentEffectKind.ReviewedContextualCheck, 3, ["EN06"]),
        Node("EN09", "Condutores", "Aumenta a vazão em mais 15% do valor original.", 48005, TalentEffectKind.ReviewedEnergyFlow, 15, ["EN07"])
    ];

    private static readonly IReadOnlyDictionary<string, string> Fingerprints = Definitions().ToDictionary(d => d.Id, TalentExecutorRules.Fingerprint, StringComparer.Ordinal);

    public static bool ReservedRevision(TalentDefinition definition) => definition.Version == Version && Fingerprints.ContainsKey(definition.Id);
    public static bool IsExact(TalentDefinition definition) => Fingerprints.TryGetValue(definition.Id, out var expected) && expected == TalentExecutorRules.Fingerprint(definition);

    // Each ancestor must be both exactly acquired and currently
    // authorized; a revoked ancestor cannot keep a descendant active through its old pin.
    internal static bool Acquired(CampaignState state, SheetState sheet, string id)
    {
        if (state.TalentExecutorAuthorizations is null || !sheet.Talents.Any(t => t.DefinitionId == id)) return false;
        var revisions = SheetCatalog.Revisions(state).Where(d => d.Id == id && IsExact(d)).ToArray();
        if (revisions.Length != 1) return false;
        var definition = revisions[0];
        return definition.MinimumLevel <= sheet.Level && TalentExecutorRules.Authorized(state, definition)
            && sheet.Talents.Count(t => t.DefinitionId == id) == 1
            && sheet.Talents.Contains(new TalentAcquisition(id, definition.Version, definition.Cost))
            && definition.Prerequisites.All(required => Acquired(state, sheet, required));
    }

    public static decimal Fraction(CampaignState state, SheetState sheet) =>
        (Acquired(state, sheet, "EN06") ? .10m : 0) + (Acquired(state, sheet, "EN07") ? .10m : 0)
        + (Acquired(state, sheet, "EN09") ? .15m : 0);

    internal static EnergyAdjustment Adjust(CampaignState state, SheetState sheet) => new(Fraction(state, sheet), EnergyTalents.Savings(state, sheet), EnergyTalents.PreparationLost(state, sheet),
        RacialCapabilityRules.Doskonalosc(sheet) ? TalentEffects.Find(state, sheet, TalentEffectKind.PerfectionSurcharge)?.Effect.Value : null);

    // The GM chooses the context of an existing resistance check. No automatic test, skill bonus,
    // mitigation, access grant or reduction in the cost of a manifestation is created.
    public static int ResistanceBonus(CampaignState state, SheetState sheet, ReviewedCheckContext context) =>
        context == ReviewedCheckContext.EnergyInterferenceResistance && Acquired(state, sheet, "EN08") ? 3 : 0;

    public static Result<EnergyDerived> Derive(CampaignState state, SheetState sheet) =>
        EnergyRules.DeriveWithReviewedFlow(sheet, Adjust(state, sheet));

    public static Result<EnergyUseOutcome> Pay(CampaignState state, SheetState sheet, EnergyPolicy[] policies, bool simultaneous, decimal time) =>
        EnergyRules.PayWithReviewedFlow(sheet, policies, simultaneous, time, Adjust(state, sheet));

    internal static Result<EnergyUseOutcome> Pay(CampaignState state, SheetState sheet, EnergyPolicy[] policies, bool simultaneous, decimal time,
        VitalPaymentProvenance provenance) =>
        EnergyRules.PayWithReviewedFlow(sheet, policies, simultaneous, time, Adjust(state, sheet), provenance);
}
