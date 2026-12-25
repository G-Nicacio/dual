namespace Dualidade.Rules.Generation;

// A mutable SplitMix64 stream for a single generation address.
public sealed class GenerationRandom
{
    private ulong state;

    internal GenerationRandom(ulong subSeed) => state = subSeed;

    public ulong NextUInt64()
    {
        unchecked
        {
            state += 0x9E3779B97F4A7C15UL;
            var value = state;
            value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
            value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
            return value ^ (value >> 31);
        }
    }
}
