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

    // Treino anterior só abate a conta da própria família: posto 4 com treino 2 custa 2 ali e 4 nas outras.
    public static string? Mastery(int rank, int budget, IEnumerable<VerifiedMasteryGroup> groups, IReadOnlyCollection<string> focus,
        IReadOnlyDictionary<string, int> trained, GenerationSeed seed, string recipeId, ulong slot) =>
        Pick(groups.Where(group => group is { MechanicallyEligible: true, CognitivelyEligible: true } && !focus.Contains(group.Definition.Id)
            && Purchase(group.Definition.Id, rank, trained) <= budget).Select(group => group.Definition.Id),
            seed, recipeId, slot, "secondary-training-v1/mastery");

    // A competência cabe ao lado das travas do candidato? Cada família paga só o que falta depois do próprio treino, e a sobra de uma não paga outra.
    public static bool MasteryFits(string id, int rank, int budget, IReadOnlyDictionary<string, int> pins, IReadOnlyDictionary<string, int> trained) =>
        pins.GetValueOrDefault(id, rank) >= rank
        && pins.Sum(pin => Purchase(pin.Key, pin.Value, trained)) + (pins.ContainsKey(id) ? 0 : Purchase(id, rank, trained)) <= budget;

    private static int Purchase(string id, int rank, IReadOnlyDictionary<string, int> trained) => Math.Max(0, rank - trained.GetValueOrDefault(id));

    private static string? Pick(IEnumerable<string> options, GenerationSeed seed, string recipeId, ulong slot, string stream)
    {
        var ordered = options.Order(StringComparer.Ordinal).Select(id => new WeightedCategory(id, 1)).ToArray();
        return ordered.Length == 0 ? null : new CategoricalDistribution(ordered).Sample(seed.CreateStream(recipeId, slot, stream));
    }
}
