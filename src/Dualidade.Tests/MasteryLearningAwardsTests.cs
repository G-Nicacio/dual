using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

// O fim do combate paga o aprendizado de quem usou a maestria; sem aptidão definida, a conta espera.
public sealed partial class CombatTalentsTests
{
    private static CampaignState Paid(CampaignState s) => s with { Encounters = [Encounter(s) with { Reward = new(MasteryLearningUnit.PercentagePoints, 10) }] };
    private static CampaignState Apt(CampaignState s, params Guid[] who) => s with { MasteryAptitudes = [.. who.Select(id => new MasteryAptitudeAssignment(s.Id, id, SheetCatalog.Masteries.Single(m => m.Id == "long-blades"), MasteryLearningAptitude.Conventional))] };
    private static decimal Learned(CampaignState s, Guid id) => Character(s, id).Masteries.SingleOrDefault(m => m.GroupId == "long-blades") is { } m ? m.Rank * 1000 + m.LearningPercent : 0;
    private static CampaignState Fight(CampaignState s) => Do(Do(Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: Encounter(s).Participants[0].Profile.Attacks[0].Id)), new(CombatAction.React, ActorId: B)), new(CombatAction.End, Reason: "Fixture"));

    [Fact]
    public void TheEndOfAFightTeachesWhoUsedTheMastery()
    {
        var done = Fight(Paid(Apt(Scene(), A, B))); Assert.True(Learned(done, A) > Learned(Scene(), A)); Assert.Equal(Learned(Scene(), B), Learned(done, B)); Assert.Null(Encounter(done).Learning);
        // Sem recompensa escrita pelo mestre não há aprendizado.
        Assert.Equal(Learned(Scene(), A), Learned(Fight(Apt(Scene(), A)), A));
        // Os dois talentos naturais somam: 15% mais 15%.
        var gifted = Fight(Paid(Apt(Learn(Scene(), A, Talent(TalentEffectKind.LearningNatural, .15m)), A))); Assert.True(Learned(gifted, A) > Learned(done, A));
    }

    [Fact]
    public void AMissingAptitudeWaitsAndIsPaidOnce()
    {
        var waiting = Fight(Paid(Scene())); Assert.Equal((A, "long-blades"), (Assert.Single(Encounter(waiting).Learning!).CharacterId, Encounter(waiting).Learning![0].MasteryId)); Assert.Equal(Learned(Scene(), A), Learned(waiting, A));
        var settled = MasteryLearningAwards.Settle(Apt(waiting, A), A, "long-blades"); Assert.Equal(Learned(Fight(Paid(Apt(Scene(), A))), A), Learned(settled, A)); Assert.Null(Encounter(settled).Learning);
        Assert.Equal(Learned(settled, A), Learned(MasteryLearningAwards.Settle(settled, A, "long-blades"), A));
    }

    private static CampaignState Gift(CampaignState s, Guid who, string mastery, MasteryLearningAptitude aptitude) => s with { MasteryAptitudes = [.. s.MasteryAptitudes ?? [], new(s.Id, who, SheetCatalog.Masteries.Concat(s.MasteryCatalog ?? []).Single(m => m.Id == mastery), aptitude)] };
    private static decimal Points(CampaignState s, Guid id, string mastery) => Character(s, id).Masteries.SingleOrDefault(m => m.GroupId == mastery) is { } m ? m.Rank * 1000 + m.LearningPercent : 0;

    // A dívida da Trwanie vem primeiro. Quem morre ao pagá-la não aprende; quem sobrevive aprende.
    [Theory]
    [InlineData(200, false, true)]
    [InlineData(2000, false, false)]
    [InlineData(2000, true, true)]
    public void TheTrwanieDebtIsSettledBeforeTheReward(decimal debt, bool survives, bool learns)
    {
        var s = TrwanieLifecycleTests.Ready(3); s = s with { MasteryCatalog = [new(TrwanieLifecycleTests.Mastery, "Trwanie sintética", false, Public: true)] };
        s = Gift(Paid(s), A, TrwanieLifecycleTests.Mastery, MasteryLearningAptitude.Conventional); if (survives) s = s with { Characters = [.. s.Characters.Select(c => c.Id == A ? c with { Sheet = c.Sheet! with { Survival = new(SurvivalCategory.Player) } } : c)] };
        s = TrwanieLifecycleTests.Activate(s); Assert.Contains(TrwanieLifecycleTests.Mastery, Encounter(s).Participants.Single(p => p.Profile.CharacterId == A).Practised!);
        s = s with { Characters = [.. s.Characters.Select(c => c.Id == A ? c with { Sheet = TrwanieTests.Hit(c.Sheet!, debt) } : c)] };
        var before = Points(s, A, TrwanieLifecycleTests.Mastery); var done = Do(s, new(CombatAction.End, Reason: "Fixture"));
        Assert.Equal(debt == 200 ? LifeState.Alive : survives ? LifeState.Dying : LifeState.Dead, Character(done, A).Resources!.Health!.Life);
        Assert.Equal(learns, Points(done, A, TrwanieLifecycleTests.Mastery) > before); Assert.Null(Encounter(done).Learning);
    }

    [Fact]
    public void DefendingTeachesTheShieldAndHittingOnesOwnTeamTeachesNothing()
    {
        string[] Used(CampaignState s, Guid id) => Encounter(s).Participants.Single(p => p.Profile.CharacterId == id).Practised ?? [];
        var blocked = Strike(Paid(Scene(shield: true)), defense: DefenseChoice.Block).State; Assert.Equal(["long-blades"], Used(blocked, A)); Assert.Equal(["shields"], Used(blocked, B));
        Assert.Empty(Used(Strike(Paid(Scene(shield: true)), defense: DefenseChoice.Dodge).State, B)); Assert.Empty(Used(Strike(Paid(Scene()), defense: DefenseChoice.Block).State, B));
        var allies = Paid(Scene(shield: true)); foreach (var id in new[] { A, B }) allies = With(allies, id, p => p with { Profile = p.Profile with { Team = "azul" } });
        var spar = Strike(allies, defense: DefenseChoice.Block).State; Assert.Empty(Used(spar, A)); Assert.Empty(Used(spar, B));
        // Sem recompensa escrita, nada é anotado.
        Assert.Null(Encounter(Strike(Scene()).State).Participants[0].Practised);
    }

    // O exemplo do CCO: 4%, 6% e 2% esperando viram 24 pontos para um prodígio, com o que valia em cada luta.
    [Fact]
    public void WhatWaitedIsPaidWithTheSheetOfEachFight()
    {
        var s = Scene(); var fought = Encounter(Do(s, new(CombatAction.End, Reason: "Fixture")));
        s = s with { Characters = [.. s.Characters.Select(c => c.Id == A ? c with { Sheet = c.Sheet! with { Masteries = [new("vox", 2, 0)] } } : c)] };
        var then = MasteryLearningAwards.Context(s, Character(s, A), "vox")!; Encounter Waiting(decimal amount) => fought with { Id = "luta-" + amount, Reward = new(MasteryLearningUnit.PercentagePoints, amount), Learning = [new(A, "vox", 1, then)] };
        s = s with { Encounters = [Waiting(4), Waiting(6), Waiting(2)] };
        // De lá para cá a pessoa ficou muito mais inteligente e aprendeu um talento de estudo.
        var changed = Learn(s, A, Talent(TalentEffectKind.LearningNatural, .15m)); changed = changed with { Characters = [.. changed.Characters.Select(c => c.Id == A ? c with { Sheet = c.Sheet! with { Attributes = [.. c.Sheet.Attributes.Select(a => a.Kind == AttributeKind.Intelligence ? a with { NaturalValue = 160 } : a)] } } : c)] };
        foreach (var state in new[] { s, changed })
        {
            var paid = MasteryLearningAwards.Settle(Gift(state, A, "vox", MasteryLearningAptitude.Prodigy), A, "vox"); Assert.Equal((2, 24m), (Character(paid, A).Masteries.Single(m => m.GroupId == "vox").Rank, Character(paid, A).Masteries.Single(m => m.GroupId == "vox").LearningPercent));
            Assert.All(paid.Encounters!, e => Assert.Null(e.Learning)); Assert.Same(paid, MasteryLearningAwards.Settle(paid, A, "vox"));
        }
        Assert.NotEqual(24m, Character(MasteryLearningAwards.Settle(Gift(changed with { Encounters = [.. changed.Encounters!.Select(e => e with { Learning = [e.Learning![0] with { Context = null }] })] }, A, "vox", MasteryLearningAptitude.Prodigy), A, "vox"), A).Masteries.Single(m => m.GroupId == "vox").LearningPercent);
    }

    private static string[] Trained(CampaignState s, Guid id) => Encounter(s).Participants.Single(p => p.Profile.CharacterId == id).Practised ?? [];

    // Quem bloqueia pelo aliado treina o próprio escudo. O aliado não fez nada, e a recompensa sai uma vez.
    [Fact]
    public void TheGuardianLearnsFromTheBlockMadeForTheAlly()
    {
        CampaignState Guarded(CampaignState s) { s = Assault(s); while (Encounter(s).Pending!.ReactorId != Ally) s = Do(s, new(CombatAction.React, ActorId: A)); s = Do(s, new(CombatAction.GuardAlly, ActorId: Ally)); while (Encounter(s).Pending is not null) s = Do(s, new(CombatAction.React, ActorId: A)); return s; }
        var s = Guarded(Paid(Learn(Trio(), Ally, Talent(TalentEffectKind.AllyBlock)))); Assert.Equal(["shields"], Trained(s, Ally)); Assert.Empty(Trained(s, A));
        var before = Points(s, Ally, "shields"); var done = Do(Gift(s, Ally, "shields", MasteryLearningAptitude.Conventional), new(CombatAction.End, Reason: "Fixture"));
        var once = MasteryLearningAwards.Learn(Gift(s, Ally, "shields", MasteryLearningAptitude.Conventional), Ally, Character(s, Ally), "shields", 10, MasteryLearningUnit.PercentagePoints, null, false).Value!.Masteries.Single(m => m.GroupId == "shields");
        Assert.True(Points(done, Ally, "shields") > before); Assert.Equal(once.Rank * 1000 + once.LearningPercent, Points(done, Ally, "shields"));
        // Oferecer-se sem que o golpe aconteça não ensina.
        var offered = Assault(Paid(Learn(Trio(), Ally, Talent(TalentEffectKind.AllyBlock)))); while (Encounter(offered).Pending!.ReactorId != Ally) offered = Do(offered, new(CombatAction.React, ActorId: A)); offered = Do(offered, new(CombatAction.GuardAlly, ActorId: Ally));
        if (Encounter(offered).Pending is not null) Assert.Empty(Trained(Do(offered, new(CombatAction.CancelPending, Reason: "Fixture")), Ally));
    }

    // A cura por manifestação treina a maestria dela, curando duas vezes ou uma.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void TheHealerLearnsTheMasteryOfTheManifestationOnce(int times)
    {
        var mending = TrwanieLifecycleTests.Definition with { Id = "mending", Name = "Cura sintética", Access = new([], MasteryId: "mending-mastery"), Targeting = new("ally") };
        var sheet = Sheet(); sheet = sheet with { CurrentEnergy = 500, Resources = sheet.Resources! with { ControlOverride = 1, Policies = [new("mend", "Cura", V, EnergyCategory.Conventional, 5, KnownToController: true, ManifestationId: "mending", Source: "fixture")] } };
        var s = Setup(a: sheet, pa: Profile(A) with { Heals = [new("cure", "Cura", "fixture", 5, EnergyPolicyIds: ["mend"]), new("bandage", "Curativo", "fixture", 5)] });
        s = Paid(s) with { MasteryCatalog = [new("mending-mastery", "Cura sintética", false, Public: true)], Assets = (s.Assets ?? new()) with { Catalog = new(Manifestations: [mending]) } };
        s = s with { Characters = [.. s.Characters.Select(c => c.Id == B ? c with { Sheet = HealthRules.Damage(c.Sheet!, new(HealthAction.Damage, 20, Origin: "fixture"), "wound", 0).Value! } : c)] };
        CampaignState Mend(CampaignState x, string id) => Do(Fresh(x), new(CombatAction.Heal, ActorId: A, TargetId: B, HealId: id, ParcelIds: ["wound"]));
        // A maestria escrita na própria cura vale primeiro, e uma que não existe é recusada ao criar o encontro.
        Assert.Equal(["martial-arts"], Trained(Mend(With(s, A, p => p with { Profile = p.Profile with { Heals = [p.Profile.Heals![0] with { MasteryId = "martial-arts" }] } }), "cure"), A));
        CombatProfile[] Healer(string mastery) => [Profile(A) with { Heals = [new("cure", "Cura", "fixture", 5, MasteryId: mastery)] }, Profile(B)]; Result<CampaignState> Create(string mastery) => CombatEngine.Apply(s with { Encounters = [] }, Guid.NewGuid(), new(CombatAction.Create, Name: "Cura", Reason: "Fixture", Profiles: Healer(mastery)), "seed");
        Assert.Equal("invalid_combat_heal", Create("nenhuma").Error); Assert.True(Create("mending-mastery").IsSuccess, Create("mending-mastery").Error);
        // Curativo sem técnica por trás não treina maestria nenhuma: nada é adivinhado.
        Assert.Empty(Trained(Mend(s, "bandage"), A));
        var healed = s; for (var i = 0; i < times; i++) healed = Mend(healed, "cure"); Assert.Equal(["mending-mastery"], Trained(healed, A)); Assert.Empty(Trained(healed, B));
        CampaignState Give(CampaignState x) => Gift(x, A, "mending-mastery", MasteryLearningAptitude.Conventional); CampaignState End(CampaignState x) => Do(x, new(CombatAction.End, Reason: "Fixture"));
        var now = Points(End(Give(healed)), A, "mending-mastery"); Assert.True(now > 0); Assert.Equal(now, Points(End(Give(Mend(s, "cure"))), A, "mending-mastery"));
        // Paga na hora ou depois, dá o mesmo, uma vez só.
        var late = MasteryLearningAwards.Settle(Give(End(healed)), A, "mending-mastery"); Assert.Equal(now, Points(late, A, "mending-mastery")); Assert.Same(late, MasteryLearningAwards.Settle(late, A, "mending-mastery"));
    }

    // Imediata ou adiada, com qualquer mudança na ficha no meio, a mesma luta paga o mesmo.
    [Fact]
    public void TheDelayedRewardEqualsTheImmediateOneEvenIfTheSheetChanges()
    {
        CampaignState Smart(CampaignState x) => x with { Characters = [.. x.Characters.Select(c => c.Id == A ? c with { Sheet = c.Sheet! with { Attributes = [.. c.Sheet.Attributes.Select(a => a.Kind == AttributeKind.Intelligence ? a with { NaturalValue = 160 } : a)], Masteries = [.. c.Sheet.Masteries.Where(m => m.GroupId == "long-blades"), new("short-blades", 5, 0), new("polearms", 4, 0)] } } : c)] };
        foreach (var unit in Enum.GetValues<MasteryLearningUnit>())
        {
            var s = Paid(Scene()); s = s with { Encounters = [Encounter(s) with { Reward = new(unit, unit == MasteryLearningUnit.RawExperience ? 500 : 10) }] };
            var now = Learned(Fight(Apt(s, A)), A); var late = MasteryLearningAwards.Settle(Apt(Smart(Fight(s)), A), A, "long-blades"); Assert.True(now > Learned(s, A)); Assert.Equal(now, Learned(late, A)); Assert.Same(late, MasteryLearningAwards.Settle(late, A, "long-blades"));
            // A mudança pesa de verdade quando vem antes da luta.
            Assert.NotEqual(now, Learned(Fight(Apt(Smart(s), A)), A));
        }
    }
}
