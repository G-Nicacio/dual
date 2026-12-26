namespace Dualidade.Rules.Generation;

// Sorteio único por candidato dos eventos raros. Cada evento tem a própria sequência, sempre da seed da receita.
internal static class RareEvent
{
    internal static bool ValidPercent(decimal percent) => percent is > 0 and <= 100;

    internal static bool Occurs(decimal percent, GenerationSeed seed, string recipeId, ulong slot, string stream)
    {
        if (!ValidPercent(percent))
            throw new ArgumentOutOfRangeException(nameof(percent));
        return (decimal)(seed.CreateStream(recipeId, slot, stream).NextUInt64() >> 12) / 4503599627370496m * 100 < percent;
    }
}
