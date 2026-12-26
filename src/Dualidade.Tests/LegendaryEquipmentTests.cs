using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

// D09-094: 0,2% por NPC, não por posição, e só entre as peças que o mestre indicou.
public sealed class LegendaryEquipmentTests
{
    private static readonly GenerationSeed Draw = new(42, 1, "rules", "catalog", "template");
    private static ItemModel Weapon(string id, int rarity, decimal? price = 10, decimal weight = 3) => new ItemModel(id, "1", id, ItemKind.Weapon, "Fixture", true,
        WeightKg: weight, Price: price, MaximumIntegrity: 100, Weapon: new("swords", [new(1, 6)], [AttributeKind.Strength], 1, 1)) with
    { Rarity = rarity };
    private static ItemModel Armor(string id, int rarity) => new ItemModel(id, "1", id, ItemKind.Armor, "Fixture", true,
        WeightKg: 4, Price: 8, MaximumIntegrity: 60, Defense: new("armor", 0, 2, 0, 0)) with
    { Rarity = rarity };
    private static CampaignState State(params ItemModel[] items) => new(Guid.NewGuid(), "Fixture", 0, [], [], [], [], [], [], [], [], [], Assets: new(Catalog: new(Items: items)));
    private static ManualEquipmentChoice At(string id, EquipmentPlacement placement = EquipmentPlacement.PrimaryHand) => new(id, "1", placement);
    private static ManualEquipmentPlan Plan(CampaignState state, ManualEquipmentChoice[] choices, LegendaryEquipmentRecipe? legendary, ulong slot = 0, EquipmentRarityWeight[]? weights = null)
    {
        var plan = AssistedCandidateEquipment.Prepare(state, SheetRules.Create(), choices, Draw, slot, weights, legendary);
        Assert.True(plan.IsSuccess, plan.Error);
        return plan.Value!;
    }
    private static int Pieces(CampaignState state, ManualEquipmentPlan plan) =>
        plan.Items.Count(item => item.Placement != EquipmentPlacement.Carried && state.Assets!.Catalog!.Items!.Single(model => model.Id == item.ModelId).Rarity == 4);

    [Fact]
    public void WithoutTheEventTheNominatedLegendaryNeverComesOutAndTheRestIsTheSameDraw()
    {
        var state = State(Weapon("common", 0), Weapon("legend", 4));
        for (ulong slot = 0; slot < 400; slot++)
        {
            var plan = Plan(state, [At("common"), At("legend")], new(.0001m), slot);
            Assert.Null(plan.Legendary);
            Assert.Equal(0, Pieces(state, plan));
            Assert.Equal(JsonSerializer.Serialize(Plan(state, [At("common")], null, slot)), JsonSerializer.Serialize(plan));
        }
        Assert.DoesNotContain("Legendary", JsonSerializer.Serialize(Plan(state, [At("common"), At("legend")], null)));
        // Sem a chance por NPC, o sorteio antigo continua aceitando a peça.
        Assert.Contains(Enumerable.Range(0, 400), slot => Pieces(state, Plan(state, [At("common"), At("legend")], null, (ulong)slot)) == 1);
    }

    [Fact]
    public void TheChanceIsPerCandidateAndMorePositionsDoNotRaiseIt()
    {
        var state = State(Weapon("one", 4), Weapon("two", 4), Armor("plate", 4), Weapon("common", 0));
        ManualEquipmentChoice[] few = [At("one")];
        ManualEquipmentChoice[] many = [At("common"), At("one"), At("two"), At("one", EquipmentPlacement.SecondaryHand), At("two", EquipmentPlacement.SecondaryHand), At("plate", EquipmentPlacement.WornArmor)];
        const int Slots = 3000;
        int[] Drawn(ManualEquipmentChoice[] choices) => [.. Enumerable.Range(0, Slots).Where(slot => Plan(state, choices, new(10), (ulong)slot) is { Legendary: not null } plan
            && Pieces(state, plan) == 1 && plan.Legendary.Problem is null && plan.Items.Any(item => item.ModelId == plan.Legendary.ModelId))];
        var drawn = Drawn(few);
        // Os mesmos NPCs, com uma ou com cinco alternativas lendárias em três posições.
        Assert.Equal(drawn, Drawn(many));
        Assert.InRange(drawn.Length, Slots * .1 - 5 * Math.Sqrt(Slots * .09), Slots * .1 + 5 * Math.Sqrt(Slots * .09));
        // Sempre uma só, mesmo com várias que caberiam juntas.
        Assert.All(Enumerable.Range(0, 200), slot => Assert.Equal(1, Pieces(state, Plan(state, many, new(100), (ulong)slot))));
        Assert.True(Enumerable.Range(0, 200).Select(slot => Plan(state, many, new(100), (ulong)slot).Legendary!.ModelId).Distinct().Count() == 3);
    }

    [Fact]
    public void WhatCannotBeAcquiredIsReportedAndTheCandidateStaysOrdinary()
    {
        void Ordinary(LegendaryEquipmentProblem problem, CampaignState state, LegendaryEquipmentRecipe asked, EquipmentRarityWeight[]? weights = null, params string[] ids)
        {
            var plan = Plan(state, [.. ids.Select(id => At(id))], asked, 0, weights);
            Assert.Equal(new(null, null, problem), plan.Legendary);
            Assert.Equal(0, Pieces(state, plan));
        }
        Ordinary(LegendaryEquipmentProblem.NotNominated, State(Weapon("common", 0)), new(100), null, "common");
        Ordinary(LegendaryEquipmentProblem.Unavailable, State(Weapon("common", 0), Weapon("anvil", 4, 10, 51)), new(100), null, "common", "anvil");
        Ordinary(LegendaryEquipmentProblem.Unavailable, State(Weapon("common", 0), Weapon("legend", 4)), new(100), [new(0, 1), new(4, 0)], "common", "legend");
        Ordinary(LegendaryEquipmentProblem.Price, State(Weapon("common", 0), Weapon("legend", 4, 500)), new(100, 499), null, "common", "legend");
        Ordinary(LegendaryEquipmentProblem.Price, State(Weapon("common", 0), Weapon("legend", 4, null)), new(100, 499), null, "common", "legend");
        Assert.Equal("legend", Plan(State(Weapon("common", 0), Weapon("legend", 4, 500)), [At("common"), At("legend")], new(100, 500)).Legendary!.ModelId);
        // Sem teto digitado, preço desconhecido não impede.
        Assert.Equal("legend", Plan(State(Weapon("legend", 4, null)), [At("legend")], new(100)).Legendary!.ModelId);
        // Lendária só na mochila é escolha obrigatória do mestre, não alternativa sorteada.
        var carried = State(Weapon("legend", 4), Weapon("common", 0));
        var bag = Plan(carried, [At("legend", EquipmentPlacement.Carried), At("common")], new(100));
        Assert.Equal(LegendaryEquipmentProblem.NotNominated, bag.Legendary!.Problem);
        Assert.Contains(bag.Items, item => item.ModelId == "legend");
    }

    // O teto é só do conjunto com a lendária. Sem o evento, ou quando ele não cabe, o sorteio comum segue sem teto.
    [Fact]
    public void ThePriceLimitNeverReachesTheOrdinaryDraw()
    {
        var state = State(Weapon("common", 0, 900), Weapon("legend", 4, 500));
        decimal Price(ManualEquipmentPlan plan) => plan.Items.Sum(item => state.Assets!.Catalog!.Items!.Single(model => model.Id == item.ModelId).Price!.Value);
        foreach (var (percent, limit, problem) in new (decimal, decimal, LegendaryEquipmentProblem?)[] { (.0001m, 600, null), (100, 400, LegendaryEquipmentProblem.Price) })
        {
            var plans = Enumerable.Range(0, 60).Select(slot => Plan(state, [At("common"), At("legend")], new(percent, limit), (ulong)slot)).ToArray();
            Assert.All(plans, plan => Assert.Equal(problem, plan.Legendary?.Problem));
            Assert.Contains(plans, plan => Price(plan) == 900);
            Assert.Equal(Enumerable.Range(0, 60).Select(slot => Price(Plan(state, [At("common")], null, (ulong)slot))), plans.Select(Price));
        }
        // Com o evento, o conjunto que traz a lendária respeita o teto: a comum mais cara nunca a acompanha.
        Assert.All(Enumerable.Range(0, 60), slot =>
        {
            var plan = Plan(state, [At("legend"), At("common", EquipmentPlacement.SecondaryHand)], new(100, 600), (ulong)slot);
            Assert.Equal("legend", plan.Legendary!.ModelId);
            Assert.Equal(500, Price(plan));
        });
    }

    [Fact]
    public void ChancesFollowTheEventAndInvalidRequestsAreRefused()
    {
        var state = State(Weapon("common", 0), Weapon("legend", 4));
        ManualEquipmentChoice[] choices = [At("common"), At("legend")];
        EquipmentRarityWeight[] weights = [new(0, 1), new(4, 1)];
        double Of(ManualEquipmentPlan plan, string? id) => plan.Chances!.Single(chance => chance.ModelId == id).Chance;
        var rare = Plan(state, choices, new(100), 0, weights);
        Assert.Equal((1d, 0d, 0d), (Of(rare, "legend"), Of(rare, "common"), Of(rare, null)));
        var usual = Plan(state, choices, new(.0001m), 0, weights);
        Assert.Equal((0d, .5, .5), (Of(usual, "legend"), Of(usual, "common"), Of(usual, null)));
        Assert.Equal(1, AssistedCandidateEquipment.Chances(state, SheetRules.Create(), choices, Draw, 0, null, new(100)).Value!.Single(chance => chance.ModelId == "legend").Chance);
        foreach (var wrong in new LegendaryEquipmentRecipe[] { new(0), new(-1), new(100.1m), new(1, -1) })
            Assert.Equal("generation_legendary_invalid", AssistedCandidateEquipment.Prepare(state, SheetRules.Create(), choices, Draw, 0, null, wrong).Error);
        foreach (var json in new[] { "{}", """{"MaximumPrice":3}""", """{"Percent":1,"Slots":3}""" })
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<LegendaryEquipmentRecipe>(json));
    }
}
