using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
using static Dualidade.Tests.ArenaExecutionTests;

namespace Dualidade.Tests;

public sealed class ReviewedMobilityTests
{
    private static SpatialEntity Terrain(bool conventional = true) => new("rough", "Terreno", new(6, 6), new(12, 12, 3), false, false, false,
        TerrainMultiplier: 2, Public: true, Source: "fixture", ConventionalDifficultTerrain: conventional);

    private static CampaignState WithMobility(CampaignState state, string? revoked = null)
    {
        var definitions = ReviewedMobility.Definitions();
        state = state with { TalentCatalog = definitions, TalentRevisionHistory = [], TalentExecutorAuthorizations = [] };
        foreach (var definition in definitions)
        {
            var result = TalentExecutorRules.SetAuthorization(state, new(definition.Id, definition.Version), A, "fixture", definition.Id != revoked);
            Assert.True(result.IsSuccess, result.Error);
            state = result.Value!;
        }
        return state with
        {
            Characters = state.Characters.Select(c => c.Id == A ? c with
            {
                Sheet = c.Sheet! with { Talents = definitions.Select(d => new TalentAcquisition(d.Id, d.Version, d.Cost)).ToArray() }
            } : c).ToList()
        };
    }

    [Fact]
    public void OnlyExactReviewedNodesCanBeAuthorizedAndNoneEnterStarterPool()
    {
        var definitions = ReviewedMobility.Definitions();
        Assert.Equal(new[] { "MB06", "MB07", "MB09" }, definitions.Select(d => d.Id));
        Assert.Equal(new[] { "MB06" }, definitions[1].Prerequisites);
        Assert.Equal(new[] { "MB07" }, definitions[2].Prerequisites);
        foreach (var definition in definitions)
        {
            Assert.True(SheetCatalog.ValidateStandaloneTalent(definition).IsSuccess);
            Assert.False(SheetCatalog.ValidateStandaloneTalent(definition with { Description = "altered" }).IsSuccess);
            Assert.False(SheetCatalog.ValidateStandaloneTalent(definition with { Effects = [] }).IsSuccess);
        }
        var state = WithMobility(Setup());
        Assert.DoesNotContain(ReviewedStarterTalents.Policies(state), p => definitions.Any(d => d.Id == p.Definition.Id));
        Assert.DoesNotContain(Dualidade.Rules.Generation.ReviewedStudyGenerationPilot.Policies(state), p => definitions.Any(d => d.Id == p.Definition.Id));
    }

    [Fact]
    public void OnlyExplicitConventionalNonblockingTerrainCanBeClassifiedAndProfileCannotBeSubmitted()
    {
        var terrain = Terrain();
        Assert.True(ArenaRules.EntityValid(terrain));
        Assert.False(ArenaRules.EntityValid(terrain with { BlocksMovement = true }));
        Assert.False(ArenaRules.EntityValid(terrain with { TerrainMode = NavigationMode.Climb }));
        Assert.False(ArenaRules.EntityValid(terrain with { TerrainMultiplier = 3 }));
        var state = SetupArena([terrain]);
        var map = state.Arena!.Instance!;
        Assert.Equal("invalid_navigation_profile", ArenaRules.Admin(state, new(ArenaAction.OpenMap, Reason: "fixture", MapId: map.Definition.Id,
            MapVersion: map.Definition.Version, EncounterId: map.EncounterId,
            Profiles: map.Profiles.Select(p => p with { ReviewedLightSteps = true }).ToArray())).Error);
        var old = Terrain(false);
        Assert.DoesNotContain("ConventionalDifficultTerrain", JsonSerializer.Serialize(old));
        Assert.DoesNotContain("ReviewedLightSteps", JsonSerializer.Serialize(map.Profiles[0]));
    }

    [Theory]
    [InlineData(NavigationMode.Walk, true, 3)]
    [InlineData(NavigationMode.Walk, false, 4)]
    [InlineData(NavigationMode.Fly, true, 4)]
    [InlineData(NavigationMode.Climb, true, 8)]
    [InlineData(NavigationMode.Swim, true, 8)]
    public void LightStepsOnlyChangesConventionalWalkingCost(NavigationMode mode, bool conventional, decimal expected)
    {
        var state = WithMobility(Setup());
        var profile = ReviewedMobility.Profile(state, Character(state, A), SpatialTests.Profile([mode]));
        var scene = SpatialTests.Scene([Terrain(conventional)]);
        var from = new Position3(1, 5);
        var to = new Position3(3, 5);
        Assert.Equal(expected, SpatialService.Cost(scene, profile, from, to, mode, 1));
        Assert.Equal(expected * 2, SpatialService.Cost(scene, profile, from, to, mode, 2));
        if (mode == NavigationMode.Fly)
            Assert.Equal(expected / 2, SpatialService.Cost(scene, profile with { RacialFlightMultiplier = 2 }, from, to, mode, 1));
    }

    [Fact]
    public void OverlappingUnclassifiedRestrictionStillWinsAndCollisionRemains()
    {
        var state = WithMobility(Setup());
        var profile = ReviewedMobility.Profile(state, Character(state, A), SpatialTests.Profile());
        var from = new Position3(1, 5);
        var to = new Position3(3, 5);
        var scene = SpatialTests.Scene([Terrain(), Terrain(false) with { Id = "other", TerrainMultiplier = 3 }]);
        Assert.Equal(6, SpatialService.Cost(scene, profile, from, to, NavigationMode.Walk, 1));
        var wall = SpatialTests.Wall() with { Position = new(2, 5) };
        Assert.False(SpatialService.Segment(scene with { Entities = [Terrain(), wall] }, profile, from, to));
        Assert.False(SpatialService.ModeValid(scene, profile, from, to with { Z = 1 }, NavigationMode.Walk));
    }

    [Fact]
    public void ReachableRegionAndPlanUseSameRevisedTerrainPrice()
    {
        var state = WithMobility(Setup());
        var plain = SpatialTests.Profile();
        var reviewed = ReviewedMobility.Profile(state, Character(state, A), plain);
        var scene = SpatialTests.Scene([Terrain()]);
        var target = new Position3(3, 5);
        var old = NavigationService.Reachable(scene, plain, NavigationMode.Walk, 3);
        var actual = NavigationService.Reachable(scene, reviewed, NavigationMode.Walk, 3);
        Assert.True(old.IsSuccess, old.Error);
        Assert.True(actual.IsSuccess, actual.Error);
        Assert.DoesNotContain(target, old.Value!);
        Assert.Contains(target, actual.Value!);
        var plan = NavigationService.Plan(scene, reviewed, NavigationMode.Walk, target, 3);
        Assert.True(plan.IsSuccess, plan.Error);
        Assert.True(plan.Value!.CanComplete);
        Assert.Equal(3, plan.Value.Cost);
    }

    [Fact]
    public void DoskonaloscAndKotwicaRetainTheirOwnRules()
    {
        var state = RacialArsenalTests.Ready(map: true);
        state = RacialCapabilityRules.Store(state, A, [new("dosk", RacialArsenalTests.Pin(RacialCapabilityKind.Doskonalosc), RacialCapabilityKind.Doskonalosc, 0, null, 5, "Fixture")]);
        var enabled = WithMobility(state);
        var original = Character(state, A);
        var changed = Character(enabled, A);
        Assert.True(RacialCapabilityRules.Doskonalosc(changed));
        Assert.Equal(RacialArsenalReactions.ForcedFraction(original, 2), RacialArsenalReactions.ForcedFraction(changed, 2));
        Assert.Equal(.15m, RacialArsenalReactions.ForcedFraction(changed, 2));
        var raw = state.Arena!.Instance!.Profiles.Single(p => p.CharacterId == A);
        var baseFlight = RacialCapabilityRules.FlightProfile(state, Encounter(state), raw);
        var reviewedFlight = ReviewedMobility.Profile(enabled, changed, RacialCapabilityRules.FlightProfile(enabled, Encounter(enabled), raw));
        Assert.Equal(baseFlight.Modes, reviewedFlight.Modes);
        Assert.Equal(baseFlight.RacialFlightMultiplier, reviewedFlight.RacialFlightMultiplier);
        Assert.Equal(1.5m, reviewedFlight.RacialFlightMultiplier);
        var scene = SpatialTests.Scene([Terrain()]);
        Assert.Equal(SpatialService.Cost(scene, baseFlight, new(1, 5), new(3, 5), NavigationMode.Fly, 1),
            SpatialService.Cost(scene, reviewedFlight, new(1, 5), new(3, 5), NavigationMode.Fly, 1));
    }

    [Fact]
    public void ActualMovementChargesResidualBudgetAndRequotesAfterRevocation()
    {
        var state = WithMobility(SetupArena([Terrain()]));
        var initial = CombatMovement.Remaining(state, Encounter(state));
        var change = new ArenaChange(ArenaAction.Move, ActorId: A, Destination: new(3, 5));
        var first = Plan(state, change);
        Assert.Equal(3, first.Cost);
        state = Execute(state, change);
        Assert.Equal(3, Encounter(state).Turn!.MovementSpent);
        Assert.Equal(initial - 3, CombatMovement.Remaining(state, Encounter(state)));
        var next = change with { Destination = new(5, 5) };
        var quote = Plan(state, next);
        var definition = ReviewedMobility.Definitions()[0];
        state = TalentExecutorRules.SetAuthorization(state, new(definition.Id, definition.Version), A, "fixture revoke", false).Value!;
        var fresh = Plan(state, next);
        Assert.Equal(4, fresh.Cost);
        Assert.NotEqual(quote.Fingerprint, fresh.Fingerprint);
        state = Execute(state, next);
        Assert.Equal(7, Encounter(state).Turn!.MovementSpent);
        Assert.Equal(initial - 7, CombatMovement.Remaining(state, Encounter(state)));
        Assert.True(Encounter(state).Turn!.MainAvailable);
    }

    [Theory]
    [InlineData(null, 3, 35)]
    [InlineData("MB06", 0, 70)]
    [InlineData("MB07", 0, 70)]
    [InlineData("MB09", 3, 70)]
    public void ContextAndFallRequireTransitiveAuthorization(string? revoked, int bonus, decimal expected)
    {
        var state = WithMobility(Setup(), revoked);
        var sheet = Character(state, A);
        var baseline = CombatMath.Skill(sheet, "acrobatics", state);
        Assert.Equal(baseline + bonus, CombatMath.Skill(sheet, "acrobatics", state, ReviewedCheckContext.MovementAcrobatics));
        Assert.Equal(baseline, CombatMath.Skill(sheet, "acrobatics", state, ReviewedCheckContext.FallOrForcedMovement));
        Assert.Equal(0, ReviewedStarterTalents.ContextBonus(state, sheet, ReviewedCheckContext.MovementAcrobatics, "athletics"));
        Assert.Equal(expected, ReviewedMobility.FallDamage(state, sheet, 103));
        Assert.Equal(0, ReviewedMobility.FallDamage(state, sheet, 3));
    }

    [Fact]
    public void ActualRacialFallReducesDamageOnlyOnceAndDoesNotChangeKotwicaOrFlight()
    {
        CampaignState Falling(bool enabled)
        {
            var state = WithMobility(RacialArsenalTests.Ready(map: true), enabled ? null : "MB09");
            var before = Encounter(state);
            state = state with
            {
                Encounters = [before with { Participants = before.Participants.Select(p => p.Profile.CharacterId == A ? p with
                { Anatomy = [new("wings", "Asas", false)], Profile = p.Profile with { Position = new(0, 0, 13) } } : p).ToArray() }]
            };
            var sheet = Character(state, A);
            var hp = sheet.CurrentHp;
            var expected = RacialFallRules.Damage(13, SheetRules.HpMaximum(sheet) * (enabled ? .5m : 1m));
            var fraction = RacialArsenalReactions.ForcedFraction(sheet, 2);
            state = Do(state, new(CombatAction.EndTurn, ActorId: A));
            Assert.Equal(hp - expected, Character(state, A).CurrentHp);
            Assert.Equal(fraction, RacialArsenalReactions.ForcedFraction(Character(state, A), 2));
            Assert.Equal(new Position3(0), Encounter(state).Participants.Single(p => p.Profile.CharacterId == A).Profile.Position);
            state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
            state = new CombatSession(state, Encounter(state), Guid.NewGuid(), null).Finish();
            Assert.Single(Encounter(state).Events!, ev => ev.Kind == "racial_fall_settled");
            return state;
        }
        var old = Falling(false);
        var changed = Falling(true);
        Assert.True(Character(changed, A).CurrentHp > Character(old, A).CurrentHp);
    }
}
