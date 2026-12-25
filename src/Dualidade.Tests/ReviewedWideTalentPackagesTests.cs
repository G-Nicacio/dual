using System.Numerics;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class ReviewedWideTalentPackagesTests
{
    private static GenerationSeed Seed() => new(42, GenerationSeed.CurrentAlgorithmVersion, "rules", "catalog", "fixture");

    [Theory]
    [InlineData(28)]
    [InlineData(32)]
    [InlineData(36)]
    [InlineData(40)]
    public void WidePackagesAreExactClosedDiverseAndDeterministic(int budget)
    {
        var requirements = new ulong[48];
        for (var i = 0; i < requirements.Length; i += 4)
        {
            requirements[i + 1] = 1UL << i;
            requirements[i + 2] = 1UL << i;
            requirements[i + 3] = (1UL << i) | (1UL << (i + 1)) | (1UL << (i + 2));
        }
        var seen = new HashSet<ulong>();
        for (ulong slot = 0; slot < 32; slot++)
        {
            var draw = ReviewedTalentPackages.DrawWide(requirements, budget, Seed(), slot);
            Assert.NotNull(draw);
            var mask = draw.GetValueOrDefault();
            Assert.Equal(budget, BitOperations.PopCount(mask));
            Assert.Equal(0UL, mask >> requirements.Length);
            for (var i = 0; i < requirements.Length; i++)
                if ((mask & (1UL << i)) != 0)
                    Assert.Equal(requirements[i], mask & requirements[i]);
            Assert.Equal(draw, ReviewedTalentPackages.DrawWide(requirements, budget, Seed(), slot));
            seen.Add(mask);
        }
        Assert.True(seen.Count > 1);
        Assert.Contains(seen, mask => (mask >> 32) != 0);
    }

    [Fact]
    public void WideSamplerRejectsMissingRequirementsAndUnsupportedDomains()
    {
        var requirements = new ulong[63];
        requirements[62] = 1UL << 63;
        requirements[61] = 1UL << 62;
        var exact = ReviewedTalentPackages.DrawWide(requirements, 61, Seed(), 0);
        Assert.Equal<ulong?>((1UL << 61) - 1, exact);
        Assert.Null(ReviewedTalentPackages.DrawWide(requirements, 62, Seed(), 0));
        Assert.Null(ReviewedTalentPackages.DrawWide(new ulong[64], 40, Seed(), 0));
        Assert.Null(ReviewedTalentPackages.DrawWide(requirements, 0, Seed(), 0));
        Assert.Null(ReviewedTalentPackages.DrawWide(requirements, 64, Seed(), 0));
        var largeComponent = new ulong[40];
        for (var i = 1; i < 13; i++)
            largeComponent[i] = 1;
        Assert.Null(ReviewedTalentPackages.DrawWide(largeComponent, 28, Seed(), 0));
    }

    [Fact]
    public void WideUnrankingMatchesIndependentEnumerationWithUnavailableHighBits()
    {
        // Four selectable nodes in two independent chains, with 36 unavailable nodes.
        // Legal pairs in the sampler's component order: {2,3}, {0,2}, {0,1}.
        var requirements = Enumerable.Repeat(1UL << 63, 40).ToArray();
        requirements[0] = 0;
        requirements[1] = 1;
        requirements[2] = 0;
        requirements[3] = 4;
        var legal = new ulong[] { 12, 5, 3 };
        var seen = new HashSet<ulong>();
        for (ulong slot = 0; slot < 64; slot++)
        {
            var rng = Seed().CreateStream("starter", slot, "reviewed-talent-package-v4");
            ulong draw;
            do { draw = rng.NextUInt64(); } while (draw < 1);
            var expected = legal[(int)(draw % 3)];
            var actual = ReviewedTalentPackages.DrawWide(requirements, 2, Seed(), slot);
            Assert.Equal<ulong?>(expected, actual);
            seen.Add(expected);
        }
        Assert.Equal(legal.Length, seen.Count);
    }
}
