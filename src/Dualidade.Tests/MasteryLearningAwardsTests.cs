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
}
