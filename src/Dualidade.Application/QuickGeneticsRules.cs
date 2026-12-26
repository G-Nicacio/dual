using System.Globalization;
using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

public sealed record GenerationQuickPotentialChoice(decimal Potential, int Weight);
// Curva em volta do valor mais comum (D09-022). Normal: Spread é o desvio, em pontos de estoque. Lognormal: Spread é o desvio em porcentagem do
// valor mais comum, para mais ou para menos em proporção (100 vai da metade ao dobro). As duas são cortadas nas pontas da faixa, sem acumular nelas.
public enum GenerationStockCurve { Normal = 1, Lognormal }
// Mistura: cada candidato sorteia primeiro de qual faixa vem, pelo peso, e depois o valor dentro dela.
public sealed record GenerationQuickStockPart(long Minimum, long Maximum, int Weight,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? Mode = null);
public sealed record GenerationQuickStockMixture(int Weight, GenerationQuickStockPart[] Others);
// Sem moda, todo inteiro da faixa tem a mesma chance. Com moda, o sorteio é triangular (D09-024) e arredondado para inteiro.
public sealed record GenerationQuickStockRange(long Minimum, long Maximum,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? Mode = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationStockCurve? Curve = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? Spread = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickStockMixture? Mixture = null)
{
    // Pontas de tudo o que pode sair, contando as outras faixas da mistura.
    internal long Lowest => Math.Min(Minimum, Mixture?.Others.Min(part => part.Minimum) ?? Minimum);
    internal long Highest => Math.Max(Maximum, Mixture?.Others.Max(part => part.Maximum) ?? Maximum);
}
public sealed record GenerationQuickGenetics(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickPotentialChoice[]? PotentialChoices = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickStockRange? StockRange = null);
public sealed record GenerationQuickIndividualGenetics(decimal Potential, decimal EnergyStock, int AttributeBudget);

internal static class QuickGeneticsRules
{
    internal sealed record Normalized(GenerationQuickGenetics? Recipe);
    internal sealed record Traits(decimal Potential, decimal EnergyStock);

    internal static Result<Normalized> Normalize(GenerationQuickGenetics? input)
    {
        if (input is null) return Result<Normalized>.Success(new Normalized(Recipe: null));
        var choices = input.PotentialChoices;
        if (choices is null && input.StockRange is null
            || choices is not null && (choices.Length is < 1 or > 16
                || choices.Any(c => c is null || c.Potential is < 0.1m or > 10m || c.Weight is < 1 or > 1000000)
                || choices.Select(c => c.Potential).Distinct().Count() != choices.Length)
            || input.StockRange is { } range && !Valid(range))
            return Result<Normalized>.Fail("invalid_generation_quick_genetics");
        return Result<Normalized>.Success(new(new(choices?.OrderBy(c => c.Potential).ToArray(), input.StockRange)));
    }

    private const long MaximumStock = 1_000_000_000;
    private static bool Bounded(long minimum, long maximum, long? mode) => minimum >= 0 && maximum <= MaximumStock && minimum <= maximum && !(mode < minimum) && !(mode > maximum);
    private static bool Valid(GenerationQuickStockRange range) => Bounded(range.Minimum, range.Maximum, range.Mode)
        && (range.Curve is null ? range.Spread is null : range is { Mode: not null, Spread: not null } && range.Minimum < range.Maximum && range.Curve switch
        {
            GenerationStockCurve.Normal => range.Spread is >= 1 and <= MaximumStock,
            GenerationStockCurve.Lognormal => range.Minimum >= 1 && range.Spread is >= 1 and <= 1000,
            _ => false
        })
        && (range.Mixture is null || range.Mixture is { Weight: >= 1 and <= 1_000_000, Others.Length: >= 1 and <= 3 } mixture
            && mixture.Others.All(part => part is { Weight: >= 1 and <= 1_000_000 } && Bounded(part.Minimum, part.Maximum, part.Mode)));

    private static NumericDistribution Shape(long minimum, long maximum, long? mode, GenerationStockCurve? curve = null, long? spread = null) => (curve, mode) switch
    {
        _ when minimum == maximum => new FixedNumericDistribution(minimum),
        (GenerationStockCurve.Normal, { } centre) => new TruncatedNormalDistribution(centre, spread!.Value, minimum, maximum),
        (GenerationStockCurve.Lognormal, { } centre) => new LognormalDistribution(Math.Log(centre), Math.Log(1 + spread!.Value / 100d), minimum, maximum),
        (null, { } peak) => new TriangularDistribution(minimum, peak, maximum),
        // Meia unidade de cada lado, para as pontas terem a mesma chance dos outros inteiros depois do arredondamento.
        _ => new UniformDistribution(minimum - .5, maximum + .5)
    };

    internal static Result<Traits> Sample(GenerationQuickGenetics? recipe, decimal fixedPotential, decimal fixedStock,
        GenerationSeed seed, ulong slot)
    {
        var potential = fixedPotential;
        var stock = fixedStock;
        try
        {
            if (recipe?.PotentialChoices is { } choices)
            {
                string Key(decimal value) => value.ToString("G29", CultureInfo.InvariantCulture);
                var distribution = new CategoricalDistribution(choices.Select(c => new WeightedCategory(Key(c.Potential), c.Weight)));
                var chosen = distribution.Sample(seed.CreateStream(GenerationQuickPreview.Version, slot, "quick-genetics-potential-v1"));
                potential = choices.Single(c => Key(c.Potential) == chosen).Potential;
            }
            if (recipe?.StockRange is { } shaped && (shaped.Curve is not null || shaped.Mixture is not null))
            {
                // Fluxo próprio: nenhuma receita anterior muda de número.
                var main = Shape(shaped.Minimum, shaped.Maximum, shaped.Mode, shaped.Curve, shaped.Spread);
                var distribution = shaped.Mixture is not { } mixture ? main : new NumericMixtureDistribution([new("main", mixture.Weight, main),
                    .. mixture.Others.Select((part, at) => new WeightedNumericComponent($"other-{at}", part.Weight, Shape(part.Minimum, part.Maximum, part.Mode)))]);
                var drawn = distribution.Sample(seed.CreateStream(GenerationQuickPreview.Version, slot, "quick-genetics-stock-shape-v1"));
                stock = Math.Clamp(decimal.Round((decimal)drawn, MidpointRounding.AwayFromZero), shaped.Lowest, shaped.Highest);
            }
            else if (recipe?.StockRange is { Mode: { } mode } triangle)
            {
                // Fluxo próprio: a faixa uniforme antiga continua reproduzindo os mesmos números.
                var drawn = new TriangularDistribution(triangle.Minimum, mode, triangle.Maximum)
                    .Sample(seed.CreateStream(GenerationQuickPreview.Version, slot, "quick-genetics-stock-triangular-v1"));
                stock = decimal.Round((decimal)drawn, MidpointRounding.AwayFromZero);
            }
            else if (recipe?.StockRange is { } range)
            {
                var random = seed.CreateStream(GenerationQuickPreview.Version, slot, "quick-genetics-stock-v1");
                var bound = (ulong)(range.Maximum - range.Minimum + 1);
                var threshold = unchecked(0UL - bound) % bound;
                var accepted = false;
                for (var attempt = 0; attempt < 128; attempt++)
                {
                    var draw = random.NextUInt64();
                    if (draw < threshold) continue;
                    stock = range.Minimum + (long)(draw % bound);
                    accepted = true;
                    break;
                }
                if (!accepted) return Result<Traits>.Fail("generation_genetics_sampling_limit");
            }
            return Result<Traits>.Success(new(potential, stock));
        }
        catch (InvalidOperationException)
        {
            return Result<Traits>.Fail("generation_genetics_sampling_limit");
        }
    }
}
