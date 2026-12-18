using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed partial class HartowanieLifecycleTests
{
    private static HartowanieActive? Stored(CampaignState state) => Encounter(state).Participants.Single(p => p.Profile.CharacterId == A).Hartowanie;

    private static CampaignState ActivateStored(CampaignState state)
    {
        var candidate = HartowanieCombatRules.Activate(state, state.Revision, Encounter(state).Id, A, Pin);
        Assert.True(candidate.IsSuccess, candidate.Error);
        return candidate.Value!;
    }

    private static CampaignState EndRound(CampaignState state)
    {
        state = Do(state, new(CombatAction.EndTurn, ActorId: A));
        return Do(state, new(CombatAction.EndTurn, ActorId: B));
    }

    [Fact]
    public void StoredHartowanieRoundTripsAndChargesOnRealGlobalBoundaryNotExtraTurn()
    {
        var state = Ready();
        var original = JsonSerializer.Serialize(state);
        var active = ActivateStored(state);
        Assert.Equal(original, JsonSerializer.Serialize(state));
        Assert.NotNull(Stored(active));
        Assert.False(Encounter(active).Turn!.BonusAvailable);
        Assert.Equal(750m, Character(active, A).CurrentEnergy);
        var restored = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(active))!;
        Assert.Equal(Stored(active), Stored(restored));
        restored = Do(restored, new(CombatAction.ExtraTurn, TargetId: A));
        restored = Do(restored, new(CombatAction.EndTurn, ActorId: A));
        Assert.True(Encounter(restored).Turn!.Extra);
        Assert.Equal(750m, Character(restored, A).CurrentEnergy);
        restored = EndRound(restored);
        Assert.Equal(2, Encounter(restored).Round);
        Assert.Equal(750m, Character(restored, A).CurrentEnergy);
        Assert.Equal(2, Stored(restored)!.NextDueRound);
        restored = EndRound(restored);
        Assert.Equal(3, Encounter(restored).Round);
        Assert.Equal(656m, Character(restored, A).CurrentEnergy);
        Assert.Equal(3, Stored(restored)!.NextDueRound);
        Assert.Single(Encounter(restored).Events!, e => e.Kind == "hartowanie_upkeep");
        Assert.Equal(0, (Character(restored, A).Resources!.ManifestationOverloads ?? []).Where(o => o.ManifestationId == Pin.Id).Sum(o => o.Accumulations));
    }

    [Theory]
    [InlineData(0, 40, 34)]
    [InlineData(5, 5, 0)]
    public void StoredHartowanieMitigatesRealAttackBeforeHealthButKeepsIndependentCondition(int rank, int gross, int expected)
    {
        var state = Ready(rank);
        var attack = Attack(damage: gross, bonus: 50) with
        {
            OnHitConditions = [new("fixture-condition", "prone", "fixture", Remaining: 2, Independent: true)]
        };
        state = state with
        {
            Encounters = [Encounter(state) with
            {
                Participants = Encounter(state).Participants.Select(p => p.Profile.CharacterId == B ? p with { Profile = p.Profile with { Attacks = [attack] } } : p).ToArray()
            }]
        };
        state = ActivateStored(state);
        var hp = Character(state, A).CurrentHp;
        var parcelCount = (Character(state, A).Resources!.Health!.Parcels ?? []).Length;
        state = Do(state, new(CombatAction.EndTurn, ActorId: A));
        state = Do(state, new(CombatAction.Attack, ActorId: B, TargetId: A, AttackId: attack.Id));
        state = Do(state, new(CombatAction.React, ActorId: A, Defense: DefenseChoice.None, PhysicalRolls: [new(20, 10)]));
        var evt = Assert.Single(Encounter(state).Events!, e => e.Kind == "attack");
        Assert.True(evt.Hit);
        Assert.Equal((decimal)expected, evt.Damage!.Final);
        Assert.Equal(hp - expected, Character(state, A).CurrentHp);
        Assert.Equal(parcelCount + (expected == 0 ? 0 : 1), (Character(state, A).Resources!.Health!.Parcels ?? []).Length);
        Assert.Contains(Encounter(state).Participants.Single(p => p.Profile.CharacterId == A).Conditions!, c => c.DefinitionId == "prone");
        Assert.Empty(Encounter(state).Participants.Single(p => p.Profile.CharacterId == A).Profile.Mitigations ?? []);
    }

    [Fact]
    public void StoredHartowanieExcludesResidualAndCannotReviveAfterConfirmedSealLoss()
    {
        var active = ActivateStored(Ready());
        Assert.Empty(HartowanieCombatRules.Mitigations(active, Encounter(active), A, false).Value!);
        Assert.Single(HartowanieCombatRules.Mitigations(active, Encounter(active), A, true).Value!);
        var sealedState = active with { Assets = active.Assets! with { CapabilitySeals = [new("seal", A, Id, "fixture", 0, 0, null)] } };
        Assert.Empty(HartowanieCombatRules.Mitigations(sealedState, Encounter(sealedState), A, true).Value!);
        var cleared = HartowanieCombatRules.Reconcile(sealedState);
        Assert.Null(Stored(cleared));
        cleared = cleared with { Assets = cleared.Assets! with { CapabilitySeals = [] } };
        Assert.Empty(HartowanieCombatRules.Mitigations(cleared, Encounter(cleared), A, true).Value!);
        Assert.Equal(750m, Character(cleared, A).CurrentEnergy);
        var unknown = WithActor(active, s => s with { RacialIdentity = null });
        Assert.Equal("hartowanie_access_requires_arbitration", HartowanieCombatRules.Mitigations(unknown, Encounter(unknown), A, true).Error);
        Assert.NotNull(Stored(HartowanieCombatRules.Reconcile(unknown)));
    }

    [Fact]
    public void StoredHartowanieEndsOnInsufficiencyVoluntaryEndAndEncounterEnd()
    {
        var active = ActivateStored(Ready());
        var next = EndRound(active);
        var poor = WithActor(next, s => s with { CurrentEnergy = 90 });
        var ended = EndRound(poor);
        Assert.Null(Stored(ended));
        Assert.Equal(90m, Character(ended, A).CurrentEnergy);
        Assert.Contains(Encounter(ended).Events!, e => e.Kind == "hartowanie_ended" && e.Message == "insufficient_energy");
        var voluntary = HartowanieCombatRules.End(next, Encounter(next).Id, A).Value!;
        Assert.Null(Stored(voluntary));
        Assert.Equal(750m, Character(EndRound(voluntary), A).CurrentEnergy);
        var closed = Do(active, new(CombatAction.End));
        Assert.True(Encounter(closed).Ended);
        Assert.Null(Stored(closed));
    }

    [Fact]
    public void StoredHartowanieCompetingMaintenanceAtSameBoundaryIsNotSilentlyPrioritized()
    {
        var next = EndRound(ActivateStored(Ready()));
        var state = Do(next, new(CombatAction.EndTurn, ActorId: A));
        state = state with
        {
            Timeline = state.Timeline! with
            {
                Effects = [new("another", A, TimedEffectKind.Maintenance, 30, NextMaintenanceAt: 20, PolicyId: UpkeepId, Source: "fixture")]
            }
        };
        var before = JsonSerializer.Serialize(state);
        var rejected = CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.EndTurn, ActorId: B));
        Assert.Equal("hartowanie_boundary_requires_arbitration", rejected.Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void StoredHartowanieDoesNotEnterPlayerProjectionAndRejectsDuplicateProfilePolicy()
    {
        var state = Ready();
        var gm = Guid.NewGuid(); var player = Guid.NewGuid();
        state = state with { Members = [new(gm, CampaignRole.GameMaster), new(player, CampaignRole.Player)], Access = [new(A, player, true)] };
        var active = EndRound(EndRound(ActivateStored(state)));
        Assert.NotNull(CombatProjection.Project(active, gm).Single().Private!.Participants.Single(p => p.Profile.CharacterId == A).Hartowanie);
        var view = CombatProjection.Project(active, player).Single();
        Assert.Null(view.Private);
        Assert.DoesNotContain("hartowanie_upkeep", JsonSerializer.Serialize(view));
        Assert.DoesNotContain(Pin.Id, JsonSerializer.Serialize(view));
        var profile = Encounter(state).Participants.Single(p => p.Profile.CharacterId == A).Profile;
        var duplicate = state with { Encounters = [Encounter(state) with { Participants = Encounter(state).Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = profile with { Mitigations = [new(Pin.Id, "fixture", Reduction: .4m)] } } : p).ToArray() }] };
        Assert.Equal("hartowanie_duplicate_protection", HartowanieCombatRules.Activate(duplicate, duplicate.Revision, Encounter(duplicate).Id, A, Pin).Error);
    }
}
