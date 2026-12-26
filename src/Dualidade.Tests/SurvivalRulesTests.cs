using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

// Parecer de 26/12/2026, seção 4: morte a 0 HP por categoria, sangramento e cura comum.
public sealed class SurvivalRulesTests
{
    internal static CampaignState Survivors(CampaignState s) => s with
    { Characters = s.Characters.Select(c => c with { Sheet = c.Sheet! with { Survival = new(SurvivalCategory.ImportantNpc) } }).ToList() };
    private static CampaignState With(CampaignState s, Guid id, Func<SheetState, SheetState> change) => s with
    { Characters = s.Characters.Select(c => c.Id == id ? c with { Sheet = change(c.Sheet!) } : c).ToList() };
    private static CampaignState Policy(CampaignState s, Guid id, SurvivalPolicy? policy) => With(s, id, sheet => sheet with { Survival = policy });
    private static LifeState Life(CampaignState s, Guid id) => Character(s, id).Resources!.Health!.Life;
    private static CampaignState Reload(CampaignState s) => JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(s))!;
    private static CampaignState Lethal(CampaignState s, decimal damage = 9999)
    {
        s = Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        return Do(s, new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 15)]));
    }
    private static CampaignState Duel() => Setup(pa: Profile(A, Attack(damage: 9999, bonus: 100)));

    [Theory]
    [InlineData(SurvivalCategory.Player, true)]
    [InlineData(SurvivalCategory.Boss, true)]
    [InlineData(SurvivalCategory.ImportantNpc, true)]
    [InlineData(SurvivalCategory.ExceptionalWill, true)]
    [InlineData(SurvivalCategory.Miniboss, false)]
    [InlineData(SurvivalCategory.CommonNpc, false)]
    [InlineData(null, false)]
    public void TheCategoryDecidesAndTheMasterOverridesItBothWays(SurvivalCategory? category, bool survives)
    {
        var s = Policy(Duel(), B, category is null ? null : new(category));
        Assert.Equal(survives, SurvivalRules.Survives(s, B));
        Assert.Equal(survives ? LifeState.Dying : LifeState.Dead, Life(Lethal(s), B));
        foreach (var choice in new[] { true, false })
        {
            var changed = SheetRules.Change(Character(s, B), new(SheetAction.SetSurvival, Reason: "Captura", Survival: new(category, choice)), true, [], null);
            Assert.True(changed.IsSuccess, changed.Error);
            var stored = Reload(With(s, B, _ => changed.Value!));
            Assert.Equal(choice ? LifeState.Dying : LifeState.Dead, Life(Lethal(stored), B));
        }
    }

    [Fact]
    public void APlayersCharacterSurvivesWithoutBeingClassifiedAndTheMastersOwnControlDoesNotCount()
    {
        Guid player = Guid.NewGuid(), master = Guid.NewGuid();
        var s = Duel() with { Members = [new(player, CampaignRole.Player), new(master, CampaignRole.GameMaster)] };
        Assert.Equal(LifeState.Dying, Life(Lethal(s with { Access = [new(B, player, true)] }), B));
        Assert.Equal(LifeState.Dead, Life(Lethal(s with { Access = [new(B, player, false)] }), B));
        Assert.Equal(LifeState.Dead, Life(Lethal(s with { Access = [new(B, master, true)] }), B));
        // Mesmo personagem de jogador obedece à escolha do mestre.
        Assert.Equal(LifeState.Dead, Life(Lethal(Policy(s with { Access = [new(B, player, true)] }, B, new(Override: false))), B));
    }

    [Fact]
    public void ExtraordinaryWillIsGrantedAndNeverReadFromTheNumber()
    {
        var s = With(Duel(), B, sheet => sheet with { Attributes = sheet.Attributes.Select(a => a.Kind == AttributeKind.Will ? a with { NaturalValue = 10_000 } : a).ToArray() });
        Assert.Equal(LifeState.Dead, Life(Lethal(s), B));
    }

    [Fact]
    public void ACommonNpcDiesOnceWithTheBlowsAuthorAndNeverRollsASave()
    {
        var before = Duel(); before = before with { Encounters = [Encounter(before) with { Score = new([], []) }] };
        var s = CombatScoreRules.Commit(before, Lethal(before)); var score = Encounter(s).Score!;
        Assert.Equal([false, true], score.Milestones.Select(m => m.Death).ToArray());
        Assert.All(score.Milestones, m => Assert.Equal(A, Assert.Single(m.Impact!).AuthorId));
        s = Do(Do(s, new(CombatAction.EndTurn, ActorId: A)), new(CombatAction.EndTurn, ActorId: B));
        Assert.DoesNotContain(Encounter(s).Events!, e => e.Kind is "death_save" or "died_at_zero");
        Assert.Equal((LifeState.Dead, 0m, 0), (Life(s, B), Character(s, B).CurrentHp!.Value, Character(s, B).Resources!.Health!.DeathFailures));
        // Dano que não chega a 0 continua sendo só dano.
        Assert.Equal(LifeState.Alive, Life(Lethal(Setup(pa: Profile(A, Attack(damage: 1, bonus: 100)))), B));
    }

    [Fact]
    public void ImmortalityAndVitalRegenerationAnswerBeforeDeath()
    {
        var immortal = With(Duel(), B, sheet => sheet with
        {
            Immortality = new(new(Guid.NewGuid(), "Momento", "Fonte", 20, true), ImmortalHeartState.IntactInBody, ImmortalSurvival.HeartDependent,
                ImmortalRegeneration.HeartDependent, true)
        });
        Assert.False(SurvivalRules.DiesAtZero(immortal, B, Character(immortal, B)));
        var destroyed = With(immortal, B, sheet => sheet with { Immortality = sheet.Immortality! with { Heart = ImmortalHeartState.Destroyed } });
        Assert.True(SurvivalRules.DiesAtZero(destroyed, B, Character(destroyed, B)));

        // Demônio comum caído ainda tem a janela de regeneração vital; recusada, morre sem testar.
        var s = Do(RegenerationTests.Ready(hp: 0), new(CombatAction.EndTurn, ActorId: A)); var window = Encounter(s).RegenerationWindow!;
        var refused = Do(s, new(CombatAction.ResolveRegeneration, ActorId: A, RegenerationWindowId: window.Id, RegenerationAccepted: false));
        Assert.Equal(LifeState.Dead, Life(refused, A)); Assert.DoesNotContain(Encounter(refused).Events!, e => e.Kind == "death_save");
        Assert.Single(Encounter(refused).Events!, e => e.Kind == "died_at_zero");
        var accepted = Do(s, new(CombatAction.ResolveRegeneration, ActorId: A, RegenerationWindowId: window.Id, RegenerationAccepted: true, Regeneration: new(100, ["wound"], [])));
        Assert.Equal(LifeState.Alive, Life(accepted, A));
    }

    [Fact]
    public void AnEncounterAlreadyRunningKeepsTheOldRuleUntilItEnds()
    {
        var s = Duel(); Assert.True(Encounter(s).ZeroHpPolicy);
        var old = s with { Encounters = [Encounter(s) with { ZeroHpPolicy = false }] };
        Assert.DoesNotContain("ZeroHpPolicy", JsonSerializer.Serialize(old));
        var fallen = Lethal(Reload(old)); Assert.Equal(LifeState.Dying, Life(fallen, B));
        fallen = Do(Do(fallen, new(CombatAction.EndTurn, ActorId: A)), new(CombatAction.EndTurn, ActorId: B));
        Assert.Contains(Encounter(fallen).Events!, e => e.Kind == "death_save");
    }

    [Fact]
    public void OnlyTheMasterClassifiesWithAReasonAndNothingElseChanges()
    {
        var sheet = SheetRules.Create(); var change = new SheetChange(SheetAction.SetSurvival, Reason: "Vilão recorrente", Survival: new(SurvivalCategory.Boss));
        Assert.Equal("forbidden", SheetRules.Change(sheet, change, false, [], null).Error);
        foreach (var bad in new[] { change with { Reason = " " }, change with { Survival = new() }, change with { Survival = new((SurvivalCategory)9) }, change with { Locked = true } })
            Assert.Equal("invalid_survival_policy", SheetRules.Change(sheet, bad, true, [], null).Error);
        Assert.Equal("invalid_command", SheetRules.Change(sheet, change with { Action = SheetAction.EditProfile }, true, [], null).Error);
        var classified = SheetRules.Change(sheet, change, true, [], null).Value!;
        Assert.Equal(sheet, classified with { Survival = null });
        Assert.DoesNotContain("Surviv", JsonSerializer.Serialize(sheet)); Assert.DoesNotContain("Surviv", JsonSerializer.Serialize(SheetRules.Project(classified, false)));
        Assert.Equal(sheet, SheetRules.Change(classified, change with { Survival = null }, true, [], null).Value);
        Guid master = Guid.NewGuid(); var s = Duel() with { Members = [new(master, CampaignRole.GameMaster)] };
        Assert.False(AccessPolicy.Project(s, master)!.Characters.Single(c => c.Id == B).Sheet!.Private!.SurvivesAtZero);
        Assert.True(AccessPolicy.Project(Policy(s, B, new(SurvivalCategory.Boss)), master)!.Characters.Single(c => c.Id == B).Sheet!.Private!.SurvivesAtZero);
    }

    [Fact]
    public void BleedingHurtsOncePerNormalTurnBeforeTheRegeneration()
    {
        ConditionInstance bleed = new("bleed", "bleeding", "Fixture", Grade: 3, Remaining: 3, TickOnExtraTurn: true);
        var s = Do(RegenerationTests.Ready(), new(CombatAction.AddCondition, TargetId: A, Condition: bleed));
        var plain = Do(RegenerationTests.Ready(), new(CombatAction.EndTurn, ActorId: A));
        s = Do(s, new(CombatAction.ExtraTurn, TargetId: A)); s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        // 500 menos 5% de 1000, depois a mesma regeneração automática de quem não sangra.
        Assert.Equal(Character(plain, A).CurrentHp - 50, Character(s, A).CurrentHp);
        var kinds = Encounter(s).Events!.Select(e => e.Kind).ToList(); Assert.True(kinds.IndexOf("condition_tick") < kinds.IndexOf("regeneration_automatic"));
        Assert.True(Encounter(s).Turn!.Extra); var hp = Character(s, A).CurrentHp;
        s = Do(s, new(CombatAction.EndTurn, ActorId: A)); Assert.Equal(hp, Character(s, A).CurrentHp);
        Assert.Single(Encounter(s).Events!, e => e.Kind == "condition_tick"); Assert.Equal(2, Encounter(s).Participants.Single(p => p.Profile.CharacterId == A).Conditions!.Single().Remaining);

        // Sangrar até 0 fecha a regeneração automática; resta a janela vital, que é uma reação legítima.
        var fatal = Do(RegenerationTests.Ready(hp: 40), new(CombatAction.AddCondition, TargetId: A, Condition: bleed)); fatal = Do(fatal, new(CombatAction.EndTurn, ActorId: A));
        Assert.Equal((LifeState.Dying, RegenerationMode.Vital), (Life(fatal, A), Encounter(fatal).RegenerationWindow!.Mode));
        Assert.DoesNotContain(Encounter(fatal).Events!, e => e.Kind == "regeneration_automatic");
    }

    [Fact]
    public void CommonHealingStartsAtTheOldestWoundItCanReach()
    {
        SheetState Hurt(HealingRestriction first = HealingRestriction.None, decimal at = 1)
        {
            var sheet = Sheet(con: 1000); sheet = sheet with { CurrentHp = SheetRules.HpMaximum(sheet) };
            // Identificadores em ordem contrária à do tempo: só o registro diz quem veio antes.
            foreach (var (id, amount, restriction) in new[] { ("z", 400m, first), ("m", 200m, HealingRestriction.None), ("a", 300m, HealingRestriction.None) })
                sheet = HealthRules.Damage(sheet, new(HealthAction.Damage, amount, Origin: id, Restrictions: restriction), id, at++ * 10).Value!;
            return sheet;
        }
        decimal[] Left(SheetState sheet) => sheet.Resources!.Health!.Parcels!.Select(p => p.Remaining).ToArray();
        Result<SheetState> Heal(SheetState sheet, decimal amount, HealingMethod method = HealingMethod.Cure, params string[]? ids) =>
            HealthRules.Apply(sheet, new(HealthAction.Heal, amount, Method: method, ParcelIds: ids), "heal", 99);
        var hurt = Hurt(); var healed = Heal(hurt, 500).Value!;
        Assert.Equal([0m, 100m, 300m], Left(healed)); Assert.Equal(hurt.CurrentHp + 500, healed.CurrentHp);
        Assert.Equal(["z", "m", "a"], healed.Resources!.Health!.Parcels!.Select(p => p.Id).ToArray());
        Assert.Equal([0m, 0m, 0m], Left(Heal(hurt, 5000).Value!)); Assert.Equal(hurt.CurrentHp + 900, Heal(hurt, 5000).Value!.CurrentHp);
        foreach (var blocked in new[] { HealingRestriction.NoCure, HealingRestriction.MasterDecision })
        {
            Assert.Equal([400m, 0m, 0m], Left(Heal(Hurt(blocked), 5000).Value!)); Assert.Equal([400m, 0m, 200m], Left(Heal(Hurt(blocked), 300).Value!));
        }
        // Mesmo instante: vale a ordem do registro.
        var together = hurt with { Resources = hurt.Resources! with { Health = hurt.Resources!.Health! with { Parcels = hurt.Resources.Health!.Parcels!.Select(p => p with { GameTime = 5 }).ToArray() } } };
        Assert.Equal([0m, 100m, 300m], Left(Heal(together, 500).Value!));
        // Escolher outra ferida, ou outra ordem, não fura a fila. Lista que dá no mesmo resultado passa.
        foreach (var chosen in new string[][] { ["a"], ["m", "z"], ["z", "a"], ["a", "m", "z"] })
            Assert.Equal("healing_oldest_first_required", Heal(hurt, 500, HealingMethod.Cure, chosen).Error);
        // Parar na primeira também seria escolher: a cura não pode sobrar com ferida seguinte ao alcance.
        Assert.Equal("healing_oldest_first_required", Heal(hurt, 500, HealingMethod.Cure, "z").Error);
        Assert.Equal([0m, 100m, 300m], Left(Heal(hurt, 500, HealingMethod.Cure, "z", "m").Value!));
        Assert.Equal([300m, 200m, 300m], Left(Heal(hurt, 100, HealingMethod.Cure, "z").Value!));
        Assert.Equal([400m, 100m, 300m], Left(Heal(Hurt(HealingRestriction.NoCure), 100, HealingMethod.Cure, "m").Value!));
        Assert.Equal("healing_oldest_first_required", Heal(Hurt(HealingRestriction.NoCure), 100, HealingMethod.Cure, "a").Error);
        Assert.Equal("healing_restricted", Heal(Hurt(HealingRestriction.NoCure), 100, HealingMethod.Cure, "z").Error);
        // Capacidade com prioridade própria continua escolhendo, e ninguém de fora consegue se declarar uma.
        Assert.Equal([400m, 200m, 200m], Left(Heal(hurt, 100, HealingMethod.Regeneration, "a").Value!));
        var own = new HealthCommand(HealthAction.Heal, 100, ParcelIds: ["a"]) { OwnAllocation = true };
        Assert.Equal([400m, 200m, 200m], Left(HealthRules.Apply(hurt, own, "heal", 99).Value!));
        Assert.DoesNotContain("OwnAllocation", System.Text.Json.JsonSerializer.Serialize(own));
        Assert.False(System.Text.Json.JsonSerializer.Deserialize<HealthCommand>("""{"Action":2,"OwnAllocation":true}""")!.OwnAllocation);
        Assert.Equal("healing_allocation_required", Heal(hurt, 100, HealingMethod.Regeneration).Error);
        Assert.Equal("healing_allocation_required", Heal(Sheet(), 100).Error);
    }
}
