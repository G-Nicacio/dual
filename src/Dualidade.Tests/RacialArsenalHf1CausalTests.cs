using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    [Fact]
    public void Hf1RealAttackDisablesWingsThenCompletesBeforeOneFallWithoutAutomaticProne()
    {
        var state = Ready(map: true); var e = Encounter(state); var hp = Character(state, A).CurrentHp!.Value; var max = SheetRules.HpMaximum(Character(state, A));
        state = state with { Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with { Position = new(0, 0, 4) } } : p with { Profile = p.Profile with { Attacks = [Attack(damage: max * .8m, bonus: 100) with { Melee = false, ReachMetres = 20, AnatomyCompatible = true }] } }).ToArray() }] };
        Assert.True(RacialCapabilityRules.FlightProfile(state, Encounter(state), state.Arena!.Instance!.Profiles.Single(p => p.CharacterId == A)).Modes.Contains(NavigationMode.Fly));
        state = Do(state, new(CombatAction.EndTurn, ActorId: A));
        var command = new ArenaChange(ArenaAction.MoveAndAttack, ActorId: B, TargetId: A, AttackId: "hit");
        var plan = ArenaRules.Plan(state, command, PerceptionService.Scene(state, Encounter(state))); Assert.True(plan.IsSuccess, plan.Error);
        var declared = SpatialExecution.Apply(state, Guid.NewGuid(), command with { PlanFingerprint = plan.Value!.Fingerprint }, plan.Value, "Fixture"); Assert.True(declared.IsSuccess, declared.Error); state = declared.Value!;
        var response = new CombatChange(CombatAction.React, ActorId: A, PhysicalRolls: [new(20, 10), new(20, 1)]);
        state = Do(state, response); var current = Encounter(state); var target = current.Participants.Single(p => p.Profile.CharacterId == A);
        Assert.False(Assert.Single(target.Anatomy!).Functional); Assert.Equal(new Position3(0), target.Profile.Position);
        Assert.Equal(hp - Numbers.Floor(max * .8m) - Numbers.Floor(max * .01m), Character(state, A).CurrentHp);
        Assert.DoesNotContain(target.Conditions ?? [], c => c.DefinitionId == "prone");
        Assert.True(Array.FindIndex(current.Events!, ev => ev.Kind == "attack") < Array.FindIndex(current.Events!, ev => ev.Kind == "racial_fall_settled"));
        state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!; var stable = JsonSerializer.Serialize(state);
        Assert.False(CombatEngine.Apply(state, Guid.NewGuid(), response).IsSuccess); Assert.Equal(stable, JsonSerializer.Serialize(state));
        state = new CombatSession(state, Encounter(state), Guid.NewGuid(), null).Finish(); Assert.Single(Encounter(state).Events!, ev => ev.Kind == "racial_fall_settled");
    }
}
