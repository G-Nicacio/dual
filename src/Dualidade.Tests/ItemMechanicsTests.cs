using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class ItemMechanicsTests
{
    private const string V = "test-1";
    private static ItemModel Weapon(int rarity = 0, ItemMechanics? mechanics = null, int hands = 1, decimal reach = 2) => new("weapon", V, "Arma sintética", ItemKind.Weapon,
        "fixture", true, WeightKg: 1, MaximumIntegrity: 100, Rarity: rarity, Weapon: new("long-blades", [new(1, 10)], [AttributeKind.Strength], reach, hands), Mechanics: mechanics);
    private static ItemModel Armor(int rarity = 0, ItemMechanics? mechanics = null, string category = "heavy", decimal legacy = 0) => new("armor", V, "Armadura sintética", ItemKind.Armor,
        "fixture", true, WeightKg: 1, MaximumIntegrity: 1000, Rarity: rarity, Defense: new(category, 0, 0, 0, legacy), Mechanics: mechanics);
    private static ItemModel Shield(ItemMechanics mechanics) => new("shield", V, "Escudo sintético", ItemKind.Shield,
        "fixture", true, WeightKg: 1, MaximumIntegrity: 1000, Defense: new("shield", 2, 4, 1, 0), Mechanics: mechanics);
    private static CombatAttack Swing(PhysicalForm? form = null, bool twoHanded = false) => new("swing", "Golpe", "fixture", V, AttributeKind.Strength, [], WeaponId: "weapon-piece", ParryCompatible: true, Form: form, TwoHanded: twoHanded);
    private static SheetState Strong(int strength) => Sheet() with
    {
        Attributes = [.. Sheet().Attributes.Select(a => a.Kind == AttributeKind.Strength ? a with { NaturalValue = strength } : a)]
    };

    private static Result<CampaignState> TryDuel(ItemModel? weapon, ItemModel? armor = null, ItemModel? shield = null, int strength = 1000, CombatAttack? swing = null,
        decimal distance = 1, int defenderStrength = 10, bool attackerShield = false)
    {
        var models = new[] { weapon, armor, shield }.OfType<ItemModel>().ToArray();
        var items = models.Select(m => new ItemInstance(m.Id + "-piece", m.Id, m.Version, m.Name, m.Kind == ItemKind.Weapon || m.Kind == ItemKind.Shield && attackerShield ? A : B,
            m.Kind == ItemKind.Armor ? "corpo" : "mão", null, m.MaximumIntegrity, WeightKg: 1)).ToArray();
        var state = new CampaignState(Guid.NewGuid(), "Duelo sintético", 0, [],
            [new(A, "A", "", "", "", true, null, Sheet: Strong(strength)), new(B, "B", "", "", "", true, null, Sheet: Strong(defenderStrength))],
            [], [], [], [], [], [], [], Timeline: new(), Assets: new(Catalog: new(Items: models), Items: items));
        var attacker = Profile(A, weapon is null ? null : swing ?? Swing()) with { ShieldId = attackerShield ? "shield-piece" : null };
        var defender = Profile(B, x: distance) with { ArmorId = armor is null ? null : "armor-piece", ShieldId = shield is null || attackerShield ? null : "shield-piece" };
        return CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.Create, Name: "Duelo", Reason: "Fixture", Profiles: [attacker, defender]), "seed");
    }
    private static CampaignState Duel(ItemModel? weapon, ItemModel? armor = null, ItemModel? shield = null, int strength = 1000, CombatAttack? swing = null, decimal distance = 1, int defenderStrength = 10)
    {
        var created = TryDuel(weapon, armor, shield, strength, swing, distance, defenderStrength);
        Assert.True(created.IsSuccess, created.Error);
        return Do(created.Value!, new(CombatAction.Start, PhysicalRolls: [new(20, 20), new(20, 1)]));
    }
    private static CombatAttack Bound(CampaignState s) => Encounter(s).Participants.Single(p => p.Profile.CharacterId == A).Profile.Attacks.Single();
    private static CombatEvent Hit(CampaignState s, int die = 10, int sides = 10, int natural = 15, DefenseChoice defense = DefenseChoice.None)
    {
        s = Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "swing"));
        s = Do(s, new(CombatAction.React, ActorId: B, Defense: defense, PhysicalRolls: [new(20, natural), new(sides, die)]));
        return Encounter(s).Events!.Last(e => e.Kind == "attack");
    }

    private static ItemModel Glove(UnarmedRule rule, int rarity = 0) => Weapon(rarity, new(Unarmed: rule)) with { Weapon = null };
    private static CombatAttack Punch(PhysicalForm? form = null) => new("swing", "Soco", "fixture", V, AttributeKind.Strength, [new(1, 10)], MasteryId: "martial-arts", Form: form, GearId: "weapon-piece");

    // Manopla soma o dado e a raridade ao próprio soco. O golpe é lido na hora, então repetir o perfil não soma de novo.
    [Fact]
    public void UnarmedGearAddsItsDieRarityAndFormToThePunch()
    {
        CombatEvent Land(ItemModel glove, PhysicalForm? form = null, decimal integrity = 100)
        {
            var s = Duel(glove, swing: Punch(form)); s = s with { Assets = s.Assets! with { Items = [.. s.Assets.Items!.Select(i => i with { Integrity = integrity })] } };
            Assert.Equal([new DiceTerm(1, 10)], Bound(s).Dice);
            s = Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "swing"));
            s = Do(s, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.None, PhysicalRolls: integrity == 0 || glove.Mechanics!.Unarmed!.Dice is null ? [new(20, 15), new(10, 5)] : [new(20, 15), new(10, 5), new(4, 3)]));
            Assert.Equal(integrity == 0 ? 0 : 99, s.Assets!.Items!.Single().Integrity); return Encounter(s).Events!.Last(e => e.Kind == "attack");
        }
        var bare = Land(Glove(new()), integrity: 0); var die = new DiceTerm[] { new(1, 4) };
        Assert.Equal(50, bare.Damage!.Gross); Assert.Equal(80, Land(Glove(new(Dice: die))).Damage!.Gross); Assert.Equal(50, Land(Glove(new(Dice: die)), integrity: 0).Damage!.Gross);
        Assert.Equal(bare.AttackTotal + 1, Land(Glove(new(1))).AttackTotal); var rare = Land(Glove(new(1, die), 2)); Assert.Equal(bare.AttackTotal + 3, rare.AttackTotal); Assert.Equal(88, rare.Damage!.Gross);
    }

    [Fact]
    public void UnarmedGearIsRefusedOutsideAnUnarmedMartialArtsStrike()
    {
        var claws = Glove(new(Dice: [new(1, 4)], Forms: [PhysicalForm.Slashing, PhysicalForm.Piercing]));
        Assert.True(TryDuel(claws, swing: Punch(PhysicalForm.Piercing)).IsSuccess);
        foreach (var bad in new[] { Punch(PhysicalForm.Blunt), Punch() with { MasteryId = "long-blades" }, Punch() with { Melee = false }, Punch() with { GearId = "outra" } }) Assert.Equal("combat_gear_incompatible", TryDuel(claws, swing: bad).Error);
        Assert.Equal("combat_gear_incompatible", TryDuel(Weapon(0, new()), swing: Punch()).Error);
        Assert.True(ItemMechanicsRules.Valid(claws)); Assert.False(ItemMechanicsRules.Valid(Weapon(0, new(Unarmed: new(1))))); Assert.False(ItemMechanicsRules.Valid(claws with { Mechanics = claws.Mechanics! with { ParryBonus = 1 } }));
    }

    // Espada e escudo ocupam as duas mãos: dá para derrubar, não para agarrar.
    [Fact]
    public void GrappleNeedsAFreeHand()
    {
        string? Grab(CampaignState s, ManeuverKind kind = ManeuverKind.Grapple) => CombatEngine.Validate(s, new(CombatAction.Maneuver, EncounterId: Encounter(s).Id, ActorId: A, TargetId: B, Maneuver: kind)).Error;
        Assert.Null(Grab(Duel(Weapon(), swing: Swing()))); var full = Do(TryDuel(Weapon(), shield: Shield(new()), attackerShield: true).Value!, new(CombatAction.Start, PhysicalRolls: [new(20, 20), new(20, 1)]));
        Assert.Equal("maneuver_needs_free_hand", Grab(full)); Assert.Null(Grab(full, ManeuverKind.Trip));
    }

    // Garra vestida que quebra leva a forma dela embora. O soco volta a não ter forma, como o que a pessoa declara sem peça.
    [Fact]
    public void BrokenGearTakesItsFormAway()
    {
        var claws = Glove(new(Dice: [new(1, 4)], Forms: [PhysicalForm.Slashing, PhysicalForm.Piercing])); CampaignState Broken(CampaignState s) => s with { Assets = s.Assets! with { Items = [.. s.Assets.Items!.Select(i => i with { Integrity = 0 })] } };
        foreach (var form in new PhysicalForm?[] { null, PhysicalForm.Slashing, PhysicalForm.Piercing })
        {
            var s = Duel(claws, swing: Punch(form) with { GearForm = form is null, BareForm = PhysicalForm.Projectile }); var bound = Bound(s); Assert.Equal((form is not null, (PhysicalForm?)null), (bound.GearForm, bound.BareForm));
            Assert.Equal(form ?? PhysicalForm.Slashing, ItemMechanicsRules.Geared(s, A, bound).Form); Assert.Null(ItemMechanicsRules.Geared(Broken(s), A, bound).Form);
        }
        // Peça sem forma própria não mexe na forma que já era do golpe.
        var wraps = Duel(Glove(new()), swing: Punch(PhysicalForm.Blunt)); Assert.Equal(PhysicalForm.Blunt, ItemMechanicsRules.Geared(Broken(wraps), A, Bound(wraps)).Form);
    }

    // Bandagem declara quanto do dano de retorno evita. Nada executa isso: a conta do golpe fica igual.
    [Fact]
    public void WrapsDeclareTheReturnReductionWithoutChangingThePunch()
    {
        Assert.True(ItemMechanicsRules.Valid(Glove(new(ReturnReduction: .25m)))); Assert.False(ItemMechanicsRules.Valid(Glove(new(ReturnReduction: 1.1m)))); Assert.False(ItemMechanicsRules.Valid(Glove(new(ReturnReduction: -.1m))));
        Assert.Contains("ReturnReduction", JsonSerializer.Serialize(new UnarmedRule(ReturnReduction: .25m))); Assert.DoesNotContain("ReturnReduction", JsonSerializer.Serialize(new UnarmedRule()));
        Assert.Equal(Hit(Duel(Glove(new()), swing: Punch()), 5).Damage!.Gross, Hit(Duel(Glove(new(ReturnReduction: .25m)), swing: Punch()), 5).Damage!.Gross);
    }

    // Sabre e arco curto: metade do deslocamento gasto no próprio turno. O sabre só ajuda o primeiro ataque.
    [Theory]
    [InlineData(AccuracyCondition.AfterMove, 1, 1)]
    [InlineData(AccuracyCondition.FirstAfterMove, 1, 0)]
    public void MovingHalfTheAllowanceHelpsTheAttack(AccuracyCondition condition, int first, int second)
    {
        decimal[] Totals(decimal share)
        {
            var s = Duel(Weapon(0, new(Accuracy: [new(condition, 1)]), reach: 1000), distance: 500); var half = CombatMovement.Maximum(s, Encounter(s), A) / 2;
            if (share > 0) s = Do(s, new(CombatAction.Move, ActorId: A, Destination: new(half * share, 0)));
            Assert.False(Encounter(s).Turn!.Struck); var totals = new List<decimal>();
            for (var i = 0; i < 2; i++)
            {
                s = Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "swing")); s = Do(s, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.None, PhysicalRolls: [new(20, 15), new(10, 5)]));
                totals.Add(Encounter(s).Events!.Last(e => e.Kind == "attack").AttackTotal!.Value);
                var e = Encounter(s); Assert.Equal(condition == AccuracyCondition.FirstAfterMove, e.Turn!.Struck);
                s = s with { Encounters = [e with { Turn = e.Turn with { MainAvailable = true } }] };
            }
            return [.. totals];
        }
        var still = Totals(0); Assert.Equal(still, Totals(.99m)); Assert.Equal([still[0] + first, still[1] + second], Totals(1));
    }

    // Alabarda, chicote e semelhantes: soma no teste só da manobra que a arma favorece, no alcance dela.
    [Fact]
    public void WeaponFavorsOnlyItsManeuversWithinItsReach()
    {
        (Result<bool> Valid, decimal Total) Try(ManeuverRule? rule, ManeuverKind kind, decimal distance = 1)
        {
            var s = Duel(Weapon(0, new(Maneuver: rule), reach: 5), distance: distance); var e = Encounter(s);
            s = s with { Encounters = [e with { Participants = [.. e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with { ManeuverApprovals = [new(kind, B, "Fixture")] } } : p)] }] };
            var change = new CombatChange(CombatAction.Maneuver, EncounterId: e.Id, ActorId: A, TargetId: B, Maneuver: kind); var valid = CombatEngine.Validate(s, change); if (!valid.IsSuccess) return (valid, 0);
            s = Do(s, change); s = Do(s, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Strength, PhysicalRolls: [new(20, 10), new(20, 9)])); return (valid, Encounter(s).Events!.Last(x => x.Kind == "maneuver").AttackTotal!.Value);
        }
        var trip = new ManeuverRule([ManeuverKind.Trip], 2);
        Assert.Equal(Try(null, ManeuverKind.Trip).Total + 2, Try(trip, ManeuverKind.Trip).Total); Assert.Equal(Try(null, ManeuverKind.Grapple).Total, Try(trip, ManeuverKind.Grapple).Total);
        Assert.Equal("combat_action_impossible", Try(null, ManeuverKind.Trip, 5).Valid.Error); Assert.True(Try(trip, ManeuverKind.Trip, 5).Valid.IsSuccess);
        Assert.Equal("combat_action_impossible", Try(trip, ManeuverKind.Trip, 5.1m).Valid.Error); Assert.Equal("combat_action_impossible", Try(trip, ManeuverKind.Grapple, 5).Valid.Error);
        foreach (var bad in new ManeuverRule[] { new([], 2), new([ManeuverKind.Trip, ManeuverKind.Trip], 2), new([ManeuverKind.Feint], 2), new([ManeuverKind.Trip], -1) }) Assert.False(ItemMechanicsRules.Valid(Weapon(0, new(Maneuver: bad))));
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(1, 105)]
    [InlineData(2, 110)]
    [InlineData(3, 120)]
    [InlineData(4, 135)]
    public void RarityAddsAccuracyAndAShareOfWeaponDamageOnce(int rarity, decimal damage)
    {
        var s = Duel(Weapon(rarity, new()));
        Assert.Equal(rarity, Bound(s).AccuracyBonus);
        Assert.Equal(damage, Hit(s).Damage!.Gross);
    }

    [Fact]
    public void ModelsWithoutMechanicsKeepTheOldNumbersAndTheOldJson()
    {
        var weapon = Weapon(4); var armor = Armor(4, legacy: .5m);
        Assert.DoesNotContain("Mechanics", JsonSerializer.Serialize(weapon));
        var s = Duel(weapon, armor);
        var json = JsonSerializer.Serialize(Bound(s));
        foreach (var name in new[] { "Form", "TwoHanded", "DamageBonus", "ArmorPenetration", "ExtraDefensiveWear", "AccuracyRules" }) Assert.DoesNotContain($"\"{name}\"", json);
        var hit = Hit(s);
        Assert.Equal((100m, 50m), (hit.Damage!.Gross, hit.Damage.Final));
    }

    [Fact]
    public void ClientCannotSendTheNumbersThatBelongToTheModel()
    {
        var s = Duel(Weapon(0, new()), swing: Swing() with { DamageBonus = 9, ArmorPenetration = 1, ExtraDefensiveWear = 5, AccuracyRules = [new(AccuracyCondition.Adjacent, 50)] });
        Assert.Equal((0m, 0m, 0m), (Bound(s).DamageBonus, Bound(s).ArmorPenetration, Bound(s).ExtraDefensiveWear));
        Assert.Null(Bound(s).AccuracyRules);
        var bare = TryDuel(Weapon(0, new()), swing: new("fist", "Soco", "fixture", V, AttributeKind.Strength, [new(1, 4)], DamageBonus: 9, TwoHanded: true));
        Assert.True(bare.IsSuccess, bare.Error);
        Assert.Equal((0m, false), (Bound(bare.Value!).DamageBonus, Bound(bare.Value!).TwoHanded));
    }

    [Fact]
    public void TwoHandedGripChangesTheDieAndNeedsAFreeHand()
    {
        var weapon = Weapon(0, new(TwoHandedDice: [new(1, 12)], Accuracy: [new(AccuracyCondition.TwoHanded, 1)]));
        var one = Duel(weapon); var two = Duel(weapon, swing: Swing(twoHanded: true));
        Assert.Equal((10, 0m), (Bound(one).Dice.Single().Sides, Bound(one).AccuracyBonus));
        Assert.Equal((12, 1m), (Bound(two).Dice.Single().Sides, Bound(two).AccuracyBonus));
        Assert.Equal(120, Hit(two, 12, 12).Damage!.Gross);
        Assert.Equal("combat_two_hands_required", TryDuel(weapon, shield: Shield(new()), swing: Swing(twoHanded: true), attackerShield: true).Error);
        Assert.True(TryDuel(weapon, shield: Shield(new()), attackerShield: true).IsSuccess);
        foreach (var other in new[] { Weapon(0, new()), Weapon() })
            Assert.Equal("weapon_profile_requires_arbitration", TryDuel(other, swing: Swing(twoHanded: true)).Error);
    }

    [Theory]
    [InlineData(PhysicalForm.Projectile, 0, 0, 60)]
    [InlineData(PhysicalForm.Slashing, 0, 0, 85)]
    [InlineData(PhysicalForm.Projectile, 4, 0, 46)]
    [InlineData(PhysicalForm.Projectile, 0, .5, 80)]
    public void ArmorReducesByFormWithRarityAndPenetration(PhysicalForm form, int rarity, double penetration, decimal final)
    {
        var armor = Armor(rarity, new(Reductions: [new(.4m, PhysicalForm.Projectile), new(.15m)]));
        var s = Duel(Weapon(0, new(Forms: [form], ArmorPenetration: (decimal)penetration)), armor);
        Assert.Equal(final, Hit(s, natural: 20 - 1).Damage!.Final);
    }

    [Fact]
    public void UnknownFormOnlyMeetsTheGeneralLineAndOtherDamageMeetsNone()
    {
        var policy = ItemMechanicsRules.Armor(Armor(0, new(Reductions: [new(.2m, PhysicalForm.Slashing)])), "x")!;
        decimal Final(DamageComponent c, MitigationPolicy p) => CombatMath.Damage([c], [], [p], 100).Value!.Final;
        Assert.Equal(100, Final(new(DamageType.Physical, 100), policy));
        Assert.Equal(80, Final(new(DamageType.Physical, 100, Form: PhysicalForm.Slashing), policy));
        Assert.Equal(100, Final(new(DamageType.Cursed, 100, Form: PhysicalForm.Slashing), policy));
        var general = ItemMechanicsRules.Armor(Armor(0, new(Reductions: [new(.25m)])), "x")!;
        Assert.Equal(75, Final(new(DamageType.Physical, 100), general));
    }

    [Fact]
    public void ChosenFormMustBelongToTheModel()
    {
        var weapon = Weapon(0, new(Forms: [PhysicalForm.Slashing, PhysicalForm.Piercing]));
        Assert.Equal(PhysicalForm.Slashing, Bound(Duel(weapon)).Form);
        Assert.Equal(PhysicalForm.Piercing, Bound(Duel(weapon, swing: Swing(PhysicalForm.Piercing))).Form);
        Assert.Equal("weapon_profile_requires_arbitration", TryDuel(weapon, swing: Swing(PhysicalForm.Blunt)).Error);
        Assert.Null(Bound(Duel(Weapon(), swing: Swing(PhysicalForm.Blunt))).Form);
    }

    [Theory]
    [InlineData(AccuracyCondition.Adjacent, null, 1.5, -2)]
    [InlineData(AccuracyCondition.Adjacent, null, 1.6, 0)]
    [InlineData(AccuracyCondition.Beyond, 3.0, 3.0, 0)]
    [InlineData(AccuracyCondition.Beyond, 3.0, 3.1, -2)]
    [InlineData(AccuracyCondition.FarHalf, null, 5.0, 0)]
    [InlineData(AccuracyCondition.FarHalf, null, 5.1, -2)]
    public void PositionRulesApplyOnlyWhereTheyShould(AccuracyCondition condition, double? metres, double distance, decimal expected)
    {
        decimal Total(ItemMechanics mechanics) => Hit(Duel(Weapon(0, mechanics, reach: 10), distance: (decimal)distance), natural: 10).AttackTotal!.Value;
        Assert.Equal(expected, Total(new(Accuracy: [new(condition, -2, (decimal?)metres)])) - Total(new()));
    }

    [Theory]
    [InlineData(24, -3, 2)]
    [InlineData(25, 0, 0)]
    public void WeaponBelowTheBaseStrengthLosesAccuracyAndMovement(int strength, decimal accuracy, decimal movement)
    {
        var plain = Duel(Weapon(0, new()), strength: strength); var heavy = Duel(Weapon(0, new(BaseStrength: 25)), strength: strength);
        Assert.Equal(accuracy, Bound(heavy).AccuracyBonus);
        Assert.Equal(movement, CombatMovement.Maximum(plain, Encounter(plain), A) - CombatMovement.Maximum(heavy, Encounter(heavy), A));
    }

    [Fact]
    public void TemporaryStrengthDoesNotMeetTheRequirement()
    {
        var sheet = Strong(20) with { Modifiers = [new("buff", AttributeKind.Strength, ModifierLayer.Temporary, ModifierOperation.Add, 100)] };
        Assert.Equal(-3, ItemMechanicsRules.Bind(sheet, Swing(), Weapon(0, new(BaseStrength: 25))).Value!.AccuracyBonus);
    }

    [Theory]
    [InlineData(10, -3)]
    [InlineData(18, 0)]
    public void ArmorBringsItsOwnClassAndPunishesMissingStrength(int strength, decimal passive)
    {
        DefenseValues Read(CampaignState s) => CombatAttackResolution.Defenses(new(s, Encounter(s), Guid.Empty, null), B);
        var bare = Duel(null, defenderStrength: strength); var armored = Duel(null, Armor(0, new(BaseStrength: 18, MovementPenalty: 2)), defenderStrength: strength);
        var expected = CombatMath.Defense(Character(bare, B), ArmorKind.Heavy).Passive + passive;
        Assert.Equal(expected, Read(armored).Passive);
        var full = CombatMovement.Maximum(bare, Encounter(bare), B) - 2;
        Assert.Equal(passive < 0 ? full / 2 : full, CombatMovement.Maximum(armored, Encounter(armored), B));
    }

    [Fact]
    public void ShieldBringsItsBonusesAndTheProjectileBlock()
    {
        var bare = Duel(null); var held = Duel(null, shield: Shield(new(ProjectileBlockBonus: 3)));
        DefenseValues Read(CampaignState s, PhysicalForm? form = null) => CombatAttackResolution.Defenses(new(s, Encounter(s), Guid.Empty, null), B, incoming: form);
        var (from, to) = (Read(bare), Read(held));
        Assert.Equal((2m, 6m, 3m), (to.Passive - from.Passive, to.Block - from.Block, to.Parry - from.Parry));
        Assert.Equal(3, Read(held, PhysicalForm.Projectile).Block - to.Block);
        Assert.Equal(to.Block, Read(held, PhysicalForm.Slashing).Block);
    }

    [Fact]
    public void ExtraWearReachesOnlyTheDefendingPiece()
    {
        decimal Left(ItemMechanics mechanics, string piece)
        {
            var s = Duel(Weapon(0, mechanics), Armor(0, new()));
            s = Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "swing"));
            s = Do(s, new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 19), new(10, 10)]));
            return InventoryRules.EffectiveIntegrity(s.Assets!.Items!.Single(i => i.Id == piece))!.Value;
        }
        Assert.Equal((999m, 99m), (Left(new(), "armor-piece"), Left(new(), "weapon-piece")));
        Assert.Equal((998.5m, 99m), (Left(new(ExtraDefensiveWear: .5m), "armor-piece"), Left(new(ExtraDefensiveWear: .5m), "weapon-piece")));
    }

    [Fact]
    public void ImportRefusesRulesThatDoNotFitThePiece()
    {
        bool Ok(ItemModel m) => AssetCatalogRules.Import(new(), new([m])).IsSuccess;
        Assert.True(Ok(Weapon(0, new())) && Ok(Armor(0, new(Reductions: [new(.1m)]))) && Ok(Shield(new(ProjectileBlockBonus: 3))));
        foreach (var bad in new[]
        {
            Weapon(0, new(Reductions: [new(.1m)])), Weapon(0, new(ProjectileBlockBonus: 1)), Weapon(0, new(TwoHandedDice: [new(1, 12)]), hands: 2),
            Weapon(0, new(ArmorPenetration: 1.1m)), Weapon(0, new(Forms: [])), Weapon(0, new(BaseStrength: 0)), Weapon(0, new(MovementPenalty: -1)),
            Weapon(0, new(Accuracy: [new(AccuracyCondition.Beyond, 1)])), Weapon(0, new(Accuracy: [new(AccuracyCondition.Adjacent, 1, 2)])),
            Weapon(0, new(Accuracy: [new(AccuracyCondition.TwoHanded, 1)])),
            Armor(0, new(Forms: [PhysicalForm.Blunt])), Armor(0, new(), "armor"), Armor(0, new(), legacy: .1m),
            Armor(0, new(Reductions: [new(.1m), new(.2m)])), Armor(0, new(Reductions: [new(0)])), Shield(new(Reductions: [new(.1m)]))
        }) Assert.False(Ok(bad), JsonSerializer.Serialize(bad));
    }

    [Theory]
    [InlineData(ItemKind.Ammunition, "carga", 0, null, true)]
    [InlineData(ItemKind.Ammunition, "carga", 4, CombatCost.Bonus, false)]
    [InlineData(ItemKind.Tool, "carga", 0, null, false)]
    [InlineData(ItemKind.Weapon, "carga", 4, CombatCost.Bonus, true)]
    [InlineData(ItemKind.Weapon, "carga", 4, CombatCost.Free, false)]
    [InlineData(ItemKind.Weapon, "carga", 4, null, false)]
    [InlineData(ItemKind.Weapon, "carga", 0, CombatCost.Main, false)]
    [InlineData(ItemKind.Weapon, null, 4, CombatCost.Main, false)]
    [InlineData(ItemKind.Weapon, "flecha", 0, null, true)]
    public void MagazineNeedsAWeaponAReloadCostAndAnAmmunitionType(ItemKind kind, string? type, int magazine, CombatCost? cost, bool valid) =>
        Assert.Equal(valid, AssetCatalogRules.ValidItem(new("m", "v", "Modelo sintético", kind, "fixture", true, MaximumIntegrity: 100,
            Weapon: kind == ItemKind.Weapon ? new("firearms", [new(1, 10)], [AttributeKind.Precision], 30, 1) : null,
            Mechanics: new(AmmunitionType: type, Magazine: magazine, ReloadCost: cost))));
}
