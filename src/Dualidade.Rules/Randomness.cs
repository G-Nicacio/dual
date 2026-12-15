using System.Security.Cryptography;

namespace Dualidade.Rules;

public interface IRandomSource { int NextInclusive(int sides); }

public sealed class CryptoRandomSource : IRandomSource
{
    public int NextInclusive(int sides)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sides, 1);
        return (int)RandomNumberGenerator.GetInt32(sides) + 1;
    }
}

// Algoritmo estável e versionado para testes/headless; nunca usado na API real.
public sealed class SeededRandomSource(uint seed) : IRandomSource
{
    private uint state = seed == 0 ? 0x9E3779B9 : seed;
    public int NextInclusive(int sides)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sides, 1);
        var bound = (uint)sides;
        var threshold = unchecked(0u - bound) % bound;
        uint sample;
        do
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            sample = state;
        } while (sample < threshold);
        return (int)(sample % bound) + 1;
    }
}
