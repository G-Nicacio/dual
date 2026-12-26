using System.Numerics;
using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// D09-078: o que o mestre quer de cada talento. Factor só existe em Favored e Disfavored: quantas vezes mais, ou menos, o talento pesa.
public sealed record StarterTalentPreference([property: JsonRequired] string Id, [property: JsonRequired] CandidateTalentPreference Mode,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Factor = null);
// Chance é a contagem exata aproximada para double. Zero quer dizer impossível e 1 quer dizer garantido, sem arredondar até lá.
public sealed record StarterTalentChance(string Id, string Name, double Chance);
public sealed record StarterTalentDraw(CandidateTalentRecipe Recipe, IReadOnlyDictionary<string, double> Chances);
// D09-074: Together pesa os pacotes que trazem os dois; sem ele, pesa os que não juntam os dois. Nenhum par é obrigatório nem proibido.
public sealed record StarterTalentPair(string First, string Second, int Factor, bool Together);

// Sorteio exato entre os pacotes que gastam o orçamento inteiro e trazem os próprios pré-requisitos.
// Sem preferência, quem sorteia continua sendo ReviewedStarterTalents.ChooseRecipe, com a sequência antiga.
public static class StarterTalentPreferences
{
    public const string Invalid = "starter_talent_preferences_invalid";
    public const string Withheld = "starter_talent_preference_withheld";
    public const string RequiredUnavailable = "starter_talent_required_unavailable";
    public const string Infeasible = "starter_talent_preferences_infeasible";
    // Teto técnico do fator, não regra de RPG.
    public const int MaximumFactor = 1000;
    // D09-072: de -100, muitos talentos soltos, a 100, talentos que continuam outros. Não é cota: só pesa os pacotes. Zero é a ausência do campo.
    public const int MaximumDepth = 100;
    public const string InvalidDepth = "starter_talent_depth_invalid";
    public static bool ValidDepth(int? depth) => depth is null or >= -MaximumDepth and <= MaximumDepth and not 0;
    // No máximo 10 vezes por talento, o mesmo teto da escolha inteligente.
    public static int DepthFactor(int? depth) => (int)Numbers.RoundAway(1 + 9m * Math.Abs(depth ?? 0) / MaximumDepth);

    public static StarterTalentPreference[]? Canonical(IReadOnlyCollection<StarterTalentPreference>? preferences, IReadOnlyCollection<string> known) =>
        preferences is null or { Count: 0 } || preferences.Count > known.Count
        || preferences.Any(item => item is null || !known.Contains(item.Id, StringComparer.Ordinal) || !Enum.IsDefined(item.Mode)
            // Neutro é a ausência de preferência: aceitar os dois jeitos de dizer a mesma coisa daria dois selos.
            || item.Mode == CandidateTalentPreference.Neutral
            || item.Mode is CandidateTalentPreference.Favored or CandidateTalentPreference.Disfavored != item.Factor is not null
            || item.Factor is < 2 or > MaximumFactor)
        || preferences.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count() != preferences.Count
            ? null : preferences.OrderBy(item => item.Id, StringComparer.Ordinal).ToArray();

    public static Result<StarterTalentDraw> Draw(IReadOnlyList<CandidateTalentAvailability> options, StarterTalentPreference[] preferences,
        int budget, GenerationSeed seed, ulong slot, int? depth = null, IReadOnlyCollection<StarterTalentPair>? pairs = null)
    {
        if (!ValidDepth(depth))
            return Fail(InvalidDepth);
        if (options.Count > 63)
            return Fail("starter_catalog_not_ready");
        if (budget < 1 || budget > options.Count)
            return Fail("starter_talent_budget_unavailable");
        var index = options.Select((option, position) => (option.Pin.Id, position)).ToDictionary(item => item.Id, item => item.position, StringComparer.Ordinal);
        // Obrigatório que este candidato não pode ter para tudo. Os outros modos não têm o que mudar num talento que já não entraria.
        if (preferences.Any(item => item.Mode == CandidateTalentPreference.Required && !index.ContainsKey(item.Id)))
            return Fail(RequiredUnavailable);
        ulong Bits(CandidateTalentPreference mode) => preferences.Where(item => item.Mode == mode && index.ContainsKey(item.Id))
            .Aggregate(0UL, (mask, item) => mask | 1UL << index[item.Id]);
        var required = Bits(CandidateTalentPreference.Required);
        var excluded = Bits(CandidateTalentPreference.Excluded);
        var favored = Factors(CandidateTalentPreference.Favored);
        var disfavored = Factors(CandidateTalentPreference.Disfavored);
        (ulong Bit, int Factor)[] Factors(CandidateTalentPreference mode) => preferences.Where(item => item.Mode == mode && index.ContainsKey(item.Id))
            .Select(item => (1UL << index[item.Id], item.Factor!.Value)).ToArray();
        // Quem o mestre obrigou ou excluiu já está decidido; nos outros, a profundidade se soma ao que cada preferência já pesa.
        if (depth is { } shape && DepthFactor(shape) is > 1 and var push)
            favored = [.. favored, .. options.Where(option => shape > 0 == option.PrerequisitePackage.Any(id => id != option.Pin.Id)).Select(option => (1UL << index[option.Pin.Id], push))];
        // Pré-requisito fora das opções vira um bit que nenhum pacote tem.
        var requirements = options.Select(option => option.PrerequisitePackage.Aggregate(0UL,
            (mask, id) => mask | (index.TryGetValue(id, out var position) ? 1UL << position : 1UL << 63))).ToArray();
        if (Groups(requirements) is not { } components)
            return Fail("starter_catalog_not_ready");
        var linked = new List<(ulong Mask, int Factor, bool Together)>();
        foreach (var pair in pairs ?? [])
        {
            if (pair.Factor is < 2 or > MaximumFactor || pair.First == pair.Second)
                return Fail(Invalid);
            // Par com talento que este candidato não pode ter não muda nada.
            if (!index.TryGetValue(pair.First, out var first) || !index.TryGetValue(pair.Second, out var second))
                continue;
            var mask = 1UL << first | 1UL << second;
            // Os dois precisam ser contados no mesmo grupo para a chance continuar exata.
            var touched = components.Where(component => (component & mask) != 0).ToArray();
            var merged = touched.Aggregate(0UL, (all, component) => all | component);
            if (BitOperations.PopCount(merged) > MaximumGroup)
                return Fail("starter_catalog_not_ready");
            components = [.. components.Except(touched), merged];
            linked.Add((mask, pair.Factor, pair.Together));
        }

        var groups = components.Select(component => Subsets(component, requirements, budget)
            .Where(mask => (mask & excluded) == 0 && (mask & required) == (component & required))
            .Select(mask => (Mask: mask, Count: BitOperations.PopCount(mask), Weight: Weight(mask, component))).ToArray()).ToArray();
        // Peso do pacote: favorecido presente multiplica; desfavorecido ausente multiplica. Dividir pelo fator daria a mesma proporção, sem inteiros.
        BigInteger Weight(ulong mask, ulong component) =>
            favored.Where(item => (mask & item.Bit) != 0).Aggregate(BigInteger.One, (total, item) => total * item.Factor)
            * disfavored.Where(item => (component & item.Bit) != 0 && (mask & item.Bit) == 0).Aggregate(BigInteger.One, (total, item) => total * item.Factor)
            * linked.Where(item => (component & item.Mask) != 0 && (mask & item.Mask) == item.Mask == item.Together).Aggregate(BigInteger.One, (total, item) => total * item.Factor);

        var after = Table(groups.Length + 1, budget);
        after[groups.Length][0] = BigInteger.One;
        for (var g = groups.Length - 1; g >= 0; g--)
            foreach (var (_, count, weight) in groups[g])
                for (var spent = count; spent <= budget; spent++)
                    after[g][spent] += weight * after[g + 1][spent - count];
        var total = after[0][budget];
        if (total.IsZero)
            return Fail(Infeasible);

        var before = new BigInteger[budget + 1];
        before[0] = BigInteger.One;
        var present = new BigInteger[options.Count];
        for (var g = 0; g < groups.Length; g++)
        {
            var next = new BigInteger[budget + 1];
            foreach (var (mask, count, weight) in groups[g])
            {
                var completions = BigInteger.Zero;
                for (var spent = 0; spent + count <= budget; spent++)
                {
                    next[spent + count] += before[spent] * weight;
                    completions += before[spent] * after[g + 1][budget - count - spent];
                }
                for (var bits = mask; bits != 0; bits &= bits - 1)
                    present[BitOperations.TrailingZeroCount(bits)] += completions * weight;
            }
            before = next;
        }

        var rank = Below(total, seed.CreateStream("starter", slot, "reviewed-talent-package-v5-preferences"));
        var chosen = 0UL;
        var left = budget;
        for (var g = 0; g < groups.Length; g++)
            foreach (var (mask, count, weight) in groups[g])
            {
                if (count > left)
                    continue;
                var completions = weight * after[g + 1][left - count];
                if (rank >= completions)
                {
                    rank -= completions;
                    continue;
                }
                // Cada conclusão do resto aparece `weight` vezes seguidas nesta faixa.
                rank /= weight;
                chosen |= mask;
                left -= count;
                break;
            }
        return Result<StarterTalentDraw>.Success(new(new(options.Where((_, position) => (chosen & 1UL << position) != 0)
                .ToDictionary(option => option.Pin.Id, option => new TalentPreference(CandidateTalentPreference.Required, option.Pin.Version), StringComparer.Ordinal)),
            options.Select((option, position) => (option.Pin.Id, Chance: Ratio(present[position], total))).ToDictionary(item => item.Id, item => item.Chance, StringComparer.Ordinal)));
    }

    private static Result<StarterTalentDraw> Fail(string error) => Result<StarterTalentDraw>.Fail(error);
    private static BigInteger[][] Table(int rows, int budget) => Enumerable.Range(0, rows).Select(_ => new BigInteger[budget + 1]).ToArray();
    // A contagem é exata; o número mostrado é o double mais próximo. Só o impossível dá 0 e só o garantido dá 1.
    // A massa máxima, 2^63 × 1000^63, fica abaixo de 1e209, dentro do double: a divisão não estoura nem vira zero.
    private static double Ratio(BigInteger part, BigInteger total) =>
        part.IsZero ? 0 : part == total ? 1 : Math.Min((double)part / (double)total, Math.BitDecrement(1d));

    // Sorteio sem viés em [0, limite): junta palavras de 64 bits e recusa a sobra.
    private static BigInteger Below(BigInteger bound, GenerationRandom random)
    {
        var words = (int)((bound.GetBitLength() + 63) / 64);
        var space = BigInteger.One << (64 * words);
        var accepted = space - space % bound;
        while (true)
        {
            var value = BigInteger.Zero;
            for (var word = 0; word < words; word++)
                value = value << 64 | random.NextUInt64();
            if (value < accepted)
                return value % bound;
        }
    }

    private const int MaximumGroup = 12;
    // Grupos independentes de talentos ligados por pré-requisito. Grupo grande demais recusa, em vez de cair numa busca exponencial.
    private static List<ulong>? Groups(ulong[] requirements)
    {
        var domain = (1UL << requirements.Length) - 1;
        var groups = new List<ulong>();
        for (var remaining = domain; remaining != 0; remaining &= ~groups[^1])
        {
            var component = remaining & unchecked(0UL - remaining);
            ulong previous;
            do
            {
                previous = component;
                for (var i = 0; i < requirements.Length; i++)
                    if ((component & (1UL << i | requirements[i])) != 0)
                        component |= (1UL << i | requirements[i]) & domain;
            } while (previous != component);
            if (BitOperations.PopCount(component) > MaximumGroup)
                return null;
            groups.Add(component);
        }
        return groups;
    }

    private static IEnumerable<ulong> Subsets(ulong component, ulong[] requirements, int budget)
    {
        for (var subset = component; ; subset = subset - 1 & component)
        {
            var closed = true;
            for (var bits = subset; closed && bits != 0; bits &= bits - 1)
            {
                var needed = requirements[BitOperations.TrailingZeroCount(bits)];
                closed = (subset & needed) == needed;
            }
            if (closed && BitOperations.PopCount(subset) <= budget)
                yield return subset;
            if (subset == 0)
                yield break;
        }
    }
}
