using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class VoxCatalogReadinessTests
{
    private static ManifestationDefinition Definition() => VoxLearningTests.Definition() with
    {
        Access = new([], MasteryId: "vox", Eligible: true),
        Activation = new(ActivationKind.Active, ActionCost: "main"),
        Effects = [new(0, EffectOperation.Manual, "always", "Fixture")]
    };

    [Fact]
    public void GradedVoxCannotClaimForeignOriginEvenWithoutNumericEffects()
    {
        var d = Definition();
        Assert.True(AssetCatalogRules.Import(new(), new(Manifestations: [d])).IsSuccess);
        foreach (var origin in new[] { new ManifestationOrigin(EntityKind.Character, RelicId: "relic"),
            new ManifestationOrigin(EntityKind.Character, TechniqueId: "technique"),
            new ManifestationOrigin(EntityKind.Character, SourceId: "source"), new ManifestationOrigin(EntityKind.Relic) })
            Assert.Equal("invalid_asset_catalog", AssetCatalogRules.Import(new(), new(Manifestations: [d with { Origin = origin }])).Error);
        var relic = d with { Category = ManifestationCategory.Relic, VoxGrade = null, Origin = new(EntityKind.Relic, RelicId: "relic") };
        Assert.True(AssetCatalogRules.Import(new(), new(Manifestations: [relic])).IsSuccess);
        Assert.False(VoxInstantRules.Supported(relic));
    }

    [Fact]
    public void ArbitratedConventionalModesCannotIgnoreStructuredTargeting()
    {
        var d = Definition();
        var reaction = d with { Activation = new(ActivationKind.Active, ActionCost: "reaction", Trigger: "incoming-attack") };
        Assert.True(VoxInstantRules.Supported(d));
        Assert.True(VoxInstantRules.SupportedReaction(reaction));
        foreach (var targeting in new[] { new ManifestationTargeting(RangeMetres: 1), new ManifestationTargeting(LineOfSight: true),
            new ManifestationTargeting(LineOfEffect: true), new ManifestationTargeting(Area: "sphere"),
            new ManifestationTargeting(Difficulty: 10), new ManifestationTargeting(Defense: "block") })
        {
            Assert.False(VoxInstantRules.Supported(d with { Targeting = targeting }));
            Assert.False(VoxInstantRules.SupportedReaction(reaction with { Targeting = targeting }));
        }
    }
}
