namespace Dualidade.Rules.Generation;

// AtLeast[k - 1] é a chance de a perícia terminar com k pontos comprados ou mais; vai até o máximo pedido.
// 0 e 1 aparecem só quando a receita prova impossibilidade ou certeza; o resto é aproximação numérica, sempre entre os dois.
public sealed record SkillOdds(string Id, decimal Weight, int Minimum, int Maximum, double[] AtLeast)
{
    public double Mean => AtLeast.Sum();
}

// Distribuição teórica do sorteio incremental de perícias, sem simular nem consumir seed.
// Cada ponto escolhe uma perícia ainda abaixo do máximo, na proporção dos pesos. Isso equivale a relógios de Poisson
// independentes, um por perícia, com taxa igual ao peso, observados até o orçamento acabar: ignorar quem já está cheio
// não muda a ordem dos outros. Logo, a perícia recebe k pontos se, no seu k-ésimo toque, as outras somam no máximo total - k.
internal static class CandidateSkillOdds
{
    private const double Step = 0.05;

    internal static double[][] AtLeast(int budget, AllocationPreference[] bounds)
    {
        var total = budget - bounds.Sum(bound => bound.Minimum);
        var capacity = bounds.Select(bound => bound.Maximum - bound.Minimum).ToArray();
        var rates = bounds.Select(bound => (double)bound.Weight).ToArray();
        // Peso zero só entra quando todas as de peso positivo estão cheias; aí todas valem o mesmo.
        var positive = Enumerable.Range(0, bounds.Length).Where(i => capacity[i] > 0 && rates[i] > 0).ToArray();
        var zero = Enumerable.Range(0, bounds.Length).Where(i => capacity[i] > 0 && rates[i] == 0).ToArray();
        var gained = capacity.Select(size => new double[size]).ToArray();
        var fits = positive.Sum(i => capacity[i]);
        Draw(positive, Math.Min(total, fits));
        foreach (var index in zero)
            rates[index] = 1;
        Draw(zero, Math.Max(0, total - fits));
        return bounds.Select((bound, i) => Enumerable.Repeat(1.0, bound.Minimum).Concat(gained[i]).ToArray()).ToArray();

        void Draw(int[] group, int points)
        {
            if (points == 0)
                return;
            foreach (var same in group.GroupBy(i => (rates[i], capacity[i])))
            {
                var first = same.First();
                var others = group.Where(i => i != first).ToArray();
                var result = Tail(rates[first], capacity[first], others, points);
                foreach (var index in same)
                    result.CopyTo(gained[index], 0);
            }
        }

        // Integral de densidade(k-ésimo toque em t) x P(outras até t <= pontos - k), com t = e^x. A regra do trapézio
        // converge exponencialmente aqui; os testes comparam com a enumeração exata em frações.
        double[] Tail(double rate, int size, int[] others, int points)
        {
            var result = new double[Math.Min(size, points)];
            for (var x = -40.0; x <= 7; x += Step)
            {
                var clock = Math.Exp(x); // t vezes a taxa desta perícia
                var spent = Spent(clock / rate, others, points - 1);
                var density = Math.Exp(-clock) * Step;
                for (var k = 1; k <= result.Length; k++)
                {
                    density *= k == 1 ? clock : clock / (k - 1);
                    result[k - 1] += density * spent[points - k];
                }
            }
            // As outras não gastam tudo sozinhas: o que sobra vem para esta, com certeza. Fora disso, arredondar para 0 ou 1
            // seria afirmar o que o cálculo não prova.
            var certain = points - others.Sum(i => capacity[i]);
            return [.. result.Select((value, i) => i < certain ? 1 : Math.Clamp(value, double.Epsilon, Math.BitDecrement(1))),
                .. new double[size - result.Length]];
        }

        // Acumulada da soma das outras perícias no tempo t, cada uma cortada no próprio máximo.
        double[] Spent(double time, int[] others, int limit)
        {
            var sums = new double[limit + 1];
            sums[0] = 1;
            foreach (var index in others)
            {
                var next = new double[limit + 1];
                var chance = Math.Exp(-rates[index] * time);
                var rest = 1.0;
                for (var own = 0; own <= Math.Min(capacity[index], limit); own++)
                {
                    var mass = own == capacity[index] ? Math.Max(0, rest) : chance;
                    for (var sum = own; sum <= limit; sum++)
                        next[sum] += sums[sum - own] * mass;
                    rest -= chance;
                    chance *= rates[index] * time / (own + 1);
                }
                sums = next;
            }
            for (var sum = 1; sum <= limit; sum++)
                sums[sum] += sums[sum - 1];
            return sums;
        }
    }
}
