using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    public static CampaignState Hf1AttachFortress(CampaignState state, Guid target, decimal capacity)
    {
        var d = Definition(RacialCapabilityKind.Bastion); var pin = Pin(RacialCapabilityKind.Bastion); var e = Encounter(state);
        state = state with
        {
            Assets = state.Assets! with { Catalog = state.Assets.Catalog! with { Manifestations = [.. (state.Assets.Catalog.Manifestations ?? []).Where(m => m.Id != pin.Id), d] }, Scopes = state.Assets.Scopes!.Select(s => s with { Pins = [.. s.Pins.Where(p => p != pin), pin] }).ToArray() },
            Characters = state.Characters.Select(c => c.Id == target ? c with { Sheet = c.Sheet! with { RacialIdentity = new(RacialOrigin.PureGoddess, RacialEnergyNature.Divine, null, "Fixture"), Masteries = [.. c.Sheet!.Masteries.Where(m => m.GroupId != Id(RacialCapabilityKind.Bastion)), new(Id(RacialCapabilityKind.Bastion), 5, 0)] } } : c).ToList(),
            Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == target ? p with { Profile = p.Profile with { RacialCapabilities = [.. (p.Profile.RacialCapabilities ?? []).Where(p => p != pin), pin] } } : p).ToArray() }]
        };
        return Fortress(state, target, capacity);
    }
    [Fact]
    public void Hf1ConventionalStrahlAbsorbsBeforeCursedResistanceAndVitalCostIsUnchanged()
    {
        var state = Hf1AttachFortress(StrahlCombatTests.Ready(1000), B, 500);
        state = StrahlCombatTests.Fire(StrahlCombatTests.Declare(state));
        Assert.Equal(700, Character(state, B).CurrentHp); Assert.Empty(Character(state, B).Resources!.Arsenal!.Active);
        Assert.Equal(550, Character(state, A).CurrentHp); Assert.Equal(HealthParcelKind.VitalCost, Assert.Single(Character(state, A).Resources!.Health!.Parcels!).Kind);
        var trace = Assert.Single(Character(state, B).Resources!.Health!.Parcels!).Impact!; Assert.Equal(DamageSourceNature.Demonic, trace.Source!.Nature); Assert.Equal(StrahlCombatTests.DefinitionId, trace.Source.DefinitionId);
    }
    [Fact]
    public void Hf1TwoSalvoBeamsConsumeFortressOncePerImpactAndKeepProvenance()
    {
        var state = Hf1AttachFortress(StrahlSalvoCombatTests.Fixture(), B, 1000);
        var result = StrahlSalvoCombatRules.Resolve(state, state.Revision, Guid.NewGuid(), Encounter(state).Id, A, StrahlSalvoCombatTests.Pin, [B, B], [DefenseChoice.None, DefenseChoice.None], false, [new(20, 15), new(20, 15)]);
        Assert.True(result.IsSuccess, result.Error); state = result.Value!;
        Assert.Equal(400, Character(state, B).CurrentHp); Assert.Empty(Character(state, B).Resources!.Arsenal!.Active);
        Assert.Equal(new decimal[] { 0, 600 }, Encounter(state).Events!.Where(e => e.Kind == "attack").Select(e => e.Damage!.Final));
        Assert.Equal(StrahlSalvoCombatTests.Pin.Id, Assert.Single(Character(state, B).Resources!.Health!.Parcels!).Impact!.Source!.DefinitionId);
    }
    [Fact]
    public void Hf1FortressBeforeTrwanieIsNotAppliedAgainDuringSettlement()
    {
        var state = Hf1AttachFortress(TrwanieLifecycleTests.Ready(), A, 100);
        state = TrwanieLifecycleTests.Activate(state); state = Do(state, new(CombatAction.EndTurn, ActorId: A));
        state = Do(state, new(CombatAction.Attack, ActorId: B, TargetId: A, AttackId: "hit")); var hp = Character(state, A).CurrentHp;
        state = Do(state, new(CombatAction.React, ActorId: A, PhysicalRolls: [new(20, 10)]));
        Assert.Equal(hp, Character(state, A).CurrentHp); Assert.Equal(100, Assert.Single(Character(state, A).Resources!.Health!.Trwanie!.Impacts).Components.Sum(c => c.Amount));
        Assert.Empty(Character(state, A).Resources!.Arsenal!.Active);
        state = Do(state, new(CombatAction.EndTurn, ActorId: B)); state = Do(state, new(CombatAction.DeactivateTrwanie, ActorId: A));
        Assert.Equal(hp - 100, Character(state, A).CurrentHp); Assert.Single(Encounter(state).Events!, e => e.Kind == "attack");
    }
    [Fact]
    public void Hf1TypedMitigationAfterProportionalLayersRetainsComponentIdentity()
    {
        var state = Fortress(Ready(), A, 300); var p = new PendingResolution(new("compound", B, A), A, "attack", RacialResponse: new(RacialCapabilityKind.Bastion, A, Pin(RacialCapabilityKind.Bastion), Absorption: 200));
        var s = new CombatSession(state, Encounter(state) with { Pending = p }, Guid.NewGuid(), null);
        var result = BastionImpactRules.Resolve(s, A, [new(DamageType.Physical, 600), new(DamageType.Cursed, 400)], [new(DamageType.Physical, Resistant: true)], [], 1000, impactId: "compound");
        Assert.True(result.IsSuccess, result.Error); Assert.Equal(350, result.Value!.Final);
        Assert.Equal(new decimal[] { 150, 200 }, result.Value.Components.Select(c => c.Amount)); Assert.Equal(new[] { DamageType.Physical, DamageType.Cursed }, result.Value.Components.Select(c => c.Type));
    }
    [Fact]
    public void Hf1PriorityRevalidatesLostAccessGeometryAndBalanceWithoutCharging()
    {
        foreach (var invalid in new[] { "access", "geometry", "balance", "reaction" })
        {
            var state = PriorityFixture(); state = Do(state, new(CombatAction.React, ActorId: PriorityFirst));
            var e = Encounter(state); var before = Character(state, PriorityLast).CurrentEnergy;
            state = state with
            {
                Characters = state.Characters.Select(c => c.Id == PriorityLast ? c with { Sheet = c.Sheet! with { CurrentEnergy = invalid == "balance" ? 0 : c.Sheet.CurrentEnergy, RacialIdentity = invalid == "access" ? new(RacialOrigin.Human, null, null, "Fixture") : c.Sheet.RacialIdentity } } : c).ToList(),
                Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == PriorityLast ? p with { ReactionsUsed = invalid == "reaction" ? p.Profile.ReactionCapacity : p.ReactionsUsed, Profile = p.Profile with { Position = invalid == "geometry" ? new(100) : p.Profile.Position } } : p).ToArray() }]
            };
            state = Do(state, new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 10)])); Assert.Null(Encounter(state).Pending);
            Assert.Equal(invalid == "balance" ? 0 : before, Character(state, PriorityLast).CurrentEnergy);
        }
    }
    [Fact]
    public void Hf1PrimaryDefenseWaitsForLaterParticipantWithoutDoubleReactionCost()
    {
        var state = PriorityFixture(); state = Do(state, new(CombatAction.React, ActorId: PriorityFirst));
        state = Do(state, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Dodge)); Assert.Equal(0, CombatValidation.Participant(Encounter(state), B).ReactionsUsed);
        state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
        state = Do(state, new(CombatAction.React, ActorId: PriorityLast, PhysicalRolls: [new(20, 10)])); Assert.Equal(1, CombatValidation.Participant(Encounter(state), B).ReactionsUsed); Assert.Null(Encounter(state).Pending);
    }
}
public sealed partial class StrahlVariantCombatTests
{
    [Fact]
    public void Hf1DrainUsesOnlyDamageAfterFortressForHealing()
    {
        var state = RacialArsenalTests.Hf1AttachFortress(Wound(Fixture()), B, 500); var before = Character(state, A).CurrentHp;
        var result = FireDrain(state, 15, ["wound"]); Assert.True(result.IsSuccess, result.Error); state = result.Value!;
        Assert.Equal(900, Character(state, B).CurrentHp); Assert.Equal(before + 50, Character(state, A).CurrentHp);
        Assert.Empty(Character(state, B).Resources!.Arsenal!.Active);
    }
}
