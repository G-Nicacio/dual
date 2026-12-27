using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// O que a prévia mostra da escolha feita no catálogo inteiro. Sem busca, não há utilidade a mostrar: foi sorteio com os pesos do mestre.
public sealed record CatalogTalentScore(string Id, string Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Utility = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] TalentUtilityBasis? Basis = null);
// Offered é quanto o catálogo autoriza; Eligible, quanto este candidato pode ter; Exchanges, quantas trocas a busca fez.
public sealed record CatalogTalentReading(int Offered, int Eligible, int Exchanges, CatalogTalentScore[] Chosen);
public sealed record CatalogTalentDraw(CandidateTalentRecipe Recipe, CatalogTalentReading Reading);

// Escolha entre todos os elegíveis, sempre por pacotes que trazem os próprios pré-requisitos e gastam o orçamento inteiro.
// Sem otimização, sorteio ponderado. Com ela, melhor pacote por ponto e trocas até nenhuma melhorar: é busca local determinística, não prova de ótimo.
public static class CatalogTalentChoice
{
    private const int MaximumExchanges = 200;
    private const decimal Default = .5m;

    public static Result<CatalogTalentDraw> Choose(CandidateMasteries candidate, VerifiedTalentContext authority, StarterTalentPreference[] preferences,
        TalentChoiceContext context, OptimizationRecipe? recipe, decimal? synergy, GenerationSeed seed, ulong slot, int? depth)
    {
        if (!StarterTalentPreferences.ValidDepth(depth))
            return Fail(StarterTalentPreferences.InvalidDepth);
        var inspected = CandidateTalentEligibility.Inspect(candidate, new(), authority);
        if (!inspected.IsSuccess)
            return Fail(inspected.Error!);
        if (inspected.Value!.Diagnostics.Count != 0)
            return Fail("starter_catalog_not_ready");
        var modes = preferences.ToDictionary(item => item.Id, StringComparer.Ordinal);
        var definitions = (authority.Campaign.TalentCatalog ?? []).ToDictionary(definition => definition.Id, StringComparer.Ordinal);
        var available = inspected.Value.Talents.Where(talent => talent.Eligible).ToArray();
        // Excluir um talento também tira quem depende dele.
        var options = available.Where(talent => talent.PrerequisitePackage.All(id => modes.GetValueOrDefault(id)?.Mode != CandidateTalentPreference.Excluded))
            .OrderBy(talent => talent.Pin.Id, StringComparer.Ordinal).ToDictionary(talent => talent.Pin.Id, StringComparer.Ordinal);
        var required = preferences.Where(item => item.Mode == CandidateTalentPreference.Required).Select(item => item.Id).ToArray();
        if (required.Any(id => available.All(talent => talent.Pin.Id != id)))
            return Fail(StarterTalentPreferences.RequiredUnavailable);
        if (required.Any(id => !options.ContainsKey(id)))
            return Fail(StarterTalentPreferences.Infeasible);
        var sheet = candidate.Project();
        var budget = SheetRules.Budget(sheet.Level, SheetRules.Potential(sheet)).Talents;
        var locked = required.SelectMany(id => options[id].PrerequisitePackage).ToHashSet(StringComparer.Ordinal);
        int Cost(IEnumerable<string> ids) => ids.Sum(id => definitions[id].Cost);
        if (Cost(locked) > budget)
            return Fail(StarterTalentPreferences.Infeasible);
        if (Cost(options.Keys) < budget)
            return Fail("starter_talent_budget_unavailable");

        var push = depth is { } shape ? StarterTalentPreferences.DepthFactor(shape) : 1;
        decimal Asked(string id) => modes.GetValueOrDefault(id) switch
        {
            { Mode: CandidateTalentPreference.Favored, Factor: { } factor } => factor,
            { Mode: CandidateTalentPreference.Disfavored, Factor: { } factor } => 1m / factor,
            _ => 1
        } * (depth is { } deep && deep > 0 == options[id].PrerequisitePackage.Count > 1 ? push : 1);

        IReadOnlyDictionary<string, TalentUtility>? utilities = null;
        var values = new Dictionary<string, decimal>(StringComparer.Ordinal);
        var random = seed.CreateStream("starter", slot, "catalog-talents-v1");
        decimal Noise() => (decimal)(random.NextUInt64() >> 12) / 4503599627370496m;
        var searched = recipe is { Quality: > 0 };
        if (searched)
        {
            var read = CatalogTalentUtility.Read(candidate, [.. options.Keys.Select(id => definitions[id])], context, recipe!);
            if (!read.IsSuccess)
                return Fail(read.Error!);
            utilities = read.Value!;
            var scale = Math.Max(1, utilities.Values.Select(item => item.Value).DefaultIfEmpty(1).Max());
            foreach (var id in options.Keys)
            {
                // Preferido pelo mestre vale alguma coisa mesmo sem número a favor.
                var value = Math.Max(utilities[id].Value, modes.GetValueOrDefault(id)?.Mode == CandidateTalentPreference.Favored ? .05m : 0);
                // Qualidade menor mistura acaso na mesma régua; em 100%, vale só a utilidade.
                values[id] = (recipe!.Quality * value + (1 - recipe.Quality) * Noise() * scale) * Asked(id);
            }
        }
        else
            foreach (var id in options.Keys)
                values[id] = Asked(id);

        var chosen = new HashSet<string>(locked, StringComparer.Ordinal);
        var exchanges = 0;
        if (searched)
        {
            (chosen, exchanges) = Search(options.ToDictionary(pair => pair.Key, pair => (IReadOnlyCollection<string>)[.. pair.Value.PrerequisitePackage], StringComparer.Ordinal),
                definitions, values, chosen, budget, synergy ?? Default);
        }
        else
        {
            // O peso é por ponto gasto: pacote fundo não sai mais vezes só por trazer os outros junto.
            while (true)
            {
                var left = budget - Cost(chosen);
                var pool = options.Values.Where(option => !chosen.Contains(option.Pin.Id)).Select(option => (Missing: option.PrerequisitePackage.Where(id => !chosen.Contains(id)).ToArray(), Weight: values[option.Pin.Id]))
                    .Where(item => Cost(item.Missing) <= left).Select(item => (item.Missing, Weight: item.Weight / Math.Max(1, Cost(item.Missing)))).ToArray();
                if (pool.Length == 0)
                    break;
                var target = Noise() * pool.Sum(item => item.Weight);
                var index = 0;
                while (index < pool.Length - 1 && target >= pool[index].Weight)
                    target -= pool[index++].Weight;
                chosen.UnionWith(pool[index].Missing);
            }
        }

        return Result<CatalogTalentDraw>.Success(new(new(chosen.ToDictionary(id => id, id => new TalentPreference(CandidateTalentPreference.Required, options[id].Pin.Version), StringComparer.Ordinal)),
            new(CatalogTalentPolicies.Policies(authority.Campaign).Length, available.Length, exchanges,
                [.. chosen.Order(StringComparer.Ordinal).Select(id => new CatalogTalentScore(id, definitions[id].Name, utilities?[id].Value, utilities?[id].Basis))])));
    }

    internal const decimal DefaultSynergy = Default;

    // A busca em si, sem saber de onde vieram os pacotes: serve ao candidato novo e ao rebalanceamento de quem já existe.
    // packages traz, para cada talento possível, ele mesmo e os pré-requisitos que ainda custam pontos.
    internal static (HashSet<string> Chosen, int Exchanges) Search(IReadOnlyDictionary<string, IReadOnlyCollection<string>> packages, IReadOnlyDictionary<string, TalentDefinition> definitions,
        IReadOnlyDictionary<string, decimal> values, IReadOnlySet<string> locked, int budget, decimal synergy)
    {
        var groups = packages.Keys.ToDictionary(id => id, id => CatalogTalentUtility.Group(definitions[id]), StringComparer.Ordinal);
        var dependents = packages.SelectMany(option => option.Value.Where(id => id != option.Key).Select(id => (Root: id, Leaf: option.Key))).ToLookup(link => link.Root, link => link.Leaf, StringComparer.Ordinal);
        // Soma por grupo: a mesma conta serve ao conjunto inteiro e ao conjunto com um pacote a mais.
        decimal Worth(IEnumerable<string> ids, IEnumerable<string>? extra = null)
        {
            Span<decimal> sums = stackalloc decimal[CatalogTalentUtility.Groups];
            Span<int> counts = stackalloc int[CatalogTalentUtility.Groups];
            foreach (var id in extra is null ? ids : ids.Concat(extra))
            {
                sums[groups[id]] += values[id];
                counts[groups[id]]++;
            }
            return CatalogTalentUtility.Together(sums, counts, synergy);
        }
        var chosen = Fill(new(locked, StringComparer.Ordinal));
        var exchanges = 0;
        var current = Worth(chosen);
        while (exchanges < MaximumExchanges)
        {
            HashSet<string>? next = null;
            var best = current;
            foreach (var id in packages.Keys.Where(id => !chosen.Contains(id)))
            {
                if (Swap(id) is { } trial && Worth(trial) is var worth && worth > best)
                    (next, best) = (trial, worth);
            }
            if (next is null)
                break;
            (chosen, current) = (next, best);
            exchanges++;
        }

        return (chosen, exchanges);

        int Cost(IEnumerable<string> ids) => ids.Sum(id => definitions[id].Cost);

        // Entra o pacote que mais rende por ponto até não caber mais nada.
        HashSet<string> Fill(HashSet<string> from)
        {
            var filled = new HashSet<string>(from, StringComparer.Ordinal);
            while (true)
            {
                var (left, worth) = (budget - Cost(filled), Worth(filled));
                var pick = packages.Where(option => !filled.Contains(option.Key)).Select(option => (Id: option.Key, Missing: option.Value.Where(id => !filled.Contains(id)).ToArray()))
                    .Where(item => Cost(item.Missing) <= left)
                    .Select(item => (item.Id, item.Missing, Gain: (Worth(filled, item.Missing) - worth) / Math.Max(1, Cost(item.Missing))))
                    .OrderByDescending(item => item.Gain).ThenBy(item => item.Id, StringComparer.Ordinal).FirstOrDefault();
                if (pick.Id is null)
                    return filled;
                filled.UnionWith(pick.Missing);
            }
        }

        // Põe o pacote e tira as pontas que menos valem, sem tocar no que o mestre obrigou nem no que o pacote exige.
        HashSet<string>? Swap(string id)
        {
            var trial = new HashSet<string>(chosen, StringComparer.Ordinal);
            trial.UnionWith(packages[id]);
            while (Cost(trial) > budget)
            {
                var leaf = trial.Where(item => !locked.Contains(item) && !packages[id].Contains(item) && !dependents[item].Any(trial.Contains))
                    .OrderBy(item => values[item]).ThenBy(item => item, StringComparer.Ordinal).FirstOrDefault();
                if (leaf is null)
                    return null;
                trial.Remove(leaf);
            }
            return Cost(trial) == budget ? trial : Fill(trial);
        }
    }

    internal static decimal Worth(IEnumerable<string> ids, IReadOnlyDictionary<string, TalentDefinition> definitions, IReadOnlyDictionary<string, decimal> values, decimal synergy = Default)
    {
        Span<decimal> sums = stackalloc decimal[CatalogTalentUtility.Groups];
        Span<int> counts = stackalloc int[CatalogTalentUtility.Groups];
        foreach (var id in ids)
        {
            var group = CatalogTalentUtility.Group(definitions[id]);
            sums[group] += values[id];
            counts[group]++;
        }
        return CatalogTalentUtility.Together(sums, counts, synergy);
    }

    private static Result<CatalogTalentDraw> Fail(string error) => Result<CatalogTalentDraw>.Fail(error);
}
