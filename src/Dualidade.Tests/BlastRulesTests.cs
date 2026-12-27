using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.ArenaExecutionTests;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

// Munição especial, explosivo, supressão e rajada dividida.
public sealed class BlastRulesTests
{
    private const string V = "test-1";
    private static readonly Guid C = Guid.Parse("00000000-0000-4000-8000-0000000000e1");
    private static readonly BlastRule Grenade = new(3, BlastSave.Reflexes, [new(3, 6)], Form: PhysicalForm.Blunt);
    private static ItemModel Gun(BlastRule? blast = null, bool split = false, int magazine = 5) => new("gun", V, "Arma", ItemKind.Weapon, "fixture", true, WeightKg: 1, MaximumIntegrity: 1000,
        Weapon: new("firearms", [new(2, 6)], [AttributeKind.Precision], 40, 2), Mechanics: new(Forms: [PhysicalForm.Projectile], AmmunitionType: "carga", Magazine: magazine, ReloadCost: CombatCost.Bonus, Blast: blast, Split: split));
    private static ItemModel Round(string id, AmmunitionEffect? effect) => new(id, V, id, ItemKind.Ammunition, "fixture", true, WeightKg: 1, MaximumIntegrity: 10, Mechanics: new(AmmunitionType: "carga", Round: effect));
    private static ItemModel Thrown(BlastRule rule) => new("bomb", V, "Granada", ItemKind.Consumable, "fixture", true, WeightKg: 1, MaximumIntegrity: 10, Mechanics: new(Blast: rule));

    private static CampaignState Field(ItemModel gun, BlastRule? bomb = null, bool arena = false, decimal third = 100, SpatialEntity[]? entities = null, bool loaded = true)
    {
        var models = new[] { gun, Round("plain", null), Round("pierce", AmmunitionEffect.Piercing), Round("blunt", AmmunitionEffect.Blunt), Round("fire", AmmunitionEffect.Incendiary), Round("soft", AmmunitionEffect.NonLethal), Thrown(bomb ?? Grenade) };
        ItemInstance Piece(string id, int quantity, string position = "mochila", int ammo = 0) => new(id, id, V, id, A, position, null, 1000, quantity, ammo, WeightKg: 1);
        var sheet = Sheet() with { Attributes = [.. Sheet().Attributes.Select(a => a.Kind == AttributeKind.Precision ? a with { NaturalValue = 100 } : a)] };
        var s = new CampaignState(Guid.NewGuid(), "Campo", 0, [], [new(A, "A", "", "", "", true, null, Sheet: sheet), new(B, "B", "", "", "", true, null, Sheet: Sheet()), new(C, "C", "", "", "", true, null, Sheet: Sheet())], [], [], [], [], [], [], [], Timeline: new(),
            Assets: new(Catalog: new(Items: models), Items: [Piece("gun", 1, "mão", loaded ? 5 : 0), Piece("plain", 9), Piece("pierce", 9), Piece("blunt", 9), Piece("fire", 9), Piece("soft", 9), Piece("bomb", 2)]));
        var shot = new CombatAttack("shot", "Tiro", "fixture", V, AttributeKind.Precision, [], WeaponId: "gun", Melee: false, KnownToController: true);
        Position3 At(decimal x) => new(x, arena ? 5 : 0);
        var created = CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.Create, Name: "Campo", Reason: "Fixture", Profiles: [Profile(A, shot) with { Position = At(1) }, Profile(B) with { Position = At(9) }, Profile(C) with { Position = At(third) }]), "seed"); Assert.True(created.IsSuccess, created.Error);
        s = Do(created.Value!, new(CombatAction.Start, PhysicalRolls: [new(20, 20), new(20, 2), new(20, 1)])); if (!arena) return s;
        s = s with { Members = [new(A, CampaignRole.GameMaster)] }; var map = new MapDefinition("field", V, "Campo", "fixture", new(new(0), new(12, 12, 8)), new(.5m), entities ?? []);
        s = ArenaRules.Admin(s, new(ArenaAction.SaveMap, Reason: "Fixture", Definition: map)).Value!; var opened = ArenaRules.Admin(s, new(ArenaAction.OpenMap, Reason: "Fixture", MapId: map.Id, MapVersion: V, EncounterId: Encounter(s).Id,
            Profiles: [.. new[] { A, B, C }.Select(id => new NavigationProfile(id, SpatialTests.Body, [NavigationMode.Walk], "fixture", PublicPosition: true))])); Assert.True(opened.IsSuccess, opened.Error); return opened.Value!;
    }
    private static decimal Hp(CampaignState s, Guid id) => Character(s, id).CurrentHp!.Value;
    private static CampaignState Rich(CampaignState s, params Guid[] ids) => s with { Characters = [.. s.Characters.Select(c => ids.Contains(c.Id) ? c with { Sheet = Sheet(1000) } : c)] };
    private static CombatChange Throw(decimal x, decimal y = 0, params DiceRoll[] rolls) => new(CombatAction.Blast, ActorId: A, ItemId: "bomb", Destination: new(x, y), PhysicalRolls: rolls);
    private static DiceRoll[] Rolls(params int[] saves) => [new(6, 4), new(6, 4), new(6, 4), .. saves.Select(n => new DiceRoll(20, n))];

    [Fact]
    public void AGrenadeHitsEveryoneInsideAndReflexesHalvesIt()
    {
        var s = Rich(Field(Gun(), third: 11), B, C); var done = Do(s, Throw(9, 0, Rolls(1, 20)));
        Assert.Equal((12, 6), (Hp(s, B) - Hp(done, B), Hp(s, C) - Hp(done, C))); Assert.Equal(Hp(s, A), Hp(done, A)); Assert.False(Encounter(done).Turn!.MainAvailable); Assert.Equal(1, done.Assets!.Items!.Single(i => i.Id == "bomb").Quantity);
        Assert.DoesNotContain(Encounter(done).Events!, e => e.Critical);
        // Fora do raio nada acontece, e o arremesso tem limite. Quem arremessa no próprio pé também sofre.
        Assert.Equal(Hp(s, C), Hp(Do(s, Throw(7, 0, Rolls(1))), C)); Assert.Equal("combat_target_out_of_range", CombatEngine.Validate(s, Throw(20) with { EncounterId = Encounter(s).Id }).Error); var self = Rich(s, A); Assert.True(Hp(Do(self, Throw(1, 0, Rolls(1))), A) < Hp(self, A));
        Assert.Equal("combat_equipment_unavailable", CombatEngine.Validate(s, Throw(9) with { ItemId = "plain", EncounterId = Encounter(s).Id }).Error); Assert.Equal("invalid_combat_command", CombatEngine.Validate(s, Throw(9) with { AttackId = "shot", EncounterId = Encounter(s).Id }).Error);
    }

    [Fact]
    public void ALauncherOnlyShootsAreasAndSuppressionOnlyShakesTheNextAttack()
    {
        var s = Rich(Field(Gun(new(3, BlastSave.Reflexes, WeaponDamage: true))), B); Assert.Equal("weapon_requires_area", CombatEngine.Validate(s, new(CombatAction.Attack, EncounterId: Encounter(s).Id, ActorId: A, TargetId: B, AttackId: "shot")).Error);
        var burst = Do(s, new(CombatAction.Blast, ActorId: A, AttackId: "shot", Destination: new(9), PhysicalRolls: [new(6, 5), new(6, 5), new(20, 1)])); Assert.Equal(10, Hp(s, B) - Hp(burst, B)); Assert.Equal(4, burst.Assets!.Items!.Single(i => i.Id == "gun").Ammunition);
        var cover = Rich(Field(Gun(new(3, BlastSave.Will, AttackPenalty: 2))), A, B); var aim = new CombatChange(CombatAction.Blast, ActorId: A, AttackId: "shot", Destination: new(9)); var shaken = Do(cover, aim with { PhysicalRolls = [new(20, 1)] }); Assert.Equal(Hp(cover, B), Hp(shaken, B));
        decimal Swing(CampaignState x)
        {
            x = Do(x, new(CombatAction.EndTurn, ActorId: A)); x = x with { Encounters = [Encounter(x) with { Participants = [.. Encounter(x).Participants.Select(p => p.Profile.CharacterId == B ? p with { Profile = p.Profile with { Attacks = [Attack() with { ReachMetres = 20 }] } } : p)] }] };
            x = Do(Do(x, new(CombatAction.Attack, ActorId: B, TargetId: A, AttackId: "hit")), new(CombatAction.React, ActorId: A, PhysicalRolls: [new(20, 10)])); Assert.Empty(Encounter(x).Participants.Single(p => p.Profile.CharacterId == B).Talents?.Openings ?? []); return Encounter(x).Events!.Last(e => e.Kind == "attack").AttackTotal!.Value;
        }
        Assert.Equal(Swing(Do(cover, aim with { PhysicalRolls = [new(20, 20)] })) - 2, Swing(shaken));
        // A arma de supressão continua atirando normalmente.
        Assert.True(CombatEngine.Validate(cover, new(CombatAction.Attack, EncounterId: Encounter(cover).Id, ActorId: A, TargetId: B, AttackId: "shot")).IsSuccess);
    }

    [Fact]
    public void SpecialRoundsChangeTheShot()
    {
        CampaignState Load(string round, CampaignState? at = null) => Do(at ?? Rich(Field(Gun(), loaded: false), B), new(CombatAction.Reload, ActorId: A, ItemId: "gun", AmmunitionId: round));
        CombatEvent Shoot(CampaignState s) => Encounter(Shot(s)).Events!.Last(e => e.Kind == "attack"); CampaignState Shot(CampaignState s) => Do(Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "shot")), new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 19), new(6, 4), new(6, 4)]));
        Assert.Equal(PhysicalForm.Projectile, Assert.Single(Shoot(Load("plain")).Damage!.Components!).Form); Assert.Equal(PhysicalForm.Blunt, Assert.Single(Shoot(Load("blunt")).Damage!.Components!).Form);
        var fire = Shoot(Load("fire")).Damage!; Assert.Equal([DamageType.Physical, DamageType.Other], fire.Components!.Select(c => c.Type)); Assert.Equal(8, fire.Components!.Sum(c => c.Amount));
        Assert.Equal(.1m, ItemMechanicsRules.Chamber(Load("pierce"), Encounter(Load("pierce")).Participants.Single(p => p.Profile.CharacterId == A).Profile.Attacks[0]).ArmorPenetration);
        // Não letal: quem cairia fica com 1 HP e apagado. Com munição comum, cai.
        CampaignState Weak(CampaignState s) => s with { Characters = [.. s.Characters.Select(c => c.Id == B ? c with { Sheet = c.Sheet! with { CurrentHp = 3 } } : c)] };
        var soft = Shot(Weak(Load("soft"))); Assert.Equal((1, LifeState.Alive), (Hp(soft, B), Character(soft, B).Resources!.Health!.Life)); Assert.Contains(Encounter(soft).Participants.Single(p => p.Profile.CharacterId == B).Conditions!, c => c.DefinitionId == "unconscious"); Assert.Equal(0, Hp(Shot(Weak(Load("plain"))), B));
        // Carregador com uma munição não aceita outra por cima.
        var part = Shot(Load("fire")); part = part with { Encounters = [Encounter(part) with { Turn = Encounter(part).Turn! with { BonusAvailable = true } }] }; Assert.Equal("weapon_loaded_with_other", CombatEngine.Validate(part, new(CombatAction.Reload, EncounterId: Encounter(part).Id, ActorId: A, ItemId: "gun", AmmunitionId: "plain")).Error);
        Assert.Equal(5, Load("fire", part).Assets!.Items!.Single(i => i.Id == "gun").Ammunition);
    }

    [Fact]
    public void ABurstSplitsOneShotBetweenTwoTargets()
    {
        var s = Rich(Field(Gun(split: true), third: 11), B, C); CampaignState Fire(CampaignState x, Guid target, FollowStrike follow) => Do(Do(x, new(CombatAction.Attack, ActorId: A, TargetId: target, AttackId: "shot", Follow: follow)), new(CombatAction.React, ActorId: target, PhysicalRolls: [new(20, 19), new(6, 4), new(6, 4)]));
        var whole = Hp(s, B) - Hp(Fire(s, B, FollowStrike.None), B); var first = Fire(s, B, FollowStrike.BurstFirst); Assert.Equal(whole / 2, Hp(s, B) - Hp(first, B)); Assert.False(Encounter(first).Turn!.MainAvailable);
        string? Refused(CampaignState x, Guid target, FollowStrike follow) => CombatEngine.Validate(x, new(CombatAction.Attack, EncounterId: Encounter(x).Id, ActorId: A, TargetId: target, AttackId: "shot", Follow: follow)).Error;
        Assert.Equal("follow_strike_unavailable", Refused(first, B, FollowStrike.BurstSecond)); var second = Fire(first, C, FollowStrike.BurstSecond); Assert.Equal(whole / 2, Hp(s, C) - Hp(second, C)); Assert.Equal(4, second.Assets!.Items!.Single(i => i.Id == "gun").Ammunition);
        Assert.Equal("follow_strike_unavailable", Refused(second, C, FollowStrike.BurstSecond)); Assert.Equal("follow_strike_unavailable", Refused(s, C, FollowStrike.BurstSecond)); Assert.Equal("follow_strike_unavailable", Refused(Rich(Field(Gun(), third: 11), B), B, FollowStrike.BurstFirst));
        Assert.Contains(FollowStrikes.Options(s, Encounter(s), A), o => o.Kind == FollowStrike.BurstFirst); Assert.Contains(FollowStrikes.Options(first, Encounter(first), A), o => o.Kind == FollowStrike.BurstSecond);
    }

    [Fact]
    public void FireStaysOnTheGroundSmokeHidesAndWallsProtect()
    {
        var s = Rich(Field(Gun(), new(3, BlastSave.Reflexes, [new(3, 6)], Type: DamageType.Other, ZoneRounds: 2), true, 11), A, B, C); var lit = Do(s, Throw(9, 5, Rolls(1, 1))); SpatialEntity[] Zones(CampaignState x) => x.Arena!.Instance!.DynamicEntities; Assert.Single(Zones(lit));
        var next = Do(lit, new(CombatAction.EndTurn, ActorId: A)); Assert.Equal(12, Hp(lit, B) - Hp(next, B)); CampaignState Pass(CampaignState x) => Do(Do(Do(x, new(CombatAction.EndTurn, ActorId: Encounter(x).Turn!.CharacterId)) is var a ? a : x, new(CombatAction.EndTurn, ActorId: Encounter(a).Turn!.CharacterId)) is var b ? b : x, new(CombatAction.EndTurn, ActorId: Encounter(b).Turn!.CharacterId));
        Assert.Single(Zones(Pass(lit))); Assert.Empty(Zones(Pass(Pass(lit))));
        var smoke = Do(Rich(Field(Gun(), new(4, BlastSave.None, ZoneRounds: 3, Obscures: true), true, 11), B), Throw(5, 5)); var scene = PerceptionService.Scene(smoke, Encounter(smoke)); Assert.False(SpatialService.Ray(scene, scene.Tokens[0], scene.Tokens[1], true)); Assert.True(SpatialService.Ray(scene, scene.Tokens[0], scene.Tokens[1]));
        // Parede entre o centro e a pessoa: nada passa.
        var walled = Rich(Field(Gun(), arena: true, third: 11, entities: [new("wall", "Muro", new(8, 6), new(.2m, 12, 8), Source: "fixture", Public: true)]), B); Assert.Equal(Hp(walled, B), Hp(Do(walled, Throw(7, 5, Rolls())), B)); Assert.Equal("spatial_action_unavailable", CombatEngine.Validate(walled, Throw(9, 5) with { EncounterId = Encounter(walled).Id }).Error);
    }

    [Fact]
    public void AFlashBlindsOnlyWhoFailsAndTheCatalogRefusesNonsense()
    {
        var s = Field(Gun(), new(3, BlastSave.Constitution, ConditionId: "blind", Rounds: 1), third: 11); var done = Do(s, Throw(9, 0, new(20, 1), new(20, 20))); bool Blind(CampaignState x, Guid id) => (Encounter(x).Participants.Single(p => p.Profile.CharacterId == id).Conditions ?? []).Any(c => c.DefinitionId == "blind");
        Assert.True(Blind(done, B)); Assert.False(Blind(done, C)); var later = Do(Do(done, new(CombatAction.EndTurn, ActorId: A)), new(CombatAction.EndTurn, ActorId: B)); Assert.False(Blind(later, B));
        foreach (var bad in new BlastRule[] { new(0, BlastSave.None, [new(1, 6)]), new(3, BlastSave.None), new(3, BlastSave.Will, ConditionId: "blind"), new(3, BlastSave.Will, ConditionId: "nope", Rounds: 1), new(3, BlastSave.None, Obscures: true), new(3, BlastSave.None, [new(1, 6)], WeaponDamage: true), new(3, BlastSave.None, [new(1, 6)], Type: DamageType.Other, Form: PhysicalForm.Blunt) }) Assert.False(ItemMechanicsRules.Valid(Thrown(bad)));
        Assert.True(ItemMechanicsRules.Valid(Thrown(Grenade))); Assert.False(ItemMechanicsRules.Valid(Thrown(Grenade) with { Kind = ItemKind.Tool })); Assert.False(ItemMechanicsRules.Valid(Gun() with { Mechanics = Gun().Mechanics! with { Round = AmmunitionEffect.Blunt } }));
    }
}
