using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    internal static CampaignState KlatkaDefinition(CampaignState state)
    {
        return state with
        {
            Characters = state.Characters.Select(c => c.Id == A ? c with { Sheet = c.Sheet! with { Resources = c.Sheet.Resources! with { LimitAdjustment = .1m } } } : c).ToList(),
            Assets = state.Assets! with
            {
                Catalog = state.Assets!.Catalog! with
                {
                    Manifestations = state.Assets.Catalog!.Manifestations!.Select(d => d.Targeting.Racial?.Kind == RacialCapabilityKind.Klatka ? d with
                    {
                        Targeting = d.Targeting with
                        {
                            Racial = d.Targeting.Racial with
                            {
                                ApprovedMaintenanceBoundary = RacialMaintenanceBoundary.NextGlobalBoundary,
                                MaintenanceSource = "Arbitragem sintética explícita; não define primeira fração canônica"
                            }
                        }
                    } : d).ToArray()
                }
            }
        };
    }
    [Fact]
    public void KlatkaPinsCadenceAndGeometryClosesBothWaysAndEndsEveryPanelWithoutLateCharge()
    {
        var state = KlatkaDefinition(Ready(map: true));
        var command = Use(RacialCapabilityKind.Klatka, new(Pin(RacialCapabilityKind.Klatka), Destination: new(0)));
        var active = Do(state, command); var entry = Assert.Single(Character(active, A).Resources!.Arsenal!.Active);
        Assert.Equal(3000, entry.MaximumIntegrity); Assert.Equal(7, active.Arena!.Instance!.DynamicEntities.Length);
        Assert.False(SpatialCombat.LineOfEffect(active, Encounter(active), A, B));
        var scene = PerceptionService.Scene(active, Encounter(active)); var navigation = active.Arena.Instance.Profiles.Single(p => p.CharacterId == A);
        Assert.False(SpatialService.Segment(scene, navigation, new(0), new(5), true));
        Assert.False(SpatialService.Segment(scene, navigation, new(5), new(0), true));
        var partial = ResourceTime.Advance(active, 10, Guid.NewGuid()); Assert.True(partial.IsSuccess, partial.Error);
        Assert.Equal(5875, Character(partial.Value!, A).CurrentEnergy);
        var next = ResourceTime.Advance(partial.Value!, 20, Guid.NewGuid()); Assert.True(next.IsSuccess, next.Error);
        Assert.Equal(5500, Character(next.Value!, A).CurrentEnergy);
        var poor = next.Value! with { Characters = next.Value!.Characters.Select(c => c.Id == A ? c with { Sheet = c.Sheet! with { CurrentEnergy = 100 } } : c).ToList() };
        var stopped = ResourceTime.Advance(poor, 30, Guid.NewGuid()); Assert.True(stopped.IsSuccess, stopped.Error);
        Assert.Empty(Character(stopped.Value!, A).Resources!.Arsenal!.Active); Assert.Empty(stopped.Value!.Timeline!.Effects!);
        Assert.All(stopped.Value.Arena!.Instance!.DynamicEntities, entity => Assert.False(entity.Active));
        Assert.Equal(100, Character(stopped.Value, A).CurrentEnergy); Assert.True(stopped.Value.Arena.Instance.GeometryRevision > active.Arena.Instance.GeometryRevision);
        Assert.Equal("racial_correction_barrier", L09RestorationRules.Barrier(active, state));
    }
    [Fact]
    public void KlatkaRejectsClientChosenMaintenanceAndOpensAuthoritativeEscapeWindow()
    {
        var state = KlatkaDefinition(Ready(map: true)); var stable = JsonSerializer.Serialize(state);
        Assert.False(CombatEngine.Apply(state, Guid.NewGuid(), Use(RacialCapabilityKind.Klatka,
            new(Pin(RacialCapabilityKind.Klatka), Destination: new(0), FirstMaintenanceAt: 999999))).IsSuccess);
        Assert.Equal(stable, JsonSerializer.Serialize(state));
        var e = Encounter(state); state = state with { Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == B ? p with { Profile = p.Profile with { Position = new(2) } } : p).ToArray() }] };
        var formed = CombatEngine.Apply(state, Guid.NewGuid(), Use(RacialCapabilityKind.Klatka,
            new(Pin(RacialCapabilityKind.Klatka), Destination: new(0))));
        Assert.True(formed.IsSuccess, formed.Error); Assert.Equal("racial-enclosure", Encounter(formed.Value!).Pending!.Kind);
    }
    [Theory]
    [InlineData(1, false)]
    [InlineData(20, true)]
    public void RozbicieUsesCreatorReferenceAndRollOnceThenUpdatesWholeStructureAndSchedule(int face, bool success)
    {
        var state = Both(KlatkaDefinition(Ready(map: true)), x: 3.6m);
        state = Do(state, Use(RacialCapabilityKind.Klatka, new(Pin(RacialCapabilityKind.Klatka), Destination: new(0))));
        var root = Assert.Single(Character(state, A).Resources!.Arsenal!.Active);
        Assert.Equal("racial-construction", Encounter(state).Pending!.Kind);
        state = Do(state, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.None));
        state = Do(state, new(CombatAction.EndTurn, ActorId: A));
        var command = Use(RacialCapabilityKind.Rozbicie, new(Pin(RacialCapabilityKind.Rozbicie), EntityId: root.EntityId), B) with { PhysicalRolls = [new(20, face)] };
        var quote = RacialArsenalCommands.Prepare(state, Encounter(state), command, Guid.NewGuid()); Assert.True(quote.IsSuccess, quote.Error); Assert.Equal(1563, quote.Value!.EnergyCost);
        var cursor = Encounter(state).RandomCursor; state = Do(state, command); Assert.Equal(cursor + 1, Encounter(state).RandomCursor);
        Assert.Equal(7437, Character(state, B).CurrentEnergy);
        if (success) { Assert.Empty(Character(state, A).Resources!.Arsenal!.Active); Assert.Empty(state.Timeline!.Effects!); Assert.All(state.Arena!.Instance!.DynamicEntities, e => Assert.False(e.Active)); }
        else { Assert.Equal(2250, Assert.Single(Character(state, A).Resources!.Arsenal!.Active).Integrity); Assert.All(state.Arena!.Instance!.DynamicEntities, e => Assert.Equal(2250, e.Integrity)); }
    }
    [Theory]
    [InlineData(3, false)]
    [InlineData(5, true)]
    public void BlutspurRequiresRecordedSampleNeverGrantsIdentityAndExpiresAfterReconnect(int rank, bool exact)
    {
        var state = Ready(RacialOrigin.PureDemon, rank: rank); var user = Guid.NewGuid(); var third = Guid.NewGuid();
        state = state with
        {
            Members = [new(user, CampaignRole.Player), new(third, CampaignRole.Player)],
            Access = [new(A, user, true), new(B, third, true)],
            Characters = state.Characters.Select(c => c with { CampaignVisible = false }).ToList()
        };
        var change = Use(RacialCapabilityKind.Blutspur, new(Pin(RacialCapabilityKind.Blutspur), BloodSampleId: "sample"));
        Assert.Equal("racial_sample_unavailable", CombatEngine.Apply(state, Guid.NewGuid(), change).Error);
        var sample = AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.RecordBloodSample, BloodSample: new("sample", A, B, "PRIVATE_SAMPLE_ORIGIN", Guid.Empty), Reason: "Fixture"));
        Assert.True(sample.IsSuccess, sample.Error); state = sample.Value!;
        var quote = RacialArsenalCommands.Prepare(state, Encounter(state), change, Guid.NewGuid()); Assert.True(quote.IsSuccess, quote.Error);
        Assert.Empty(RacialArsenalProjection.Project(state, Encounter(state), user).Tracks);
        state = Do(state, change); state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
        var own = RacialArsenalProjection.Project(state, Encounter(state), user); var track = Assert.Single(own.Tracks);
        Assert.True(track.WithinRange); Assert.Equal(exact, track.ExactPosition is not null); Assert.Equal(!exact, track.Direction is not null);
        Assert.DoesNotContain(B.ToString(), JsonSerializer.Serialize(own)); Assert.DoesNotContain("PRIVATE_SAMPLE_ORIGIN", JsonSerializer.Serialize(own));
        Assert.Empty(RacialArsenalProjection.Project(state, Encounter(state), third).Tracks); Assert.Equal("Amostra autorizada", Assert.Single(own.Samples).Label);
        var ended = ResourceTime.Advance(state, rank >= 4 ? 86400 : 3600, Guid.NewGuid()); Assert.True(ended.IsSuccess, ended.Error);
        Assert.Empty(Character(ended.Value!, A).Resources!.Arsenal!.Active); Assert.Empty(ended.Value!.Timeline!.Effects!);
    }
    [Fact]
    public void ZbrojowniaCreatesIndividualReviewedWeaponsAndAvailableConventionalAttacksWithoutExtraMastery()
    {
        var state = Ready(); var model = new ItemModel("fixture-sword", "1", "Espada sintética", ItemKind.Weapon, "Fixture", true, AssetVisibility.Controller,
            MaximumIntegrity: 30, Weapon: new("long-blades", [new(1, 6)], [AttributeKind.Strength], 2, 1));
        state = state with { Assets = state.Assets! with { Catalog = state.Assets!.Catalog! with { Items = [model] } } };
        var before = Character(state, A); state = Do(state, Use(RacialCapabilityKind.Zbrojownia, new(Pin(RacialCapabilityKind.Zbrojownia), ModelId: model.Id, ModelVersion: model.Version)));
        var item = Assert.Single(state.Assets!.Items!); Assert.Equal(700, item.Integrity); Assert.Equal(1, item.Quantity); Assert.Equal(8375, Character(state, A).CurrentEnergy);
        Assert.Equal(before.Masteries, Character(state, A).Masteries); Assert.Equal(30, state.Assets.Catalog!.Items!.Single(m => m.Id == model.Id).MaximumIntegrity);
        var attack = Encounter(state).Participants.Single(p => p.Profile.CharacterId == A).Profile.Attacks.Single(a => a.WeaponId == item.Id);
        Assert.Equal(DamageType.Radiant, attack.Type); Assert.Equal(RecoveryOrigin.Divine, attack.Recovery); Assert.Equal("long-blades", attack.MasteryId);
        var ended = Do(state, Use(RacialCapabilityKind.Zbrojownia, new(Pin(RacialCapabilityKind.Zbrojownia), End: true, ActiveId: item.Id)));
        Assert.True(ended.Assets!.Items!.Single().Destroyed); Assert.Equal(8375, Character(ended, A).CurrentEnergy);
        Assert.False(CombatValidation.Equipment(ended, A, item.Id, ItemKind.Weapon).IsSuccess);
    }
    [Fact]
    public void PhysicalExcessAndForgedArsenalConfigurationRollbackWithoutCostOrRng()
    {
        var state = Both(Ready(RacialOrigin.PureDemon, rank: 0)); state = Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        var stable = JsonSerializer.Serialize(state); var command = Use(RacialCapabilityKind.Hollenschrei, actor: B) with
        { PhysicalRolls = [new(6, 1), new(6, 1), new(20, 10), new(20, 20)] };
        Assert.Equal("invalid_physical_rolls", CombatEngine.Apply(state, Guid.NewGuid(), command).Error); Assert.Equal(stable, JsonSerializer.Serialize(state));
        Assert.Equal("invalid_resource_configuration", ResourceEngine.Apply(state, Guid.NewGuid(), A, new(ResourceAction.Configure,
            Configuration: new(Arsenal: new([])), Reason: "Fixture")).Error);
    }
}
