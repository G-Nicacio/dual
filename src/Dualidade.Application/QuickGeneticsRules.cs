using System.Globalization;
using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

public sealed record GenerationQuickPotentialChoice(decimal Potential, int Weight);
// Sem moda, todo inteiro da faixa tem a mesma chance. Com moda, o sorteio é triangular (D09-024) e arredondado para inteiro.
public sealed record GenerationQuickStockRange(long Minimum, long Maximum,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? Mode = null);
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
            || input.StockRange is { } range && (range.Minimum < 0 || range.Maximum > 1000000000 || range.Minimum > range.Maximum
                || range.Mode < range.Minimum || range.Mode > range.Maximum))
            return Result<Normalized>.Fail("invalid_generation_quick_genetics");
        return Result<Normalized>.Success(new(new(choices?.OrderBy(c => c.Potential).ToArray(), input.StockRange)));
    }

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
            if (recipe?.StockRange is { Mode: { } mode } triangle)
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
