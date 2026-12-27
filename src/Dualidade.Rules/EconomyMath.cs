namespace Dualidade.Rules;

// Potência em decimal, sem Math.Pow: a biblioteca nativa difere no último dígito entre Windows e Linux,
// e um mês repetido precisa dar o mesmo número nas duas máquinas.
internal static class EconomyMath
{
    private const decimal Ln2 = 0.6931471805599453094172321215m;

    internal static decimal Power(decimal value, decimal exponent)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
        if (exponent == 0 || value == 1) return 1;
        if (exponent == 1) return value;
        return decimal.Round(Exp(checked(exponent * Ln(value))), 18, MidpointRounding.AwayFromZero);
    }

    private static decimal Ln(decimal value)
    {
        var halvings = 0;
        while (value > 1.5m) { value /= 2; halvings++; }
        while (value < .75m) { value *= 2; halvings--; }
        var ratio = (value - 1) / (value + 1);
        decimal square = ratio * ratio, power = ratio, sum = 0;
        for (var term = 1; power != 0 && term < 200; term += 2, power *= square) sum += power / term;
        return 2 * sum + halvings * Ln2;
    }

    private static decimal Exp(decimal value)
    {
        // Abaixo disso o resultado some na 28ª casa; acima não cabe em decimal.
        if (value < -64) return 0;
        if (value > 66) throw new OverflowException();
        var doublings = (int)decimal.Round(value / Ln2, 0, MidpointRounding.AwayFromZero);
        var rest = value - doublings * Ln2;
        decimal term = 1, sum = 1;
        for (var step = 1; term != 0 && step < 60; step++) { term = term * rest / step; sum += term; }
        for (; doublings > 0; doublings--) sum = checked(sum * 2);
        for (; doublings < 0; doublings++) sum /= 2;
        return sum;
    }
}
