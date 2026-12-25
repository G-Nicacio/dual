using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class GenerationPlacementTests
{
    private static readonly Guid A = CombatEngineTests.A, B = CombatEngineTests.B;
    private static readonly Guid C = Guid.NewGuid(), D = Guid.NewGuid();
    internal static CampaignState ArenaFixture(CampaignState state)
    {
        state = state with
        {
            Characters = [.. state.Characters,
                new(A, "A", "", "", "", false, null, Sheet: CombatEngineTests.Sheet()),
                new(B, "B", "", "", "", false, null, Sheet: CombatEngineTests.Sheet())]
        };
        var created = CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.Create, Reason: "Fixture", Name: "Staging",
            Profiles: [CombatEngineTests.Profile(A) with { Position = new(1, 1) }, CombatEngineTests.Profile(B) with { Position = new(9, 1) }]), "fixture-seed");
        Assert.True(created.IsSuccess, created.Error);
        state = created.Value!;
        var definition = new MapDefinition("fixture", "1", "Map", "fixture", new(new(0), new(12, 12, 8)), new(.5m), []);
        var saved = ArenaRules.Admin(state, new(ArenaAction.SaveMap, Reason: "Fixture", Definition: definition));
        Assert.True(saved.IsSuccess, saved.Error);
        var opened = ArenaRules.Admin(saved.Value!, new(ArenaAction.OpenMap, Reason: "Fixture", MapId: definition.Id, MapVersion: definition.Version,
            EncounterId: state.Encounters!.Single().Id, Profiles: [Nav(A), Nav(B)]));
        Assert.True(opened.IsSuccess, opened.Error);
        var wall = new SpatialEntity("wall", "Wall", new(6, 6), new(1, 1, 3), Source: "fixture");
        var updated = ArenaRules.Admin(opened.Value!, new(ArenaAction.UpsertEntity, Reason: "Fixture", Entity: wall));
        Assert.True(updated.IsSuccess, updated.Error);
        return updated.Value!;
    }

    private static NavigationProfile Nav(Guid id) => new(id, SpatialTests.Body, [NavigationMode.Walk], "fixture");
    private static GenerationPlacementEntry Entry(string id, Position3 position) => new(id,
        CombatEngineTests.Profile(Guid.Empty) with { Position = position }, Nav(Guid.Empty));
    internal static GenerationPlacementPlan Plan(CampaignState state, Position3 first, Position3 second)
    {
        var map = state.Arena!.Instance!;
        return new(map.EncounterId, map.Definition.Id, map.Definition.Version, map.GeometryRevision, "Fixture placement",
            [Entry("person-0", first), Entry("person-1", second)]);
    }

    private static CampaignState Fixture()
    {
        var s = new CampaignState(Guid.NewGuid(), "Fixture", 4, [], [], [], [], [], [], [], [], [], Timeline: new());
        var staged = ArenaFixture(s);
        return staged with
        {
            Characters = [.. staged.Characters,
                new(C, "C", "", "", "", false, null, Sheet: CombatEngineTests.Sheet()),
                new(D, "D", "", "", "", false, null, Sheet: CombatEngineTests.Sheet())]
        };
    }

    private static GenerationConfirmedCharacter[] Mapping() => [new("person-0", "person-0", C), new("person-1", "person-1", D)];

    [Fact]
    public void PlacementPreservesEncounterHistoryResourcesAndDynamicMap()
    {
        var state = Fixture();
        var frozen = JsonSerializer.Serialize(state);
        var result = GenerationPlacement.Apply(state, Plan(state, new(3, 3), new(8, 8)), Mapping());
        Assert.True(result.IsSuccess, result.Error);
        var next = result.Value!;
        var prior = state.Encounters!.Single();
        var encounter = next.Encounters!.Single();
        Assert.Equal(4, encounter.Participants.Length);
        Assert.Equal(prior.Participants, encounter.Participants.Take(2).ToArray());
        Assert.Equal(prior.RandomCursor, encounter.RandomCursor);
        Assert.Equal(prior.Seed, encounter.Seed);
        Assert.False(encounter.Started);
        Assert.Same(state.Characters, next.Characters);
        Assert.Same(state.Timeline, next.Timeline);
        Assert.Equal(state.Arena!.Instance!.DynamicEntities, next.Arena!.Instance!.DynamicEntities);
        Assert.Equal(state.Arena!.Instance!.GeometryRevision + 1, next.Arena!.Instance!.GeometryRevision);
        Assert.Equal(frozen, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void OccupiedBlockedOutOfBoundsAndStalePlacementFailWithoutMutation()
    {
        var state = Fixture();
        var frozen = JsonSerializer.Serialize(state);
        foreach (var position in new Position3[] { new(1, 1), new(6, 6), new(3, 3), new(40, 40) })
            Assert.Equal("spatial_invalid_placement", GenerationPlacement.Apply(state, Plan(state, new(3, 3), position), Mapping()).Error);
        var plan = Plan(state, new(3, 3), new(8, 8));
        Assert.Equal("generation_placement_context_changed", GenerationPlacement.Apply(state, plan with { GeometryRevision = -1 }, Mapping()).Error);
        Assert.Equal("invalid_generation_placement", GenerationPlacement.Apply(state, plan, [Mapping()[0]]).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(state));
    }
}
