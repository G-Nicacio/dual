using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    [Theory]
    [InlineData(1, false, false)]
    [InlineData(20, true, false)]
    [InlineData(1, false, true)]
    [InlineData(20, true, true)]
    public void MundaneInventoryWeaponUsesExistingWearAndCannotRestoreAfterDestruction(int face, bool success, bool overlay)
    {
        var state = Ready(map: true);
        var model = new ItemModel("weapon-model", "1", "Arma mundana", ItemKind.Weapon, "Fixture", Verified: true, MaximumIntegrity: 100,
            WeightKg: 1, Weapon: new("long-blades", [new(1, 6)], [AttributeKind.Strength], 2, 1));
        var item = new ItemInstance("weapon", model.Id, model.Version, model.Name, A, "inventário", null, overlay ? 30 : 100, Overlays: overlay ? [new("writing", PropertyBinding.Integrity, WrittenValue: 80)] : null, Destroyed: false);
        state = state with { Assets = state.Assets! with { Catalog = state.Assets.Catalog! with { Items = [model] }, Items = [item] } };
        var target = new SpatialEntity("weapon-proxy", model.Name, new(1), new(1, 1, 2), Integrity: 100, Source: "Fixture", Public: true,
            Properties: ["mundane"], Rupture: new("weapon-approval", 500, 20, 100, "Fonte", "Arbitragem", ItemId: item.Id));
        var approved = ArenaRules.Admin(state, new(ArenaAction.UpsertEntity, Entity: target, Reason: "Fixture")); Assert.True(approved.IsSuccess, approved.Error); state = approved.Value!;
        var use = Use(RacialCapabilityKind.Rozbicie, new(Pin(RacialCapabilityKind.Rozbicie), EntityId: target.Id)) with { PhysicalRolls = [new(20, face)] };
        state = Do(state, use); var result = Assert.Single(state.Assets!.Items!);
        Assert.Equal(success ? 0 : overlay ? 55 : 75, InventoryRules.EffectiveIntegrity(result)); Assert.Equal(success, InventoryRules.IsDestroyed(result));
        Assert.False(CombatEngine.Apply(state, Guid.NewGuid(), use).IsSuccess);
    }
}
