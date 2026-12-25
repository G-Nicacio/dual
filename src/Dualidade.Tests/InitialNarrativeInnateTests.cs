using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class InitialNarrativeInnateTests
{
    [Fact]
    public void RegistrationCreatesIndependentPrivateOwnershipWithoutManifestations()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var command = Guid.NewGuid();
        var choice = new InitialNarrativeInnate(0, "Inata", "Conceito");
        var original = new AssetState();
        var one = InitialNarrativeInnateRules.Register(original, first, "A", choice, command, 0);
        Assert.True(one.IsSuccess, one.Error);
        var two = InitialNarrativeInnateRules.Register(one.Value!, second, "B", choice with { Slot = 1 }, command, 0);
        Assert.True(two.IsSuccess, two.Error);
        Assert.Null(original.Souls);
        var assets = two.Value!;
        Assert.Equal(2, assets.Souls!.Length);
        Assert.Equal(2, assets.Techniques!.Length);
        Assert.Equal(2, assets.Ownership!.Length);
        Assert.Equal(6, assets.History!.Length);
        Assert.Null(assets.Catalog);
        Assert.Null(assets.Instances);
        var technique = Assert.Single(assets.Techniques!, t => AssetEngine.TechniqueAccess(assets, t.Id, first));
        Assert.Equal(AssetVisibility.MasterOnly, technique.Visibility);
        Assert.False(AssetEngine.TechniqueAccess(assets, technique.Id, second));
        Assert.Equal("generation_innate_identity_conflict", InitialNarrativeInnateRules.Register(assets, first, "A", choice, command, 0).Error);
    }

    [Fact]
    public void InvalidDeclarationsDoNotCreateAssets()
    {
        var character = Guid.NewGuid();
        var command = Guid.NewGuid();
        var original = new AssetState();
        var valid = new InitialNarrativeInnate(0, "Inata", "Conceito");
        foreach (var choice in new[] { valid with { Slot = -1 }, valid with { Slot = 20 }, valid with { Name = " Inata" },
            valid with { Concept = "" }, valid with { Description = new string('x', 20001) } })
        {
            Assert.False(InitialNarrativeInnateRules.Valid(choice));
            Assert.Equal("generation_innate_invalid_plan", InitialNarrativeInnateRules.Register(original, character, "A", choice, command, 0).Error);
        }
        Assert.Null(original.Techniques);
    }
}
