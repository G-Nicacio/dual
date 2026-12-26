using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Por que o evento saiu no sorteio e não pôde ser cumprido. O candidato segue comum: nenhum limite nem trava muda por ele.
public enum ExtremeSpecializationProblem
{
    Budget, // Com tão poucos pontos livres, nenhum número inteiro fica entre 90% e 98%.
    Limits, // Os mínimos, os máximos ou os pesos da receita não deixam nenhum atributo receber essa parte.
    Locks   // O atributo sorteado cabia na receita, mas não com o que foi fixado neste candidato.
}
// Free: pontos que sobram do orçamento depois de naturais, mínimos e travas dos outros. Points: quantos deles foram para o favorecido.
public sealed record ExtremeSpecializationOutcome(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AttributeKind? Kind, int Free,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Points,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ExtremeSpecializationProblem? Problem = null);

// D09-048, parecer de 25/12/2026: evento raro, só quando a receita autoriza. Um atributo recebe de 90% a 98% dos pontos livres.
// Escolha técnica, não autoral: o favorecido sai pelos pesos da receita e a parte sai uniforme entre os números inteiros possíveis.
public static class ExtremeSpecialization
{
    private const decimal Least = .90m, Most = .98m;

    // Sempre pela seed da receita: regenerar uma etapa não cria nem desfaz o evento.
    public static bool Occurs(decimal percent, GenerationSeed seed, string recipeId, ulong slot)
    {
        if (percent is <= 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(percent));
        return (decimal)(seed.CreateStream(recipeId, slot, "extreme-specialization-v1/occurs").NextUInt64() >> 12) / 4503599627370496m * 100 < percent;
    }

    // Preferences são as da receita, sem a variação dos pesos, para o favorecido não mudar quando os atributos são regenerados.
    // Pins são os investimentos já fixados no candidato; eles valem mais que o evento.
    public static Result<(CandidateAttributes Attributes, ExtremeSpecializationOutcome Outcome)> Apply(CandidateAttributes original,
        IReadOnlyDictionary<AttributeKind, AttributePreference>? preferences, IReadOnlyDictionary<AttributeKind, int>? pins,
        GenerationSeed seed, string recipeId, ulong slot)
    {
        ArgumentNullException.ThrowIfNull(original);
        var total = original.Attributes.Sum(entry => entry.Allocation.InvestedPoints);
        var rooms = original.Attributes.ToDictionary(entry => entry.Allocation.Kind, entry =>
        {
            var preference = preferences?.GetValueOrDefault(entry.Allocation.Kind);
            var natural = entry.Allocation.NaturalValue;
            var minimum = (int)decimal.Max(0, decimal.Ceiling((preference?.Fixed ?? preference?.Minimum ?? natural) - natural));
            return (Minimum: minimum, Maximum: (preference?.Fixed ?? preference?.Maximum) is { } most ? (int)decimal.Min(total, decimal.Floor(most - natural)) : total,
                Weight: preference?.Weight ?? 1);
        });
        var free = total - rooms.Values.Sum(room => room.Minimum);
        if (Whole(free) is null)
            return Ordinary(null, free, ExtremeSpecializationProblem.Budget);
        var able = rooms.Where(pair => pair.Value.Weight > 0 && Range(pair.Key, rooms) is not null).OrderBy(pair => pair.Key).ToArray();
        if (able.Length == 0)
            return Ordinary(null, free, ExtremeSpecializationProblem.Limits);
        var favored = Enum.Parse<AttributeKind>(new CategoricalDistribution(able.Select(pair => new WeightedCategory(pair.Key.ToString(), (double)pair.Value.Weight)))
            .Sample(seed.CreateStream(recipeId, slot, "extreme-specialization-v1/attribute")));

        var others = (pins ?? new Dictionary<AttributeKind, int>()).Where(pin => pin.Key != favored).ToArray();
        foreach (var (kind, points) in others)
            rooms[kind] = rooms[kind] with { Minimum = points, Maximum = points };
        free = total - rooms.Values.Sum(room => room.Minimum);
        if (Range(favored, rooms) is not { } range)
            return Ordinary(favored, free, ExtremeSpecializationProblem.Locks);
        int share;
        if (pins?.TryGetValue(favored, out var pinned) == true)
        {
            share = pinned - rooms[favored].Minimum;
            if (share < range.Least || share > range.Most)
                return Ordinary(favored, free, ExtremeSpecializationProblem.Locks);
        }
        else
            share = range.Least + (int)(((UInt128)seed.CreateStream(recipeId, slot, "extreme-specialization-v1/share").NextUInt64()
                * (UInt128)(range.Most - range.Least + 1)) >> 64);
        var fixedPoints = others.ToDictionary(pin => pin.Key, pin => pin.Value);
        fixedPoints[favored] = rooms[favored].Minimum + share;
        var concentrated = CandidateAttributeGeneration.PinInvestments(original, fixedPoints);
        return concentrated.IsSuccess ? Done(concentrated.Value!, new(favored, free, share))
            : Result<(CandidateAttributes, ExtremeSpecializationOutcome)>.Fail(concentrated.Error!);

        // A sobra precisa caber nos outros cinco, e a parte, no favorecido.
        (int Least, int Most)? Range(AttributeKind kind, IReadOnlyDictionary<AttributeKind, (int Minimum, int Maximum, decimal Weight)> all)
        {
            var left = total - all.Values.Sum(room => (long)room.Minimum);
            if (left < 0 || Whole((int)left) is not { } whole)
                return null;
            var elsewhere = all.Where(pair => pair.Key != kind).Sum(pair => (long)pair.Value.Maximum - pair.Value.Minimum);
            var least = (int)Math.Max(whole.Least, left - elsewhere);
            var most = Math.Min(whole.Most, all[kind].Maximum - all[kind].Minimum);
            return least <= most ? (least, most) : null;
        }

        Result<(CandidateAttributes, ExtremeSpecializationOutcome)> Ordinary(AttributeKind? kind, int left, ExtremeSpecializationProblem problem)
        {
            var kept = pins is { Count: > 0 } ? CandidateAttributeGeneration.PinInvestments(original, pins) : Result<CandidateAttributes>.Success(original);
            return kept.IsSuccess ? Done(kept.Value!, new(kind, left, null, problem)) : Result<(CandidateAttributes, ExtremeSpecializationOutcome)>.Fail(kept.Error!);
        }
        static Result<(CandidateAttributes, ExtremeSpecializationOutcome)> Done(CandidateAttributes attributes, ExtremeSpecializationOutcome outcome) =>
            Result<(CandidateAttributes, ExtremeSpecializationOutcome)>.Success((attributes, outcome));
    }

    private static (int Least, int Most)? Whole(int free)
    {
        var least = (int)decimal.Ceiling(Least * free);
        var most = (int)decimal.Floor(Most * free);
        return free > 0 && least <= most ? (least, most) : null;
    }
}
