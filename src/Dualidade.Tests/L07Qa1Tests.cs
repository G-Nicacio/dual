using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class L07Qa1Tests
{
    private static CampaignState Vital(decimal energy = 5000) => Do(RegenerationTests.Ready(5, 0, energy), new(CombatAction.EndTurn, ActorId: A));
    private static CombatChange Choice(CampaignState s, bool accept, DiceRoll[]? physical) => new(CombatAction.ResolveRegeneration,
        ActorId: A, RegenerationWindowId: Encounter(s).RegenerationWindow!.Id, RegenerationAccepted: accept,
        Regeneration: accept ? new(100, ["wound"], []) : null, PhysicalRolls: physical);
    [Theory]
    [InlineData(false, 5000)]
    [InlineData(true, 100)]
    public void VitalDeclineOrInsufficiencyConsumesExactlyOnePhysicalSave(bool accept, decimal energy)
    {
        var s = SurvivalRulesTests.Survivors(Vital(energy)); var cursor = Encounter(s).RandomCursor; var snapshot = JsonSerializer.Serialize(s);
        var command = Choice(s, accept, [new(20, 12)]);
        Assert.True(CombatEngine.Validate(s, command).IsSuccess); Assert.Equal(snapshot, JsonSerializer.Serialize(s));
        s = Do(JsonSerializer.Deserialize<CampaignState>(snapshot)!, command);
        var save = Assert.Single(Encounter(s).Events!, e => e.Kind == "death_save");
        Assert.Equal(12, save.Natural); Assert.True(save.PhysicalDice); Assert.Equal(cursor + 1, Encounter(s).RandomCursor);
        Assert.Equal(energy, Character(s, A).CurrentEnergy); Assert.Equal(0, Character(s, A).CurrentHp);
        Assert.Null(Encounter(s).RegenerationWindow); Assert.Null(Character(s, A).Resources!.Regeneration);
        Assert.False(CombatEngine.Apply(s, Guid.NewGuid(), command).IsSuccess);
    }
    [Fact]
    public void OpeningDoesNotConsumeFacesAndSuccessfulVitalCannotConsumeASurvivalRoll()
    {
        var original = RegenerationTests.Ready(5, 0); var before = JsonSerializer.Serialize(original);
        Assert.Equal("invalid_physical_rolls", CombatEngine.Apply(original, Guid.NewGuid(), new(CombatAction.EndTurn, ActorId: A, PhysicalRolls: [new(20, 12)])).Error);
        Assert.Equal(before, JsonSerializer.Serialize(original));
        var s = Vital(); var snapshot = JsonSerializer.Serialize(s); var cursor = Encounter(s).RandomCursor;
        Assert.Equal("invalid_physical_rolls", CombatEngine.Apply(s, Guid.NewGuid(), Choice(s, true, [new(20, 12)])).Error);
        Assert.Equal(snapshot, JsonSerializer.Serialize(s));
        s = Do(s, Choice(s, true, null)); Assert.Equal(100, Character(s, A).CurrentHp); Assert.Equal(4650, Character(s, A).CurrentEnergy);
        Assert.Equal(cursor, Encounter(s).RandomCursor); Assert.DoesNotContain(Encounter(s).Events!, e => e.Kind == "death_save");
    }
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void SurplusMissingOrInvalidPhysicalFacesAreRejectedAtomically(int invalid)
    {
        DiceRoll[] faces = invalid switch { 0 => [new(20, 12), new(20, 13)], 1 => [], 2 => [new(20, 21)], _ => [new(6, 4)] };
        var s = Vital(); var snapshot = JsonSerializer.Serialize(s);
        Assert.Equal("invalid_physical_rolls", CombatEngine.Validate(s, Choice(s, false, faces)).Error);
        Assert.Equal("invalid_physical_rolls", CombatEngine.Apply(s, Guid.NewGuid(), Choice(s, false, faces)).Error);
        Assert.Equal(snapshot, JsonSerializer.Serialize(s));
    }
    private static CampaignState Expert()
    {
        var s = RegenerationTests.Ready(4); var e = Encounter(s);
        s = s with
        {
            Encounters = [e with { Turn = new(B), NextIndex = 2, Participants = e.Participants.Select(p => p.Profile.CharacterId == B
            ? p with { Profile = p.Profile with { Attacks = [Attack(damage: 600, bonus: 50) with { Recovery = RecoveryOrigin.Conventional, Source = "QA1_PRIVATE_SOURCE" }] } } : p).ToArray() }]
        };
        s = Do(s, new(CombatAction.Attack, ActorId: B, TargetId: A, AttackId: "hit"));
        return Do(s, new(CombatAction.React, ActorId: A, PhysicalRolls: [new(20, 15)]));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExpertNeverAcceptsPhysicalSurvivalFaces(bool accept)
    {
        var s = Expert(); var snapshot = JsonSerializer.Serialize(s);
        Assert.Equal("invalid_physical_rolls", CombatEngine.Apply(s, Guid.NewGuid(), Choice(s, accept, [new(20, 12)])).Error);
        Assert.Equal(snapshot, JsonSerializer.Serialize(s));
    }
    [Fact]
    public void PendingAttackProjectionKeepsAttackInformationWithoutDisclosingPrivateRegeneration()
    {
        var gm = Guid.NewGuid(); var attacker = Guid.NewGuid(); var defender = Guid.NewGuid();
        var s = Expert() with
        {
            Members = [new(gm, CampaignRole.GameMaster), new(attacker, CampaignRole.Player), new(defender, CampaignRole.Player)],
            Access = [new(A, defender, true), new(B, attacker, true)]
        };
        var before = JsonSerializer.Serialize(s);
        var original = Assert.Single(Encounter(s).Events!, e => e.Kind == "attack_awaits_regeneration");
        var seen = Assert.Single(CombatProjection.Project(s, attacker).Single().Events, e => e.Kind == "attack_pending_resolution");
        Assert.Equal(original.ActorId, seen.ActorId); Assert.Equal(original.TargetId, seen.TargetId);
        Assert.Equal(original.Natural, seen.Natural); Assert.Equal(original.AttackTotal, seen.AttackTotal); Assert.Equal(original.Hit, seen.Hit);
        Assert.Equal(original.Critical, seen.Critical); Assert.Equal("Ataque acertou; resolução pendente.", seen.Message);
        var attackerJson = JsonSerializer.Serialize(CombatProjection.Project(s, attacker));
        Assert.DoesNotContain("attack_awaits_regeneration", attackerJson); Assert.DoesNotContain("regeneration_expert_window", attackerJson);
        Assert.DoesNotContain("QA1_PRIVATE_SOURCE", attackerJson);
        Assert.Contains(CombatProjection.Project(s, gm).Single().Events, e => e.Kind == "attack_awaits_regeneration");
        Assert.Contains(CombatProjection.Project(s, defender).Single().Events, e => e.Kind == "attack_awaits_regeneration");
        Assert.Equal(before, JsonSerializer.Serialize(s));
    }
}
