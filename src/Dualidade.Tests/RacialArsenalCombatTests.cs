using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    public static CampaignState Both(CampaignState state, decimal x = 1)
    {
        var a = Character(state, A); var e = Encounter(state);
        return state with
        {
            Characters = state.Characters.Select(c => c.Id == B ? c with { Sheet = a with { CurrentHp = SheetRules.HpMaximum(a) } } : c).ToList(),
            Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == B ? p with { Profile = p.Profile with
            { RacialCapabilities = e.Participants.Single(n => n.Profile.CharacterId == A).Profile.RacialCapabilities, Position = new(x) } } : p).ToArray() }]
        };
    }
    [Theory]
    [InlineData(40, 0)]
    [InlineData(1000, 600)]
    public void BastionAbsorbsOneImpactAfterCommittedReactionWithoutDuplicatePayment(decimal damage, decimal lost)
    {
        var state = Both(Ready()); var e = Encounter(state);
        state = state with { Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with { Attacks = [Attack(damage: damage, bonus: 30)] } } : p).ToArray() }] };
        state = Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        var cursor = Encounter(state).RandomCursor; var before = Character(state, B);
        state = Do(state, Use(RacialCapabilityKind.Bastion, actor: B));
        Assert.Equal(before.CurrentEnergy - 1000, Character(state, B).CurrentEnergy); Assert.Equal(cursor, Encounter(state).RandomCursor);
        Assert.Equal(1, Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).ReactionsUsed);
        state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
        state = Do(state, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.None, PhysicalRolls: [new(20, 10)]));
        Assert.Equal(before.CurrentHp - lost, Character(state, B).CurrentHp); Assert.Equal(before.CurrentEnergy - 1000, Character(state, B).CurrentEnergy);
        Assert.Null(Encounter(state).Pending);
    }
    [Fact]
    public void BastionAcceptsPersonalMitigationWithApprovedAbsorptionOrder()
    {
        var state = Both(Ready()); var e = Encounter(state);
        state = state with { Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == B ? p with { Profile = p.Profile with { Armor = ArmorKind.Medium } } : p).ToArray() }] };
        state = Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit")); var original = JsonSerializer.Serialize(state);
        Assert.True(CombatEngine.Apply(state, Guid.NewGuid(), Use(RacialCapabilityKind.Bastion, actor: B)).IsSuccess);
        Assert.Equal(original, JsonSerializer.Serialize(state));
    }
    [Theory]
    [InlineData(0, 2)]
    [InlineData(5, 1)]
    public void KotwicaReducesOnlyTheForcedDisplacementAndDoesNotEraseTheContest(int rank, decimal destination)
    {
        var state = Both(Ready(rank: rank)); var e = Encounter(state);
        state = state with
        {
            Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with
            { ManeuverApprovals = [new(ManeuverKind.Push, B, "Fixture")] } } : p).ToArray() }]
        };
        state = Do(state, new(CombatAction.Maneuver, ActorId: A, TargetId: B, Maneuver: ManeuverKind.Push, Destination: new(3)));
        state = Do(state, Use(RacialCapabilityKind.Kotwica, actor: B));
        var energy = Character(state, B).CurrentEnergy;
        state = Do(state, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Strength, PhysicalRolls: [new(20, 20), new(20, 1)]));
        Assert.Equal(new Position3(destination), Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).Profile.Position);
        Assert.Equal(1, Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).ReactionsUsed);
        Assert.Equal(energy, Character(state, B).CurrentEnergy); Assert.False(Encounter(state).Turn!.MainAvailable);
    }
    [Fact]
    public void ReflectionPinsTheOriginalAttackPaysBothSidesOnceAndCannotReflectAgain()
    {
        var state = Both(Ready()); var e = Encounter(state); var sheet = Character(state, A);
        var projectile = Attack(damage: 40) with { Melee = false, ReachMetres = 30, Type = DamageType.Radiant, Reflectable = true, EnergyPolicyIds = ["projectile-pay"] };
        state = state with
        {
            Characters = state.Characters.Select(c => c.Id == A ? c with
            {
                Sheet = sheet with
                {
                    Resources = sheet.Resources! with
                    { Policies = [.. sheet.Resources!.Policies!, new("projectile-pay", "Fixture", "1", EnergyCategory.Conventional, 100, Source: "Fixture")] }
                }
            } : c).ToList(),
            Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with { Attacks = [projectile] } } : p).ToArray() }]
        };
        state = Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        state = Do(state, Use(RacialCapabilityKind.Odbicie, actor: B)); var before = Character(state, A).CurrentHp;
        state = Do(state, new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 15), new(20, 20), new(20, 1)]));
        Assert.Equal("reflected-attack", Encounter(state).Pending!.Kind); Assert.Equal(A, Encounter(state).Pending!.ReactorId);
        var paidA = Character(state, A).CurrentEnergy; var paidB = Character(state, B).CurrentEnergy; var cursor = Encounter(state).RandomCursor;
        Assert.Equal(8875, paidA); Assert.Equal(8500, paidB); Assert.Equal(before, Character(state, A).CurrentHp);
        Assert.False(CombatEngine.Apply(state, Guid.NewGuid(), Use(RacialCapabilityKind.Odbicie)).IsSuccess);
        state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
        var pending = state; state = Do(state, new(CombatAction.React, ActorId: A, PhysicalRolls: []));
        // O crédito é de quem refletiu; quem atirou continua registrado.
        var reflected = Assert.Single(Encounter(CombatScoreRules.Commit(pending, state)).Score!.Lines, l => l.Category == ScoreCategory.Damage);
        Assert.Equal((B, A, A, 40m), (reflected.AuthorId!.Value, reflected.OriginatorId!.Value, reflected.TargetId, reflected.Amount));
        Assert.Equal(before - 40, Character(state, A).CurrentHp); Assert.Equal(paidA, Character(state, A).CurrentEnergy); Assert.Equal(paidB, Character(state, B).CurrentEnergy);
        Assert.Equal(cursor, Encounter(state).RandomCursor); Assert.Null(Encounter(state).Pending); Assert.False(Encounter(state).Turn!.MainAvailable);
    }
    [Fact]
    public void HollenschreiUsesFullFormulaHitsAlliesAndInterruptsOnlyPendingOrConcentratingState()
    {
        var state = Both(Ready(RacialOrigin.PureDemon, rank: 0)); var e = Encounter(state);
        state = Do(state, new(CombatAction.AddCondition, TargetId: A, Condition: new("stance", "stance", "Fixture", Remaining: 5)));
        state = Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        var hp = Character(state, A).CurrentHp; var energyA = Character(state, A).CurrentEnergy;
        state = Do(state, Use(RacialCapabilityKind.Hollenschrei, actor: B) with { PhysicalRolls = [new(6, 6), new(6, 6), new(20, 1)] });
        Assert.Equal(hp - 12, Character(state, A).CurrentHp); Assert.Null(Encounter(state).Pending); Assert.Null(Encounter(state).RacialInterruption);
        Assert.DoesNotContain(Encounter(state).Participants.Single(p => p.Profile.CharacterId == A).Conditions!, c => c.DefinitionId == "stance");
        Assert.True(Encounter(state).Turn!.MainAvailable); Assert.Equal(energyA, Character(state, A).CurrentEnergy);
        Assert.Equal(7125, Character(state, B).CurrentEnergy); Assert.DoesNotContain(Encounter(state).Events!, evt => evt.Echo);
        var source = Character(state, A).Resources!.Health!.Parcels!.Last().Impact!.Source!;
        Assert.Equal(DamageSourceNature.Demonic, source.Nature);
    }
    [Fact]
    public void CiszaMasterDecisionPersistsAndRerollsExactlyOnceWithoutPreviewRandomness()
    {
        var state = Both(Ready(rank: 5));
        state = Do(state, Use(RacialCapabilityKind.Cisza));
        var b = Character(state, B); state = state with
        {
            Characters = state.Characters.Select(c => c.Id == B ? c with
            { Sheet = b with { RacialIdentity = new(RacialOrigin.PureDemon, RacialEnergyNature.Demonic, null, "Fixture") } } : c).ToList()
        };
        state = Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        state = Do(state, Use(RacialCapabilityKind.Hollenschrei, actor: B) with { PhysicalRolls = [new(6, 1), new(6, 1), new(6, 1), new(6, 1), new(6, 1), new(20, 1)] });
        Assert.NotNull(Encounter(state).RacialInterruption); var cursor = Encounter(state).RandomCursor; var hp = Character(state, A).CurrentHp;
        state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
        var choice = new CombatChange(CombatAction.ResolveRacialInterruption, ActorId: A, Racial: new(Pin(RacialCapabilityKind.Cisza), Reroll: true), PhysicalRolls: [new(20, 20)]);
        Assert.True(CombatEngine.Validate(state, choice).IsSuccess); Assert.Equal(cursor, Encounter(state).RandomCursor);
        state = Do(state, choice); Assert.Null(Encounter(state).RacialInterruption); Assert.NotNull(Encounter(state).Pending);
        Assert.True(Assert.Single(Character(state, A).Resources!.Arsenal!.Active).RerollUsed); Assert.Equal(hp - 2, Character(state, A).CurrentHp);
        Assert.False(CombatEngine.Apply(state, Guid.NewGuid(), choice).IsSuccess);
    }

    [Fact]
    public void LostCiszaCannotRerollButCanKeepOriginalResultAndFinishThePersistentResolution()
    {
        var state = Both(Ready(rank: 5)); state = Do(state, Use(RacialCapabilityKind.Cisza));
        state = state with
        {
            Characters = state.Characters.Select(c => c.Id == B ? c with
            {
                Sheet = c.Sheet! with
                { RacialIdentity = new(RacialOrigin.PureDemon, RacialEnergyNature.Demonic, null, "Fixture") }
            } : c).ToList()
        };
        state = Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        state = Do(state, Use(RacialCapabilityKind.Hollenschrei, actor: B) with { PhysicalRolls = [new(6, 1), new(6, 1), new(6, 1), new(6, 1), new(6, 1), new(20, 1)] });
        Assert.NotNull(Encounter(state).RacialInterruption); var entry = Character(state, A).Resources!.Arsenal!.Active.Single();
        state = RacialArsenalCommands.End(state, A, entry.Id); state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
        var cursor = Encounter(state).RandomCursor; var balance = Character(state, A).CurrentEnergy;
        var reroll = new CombatChange(CombatAction.ResolveRacialInterruption, ActorId: A, Racial: new(Pin(RacialCapabilityKind.Cisza), Reroll: true));
        Assert.False(CombatEngine.Apply(state, Guid.NewGuid(), reroll).IsSuccess);
        state = Do(state, reroll with { Racial = new(new("decline-interruption", "1")) });
        Assert.Null(Encounter(state).RacialInterruption); Assert.Null(Encounter(state).Pending);
        Assert.Equal(cursor, Encounter(state).RandomCursor); Assert.Equal(balance, Character(state, A).CurrentEnergy);
    }
}
