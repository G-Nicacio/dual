using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class ManualCandidateEquipmentTests
{
    private static ItemModel Sword => new("sword", "1", "Espada de teste", ItemKind.Weapon, "Fixture", true,
        WeightKg: 3, Price: 12, MaximumIntegrity: 100, Weapon: new("swords", [new(1, 6)], [AttributeKind.Strength], 1, 1));
    private static ItemModel Shield => new("shield", "1", "Escudo de teste", ItemKind.Shield, "Fixture", true,
        WeightKg: 4, Price: 8, MaximumIntegrity: 60, Defense: new("shield", 0, 2, 0, 0));
    private static ItemModel Pack => new("pack", "1", "Consumível de teste", ItemKind.Consumable, "Fixture", true,
        WeightKg: 1, MaximumIntegrity: 1);
    private static CampaignState State(params ItemModel[] items) => new(Guid.NewGuid(), "Fixture", 0, [], [], [], [], [], [], [], [], [],
        Assets: new(Catalog: new(Items: items)));

    [Fact]
    public void ValidPlanPinsExactModelsAndReproducesWeightWithoutMutation()
    {
        var state = State(Sword, Shield, Pack);
        ManualEquipmentChoice[] choices = [new("sword", "1", EquipmentPlacement.PrimaryHand), new("shield", "1", EquipmentPlacement.ShieldHand),
            new("pack", "1", EquipmentPlacement.Carried, 3)];
        var plan = ManualCandidateEquipment.Prepare(state, SheetRules.Create(), choices);
        Assert.True(plan.IsSuccess, plan.Error);
        var value = plan.Value!;
        Assert.Equal(10m, value.WeightKg);
        Assert.Equal(2, value.HandsUsed);
        Assert.Null(value.TotalPrice);
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(value), System.Text.Json.JsonSerializer.Serialize(
            ManualCandidateEquipment.Prepare(state, SheetRules.Create(), choices.Reverse().ToArray()).Value));
        Assert.Null(state.Assets!.Items);
        var owner = Guid.NewGuid();
        var sword = ManualCandidateEquipment.Instance(value.Items.Single(i => i.ModelId == "sword"), owner, "new-copy", "Fixture");
        Assert.Equal(owner, sword.OwnerCharacterId);
        Assert.Equal("mão", sword.Position);
        Assert.Equal(100m, sword.Integrity);
        Assert.Equal(0, sword.Ammunition);
    }

    [Fact]
    public void RejectsUnknownVersionsMissingWeightsUnverifiedModelsAndNonStackableQuantity()
    {
        var sheet = SheetRules.Create();
        ManualEquipmentChoice[] choices = [new("sword", "1", EquipmentPlacement.Carried)];
        Assert.Equal("generation_equipment_model_unavailable", ManualCandidateEquipment.Prepare(State(Sword with { Version = "2" }), sheet, choices).Error);
        Assert.Equal("generation_equipment_model_unavailable", ManualCandidateEquipment.Prepare(State(Sword with { Verified = false }), sheet, choices).Error);
        Assert.Equal("generation_equipment_model_unavailable", ManualCandidateEquipment.Prepare(State(Sword with { WeightKg = null }), sheet, choices).Error);
        Assert.Equal("equipment_requires_individual_copy", ManualCandidateEquipment.Prepare(State(Sword), sheet, [choices[0] with { Quantity = 2 }]).Error);
    }

    [Fact]
    public void RejectsHandConflictsAndUnresolvedWeaponRequirements()
    {
        var sheet = SheetRules.Create();
        ManualEquipmentChoice[] choices = [new("sword", "1", EquipmentPlacement.PrimaryHand), new("shield", "1", EquipmentPlacement.ShieldHand)];
        Assert.Equal("equipment_hands_occupied", ManualCandidateEquipment.Prepare(State(Sword with { Weapon = Sword.Weapon! with { Hands = 2 } }, Shield), sheet, choices).Error);
        Assert.Equal("generation_equipment_weapon_requires_arbitration", ManualCandidateEquipment.Prepare(State(Sword with { Weapon = Sword.Weapon! with { Family = "firearms" } }, Shield), sheet, choices).Error);
        Assert.Equal("generation_equipment_weapon_requires_arbitration", ManualCandidateEquipment.Prepare(State(Sword with { Weapon = Sword.Weapon! with { Requirements = "Fixture" } }, Shield), sheet, choices).Error);
        Assert.Equal("generation_equipment_invalid_plan", ManualCandidateEquipment.Prepare(State(Sword, Shield), sheet, [choices[0], choices[0]]).Error);
    }

    [Fact]
    public void DistinguishesComfortableFromImpossibleLoadAndKeepsModelFingerprint()
    {
        var sheet = SheetRules.Create();
        ManualEquipmentChoice[] choices = [new("pack", "1", EquipmentPlacement.Carried)];
        var original = ManualCandidateEquipment.Prepare(State(Pack with { WeightKg = 30 }), sheet, choices);
        Assert.True(original.IsSuccess, original.Error);
        Assert.True(original.Value!.WeightKg > original.Value.ComfortableKg);
        Assert.Equal("equipment_load_limit", ManualCandidateEquipment.Prepare(State(Pack with { WeightKg = 51 }), sheet, choices).Error);
        var altered = ManualCandidateEquipment.Prepare(State(Pack with { WeightKg = 30, Description = "Outra definição" }), sheet, choices);
        Assert.True(altered.IsSuccess, altered.Error);
        Assert.NotEqual(original.Value.Items[0].ModelFingerprint, altered.Value!.Items[0].ModelFingerprint);
    }

    [Fact]
    public void AssistedPoolIsDeterministicAndJointlyRespectsHandsAndComfort()
    {
        var twoHanded = Sword with { Id = "greatsword", Weapon = Sword.Weapon! with { Hands = 2 } };
        var state = State(Sword, twoHanded, Shield, Pack);
        var sheet = SheetRules.Create();
        var seed = new GenerationSeed(42, 1, "rules", "catalog", "template");
        ManualEquipmentChoice[] choices = [new("sword", "1", EquipmentPlacement.PrimaryHand),
            new("greatsword", "1", EquipmentPlacement.PrimaryHand), new("shield", "1", EquipmentPlacement.ShieldHand),
            new("pack", "1", EquipmentPlacement.Carried, 2)];
        var variations = new HashSet<string>(StringComparer.Ordinal);
        for (ulong slot = 0; slot < 64; slot++)
        {
            var result = AssistedCandidateEquipment.Prepare(state, sheet, choices, seed, slot);
            Assert.True(result.IsSuccess, result.Error);
            var plan = result.Value!;
            Assert.InRange(plan.HandsUsed, 0, 2);
            Assert.True(plan.WeightKg <= plan.ComfortableKg);
            Assert.Equal(2, Assert.Single(plan.Items, i => i.ModelId == "pack").Quantity);
            Assert.True(plan.Items.Count(i => i.Placement == EquipmentPlacement.PrimaryHand) <= 1);
            var serialized = System.Text.Json.JsonSerializer.Serialize(plan);
            Assert.Equal(serialized, System.Text.Json.JsonSerializer.Serialize(
                AssistedCandidateEquipment.Prepare(state, sheet, choices.Reverse().ToArray(), seed, slot).Value));
            variations.Add(serialized);
        }
        Assert.True(variations.Count > 1);
        Assert.Null(state.Assets!.Items);
    }

    [Fact]
    public void AssistedPoolMayLeaveAnOptionalPositionEmptyButDoesNotDropMandatoryCarriedItems()
    {
        var state = State(Sword with { WeightKg = 51 }, Pack with { WeightKg = 30 });
        var seed = new GenerationSeed(42, 1, "rules", "catalog", "template");
        var sheet = SheetRules.Create();
        var result = AssistedCandidateEquipment.Prepare(state, sheet, [new("sword", "1", EquipmentPlacement.PrimaryHand),
            new("pack", "1", EquipmentPlacement.Carried)], seed, 0);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal("pack", Assert.Single(result.Value!.Items).ModelId);
        Assert.Equal(30m, result.Value!.WeightKg);
        Assert.Equal("equipment_load_limit", AssistedCandidateEquipment.Prepare(state, sheet,
            [new("pack", "1", EquipmentPlacement.Carried, 2)], seed, 0).Error);
    }

    [Fact]
    public void AssistedPoolRejectsInvalidNominationsRatherThanTreatingThemAsAuthorized()
    {
        var state = State(Sword with { Verified = false }, Pack);
        var seed = new GenerationSeed(42, 1, "rules", "catalog", "template");
        var sheet = SheetRules.Create();
        Assert.Equal("generation_equipment_model_unavailable", AssistedCandidateEquipment.Prepare(state, sheet,
            [new("sword", "1", EquipmentPlacement.PrimaryHand)], seed, 0).Error);
        var duplicate = new ManualEquipmentChoice("pack", "1", EquipmentPlacement.Carried);
        Assert.Equal("generation_equipment_invalid_plan", AssistedCandidateEquipment.Prepare(state, sheet,
            [duplicate, duplicate], seed, 0).Error);
        Assert.Equal("generation_equipment_invalid_plan", AssistedCandidateEquipment.Prepare(state, sheet, [], seed, 0).Error);
    }
}
