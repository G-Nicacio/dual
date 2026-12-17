using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class RacialAscensionClockTests
{
    private static CampaignState Marked(bool active = true)
    {
        var s = Setup();
        var sheet = Character(s, A) with
        {
            RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Conflict, "fixture"),
            AscensionUsage = new(0),
            ConventionalAscensionActive = true
        };
        sheet = AscensionBudgetRules.RecordActiveRound(sheet, Encounter(s).Id, 1).Value!;
        if (!active) sheet = AscensionBudgetRules.EndConventionalAscension(sheet).Value!;
        return s with { Characters = s.Characters.Select(c => c.Id == A ? c with { Sheet = sheet } : c).ToList() };
    }

    [Fact]
    public void GlobalBoundaryDebitsAndCarriesActiveFormButNotExtraTurn()
    {
        var s = Marked();
        s = Do(s, new(CombatAction.ExtraTurn, TargetId: A));
        s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        Assert.True(Encounter(s).Turn!.Extra);
        s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        Assert.Equal(0, Character(s, A).AscensionUsage!.SpentRounds);
        for (var round = 1; round <= 3; round++)
        {
            if (round > 1) s = Do(s, new(CombatAction.EndTurn, ActorId: A));
            s = Do(s, new(CombatAction.EndTurn, ActorId: B));
            var sheet = Character(s, A);
            Assert.Equal(round, sheet.AscensionUsage!.SpentRounds);
            Assert.Equal(round + 1, Encounter(s).Round);
            Assert.Equal(round < 3, sheet.ConventionalAscensionActive);
            Assert.Equal(round < 3 ? new AscensionRoundUse(Encounter(s).Id, round + 1) : new AscensionRoundUse(Encounter(s).Id, round, true), sheet.AscensionRound);
        }
    }

    [Fact]
    public void PausedBoundaryDoesNotDebitUntilContinuedEvenWhenFormAlreadyEnded()
    {
        var s = Marked(false);
        s = ResourceEngine.Apply(s, Guid.NewGuid(), A, new(ResourceAction.RegisterTimedEffect, Effect: new("decision", A, TimedEffectKind.Decision, 5, Dangerous: true, Source: "fixture"), Reason: "Fixture")).Value!;
        s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        s = Do(s, new(CombatAction.EndTurn, ActorId: B));
        Assert.True(Encounter(s).RoundDue);
        Assert.Equal(0, Character(s, A).AscensionUsage!.SpentRounds);
        s = ResourceEngine.Apply(s, Guid.NewGuid(), null, new(ResourceAction.ResolveDecision, EffectId: "decision", Approve: true, Reason: "Fixture")).Value!;
        s = Do(s, new(CombatAction.ContinueRound));
        Assert.Equal(1, Character(s, A).AscensionUsage!.SpentRounds);
        Assert.True(Character(s, A).AscensionRound!.Debited);
        s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        s = Do(s, new(CombatAction.EndTurn, ActorId: B));
        Assert.Equal(1, Character(s, A).AscensionUsage!.SpentRounds);
    }

    [Fact]
    public void UnconfirmedBoundaryDoesNotInventDebitOrMutateOriginal()
    {
        var s = Marked();
        s = s with { Characters = s.Characters.Select(c => c.Id == A ? c with { Sheet = c.Sheet! with { AscensionRound = null } } : c).ToList() };
        s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        var frozen = JsonSerializer.Serialize(s);
        Assert.Equal("ascension_round_not_recorded", CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.EndTurn, ActorId: B)).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(s));
    }
}
