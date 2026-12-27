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
}
