using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public enum PriorInjuryKind { OldScar, LostFinger, BlindEye, ImpairedLeg }
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PriorInjuryWeight([property: JsonRequired] PriorInjuryKind Kind, [property: JsonRequired] int Weight);
// Percent é a chance por candidato, em porcentagem. A frequência relativa entre as quatro não foi fixada pelo autor:
// o mestre envia o peso de todas, e peso zero tira a condição do sorteio.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PriorInjuryRecipe([property: JsonRequired] decimal Percent, [property: JsonRequired] PriorInjuryWeight[] Weights);
public enum PriorInjuryProblem
{
    Regeneration, // O organismo se regenera, e nada na receita justifica uma marca permanente.
    Registered    // O candidato já tem o máximo de lesões registradas, ou exatamente esta.
}
public sealed record PriorInjuryOutcome(PriorInjuryKind Kind, string Region, string Condition,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PriorInjuryProblem? Problem = null);

// D09-123, parecer de 25/12/2026: condição antiga, só quando o mestre autoriza. As quatro são registradas na ficha como descrição.
// O motor não tem penalidade anatômica nem sensorial para elas, e o gerador não cria uma.
public static class PriorInjury
{
    public const int MaximumWeight = 1_000_000;
    // Diz de onde veio, sem inventar batalha nem data.
    public const string Source = "Sorteio do gerador, autorizado pelo mestre; sem acontecimento registrado";

    public static bool Valid(PriorInjuryRecipe recipe) => RareEvent.ValidPercent(recipe.Percent)
        && recipe.Weights is { } weights && weights.All(item => item is { Weight: >= 0 and <= MaximumWeight })
        && weights.Select(item => item.Kind).Order().SequenceEqual(Enum.GetValues<PriorInjuryKind>()) && weights.Any(item => item.Weight > 0);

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
        // Lado, dedo e lugar da cicatriz são do mestre: o sorteio não os decide.
        var (region, condition) = kind switch
        {
            PriorInjuryKind.OldScar => ("Corpo, lugar a definir pelo mestre", "Cicatriz antiga"),
            PriorInjuryKind.LostFinger => ("Mão, lado e dedo a definir pelo mestre", "Dedo perdido"),
            PriorInjuryKind.BlindEye => ("Olho, lado a definir pelo mestre", "Cegueira de um olho"),
            _ => ("Perna, lado a definir pelo mestre", "Perna comprometida, com dificuldade para andar")
        };
        return new(kind, region, condition, Regenerates(candidate) ? PriorInjuryProblem.Regeneration
            : existing.Count >= maximum || existing.Contains((region, condition)) ? PriorInjuryProblem.Registered : null);
    }

    // Imortal convencional regenera por aquisição, seja qual for a raça. Fora ele, só a natureza demoníaca regenera no motor.
    // Vale a natureza, não a forma do momento: o híbrido demoníaco em forma humana conta,
    // o divino não. Identidade ou natureza que não se conhece também não recebe marca permanente.
    private static bool Regenerates(CandidateAttributes candidate) => candidate.Identity.Exceptions.HasFlag(CandidateIdentityException.Immortal)
        || candidate.Identity.RealIdentity is not { } identity
        || identity.Nature is not (RacialEnergyNature.Human or RacialEnergyNature.Divine)
            && !(identity is { Nature: null, Origin: RacialOrigin.Human or RacialOrigin.PureGoddess });
}
