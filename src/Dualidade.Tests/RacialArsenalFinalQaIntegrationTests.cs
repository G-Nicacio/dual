using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 0)]
    [InlineData(8, 50)]
    [InlineData(13, 100)]
    [InlineData(23, 200)]
    [InlineData(53, 500)]
    public void FallsUseApprovedHeightFormulaAndFloorOnce(decimal height, decimal expected)
    {
        Assert.Equal(expected, RacialFallRules.Damage(height, 1000));
        Assert.Equal(Numbers.Floor(expected * .321m), RacialFallRules.Damage(height, 321));
    }
    [Fact]
    public void LostWingsSettleAfterCauseAndReconnectCannotRepeatTheFall()
    {
        var state = KlatkaDefinition(Ready(map: true)); var e = Encounter(state);
        state = state with
        {
            Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == A ? p with
        { Anatomy = [new("wings", "Asas", false)], Profile = p.Profile with { Position = new(0, 0, 13) } } : p).ToArray() }]
        };
        var before = Character(state, A).CurrentHp; var hpMax = SheetRules.HpMaximum(Character(state, A));
        state = Do(state, new(CombatAction.EndTurn, ActorId: A));
        Assert.Equal(new Position3(0), Encounter(state).Participants.Single(p => p.Profile.CharacterId == A).Profile.Position);
        Assert.Equal(before - Numbers.Floor(hpMax * .1m), Character(state, A).CurrentHp);
        Assert.True(Array.FindIndex(Encounter(state).Events!, ev => ev.Kind == "turn_ended") < Array.FindIndex(Encounter(state).Events!, ev => ev.Kind == "racial_fall_settled"));
        state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
        state = new CombatSession(state, Encounter(state), Guid.NewGuid(), null).Finish();
        Assert.Single(Encounter(state).Events!, ev => ev.Kind == "racial_fall_settled");
    }
    [Theory]
    [InlineData(1, false)]
    [InlineData(20, true)]
    public void MundaneRuptureUsesGmApprovalAndConsumesOnlyOneAttempt(int face, bool success)
    {
        var state = Ready(map: true); var target = new SpatialEntity("mundane", "Objeto", new(1), new(1, 1, 2), Integrity: 100,
            Public: true, Source: "Fixture", Properties: ["mundane"], Rupture: new("approval", 500, 20, 100, "Fonte reservada", "Razão reservada"));
        state = ArenaRules.Admin(state, new(ArenaAction.UpsertEntity, Entity: target, Reason: "Arbitragem sintética")).Value!;
        var command = Use(RacialCapabilityKind.Rozbicie, new(Pin(RacialCapabilityKind.Rozbicie), EntityId: target.Id)) with { PhysicalRolls = [new(20, face)] };
        var original = JsonSerializer.Serialize(state); var quote = RacialArsenalCommands.Prepare(state, Encounter(state), command, Guid.NewGuid());
        Assert.True(quote.IsSuccess, quote.Error); Assert.Equal(625, quote.Value!.EnergyCost); Assert.Equal(original, JsonSerializer.Serialize(state));
        state = Do(state, command); var entity = state.Arena!.Instance!.DynamicEntities.Single(en => en.Id == target.Id);
        Assert.Equal(success ? 0 : 75, entity.Integrity); Assert.True(entity.Rupture!.Consumed);
        Assert.False(CombatEngine.Apply(state, Guid.NewGuid(), command).IsSuccess);
        Assert.DoesNotContain("Fonte reservada", JsonSerializer.Serialize(PerceptionService.Scene(state, Encounter(state), false, [A], [A])));
    }
    [Fact]
    public void KlatkaRollsOnceAndSuccessfulEscapeValidatesContinuousUnoccupiedDestination()
    {
        var state = KlatkaDefinition(Ready(map: true)); var e = Encounter(state);
        state = state with
        {
            Characters = state.Characters.Select(c => c.Id == B ? c with { Sheet = c.Sheet! with { Skills = [new("reflexes", 50)] } } : c).ToList(),
            Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == B ? p with { Profile = p.Profile with { Position = new(2) } } : p).ToArray() }]
        };
        state = Do(state, Use(RacialCapabilityKind.Klatka, new(Pin(RacialCapabilityKind.Klatka), Destination: new(0))) with { PhysicalRolls = [new(20, 20)] });
        var pending = Encounter(state).Pending!; Assert.Equal("racial-enclosure", pending.Kind); Assert.True(pending.Formation!.Victims[0].Passed);
        var cursor = Encounter(state).RandomCursor; var energy = Character(state, B).CurrentEnergy;
        state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
        Assert.False(CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.React, ActorId: B, Destination: new(50))).IsSuccess);
        state = Do(state, new(CombatAction.React, ActorId: B, Destination: new(3.600001m)));
        Assert.Null(Encounter(state).Pending); Assert.Equal(new Position3(3.600001m), Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).Profile.Position);
        Assert.Equal(0, Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).ReactionsUsed);
        Assert.Equal(cursor, Encounter(state).RandomCursor); Assert.Equal(energy, Character(state, B).CurrentEnergy);
    }
    [Fact]
    public void KotwicaAmplificationHalvesResidualRatherThanAddingPercentagePoints()
    {
        var state = RacialCapabilityRules.Store(Ready(), A, [new("dosk", Pin(RacialCapabilityKind.Doskonalosc), RacialCapabilityKind.Doskonalosc, 0, null, 5, "Fixture")]);
        Assert.Equal(3, 20 * RacialArsenalReactions.ForcedFraction(Character(state, A), 2));
    }
}
