using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DeclarationUsesExplicitConcentrationMetadataAndPreservesCommittedCost(bool concentrating)
    {
        var state = Both(Ready(RacialOrigin.PureDemon)); var e = Encounter(state);
        var d = Definition(RacialCapabilityKind.Blutspur) with
        {
            Id = "manifestation",
            Category = ManifestationCategory.DemonicArt,
            Targeting = new(),
            Duration = new(Unit: "manual", RequiresConcentration: concentrating)
        };
        state = state with
        {
            Assets = state.Assets! with
            {
                Catalog = state.Assets.Catalog! with { Manifestations = [.. state.Assets.Catalog!.Manifestations!, d] },
                Instances = [new("activation", d.Id, d.Version, A, null, [], "", "", 123, 0, 0, 0, null, InstanceStatus.Active, [], [], "Fonte sintética", "Fixture")]
            }
        };
        var cursor = e.RandomCursor; var energy = Character(state, A).CurrentEnergy;
        state = RacialDeclarationRules.Open(state, A, Guid.NewGuid(), "activation");
        Assert.Equal(concentrating, Encounter(state).Pending is not null); Assert.Equal(cursor, Encounter(state).RandomCursor);
        if (!concentrating) return;
        Assert.False(CombatEngine.Apply(state, Guid.NewGuid(), Use(RacialCapabilityKind.Hollenschrei, actor: A)).IsSuccess);
        Assert.Equal(B, Encounter(state).Pending!.ReactorId); Assert.Equal("racial-manifestation", Encounter(state).Pending!.Kind);
        state = Do(state, Use(RacialCapabilityKind.Hollenschrei, actor: B) with { PhysicalRolls = [new(6, 1), new(6, 1), new(6, 1), new(6, 1), new(6, 1), new(20, 1)] });
        Assert.Null(Encounter(state).Pending); Assert.Equal(energy, Character(state, A).CurrentEnergy);
        var instance = Assert.Single(state.Assets!.Instances!); Assert.Equal(123, instance.OwnCostPaid); Assert.Equal(InstanceStatus.Ended, instance.Status);
    }
    [Fact]
    public void TechniqueAmplificationIsSpecificVersionedSourcedAndNeverAppliesToVox()
    {
        var state = Ready(); var d = Definition(RacialCapabilityKind.Doskonalosc) with
        {
            Category = ManifestationCategory.Innate,
            Origin = new(EntityKind.Character, TechniqueId: "own"),
            Targeting = new(),
            AmplifiableParameters = [new("radius", TechniqueParameterKind.Range, 10, "Parâmetro aprovado")]
        };
        state = RacialCapabilityRules.Store(state, A, [new("dosk", Pin(RacialCapabilityKind.Doskonalosc), RacialCapabilityKind.Doskonalosc, 0, null, 5, "Fixture", ChosenTechniqueId: "own")]);
        Assert.Equal(20, TechniqueAmplificationRules.Parameter(Character(state, A), d, "radius").Value);
        Assert.False(TechniqueAmplificationRules.Parameter(Character(state, A), d, "damage").IsSuccess);
        Assert.False(TechniqueAmplificationRules.Valid(d with { Category = ManifestationCategory.Vox }));
        Assert.False(TechniqueAmplificationRules.Valid(d with { AmplifiableParameters = [new("radius", TechniqueParameterKind.Range, 10, "")] }));
    }
}
