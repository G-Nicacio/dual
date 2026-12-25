using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using static Dualidade.Tests.CandidateTalentEligibilityTests;

namespace Dualidade.Tests;

public sealed class CandidateEquipmentGenerationTests
{
    [Fact]
    public void CompleteLoadoutPinsRevisionAndPreservesArmorShieldAndIntegrity()
    {
        var sword = Model("sword", ItemKind.Weapon);
        var shield = Model("shield", ItemKind.Shield);
        var armor = Model("armor", ItemKind.Armor);
        var tool = Model("tool", ItemKind.Tool);
        var inventory = Authority(sword, shield, armor, tool);
        var before = JsonSerializer.Serialize(inventory.Campaign);
        var result = Build(new([Pool("primary", EquipmentPlacement.PrimaryHand, sword, integrity: 7),
            Pool("shield", EquipmentPlacement.ShieldHand, shield), Pool("armor", EquipmentPlacement.WornArmor, armor),
            Pool("tool", EquipmentPlacement.Carried, tool)], RequirePrimaryWeapon: true), inventory);
        var load = Assert.IsType<CandidateLoadout>(result.Selected);
        Assert.Equal(2, load.HandsUsed);
        Assert.Equal(8m, load.WeightKg);
        Assert.Equal(12m, load.TotalPrice);
        Assert.True(load.Comfortable);
        Assert.Equal(7m, load.Items.Single(i => i.Slot == "primary").Integrity);
        Assert.Equal(10m, load.Items.Single(i => i.Slot == "shield").Integrity);
        Assert.Equal(new DefinitionPin("armor", "v1"), load.Items.Single(i => i.Slot == "armor").Pin);
        Assert.Equal(before, JsonSerializer.Serialize(inventory.Campaign));
        Assert.Empty(inventory.Campaign.Assets!.Items ?? []);
    }

    [Fact]
    public void UnarmedEmptyLoadoutIsValidButNeverSatisfiesAPrimaryWeaponRequirement()
    {
        var context = Authority();
        Assert.Empty(Build(new([], Unarmed: true), context).Selected!.Items);
        var impossible = Build(new([], RequirePrimaryWeapon: true), context);
        Assert.Null(impossible.Selected);
        Assert.Contains("equipment_primary_required", Codes(impossible));
    }

    [Fact]
    public void TwoHandedPrimaryAndShieldCannotBeEquippedTogether()
    {
        var sword = Model("long", ItemKind.Weapon, hands: 2);
        var shield = Model("shield", ItemKind.Shield);
        var result = Build(new([Pool("primary", EquipmentPlacement.PrimaryHand, sword),
            Pool("shield", EquipmentPlacement.ShieldHand, shield)]), Authority(sword, shield));
        Assert.Null(result.Selected);
        Assert.Contains("equipment_hands_occupied", Codes(result));
    }

    [Fact]
    public void MissingAnatomyAndUnknownWeightAreEvidenceGapsWhileHeavyLoadIsIncompatible()
    {
        var heavy = Model("heavy", ItemKind.Tool) with { WeightKg = 101 };
        var unknown = Model("unknown", ItemKind.Tool) with { WeightKg = null };
        var sword = Model("sword", ItemKind.Weapon);
        var context = Authority(heavy, unknown, sword);
        var overload = Build(new([Pool("heavy", EquipmentPlacement.Carried, heavy)]), context);
        Assert.Contains("equipment_load_limit", Codes(overload));
        var incomplete = Build(new([Pool("unknown", EquipmentPlacement.Carried, unknown)]), context);
        Assert.Equal(CandidateCheck.MissingEvidence, incomplete.Status);
        Assert.Contains("equipment_load_unknown", Codes(incomplete));
        var anatomy = Build(new([Pool("primary", EquipmentPlacement.PrimaryHand, sword)]), context with { AvailableHands = null });
        Assert.Equal(CandidateCheck.MissingEvidence, anatomy.Status);
        Assert.Contains("equipment_hands_unknown", Codes(anatomy));
    }

    [Fact]
    public void UnknownPriceIsRetainedAndCannotSatisfyAnEconomicBudget()
    {
        var tool = Model("tool", ItemKind.Tool) with { Price = null };
        var recipe = new CandidateEquipmentRecipe([Pool("tool", EquipmentPlacement.Carried, tool)]);
        var context = Authority(tool);
        Assert.Null(Build(recipe, context).Selected!.TotalPrice);
        var limited = Build(recipe with { MaximumPrice = 40 }, context);
        Assert.Equal(CandidateCheck.MissingEvidence, limited.Status);
        Assert.Contains("equipment_price_unknown", Codes(limited));
    }

    [Fact]
    public void AmmunitionAndConsumablesAreBoundToCatalogPinsAndCanStack()
    {
        var bow = Model("bow", ItemKind.Weapon, "bows");
        var arrow = Model("arrow", ItemKind.Ammunition);
        var potion = Model("tonic", ItemKind.Consumable);
        var context = Authority(bow, arrow, potion);
        Assert.Contains("equipment_ammunition_binding_unknown",
            Codes(Build(new([Pool("primary", EquipmentPlacement.PrimaryHand, bow)]), context)));
        context = context with
        {
            Offers = context.Offers.Select(offer => offer.Item.Id == "bow"
            ? offer with { Ammunition = Pin(arrow) } : offer).ToArray()
        };
        Assert.Contains("equipment_ammunition_missing", Codes(Build(new([Pool("primary", EquipmentPlacement.PrimaryHand, bow)]), context)));
        var equipped = Build(new([Pool("primary", EquipmentPlacement.PrimaryHand, bow),
            Pool("arrows", EquipmentPlacement.Carried, arrow, quantity: 4), Pool("tonic", EquipmentPlacement.Carried, potion, quantity: 2)]), context);
        Assert.Equal(4, equipped.Selected!.Items.Single(item => item.Kind == ItemKind.Ammunition).Quantity);
        Assert.Equal(2, equipped.Selected.Items.Single(item => item.Kind == ItemKind.Consumable).Quantity);
    }

    [Fact]
    public void MasteryAndAttributesAreCheckedAgainstTheActualStartingBuild()
    {
        var weapon = Model("a-weapon", ItemKind.Weapon, "a");
        var context = Authority(weapon);
        var actualRank = Base().Masteries.Masteries.Single(mastery => mastery.Progress.GroupId == "a").Progress.Rank;
        var minimum = context with { Offers = [context.Offers[0] with { MinimumMastery = actualRank }] };
        var recipe = new CandidateEquipmentRecipe([Pool("primary", EquipmentPlacement.PrimaryHand, weapon)]);
        Assert.Equal(actualRank, Build(recipe, minimum).Selected!.Items[0].MasteryRank);
        Assert.Contains("equipment_mastery_unmet",
            Codes(Build(recipe, context with { Offers = [context.Offers[0] with { MinimumMastery = actualRank + 1 }] })));
        var bad = recipe with
        {
            Pools = [new("primary", EquipmentPlacement.PrimaryHand,
            [new("bad", Pin(weapon), AttackAttribute: AttributeKind.Intelligence)])]
        };
        Assert.Contains("equipment_attack_attribute_unavailable", Codes(Build(bad, context)));
    }

    [Fact]
    public void RequiredLockedExcludedAndOutdatedEquipmentNeverSilentlySwitch()
    {
        var tool = Model("tool", ItemKind.Tool);
        var pool = new EquipmentPool("bag", EquipmentPlacement.Carried,
            [new("removed", Pin(tool) with { Version = "v0" }), new("excluded", Pin(tool), Preference: EquipmentPreference.Excluded),
             new("normal", Pin(tool))], LockedChoice: "removed");
        var result = Build(new([pool]), Authority(tool));
        Assert.Null(result.Selected);
        Assert.Contains("equipment_revision_unavailable", Codes(result));
        Assert.Contains("equipment_excluded_or_locked", Codes(result));
        var required = pool with { LockedChoice = null, Choices = [new("required", Pin(tool), Preference: EquipmentPreference.Required), new("none", null)] };
        Assert.Single(Build(new([required]), Authority(tool)).Selected!.Items);
    }

    [Fact]
    public void ExclusiveOfferCannotBeDuplicatedAndRelicNeverEntersOrdinaryLoadout()
    {
        var unique = Model("unique", ItemKind.Tool);
        var context = Authority(unique);
        var both = new CandidateEquipmentRecipe([Pool("a", EquipmentPlacement.Carried, unique),
            Pool("b", EquipmentPlacement.Carried, unique)]);
        var duplicate = Build(both, context with { Offers = [context.Offers[0] with { ExclusiveStockKey = "unique offer" }] });
        Assert.Contains("equipment_exclusive_duplicate", Codes(duplicate));
        Assert.Null(duplicate.Selected);
        var relic = Build(new([Pool("a", EquipmentPlacement.Carried, unique)]),
            context with { Offers = [context.Offers[0] with { Relic = true }] });
        Assert.Contains("equipment_relic_not_generated", Codes(relic));
        Assert.Null(relic.Selected);
    }

    [Fact]
    public void ConfiguredRarityChangesMassNotItemDataAndSamplingReplays()
    {
        var common = Model("common", ItemKind.Tool);
        var rare = Model("rare", ItemKind.Tool) with { Rarity = 4 };
        var pool = new EquipmentPool("bag", EquipmentPlacement.Carried, [new("common", Pin(common)), new("rare", Pin(rare))]);
        var recipe = new CandidateEquipmentRecipe([pool], new Dictionary<int, double> { [4] = 3 });
        var authority = Authority(common, rare);
        var first = Build(recipe, authority);
        var second = Build(recipe with { Pools = [pool with { Choices = pool.Choices.Reverse().ToArray() }] }, authority);
        var chance = first.Domain.Combinations.Single(row => row.Choices["bag"] == "rare").Effective!;
        Assert.Equal(3, (int)chance.Numerator);
        Assert.Equal(4, (int)chance.Denominator);
        Assert.Equal(first.Selected!.Items, second.Selected!.Items);
        Assert.Equal(10m, first.Selected.Items[0].MaximumIntegrity);
    }

    [Fact]
    public void PreservesExplicitOffensiveAttributeAndDistinguishesAbsentChoice()
    {
        var sword = Model("choice-weapon", ItemKind.Weapon);
        sword = sword with { Weapon = sword.Weapon! with { AllowedAttributes = [AttributeKind.Strength, AttributeKind.Precision] } };
        var context = Authority(sword);
        var pool = new EquipmentPool("primary", EquipmentPlacement.PrimaryHand,
            [new("picked", Pin(sword), AttackAttribute: AttributeKind.Precision, LockAttackAttribute: true)]);
        var selected = Assert.Single(Build(new([pool]), context).Selected!.Items);
        var profile = Assert.IsType<CandidateAttackAttribute>(selected.OffensiveAttribute);
        Assert.Equal(AttributeKind.Precision, profile.Chosen);
        Assert.Equal(new[] { AttributeKind.Strength, AttributeKind.Precision }, profile.Allowed);
        Assert.True(profile.Locked);
        Assert.Equal("fixture", profile.RecipeId);
        Assert.Equal("picked", profile.ChoiceId);

        var absent = Build(new([Pool("primary", EquipmentPlacement.PrimaryHand, sword)]), context);
        Assert.Null(Assert.Single(absent.Selected!.Items).OffensiveAttribute!.Chosen);
        var invalid = pool with { Choices = [pool.Choices[0] with { AttackAttribute = AttributeKind.Intelligence }] };
        Assert.Contains("equipment_attack_attribute_unavailable", Codes(Build(new([invalid]), context)));
    }

    internal static CandidateFoundation Base(CandidateMasteries? masteries = null)
    {
        masteries ??= Masteries();
        var plan = CandidateTalentGeneration.Build(masteries, new(), Context(Campaign(Node("complete", 4))));
        Assert.Equal(FiniteSearchStatus.ValidDomain, plan.Status);
        return Assert.IsType<CandidateFoundation>(CandidateFoundation.Bind(masteries, plan.Build!).Value);
    }

    internal static ItemModel Model(string id, ItemKind kind, string family = "short-blades", int hands = 1) =>
        new(id, "v1", id, kind, "synthetic item", true, WeightKg: 2, Price: 3, MaximumIntegrity: 10,
            Weapon: kind == ItemKind.Weapon ? new(family, [new(1, 6)], [AttributeKind.Strength], 1, hands) : null,
            Defense: kind is ItemKind.Shield or ItemKind.Armor ? new("synthetic", 1, 1, 0, 0) : null);

    internal static DefinitionPin Pin(ItemModel model) => new(model.Id, model.Version);

    internal static VerifiedEquipmentContext Authority(params ItemModel[] models)
    {
        var campaign = Campaign() with { Assets = new(Catalog: new(Items: models)) };
        var inventory = CatalogGateRules.Inspect(campaign);
        Assert.True(inventory.IsSuccess, inventory.Error);
        var scope = VerifiedTalentContext.Scope(campaign, "npc", "fixture");
        var evidence = inventory.Value!.Where(item => item.Entry.Key.Kind == CatalogDefinitionKind.Item)
            .SelectMany(item => Enum.GetValues<CatalogGate>().Select(gate => new CatalogGateEvidence(item.Entry.Key,
                gate, CatalogGateState.Confirmed, "fixture", gate == CatalogGate.EligibilityAndKnowledge ? scope : null))).ToArray();
        return new(campaign, "npc", "fixture", evidence, models.Select(model => new VerifiedEquipmentOffer(Pin(model), "fixture")).ToArray(), 2);
    }

    private static EquipmentPool Pool(string id, EquipmentPlacement placement, ItemModel model, int quantity = 1, decimal? integrity = null) =>
        new(id, placement, [new("item", Pin(model), Quantity: quantity, Integrity: integrity)]);

    internal static CandidateEquipmentResult Build(CandidateEquipmentRecipe recipe, VerifiedEquipmentContext context,
        CandidateFoundation? foundation = null)
    {
        var result = CandidateEquipmentGeneration.Build(foundation ?? Base(), recipe, context,
            CandidateAttributeGenerationTests.Seed(), "fixture", 0);
        Assert.True(result.IsSuccess, result.Error);
        return Assert.IsType<CandidateEquipmentResult>(result.Value);
    }

    private static IEnumerable<string> Codes(CandidateEquipmentResult result) =>
        result.Diagnostics.Values.SelectMany(issues => issues).Select(issue => issue.Code);
}
