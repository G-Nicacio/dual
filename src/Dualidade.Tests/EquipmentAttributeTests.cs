using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class EquipmentAttributeTests
{
    private const string V = "test-1";
    private static ItemModel Model(string id, ItemKind kind, int rarity, AttributeKind attribute, string? place = null, int limit = 1, int hands = 1) => new(id, V, id, kind, "fixture", true, MaximumIntegrity: 100, Rarity: rarity,
        Weapon: kind == ItemKind.Weapon ? new("swords", [new(1, 6)], [AttributeKind.Strength], 1, hands, "", "") : null, Attribute: new(attribute, place, limit));
    private static ItemInstance Own(ItemModel model, string position = "vestido", decimal integrity = 100, string suffix = "") => new(model.Id + suffix, model.Id, V, model.Name, A, position, null, integrity);
    private static CampaignState Wear(decimal attribute, params (ItemModel Model, ItemInstance Item)[] pieces) => EquipmentAttributeRules.Settle(Raw(attribute, pieces));
    private static CampaignState Raw(decimal attribute, params (ItemModel Model, ItemInstance Item)[] pieces)
    {
        var sheet = Sheet(1000); sheet = sheet with { Attributes = [.. sheet.Attributes.Select(a => a with { NaturalValue = attribute, InvestedPoints = 0 })] };
        return new(Guid.NewGuid(), "Atributos", 0, [], [new(A, "Ficha", "", "", "", true, null, Sheet: sheet)], [], [], [], [], [], [], [], Timeline: new(),
            Assets: new(Catalog: new(Items: [.. pieces.Select(p => p.Model).DistinctBy(m => m.Id)]), Items: [.. pieces.Select(p => p.Item)]));
    }
    private static decimal Of(CampaignState s, AttributeKind kind = AttributeKind.Strength) => SheetRules.Derive(s.Characters[0].Sheet!).Value!.Single(a => a.Kind == kind).Effective;

    // O exemplo da fonte: 800 de base e dois itens raros dão 40 cada um, 25 depois do teto, 850 no total.
    [Fact]
    public void Dois_raros_somam_sobre_a_base_cada_um_com_o_seu_teto()
    {
        var (a, b) = (Model("elmo", ItemKind.Accessory, 2, AttributeKind.Strength, "cabeça"), Model("botas", ItemKind.Accessory, 2, AttributeKind.Strength, "pés"));
        var state = Wear(800, (a, Own(a)), (b, Own(b)));
        Assert.Equal(850, Of(state)); Assert.Equal(800, SheetRules.Derive(state.Characters[0].Sheet!).Value!.Single(x => x.Kind == AttributeKind.Strength).Base);
        Assert.Equal(800, Of(state, AttributeKind.Speed));
    }

    [Theory]
    [InlineData(2, 100, 105)]
    [InlineData(3, 100, 110)]
    [InlineData(4, 100, 115)]
    [InlineData(3, 5000, 5075)]
    [InlineData(4, 5000, 5150)]
    public void Cada_raridade_tem_parte_e_teto(int rarity, decimal attribute, decimal expected)
    {
        var ring = Model("anel", ItemKind.Accessory, rarity, AttributeKind.Strength, "dedos", 10); Assert.Equal(expected, Of(Wear(attribute, (ring, Own(ring)))));
    }

    [Fact]
    public void Guardada_no_chao_quebrada_ou_de_outra_pessoa_nao_ajuda()
    {
        var ring = Model("anel", ItemKind.Accessory, 4, AttributeKind.Strength, "dedos", 10);
        foreach (var position in new[] { "mochila", "cinto", "chão", "ground" }) Assert.Equal(100, Of(Wear(100, (ring, Own(ring, position)))));
        Assert.Equal(100, Of(Wear(100, (ring, Own(ring, integrity: 0))))); Assert.Equal(100, Of(Wear(100, (ring, Own(ring) with { OwnerCharacterId = B }))));
        // Arma no lugar de roupa, ou no cinto, também não: só na mão.
        var sword = Model("espada", ItemKind.Weapon, 4, AttributeKind.Strength); Assert.Equal(100, Of(Wear(100, (sword, Own(sword, "cinto"))))); Assert.Equal(115, Of(Wear(100, (sword, Own(sword, "mão")))));
    }

    [Fact]
    public void Lugar_do_corpo_maos_e_armadura_limitam_o_acumulo()
    {
        var earring = Model("brinco", ItemKind.Accessory, 3, AttributeKind.Strength, "orelhas", 2);
        Assert.Equal(120, Of(Wear(100, [.. Enumerable.Range(0, 5).Select(i => (earring, Own(earring, suffix: $"-{i}")))])));
        // Dois modelos diferentes no mesmo lugar disputam a vaga, e a peça mais rara fica com ela.
        var (hood, helm) = (Model("capuz", ItemKind.Accessory, 2, AttributeKind.Strength, "cabeça"), Model("elmo", ItemKind.Accessory, 4, AttributeKind.Strength, "cabeça"));
        Assert.Equal(115, Of(Wear(100, (hood, Own(hood)), (helm, Own(helm)))));
        var (sword, great) = (Model("espada", ItemKind.Weapon, 2, AttributeKind.Strength), Model("montante", ItemKind.Weapon, 3, AttributeKind.Strength, hands: 2));
        Assert.Equal(110, Of(Wear(100, [.. Enumerable.Range(0, 4).Select(i => (sword, Own(sword, "mão", suffix: $"-{i}")))])));
        Assert.Equal(110, Of(Wear(100, (great, Own(great, "mão")), (sword, Own(sword, "mão")))));
        // Luva é arma de vestir: soma com a espada e o escudo, mas não com outra luva.
        var glove = Model("luva", ItemKind.Weapon, 2, AttributeKind.Strength, "mãos") with { Weapon = null }; var shield = Model("escudo", ItemKind.Shield, 2, AttributeKind.Strength);
        Assert.Equal(115, Of(Wear(100, (glove, Own(glove, "equipado")), (glove, Own(glove, "equipado", suffix: "-2")), (sword, Own(sword, "mão")), (shield, Own(shield, "mão")))));
        var (plate, mail) = (Model("placas", ItemKind.Armor, 4, AttributeKind.Strength), Model("malha", ItemKind.Armor, 2, AttributeKind.Strength));
        Assert.Equal(115, Of(Wear(100, (plate, Own(plate)), (mail, Own(mail)))));
    }

    [Fact]
    public void Tirar_a_peca_devolve_a_ficha_exata_e_repetir_nao_acumula()
    {
        var ring = Model("anel", ItemKind.Accessory, 4, AttributeKind.Strength, "dedos", 10); var raw = Raw(100, (ring, Own(ring))); var original = raw.Characters[0].Sheet!;
        var worn = EquipmentAttributeRules.Settle(raw); Assert.Same(worn, EquipmentAttributeRules.Settle(worn));
        var off = EquipmentAttributeRules.Settle(worn with { Assets = worn.Assets! with { Items = [] } }); Assert.Equal(original.Modifiers, off.Characters[0].Sheet!.Modifiers); Assert.Equal(100, Of(off));
        // Sem nenhum modelo com atributo, a campanha antiga sai como entrou.
        var old = raw with { Assets = raw.Assets! with { Catalog = new(Items: [ring with { Attribute = null }]) } }; Assert.Same(old, EquipmentAttributeRules.Settle(old));
    }

    [Fact]
    public void Bonus_de_implante_sobre_a_efetiva_conta_o_equipamento_e_o_da_base_nao()
    {
        CyberModel Part(string id, CyberPropertyKind kind) => new(id, V, id, CyberKind.Implant, "fixture", [0], 10, 10, [new(kind, .10m, CyberPhase.Passive, AttributeKind.Strength)], true);
        CampaignState With(CyberPropertyKind kind)
        {
            var ring = Model("anel", ItemKind.Accessory, 4, AttributeKind.Strength, "dedos", 10); var state = Raw(100, (ring, Own(ring)));
            foreach (var change in new CyberChange[] { new(CyberAction.Import, "Fixture", Catalog: new([new("so", V, "so", CyberKind.OperatingSystem, "fixture", [0], 100, 10, [], true, CyberArchitecture.Neutral, 100), Part("p", kind)])),
                new(CyberAction.InstallSystem, "Fixture", A, ModelId: "so", ModelVersion: V), new(CyberAction.InstallImplant, "Fixture", A, ModelId: "p", ModelVersion: V) })
            { var done = CyberneticsEngine.Apply(state, Guid.NewGuid(), change); Assert.True(done.IsSuccess, done.Error); state = done.Value!; }
            state = EquipmentAttributeRules.Settle(state); return CyberneticsRules.Settle(state, state);
        }
        Assert.Equal(125, Of(With(CyberPropertyKind.AttributeFraction))); Assert.Equal(126, Of(With(CyberPropertyKind.EffectiveAttributeFraction)));
    }

    [Theory]
    [InlineData("equip:Strength", false)]
    [InlineData("cyber:x", false)]
    [InlineData("bencao", true)]
    public void Modificador_do_mestre_nao_usa_o_prefixo_que_o_sistema_refaz(string id, bool allowed) => Assert.Equal(allowed,
        SheetRules.Change(Sheet(1000), new(SheetAction.AddModifier, Modifier: new(id, AttributeKind.Strength, ModifierLayer.Temporary, ModifierOperation.Add, 20), Reason: "Fixture"), true, [], null).IsSuccess);

    [Fact]
    public void Modelo_recusa_o_que_a_regra_nao_da()
    {
        bool Valid(ItemModel model) => EquipmentAttributeRules.Valid(model); var good = Model("anel", ItemKind.Accessory, 2, AttributeKind.Will, "dedos", 10);
        Assert.True(Valid(good)); Assert.True(Valid(good with { Attribute = null, Rarity = 0 })); Assert.True(Valid(Model("espada", ItemKind.Weapon, 4, AttributeKind.Strength)));
        foreach (var bad in new[] { good with { Rarity = 1 }, good with { Rarity = 0 }, good with { Attribute = new(AttributeKind.Constitution, "dedos", 10) }, good with { Attribute = new((AttributeKind)99, "dedos") }, good with { Attribute = new(AttributeKind.Will, "dedos", 0) },
            good with { Attribute = new(AttributeKind.Will, null, 2) }, Model("faca", ItemKind.Tool, 2, AttributeKind.Strength), Model("espada", ItemKind.Weapon, 4, AttributeKind.Strength, "mão") }) Assert.False(Valid(bad));
        Assert.Equal("equipment_attribute_incompatible", AssetCatalogRules.Import(new(), new(Items: [good with { Rarity = 0 }])).Error); Assert.True(AssetCatalogRules.Import(new(), new(Items: [good])).IsSuccess);
    }
}
