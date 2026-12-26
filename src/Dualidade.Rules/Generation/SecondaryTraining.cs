using System.Text.Json.Serialization;

namespace Dualidade.Rules.Generation;

// D09-058, 065 e 072: competência fora do foco, ocasional, só quando a receita pede. Tudo digitado pelo mestre: a chance por candidato
// e quanto ele sabe. Sai dos mesmos orçamentos; não concede ponto, acesso nem maestria que o candidato não poderia ter.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SecondaryTrainingRecipe([property: JsonRequired] decimal Percent,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? SkillPoints = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? MasteryRank = null);
// Só quando saiu no sorteio. Pedido e ausente aqui: nenhuma opção cabia, e o candidato segue comum.
public sealed record SecondaryTrainingOutcome(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? SkillId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? MasteryId);

public static class SecondaryTraining
{
    public static bool Valid(SecondaryTrainingRecipe recipe) => recipe is not null && RareEvent.ValidPercent(recipe.Percent)
        && (recipe.SkillPoints ?? recipe.MasteryRank) is not null && recipe.SkillPoints is not (< 1 or > 10) && recipe.MasteryRank is not (< 1 or > 5);

    // Sempre pela seed da receita: regenerar uma etapa não cria, desfaz nem troca a competência.
    public static bool Occurs(SecondaryTrainingRecipe recipe, GenerationSeed seed, string recipeId, ulong slot) =>
        RareEvent.Occurs(recipe.Percent, seed, recipeId, slot, "secondary-training-v1/occurs");

    // Uma perícia que não é prioridade nem está excluída, em que o mínimo pedido cabe junto dos outros mínimos. Todas com a mesma chance.
    public static string? Skill(int points, int budget, IReadOnlyDictionary<string, SkillPreference>? preferences, IReadOnlyCollection<string> focus,
        GenerationSeed seed, string recipeId, ulong slot)
    {
        var known = SheetCatalog.Skills.ToDictionary(id => id, id => preferences?.GetValueOrDefault(id) ?? new(), StringComparer.Ordinal);
        var taken = known.Values.Sum(item => item.Minimum);
        return Pick(known.Where(pair => !focus.Contains(pair.Key) && !pair.Value.Excluded && pair.Value.Maximum >= points && pair.Value.Minimum < points
            && taken - pair.Value.Minimum + points <= budget).Select(pair => pair.Key), seed, recipeId, slot, "secondary-training-v1/skill");
    }

    public static string? Mastery(int rank, int budget, IEnumerable<VerifiedMasteryGroup> groups, IReadOnlyCollection<string> focus,
        GenerationSeed seed, string recipeId, ulong slot) => rank > budget ? null
        : Pick(groups.Where(group => group is { MechanicallyEligible: true, CognitivelyEligible: true } && !focus.Contains(group.Definition.Id)).Select(group => group.Definition.Id),
            seed, recipeId, slot, "secondary-training-v1/mastery");

    private static string? Pick(IEnumerable<string> options, GenerationSeed seed, string recipeId, ulong slot, string stream)
    {
        var ordered = options.Order(StringComparer.Ordinal).Select(id => new WeightedCategory(id, 1)).ToArray();
        return ordered.Length == 0 ? null : new CategoricalDistribution(ordered).Sample(seed.CreateStream(recipeId, slot, stream));
    }
}
