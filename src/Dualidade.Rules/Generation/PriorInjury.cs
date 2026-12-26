using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Catálogo do parecer CCO/CEO de 26/12/2026, §3. Os quatro primeiros guardam o número que já tinham.
public enum PriorInjuryKind { OldScar, LostFinger, BlindEye, ImpairedLeg, DeafEar, LostHand, LostArm, LostLeg, BlindBothEyes, DeafBothEars }
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PriorInjuryWeight([property: JsonRequired] PriorInjuryKind Kind, [property: JsonRequired] int Weight);
// Percent é a chance por candidato, em porcentagem. Os pesos são condicionais: dividem o evento que já saiu, não são dez eventos.
// O mestre envia o peso de todas as condições, e peso zero tira a condição do sorteio.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PriorInjuryRecipe([property: JsonRequired] decimal Percent, [property: JsonRequired] PriorInjuryWeight[] Weights);
public enum PriorInjuryProblem
{
    Regeneration, // O corpo dele se reconstrói, e nada registrado explica uma marca permanente.
    Registered,   // O candidato já tem o máximo de lesões registradas, ou exatamente esta.
    Unconfirmed   // A natureza dele não está definida, então não dá para conferir se a marca é possível.
}
public sealed record PriorInjuryOutcome(PriorInjuryKind Kind, string Region, string Condition,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PriorInjuryProblem? Problem = null);

// D09-123, parecer de 25/12/2026: condição antiga, só quando o mestre autoriza. Todas são registradas na ficha como descrição.
// O motor não tem penalidade anatômica nem sensorial para elas, e o gerador não cria uma.
public static class PriorInjury
{
    public const int MaximumWeight = 1_000_000;
    // Diz de onde veio, sem inventar batalha nem data.
    public const string Source = "Sorteio do gerador, autorizado pelo mestre; sem acontecimento registrado";

    // Receita feita antes do catálogo de 26/12 traz só as quatro primeiras. Continua valendo com os mesmos pesos: as outras seis ficam fora do sorteio dela.
    private const int OriginalKinds = 4;

    // Pesos aprovados, editáveis pelo mestre. Somam 100.
    public static readonly PriorInjuryWeight[] DefaultWeights =
    [
        new(PriorInjuryKind.OldScar, 70), new(PriorInjuryKind.LostFinger, 10), new(PriorInjuryKind.BlindEye, 4), new(PriorInjuryKind.ImpairedLeg, 7), new(PriorInjuryKind.DeafEar, 3),
        new(PriorInjuryKind.LostHand, 2), new(PriorInjuryKind.LostArm, 1), new(PriorInjuryKind.LostLeg, 1), new(PriorInjuryKind.BlindBothEyes, 1), new(PriorInjuryKind.DeafBothEars, 1)
    ];

    public static bool Valid(PriorInjuryRecipe recipe) => RareEvent.ValidPercent(recipe.Percent)
        && recipe.Weights is { } weights && weights.All(item => item is { Weight: >= 0 and <= MaximumWeight })
        && weights.Select(item => item.Kind).Order().ToArray() is var kinds
        && (kinds.SequenceEqual(Enum.GetValues<PriorInjuryKind>()) || kinds.SequenceEqual(Enum.GetValues<PriorInjuryKind>().Take(OriginalKinds)))
        && weights.Any(item => item.Weight > 0);

    // Nulo quando o evento não saiu. Existing são as lesões que o mestre já digitou, que ficam como estão.
    public static PriorInjuryOutcome? Draw(CandidateAttributes candidate, PriorInjuryRecipe recipe, IReadOnlyCollection<(string Region, string Condition)> existing,
        int maximum, GenerationSeed seed, string recipeId, ulong slot)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        if (!Valid(recipe))
            throw new ArgumentException("invalid_prior_injury_recipe");
        if (!RareEvent.Occurs(recipe.Percent, seed, recipeId, slot, "prior-injury-v1/occurs"))
            return null;
        var kind = Enum.Parse<PriorInjuryKind>(new CategoricalDistribution(recipe.Weights.Where(item => item.Weight > 0).OrderBy(item => item.Kind)
            .Select(item => new WeightedCategory(item.Kind.ToString(), item.Weight))).Sample(seed.CreateStream(recipeId, slot, "prior-injury-v1/kind")));
        var (region, condition) = Record(kind);
        return new(kind, region, condition, Unavailable(candidate) ?? (Registered(kind, existing, maximum) ? PriorInjuryProblem.Registered : null));
    }

    // Lado, dedo e lugar da cicatriz são do mestre: o sorteio não os decide.
    private static (string Region, string Condition) Record(PriorInjuryKind kind) => kind switch
    {
        PriorInjuryKind.OldScar => ("Corpo, lugar a definir pelo mestre", "Cicatriz antiga"),
        PriorInjuryKind.LostFinger => ("Mão, lado e dedo a definir pelo mestre", "Dedo perdido"),
        PriorInjuryKind.BlindEye => ("Olho, lado a definir pelo mestre", "Cegueira de um olho"),
        PriorInjuryKind.ImpairedLeg => ("Perna, lado a definir pelo mestre", "Perna comprometida, com dificuldade para andar"),
        PriorInjuryKind.DeafEar => ("Ouvido, lado a definir pelo mestre", "Surdez de um ouvido"),
        PriorInjuryKind.LostHand => ("Mão, lado a definir pelo mestre", "Mão perdida"),
        PriorInjuryKind.LostArm => ("Braço, lado a definir pelo mestre", "Braço perdido"),
        PriorInjuryKind.LostLeg => ("Perna, lado a definir pelo mestre", "Perna perdida"),
        PriorInjuryKind.BlindBothEyes => ("Os dois olhos", "Cegueira dos dois olhos"),
        PriorInjuryKind.DeafBothEars => ("Os dois ouvidos", "Surdez dos dois ouvidos"),
        _ => throw new InvalidOperationException("invalid_prior_injury_recipe")
    };

    private static bool Registered(PriorInjuryKind kind, IReadOnlyCollection<(string Region, string Condition)> existing, int maximum) =>
        existing.Count >= maximum || existing.Contains(Record(kind));

    // Chance real de este candidato terminar com a marca, em porcentagem. O sorteio não é refeito quando cai numa condição bloqueada, então a parte dela se perde.
    public static decimal Effective(CandidateAttributes candidate, PriorInjuryRecipe recipe, IReadOnlyCollection<(string Region, string Condition)> existing, int maximum) =>
        Unavailable(candidate) is not null ? 0
            : recipe.Percent * recipe.Weights.Where(item => !Registered(item.Kind, existing, maximum)).Sum(item => (decimal)item.Weight) / recipe.Weights.Sum(item => (decimal)item.Weight);

    // Por que este candidato não pode receber nenhuma das condições, ou nulo quando pode. Vale para o corpo dele, não para a raça (parecer de 26/12/2026, §3).
    // O motor reconstrói anatomia de quem tem energia demoníaca acessível: demônio puro e Assimilado demoníaco. O sorteio não conhece origem que impeça isso, como a solar, e não inventa uma.
    // O híbrido nos outros estágios começa em forma humana, sem esse acesso, e pode carregar a marca. Imortal convencional regenera por aquisição.
    public static PriorInjuryProblem? Unavailable(CandidateAttributes candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        if (candidate.Identity.Exceptions.HasFlag(CandidateIdentityException.Immortal)) return PriorInjuryProblem.Regeneration;
        return candidate.Identity.RealIdentity switch
        {
            { Origin: RacialOrigin.Human, Nature: null or RacialEnergyNature.Human } or { Origin: RacialOrigin.PureGoddess, Nature: null or RacialEnergyNature.Divine } => null,
            { Origin: RacialOrigin.PureDemon } => PriorInjuryProblem.Regeneration,
            { Origin: RacialOrigin.Hybrid, Nature: RacialEnergyNature.Divine, Stage: not null } => null,
            { Origin: RacialOrigin.Hybrid, Nature: RacialEnergyNature.Demonic, Stage: { } stage } => stage == HybridStage.Assimilation ? PriorInjuryProblem.Regeneration : null,
            _ => PriorInjuryProblem.Unconfirmed
        };
    }
}
