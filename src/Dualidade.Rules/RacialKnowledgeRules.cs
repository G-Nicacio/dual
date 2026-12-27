using Dualidade.Domain;

namespace Dualidade.Rules;

// O que a pessoa sabe fazer da própria raça (CEO/CCO, 27/12/2026). Intrínseca vem com a natureza; as outras são aprendidas e registradas.
// Saber não abre o uso: forma, custo, revisão da campanha e o perfil de combate continuam decidindo a cena.
public static class RacialKnowledgeRules
{
    // A mesma ordem de RacialAbility.
    private static readonly (string Name, RacialEnergyNature Nature, bool Intrinsic, string? Mastery)[] Table =
    [
        ("Strahl", RacialEnergyNature.Demonic, false, "racial-strahl"),
        ("Regeneração", RacialEnergyNature.Demonic, true, "racial-regeneration"),
        ("Instinto", RacialEnergyNature.Demonic, true, null),
        ("Blutspur", RacialEnergyNature.Demonic, false, "racial-blutspur"),
        ("Höllenschrei", RacialEnergyNature.Demonic, false, "racial-hollenschrei"),
        // Zbrojownia usa a maestria da arma que materializa.
        ("Zbrojownia", RacialEnergyNature.Divine, false, null),
        ("Voo", RacialEnergyNature.Divine, true, null),
        ("Doskonałość", RacialEnergyNature.Divine, false, "racial-doskonalosc"),
        ("Hartowanie", RacialEnergyNature.Divine, false, "racial-hartowanie"),
        ("Trwanie", RacialEnergyNature.Divine, false, "racial-trwanie"),
        ("Cisza", RacialEnergyNature.Divine, false, "racial-cisza"),
        ("Przeskok", RacialEnergyNature.Divine, false, "racial-przeskok"),
        ("Kotwica", RacialEnergyNature.Divine, false, "racial-kotwica"),
        ("Bastion", RacialEnergyNature.Divine, false, "racial-bastion"),
        ("Klatka", RacialEnergyNature.Divine, false, "racial-klatka"),
        ("Odbicie", RacialEnergyNature.Divine, false, "racial-odbicie"),
        ("Rozbicie", RacialEnergyNature.Divine, false, "racial-rozbicie")
    ];

    public static readonly MasteryDefinition[] Masteries = [.. Table.Where(row => row.Mastery is not null)
        .Select(row => new MasteryDefinition(row.Mastery!, row.Name, false, Source: "CEO/CCO, 27/12/2026: maestria individual de capacidade racial"))];

    public static string Name(RacialAbility ability) => Table[(int)ability].Name;
    public static RacialEnergyNature Nature(RacialAbility ability) => Table[(int)ability].Nature;
    public static bool Intrinsic(RacialAbility ability) => Table[(int)ability].Intrinsic;
    public static string? Mastery(RacialAbility ability) => Table[(int)ability].Mastery;
    public static RacialAbility? ByName(string? name) => Find(row => string.Equals(row.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase));
    public static RacialAbility? ByMastery(string? id) => id is null ? null : Find(row => row.Mastery == id);
    private static RacialAbility? Find(Predicate<(string Name, RacialEnergyNature Nature, bool Intrinsic, string? Mastery)> match) =>
        Array.FindIndex(Table, match) is >= 0 and var index ? (RacialAbility)index : null;

    // A natureza que a pessoa tem, em qualquer forma. Quem ainda não a definiu não prova nenhuma.
    public static RacialEnergyNature? NatureOf(RacialIdentity? identity) => identity?.Origin switch
    {
        RacialOrigin.PureDemon => RacialEnergyNature.Demonic,
        RacialOrigin.PureGoddess => RacialEnergyNature.Divine,
        RacialOrigin.Hybrid or RacialOrigin.Profane when identity.Nature is RacialEnergyNature.Demonic or RacialEnergyNature.Divine => identity.Nature,
        _ => null
    };

    public static bool Knows(SheetState sheet, RacialAbility ability) => Enum.IsDefined(ability) && NatureOf(sheet.RacialIdentity) == Nature(ability)
        && (Intrinsic(ability) || sheet.RacialKnowledge?.Contains(ability) == true
            || Mastery(ability) is { } mastery && sheet.Masteries.Any(progress => progress.GroupId == mastery && progress.Rank > 0));
    public static RacialAbility[] Known(SheetState sheet) => [.. Enum.GetValues<RacialAbility>().Where(ability => Knows(sheet, ability))];

    // Sem natureza definida o registro não teria o que provar; a intrínseca não se registra, porque já vem com ela.
    public static bool Valid(SheetState sheet) => sheet.RacialKnowledge is not { } known
        || known.Length > 0 && known.Distinct().Count() == known.Length
            && known.All(ability => Enum.IsDefined(ability) && !Intrinsic(ability) && NatureOf(sheet.RacialIdentity) == Nature(ability));
}
