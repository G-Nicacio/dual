using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record NarrativeRange([property: JsonRequired] decimal Minimum, [property: JsonRequired] decimal Maximum);
// Uma faixa do mestre. Com altura e peso juntos, a relação entre os dois (kg por metro quadrado de altura) também é dele e é obrigatória:
// sem ela o sorteio teria de inventar um limite ou aceitar combinações incoerentes.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record NarrativeBodyRange(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] NarrativeRange? Age = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] NarrativeRange? HeightMetres = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] NarrativeRange? WeightKg = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] NarrativeRange? WeightPerSquareMetre = null);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record NarrativeRecipe(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? Names = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool UniqueNames = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] NarrativeBodyRange[]? Bodies = null);
public sealed record NarrativeBody(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Age,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? HeightMetres,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? WeightKg);

// D09-198, parecer de 25/12/2026: nomes, idade, altura e peso só com o que o mestre digitou. Nenhuma tabela demográfica ou racial mora aqui.
public static class NarrativeTraits
{
    public const int MaximumNames = 500, MaximumNameLength = 100, MaximumBodies = 10;
    // Limites e passos técnicos: anos inteiros, centímetros e décimos de quilo.
    public const decimal MaximumAge = 100_000, MaximumHeight = 100, MaximumWeight = 1_000_000, MaximumRatio = 100_000;
    private const decimal HeightStep = .01m, WeightStep = .1m;

    public static bool ValidName(string? name) => !string.IsNullOrWhiteSpace(name) && name.Length <= MaximumNameLength && name == name.Trim() && !name.Any(char.IsControl);

    // Nulo quando a receita pode ser usada.
    public static string? Error(NarrativeRecipe recipe)
    {
        if (recipe.Names is null && recipe.Bodies is null || recipe.UniqueNames && recipe.Names is null)
            return "generation_narrative_invalid";
        if (recipe.Names is { } names && (names.Length is 0 or > MaximumNames || names.Any(name => !ValidName(name))
            || names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Length))
            return "generation_narrative_names_invalid";
        if (recipe.Bodies is not { } bodies)
            return null;
        if (bodies.Length is 0 or > MaximumBodies || bodies.Any(body => body is null || !Valid(body))
            // Várias faixas só fazem sentido divididas pela idade, sem sobra de dúvida sobre qual vale, e com os mesmos campos.
            || bodies.Length > 1 && (bodies.Any(body => body.Age is null) || bodies.Select(body => (body.HeightMetres is null, body.WeightKg is null)).Distinct().Count() != 1))
            return "generation_narrative_body_invalid";
        var ages = bodies.Where(body => body.Age is not null).Select(body => body.Age!).OrderBy(age => age.Minimum).ToArray();
        if (ages.Zip(ages.Skip(1)).Any(pair => pair.Second.Minimum <= pair.First.Maximum))
            return "generation_narrative_body_invalid";
        return bodies.Any(body => body.WeightPerSquareMetre is not null && Heights(body).Length == 0) ? "generation_narrative_body_impossible" : null;
    }

    private static bool Valid(NarrativeBodyRange body) =>
        (body.Age ?? body.HeightMetres ?? body.WeightKg) is not null
        && Within(body.Age, 0, MaximumAge, 1) && Within(body.HeightMetres, HeightStep, MaximumHeight, HeightStep) && Within(body.WeightKg, WeightStep, MaximumWeight, WeightStep)
        && Within(body.WeightPerSquareMetre, .01m, MaximumRatio, .01m)
        && body.WeightPerSquareMetre is not null == (body.HeightMetres is not null && body.WeightKg is not null);

    private static bool Within(NarrativeRange? range, decimal least, decimal most, decimal step) => range is null
        || range.Minimum >= least && range.Maximum <= most && range.Minimum <= range.Maximum && range.Minimum % step == 0 && range.Maximum % step == 0;

    // Só as alturas em que algum peso permitido cumpre a relação, cada uma com os pesos que servem, em décimos de quilo.
    private static (decimal Height, long Least, long Most)[] Heights(NarrativeBodyRange body) =>
        [.. Enumerable.Range(0, (int)((body.HeightMetres!.Maximum - body.HeightMetres.Minimum) / HeightStep) + 1).Select(index =>
        {
            var height = body.HeightMetres.Minimum + index * HeightStep;
            return (height, (long)decimal.Ceiling(Math.Max(body.WeightKg!.Minimum, body.WeightPerSquareMetre!.Minimum * height * height) / WeightStep),
                (long)decimal.Floor(Math.Min(body.WeightKg.Maximum, body.WeightPerSquareMetre.Maximum * height * height) / WeightStep));
        }).Where(row => row.Item2 <= row.Item3)];

    // Idade fixada é a que o candidato já tem, como a congelada do Imortal: ela não é sorteada de novo, só escolhe a faixa.
    public static Result<NarrativeBody> Body(NarrativeRecipe recipe, decimal? fixedAge, GenerationSeed seed, string recipeId, ulong slot)
    {
        if (Error(recipe) is { } error || recipe.Bodies is not { } asked)
            return Result<NarrativeBody>.Fail(Error(recipe) ?? "generation_narrative_invalid");
        // A ordem em que o mestre digitou as faixas não muda o resultado.
        var bodies = asked.OrderBy(item => item.Age?.Minimum).ToArray();
        long Draw(string stream, long count) => (long)(((UInt128)seed.CreateStream(recipeId, slot, "narrative-v1/" + stream).NextUInt64() * (UInt128)count) >> 64);
        decimal? age = null;
        var body = bodies[0];
        if (body.Age is not null && fixedAge is { } known)
        {
            if (bodies.FirstOrDefault(item => item.Age!.Minimum <= known && known <= item.Age.Maximum) is not { } match)
                return Result<NarrativeBody>.Fail("generation_narrative_age_fixed");
            (body, age) = (match, known);
        }
        else if (body.Age is not null)
        {
            // Cada ano permitido tem a mesma chance, então a faixa mais larga sai mais vezes.
            var years = Draw("age", bodies.Sum(item => (long)(item.Age!.Maximum - item.Age.Minimum) + 1));
            foreach (var item in bodies)
            {
                var length = (long)(item.Age!.Maximum - item.Age.Minimum) + 1;
                if (years < length)
                {
                    (body, age) = (item, item.Age.Minimum + years);
                    break;
                }
                years -= length;
            }
        }
        if (body.WeightPerSquareMetre is not null)
        {
            var heights = Heights(body);
            var (height, least, most) = heights[Draw("height", heights.Length)];
            return Result<NarrativeBody>.Success(new(age, height, (least + Draw("weight", most - least + 1)) * WeightStep));
        }
        decimal? Single(NarrativeRange? range, decimal step, string stream) => range is null ? null
            : range.Minimum + Draw(stream, (long)((range.Maximum - range.Minimum) / step) + 1) * step;
        return Result<NarrativeBody>.Success(new(age, Single(body.HeightMetres, HeightStep, "height"), Single(body.WeightKg, WeightStep, "weight")));
    }

    // Nome digitado fica. Só o que está em branco é sorteado, e só entre os da lista. Taken são os nomes que a campanha já usa.
    public static Result<IReadOnlyDictionary<int, string>> Names(NarrativeRecipe recipe, IReadOnlyList<(int Slot, string? Typed)> rows, IEnumerable<string> taken,
        GenerationSeed seed, string recipeId)
    {
        if (Error(recipe) is { } error)
            return Result<IReadOnlyDictionary<int, string>>.Fail(error);
        var names = rows.Where(row => !string.IsNullOrWhiteSpace(row.Typed)).ToDictionary(row => row.Slot, row => row.Typed!);
        var used = taken.Concat(names.Values).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var pool = (recipe.Names ?? []).Where(name => !recipe.UniqueNames || !used.Contains(name)).ToList();
        foreach (var (slot, _) in rows.Where(row => string.IsNullOrWhiteSpace(row.Typed)).OrderBy(row => row.Slot))
        {
            if (pool.Count == 0)
                return Result<IReadOnlyDictionary<int, string>>.Fail(recipe.Names is null ? "generation_confirmation_name_required" : "generation_narrative_names_insufficient");
            var index = (int)(((UInt128)seed.CreateStream(recipeId, (ulong)slot, "narrative-v1/name").NextUInt64() * (UInt128)pool.Count) >> 64);
            names[slot] = pool[index];
            if (recipe.UniqueNames)
                pool.RemoveAt(index);
        }
        return Result<IReadOnlyDictionary<int, string>>.Success(names);
    }
}
