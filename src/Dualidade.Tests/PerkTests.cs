using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class PerkTests
{
    private const string V = "test-1";
    private static readonly Guid C = new("00000000-0000-4000-8000-0000000000cc");
    private static SheetState Body(int strength = 1000, string? family = null, int rank = 0) => Sheet(1000) with
    {
        Attributes = [.. Sheet(1000).Attributes.Select(a => a.Kind is AttributeKind.Strength ? a with { NaturalValue = strength } : a)],
        Masteries = family is null ? [] : [new(family, rank, 0)]
    };
    private static PerkDefinition Perk(PerkEffect effect, decimal value, decimal secondary = 0, ItemKind kind = ItemKind.Weapon, int rarity = 4) =>
        new("perk-" + effect, V, effect.ToString(), rarity, "Teste", "Peça sintética", "Gatilho", "Efeito", "Limite", "fixture", new([kind]), new(effect, value, secondary));
    private sealed record Kit(PerkDefinition? Weapon = null, PerkDefinition? Second = null, PerkDefinition? Armor = null, PerkDefinition? Shield = null, PerkDefinition? Accessory = null, string Family = "long-blades", int Rank = 0,
        PhysicalForm Form = PhysicalForm.Slashing, decimal Reduction = 0, decimal ArmorPenalty = 0, decimal ArmorIntegrity = 1000, bool HasArmor = false, bool HasShield = false, bool TwoWeapons = false, string? Team = null, decimal Reach = 2);

    // Cada pessoa leva só as peças do próprio kit. Uma peça sem perk continua sendo comparável à que tem.
    private static CampaignState Scene(Kit a, Kit b, decimal distance = 1, Kit? c = null, int[]? order = null)
    {
        var models = new List<ItemModel>(); var items = new List<ItemInstance>(); var perks = new List<PerkDefinition>(); var profiles = new List<CombatProfile>();
        var people = new List<(Guid Id, Kit Kit, decimal X)> { (A, a, 0), (B, b, distance) }; if (c is not null) people.Add((C, c, 0));
        foreach (var (id, kit, x) in people)
        {
            var tag = id == A ? "a" : id == B ? "b" : "c";
            void Add(string slot, ItemKind kind, PerkDefinition? perk, WeaponDefinition? weapon = null, DefenseDefinition? defense = null, ItemMechanics? mechanics = null, decimal integrity = 1000)
            {
                var model = new ItemModel(tag + slot, V, slot, kind, "fixture", true, WeightKg: 0, MaximumIntegrity: integrity, Rarity: perk?.Rarity ?? 4, Weapon: weapon, Defense: defense, Mechanics: mechanics, Perk: perk is null ? null : new(perk.Id, V));
                models.Add(model); items.Add(new(tag + slot, model.Id, V, slot, id, "mão", null, integrity, WeightKg: 0));
                if (perk is not null && perks.All(p => p.Id != perk.Id)) perks.Add(perk);
            }
            var attacks = new List<CombatAttack>();
            Add("sword", ItemKind.Weapon, kit.Weapon, new(kit.Family, [new(1, 10)], [AttributeKind.Strength], kit.Reach, 1), mechanics: new(Forms: [kit.Form, .. Enum.GetValues<PhysicalForm>().Where(f => f != kit.Form)]));
            attacks.Add(new("swing", "Golpe", "fixture", V, AttributeKind.Strength, [], WeaponId: tag + "sword"));
            if (kit.TwoWeapons || kit.Second is not null)
            {
                Add("dagger", ItemKind.Weapon, kit.Second, new(kit.Family, [new(1, 10)], [AttributeKind.Strength], kit.Reach, 1), mechanics: new(Forms: [kit.Form]));
                attacks.Add(new("stab", "Segundo golpe", "fixture", V, AttributeKind.Strength, [], WeaponId: tag + "dagger", Cost: CombatCost.Bonus));
            }
            var profile = Profile(id, x: x) with { Anatomy = [new("left-arm", "Braço esquerdo")], Attacks = attacks.ToArray(), Team = kit.Team, CounterAttackId = "swing", StanceNormalTurns = 2, ManeuverApprovals = [.. people.Where(p => p.Id != id).SelectMany(p => Enum.GetValues<ManeuverKind>().Select(m => new ManeuverApproval(m, p.Id, "fixture")))] };
            if (kit.HasArmor || kit.Armor is not null)
            {
                Add("armor", ItemKind.Armor, kit.Armor, defense: new("medium", 0, 0, 0, 0), mechanics: new(MovementPenalty: kit.ArmorPenalty, Reductions: kit.Reduction == 0 ? null : [new(kit.Reduction)]), integrity: kit.ArmorIntegrity);
                profile = profile with { ArmorId = tag + "armor" };
            }
            if (kit.HasShield || kit.Shield is not null) { Add("shield", ItemKind.Shield, kit.Shield, defense: new("shield", 0, 0, 0, 0), mechanics: new()); profile = profile with { ShieldId = tag + "shield" }; }
            if (kit.Accessory is not null) Add("charm", ItemKind.Accessory, kit.Accessory);
            profiles.Add(profile);
        }
        var catalog = AssetCatalogRules.Import(new(), new(models.ToArray(), Perks: perks.Count == 0 ? null : perks.ToArray())); Assert.True(catalog.IsSuccess, catalog.Error);
        var state = new CampaignState(Guid.NewGuid(), "Perks", 0, [], [.. people.Select(p => new CharacterRecord(p.Id, p.Kit.Family, "", "", "", true, null, Sheet: Body(1000, p.Kit.Family, p.Kit.Rank)))],
            [], [], [], [], [], [], [], Timeline: new(), Assets: new(Catalog: catalog.Value, Items: items.ToArray()));
        var created = CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.Create, Name: "Perks", Reason: "Fixture", Profiles: profiles.ToArray()), "seed"); Assert.True(created.IsSuccess, created.Error);
        // Sem outra ordem pedida, A age primeiro, depois C, depois B.
        var sorted = people.Select(p => p.Id).Order().ToArray();
        return Do(created.Value!, new(CombatAction.Start, PhysicalRolls: [.. sorted.Select(id => new DiceRoll(20, id == A ? 19 : id == C ? 10 : 1))]));
    }
    private static Participant P(CampaignState s, Guid id) => Encounter(s).Participants.Single(p => p.Profile.CharacterId == id);
    private static CampaignState Swing(CampaignState s, Guid? actor = null, Guid? target = null, string attack = "swing", int natural = 15, int die = 5, DefenseChoice defense = DefenseChoice.None, bool perk = false, string? region = null, int rank = 0, DiceRoll[]? more = null)
    {
        var who = actor ?? A; var whom = target ?? (who == A ? B : A);
        s = Do(s, new(CombatAction.Attack, ActorId: who, TargetId: whom, AttackId: attack, UsePerk: perk, RegionId: region));
        DiceRoll[] rolls = [new(20, natural), .. natural == 1 ? [] : Enumerable.Repeat(new DiceRoll(10, die), 1 + Math.Min(rank, 3)), .. more ?? []];
        return Encounter(s).Pending is null ? s : Do(s, new(CombatAction.React, ActorId: whom, Defense: defense, PhysicalRolls: rolls));
    }
    private static CombatEvent Last(CampaignState s, string kind = "attack") => Encounter(s).Events!.Last(e => e.Kind == kind);
    private static CampaignState Pass(CampaignState s) => Do(s, new(CombatAction.EndTurn, ActorId: Encounter(s).Turn!.CharacterId));
    private static CampaignState Round(CampaignState s) { var r = Encounter(s).Round; do s = Pass(s); while (Encounter(s).Round == r || Encounter(s).Turn!.CharacterId != A); return s; }
    private static CampaignState Use(CampaignState s, string item, Guid? target = null, DefenseChoice choice = DefenseChoice.None) => Do(s, new(CombatAction.ActivatePerk, ActorId: Encounter(s).Turn!.CharacterId, ItemId: item, TargetId: target, Defense: choice));
    // Sair do alcance abre a reação de oportunidade; aqui ninguém a usa.
    private static CampaignState Walk(CampaignState s, decimal x)
    {
        s = Do(s, new(CombatAction.Move, ActorId: A, Destination: new(x)));
        while (Encounter(s).Pending is { } p) s = Do(s, new(CombatAction.React, ActorId: p.ReactorId));
        return s;
    }
    private static decimal Hurt(CampaignState s) => Last(s).Damage!.Final;
    // O arredondamento acontece uma vez, no fim: a conta feita sobre um valor já arredondado pode diferir de uma unidade.
    private static void Near(decimal expected, decimal actual) => Assert.InRange(actual, expected - 1, expected + 1);
    private static bool Refuses(CampaignState s, CombatChange c, string error = "perk_unavailable") => CombatEngine.Apply(s, Guid.NewGuid(), c).Error == error;

    [Fact]
    public void PerkNeedsTheSameRarityACompatibleModelAndAnExistingDefinition()
    {
        var perk = Perk(PerkEffect.DefensiveWear, .2m, kind: ItemKind.Shield, rarity: 3);
        ItemModel Model(ItemKind kind, int rarity) => new("m", V, "Peça", kind, "fixture", true, MaximumIntegrity: 100, Rarity: rarity, Weapon: kind == ItemKind.Weapon ? new("blunt", [new(1, 6)], [AttributeKind.Strength], 2, 1) : null,
            Defense: kind == ItemKind.Shield ? new("shield", 0, 0, 0, 0) : null, Perk: new(perk.Id, V));
        Assert.True(AssetCatalogRules.Import(new(), new([Model(ItemKind.Shield, 3)], Perks: [perk])).IsSuccess);
        Assert.Equal("perk_incompatible", AssetCatalogRules.Import(new(), new([Model(ItemKind.Shield, 4)], Perks: [perk])).Error);
        Assert.Equal("perk_incompatible", AssetCatalogRules.Import(new(), new([Model(ItemKind.Weapon, 3)], Perks: [perk])).Error);
        Assert.Equal("catalog_reference_missing", AssetCatalogRules.Import(new(), new([Model(ItemKind.Shield, 3)])).Error);
        // A biblioteca pode ter chegado antes, num lote separado, e não muda depois de publicada.
        var library = AssetCatalogRules.Import(new(), new(Perks: [perk])).Value!;
        Assert.True(AssetCatalogRules.Import(library, new([Model(ItemKind.Shield, 3)])).IsSuccess);
        Assert.Equal("catalog_revision_conflict", AssetCatalogRules.Import(library, new(Perks: [perk with { Name = "Outro" }])).Error);
    }

    [Fact]
    public void BlockedPerkAndPerkWaitingForAFunctionReachNobody()
    {
        var model = new ItemModel("m", V, "Peça", ItemKind.Accessory, "fixture", true, MaximumIntegrity: 100, Rarity: 4);
        var free = Perk(PerkEffect.Initiative, 2, kind: ItemKind.Accessory);
        Assert.True(PerkRules.Fits(free, model));
        Assert.False(PerkRules.Fits(free with { Rule = null, Blocked = "Aguarda decisão" }, model));
        Assert.False(PerkRules.Fits(free with { Fit = new([ItemKind.Accessory], Requires: "sensor") }, model));
        Assert.True(PerkRules.Fits(free with { Fit = new([ItemKind.Accessory], Models: ["m"], Requires: "sensor") }, model));
        Assert.False(PerkRules.ValidDefinition(free with { Blocked = "Bloqueado com regra ativa" }));
        Assert.False(PerkRules.ValidDefinition(Perk(PerkEffect.BluntPadding, .08m)));
        Assert.False(PerkRules.ValidDefinition(Perk(PerkEffect.DefensiveWear, 1.2m, kind: ItemKind.Armor)));
        Assert.False(PerkRules.ValidDefinition(Perk(PerkEffect.KineticCharges, .3m)));
    }

    [Fact]
    public void CatalogWithoutPerksKeepsItsOldShape()
    {
        var text = System.Text.Json.JsonSerializer.Serialize(AssetCatalogRules.Import(new(), new([new("m", V, "Peça", ItemKind.Tool, "fixture", MaximumIntegrity: 100)])).Value!);
        Assert.DoesNotMatch("\"[A-Za-z]*Perk[A-Za-z]*\":", text);
        Assert.DoesNotMatch("\"[A-Za-z]*Perk[A-Za-z]*\":", System.Text.Json.JsonSerializer.Serialize(Encounter(Swing(Scene(new(), new())))));
    }

    [Fact]
    public void PierceTakesAShareOfTheArmorReductionAndNothingElse()
    {
        var armored = new Kit(HasArmor: true, Reduction: .2m); // Raridade 4 leva a redução a 27%.
        var plain = Hurt(Swing(Scene(new(), armored))); var pierced = Hurt(Swing(Scene(new(Weapon: Perk(PerkEffect.MitigationPierce, .5m)), armored)));
        var bare = Hurt(Swing(Scene(new(), new())));
        Near(bare * .73m, plain); Near(bare * .865m, pierced); Assert.True(pierced > plain);
        Assert.Equal(bare, Hurt(Swing(Scene(new(Weapon: Perk(PerkEffect.MitigationPierce, .5m)), new()))));
    }

    [Fact]
    public void StrikeAfterMoveNeedsTheDistanceAndIsTheFirstOfTheTurn()
    {
        var kit = new Kit(Weapon: Perk(PerkEffect.StrikeAfterMove, 2, 3), Reach: 9);
        decimal Total(CampaignState s) => Last(Swing(s)).AttackTotal!.Value;
        CampaignState Moved(decimal x) => Walk(Scene(kit, new()), -x);
        Assert.Equal(2, Total(Moved(3)) - Total(Moved(2)));
        var second = Swing(Walk(Swing(Scene(kit with { TwoWeapons = true }, new()), attack: "stab"), -3));
        Assert.Equal(Total(Moved(2)), Last(second).AttackTotal);
    }

    [Fact]
    public void FreshImpactSkipsCriticalsAndAnAlreadyWoundedTarget()
    {
        var kit = new Kit(Weapon: Perk(PerkEffect.FreshImpact, .5m)); var plain = Hurt(Swing(Scene(new(), new())));
        var s = Swing(Scene(kit, new())); Near(Numbers.Floor(plain * 1.5m), Hurt(s));
        Assert.Equal(Hurt(Swing(Scene(new(), new()), natural: 20)), Hurt(Swing(Scene(kit, new()), natural: 20)));
        Assert.Equal("perk_used", Encounter(s).Events!.Single(e => e.Kind == "perk_used").Kind);
    }

    [Fact]
    public void KineticChargesBuildOncePerRoundAndResetOnAnotherTarget()
    {
        var kit = new Kit(Weapon: Perk(PerkEffect.KineticCharges, .5m, 2)); var plain = Hurt(Swing(Scene(new(), new())));
        var one = Swing(Scene(kit, new())); Assert.Equal(1, P(one, A).Perks!.Charge!.Count);
        var two = Swing(Round(one)); Assert.Equal(plain, Hurt(two)); Assert.Equal(2, P(two, A).Perks!.Charge!.Count);
        var three = Swing(Round(two)); Near(Numbers.Floor(plain * 1.5m), Hurt(three)); Assert.Equal(1, P(three, A).Perks!.Charge!.Count);
        var other = Scene(kit, new(), c: new()); other = Swing(Round(Swing(other)), target: C); Assert.Equal((C, 1), (P(other, A).Perks!.Charge!.TargetId, P(other, A).Perks!.Charge!.Count));
        Assert.Equal(1, P(Swing(Round(one), natural: 1), A).Perks!.Charge!.Count);
    }

    [Fact]
    public void FlankedCriticalIsDeclaredAndNeedsAWoundedFlankedTarget()
    {
        var s = Scene(new(Weapon: Perk(PerkEffect.FlankedCritical, 2)), new());
        var declared = new CombatChange(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "swing", UsePerk: true);
        Assert.True(Refuses(s, declared));
        s = Do(s, new(CombatAction.AddCondition, TargetId: B, Reason: "Flanco", Condition: new("f", PerkRules.Flanked, "mestre", Remaining: 9)));
        Assert.True(Refuses(s, declared)); // Ainda sem ferimento.
        s = Round(Swing(s, natural: 18)); Assert.False(Last(s).Critical);
        Assert.False(Last(Swing(s, natural: 18)).Critical);
        Assert.True(Last(Swing(s, natural: 18, perk: true)).Critical);
    }

    [Fact]
    public void SecondTargetCostsTheBonusActionAndNeverRepeatsTheVictim()
    {
        var s = Scene(new(Weapon: Perk(PerkEffect.SecondTarget, 1)), new(), c: new());
        Assert.True(Refuses(s, new(CombatAction.Attack, ActorId: A, TargetId: C, AttackId: "swing", UsePerk: true)));
        s = Swing(s); Assert.True(Refuses(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "swing", UsePerk: true)));
        s = Swing(s, target: C, perk: true);
        Assert.Equal(C, Last(s).TargetId); Assert.False(Encounter(s).Turn!.BonusAvailable); Assert.False(Encounter(s).Turn!.MainAvailable);
        Assert.False(P(s, A).Perks!.Strikes!.Last().Normal);
    }

    [Fact]
    public void CommittedAimSpendsTheBonusActionAndTheRemainingMovement()
    {
        var kit = new Kit(Weapon: Perk(PerkEffect.CommittedAim, 3, .5m)); var s = Scene(kit, new());
        var plain = Last(Swing(s, region: "left-arm")).AttackTotal!.Value; var aimed = Swing(s, region: "left-arm", perk: true);
        Assert.Equal(4.5m, Last(aimed).AttackTotal - plain); // +3 e metade dos −3 do golpe direcionado.
        Assert.False(Encounter(aimed).Turn!.BonusAvailable); Assert.Equal(0, CombatMovement.Remaining(aimed, Encounter(aimed)));
        Assert.True(Refuses(Walk(s, -1), new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "swing", UsePerk: true)));
        Assert.Equal(CombatMovement.Maximum(s, Encounter(s), A), CombatMovement.Remaining(Round(aimed), Encounter(Round(aimed))));
    }

    [Fact]
    public void PairAndAlternationRewardTheOtherWeapon()
    {
        var plain = Hurt(Swing(Scene(new(), new())));
        var pair = Scene(new(Second: Perk(PerkEffect.CalibratedPair, .5m)), new());
        Assert.Equal(plain, Hurt(Swing(pair, attack: "stab"))); Near(Numbers.Floor(plain * 1.5m), Hurt(Swing(Swing(pair), attack: "stab")));
        Assert.Equal(plain, Hurt(Swing(Swing(pair, natural: 1), attack: "stab")));
        var swap = Round(Swing(Scene(new(Second: Perk(PerkEffect.DisciplinedAlternation, 2, .5m)), new())));
        var again = Swing(swap, attack: "stab"); Near(Numbers.Floor(plain * 1.5m), Hurt(again));
        Assert.Equal(2, Last(again).AttackTotal - Last(Swing(swap)).AttackTotal);
        Assert.Equal(1, Last(Swing(Scene(new(Weapon: Perk(PerkEffect.OffhandAccuracy, 1), TwoWeapons: true), new()))).AttackTotal - Last(Swing(Scene(new(Weapon: Perk(PerkEffect.OffhandAccuracy, 1)), new()))).AttackTotal);
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(4, 1.5)]
    public void MartialAdaptationWaitsForTheFourthRank(int rank, double factor)
    {
        var plain = Hurt(Swing(Scene(new(Family: "polearms", Rank: rank), new()), rank: rank));
        Near(Numbers.Floor(plain * (decimal)factor), Hurt(Swing(Scene(new(Weapon: Perk(PerkEffect.MartialAdaptation, .5m), Family: "polearms", Rank: rank), new()), rank: rank)));
    }

    [Fact]
    public void ContainmentShortensOnlyTheNextNormalTurn()
    {
        var s = Swing(Scene(new(Weapon: Perk(PerkEffect.ContainmentStrike, 2)), new())); var normal = CombatMovement.Maximum(s, Encounter(s), B);
        s = Pass(s); Assert.Equal(normal - 2, CombatMovement.Remaining(s, Encounter(s)));
        s = Pass(Pass(s)); Assert.Equal(normal, CombatMovement.Remaining(s, Encounter(s)));
    }

    [Theory]
    [InlineData(DefenseChoice.Block, 2)]
    [InlineData(DefenseChoice.Dodge, 0)]
    public void SafeAngleHelpsOnlyTheBlock(DefenseChoice defense, decimal bonus)
    {
        var values = new DefenseValues(10, 10, 10, 10); var s = Scene(new(), new(Shield: Perk(PerkEffect.SafeAngle, 2, kind: ItemKind.Shield)));
        var session = new CombatSession(s, Encounter(s), Guid.NewGuid(), null); var seen = PerkRules.Defend(session, B, defense, values);
        Assert.Equal(bonus, seen.Block - 10 + seen.Dodge - 10); Assert.Equal(10, seen.Passive);
        if (bonus > 0) Assert.Equal(values, PerkRules.Defend(session, B, defense, values)); // Uma vez por rodada.
    }

    [Fact]
    public void AbsorptionLearnsTheFormAndNeverHelpsAgainstTheBlowThatTaughtIt()
    {
        var plain = Hurt(Swing(Scene(new(), new(HasArmor: true)))); var kit = new Kit(Armor: Perk(PerkEffect.AdaptiveAbsorption, .5m, kind: ItemKind.Armor));
        var s = Swing(Scene(new(TwoWeapons: true), kit)); Assert.Equal(plain, Hurt(s));
        Assert.Equal(Numbers.Floor(plain * .5m), Hurt(Swing(s, attack: "stab"))); Assert.Equal(Numbers.Floor(plain * .5m), Hurt(Swing(Round(s))));
        var blunt = Swing(Scene(new(TwoWeapons: true), kit), natural: 15); blunt = Round(Round(blunt)); Assert.Equal(plain, Hurt(Swing(blunt)));
    }

    [Fact]
    public void BluntPaddingNeedsBluntAndAnArmorThatActuallyReduced()
    {
        var perk = Perk(PerkEffect.BluntPadding, .5m, kind: ItemKind.Armor);
        decimal Of(PhysicalForm form, decimal reduction, bool with) => Hurt(Swing(Scene(new(Form: form), new(HasArmor: true, Armor: with ? perk : null, Reduction: reduction))));
        Near(Numbers.Floor(Of(PhysicalForm.Blunt, .2m, false) * .5m), Of(PhysicalForm.Blunt, .2m, true));
        Assert.Equal(Of(PhysicalForm.Slashing, .2m, false), Of(PhysicalForm.Slashing, .2m, true)); Assert.Equal(Of(PhysicalForm.Blunt, 0, false), Of(PhysicalForm.Blunt, 0, true));
    }

    [Theory]
    [InlineData(20, 1)] // Bloqueio segurou.
    [InlineData(21, 0)]
    [InlineData(23, 0)]
    [InlineData(24, 2)]
    public void DeflectionCoversANarrowMissAndLayersCoverASuccess(decimal total, int which)
    {
        // which: 0 deflexão, 1 camadas, 2 nenhum dos dois.
        var s = Scene(new(), new(Armor: Perk(PerkEffect.LayeredDefense, .12m, kind: ItemKind.Armor), Shield: Perk(PerkEffect.EmergencyDeflection, .2m, 3, ItemKind.Shield), Reduction: .2m));
        var session = new CombatSession(s, Encounter(s), Guid.NewGuid(), null); var attack = P(s, A).Profile.Attacks[0];
        MitigationPolicy[] Of(DefenseChoice defense) => PerkRules.Residual(session, B, attack, ItemMechanicsRules.Armor(s, B, "barmor"), defense, total, 20);
        Assert.Empty(Of(DefenseChoice.Dodge));
        Assert.Equal(which switch { 0 => [.2m], 1 => [.12m], _ => Array.Empty<decimal>() }, Of(DefenseChoice.Block).Select(p => p.Reduction));
        Assert.Empty(Of(DefenseChoice.Block)); // Uma vez por rodada.
    }

    [Fact]
    public void SuccessfulBlockSparesTheShieldAndArmsTheReply()
    {
        decimal Left(CampaignState n) => 1000 - n.Assets!.Items!.Single(i => i.Id == "bshield").Integrity;
        var plain = Swing(Scene(new(), new(HasShield: true)), defense: DefenseChoice.Block, natural: 2);
        var spared = Swing(Scene(new(), new(Shield: Perk(PerkEffect.SharedBlockWear, .5m, kind: ItemKind.Shield))), defense: DefenseChoice.Block, natural: 2);
        Assert.Equal(Left(plain) / 2, Left(spared));
        var guard = Pass(Swing(Scene(new(), new(Shield: Perk(PerkEffect.JointGuard, 3, kind: ItemKind.Shield))), defense: DefenseChoice.Block, natural: 2));
        var first = Swing(guard, B); Assert.Equal(3, Last(first).AttackTotal - Last(Swing(Pass(plain), B)).AttackTotal);
        Assert.Empty(P(first, B).Perks!.Boosts ?? []); Assert.Empty(P(Pass(guard), B).Perks!.Boosts ?? []); // Gasto no ataque, ou perdido no fim do turno.
    }

    [Fact]
    public void ParryReplyInitiativeSpinAndBleedingUseTheirOwnTriggers()
    {
        DiceRoll[] rolls = [new(20, 1), new(20, 15), new(10, 5)];
        CombatEvent Counter(Kit b)
        {
            var s = Do(Pass(Do(Pass(Scene(new(), b)), new(CombatAction.Stance, ActorId: B))), new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "swing"));
            return Last(Do(s, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Parry, PhysicalRolls: rolls)), "counter_attack");
        }
        Near(Counter(new(HasShield: true)).Damage!.Final * 1.5m, Counter(new(Weapon: Perk(PerkEffect.DuelCounter, .5m), HasShield: true)).Damage!.Final);

        var alert = Scene(new(Accessory: Perk(PerkEffect.Initiative, 2, kind: ItemKind.Accessory)), new()); Assert.Equal(2, P(alert, A).Initiative - P(Scene(new(), new()), A).Initiative);

        var values = new DefenseValues(10, 10, 10, 10); var spin = new Kit(Accessory: Perk(PerkEffect.SteadySpin, 2, 3, ItemKind.Accessory));
        decimal Dodge(decimal metres) { var s = Pass(Walk(Scene(spin, new()), -metres)); return PerkRules.Defend(new(s, Encounter(s), Guid.NewGuid(), null), A, DefenseChoice.Dodge, values).Dodge; }
        Assert.Equal((12m, 10m), (Dodge(3), Dodge(2)));

        CombatEvent Tick(Kit a) => Last(Pass(Do(Scene(a, new()), new(CombatAction.AddCondition, TargetId: A, Reason: "Ferida", Condition: new("b", "bleeding", "mestre", Remaining: 3, PeriodicHpFraction: .1m)))), "condition_tick");
        Near(Tick(new()).Effective * .5m, Tick(new(Accessory: Perk(PerkEffect.BleedingCompression, .5m, kind: ItemKind.Accessory))).Effective);
    }

    [Fact]
    public void WearPerksReduceWearAndTheBreakingPointHoldsOnce()
    {
        decimal Left(CampaignState s, string id) => s.Assets!.Items!.Single(i => i.Id == id).Integrity;
        var plain = 1000 - Left(Swing(Scene(new(), new(HasArmor: true))), "barmor");
        Assert.Equal(plain * .8m, 1000 - Left(Swing(Scene(new(), new(Armor: Perk(PerkEffect.DefensiveWear, .2m, kind: ItemKind.Armor)))), "barmor"));
        var perk = Perk(PerkEffect.BreakingPoint, 1, kind: ItemKind.Armor);
        // Sobra menos do que o golpe desgasta: a peça fica com exatamente 1, e só desta vez.
        CampaignState Worn(CampaignState n, decimal integrity) => n with { Characters = [.. n.Characters.Select(c => c with { Sheet = c.Sheet! with { Level = 4 } })], Assets = n.Assets! with { Items = n.Assets.Items!.Select(i => i.Id == "barmor" ? i with { Integrity = integrity } : i).ToArray() } };
        var held = Swing(Worn(Scene(new(), new(Armor: perk)), 3)); var piece = held.Assets!.Items!.Single(i => i.Id == "barmor");
        Assert.Equal((1m, true), (piece.Integrity, piece.PerkSpent)); Assert.NotEqual(true, piece.Destroyed);
        var broken = Swing(Round(Worn(held, 3))); Assert.True(broken.Assets!.Items!.Single(i => i.Id == "barmor").Destroyed);
        bool Spent(decimal repair) => AssetEngine.Apply(held, Guid.NewGuid(), new(AssetAction.RepairItem, Id: "barmor", Amount: repair, Reason: "Reparo")).Value!.Assets!.Items!.Single(i => i.Id == "barmor").PerkSpent;
        Assert.True(Spent(499)); Assert.False(Spent(500));
    }

    [Fact]
    public void MovementPerksAddMetresOnceEvenWithADash()
    {
        var plain = Scene(new(HasArmor: true, ArmorPenalty: 3), new()); var baseline = CombatMovement.Remaining(plain, Encounter(plain));
        decimal With(Kit kit, bool dash = false) { var s = Scene(kit, new()); if (dash) s = Do(s, new(CombatAction.Dash, ActorId: A)); return CombatMovement.Remaining(s, Encounter(s)); }
        var stride = new Kit(HasArmor: true, ArmorPenalty: 3, Accessory: Perk(PerkEffect.ExtraMovement, 2, kind: ItemKind.Accessory));
        Assert.Equal(baseline + 2, With(stride)); Assert.Equal(baseline * 2 + 2, With(stride, true));
        Assert.Equal(baseline + 1, With(new(ArmorPenalty: 3, Armor: Perk(PerkEffect.PenaltyRelief, 1, kind: ItemKind.Armor))));
        var sprint = Scene(new(Accessory: Perk(PerkEffect.AssistedSprint, .5m, kind: ItemKind.Accessory)), new()); var full = CombatMovement.Remaining(sprint, Encounter(sprint));
        var used = Use(sprint, "acharm"); Assert.Equal(full * 1.5m, CombatMovement.Remaining(used, Encounter(used))); Assert.False(Encounter(used).Turn!.BonusAvailable);
        Assert.True(Refuses(Walk(sprint, -1), new(CombatAction.ActivatePerk, ActorId: A, ItemId: "acharm")));
    }

    [Fact]
    public void ReactiveBoostsAreSpentOnTheChosenDefenseAndStancesLast()
    {
        var s = Scene(new(Accessory: Perk(PerkEffect.PreparedResponse, 3, kind: ItemKind.Accessory)), new());
        Assert.Equal("invalid_combat_defense", CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.ActivatePerk, ActorId: A, ItemId: "acharm")).Error);
        s = Use(s, "acharm", choice: DefenseChoice.Block); var values = new DefenseValues(10, 10, 10, 10); var session = new CombatSession(s, Encounter(s), Guid.NewGuid(), null);
        Assert.Equal(10, PerkRules.Defend(session, A, DefenseChoice.Dodge, values).Dodge); Assert.Equal(13, PerkRules.Defend(session, A, DefenseChoice.Block, values).Block); Assert.Equal(10, PerkRules.Defend(session, A, DefenseChoice.Block, values).Block);

        var stance = Walk(Scene(new(Accessory: Perk(PerkEffect.DynamicStance, 3, 3, kind: ItemKind.Accessory)), new()), -3);
        stance = Use(stance, "acharm"); session = new(stance, Encounter(stance), Guid.NewGuid(), null);
        Assert.Equal(13, PerkRules.Defend(session, A, DefenseChoice.Dodge, values).Dodge); Assert.Equal(13, PerkRules.Defend(session, A, DefenseChoice.Dodge, values).Dodge);
        var gone = stance with { Assets = stance.Assets! with { Items = stance.Assets.Items!.Select(i => i.Id == "acharm" ? i with { Position = "chão" } : i).ToArray() } };
        Assert.Equal(10, PerkRules.Defend(new(gone, Encounter(gone), Guid.NewGuid(), null), A, DefenseChoice.Dodge, values).Dodge);
        Assert.Empty(P(Round(stance), A).Perks!.Boosts ?? []);
    }

    [Fact]
    public void AllySupportNeedsTheSameTeamAndMarksOnlyTheStruckEnemy()
    {
        var signal = new Kit(Accessory: Perk(PerkEffect.OpeningSignal, 2, kind: ItemKind.Accessory), Team: "azul");
        var s = Scene(signal, new(), c: new(Team: "azul")); Assert.True(Refuses(s, new(CombatAction.ActivatePerk, ActorId: A, ItemId: "acharm", TargetId: C)));
        s = Swing(s); Assert.Equal("invalid_combat_target", CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.ActivatePerk, ActorId: A, ItemId: "acharm", TargetId: B)).Error);
        var marked = Pass(Use(s, "acharm", C)); var control = Pass(s);
        Assert.Equal(2, Last(Swing(marked, C, B)).AttackTotal - Last(Swing(control, C, B)).AttackTotal);
        Assert.Equal(Last(Swing(control, C, A)).AttackTotal, Last(Swing(marked, C, A)).AttackTotal);
        var orders = Scene(new(Accessory: Perk(PerkEffect.RetreatProtocol, 3, kind: ItemKind.Accessory), Team: "azul"), new(), c: new(Team: "azul")); var normal = CombatMovement.Maximum(orders, Encounter(orders), C);
        orders = Pass(Use(orders, "acharm", C)); Assert.Equal(normal + 3, CombatMovement.Remaining(orders, Encounter(orders)));
    }

    [Fact]
    public void ManeuverPerksChangeOnlyTheTestTheyName()
    {
        CampaignState Try(Kit a, Kit b, ManeuverKind kind, bool perk = false, bool anchor = false, CampaignState? from = null)
        {
            var s = Do(from ?? Scene(a, b), new(CombatAction.Maneuver, ActorId: A, TargetId: B, Maneuver: kind, UsePerk: perk, Destination: kind == ManeuverKind.Push ? new(2) : null));
            return Do(s, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Strength, UsePerk: anchor, PhysicalRolls: [new(20, 10), new(20, 8)]));
        }
        var lever = new Kit(Weapon: Perk(PerkEffect.LeverageManeuver, 2)); var plain = Last(Try(new(), new(), ManeuverKind.Trip), "maneuver");
        Assert.Equal(2, Last(Try(lever, new(), ManeuverKind.Trip), "maneuver").AttackTotal - plain.AttackTotal); Assert.Equal(plain.AttackTotal, Last(Try(lever, new(), ManeuverKind.Grapple), "maneuver").AttackTotal);
        Assert.True(plain.Hit);
        var anchor = new Kit(Shield: Perk(PerkEffect.ImpactAnchor, 5, kind: ItemKind.Shield)); var held = Try(new(), anchor, ManeuverKind.Trip, anchor: true);
        Assert.False(Last(held, "maneuver").Hit); Assert.Equal(1, P(held, B).ReactionsUsed); Assert.True(Last(Try(new(), anchor, ManeuverKind.Trip), "maneuver").Hit);
        var grip = new Kit(Weapon: Perk(PerkEffect.SecureGrip, 3)); var disarm = Do(Scene(new(), grip), new(CombatAction.Maneuver, ActorId: A, TargetId: B, Maneuver: ManeuverKind.Disarm));
        disarm = Do(disarm, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Precision, PhysicalRolls: [new(20, 10), new(20, 8)])); Assert.False(Last(disarm, "maneuver").Hit);
        var shove = new Kit(Weapon: Perk(PerkEffect.DistanceControl, 2)); Assert.True(Refuses(Scene(shove, new()), new(CombatAction.Maneuver, ActorId: A, TargetId: B, Maneuver: ManeuverKind.Push, Destination: new(2), UsePerk: true)));
        var pushed = Try(shove, new(), ManeuverKind.Push, perk: true, from: Swing(Scene(shove, new()))); Assert.True(Last(pushed, "maneuver").Hit); Assert.False(Encounter(pushed).Turn!.BonusAvailable);
        var inertia = Try(new(Accessory: Perk(PerkEffect.PreservedInertia, 3, kind: ItemKind.Accessory)), new(), ManeuverKind.Trip); Assert.Equal(3, Encounter(inertia).Turn!.PerkMovement);
    }

    [Fact]
    public void AStoredOrBrokenPieceGivesNothingAndCopiesDoNotStack()
    {
        var perk = Perk(PerkEffect.ExtraMovement, 2, kind: ItemKind.Accessory); var s = Scene(new(Accessory: perk), new()); var with = CombatMovement.Remaining(s, Encounter(s));
        CampaignState Change(Func<ItemInstance, ItemInstance[]> f) => s with { Assets = s.Assets! with { Items = s.Assets.Items!.SelectMany(i => i.Id == "acharm" ? f(i) : [i]).ToArray() } };
        decimal Of(CampaignState n) => CombatMovement.Remaining(n, Encounter(n));
        Assert.Equal(with - 2, Of(Change(i => [i with { Position = "mochila" }]))); Assert.Equal(with - 2, Of(Change(i => [i with { Integrity = 0, Destroyed = true }])));
        Assert.Equal(with, Of(Change(i => [i, i with { Id = "copy" }]))); Assert.Equal(with - 2, Of(Change(i => [i with { OwnerCharacterId = B }])));
    }

    [Fact]
    public void RecoveryPerksRaiseTheTreatmentOnceAndTheCircuitWaitsForRest()
    {
        var heal = new CombatHeal("h", "Curativo", "fixture", 100);
        var s = Scene(new(Accessory: Perk(PerkEffect.TreatmentBonus, .1m, kind: ItemKind.Accessory)), new()); var session = new CombatSession(s, Encounter(s), Guid.NewGuid(), null);
        Assert.Equal(110, PerkRules.Treatment(session, A, heal)); Assert.Equal(100, PerkRules.Treatment(session, A, heal)); Assert.Equal(100, PerkRules.Treatment(session, B, heal));
        var circuit = Scene(new(Accessory: Perk(PerkEffect.RecoveryCircuit, .25m, kind: ItemKind.Accessory)), new()); Assert.True(Refuses(circuit, new(CombatAction.ActivatePerk, ActorId: A, ItemId: "acharm")));
        circuit = Use(Pass(Swing(Pass(circuit), B, A)), "acharm"); session = new(circuit, Encounter(circuit), Guid.NewGuid(), null);
        Assert.Equal(125, PerkRules.Treatment(session, A, heal)); Assert.Equal(100, PerkRules.Treatment(session, A, heal));
        Assert.True(Refuses(Round(circuit), new(CombatAction.ActivatePerk, ActorId: A, ItemId: "acharm")));
    }

    [Fact]
    public void ScreenOffersOnlyWhatCanBeUsedNow()
    {
        var s = Scene(new(Accessory: Perk(PerkEffect.Contingency, 2, kind: ItemKind.Accessory), Weapon: Perk(PerkEffect.CommittedAim, 3, .5m)), new());
        var option = Assert.Single(PerkRules.Options(s, Encounter(s), A)); Assert.Equal((CombatCost.Free, true, false), (option.Cost, option.OffersAccuracy, option.NeedsAlly));
        Assert.Equal(["swing"], PerkRules.Declarable(s, P(s, A).Profile)); Assert.Empty(PerkRules.Options(s, Encounter(s), B));
        var used = Use(s, "acharm"); Assert.Empty(PerkRules.Options(used, Encounter(used), A)); Assert.Equal(2, Last(Swing(used)).AttackTotal - Last(Swing(s)).AttackTotal);
        var late = Round(s); Assert.Empty(PerkRules.Options(late, Encounter(late), A));
    }
}
