using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class CombatManeuverTieTests
{
    private static readonly DiceRoll[] TieThenWin =
    [
        new(20, 10), new(20, 10),
        new(20, 7), new(20, 7),
        new(20, 15), new(20, 14)
    ];

    private static Position3? Destination(ManeuverKind kind) => kind switch
    {
        ManeuverKind.Push => new(3),
        ManeuverKind.Pull => new(0),
        ManeuverKind.Throw => new(3),
        _ => null
    };

    private static Position3 RequiredDestination(ManeuverKind kind) =>
        Destination(kind) ?? throw new ArgumentOutOfRangeException(nameof(kind));

    private static DefenseChoice Defense(ManeuverKind kind) =>
        kind == ManeuverKind.Feint ? DefenseChoice.None : DefenseChoice.Strength;

    private static CombatChange Plan(ManeuverKind kind) =>
        new(CombatAction.Maneuver, ActorId: A, TargetId: B, Maneuver: kind,
            Destination: Destination(kind), Reason: "Fixture P1-B");

    private static CombatChange Response(ManeuverKind kind, DiceRoll[]? rolls) =>
        new(CombatAction.React, ActorId: B, Defense: Defense(kind),
            PhysicalRolls: rolls, Reason: "Fixture P1-B");

    private static CampaignState Ready(ManeuverKind kind, decimal targetPhysicalPenalty = 0m)
    {
        var actorProfile = Profile(A) with
        {
            ManeuverApprovals = [new(kind, B, "Fixture P1-B")],
            ThrowRangeMetres = kind == ManeuverKind.Throw ? 5 : null
        };
        var targetProfile = Profile(B, x: 1);
        var state = Setup(pa: actorProfile, pb: targetProfile);
        var encounter = Encounter(state);

        var participants = encounter.Participants.Select(participant =>
        {
            if (participant.Profile.CharacterId == B && targetPhysicalPenalty != 0m)
                return participant with
                {
                    Conditions = [new("fixture-physical-penalty", "fixture-physical-penalty",
                        "Fixture P1-B", PhysicalPenalty: targetPhysicalPenalty)]
                };

            if (participant.Profile.CharacterId == B
                && (kind is ManeuverKind.Immobilize or ManeuverKind.Throw))
                return participant with
                {
                    Conditions = [new("fixture-grappled", "grappled", "Fixture P1-B", A, Remaining: 2)]
                };

            if (participant.Profile.CharacterId == A && kind == ManeuverKind.Escape)
                return participant with
                {
                    Conditions = [new("fixture-grappled", "grappled", "Fixture P1-B", B, Remaining: 2)]
                };

            if (participant.Profile.CharacterId == B && kind == ManeuverKind.Disarm)
                return participant with
                {
                    Profile = participant.Profile with
                    {
                        Attacks = [Attack() with { WeaponId = "p1b-weapon" }]
                    }
                };

            return participant;
        }).ToArray();

        state = state with { Encounters = [encounter with { Participants = participants }] };

        if (kind == ManeuverKind.Disarm)
        {
            var model = new ItemModel("p1b-weapon-model", "1", "Espada sintética P1-B",
                ItemKind.Weapon, "Fixture P1-B", true, AssetVisibility.Controller,
                WeightKg: 1m, MaximumIntegrity: 100m,
                Weapon: new("long-blades", [new(1, 6)], [AttributeKind.Strength], 2, 1));
            var item = new ItemInstance("p1b-weapon", model.Id, model.Version, model.Name,
                B, "mão", null, 100m, WeightKg: 1m);
            state = state with
            {
                Assets = new AssetState(Catalog: new AssetCatalog(Items: [model]), Items: [item])
            };
        }

        return state;
    }

    private static void AssertSuccessfulEffect(CampaignState state, ManeuverKind kind)
    {
        var encounter = Encounter(state);
        var actor = encounter.Participants.Single(participant => participant.Profile.CharacterId == A);
        var target = encounter.Participants.Single(participant => participant.Profile.CharacterId == B);

        switch (kind)
        {
            case ManeuverKind.Grapple:
                Assert.Contains(target.Conditions ?? [],
                    condition => condition.DefinitionId == "grappled" && condition.SourceCharacter == A);
                break;
            case ManeuverKind.Trip:
                Assert.Contains(target.Conditions ?? [], condition => condition.DefinitionId == "prone");
                break;
            case ManeuverKind.Push:
            case ManeuverKind.Pull:
            case ManeuverKind.Throw:
                Assert.Equal(RequiredDestination(kind), target.Profile.Position);
                break;
            case ManeuverKind.Disarm:
                Assert.Equal("chão", state.Assets!.Items!.Single(item => item.Id == "p1b-weapon").Position);
                break;
            case ManeuverKind.Feint:
                Assert.Equal(A, target.FeintedBy);
                break;
            case ManeuverKind.Immobilize:
                Assert.Contains(target.Conditions ?? [], condition => condition.DefinitionId == "immobilized");
                break;
            case ManeuverKind.Escape:
                Assert.DoesNotContain(actor.Conditions ?? [],
                    condition => (condition.DefinitionId is "grappled" or "immobilized")
                        && condition.SourceCharacter == B);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }

    [Theory]
    [InlineData(ManeuverKind.Grapple)]
    [InlineData(ManeuverKind.Trip)]
    [InlineData(ManeuverKind.Push)]
    [InlineData(ManeuverKind.Pull)]
    [InlineData(ManeuverKind.Disarm)]
    [InlineData(ManeuverKind.Feint)]
    [InlineData(ManeuverKind.Immobilize)]
    [InlineData(ManeuverKind.Escape)]
    [InlineData(ManeuverKind.Throw)]
    public void EveryManeuverRerollsBothDiceUntilTotalsDiffer(ManeuverKind kind)
    {
        var state = Ready(kind);
        var initialCursor = Encounter(state).RandomCursor;
        state = Do(state, Plan(kind));
        Assert.True(Encounter(state).Turn!.MainAvailable);

        var result = CombatEngine.Apply(state, Guid.Parse("00000000-0000-4000-8000-000000000137"),
            Response(kind, TieThenWin));
        Assert.True(result.IsSuccess, result.Error);

        var resolved = result.Value!;
        var encounter = Encounter(resolved);
        Assert.Equal(initialCursor + TieThenWin.Length, encounter.RandomCursor);
        Assert.False(encounter.Turn!.MainAvailable);
        Assert.True(encounter.Turn.Acted);

        var maneuverEvent = Assert.Single(encounter.Events!, evt => evt.Kind == "maneuver");
        Assert.Equal(TieThenWin, maneuverEvent.Rolls);
        Assert.Equal(15, maneuverEvent.Natural);
        Assert.True(maneuverEvent.Hit);
        Assert.True(maneuverEvent.PhysicalDice);
        AssertSuccessfulEffect(resolved, kind);
    }

    [Fact]
    public void EqualTotalsWithDifferentFacesRerollBoth()
    {
        var state = Ready(ManeuverKind.Grapple, targetPhysicalPenalty: -2m);
        var actor = Character(state, A);
        var target = Character(state, B);
        var actorModifier = CombatMath.Mod(actor, AttributeKind.Strength)
            + CombatMath.Skill(actor, "athletics", state);
        var targetPenalty = CombatValidation.Participant(Encounter(state), B)
            .Conditions!.Sum(condition => condition.PhysicalPenalty);
        var targetModifier = CombatMath.Mod(target, AttributeKind.Strength)
            + CombatMath.Skill(target, "athletics", state) + targetPenalty;
        var targetTieFace = checked((int)(10m + actorModifier - targetModifier));
        Assert.InRange(targetTieFace, 1, 20);
        Assert.NotEqual(10, targetTieFace);
        Assert.Equal(10m + actorModifier, targetTieFace + targetModifier);

        var rolls = new[]
        {
            new DiceRoll(20, 10), new DiceRoll(20, targetTieFace),
            new DiceRoll(20, 15), new DiceRoll(20, 14)
        };
        var initialCursor = Encounter(state).RandomCursor;
        state = Do(state, Plan(ManeuverKind.Grapple));
        var result = CombatEngine.Apply(state, Guid.Parse("00000000-0000-4000-8000-000000000138"),
            Response(ManeuverKind.Grapple, rolls));
        Assert.True(result.IsSuccess, result.Error);

        var encounter = Encounter(result.Value!);
        Assert.Equal(initialCursor + rolls.Length, encounter.RandomCursor);
        var maneuverEvent = Assert.Single(encounter.Events!, evt => evt.Kind == "maneuver");
        Assert.Equal(rolls, maneuverEvent.Rolls);
        Assert.Equal(15, maneuverEvent.Natural);
        Assert.Equal(15m + actorModifier, maneuverEvent.AttackTotal);
        Assert.True(maneuverEvent.Hit);
    }

    [Fact]
    public void SeededRngTieRerollsBothAndReplayIsDeterministic()
    {
        var state = Ready(ManeuverKind.Grapple);
        var encounter = Encounter(state);
        Assert.Equal(2, encounter.RandomCursor);
        state = state with
        {
            Encounters = [encounter with { Seed = "p1b-maneuver-tie-37" }]
        };
        state = Do(state, Plan(ManeuverKind.Grapple));
        var initialCursor = Encounter(state).RandomCursor;
        var response = Response(ManeuverKind.Grapple, null);
        var commandId = Guid.Parse("00000000-0000-4000-8000-000000000139");

        var first = CombatEngine.Apply(state, commandId, response);
        Assert.True(first.IsSuccess, first.Error);
        var resolved = first.Value!;
        var resultEncounter = Encounter(resolved);
        Assert.Equal(initialCursor + 4, resultEncounter.RandomCursor);
        var maneuverEvent = Assert.Single(resultEncounter.Events!, evt => evt.Kind == "maneuver");
        Assert.Equal(new[] { 12, 12, 16, 12 }, maneuverEvent.Rolls!.Select(roll => roll.Value).ToArray());
        Assert.False(maneuverEvent.PhysicalDice);
        Assert.Equal(16, maneuverEvent.Natural);
        Assert.True(maneuverEvent.Hit);

        var replay = CombatEngine.Apply(state, commandId, response);
        Assert.True(replay.IsSuccess, replay.Error);
        Assert.Equal(JsonSerializer.Serialize(resolved), JsonSerializer.Serialize(replay.Value));
    }

    [Fact]
    public void IncompleteManualRerollSequenceFailsAtomically()
    {
        var state = Ready(ManeuverKind.Grapple);
        state = Do(state, Plan(ManeuverKind.Grapple));
        var before = JsonSerializer.Serialize(state);

        var result = CombatEngine.Apply(state, Guid.Parse("00000000-0000-4000-8000-000000000140"),
            Response(ManeuverKind.Grapple, [new(20, 10), new(20, 10)]));

        Assert.False(result.IsSuccess);
        Assert.Equal("invalid_physical_rolls", result.Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void UnusedManualRollsAfterNonTieFailAtomically()
    {
        var state = Ready(ManeuverKind.Grapple);
        state = Do(state, Plan(ManeuverKind.Grapple));
        var before = JsonSerializer.Serialize(state);

        var result = CombatEngine.Apply(state, Guid.Parse("00000000-0000-4000-8000-000000000141"),
            Response(ManeuverKind.Grapple, [new(20, 15), new(20, 10), new(20, 20), new(20, 20)]));

        Assert.False(result.IsSuccess);
        Assert.Equal("invalid_physical_rolls", result.Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }
}

public sealed class CombatManeuverKotwicaTieTests
{
    private static readonly DiceRoll[] TieThenWin =
    [
        new(20, 10), new(20, 10),
        new(20, 7), new(20, 7),
        new(20, 15), new(20, 14)
    ];

    [Fact]
    public void KotwicaIsCommittedAndChargedOnlyOnceAcrossRerolls()
    {
        var state = RacialArsenalTests.Both(RacialArsenalTests.Ready(rank: 5));
        var encounter = Encounter(state);
        var participants = encounter.Participants.Select(participant =>
            participant.Profile.CharacterId == A
                ? participant with
                {
                    Profile = participant.Profile with
                    {
                        ManeuverApprovals = [new(ManeuverKind.Push, B, "Fixture P1-B")]
                    }
                }
                : participant).ToArray();
        state = state with { Encounters = [encounter with { Participants = participants }] };

        state = Do(state, new(CombatAction.Maneuver, ActorId: A, TargetId: B,
            Maneuver: ManeuverKind.Push, Destination: new(3), Reason: "Fixture P1-B"));
        state = Do(state, RacialArsenalTests.Use(RacialCapabilityKind.Kotwica, actor: B));
        var energyAfterCommit = Character(state, B).CurrentEnergy;
        var initialCursor = Encounter(state).RandomCursor;

        var result = CombatEngine.Apply(state, Guid.Parse("00000000-0000-4000-8000-000000000142"),
            new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Strength,
                PhysicalRolls: TieThenWin, Reason: "Fixture P1-B"));
        Assert.True(result.IsSuccess, result.Error);

        var resolved = result.Value!;
        var resolvedEncounter = Encounter(resolved);
        var target = CombatValidation.Participant(resolvedEncounter, B);
        Assert.Equal(initialCursor + TieThenWin.Length, resolvedEncounter.RandomCursor);
        Assert.Equal(1, target.ReactionsUsed);
        Assert.Equal(energyAfterCommit, Character(resolved, B).CurrentEnergy);
        Assert.False(resolvedEncounter.Turn!.MainAvailable);
        Assert.Equal(new Position3(1), target.Profile.Position);
        var maneuverEvent = Assert.Single(resolvedEncounter.Events!, evt => evt.Kind == "maneuver");
        Assert.Equal(TieThenWin, maneuverEvent.Rolls);
        Assert.True(maneuverEvent.Hit);
    }
}
