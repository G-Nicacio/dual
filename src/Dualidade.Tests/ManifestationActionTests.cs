using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class ManifestationActionTests
{
    private static readonly Guid A = CombatEngineTests.A, B = CombatEngineTests.B;
    private static CampaignState Setup()
    {
        var state = CombatEngineTests.Setup();
        var sheet = CombatEngineTests.Character(state, A);
        return state with { Characters = state.Characters.Select(c => c.Id == A ? c with { Sheet = sheet with { Resources = sheet.Resources! with { PassiveWindowRound = 0, ActedThisRound = false } } } : c).ToList() };
    }
    private static CampaignState WithEncounter(CampaignState state, Encounter encounter) => state with { Encounters = [encounter] };
    private static Result<CampaignState> Prepare(CampaignState state, CombatCost cost = CombatCost.Main, bool requiresBody = true, bool requiresSpeech = false) =>
        CombatActionRules.PrepareTurnAction(state, state.Revision, CombatEngineTests.Encounter(state).Id, A, cost, requiresBody, requiresSpeech);
    private static void Reject(CampaignState state, string error, CombatCost cost = CombatCost.Main, bool requiresBody = true, bool requiresSpeech = false)
    {
        var snapshot = JsonSerializer.Serialize(state);
        var result = Prepare(state, cost, requiresBody, requiresSpeech);
        Assert.Equal(error, result.Error);
        Assert.Null(result.Value);
        Assert.Equal(snapshot, JsonSerializer.Serialize(state));
    }

    [Theory]
    [InlineData(CombatCost.Main, false, true)]
    [InlineData(CombatCost.Bonus, true, false)]
    [InlineData(CombatCost.Free, true, true)]
    public void CandidateUsesSameTurnAndPassiveWindowAsCombatWithoutDrawingOrPaying(CombatCost cost, bool main, bool bonus)
    {
        var state = Setup();
        var snapshot = JsonSerializer.Serialize(state);
        var before = CombatEngineTests.Encounter(state);
        var result = Prepare(state, cost);
        Assert.True(result.IsSuccess, result.Error);
        var candidate = result.Value!;
        var after = CombatEngineTests.Encounter(candidate);
        var sheet = CombatEngineTests.Character(candidate, A);
        Assert.Equal(main, after.Turn!.MainAvailable);
        Assert.Equal(bonus, after.Turn.BonusAvailable);
        Assert.True(after.Turn.Acted);
        Assert.Equal(before.Turn!.MovementRemaining, after.Turn.MovementRemaining);
        Assert.Equal(before.RandomCursor, after.RandomCursor);
        Assert.Equal(before.Events, after.Events);
        Assert.Equal(state.Revision, candidate.Revision);
        Assert.Equal(CombatEngineTests.Character(state, A).CurrentEnergy, sheet.CurrentEnergy);
        Assert.True(sheet.Resources!.ActedThisRound);
        Assert.Null(sheet.Resources.PassiveWindowRound);
        Assert.Equal(CombatEngineTests.Character(state, B), CombatEngineTests.Character(candidate, B));
        var session = new CombatSession(state, before, Guid.NewGuid(), null);
        session.Spend(cost);
        Assert.Equal(after.Turn, session.Encounter.Turn);
        Assert.Equal(sheet, session.Sheet(A));
        Assert.Equal(snapshot, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void StaleWrongTurnInvalidCostAndSpentActionsAreRejected()
    {
        var state = Setup();
        var e = CombatEngineTests.Encounter(state);
        Assert.Equal("stale_revision", CombatActionRules.PrepareTurnAction(state, state.Revision + 1, e.Id, A, CombatCost.Main).Error);
        Assert.Equal("not_your_turn", CombatActionRules.PrepareTurnAction(state, state.Revision, e.Id, B, CombatCost.Main).Error);
        Reject(state, "invalid_combat_command", (CombatCost)999);
        var spent = Prepare(state).Value!;
        Reject(spent, "combat_action_unavailable");
        Assert.True(Prepare(spent, CombatCost.Bonus).IsSuccess);
        Reject(Prepare(state, CombatCost.Bonus).Value!, "combat_action_unavailable", CombatCost.Bonus);
    }

    [Fact]
    public void PendingResolutionPausedTableAndUnavailableEncounterAreRejected()
    {
        var state = Setup();
        var e = CombatEngineTests.Encounter(state);
        Reject(state with { Table = new(Paused: true) }, "session_paused");
        Reject(WithEncounter(state, e with { Ended = true }), "encounter_unavailable");
        Reject(WithEncounter(state, e with { Pending = new(new("test", A, B), B, "attack") }), "combat_resolution_pending");
        Reject(WithEncounter(state, e with { RoundDue = true }), "combat_resolution_pending");
        Reject(state with { Timeline = new(Decision: new("test", A, 0, "fixture")) }, "combat_resolution_pending");
    }

    [Fact]
    public void BodySpeechAndActionRestrictionsUseExistingCombatRules()
    {
        var state = Setup();
        var e = CombatEngineTests.Encounter(state);
        CampaignState Restricted(ActionRestriction mask) => WithEncounter(state, e with
        {
            Participants = e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Conditions = [new("test", "test", "fixture", Restrictions: mask)] } : p).ToArray()
        });
        Reject(Restricted(ActionRestriction.Body), "combat_action_unavailable");
        Assert.True(Prepare(Restricted(ActionRestriction.Body), requiresBody: false).IsSuccess);
        Reject(Restricted(ActionRestriction.Speech), "combat_action_impossible", requiresSpeech: true);
        Assert.True(Prepare(Restricted(ActionRestriction.Speech)).IsSuccess);
        Reject(Restricted(ActionRestriction.Main), "combat_action_unavailable");
        Reject(Restricted(ActionRestriction.Bonus), "combat_action_unavailable", CombatCost.Bonus);
    }

    [Fact]
    public void DownedActorCannotPrepareAction()
    {
        var state = Setup();
        var sheet = CombatEngineTests.Character(state, A);
        var downed = sheet with { CurrentHp = 0, Resources = sheet.Resources! with { Health = sheet.Resources!.Health! with { Life = LifeState.Dying } } };
        Reject(state with { Characters = state.Characters.Select(c => c.Id == A ? c with { Sheet = downed } : c).ToList() }, "combat_action_impossible");
    }
}
