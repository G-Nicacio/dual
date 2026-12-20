using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    [Fact]
    public void FlightLossInAltitudeStopsMovementWithoutInventingFallDamageOrFreeHover()
    {
        var state = Ready(map: true); var e = Encounter(state);
        state = state with
        {
            Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == A ? p with {
            Profile = p.Profile with { Position = new(0, 0, 3) }, Anatomy = [new("wings", "Asas", Functional: false)] } : p).ToArray() }]
        };
        var scene = PerceptionService.Scene(state, Encounter(state));
        var plan = ArenaRules.Plan(state, new(ArenaAction.Move, ActorId: A, Destination: new(1, 0, 3)), scene);
        Assert.False(plan.IsSuccess); Assert.Contains(plan.Error, new[] { "racial_flight_loss_requires_arbitration", "spatial_no_route" });
        Assert.Equal(new Position3(0, 0, 3), Encounter(state).Participants.Single(p => p.Profile.CharacterId == A).Profile.Position);
        Assert.Equal(9000, Character(state, A).CurrentEnergy);
    }
    [Fact]
    public void DoskonaloscIncreasesOnlyRacialFlightSpeedAndDoesNotRefillMovement()
    {
        var state = Ready(map: true); var e = Encounter(state); var original = state.Arena!.Instance!.Profiles[0];
        var normal = RacialCapabilityRules.FlightProfile(state, e, original); Assert.Equal(1, normal.RacialFlightMultiplier);
        state = Do(state, Use(RacialCapabilityKind.Doskonalosc)); e = Encounter(state);
        var racial = RacialCapabilityRules.FlightProfile(state, e, original); Assert.Equal(1.5m, racial.RacialFlightMultiplier);
        Assert.Equal(0, e.Turn!.MovementRemaining); Assert.Equal(0, CombatMovement.Remaining(state, e));
        var manual = original with { RacialFlight = null, Modes = [NavigationMode.Walk, NavigationMode.Fly] };
        Assert.Null(RacialCapabilityRules.FlightProfile(state, e, manual).RacialFlightMultiplier);
    }
    [Fact]
    public void MaterializedAmmunitionPaysOneProjectileAndUsesConventionalBowWithOwnEnergyEcoFilters()
    {
        var state = Ready(); var bow = new ItemModel("bow", "1", "Arco sintético", ItemKind.Weapon, "Fixture", true, AssetVisibility.Controller,
            WeightKg: 1, MaximumIntegrity: 100, Weapon: new("bows", [new(1, 6)], [AttributeKind.Precision], 20, 2));
        var ammo = new ItemModel("ammo", "1", "Flecha sintética", ItemKind.Ammunition, "Fixture", true, AssetVisibility.Controller, WeightKg: .1m, MaximumIntegrity: 1);
        state = state with
        {
            Assets = state.Assets! with
            {
                Items = [new("bow-copy", bow.Id, bow.Version, bow.Name, A, "mão", null, 100, WeightKg: 1)],
                Catalog = state.Assets!.Catalog! with
                {
                    Items = [bow, ammo],
                    Manifestations = state.Assets.Catalog!.Manifestations!.Select(d => d.Targeting.Racial?.Kind == RacialCapabilityKind.Zbrojownia
                    ? d with { Targeting = d.Targeting with { Racial = d.Targeting.Racial with { AmmunitionReferenceCost = 100 } } } : d).ToArray()
                }
            },
            Characters = state.Characters.Select(c => c.Id == A ? c with { Sheet = c.Sheet! with { Attributes = c.Sheet.Attributes.Select(a => a.Kind == AttributeKind.Precision ? a with { NaturalValue = 100 } : a).ToArray() } } : c).ToList()
        };
        var attack = CombatEquipmentRules.BindWeapon(state, A, new("bow-attack", "Arco", "Fixture", "1", AttributeKind.Precision, [], WeaponId: "bow-copy", Melee: false)).Value!;
        var e = Encounter(state); state = state with { Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with { Attacks = [attack] } } : p).ToArray() }] };
        state = Do(state, Use(RacialCapabilityKind.Zbrojownia, new(Pin(RacialCapabilityKind.Zbrojownia), ModelId: ammo.Id, ModelVersion: ammo.Version)));
        Assert.Equal(8875, Character(state, A).CurrentEnergy); var projectile = state.Assets!.Items!.Single(i => i.Id != "bow-copy"); Assert.Equal(1, projectile.Quantity);
        var shot = Encounter(state).Participants.Single(p => p.Profile.CharacterId == A).Profile.Attacks.Single(a => a.AmmunitionItemId == projectile.Id);
        Assert.Equal("bows", shot.MasteryId); Assert.Equal(DamageType.Radiant, shot.Type);
        state = Do(state, new(CombatAction.EndTurn, ActorId: A)); state = Do(state, new(CombatAction.EndTurn, ActorId: B));
        var balance = Character(state, A).CurrentEnergy;
        state = Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: shot.Id));
        state = Do(state, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.None, AuthorizeFirstEcho: true, PhysicalRolls: [new(20, 20), new(6, 4)]));
        Assert.Equal(balance, Character(state, A).CurrentEnergy); Assert.Equal(0, state.Assets!.Items!.Single(i => i.Id == projectile.Id).Quantity);
        Assert.True(Character(state, A).Secrets.Access!.FirstEcho);
        var wound = Assert.Single(Character(state, B).Resources!.Health!.Parcels!);
        Assert.Equal(DamageSourceNature.Divine, wound.Impact!.Source!.Nature); Assert.Equal(RecoveryOrigin.Divine, wound.Impact!.Source!.Recovery);
    }
}
