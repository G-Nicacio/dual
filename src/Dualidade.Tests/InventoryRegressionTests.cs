using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class InventoryRegressionTests
{
    private static readonly Guid Character = Guid.NewGuid(), Gm = Guid.NewGuid(), Player = Guid.NewGuid();
    private static CampaignState Fixture(ItemKind kind = ItemKind.Weapon)
    {
        var s = new CampaignState(Guid.NewGuid(), "Fixture", 0, [new(Gm, CampaignRole.GameMaster), new(Player, CampaignRole.Player)],
            [new(Character, "Personagem sintético", "", "", "", false, null, Sheet: SheetRules.Create())], [new(Character, Player, true)], [], [], [], [], [], [], Timeline: new(), Assets: new());
        return Apply(s, new(AssetAction.ImportCatalog, Catalog: new(Items: [new("model", "test-1", "Item sintético", kind, "fixture", true, AssetVisibility.Controller, WeightKg: 2, MaximumIntegrity: 100)],
            Properties: [new("integrity", "test-1", "Integridade", PropertyType.Number, "pontos", [EntityKind.Item], EraseBehavior.Unavailable, "fixture")])));
    }
    private static CampaignState Apply(CampaignState s, AssetChange command)
    {
        var r = AssetEngine.Apply(s, Guid.NewGuid(), command with { Reason = command.Reason ?? "Fixture de regressão" }); Assert.True(r.IsSuccess, r.Error); return r.Value!;
    }
    private static CampaignState WithWrittenIntegrity()
    {
        var s = Apply(Fixture(), new(AssetAction.CreateItem, Id: "copy", ModelId: "model", ModelVersion: "test-1", CharacterId: Character));
        s = Apply(s, new(AssetAction.WearItem, Id: "copy", Amount: 70));
        s = Apply(s, new(AssetAction.RegisterProperty, Property: new("integrity", "copy", EntityKind.Item, "integrity", "test-1", PropertyBinding.Integrity)));
        return Apply(s, new(AssetAction.ChangeProperty, Id: "integrity", PropertyAction: PropertyAction.Write, Value: new(Number: 80), ExpiresAt: 10));
    }
    [Theory]
    [InlineData(ItemKind.Weapon)]
    [InlineData(ItemKind.Shield)]
    [InlineData(ItemKind.Armor)]
    [InlineData(ItemKind.Tool)]
    [InlineData(ItemKind.Accessory)]
    public void EquipmentCannotShareAnIntegrityAcrossSeveralPieces(ItemKind kind)
    {
        var s = Fixture(kind); var before = JsonSerializer.Serialize(s);
        var r = AssetEngine.Apply(s, Guid.NewGuid(), new(AssetAction.CreateItem, Id: "stack", ModelId: "model", ModelVersion: "test-1", CharacterId: Character, Quantity: 2, Reason: "Fixture"));
        Assert.Equal("equipment_requires_individual_copy", r.Error); Assert.Equal(before, JsonSerializer.Serialize(s));
        s = Apply(s, new(AssetAction.CreateItem, Id: "one", ModelId: "model", ModelVersion: "test-1", CharacterId: Character));
        s = Apply(s, new(AssetAction.CreateItem, Id: "two", ModelId: "model", ModelVersion: "test-1", CharacterId: Character));
        s = Apply(s, new(AssetAction.WearItem, Id: "one", Amount: 100));
        Assert.Equal(0, InventoryRules.EffectiveIntegrity(s.Assets!.Items!.Single(i => i.Id == "one"))); Assert.Equal(100, InventoryRules.EffectiveIntegrity(s.Assets.Items!.Single(i => i.Id == "two")));
    }
    [Theory]
    [InlineData(ItemKind.Consumable)]
    [InlineData(ItemKind.Ammunition)]
    public void OnlyConsumablesAndAmmunitionRemainStackable(ItemKind kind)
    {
        var s = Apply(Fixture(kind), new(AssetAction.CreateItem, Id: "stack", ModelId: "model", ModelVersion: "test-1", CharacterId: Character, Quantity: 3));
        s = Apply(s, new(AssetAction.ConsumeItem, Id: "stack")); Assert.Equal(2, s.Assets!.Items!.Single().Quantity);
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void WrittenIntegrityGovernsActionsLoadAndProjectionUntilRestored(bool repairBeforeEnd, bool expire)
    {
        var s = Apply(WithWrittenIntegrity(), new(AssetAction.WearItem, Id: "copy", Amount: 40));
        var item = s.Assets!.Items!.Single(); Assert.Equal(0, item.Integrity); Assert.Equal(40, InventoryRules.EffectiveIntegrity(item)); Assert.False(InventoryRules.IsDestroyed(item));
        var gm = AccessPolicy.Project(s, Gm)!.Assets!; Assert.Equal(40, gm.Items.Single().ExactIntegrity); Assert.Equal(0, gm.Items.Single().BaseIntegrity); Assert.Equal("danificado", gm.Items.Single().IntegrityBand);
        var player = AccessPolicy.Project(s, Player)!.Assets!; Assert.Equal(2, player.Loads.Single().WeightKg); Assert.Null(player.Items.Single().ExactIntegrity); Assert.Null(player.Items.Single().BaseIntegrity);
        Assert.Equal(40, PropertyRules.Read(s, s.Assets.Properties!.Single())!.Number);
        s = Apply(s, new(AssetAction.MoveItem, Id: "copy", Position: "mão"));
        if (repairBeforeEnd)
        {
            s = Apply(s, new(AssetAction.RepairItem, Id: "copy", Amount: 10)); Assert.Equal(10, s.Assets!.Items!.Single().Integrity); Assert.Equal(50, InventoryRules.EffectiveIntegrity(s.Assets.Items!.Single()));
        }
        if (expire)
        {
            var result = ResourceEngine.Apply(s, Guid.NewGuid(), null, new(ResourceAction.AdvanceTime, Seconds: 10, Reason: "Fixture de expiração")); Assert.True(result.IsSuccess, result.Error); s = result.Value!;
        }
        else s = Apply(s, new(AssetAction.RestoreProperty, Id: "integrity"));
        item = s.Assets!.Items!.Single(); Assert.Equal(repairBeforeEnd ? 10 : 0, InventoryRules.EffectiveIntegrity(item)); Assert.Equal(!repairBeforeEnd, item.Destroyed);
        player = AccessPolicy.Project(s, Player)!.Assets!; Assert.Equal(repairBeforeEnd ? 2 : 0, player.Loads.Single().WeightKg); Assert.Equal(!repairBeforeEnd, player.Items.Single().Destroyed);
        if (repairBeforeEnd) s = Apply(s, new(AssetAction.MoveItem, Id: "copy", Position: "mochila"));
        else
        {
            Assert.Equal("invalid_item_change", AssetEngine.Apply(s, Guid.NewGuid(), new(AssetAction.MoveItem, Id: "copy", Position: "mão", Reason: "Fixture")).Error);
            Assert.Equal("destroyed_item_no_repair", AssetEngine.Apply(s, Guid.NewGuid(), new(AssetAction.RepairItem, Id: "copy", Amount: 10, Reason: "Fixture")).Error);
            Assert.Equal("destroyed_item_no_repair", AssetEngine.Apply(s, Guid.NewGuid(), new(AssetAction.ChangeProperty, Id: "integrity", PropertyAction: PropertyAction.Write, Value: new(Number: 80), Reason: "Fixture")).Error);
            s = Apply(s, new(AssetAction.ChangeProperty, Id: "integrity")); Assert.True(InventoryRules.IsDestroyed(s.Assets!.Items!.Single()));
            Assert.Equal("destruído", AccessPolicy.Project(s, Player)!.Assets!.Items.Single().IntegrityBand);
        }
    }
    [Fact]
    public void LegacyEquipmentSeparationIsExplicitPreservesReferencesAndCreatesIndependentCopies()
    {
        var s = Apply(Fixture(), new(AssetAction.CreateItem, Id: "old", ModelId: "model", ModelVersion: "test-1", CharacterId: Character, Ammunition: 7));
        s = s with { Assets = s.Assets! with { Items = [s.Assets.Items!.Single() with { Quantity = 2 }] } }; // Snapshot anterior à correção, nunca criado pelo fluxo novo.
        var before = JsonSerializer.Serialize(s);
        Assert.Equal("equipment_stack_requires_separation", AssetEngine.Apply(s, Guid.NewGuid(), new(AssetAction.WearItem, Id: "old", Amount: 10, Reason: "Fixture")).Error);
        var result = AssetEngine.Apply(s, Guid.NewGuid(), new(AssetAction.SeparateEquipment, Id: "old", Reason: "Mestre confirma o estado legado por peça")); Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(before, JsonSerializer.Serialize(s)); s = result.Value!;
        Assert.Equal(2, s.Assets!.Items!.Length); Assert.All(s.Assets.Items, i => Assert.Equal(1, i.Quantity)); Assert.Equal(7, s.Assets.Items.Sum(i => i.Ammunition));
        Assert.Contains(s.Assets.Items, i => i.Id == "old"); Assert.Equal(4, AccessPolicy.Project(s, Player)!.Assets!.Loads.Single().WeightKg);
        s = Apply(s, new(AssetAction.WearItem, Id: "old", Amount: 100)); Assert.Equal(100, InventoryRules.EffectiveIntegrity(s.Assets!.Items!.Single(i => i.Id != "old")));
    }
    [Fact]
    public void LegacySeparationRequiresRestoringPropertiesAndKeepsReferencesOnOriginalCopy()
    {
        var s = WithWrittenIntegrity(); s = s with { Assets = s.Assets! with { Items = [s.Assets.Items!.Single() with { Quantity = 2 }] } };
        var frozen = JsonSerializer.Serialize(s);
        Assert.Equal("restore_properties_before_separation", AssetEngine.Apply(s, Guid.NewGuid(), new(AssetAction.SeparateEquipment, Id: "copy", Reason: "Fixture")).Error);
        Assert.Equal("equipment_stack_requires_separation", AssetEngine.Apply(s, Guid.NewGuid(), new(AssetAction.ChangeProperty, Id: "integrity", PropertyAction: PropertyAction.Write, Value: new(Number: 50), Reason: "Fixture")).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(s));
        s = Apply(s, new(AssetAction.RestoreProperty, Id: "integrity")); s = Apply(s, new(AssetAction.SeparateEquipment, Id: "copy"));
        Assert.All(s.Assets!.Items!, i => Assert.Equal(30, InventoryRules.EffectiveIntegrity(i))); Assert.Single(s.Assets.Properties!);
        Assert.Equal("copy", s.Assets.Properties!.Single().EntityId); Assert.Empty(s.Timeline!.Effects!);
    }
    [Fact]
    public void LegacySnapshotWithoutDestructionMarkerPreservesLiveWritingButCannotReviveMaskedZero()
    {
        var data = new
        {
            Id = "legacy",
            ModelId = "model",
            ModelVersion = "test-1",
            Name = "Legado sintético",
            OwnerCharacterId = Character,
            Position = "mochila",
            Slot = (string?)null,
            Integrity = 0m,
            WeightKg = 2m,
            Overlays = new[] { new PhysicalPropertyOverlay("integrity", PropertyBinding.Integrity, WrittenValue: 40) }
        };
        var legacy = JsonSerializer.Deserialize<ItemInstance>(JsonSerializer.Serialize(data))!; Assert.Null(legacy.Destroyed);
        var s = Fixture() with { Assets = Fixture().Assets! with { Items = [legacy] } };
        s = Apply(s, new(AssetAction.RegisterProperty, Property: new("integrity", "legacy", EntityKind.Item, "integrity", "test-1", PropertyBinding.Integrity)));
        Assert.Equal(40, InventoryRules.EffectiveIntegrity(legacy)); Assert.Equal(2, AccessPolicy.Project(s, Player)!.Assets!.Loads.Single().WeightKg);
        var maskedZero = legacy with { Overlays = [new("integrity", PropertyBinding.Integrity, Unavailable: true)] };
        s = s with { Assets = s.Assets! with { Items = [maskedZero] } };
        Assert.True(InventoryRules.IsDestroyed(maskedZero));
        Assert.Equal("destroyed_item_no_repair", AssetEngine.Apply(s, Guid.NewGuid(), new(AssetAction.ChangeProperty, Id: "integrity", PropertyAction: PropertyAction.Write, Value: new(Number: 80), Reason: "Fixture")).Error);
        s = Apply(s, new(AssetAction.RestoreProperty, Id: "integrity")); Assert.True(s.Assets!.Items!.Single().Destroyed);
    }
}
