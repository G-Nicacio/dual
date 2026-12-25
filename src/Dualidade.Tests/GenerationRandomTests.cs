using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class GenerationRandomTests
{
    [Theory]
    [InlineData(0UL, 0x11FAB5F78F71F5BCUL, 0x6E3ABD55F2DD9F0AUL, 0x26E954FDBFF63F47UL, 0x427C6AEE052944D9UL)]
    [InlineData(ulong.MaxValue, 0x735362C6ED62B34CUL, 0x7A45DDE0B0702726UL, 0xB34DA8A15723292BUL, 0x90ACF9AED35EA9E6UL)]
    public void ReproducesVersionOneVectors(ulong address, ulong subSeed, ulong first, ulong second, ulong third)
    {
        var seed = CreateSeed(address);
        Assert.Equal(subSeed, seed.DeriveSubSeed("receita/á", address, "classe", address));

        var stream = seed.CreateStream("receita/á", address, "classe", address);
        Assert.Equal(first, stream.NextUInt64());
        Assert.Equal(second, stream.NextUInt64());
        Assert.Equal(third, stream.NextUInt64());
        Assert.Equal(first, seed.CreateStream("receita/á", address, "classe", address).NextUInt64());
    }

    [Fact]
    public void EachAddressAndVersionFieldChangesTheStream()
    {
        var seed = CreateSeed(7);
        ulong[] subSeeds =
        [
            seed.DeriveSubSeed("ab", 13, "c", 2),
            seed.DeriveSubSeed("a", 13, "bc", 2),
            seed.DeriveSubSeed("ab", 14, "c", 2),
            seed.DeriveSubSeed("ab", 13, "C", 2),
            seed.DeriveSubSeed("ab", 13, "c", 3),
            CreateSeed(8).DeriveSubSeed("ab", 13, "c", 2),
            new GenerationSeed(7, 1, "rules/v2", "catalog/v1", "template/v1").DeriveSubSeed("ab", 13, "c", 2),
            new GenerationSeed(7, 1, "rules/v1", "catalog/v2", "template/v1").DeriveSubSeed("ab", 13, "c", 2),
            new GenerationSeed(7, 1, "rules/v1", "catalog/v1", "template/v2").DeriveSubSeed("ab", 13, "c", 2)
        ];
        Assert.Equal(subSeeds.Length, subSeeds.Distinct().Count());
    }

    [Fact]
    public void CandidateAndCategoryStreamsCanBeProcessedInAnyOrder()
    {
        var seed = CreateSeed(7);
        var addresses = (from slot in Enumerable.Range(0, 64)
                         from category in new[] { "classe", "nivel" }
                         select (Slot: (ulong)slot, Category: category)).ToArray();
        var expected = addresses.Select(address =>
            seed.CreateStream("receita", address.Slot, address.Category).NextUInt64()).ToArray();
        var observed = new ulong[addresses.Length];

        Parallel.For(0, addresses.Length, index =>
        {
            var target = addresses.Length - 1 - index;
            var (slot, category) = addresses[target];
            observed[target] = seed.CreateStream("receita", slot, category).NextUInt64();
        });

        Assert.Equal(expected, observed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void InvalidIdentifiersIdentifyTheirParameter(string? identifier)
    {
        var seed = CreateSeed(7);
        Assert.ThrowsAny<ArgumentException>(() => new GenerationSeed(7, 1, identifier!, "catalog", "template"));
        var recipeError = Assert.ThrowsAny<ArgumentException>(() => seed.CreateStream(identifier!, 0, "category"));
        Assert.Equal("recipeId", recipeError.ParamName);
        var categoryError = Assert.ThrowsAny<ArgumentException>(() => seed.CreateStream("recipe", 0, identifier!));
        Assert.Equal("categoryId", categoryError.ParamName);
    }

    [Fact]
    public void UnknownAlgorithmAndMalformedUnicodeAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GenerationSeed(7, 2, "rules", "catalog", "template"));
        Assert.Throws<ArgumentException>(() => CreateSeed(7).DeriveSubSeed("receita", 0, "\uD800"));
    }

    private static GenerationSeed CreateSeed(ulong seed) => new(seed, 1, "rules/v1", "catalog/v1", "template/v1");
}
