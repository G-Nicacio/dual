using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    [Fact]
    public void ExpertRozbicieHasPersistentContactWindowAndPaysOneReactionWithoutConsumingOwnTurn()
    {
        var state = Both(KlatkaDefinition(Ready(map: true)), x: 3.6m);
        var viewer = Guid.NewGuid(); var preparedEncounter = Encounter(state);
        state = state with
        {
            Members = [new(viewer, CampaignRole.Player)],
            Access = [new(B, viewer, true)],
            Encounters = [preparedEncounter with { Participants = preparedEncounter.Participants.Select(p => p.Profile.CharacterId == B ? p with { Profile = p.Profile with { RacialCapabilities = [Pin(RacialCapabilityKind.Rozbicie)] } } : p).ToArray() }]
        };
        state = Do(state, Use(RacialCapabilityKind.Klatka, new(Pin(RacialCapabilityKind.Klatka), Destination: new(0))));
        Assert.Equal("racial-construction", Encounter(state).Pending!.Kind);
        Assert.Contains(ArenaProjection.Project(state, viewer)!.Entities, entity => entity.Id == Encounter(state).Pending!.Plan.RegionId);
        Assert.Single(RacialArsenalProjection.Project(state, Encounter(state), viewer).Structures!);
        Assert.DoesNotContain("Fixture Klatka", JsonSerializer.Serialize(AccessPolicy.Project(state, viewer)));
        state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
        var root = Assert.Single(Character(state, A).Resources!.Arsenal!.Active).EntityId;
        var command = Use(RacialCapabilityKind.Rozbicie, new(Pin(RacialCapabilityKind.Rozbicie), EntityId: root), B) with { PhysicalRolls = [new(20, 20)] };
        var preview = RacialArsenalCommands.Prepare(state, Encounter(state), command, Guid.NewGuid());
        Assert.True(preview.IsSuccess, preview.Error); Assert.True(preview.Value!.Reaction);
        var cursor = Encounter(state).RandomCursor; state = Do(state, command);
        Assert.Null(Encounter(state).Pending); Assert.Equal(A, Encounter(state).Turn!.CharacterId);
        Assert.Equal(1, Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).ReactionsUsed);
        Assert.Equal(7437, Character(state, B).CurrentEnergy); Assert.Equal(cursor + 1, Encounter(state).RandomCursor);
        Assert.Empty(Character(state, A).Resources!.Arsenal!.Active);
    }
    [Fact]
    public void ExpertPrzeskokEvadesAfterOriginalAttackAndCommitsActionWithoutUnusedRolls()
    {
        var state = Both(Ready()); state = Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        var map = Ready(map: true).Arena!;
        state = state with { Arena = map with { Instance = map.Instance! with { EncounterId = Encounter(state).Id } } };
        var command = Use(RacialCapabilityKind.Przeskok, new(Pin(RacialCapabilityKind.Przeskok), Destination: new(14)), B);
        var quote = RacialArsenalCommands.Prepare(state, Encounter(state), command, Guid.NewGuid()); Assert.True(quote.IsSuccess, quote.Error);
        var cursor = Encounter(state).RandomCursor; var hp = Character(state, B).CurrentHp;
        state = Do(state, command); Assert.True(Encounter(state).Pending!.RacialResponse!.Evaded);
        Assert.Equal(8500, Character(state, B).CurrentEnergy); Assert.Equal(0, Encounter(state).Turn!.MovementSpent);
        state = Do(state, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.None));
        Assert.Equal(cursor, Encounter(state).RandomCursor); Assert.Equal(hp, Character(state, B).CurrentHp);
        Assert.False(Encounter(state).Turn!.MainAvailable); Assert.Null(Encounter(state).Pending);
    }
    [Fact]
    public void TeleportPreviewDoesNotApplyDestinationHazardButConfirmationUsesSharedImpactOnce()
    {
        var state = Ready(map: true); var map = state.Arena!.Instance!;
        state = state with
        {
            Arena = state.Arena with
            {
                Instance = map with
                {
                    DynamicEntities = [new("hazard", "Perigo sintético", new(5), new(1, 1, 1),
            false, false, false, Trigger: new("hit", "Fixture", Damage: [new(DamageType.Physical, 40)]))]
                }
            }
        };
        var before = Character(state, A).CurrentHp;
        var command = Use(RacialCapabilityKind.Przeskok, new(Pin(RacialCapabilityKind.Przeskok), Destination: new(5)));
        var preview = RacialArsenalCommands.Prepare(state, Encounter(state), command, Guid.NewGuid()); Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(before, Character(preview.Value!.State, A).CurrentHp); Assert.False(state.Arena.Instance.DynamicEntities[0].Triggered);
        state = Do(state, command); Assert.Equal(before - 40, Character(state, A).CurrentHp); Assert.True(state.Arena!.Instance!.DynamicEntities[0].Triggered);
    }
    [Fact]
    public void AcceptanceRequiresExplicitRevisionMappingRatherThanMatchingTheDisplayName()
    {
        var state = Ready(); var original = Character(state, A);
        state = state with
        {
            Characters = state.Characters.Select(c => c.Id == A ? c with
            {
                Sheet = original with
                {
                    RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Divine, HybridStage.Acceptance, "Fixture"),
                    ConventionalAscensionActive = false,
                    AscensionUsage = new(0),
                    AcceptanceCapacities = [new("Explicit mapped flight", "Fixture", FixedReferenceCost: 0)]
                }
            } : c).ToList()
        };
        Assert.False(RacialCapabilityRules.Bind(state, Encounter(state), A, Pin(RacialCapabilityKind.Flight)).IsSuccess);
        state = state with
        {
            Assets = state.Assets! with
            {
                Catalog = state.Assets!.Catalog! with
                {
                    Manifestations = state.Assets.Catalog!.Manifestations!.Select(d => d.Targeting.Racial?.Kind == RacialCapabilityKind.Flight
            ? d with { Targeting = d.Targeting with { Racial = d.Targeting.Racial with { AcceptanceSelectionName = "Explicit mapped flight" } } } : d).ToArray()
                }
            }
        };
        Assert.True(RacialCapabilityRules.Bind(state, Encounter(state), A, Pin(RacialCapabilityKind.Flight)).IsSuccess);
        Assert.False(RacialCapabilityRules.Bind(state, Encounter(state), A, Pin(RacialCapabilityKind.Doskonalosc)).IsSuccess);
    }
    [Fact]
    public void TrwanieReceivesOnlyTwoAdditionalRoundsAndSettlesWhenAmplificationIsRemoved()
    {
        var state = TrwanieLifecycleTests.Ready(); var definition = Definition(RacialCapabilityKind.Doskonalosc);
        var sheet = Character(state, A); var donor = Character(Ready(), A); var e = Encounter(state);
        state = state with
        {
            Characters = state.Characters.Select(c => c.Id == A ? c with
            {
                Sheet = sheet with
                {
                    Masteries = [.. sheet.Masteries, new(Id(RacialCapabilityKind.Doskonalosc), 5, 0)],
                    Resources = sheet.Resources! with
                    {
                        Policies = [.. sheet.Resources!.Policies!, donor.Resources!.Policies!.Single(p => p.Id == definition.EnergyPolicyIds![0])]
                    }
                }
            } : c).ToList(),
            Assets = state.Assets! with
            {
                Catalog = state.Assets!.Catalog! with { Manifestations = [.. state.Assets.Catalog!.Manifestations!, definition] },
                Scopes = state.Assets.Scopes!.Select(s => s with { Pins = [.. s.Pins, Pin(RacialCapabilityKind.Doskonalosc)] }).ToArray()
            },
            Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with { RacialCapabilities = [Pin(RacialCapabilityKind.Doskonalosc)] } } : p).ToArray() }]
        };
        state = Do(state, Use(RacialCapabilityKind.Doskonalosc)); state = TrwanieLifecycleTests.Activate(state);
        var active = Encounter(state).Participants.Single(p => p.Profile.CharacterId == A).Trwanie!;
        Assert.Equal(active.ExpiryRound + 2, TrwanieCombatRules.EffectiveExpiry(Character(state, A), active));
        while (Encounter(state).Round <= active.ExpiryRound) state = TrwanieLifecycleTests.Round(state);
        Assert.True(Character(state, A).Resources!.Health!.Frozen);
        var dosk = Character(state, A).Resources!.Arsenal!.Active.Single();
        state = Do(state, Use(RacialCapabilityKind.Doskonalosc, new(Pin(RacialCapabilityKind.Doskonalosc), End: true, ActiveId: dosk.Id)));
        Assert.False(Character(state, A).Resources!.Health!.Frozen); Assert.Null(Encounter(state).Participants.Single(p => p.Profile.CharacterId == A).Trwanie);
    }
    [Fact]
    public void RacialScheduleCannotBeCancelledThroughGenericResourceCommand()
    {
        var state = KlatkaDefinition(Ready(map: true));
        state = Do(state, Use(RacialCapabilityKind.Klatka, new(Pin(RacialCapabilityKind.Klatka), Destination: new(0))));
        var stable = JsonSerializer.Serialize(state); var effect = Assert.Single(state.Timeline!.Effects!);
        Assert.False(ResourceEngine.Apply(state, Guid.NewGuid(), A, new(ResourceAction.CancelTimedEffect, EffectId: effect.Id, Reason: "Fixture")).IsSuccess);
        Assert.Equal(stable, JsonSerializer.Serialize(state));
    }
}
