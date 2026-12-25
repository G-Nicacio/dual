using Dualidade.Domain;

namespace Dualidade.Rules;

// Staged documentary revisions: the public catalogue and generic executor reject them.
// This resolver reports synthetic possession/authority only, never a learning effect.
public static class ReviewedMasteryLearning
{
    public const string Version = "g09-mastery-learning-2";
    private const string HistoricalVersion = "g09-mastery-learning-1";

    private static TalentDefinition Node(string id, string name, string text, int line, decimal value, string[] prerequisites) =>
        new(id, name, "Mental", 1, 1, prerequisites, text, $"C{line} SHA256:{ReviewedStarterTalents.SourceHash}", Version, true, false,
            Effects: [new(TalentEffectKind.ReviewedMasteryLearning, text, value)]);

    public static TalentDefinition[] Definitions() =>
    [
        Node("MT01", "Aprendiz Dedicado", "+15% de experiência natural de maestria.", 48098, 15, []),
        Node("MT02", "Assimilação Rápida", "+15% adicionais de experiência natural de maestria.", 48099, 15, ["MT01"]),
        Node("MT03", "Conhecimento Transferível", "O bônus de aprendizado por patamar de maestrias relacionadas passa de 5% para 7%.", 48100, 7, ["MT01"]),
        Node("MT04", "Estudo Metódico", "+25% de experiência de maestria proveniente de treinamento formal.", 48101, 25, ["MT02"]),
        Node("MT05", "Polímata", "+25% de experiência de maestria enquanto o personagem estiver nos patamares Leigo ou Iniciante.", 48102, 25, ["MT03", "MT04"])
    ];

    private static readonly IReadOnlyDictionary<string, string> Fingerprints = Definitions().ToDictionary(d => d.Id, TalentExecutorRules.Fingerprint, StringComparer.Ordinal);

    // Reserve the entire staging version and effect kind, even if the ID or effect metadata is changed.
    public static bool ReservedRevision(TalentDefinition definition) => definition.Version is Version or HistoricalVersion
        || (definition.Effects ?? []).Any(e => e is not null && e.Kind == TalentEffectKind.ReviewedMasteryLearning);

    public static bool IsExact(TalentDefinition definition) => Fingerprints.TryGetValue(definition.Id, out var expected)
        && expected == TalentExecutorRules.Fingerprint(definition);

    // Current definitions only; no historical fallback or implicit legacy authorization.
    // The caller supplies an isolated snapshot and sheet; this is not an access-control check or GM command.
    public static string[] ActiveIds(CampaignState state, SheetState sheet)
    {
        if (state.TalentExecutorAuthorizations is null || sheet.Level is < 1 or > 10)
            return [];
        var active = new HashSet<string>(StringComparer.Ordinal);
        foreach (var expected in Definitions())
        {
            var current = (state.TalentCatalog ?? []).Where(d => d is not null && d.Id == expected.Id).ToArray();
            if (current.Length != 1 || !IsExact(current[0]) || current[0].MinimumLevel > sheet.Level
                || (state.TalentRevisionHistory ?? []).Any(d => d is not null && d.Id == expected.Id && d.Version == expected.Version))
                continue;
            var owned = sheet.Talents.Where(t => t is not null && t.DefinitionId == expected.Id).ToArray();
            if (owned.Length != 1 || owned[0] != new TalentAcquisition(expected.Id, expected.Version, expected.Cost))
                continue;
            var pin = new DefinitionPin(expected.Id, expected.Version);
            var approvals = state.TalentExecutorAuthorizations.Where(a => a is not null && a.Definition == pin).ToArray();
            if (approvals.Length != 1 || approvals[0].Fingerprint != Fingerprints[expected.Id]
                || approvals[0].ActorId is null || approvals[0].ActorId == Guid.Empty
                || string.IsNullOrWhiteSpace(approvals[0].Reason) || approvals[0].Reason.Length > 1000)
                continue;
            if (expected.Prerequisites.All(active.Contains))
                active.Add(expected.Id);
        }
        return Definitions().Where(d => active.Contains(d.Id)).Select(d => d.Id).ToArray();
    }
}
