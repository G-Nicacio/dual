using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    private static CampaignState Hf1SalvoWithThirdAndNoPrimaryReaction()
    {
        var state = StrahlSalvoCombatTests.Fixture(); var e = Encounter(state); var caster = Ready(RacialOrigin.PureDemon).Characters.Single(c => c.Id == A); var h = Definition(RacialCapabilityKind.Hollenschrei); var pin = Pin(RacialCapabilityKind.Hollenschrei);
        return state with
        {
            Characters = [.. state.Characters, caster with { Id = PriorityFirst }],
            Assets = state.Assets! with { Catalog = state.Assets.Catalog! with { Manifestations = [.. state.Assets.Catalog.Manifestations!, h] }, Scopes = state.Assets.Scopes!.Select(s => s with { Pins = [.. s.Pins, pin] }).ToArray() },
            Encounters = [e with { Order = [PriorityFirst, B, A], Participants = [.. e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with { StrahlSalvos = [StrahlSalvoCombatTests.Pin] } } : p with { Profile = p.Profile with { ReactionCapacity = 0 } }), new Participant(Profile(PriorityFirst, Attack(), x: 1) with { RacialCapabilities = [pin] }, Initiative: 24)] }]
        };
    }
    [Fact]
    public void Hf1SalvoOpensThirdPartyPriorityEvenWhenTheTargetCannotReact()
    {
        var state = Hf1SalvoWithThirdAndNoPrimaryReaction(); state = Do(state, new(CombatAction.DeclareStrahlSalvo, ActorId: A, Salvo: new(StrahlSalvoCombatTests.Pin, [B])));
        Assert.Equal(PriorityFirst, Encounter(state).Pending!.ReactorId); var window = Encounter(state).Pending!.Plan.Id;
        state = Do(state, new(CombatAction.React, ActorId: PriorityFirst, SalvoWindowId: window)); Assert.Equal(B, Encounter(state).Pending!.ReactorId);
        state = Do(state, new(CombatAction.React, ActorId: B, SalvoWindowId: window, PhysicalRolls: [new(20, 15)])); Assert.Null(Encounter(state).Pending);
        Assert.Equal(200, Character(state, B).CurrentHp); Assert.Equal(9000, Character(state, PriorityFirst).CurrentEnergy);
    }
    [Fact]
    public void Hf1ThirdPartyInterruptionCancelsUncommittedSalvoAndPreservesItsOwnLegitimateCost()
    {
        var state = Hf1SalvoWithThirdAndNoPrimaryReaction(); state = Do(state, new(CombatAction.DeclareStrahlSalvo, ActorId: A, Salvo: new(StrahlSalvoCombatTests.Pin, [B]))); var energy = Character(state, A).CurrentEnergy;
        state = Do(state, Use(RacialCapabilityKind.Hollenschrei, actor: PriorityFirst) with { PhysicalRolls = [new(6, 1), new(6, 1), new(6, 1), new(6, 1), new(6, 1), new(20, 1)] });
        Assert.Null(Encounter(state).Pending); Assert.Equal(energy, Character(state, A).CurrentEnergy); Assert.True(Encounter(state).Turn!.MainAvailable);
        Assert.Equal(7125, Character(state, PriorityFirst).CurrentEnergy); Assert.Equal(1, CombatValidation.Participant(Encounter(state), PriorityFirst).ReactionsUsed); Assert.DoesNotContain(Encounter(state).Events!, e => e.Kind == "attack");
    }
    [Fact]
    public void Hf1ReflectedProjectileUsesTheShieldOfTheActualRecipientOnce()
    {
        var state = Fortress(Both(Ready()), A, 50); var e = Encounter(state); var sheet = Character(state, A);
        var projectile = Attack(damage: 40) with { Melee = false, ReachMetres = 30, Reflectable = true, EnergyPolicyIds = ["projectile-pay"] };
        state = state with
        {
            Characters = state.Characters.Select(c => c.Id == A ? c with { Sheet = sheet with { Resources = sheet.Resources! with { Policies = [.. sheet.Resources!.Policies!, new("projectile-pay", "Fixture", "1", EnergyCategory.Conventional, 100, Source: "Fixture")] } } } : c).ToList(),
            Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with { Attacks = [projectile] } } : p).ToArray() }]
        };
        var hp = Character(state, A).CurrentHp; state = Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit")); state = Do(state, Use(RacialCapabilityKind.Odbicie, actor: B));
        state = Do(state, new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 15), new(20, 20), new(20, 1)])); Assert.Equal("reflected-attack", Encounter(state).Pending!.Kind);
        state = Do(state, new(CombatAction.React, ActorId: A, PhysicalRolls: [])); Assert.Null(Encounter(state).Pending);
        Assert.Equal(hp, Character(state, A).CurrentHp); Assert.Equal(10, Assert.Single(Character(state, A).Resources!.Arsenal!.Active).Integrity);
    }
    [Fact]
    public void Hf1PrimaryHollenschreiKeepsSalvoConfirmationWithoutReplayingItsOwnCommit()
    {
        var state = Hf1SalvoWithThirdAndNoPrimaryReaction(); var e = Encounter(state); var third = Character(state, PriorityFirst); var pin = Pin(RacialCapabilityKind.Hollenschrei);
        state = state with
        {
            Characters = state.Characters.Select(c => c.Id == B ? c with { Sheet = third with { Attributes = third.Attributes.Select(a => a.Kind == AttributeKind.Will ? a with { NaturalValue = 50 } : a).ToArray(), Masteries = third.Masteries.Select(m => m.GroupId == Id(RacialCapabilityKind.Hollenschrei) ? m with { Rank = 0 } : m).ToArray() } } : c).ToList(),
            Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == B ? p with { Profile = p.Profile with { ReactionCapacity = 1, RacialCapabilities = [pin], Position = new(1) } } : p).ToArray() }]
        };
        state = Do(state, new(CombatAction.DeclareStrahlSalvo, ActorId: A, Salvo: new(StrahlSalvoCombatTests.Pin, [B]))); var window = Encounter(state).Pending!.Plan.Id;
        state = Do(state, new(CombatAction.React, ActorId: PriorityFirst, SalvoWindowId: window));
        state = Do(state, Use(RacialCapabilityKind.Hollenschrei, actor: B) with { PhysicalRolls = [new(6, 1), new(6, 1), new(20, 20), new(20, 20)] });
        Assert.Equal(B, Encounter(state).Pending!.ReactorId); var energy = Character(state, B).CurrentEnergy;
        state = System.Text.Json.JsonSerializer.Deserialize<CampaignState>(System.Text.Json.JsonSerializer.Serialize(state))!;
        state = Do(state, new(CombatAction.React, ActorId: B, SalvoWindowId: window, PhysicalRolls: [new(20, 15)]));
        Assert.Null(Encounter(state).Pending); Assert.Equal(energy, Character(state, B).CurrentEnergy); Assert.Equal(1, CombatValidation.Participant(Encounter(state), B).ReactionsUsed);
    }
    [Fact]
    public void Hf1PrimaryPrzeskokPreservesItsEvadedResponseAndSkipsNoLongerEligibleShields()
    {
        var state = PriorityFixture(); var e = Encounter(state); var arena = Ready(map: true).Arena!;
        state = state with { Arena = arena with { Instance = arena.Instance! with { EncounterId = e.Id, Profiles = e.Participants.Select(p => new NavigationProfile(p.Profile.CharacterId, new(1, 1, 2), [NavigationMode.Walk], "Fixture")).ToArray() } } };
        state = Do(state, new(CombatAction.React, ActorId: PriorityFirst)); var cursor = Encounter(state).RandomCursor;
        state = Do(state, Use(RacialCapabilityKind.Przeskok, new(Pin(RacialCapabilityKind.Przeskok), Destination: new(14)), B)); Assert.Equal(B, Encounter(state).Pending!.ReactorId);
        var energy = Character(state, B).CurrentEnergy;
        state = Do(state, new(CombatAction.React, ActorId: B)); Assert.Null(Encounter(state).Pending); Assert.Equal(cursor, Encounter(state).RandomCursor);
        Assert.Equal(energy, Character(state, B).CurrentEnergy); Assert.False(Encounter(state).Turn!.MainAvailable); Assert.Equal(9000, Character(state, PriorityLast).CurrentEnergy);
    }

    [Fact]
    public void Hf1InvalidatedOriginalEventClosesBeforeOfferingAnImpossiblePrimaryResponse()
    {
        foreach (var cause in new[] { "target", "geometry", "body" })
        {
            var state = PriorityFixture(); var e = Encounter(state); var b = Character(state, B); var cursor = e.RandomCursor;
            state = state with
            {
                Characters = state.Characters.Select(c => c.Id == B && cause == "target" ? c with { Sheet = b with { CurrentHp = 0, Resources = b.Resources! with { Health = b.Resources!.Health! with { Life = LifeState.Dead } } } } : c).ToList(),
                Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == B && cause == "geometry" ? p with { Profile = p.Profile with { Position = new(100) } } : p.Profile.CharacterId == A && cause == "body" ? p with { Conditions = [new("stunned", "stunned", "Fixture", Restrictions: ActionRestriction.Body)] } : p).ToArray() }]
            };
            state = Do(state, new(CombatAction.React, ActorId: PriorityFirst)); Assert.Null(Encounter(state).Pending); Assert.Equal(cursor, Encounter(state).RandomCursor);
            Assert.Equal(9000, Character(state, PriorityFirst).CurrentEnergy); Assert.True(Encounter(state).Turn!.MainAvailable);
            Assert.Contains(Encounter(state).Events!, ev => ev.Kind == "reaction_priority_event_invalidated");
        }
    }

}
