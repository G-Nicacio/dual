using System.Text.Json;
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

    // O catálogo aceita máxima enorme. Valor digitado que não cabe na tela é recusado com o erro próprio, nunca com exceção, e a máxima não ganha limite.
    [Fact]
    public void HugeCatalogMaximumStillRefusesOnlyTheTypedValue()
    {
        var state = State(Sword with { MaximumIntegrity = decimal.MaxValue });
        var sheet = SheetRules.Create();
        var seed = new GenerationSeed(42, 1, "rules", "catalog", "template");
        foreach (var wrong in new[] { decimal.MaxValue, decimal.MaxValue - 1, 79228162514264300000000000001m, 1234567890123456m, .1234567890123456m })
        {
            ManualEquipmentChoice[] choices = [Hand("sword") with { Integrity = wrong }];
            Assert.Equal(ManualCandidateEquipment.InvalidIntegrity, ManualCandidateEquipment.Check(state, choices).Error);
            Assert.Equal(ManualCandidateEquipment.InvalidIntegrity, ManualCandidateEquipment.Prepare(state, sheet, choices).Error);
            Assert.Equal(ManualCandidateEquipment.InvalidIntegrity, AssistedCandidateEquipment.Prepare(state, sheet, choices, seed, 0).Error);
        }
        decimal Made(decimal? integrity) => Assert.Single(ManualCandidateEquipment.Prepare(state, sheet, [Hand("sword") with { Integrity = integrity }]).Value!.Items).Integrity;
        Assert.Equal(decimal.MaxValue, Made(null));
        foreach (var good in new[] { 123456789012345m, 1.50000000000000000000m, 79228162514264000000000000000m, .0000000000000000000000000001m })
            Assert.Equal(good, Made(good));
    }

    [Fact]
    public void TypedIntegrityIsKeptWithinTheModelAndNeverCorrected()
    {
        var state = State(Sword, Pack);
        var sheet = SheetRules.Create();
        ManualEquipmentRow Row(decimal? integrity) => Assert.Single(ManualCandidateEquipment.Prepare(state, sheet, [Hand("sword") with { Integrity = integrity }]).Value!.Items);
        Assert.Equal((100m, null), (Row(null).Integrity, Row(null).MaximumIntegrity));
        Assert.Equal(Row(null), Row(100));
        Assert.Equal((.5m, 100m), (Row(.5m).Integrity, Row(.5m).MaximumIntegrity));
        Assert.Equal((.00001m, 100m), (Row(.00001m).Integrity, Row(.00001m).MaximumIntegrity));
        Assert.Equal(12.3456789012345m, Row(12.3456789012345m).Integrity);
        foreach (var wrong in new[] { 0, -1, 100.01m, decimal.MaxValue, 12.34567890123456m, 99.99999999999999999m })
            Assert.Equal(ManualCandidateEquipment.InvalidIntegrity, ManualCandidateEquipment.Prepare(state, sheet, [Hand("sword") with { Integrity = wrong }]).Error);
        // No sorteio, peça gasta não perde peso: integridade não é critério de escolha. E a errada recusa mesmo sem ser sorteada.
        var seed = new GenerationSeed(42, 1, "rules", "catalog", "template");
        for (ulong slot = 0; slot < 16; slot++)
        {
            var whole = AssistedCandidateEquipment.Prepare(state, sheet, [Hand("sword")], seed, slot).Value!;
            var worn = AssistedCandidateEquipment.Prepare(state, sheet, [Hand("sword") with { Integrity = 7 }], seed, slot).Value!;
            Assert.Equal(whole.Items.Select(item => item.ModelId), worn.Items.Select(item => item.ModelId));
            Assert.All(worn.Items, item => Assert.Equal(7, item.Integrity));
            Assert.Equal(ManualCandidateEquipment.InvalidIntegrity, AssistedCandidateEquipment.Prepare(state, sheet, [Hand("sword") with { Integrity = 101 }], seed, slot).Error);
        }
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

    private static ItemModel Rare(string id, int rarity, decimal weight = 3) => Sword with { Id = id, Rarity = rarity, WeightKg = weight };
    private static readonly GenerationSeed Draw = new(42, 1, "rules", "catalog", "template");
    private static ManualEquipmentChoice Hand(string id) => new(id, "1", EquipmentPlacement.PrimaryHand);

    [Fact]
    public void TypedRarityWeightsReplaceTheDefaultReductionAndTheReportedChancesMatchTheDraw()
    {
        var state = State(Rare("common", 0), Rare("legendary", 4), Pack);
        var sheet = SheetRules.Create();
        ManualEquipmentChoice[] choices = [Hand("common"), Hand("legendary"), new("pack", "1", EquipmentPlacement.Carried)];
        EquipmentRarityWeight[] weights = [new(4, 2), new(0, 1)];
        double Of(ManualEquipmentPlan plan, string? id) => plan.Chances!.Single(chance => chance.ModelId == id).Chance;
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        const int Slots = 4000;
        for (ulong slot = 0; slot < Slots; slot++)
        {
            var plan = AssistedCandidateEquipment.Prepare(state, sheet, choices, Draw, slot, weights).Value!;
            // Mão vazia vale 1, comum 1 e lendária 2: as chances são as dos pesos, iguais para todos, e a mochila obrigatória não entra na conta.
            Assert.Equal(3, plan.Chances!.Length);
            Assert.Equal(.25, Of(plan, null), 12);
            Assert.Equal(.25, Of(plan, "common"), 12);
            Assert.Equal(.5, Of(plan, "legendary"), 12);
            var id = plan.Items.SingleOrDefault(item => item.Placement == EquipmentPlacement.PrimaryHand)?.ModelId ?? "";
            counts[id] = counts.GetValueOrDefault(id) + 1;
        }
        // Cinco desvios-padrão da binomial: sorteio, não cota.
        Assert.InRange(counts["legendary"], Slots * .5 - 5 * Math.Sqrt(Slots * .25), Slots * .5 + 5 * Math.Sqrt(Slots * .25));
        Assert.InRange(counts["common"], Slots * .25 - 5 * Math.Sqrt(Slots * .1875), Slots * .25 + 5 * Math.Sqrt(Slots * .1875));
        Assert.Null(AssistedCandidateEquipment.Prepare(state, sheet, choices, Draw, 0).Value!.Chances);
    }

    // D09-095: peça ocasional só na mochila, sorteada por NPC, e nunca à custa da carga confortável ou do que já estava decidido.
    [Fact]
    public void OccasionalPiecesComeByChanceAndNeverHurtTheLoad()
    {
        var state = State(Sword, Pack, Pack with { Id = "rope", WeightKg = 2 }, Pack with { Id = "anvil", WeightKg = 45 });
        var sheet = SheetRules.Create();
        var comfortable = ManualCandidateEquipment.Prepare(state, sheet, []).Value!.ComfortableKg;
        ManualEquipmentChoice Maybe(string id, decimal percent) => new(id, "1", EquipmentPlacement.Carried, Percent: percent);
        var plan = ManualCandidateEquipment.Prepare(state, sheet, [Hand("sword")]).Value!;
        ManualEquipmentPlan Add(ulong slot, params ManualEquipmentChoice[] extra) => ManualCandidateEquipment.AddOccasional(state, sheet, plan, extra, Draw, slot).Value!;

        const int Slots = 4000;
        var came = Enumerable.Range(0, Slots).Count(slot => Add((ulong)slot, Maybe("rope", 20)).Items.Any(item => item.ModelId == "rope"));
        Assert.InRange(came, Slots * .2 - 5 * Math.Sqrt(Slots * .16), Slots * .2 + 5 * Math.Sqrt(Slots * .16));
        var both = Add(3, Maybe("rope", 100), Maybe("pack", 100));
        Assert.Equal(["pack", "rope", "sword"], both.Items.Select(item => item.ModelId));
        Assert.Equal((plan.WeightKg + 3, plan.HandsUsed), (both.WeightKg, both.HandsUsed));
        Assert.Equal([new("pack", "1", 100, true), new("rope", "1", 100, true)], both.Occasional!);
        // Pesada demais: diz que saiu e fica de fora, sem impedir a seguinte.
        var heavy = State(Sword, Pack, Pack with { Id = "anvil", WeightKg = comfortable });
        var refused = ManualCandidateEquipment.AddOccasional(heavy, sheet, plan, [Maybe("pack", 100), Maybe("anvil", 100)], Draw, 0).Value!;
        Assert.Equal([new("anvil", "1", 100, false), new("pack", "1", 100, true)], refused.Occasional!);
        Assert.Equal(["pack", "sword"], refused.Items.Select(item => item.ModelId));
        // Quem não saiu fica exatamente com o conjunto de antes.
        Assert.Equal(JsonSerializer.Serialize(plan), JsonSerializer.Serialize(Enumerable.Range(0, 50).Select(slot => Add((ulong)slot, Maybe("rope", 1))).First(item => item.Occasional is null)));
        foreach (var bad in new[] { Maybe("rope", 0), Maybe("rope", 101), Hand("sword") with { Percent = 5 } })
            Assert.Equal(ManualCandidateEquipment.InvalidPercent, ManualCandidateEquipment.Prepare(state, sheet, [bad]).Error);
    }

    // D09-084 e 085: a escolha inteligente pesa as armas pelo dano nas mãos de quem usa, sem encher mão vazia nem passar por cima de peso zero.
    [Fact]
    public void TheSmartChoiceMovesWeightBetweenWeaponsAndLeavesTheEmptyHandAlone()
    {
        static ItemModel Blade(string id, int sides, AttributeKind attribute, int rarity = 0) => Rare(id, rarity) with { Weapon = Rare(id, rarity).Weapon! with { Dice = [new(1, sides)], AllowedAttributes = [attribute] } };
        var state = State(Blade("knife", 4, AttributeKind.Strength), Blade("maul", 12, AttributeKind.Strength), Blade("odd", 8, AttributeKind.Strength) with
        {
            Weapon = Blade("odd", 8, AttributeKind.Strength).Weapon! with { Dice = [new(1, 8)], AllowedAttributes = [AttributeKind.Precision] }
        }, Blade("legend", 12, AttributeKind.Strength, 4));
        var sheet = SheetRules.Create();
        sheet = sheet with { Attributes = [.. sheet.Attributes.Select(item => item with { InvestedPoints = item.Kind == AttributeKind.Strength ? 60 : 0 })] };
        ManualEquipmentChoice[] pair = [Hand("knife"), Hand("maul")];
        EquipmentAdvice[] Advice(OptimizationRecipe recipe, params ManualEquipmentChoice[] choices) => AssistedCandidateEquipment.Advise(state, sheet, choices, recipe);
        double Of(ManualEquipmentPlan plan, string? id) => plan.Chances!.Single(chance => chance.ModelId == id).Chance;

        Assert.Equal([new(EquipmentPlacement.PrimaryHand, "maul", "1", 10)], Advice(new(1, 0, false, new()), pair));
        Assert.Equal([new(EquipmentPlacement.PrimaryHand, "maul", "1", 3)], Advice(new(.25m, 0, false, new()), pair));
        // Desligada, sem foco em ataque, ou sem duas armas para comparar: nada muda.
        Assert.Empty(Advice(new(0, 0, false, new()), pair));
        Assert.Empty(Advice(new(1, 0, false, new(0, 1, 1, 1, 1)), pair));
        Assert.Empty(Advice(new(1, 0, false, new()), pair[0]));
        // Âncora de atributo do mestre vale: só a arma que aceita Precisão serve.
        Assert.Equal([new(EquipmentPlacement.PrimaryHand, "odd", "1", 10)], Advice(new(1, 0, false, new(), AttributeKind.Precision), Hand("knife"), Hand("odd")));

        var advice = Advice(new(1, 0, false, new()), pair);
        var plain = AssistedCandidateEquipment.Prepare(state, sheet, pair, Draw, 0).Value!;
        Assert.Null(plain.Advice);
        Assert.Equal(JsonSerializer.Serialize(plain), JsonSerializer.Serialize(AssistedCandidateEquipment.Prepare(state, sheet, pair, Draw, 0, advice: []).Value));
        var smart = AssistedCandidateEquipment.Prepare(state, sheet, pair, Draw, 0, advice: advice).Value!;
        Assert.Equal(advice, smart.Advice);
        Assert.Equal(1 / 3d, Of(smart, null), 12);
        Assert.Equal(2 / 33d, Of(smart, "knife"), 12);
        Assert.Equal(20 / 33d, Of(smart, "maul"), 12);
        // Rara melhor não fica menos rara: a comparação é só entre iguais. E peso zero do mestre continua impossível.
        ManualEquipmentChoice[] rare = [.. pair, Hand("legend")];
        Assert.Equal(advice, Advice(new(1, 0, false, new()), rare));
        var before = AssistedCandidateEquipment.Chances(state, sheet, rare, Draw, 0).Value!.Single(chance => chance.ModelId == "legend").Chance;
        Assert.Equal(before, Of(AssistedCandidateEquipment.Prepare(state, sheet, rare, Draw, 0, advice: advice).Value!, "legend"), 12);
        var typed = AssistedCandidateEquipment.Prepare(state, sheet, rare, Draw, 0, [new(0, 0), new(4, 1)], advice: advice).Value!;
        Assert.Equal((.5, 0d, 0d, .5), (Of(typed, null), Of(typed, "knife"), Of(typed, "maul"), Of(typed, "legend")));
    }

    // D09-084 e 085: nem a mais cara nem a de maior número. A mesma dupla de armaduras tem vencedora diferente conforme o corpo de quem veste.
    [Fact]
    public void ArmorAndShieldAreWeighedByWhatTheySaveInThisBodyAndOnlyWithTypedNumbers()
    {
        static ItemModel Plate(string id, decimal mitigation = 0, int rarity = 0) => Sword with { Id = id, Kind = ItemKind.Armor, Weapon = null, Rarity = rarity, Defense = new("armor", 0, 0, 0, mitigation) };
        var state = State(Plate("light"), Plate("heavy"), Plate("thick", .5m), Plate("rare", rarity: 3), Shield, Shield with { Id = "wall" });
        SheetState Body(int speed) { var sheet = SheetRules.Create(); return sheet with { Attributes = [.. sheet.Attributes.Select(item => item with { InvestedPoints = item.Kind == AttributeKind.Speed ? speed : item.Kind == AttributeKind.Strength ? 60 : 0 })] }; }
        ManualEquipmentChoice Worn(string id, ArmorKind? kind) => new(id, "1", EquipmentPlacement.WornArmor, Profile: kind is { } known ? new(known, 0, 0) : null);
        ManualEquipmentChoice[] pair = [Worn("light", ArmorKind.Light), Worn("heavy", ArmorKind.Heavy)];
        var recipe = new OptimizationRecipe(1, 0, false, new());
        EquipmentAdvice[] Advice(SheetState sheet, OptimizationRecipe asked, params ManualEquipmentChoice[] choices) => AssistedCandidateEquipment.Advise(state, sheet, choices, asked);
        Assert.Equal([new(EquipmentPlacement.WornArmor, "heavy", "1", 10)], Advice(Body(0), recipe, pair));
        Assert.Equal([new(EquipmentPlacement.WornArmor, "light", "1", 10)], Advice(Body(10_000), recipe, pair));
        // A fração de dano da armadura conta como no combate.
        Assert.Equal([new(EquipmentPlacement.WornArmor, "thick", "1", 10)], Advice(Body(0), recipe, Worn("light", ArmorKind.Light), Worn("thick", ArmorKind.Light)));
        // Sem os números de uma delas, sem foco em resistência ou com qualidade zero, nada muda. Raridade diferente não se compara.
        Assert.Empty(Advice(Body(0), recipe, pair[0], Worn("heavy", null)));
        Assert.Empty(Advice(Body(0), recipe with { Focus = new(1, 0, 1, 1, 1) }, pair));
        Assert.Empty(Advice(Body(0), recipe with { Quality = 0 }, pair));
        Assert.Empty(Advice(Body(0), recipe, pair[0], Worn("rare", ArmorKind.Heavy)));
        ManualEquipmentChoice Held(string id, int block) => new(id, "1", EquipmentPlacement.ShieldHand, Profile: new(ArmorKind.None, 0, block));
        Assert.Equal([new(EquipmentPlacement.ShieldHand, "wall", "1", 10)], Advice(Body(0), recipe, Held("shield", 1), Held("wall", 40)));
        // O número não muda a peça nem o sorteio sem a escolha inteligente.
        Assert.Equal(JsonSerializer.Serialize(AssistedCandidateEquipment.Prepare(state, Body(0), [.. pair.Select(item => item with { Profile = null })], Draw, 0).Value), JsonSerializer.Serialize(AssistedCandidateEquipment.Prepare(state, Body(0), pair, Draw, 0).Value));
        foreach (var bad in new[] { Worn("light", ArmorKind.None), Held("shield", -1), Held("shield", 1) with { Profile = new(ArmorKind.Light, 0, 0) }, Hand("light") with { Placement = EquipmentPlacement.Carried, Profile = new(ArmorKind.Light, 0, 0) } })
            Assert.Equal(ManualCandidateEquipment.InvalidProfile, ManualCandidateEquipment.Check(state, [bad]).Error);
    }

    // D09-091: duas cópias do mesmo modelo na mochila são dois objetos, cada um com o seu desgaste.
    [Fact]
    public void CopiesInTheBackpackAreIndependentPieces()
    {
        var state = State(Sword, Shield, Pack);
        ManualEquipmentChoice Spare(decimal? integrity = null, decimal? percent = null) => new("sword", "1", EquipmentPlacement.Carried, 1, integrity, percent);
        foreach (var assisted in new[] { false, true })
        {
            ManualEquipmentChoice[] choices = [Hand("sword"), Spare(), Spare(7), Spare(7)];
            var plan = (assisted ? AssistedCandidateEquipment.Prepare(state, SheetRules.Create(), choices, Draw, 0) : ManualCandidateEquipment.Prepare(state, SheetRules.Create(), choices)).Value!;
            var spares = plan.Items.Where(item => item.Placement == EquipmentPlacement.Carried).ToArray();
            Assert.Equal([100m, 7m, 7m], spares.Select(item => item.Integrity));
            var made = spares.Select((item, index) => ManualCandidateEquipment.Instance(item, Guid.NewGuid(), $"copy-{index}", "Fixture")).ToArray();
            Assert.Equal(3, made.Select(item => item.Id).Distinct().Count());
            Assert.Equal([100m, 7m, 7m], made.Select(item => item.Integrity));
        }
        // Na mão continua uma só, e a ocasional é única por modelo.
        Assert.Equal("generation_equipment_invalid_plan", ManualCandidateEquipment.Check(state, [Hand("sword"), Hand("sword") with { Integrity = 7 }]).Error);
        Assert.Equal("generation_equipment_invalid_plan", ManualCandidateEquipment.Check(state, [Spare(), Spare(7, 50)]).Error);
    }

    // Várias posições, arma de duas mãos, peso que não cabe e raridades: a escolha inteligente muda qual peça sai, nunca a chance de cada raridade nem da posição vazia.
    [Fact]
    public void TheSmartChoiceKeepsTheOddsOfEachRarityAndEmptyPositionAfterTheFilters()
    {
        static ItemModel Arm(string id, int sides, int rarity = 0, int hands = 1, decimal kg = 1) => Rare(id, rarity, kg) with
        { Weapon = Rare(id, rarity).Weapon! with { Dice = [new(1, sides)], AllowedAttributes = [AttributeKind.Strength], Hands = hands } };
        var state = State(Arm("knife", 4), Arm("maul", 12, hands: 2), Arm("heavy", 10, kg: 30), Arm("club", 6), Arm("rare-a", 4, 2), Arm("rare-b", 12, 2, kg: 25), Arm("legend", 8, 4), Arm("legend-b", 12, 4), Shield);
        var sheet = SheetRules.Create(); sheet = sheet with { Attributes = [.. sheet.Attributes.Select(item => item with { InvestedPoints = item.Kind == AttributeKind.Strength ? 60 : 0 })] };
        ManualEquipmentChoice At(string id, EquipmentPlacement placement) => new(id, "1", placement);
        ManualEquipmentChoice[] choices = [.. new[] { "knife", "maul", "heavy", "rare-a", "rare-b", "legend", "legend-b" }.Select(id => At(id, EquipmentPlacement.PrimaryHand)),
            .. new[] { "knife", "club", "heavy", "rare-a" }.Select(id => At(id, EquipmentPlacement.SecondaryHand)), At("shield", EquipmentPlacement.ShieldHand)];
        var advice = AssistedCandidateEquipment.Advise(state, sheet, choices, new(1, 0, false, new()));
        // Cada posição compara só as próprias armas: a de duas mãos vale 10 na principal e não aparece na outra, onde o topo é outro.
        int? Factor(string id, EquipmentPlacement placement) => advice.SingleOrDefault(item => item.ModelId == id && item.Placement == placement)?.Factor;
        Assert.Equal((10, null, 10, 4), (Factor("maul", EquipmentPlacement.PrimaryHand), Factor("maul", EquipmentPlacement.SecondaryHand), Factor("heavy", EquipmentPlacement.SecondaryHand), Factor("club", EquipmentPlacement.SecondaryHand)));
        Assert.Null(Factor("rare-a", EquipmentPlacement.SecondaryHand));
        var rarity = state.Assets!.Catalog!.Items!.ToDictionary(item => item.Id, item => item.Rarity);
        EquipmentRarityWeight[] typed = [new(0, 7), new(2, 3), new(4, 1)];
        foreach (var weights in new[] { null, typed })
            foreach (var legendary in new LegendaryEquipmentRecipe?[] { null, new(100) })
            {
                Dictionary<(EquipmentPlacement, int), double> Odds(EquipmentAdvice[]? pushed) => AssistedCandidateEquipment.Chances(state, sheet, choices, Draw, 0, weights, legendary, pushed).Value!
                    .GroupBy(item => (item.Placement, item.ModelId is null ? -1 : rarity[item.ModelId])).ToDictionary(group => group.Key, group => group.Sum(item => item.Chance));
                var (plain, smart) = (Odds(null), Odds(advice));
                Assert.Equal(plain.Keys, smart.Keys);
                Assert.All(plain, pair => Assert.Equal(pair.Value, smart[pair.Key], 12));
                // E mudou mesmo a peça, dentro da mesma raridade.
                double Of(EquipmentAdvice[]? pushed, string id) => AssistedCandidateEquipment.Chances(state, sheet, choices, Draw, 0, weights, legendary, pushed).Value!.Single(item => item.ModelId == id && item.Placement == EquipmentPlacement.PrimaryHand).Chance;
                Assert.True(legendary is null ? Of(advice, "maul") > Of(null, "maul") && Of(advice, "knife") < Of(null, "knife") : Of(advice, "legend-b") > Of(null, "legend-b"));
            }
    }

    [Fact]
    public void ZeroWeightNeverDrawsTheRarityAndDoesNotTouchMandatoryItems()
    {
        var state = State(Rare("common", 0), Rare("legendary", 4), Pack with { Rarity = 4 });
        ManualEquipmentChoice[] choices = [Hand("common"), Hand("legendary"), new("pack", "1", EquipmentPlacement.Carried)];
        for (ulong slot = 0; slot < 300; slot++)
        {
            var plan = AssistedCandidateEquipment.Prepare(state, SheetRules.Create(), choices, Draw, slot, [new(0, 1_000_000), new(4, 0)]).Value!;
            Assert.DoesNotContain(plan.Items, item => item.ModelId == "legendary");
            Assert.Contains(plan.Items, item => item.ModelId == "pack");
            Assert.Equal(0, plan.Chances!.Single(chance => chance.ModelId == "legendary").Chance);
        }
        // Tudo com peso zero não é erro nem força uma arma: a posição fica vazia e a chance diz isso.
        var empty = AssistedCandidateEquipment.Prepare(state, SheetRules.Create(), choices, Draw, 0, [new(0, 0), new(4, 0)]).Value!;
        Assert.Equal(1, empty.Chances!.Single(chance => chance.ModelId is null).Chance);
        Assert.Equal("pack", Assert.Single(empty.Items).ModelId);
    }

    [Fact]
    public void WhatDoesNotFitHasZeroChanceHoweverHeavyItsWeightAndNothingIsRelaxed()
    {
        var twoHanded = Rare("greatsword", 4) with { Weapon = Sword.Weapon! with { Hands = 2 } };
        var state = State(Rare("common", 0), Rare("anvil", 4, 51), twoHanded, Shield);
        var sheet = SheetRules.Create();
        var plan = AssistedCandidateEquipment.Prepare(state, sheet, [Hand("common"), Hand("anvil"), Hand("greatsword"),
            new("shield", "1", EquipmentPlacement.ShieldHand)], Draw, 0, [new(0, 1), new(4, 1_000_000)]).Value!;
        Assert.Equal(0, plan.Chances!.Single(chance => chance.ModelId == "anvil").Chance);
        // Mãos: cada par é conjunto. A espada de duas mãos nunca sai com o escudo.
        Assert.Equal(["greatsword"], plan.Items.Select(item => item.ModelId));
        Assert.InRange(plan.Chances!.Single(chance => chance.ModelId == "greatsword").Chance, .99999, 1);
        Assert.InRange(plan.Chances!.Single(chance => chance.ModelId == "shield").Chance, double.Epsilon, .00001);
        Assert.Equal("equipment_load_limit", AssistedCandidateEquipment.Prepare(state, sheet, [new("anvil", "1", EquipmentPlacement.Carried)], Draw, 0, [new(4, 1)]).Error);
    }

    [Fact]
    public void AnUnweightedRarityOrAnInvalidWeightIsRefusedInsteadOfAssumed()
    {
        var state = State(Rare("common", 0), Rare("legendary", 4), Pack with { Rarity = 2 });
        ManualEquipmentChoice[] choices = [Hand("common"), Hand("legendary"), new("pack", "1", EquipmentPlacement.Carried)];
        string? Error(params EquipmentRarityWeight[] weights) => AssistedCandidateEquipment.Prepare(state, SheetRules.Create(), choices, Draw, 0, weights).Error;
        Assert.Equal("generation_equipment_rarity_weight_missing", Error(new EquipmentRarityWeight(0, 1)));
        // A raridade 2 só existe na mochila, que é obrigatória e não é sorteada.
        Assert.Null(Error(new(0, 1), new(4, 1)));
        foreach (var weights in new EquipmentRarityWeight[][] { [], [new(0, 1), new(4, -1)], [new(0, 1), new(4, 1_000_001)], [new(0, 1), new(0, 2), new(4, 1)], [new(0, 1), new(4, 1), new(5, 1)], [new(0, 1), null!] })
            Assert.Equal("generation_equipment_rarity_weights_invalid", Error(weights));
    }

    // D09-082: nível e Potencial maiores, com a mesma maestria, não melhoram a raridade.
    [Fact]
    public void ChancesDoNotDependOnLevelOrPotentialOnlyOnTheTypedWeightsAndTheRelevantMastery()
    {
        var state = State(Rare("common", 0), Rare("legendary", 4));
        ManualEquipmentChoice[] choices = [Hand("common"), Hand("legendary")];
        string Chances(SheetState sheet) => System.Text.Json.JsonSerializer.Serialize(
            AssistedCandidateEquipment.Prepare(state, sheet, choices, Draw, 0, [new(0, 3), new(4, 1)]).Value!.Chances);
        var novice = SheetRules.Create();
        Assert.Equal(Chances(novice), Chances(novice with { Level = 4, Secrets = novice.Secrets with { Potential = 8 } }));
    }
}
