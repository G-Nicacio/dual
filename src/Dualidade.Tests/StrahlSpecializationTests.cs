using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
using static Dualidade.Tests.StrahlCombatTests;

namespace Dualidade.Tests;

public sealed class StrahlSpecializationTests
{
    public static TalentDefinition[] Catalog => new[] { TalentEffectKind.StrahlProjection, TalentEffectKind.StrahlConcentratedDamage, TalentEffectKind.StrahlProximity, TalentEffectKind.StrahlDevastation }
        .Select((kind, i) => new TalentDefinition("test-dm0" + (i + 1), "Fixture DM0" + (i + 1), "Fixture", 1, 1, [], "Sintético, não importação autoral", "Fixture aprovada", "test-1", true, true,
            MaxUses: i == 3 ? 2 : null, Effects: [new(kind, "Fixture", i == 0 ? 2 : i == 1 ? .15m : i == 3 ? .5m : null)], RestRecharge: i == 3 ? RechargeKind.Short : RechargeKind.None)).ToArray();
    public static CampaignState Talents(CampaignState state, int mask, int uses = 2)
    {
        state = state with { TalentCatalog = Catalog };
        return WithCaster(state, sheet =>
        {
            var locked = sheet.AllocationLocked; sheet = sheet with { AllocationLocked = false };
            for (var i = 0; i < 4; i++)
                if ((mask & (1 << i)) != 0)
                { var result = SheetRules.Change(sheet, new(SheetAction.AcquireTalent, TalentId: Catalog[i].Id), true, Catalog, null); Assert.True(result.IsSuccess, result.Error); sheet = result.Value!; }
            return sheet with { AllocationLocked = locked, Talents = sheet.Talents.Select(t => t.DefinitionId == Catalog[3].Id ? t with { RemainingUses = uses } : t).ToArray() };
        });
    }
    private static CampaignState Position(CampaignState s, decimal distance) => s with
    {
        Encounters = [Encounter(s) with { Participants = Encounter(s).Participants
        .Select(p => p.Profile.CharacterId == B ? p with { Profile = p.Profile with { Position = new(distance) } } : p).ToArray() }]
    };
    private static CampaignState Declare(CampaignState state, bool amplify) => Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "strahl", StrahlAmplified: amplify));

    [Theory]
    [InlineData(0, 60, false, 800)]
    [InlineData(2, 60, false, 920)]
    [InlineData(4, 1.5, false, 1200)]
    [InlineData(6, 1.5, false, 1380)]
    [InlineData(14, 1.5, true, 2070)]
    public void ApprovedMultipliersPreservePrecisionAndNormalCost(int talents, decimal distance, bool amplify, decimal gross)
    {
        var s = Talents(Position(Ready(1000, 20000), distance), talents); var sheet = Character(s, A);
        s = Fire(Declare(s, amplify)); var shot = Assert.Single(Encounter(s).Events!, e => e.Kind == "attack");
        Assert.Equal(gross, shot.Damage!.Gross); Assert.False(shot.Echo); Assert.Null(shot.EchoDie);
        Assert.Equal(sheet.CurrentEnergy - (amplify ? 9375 : 6250), Character(s, A).CurrentEnergy);
    }

    [Theory]
    [InlineData(1.5, 1.5)]
    [InlineData(1.500001, 1.25)]
    [InlineData(3, 1.25)]
    [InlineData(3.000001, 1.1)]
    [InlineData(6, 1.1)]
    [InlineData(6.000001, 1)]
    public void ProximityUsesActualResolutionDistanceAtExactBoundaries(decimal distance, decimal multiplier)
    {
        var s = Talents(Position(Ready(1000, 20000), distance), 4);
        s = Fire(Declare(s, false)); Assert.Equal(800 * multiplier, Assert.Single(Encounter(s).Events!, e => e.Kind == "attack").Damage!.Gross);
    }

    [Fact]
    public void ProximityAfterMovementCriticalMitigationAndLegitimateProjection()
    {
        var s = Talents(Position(Ready(1000, 20000), 8), 15);
        s = Do(s, new(CombatAction.Move, ActorId: A, Destination: new(6.5m)));
        s = s with
        {
            Encounters = [Encounter(s) with { Participants = Encounter(s).Participants.Select(p => p.Profile.CharacterId == B
            ? p with { Profile = p.Profile with { Traits = [new(DamageType.Cursed, Resistant: true)] } } : p).ToArray() }]
        };
        s = Fire(Declare(s, true), 20);
        var shot = Assert.Single(Encounter(s).Events!, e => e.Kind == "attack");
        Assert.Equal(22, shot.AttackTotal); Assert.Equal(3105, shot.Damage!.Gross); Assert.Equal(1552, shot.Damage.Final);
        Assert.False(shot.Echo); Assert.Single(shot.Rolls!); Assert.Equal(1, Character(s, A).Talents.Single(t => t.DefinitionId == Catalog[3].Id).RemainingUses);
        var without = Talents(Ready(1000, 20000), 0); without = Fire(Declare(without, false)); Assert.Equal(15, Assert.Single(Encounter(without).Events!, e => e.Kind == "attack").AttackTotal);
        var forged = Talents(Ready(1000, 20000), 1); forged = WithCaster(forged, x => x with { Talents = [x.Talents[0] with { Version = "wrong" }] });
        forged = Fire(Declare(forged, false)); Assert.Equal(15, Assert.Single(Encounter(forged).Events!, e => e.Kind == "attack").AttackTotal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void AmplificationUsesCommitOnlyAndEnlargedVitalDenominator(int uses)
    {
        var s = Talents(Ready(1000), 8, uses); var before = JsonSerializer.Serialize(s);
        var prepared = StrahlRules.Prepare(Character(s, A), Encounter(s).Participants.First().Profile.Attacks.Single(), false, 0, s.TalentCatalog, true);
        Assert.Equal(before, JsonSerializer.Serialize(s));
        if (uses == 0) { Assert.Equal("strahl_amplification_unavailable", prepared.Error); return; }
        Assert.Equal(717, prepared.Value!.VitalCost); Assert.Equal(4000, prepared.Value.OwnCost);
        s = Declare(s, true); Assert.Equal(uses, Character(s, A).Talents.Single().RemainingUses);
        var pending = JsonSerializer.Serialize(s); var invalid = CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.React, ActorId: B, PhysicalRolls: [new(4, 4)]));
        Assert.False(invalid.IsSuccess); Assert.Equal(pending, JsonSerializer.Serialize(s));
        s = Do(s, new(CombatAction.CancelPending)); Assert.Equal(uses, Character(s, A).Talents.Single().RemainingUses);
        s = Fire(Declare(s, true), 1); Assert.Equal(uses - 1, Character(s, A).Talents.Single().RemainingUses);
        Assert.Equal(283, Character(s, A).CurrentHp); Assert.Equal(0, Character(s, A).CurrentEnergy); Assert.Equal(1000, Character(s, B).CurrentHp);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(2, false)]
    [InlineData(5, false)]
    [InlineData(5, true)]
    public void ExpertIgnoresPartialAndElevatedButNotTotalEffectObstruction(int cover, bool total)
    {
        var obstacle = SpatialTests.Wall() with { BlocksMovement = total, BlocksEffect = total, BlocksVision = total, CoverBonus = cover };
        var s = Arena(WithCaster(Ready(1000, 20000), x => x with { Masteries = [new(MasteryId, 4, 0)] }), entities: [obstacle]);
        var plan = new ActionPlan("test", A, B, "strahl"); var validation = CombatValidation.Attack(s, Encounter(s), plan);
        Assert.Equal(!total, validation.IsSuccess);
        if (!total) { s = ArenaExecutionTests.Execute(s, new(ArenaAction.MoveAndAttack, ActorId: A, TargetId: B, AttackId: "strahl")); s = Fire(s, 10); Assert.True(Assert.Single(Encounter(s).Events!, e => e.Kind == "attack").Hit); }
    }

    public static CampaignState Master(decimal hp = 500, bool arena = true)
    {
        var s = WithCaster(Ready(hp), x => x with { Masteries = [new(MasteryId, 5, 0)] });
        if (arena) s = Arena(s);
        else s = s with { Encounters = [Encounter(s) with { Participants = Encounter(s).Participants.Select(p => p with { Profile = p.Profile with { Position = new(p.Profile.CharacterId == A ? 1 : 9, 5) } }).ToArray() }] };
        return s with { Encounters = [Encounter(s) with { Turn = new(B, MovementRemaining: 10) }] };
    }
    [Theory]
    [InlineData(500, LifeState.Alive)]
    [InlineData(450, LifeState.Dying)]
    [InlineData(400, LifeState.Dead)]
    public void MasterEntryPersistsAndSettlesVitalWithoutSpendingMainOrDefenderReaction(decimal hp, LifeState life)
    {
        var s = Master(hp);
        s = s with
        {
            Encounters = [Encounter(s) with { Participants = Encounter(s).Participants.Select(p => p.Profile.CharacterId == A
            ? p with { Profile = p.Profile with { ReactionCapacity = 2 } } : p).ToArray() }]
        };
        var move = new ArenaChange(ArenaAction.Move, ActorId: B, Destination: new(3, 5));
        s = ArenaExecutionTests.Execute(s, move); Assert.Equal("arena-movement", Encounter(s).Pending!.Kind); Assert.Contains("strahl", Encounter(s).Pending!.EligibleAttackIds!);
        Assert.InRange(StrahlTalentRules.Distance(s, Encounter(s), A, B), 1.99999m, 2.00001m);
        s = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(s))!;
        s = Do(s, new(CombatAction.React, ActorId: A, Defense: DefenseChoice.Opportunity, AttackId: "strahl", PhysicalRolls: [new(20, 15)]));
        Assert.Equal(life, Character(s, A).Resources!.Health!.Life); Assert.Equal(200, Character(s, B).CurrentHp);
        Assert.True(Encounter(s).Turn!.MainAvailable); Assert.Equal(1, Encounter(s).Participants.Single(p => p.Profile.CharacterId == A).ReactionsUsed);
        Assert.Equal(0, Encounter(s).Participants.Single(p => p.Profile.CharacterId == B).ReactionsUsed); Assert.True(s.Arena!.Instance!.Trajectory!.NeedsConfirmation);
        s = ArenaExecutionTests.Execute(s, new(ArenaAction.Continue, ActorId: B)); Assert.Null(Encounter(s).Pending); Assert.Single(Encounter(s).Events!, e => e.Kind == "opportunity_attack");
        Assert.Equal(new Position3(3, 5), CombatValidation.Participant(Encounter(s), B).Profile.Position);
    }

    [Theory]
    [InlineData("rank")]
    [InlineData("reaction")]
    [InlineData("access")]
    [InlineData("energy")]
    public void MasterEntryDoesNotOpenUnavailableReaction(string missing)
    {
        var s = Master();
        if (missing == "rank") s = WithCaster(s, x => x with { Masteries = [new(MasteryId, 4, 0)] });
        if (missing == "access") s = WithCaster(s, x => x with { RacialIdentity = null });
        if (missing == "energy") s = WithCaster(s, x => x with { Resources = x.Resources! with { ControlLevel = 0 } });
        if (missing == "reaction") s = s with { Encounters = [Encounter(s) with { Participants = Encounter(s).Participants.Select(p => p.Profile.CharacterId == A ? p with { ReactionsUsed = 1 } : p).ToArray() }] };
        s = ArenaExecutionTests.Execute(s, new(ArenaAction.Move, ActorId: B, Destination: new(3, 5))); Assert.Null(Encounter(s).Pending);
        Assert.Equal(4000, Character(s, A).CurrentEnergy); Assert.True(Encounter(s).Turn!.MainAvailable);
    }

    [Fact]
    public void ManualGeometryMasterUsesSameEntryAndNoRepeatedOpportunity()
    {
        var s = Master(arena: false); s = Do(s, new(CombatAction.Move, ActorId: B, Destination: new(2, 5))); Assert.Contains("strahl", Encounter(s).Pending!.EligibleAttackIds!);
        s = Do(s, new(CombatAction.React, ActorId: A, Defense: DefenseChoice.Opportunity, AttackId: "strahl", PhysicalRolls: [new(20, 15)]));
        Assert.Null(Encounter(s).Pending); Assert.Equal(new Position3(2, 5), CombatValidation.Participant(Encounter(s), B).Profile.Position);
        Assert.Single(Encounter(s).Events!, e => e.Kind == "opportunity_attack");
    }

    [Fact]
    public void MasterStopsDyingMoverAndNeverTriggersWithoutAnEntry()
    {
        var s = Master(); s = s with
        {
            Characters = s.Characters.Select(c => c.Id == B ? c with
            {
                Sheet = c.Sheet! with
                {
                    CurrentHp = 100,
                    Resources = c.Sheet.Resources! with { Health = HealthRules.Initialize(c.Sheet with { CurrentHp = 100 }) }
                }
            } : c).ToList()
        };
        s = ArenaExecutionTests.Execute(s, new(ArenaAction.Move, ActorId: B, Destination: new(3, 5)));
        s = Do(s, new(CombatAction.React, ActorId: A, Defense: DefenseChoice.Opportunity, AttackId: "strahl", PhysicalRolls: [new(20, 15)]));
        Assert.Null(s.Arena!.Instance!.Trajectory); Assert.Equal(0, Character(s, B).CurrentHp); Assert.Null(Encounter(s).Pending);
        var outside = ArenaExecutionTests.Execute(Master(), new(ArenaAction.Move, ActorId: B, Destination: new(8, 5))); Assert.Null(Encounter(outside).Pending);
        var inside = Master(); inside = ArenaRules.Admin(inside, new(ArenaAction.PlaceToken, Reason: "Fixture", ActorId: B, Destination: new(3, 5))).Value!;
        inside = ArenaExecutionTests.Execute(inside, new(ArenaAction.Move, ActorId: B, Destination: new(2.8m, 5))); Assert.Null(Encounter(inside).Pending);
    }

    [Fact]
    public void AmplificationIsPinnedInArenaPlanAndDuringReactionAndInvalidDataStayDisabled()
    {
        var s = Arena(Talents(Ready(1000, 20000), 8)); var c = new ArenaChange(ArenaAction.MoveAndAttack, ActorId: A, TargetId: B, AttackId: "strahl");
        var plain = ArenaExecutionTests.Plan(s, c); var amplified = ArenaExecutionTests.Plan(s, c with { StrahlAmplified = true });
        Assert.NotEqual(plain.Fingerprint, amplified.Fingerprint);
        Assert.Equal("spatial_plan_changed", SpatialExecution.Apply(s, Guid.NewGuid(), c with { PlanFingerprint = plain.Fingerprint, StrahlAmplified = true }, amplified, "fixture").Error);
        s = ArenaExecutionTests.Execute(s, c with { StrahlAmplified = true }); Assert.True(Encounter(s).Pending!.Plan.StrahlAmplified);
        s = Fire(s, 1); Assert.Equal(625, Character(s, A).CurrentEnergy); Assert.Equal(1, Character(s, A).Talents.Single().RemainingUses);
        var invalid = Catalog[3] with { MaxUses = 3 }; Assert.False(SheetCatalog.ValidateTalents([invalid]).IsSuccess);
    }

    [Fact]
    public void MasterDoesNotRevealUnlocatedOrUnauthorizedMover()
    {
        var s = Master(); s = s with
        {
            Arena = s.Arena! with
            {
                Instance = s.Arena.Instance! with
                { Profiles = s.Arena.Instance.Profiles.Select(p => p.CharacterId == B ? p with { PublicPosition = false } : p).ToArray() }
            }
        };
        s = ArenaExecutionTests.Execute(s, new(ArenaAction.Move, ActorId: B, Destination: new(3, 5))); Assert.Null(Encounter(s).Pending);
        var known = Guid.NewGuid(); var hidden = Guid.NewGuid(); s = Master();
        s = s with
        {
            Members = [new(A, CampaignRole.GameMaster), new(known, CampaignRole.Player), new(hidden, CampaignRole.Player)],
            Access = [new(A, known, true), new(A, hidden, true)],
            Grants = [new(B, known)],
            Characters = s.Characters.Select(c => c.Id == B ? c with { CampaignVisible = false } : c).ToList()
        };
        s = ArenaExecutionTests.Execute(s, new(ArenaAction.Move, ActorId: B, Destination: new(3, 5))); Assert.NotNull(Encounter(s).Pending);
        Assert.NotNull(Dualidade.Application.CombatProjection.Project(s, known).Single().Reaction);
        Assert.Null(Dualidade.Application.CombatProjection.Project(s, hidden).Single().Reaction);
        s = Master(); var owner = Guid.NewGuid(); s = s with
        {
            Members = [.. s.Members, new(owner, CampaignRole.Player)],
            Access = [new(A, owner, true)],
            Characters = s.Characters.Select(c => c.Id == B ? c with { CampaignVisible = false } : c).ToList()
        };
        s = ArenaExecutionTests.Execute(s, new(ArenaAction.Move, ActorId: B, Destination: new(3, 5))); Assert.Null(Encounter(s).Pending);
    }

    [Theory]
    [InlineData(RestEligibility.Short, 3600)]
    [InlineData(RestEligibility.Long, 28800)]
    public void ExistingAuthorizedRestRestoresDevastation(RestEligibility eligibility, decimal duration)
    {
        var s = Talents(Ready(1000, 20000), 8, 0) with { Encounters = [] };
        var r = ResourceEngine.Apply(s, Guid.NewGuid(), A, new(ResourceAction.Rest, Rest: new(duration,
            [new(A, [new(0, duration, ActivityKind.Sleep)], Eligibility: eligibility, ApprovalReason: "Fixture autorizada")]), Reason: "Fixture"));
        Assert.True(r.IsSuccess, r.Error); s = r.Value!;
        Assert.Equal(2, Character(s, A).Talents.Single().RemainingUses);
    }
}
