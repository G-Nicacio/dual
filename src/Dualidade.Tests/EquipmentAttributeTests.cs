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
        foreach (var position in new[] { "mochila", "cinto", "chão", "ground", "bainha", "cofre da base" }) Assert.Equal(100, Of(Wear(100, (ring, Own(ring, position)))));
        Assert.Equal(100, Of(Wear(100, (ring, Own(ring, integrity: 0))))); Assert.Equal(100, Of(Wear(100, (ring, Own(ring) with { OwnerCharacterId = B }))));
        // Arma no lugar de roupa, ou no cinto, também não: só na mão.
        var sword = Model("espada", ItemKind.Weapon, 4, AttributeKind.Strength); Assert.Equal(100, Of(Wear(100, (sword, Own(sword, "cinto"))))); Assert.Equal(115, Of(Wear(100, (sword, Own(sword, "mão")))));
    }

    [Fact]
    public void Lugar_do_corpo_maos_e_armadura_limitam_o_acumulo()
    {
        var earring = Model("brinco", ItemKind.Accessory, 3, AttributeKind.Strength, "orelhas", 2);
        Assert.Equal(120, Of(Wear(100, [.. Enumerable.Range(0, 5).Select(i => (earring, Own(earring, suffix: $"-{i}")))])));
        // Dois modelos no mesmo lugar disputam a vaga. Fica a que veio antes no inventário, rara ou não.
        var (hood, helm) = (Model("capuz", ItemKind.Accessory, 2, AttributeKind.Strength, "cabeça"), Model("elmo", ItemKind.Accessory, 4, AttributeKind.Strength, "cabeça"));
        Assert.Equal(105, Of(Wear(100, (hood, Own(hood)), (helm, Own(helm))))); Assert.Equal(115, Of(Wear(100, (helm, Own(helm)), (hood, Own(hood)))));
        var (sword, great) = (Model("espada", ItemKind.Weapon, 2, AttributeKind.Strength), Model("montante", ItemKind.Weapon, 3, AttributeKind.Strength, hands: 2));
        Assert.Equal(110, Of(Wear(100, [.. Enumerable.Range(0, 4).Select(i => (sword, Own(sword, "mão", suffix: $"-{i}")))])));
        Assert.Equal(110, Of(Wear(100, (great, Own(great, "mão")), (sword, Own(sword, "mão")))));
        // Luva é arma de vestir: soma com a espada e o escudo, mas não com outra luva.
        var glove = Model("luva", ItemKind.Weapon, 2, AttributeKind.Strength, "mãos") with { Weapon = null }; var shield = Model("escudo", ItemKind.Shield, 2, AttributeKind.Strength);
        Assert.Equal(115, Of(Wear(100, (glove, Own(glove, "equipado")), (glove, Own(glove, "equipado", suffix: "-2")), (sword, Own(sword, "mão")), (shield, Own(shield, "mão")))));
        var (plate, mail) = (Model("placas", ItemKind.Armor, 4, AttributeKind.Strength), Model("malha", ItemKind.Armor, 2, AttributeKind.Strength));
        Assert.Equal(115, Of(Wear(100, (plate, Own(plate)), (mail, Own(mail))))); Assert.Equal(105, Of(Wear(100, (mail, Own(mail)), (plate, Own(plate)))));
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
        foreach (var bad in new[] { good with { Rarity = 1 }, good with { Rarity = 0 }, good with { Attribute = new((AttributeKind)99, "dedos") }, good with { Attribute = new(AttributeKind.Will, "dedos", 0) },
            good with { Attribute = new(AttributeKind.Will, null, 2) }, Model("faca", ItemKind.Tool, 2, AttributeKind.Strength), Model("espada", ItemKind.Weapon, 4, AttributeKind.Strength, "mão") }) Assert.False(Valid(bad));
        Assert.Equal("equipment_attribute_incompatible", AssetCatalogRules.Import(new(), new(Items: [good with { Rarity = 0 }])).Error); Assert.True(AssetCatalogRules.Import(new(), new(Items: [good])).IsSuccess);
    }

    // O atributo é propriedade do modelo, não da categoria: o mesmo tipo de peça aceita qualquer um dos seis, e revisões diferentes convivem.
    [Fact]
    public void Qualquer_atributo_serve_em_qualquer_tipo_de_equipamento()
    {
        foreach (var kind in Enum.GetValues<AttributeKind>())
        {
            var ring = Model("anel-" + kind, ItemKind.Accessory, 4, kind, "dedos", 10); Assert.True(AssetCatalogRules.Import(new(), new(Items: [ring])).IsSuccess);
            foreach (var piece in new[] { ItemKind.Weapon, ItemKind.Shield, ItemKind.Armor }) Assert.True(EquipmentAttributeRules.Valid(Model("peca", piece, 2, kind)));
            var worn = Wear(100, (ring, Own(ring))); foreach (var other in Enum.GetValues<AttributeKind>()) Assert.Equal(other == kind ? 1 : 0, Of(worn, A).Modifiers.Count(m => m.Id == EquipmentAttributeRules.ModifierPrefix + other));
        }
    }

    // ---- Constituição

    private static SheetState Of(CampaignState s, Guid id) => s.Characters.Single(c => c.Id == id).Sheet!;
    private static CampaignState Close(CampaignState s) => AttributeBonusRules.Settle(s, s);
    private static CampaignState Hp(CampaignState s, decimal hp) { var r = HealthRules.Apply(Of(s, A), new(HealthAction.Damage, Of(s, A).CurrentHp!.Value - hp, Origin: "Fixture"), "hit", 0); Assert.True(r.IsSuccess, r.Error); return s with { Characters = [s.Characters[0] with { Sheet = r.Value! }] }; }
    private static CampaignState Bag(CampaignState s, string position) => s with { Assets = s.Assets! with { Items = [.. s.Assets.Items!.Select(i => i with { Position = position })] } };
    private static CampaignState Tough(string position = "vestido")
    {
        var belt = Model("cinturao", ItemKind.Accessory, 4, AttributeKind.Constitution, "corpo"); var s = Raw(100, (belt, Own(belt, "mochila"))); var sheet = Of(s, A);
        sheet = sheet with { CurrentHp = SheetRules.HpMaximum(sheet) }; sheet = sheet with { Resources = new(ControlOverride: 1, Policies: [], Health: HealthRules.Initialize(sheet)) };
        return Close(Bag(s with { Characters = [s.Characters[0] with { Sheet = sheet }] }, position));
    }

    [Fact]
    public void Constituicao_da_peca_leva_o_HP_junto_e_o_deficit_nao_muda()
    {
        var bare = Tough("mochila"); var full = Of(bare, A).CurrentHp!.Value; Assert.Equal(full, SheetRules.HpMaximum(Of(bare, A)));
        // 15% de 100 são 15 de CON, 45 de HP.
        var worn = Close(Bag(bare, "vestido")); Assert.Equal((full + 45, full + 45), (Of(worn, A).CurrentHp!.Value, SheetRules.HpMaximum(Of(worn, A)))); Assert.Same(worn, Close(worn));
        var hurt = Hp(worn, 100); Assert.Equal(55, Of(Close(Bag(hurt, "mochila")), A).CurrentHp);
        // Vestir e tirar várias vezes não cura nem fere.
        for (var i = 0; i < 5; i++) hurt = Close(Bag(Close(Bag(hurt, "mochila")), "vestido")); Assert.Equal(100, Of(hurt, A).CurrentHp); Assert.Equal(LifeState.Alive, Of(hurt, A).Resources!.Health!.Life);
    }
    [Fact]
    public void Tirar_a_peca_pode_derrubar_e_vestir_de_novo_nao_levanta()
    {
        var hurt = Hp(Tough(), 40); var survivor = hurt with { Characters = [hurt.Characters[0] with { Sheet = Of(hurt, A) with { Survival = new(SurvivalCategory.Player) } }] };
        var down = Close(Bag(survivor, "mochila")); Assert.Equal((0m, LifeState.Dying), (Of(down, A).CurrentHp!.Value, Of(down, A).Resources!.Health!.Life));
        var up = Close(Bag(down, "vestido")); Assert.Equal((0m, LifeState.Dying), (Of(up, A).CurrentHp!.Value, Of(up, A).Resources!.Health!.Life));
        // NPC comum segue a regra de morte a 0 HP, uma vez só.
        var common = hurt with { Characters = [hurt.Characters[0] with { Sheet = Of(hurt, A) with { Survival = new(SurvivalCategory.CommonNpc) } }] };
        Assert.Equal(LifeState.Dead, Of(Close(Bag(common, "mochila")), A).Resources!.Health!.Life);
        // Quebrar vale o mesmo que tirar.
        var broken = survivor with { Assets = survivor.Assets! with { Items = [survivor.Assets.Items![0] with { Integrity = 0 }] } }; Assert.Equal(LifeState.Dying, Of(Close(broken), A).Resources!.Health!.Life);
    }
    [Fact]
    public void Trwanie_segura_o_HP_e_so_o_maximo_muda_na_hora()
    {
        var s = Hp(Tough(), 100); var frozen = s with { Characters = [s.Characters[0] with { Sheet = TrwanieRules.Begin(Of(s, A), "Fixture", 0).Value! }] };
        // 100 de HP cabem no máximo menor: acabar a técnica não cobra a peça de novo.
        var off = Close(Bag(frozen, "mochila")); Assert.Equal((100m, SheetRules.HpMaximum(Of(s, A)) - 45), (Of(off, A).CurrentHp!.Value, SheetRules.HpMaximum(Of(off, A))));
        var ended = TrwanieRules.End(Of(off, A), "fim", 1); Assert.True(ended.IsSuccess, ended.Error);
        Assert.Equal(100, Of(Close(off with { Characters = [off.Characters[0] with { Sheet = ended.Value! }] }), A).CurrentHp);
    }
    [Fact]
    public void Peca_e_implante_trocados_juntos_contam_uma_vez_so()
    {
        // Sai a peça e entra o implante no mesmo comando: 45 a menos e 60 a mais. Com 30 de HP, a conta em partes derrubaria a pessoa no meio.
        var s = Hp(Tough(), 30);
        foreach (var change in new CyberChange[] { new(CyberAction.Import, "Fixture", Catalog: new([new("so", V, "so", CyberKind.OperatingSystem, "fixture", [0], 100, 10, [new(CyberPropertyKind.AttributeFraction, .2m, Attribute: AttributeKind.Constitution)], true, CyberArchitecture.Neutral, 100)])),
            new(CyberAction.InstallSystem, "Fixture", A, ModelId: "so", ModelVersion: V) }) { var r = CyberneticsEngine.Apply(s, Guid.NewGuid(), change); Assert.True(r.IsSuccess, r.Error); s = r.Value!; }
        var done = Close(Bag(s, "mochila")); Assert.Equal((45m, LifeState.Alive), (Of(done, A).CurrentHp!.Value, Of(done, A).Resources!.Health!.Life));
    }

    // ---- O corpo e o encontro decidem o que está em uso

    [Fact]
    public void Braco_perdido_tira_a_mao_e_metade_dos_aneis()
    {
        var ring = Model("anel", ItemKind.Accessory, 2, AttributeKind.Strength, "dedos", 10); var (sword, great) = (Model("espada", ItemKind.Weapon, 2, AttributeKind.Strength), Model("montante", ItemKind.Weapon, 3, AttributeKind.Strength, hands: 2));
        CampaignState Lost(CampaignState s, params InjuryRecord[] injuries) { var sheet = Of(s, A); return EquipmentAttributeRules.Settle(s with { Characters = [s.Characters[0] with { Sheet = sheet with { Resources = new(Health: HealthRules.Initialize(sheet) with { Injuries = injuries }) } }] }); }
        var gone = new InjuryRecord("a", "left-arm", "destruída"); var rings = Raw(100, [.. Enumerable.Range(0, 8).Select(i => (ring, Own(ring, suffix: $"-{i}")))]); Assert.Equal(140, Of(Lost(rings))); Assert.Equal(125, Of(Lost(rings, gone)));
        Assert.Equal(100, Of(Lost(rings, gone, new("b", "right-arm", "destruída")))); Assert.Equal(140, Of(Lost(rings, gone with { Regeneration = new(ReconstructionKind.Limb, RecoveryOrigin.Divine, true) })));
        Assert.Equal(110, Of(Lost(Raw(100, (great, Own(great, "mão")))))); Assert.Equal(100, Of(Lost(Raw(100, (great, Own(great, "mão"))), gone))); Assert.Equal(105, Of(Lost(Raw(100, (sword, Own(sword, "mão")), (sword, Own(sword, "mão", suffix: "-2"))), gone)));
    }
    [Fact]
    public void No_encontro_vale_a_armadura_do_perfil()
    {
        var (plate, mail) = (Model("placas", ItemKind.Armor, 4, AttributeKind.Strength), Model("malha", ItemKind.Armor, 2, AttributeKind.Strength)); var s = Raw(100, (plate, Own(plate)), (mail, Own(mail)));
        CampaignState In(string? armor) => EquipmentAttributeRules.Settle(s with { Encounters = [new Encounter("e", "e", "v", "s", 0, [new Participant(Profile(A) with { ArmorId = armor }, Anatomy: [])], [A], Started: true)] });
        Assert.Equal(105, Of(In("malha"))); Assert.Equal(115, Of(In("placas"))); Assert.Equal(100, Of(In(null)));
    }
}
