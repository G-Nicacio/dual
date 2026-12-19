using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class TrwanieLifecycleTests
{
    public const string Id = "test-trwanie", Mastery = "test-trwanie-mastery";
    public static readonly DefinitionPin Pin = new(Id, "test-1");
    public static ManifestationDefinition Definition => new(Id, Pin.Version, "Trwanie sintético", "", "",
        ManifestationCategory.Racial, new(EntityKind.Character), new([], MasteryId: Mastery, Eligible: true, Known: true),
        new(ActivationKind.Active, "bonus"), new("self", Resolution: ResolutionKind.Automatic, Trwanie: true),
        new(Unit: "globalRound", Tick: "end", Termination: "encounter"), [], "Fixture L06-D/E", true,
        EnergyPolicyIds: ["trwanie-act"], MaintenancePolicyIds: ["trwanie-upkeep"], Visibility: AssetVisibility.Controller);
    public static CampaignState Ready(int rank = 5, int control = 4)
    {
        var sheet = TrwanieTests.Wounded() with { CurrentEnergy = 20000, Masteries = [new(Mastery, rank, 0)] };
        sheet = sheet with
        {
            Secrets = sheet.Secrets with { EnergyStock = 1000000 },
            RacialIdentity = new(RacialOrigin.PureGoddess, RacialEnergyNature.Divine, null, "Fixture"),
            Resources = sheet.Resources! with
            {
                ControlLevel = control,
                ControlOverride = null,
                Policies = [
                new("trwanie-act", "Ativação Trwanie", "test-1", EnergyCategory.Conventional, 3000, KnownToController: true, ManifestationId: Id, Source: "fixture"),
                new("trwanie-upkeep", "Manutenção Trwanie", "test-1", EnergyCategory.Conventional, 400, KnownToController: true, SurchargeApplies: false, Maintenance: true, ManifestationId: Id, Source: "fixture")]
            }
        };
        var s = Setup(a: sheet, pb: Profile(B, Attack(damage: 200, bonus: 50), x: 1));
        return s with
        {
            Assets = s.Assets! with { Catalog = new(Manifestations: [Definition]), Scopes = [new(Encounter(s).ScopeId!, 0, null, [Pin])] },
            Encounters = [Encounter(s) with { Participants = Encounter(s).Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with { Trwanie = Pin } } : p).ToArray() }]
        };
    }
    public static CampaignState Activate(CampaignState s) => Do(s, new(CombatAction.ActivateTrwanie, ActorId: A));
    public static CampaignState Round(CampaignState s) { s = Do(s, new(CombatAction.EndTurn, ActorId: A)); return Do(s, new(CombatAction.EndTurn, ActorId: B)); }
    private static CampaignState SheetChange(CampaignState s, Func<SheetState, SheetState> f) => s with { Characters = s.Characters.Select(c => c.Id == A ? c with { Sheet = f(c.Sheet!) } : c).ToList() };

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 3)]
    [InlineData(2, 4)]
    [InlineData(3, 5)]
    [InlineData(4, 5)]
    [InlineData(5, 5)]
    public void SixRanksExpireWithoutChargingAtExpiration(int rank, int duration)
    {
        var s = Activate(Ready(rank)); Assert.Equal(17000, Character(s, A).CurrentEnergy);
        var initialHp = Character(s, A).CurrentHp; Assert.Equal(duration, Encounter(s).Participants[0].Trwanie!.Binding.MaximumRounds);
        for (var i = 1; i <= duration; i++)
        {
            s = Round(s);
            Assert.Equal(i * 10, s.Timeline!.Seconds); Assert.Equal(i < duration, Character(s, A).Resources!.Health!.Frozen);
            Assert.Equal(17000 - Math.Max(0, Math.Min(i - 1, duration - 2)) * 400, Character(s, A).CurrentEnergy);
            s = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(s))!;
        }
        Assert.Equal(initialHp, Character(s, A).CurrentHp); Assert.Single(Character(s, A).Resources!.Health!.TrwanieSettlements!);
        Assert.Equal(Math.Max(0, duration - 2), Encounter(s).Events!.Count(e => e.Kind == "trwanie_upkeep"));
    }

    [Theory]
    [InlineData(1, 6000)]
    [InlineData(2, 3750)]
    [InlineData(3, 3158)]
    [InlineData(4, 3000)]
    public void PaymentUsesControlAndOneOverloadAfterBonus(int control, decimal cost)
    {
        var s = Ready(control: control); var before = JsonSerializer.Serialize(s);
        var preview = TrwanieCombatRules.Prepare(s, Encounter(s), new(CombatAction.ActivateTrwanie, ActorId: A)); Assert.True(preview.IsSuccess, preview.Error);
        Assert.Equal(before, JsonSerializer.Serialize(s)); s = Activate(s);
        Assert.Equal(20000 - cost, Character(s, A).CurrentEnergy); Assert.False(Encounter(s).Turn!.BonusAvailable);
        Assert.True(Encounter(s).Turn!.MainAvailable); Assert.Equal(1, Assert.Single(Character(s, A).Resources!.ManifestationOverloads!).Accumulations);
        var frozen = JsonSerializer.Serialize(s);
        Assert.Equal("trwanie_already_active", CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.ActivateTrwanie, ActorId: A)).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(s));
    }

    [Fact]
    public void FailureIsAtomicAndMaintenanceFailureSettlesOnce()
    {
        var poor = SheetChange(Ready(), s => s with { CurrentEnergy = 2999 }); var before = JsonSerializer.Serialize(poor);
        Assert.Equal("insufficient_energy", CombatEngine.Apply(poor, Guid.NewGuid(), new(CombatAction.ActivateTrwanie, ActorId: A)).Error);
        Assert.Equal(before, JsonSerializer.Serialize(poor));
        var limited = SheetChange(Ready(), s => s with { Resources = s.Resources! with { LimitAdjustment = -1 } });
        Assert.False(CombatEngine.Apply(limited, Guid.NewGuid(), new(CombatAction.ActivateTrwanie, ActorId: A)).IsSuccess);
        var s = Activate(Ready()); s = SheetChange(s, x => TrwanieTests.Hit(x, 200));
        s = Round(s); s = SheetChange(s, x => x with { CurrentEnergy = 0 }); s = Round(s);
        Assert.Equal(400, Character(s, A).CurrentHp); Assert.False(Character(s, A).Resources!.Health!.Frozen);
        Assert.Single(Character(s, A).Resources!.Health!.TrwanieSettlements!); s = Round(s);
        Assert.Single(Character(s, A).Resources!.Health!.TrwanieSettlements!);
    }

    [Fact]
    public void VoluntaryEndIsFreeOnlyOnOwnTurnAndExtraTurnDoesNotAdvanceClock()
    {
        var s = Activate(Ready()); s = Do(s, new(CombatAction.ExtraTurn, TargetId: A)); s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        Assert.Equal(0, s.Timeline!.Seconds); Assert.True(Encounter(s).Turn!.Extra);
        s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        Assert.Equal("not_your_turn", CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.DeactivateTrwanie, ActorId: A)).Error);
        s = Do(s, new(CombatAction.EndTurn, ActorId: B)); var turn = Encounter(s).Turn; var energy = Character(s, A).CurrentEnergy;
        s = Do(s, new(CombatAction.DeactivateTrwanie, ActorId: A)); Assert.Equal(turn, Encounter(s).Turn); Assert.Equal(energy, Character(s, A).CurrentEnergy);
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    [InlineData(5, true)]
    public void ExpertChoosesBeforeRngAndCannotCombineWithAnotherDefense(int rank, bool expert)
    {
        var s = Ready(rank); s = Do(s, new(CombatAction.EndTurn, ActorId: A)); s = Do(s, new(CombatAction.Attack, ActorId: B, TargetId: A, AttackId: "hit"));
        var cursor = Encounter(s).RandomCursor; var cmd = new CombatChange(CombatAction.ActivateReactiveTrwanie, ActorId: A, TrwanieWindowId: Encounter(s).Pending!.Plan.Id);
        var candidate = CombatEngine.Apply(s, Guid.NewGuid(), cmd); Assert.Equal(expert, candidate.IsSuccess);
        if (!expert) return; s = candidate.Value!;
        Assert.Equal(cursor, Encounter(s).RandomCursor); Assert.Equal(17000, Character(s, A).CurrentEnergy);
        Assert.Equal(1, Encounter(s).Participants[0].ReactionsUsed); Assert.True(Encounter(s).Pending!.TrwanieReactionUsed);
        Assert.False(CombatEngine.Validate(s, new(CombatAction.React, ActorId: A, Defense: DefenseChoice.Dodge)).IsSuccess);
        s = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(s))!;
        s = Do(s, new(CombatAction.React, ActorId: A, PhysicalRolls: [new(20, 10)]));
        Assert.Equal(600, Character(s, A).CurrentHp); Assert.Equal(200, Assert.Single(Character(s, A).Resources!.Health!.Trwanie!.Impacts).Components.Sum(c => c.Amount));
        Assert.False(CombatEngine.Validate(s, cmd).IsSuccess);
    }

    [Fact]
    public void ExpertMissKeepsPaymentAndMasterOverlayRestoresOnlyLegitimateRegions()
    {
        var s = Ready(); var p = Encounter(s).Participants[0];
        s = s with { Encounters = [Encounter(s) with { Participants = [p with { Anatomy = [new("arm", "Braço", false, 3), new("heart", "Órgão", false, 3), new("brain", "Bloqueio neural", false, 3, true)] }, Encounter(s).Participants[1]] }] };
        var raw = JsonSerializer.Serialize(Encounter(s).Participants[0].Anatomy);
        s = Do(s, new(CombatAction.EndTurn, ActorId: A)); s = Do(s, new(CombatAction.Attack, ActorId: B, TargetId: A, AttackId: "hit"));
        s = Do(s, new(CombatAction.ActivateReactiveTrwanie, ActorId: A, TrwanieWindowId: Encounter(s).Pending!.Plan.Id));
        var effective = CombatValidation.Participant(s, Encounter(s), A);
        Assert.True(effective.Anatomy![0].Functional); Assert.True(effective.Anatomy[0].TemporaryReconstruction); Assert.True(effective.Anatomy[1].Functional);
        Assert.False(effective.Anatomy[2].Functional); Assert.Equal(raw, JsonSerializer.Serialize(Encounter(s).Participants[0].Anatomy));
        s = Do(s, new(CombatAction.React, ActorId: A, PhysicalRolls: [new(20, 1)]));
        Assert.Empty(Character(s, A).Resources!.Health!.Trwanie!.Impacts); Assert.Equal(17000, Character(s, A).CurrentEnergy);
        s = Do(s, new(CombatAction.EndTurn, ActorId: B)); s = Do(s, new(CombatAction.DeactivateTrwanie, ActorId: A));
        Assert.Equal(raw, JsonSerializer.Serialize(Encounter(s).Participants[0].Anatomy)); Assert.False(CombatValidation.Participant(s, Encounter(s), A).Anatomy![0].Functional);
    }

    [Fact]
    public void MasterRegionRequirementsAndCrimsonCostUseEffectiveStateWithoutEquipmentDuplication()
    {
        var s = Ready(); var p = Encounter(s).Participants[0];
        s = s with
        {
            Encounters = [Encounter(s) with { Participants = [p with { CrimsonRounds = 3,
            Profile = p.Profile with { Attacks = [Attack(bonus: 50) with { RequiredRegions = ["arm"] }] }, Anatomy = [new("arm", "Braço", false, 3)] }, Encounter(s).Participants[1]] }]
        };
        s = SheetChange(s, x => x with { Resources = x.Resources! with { ControlLevel = 1 } });
        Assert.False(CombatEngine.Validate(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit")).IsSuccess);
        var raw = JsonSerializer.Serialize(Encounter(s).Participants[0].Anatomy); s = Activate(s);
        Assert.Equal(16842, Character(s, A).CurrentEnergy);
        Assert.True(CombatEngine.Validate(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit")).IsSuccess);
        s = Do(s, new(CombatAction.DeactivateTrwanie, ActorId: A));
        Assert.Equal(raw, JsonSerializer.Serialize(Encounter(s).Participants[0].Anatomy));
        Assert.False(CombatEngine.Validate(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit")).IsSuccess);
    }

    [Fact]
    public void ManeuverAndHealUseSuppressedBodilyStateWithoutChangingRawCondition()
    {
        var s = Activate(Ready());
        s = s with
        {
            Encounters = [Encounter(s) with { Participants = Encounter(s).Participants.Select(p => p.Profile.CharacterId != A ? p : p with
            { Profile = p.Profile with { ManeuverApprovals = [new(ManeuverKind.Grapple, B, "Fixture")], Heals = [new("heal", "Cura", "Fixture", 10)] } }).ToArray() }]
        };
        s = Do(s, new(CombatAction.AddCondition, TargetId: A, Condition: new("body", "paralyzed", "Fixture", Remaining: 3, Nature: ConditionNature.BodilyConsequence)));
        s = s with
        {
            Assets = s.Assets! with
            {
                Catalog = s.Assets!.Catalog! with { Items = [new("model", "test-1", "Item sintético", ItemKind.Weapon, "Fixture", true)] },
                Items = [new("item", "model", "test-1", "Item sintético", A, "cinto", null, 100)]
            }
        };
        Assert.True(CombatInventory.Validate(s, Encounter(s), new(CombatAction.Interact, ActorId: A, ItemId: "item", ItemPosition: "mão")).IsSuccess);
        Assert.True(CombatEngine.Validate(s, new(CombatAction.Heal, ActorId: A, TargetId: A, HealId: "heal")).IsSuccess);
        Assert.True(CombatEngine.Validate(s, new(CombatAction.Maneuver, ActorId: A, TargetId: B, Maneuver: ManeuverKind.Grapple)).IsSuccess);
        s = Do(s, new(CombatAction.Maneuver, ActorId: A, TargetId: B, Maneuver: ManeuverKind.Grapple));
        s = Do(s, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Strength, PhysicalRolls: [new(20, 15), new(20, 5)]));
        Assert.Contains(Encounter(s).Participants[0].Conditions!, c => c.Id == "body");
        Assert.False(Encounter(s).Turn!.MainAvailable);
    }

    [Fact]
    public void UnknownTimingCollisionsAndProfileRevisionChangesFailWithoutCharging()
    {
        var s = Activate(Ready()); s = Round(s);
        s = s with { Timeline = s.Timeline! with { Effects = [new("collision", A, TimedEffectKind.Decision, 20, Source: "Fixture")] } };
        s = Do(s, new(CombatAction.EndTurn, ActorId: A)); var before = JsonSerializer.Serialize(s);
        Assert.Equal("trwanie_boundary_requires_arbitration", CombatEngine.Apply(s, Guid.NewGuid(), new(CombatAction.EndTurn, ActorId: B)).Error);
        Assert.Equal(before, JsonSerializer.Serialize(s));
        var altered = s with { Encounters = [Encounter(s) with { Participants = Encounter(s).Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with { Trwanie = new(Id, "test-2") } } : p).ToArray() }] };
        Assert.Equal("trwanie_binding_requires_arbitration", TrwanieCombatRules.Reconcile(altered).Error);
    }

    [Fact]
    public void SourceLossAndExplicitEncounterContractSettleAndPrivateProjectionDoesNotRevealCapability()
    {
        var s = Activate(Ready()); s = SheetChange(s, x => TrwanieTests.Hit(x, 100));
        var lost = SheetChange(s, x => x with { RacialIdentity = new(RacialOrigin.Human, RacialEnergyNature.Human, null, "Fixture") });
        var r = TrwanieCombatRules.Reconcile(lost); Assert.True(r.IsSuccess, r.Error); Assert.Equal(500, Character(r.Value!, A).CurrentHp);
        s = Do(s, new(CombatAction.End)); Assert.Equal(500, Character(s, A).CurrentHp); Assert.Null(Encounter(s).Participants[0].Trwanie);
        Assert.Null(TrwanieAccess.Project(s, Encounter(s), Encounter(s).Participants[0], false, false));
    }

    [Theory]
    [InlineData("encounter")]
    [InlineData("manual")]
    public void EncounterEndAlwaysSettlesPaidTrwanieWithoutCharging(string termination)
    {
        var s = Ready();
        s = s with { Assets = s.Assets! with { Catalog = s.Assets!.Catalog! with { Manifestations = [Definition with { Duration = Definition.Duration with { Termination = termination } }] } } };
        s = Activate(s);
        s = SheetChange(s, x => TrwanieTests.Hit(x, 200));
        var before = JsonSerializer.Serialize(s);
        Assert.True(CombatEngine.Validate(s, new(CombatAction.End)).IsSuccess);
        Assert.Equal(before, JsonSerializer.Serialize(s));
        var energy = Character(s, A).CurrentEnergy;
        s = Do(s, new(CombatAction.End));
        Assert.True(Encounter(s).Ended);
        Assert.Null(Encounter(s).Participants[0].Trwanie);
        Assert.False(Character(s, A).Resources!.Health!.Frozen);
        Assert.Equal(400, Character(s, A).CurrentHp);
        Assert.Equal(energy, Character(s, A).CurrentEnergy);
        Assert.Equal(0, s.Timeline!.Seconds);
        Assert.Equal(200, Assert.Single(Character(s, A).Resources!.Health!.TrwanieSettlements!).Total);
        Assert.Single(Encounter(s).Events!, e => e.Kind == "trwanie_ended");
        var again = TrwanieCombatRules.Reconcile(s);
        Assert.True(again.IsSuccess, again.Error);
        Assert.Equal(JsonSerializer.Serialize(s), JsonSerializer.Serialize(again.Value));
    }

    [Fact]
    public void EncounterEndSettlesExplicitlyArbitratedTrwanieToo()
    {
        var s = Ready();
        s = SheetChange(s, x => TrwanieTests.Hit(TrwanieTests.Begin(x), 200));
        s = Do(s, new(CombatAction.End));
        Assert.True(Encounter(s).Ended);
        Assert.False(Character(s, A).Resources!.Health!.Frozen);
        Assert.Equal(400, Character(s, A).CurrentHp);
        Assert.Equal(20000, Character(s, A).CurrentEnergy);
        Assert.Single(Character(s, A).Resources!.Health!.TrwanieSettlements!);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void ExpertRejectsCounterAndOpportunityPlansEvenInAnAttackWindow(bool counter, bool strahlReaction, bool opportunityPosition)
    {
        var s = Ready();
        s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        s = Do(s, new(CombatAction.Attack, ActorId: B, TargetId: A, AttackId: "hit"));
        var e = Encounter(s);
        var pending = e.Pending!;
        s = s with { Encounters = [e with { Pending = pending with { Plan = pending.Plan with { Counter = counter, StrahlReaction = strahlReaction, OpportunityPosition = opportunityPosition ? new Position3(0) : null } } }] };
        var before = JsonSerializer.Serialize(s);
        var cmd = new CombatChange(CombatAction.ActivateReactiveTrwanie, ActorId: A, TrwanieWindowId: pending.Plan.Id);
        Assert.Equal("trwanie_reaction_unavailable", CombatEngine.Apply(s, Guid.NewGuid(), cmd).Error);
        Assert.Equal(before, JsonSerializer.Serialize(s));
    }

    [Fact]
    public void MasterReconstructedArmSurvivesDestructiveHitUntilTrwanieEnds()
    {
        var s = Ready();
        var e = Encounter(s);
        s = s with
        {
            Encounters = [e with { Participants = [e.Participants[0] with { Anatomy = [new("arm", "Braço", false, 3)] }, e.Participants[1] with
            { Profile = e.Participants[1].Profile with { Attacks = [Attack(damage: 1200, bonus: 50) with { AnatomyCompatible = true }] } }] }]
        };
        var raw = JsonSerializer.Serialize(Encounter(s).Participants[0].Anatomy);
        s = Activate(s);
        s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        s = Do(s, new(CombatAction.Attack, ActorId: B, TargetId: A, AttackId: "hit", RegionId: "arm"));
        s = Do(s, new(CombatAction.React, ActorId: A, PhysicalRolls: [new(20, 15)]));
        Assert.Equal(600, Character(s, A).CurrentHp);
        var impact = Assert.Single(Character(s, A).Resources!.Health!.Trwanie!.Impacts);
        Assert.Equal(1200, impact.Components.Sum(c => c.Amount));
        Assert.Equal(3, Assert.Single(impact.Anatomy!).Severity);
        Assert.Equal(raw, JsonSerializer.Serialize(Encounter(s).Participants[0].Anatomy));
        var arm = Assert.Single(CombatValidation.Participant(s, Encounter(s), A).Anatomy!);
        Assert.True(arm.Functional);
        Assert.True(arm.TemporaryReconstruction);
        s = Do(s, new(CombatAction.End));
        Assert.Equal(0, Character(s, A).CurrentHp);
        Assert.Equal(1200, Assert.Single(Character(s, A).Resources!.Health!.TrwanieSettlements!).Total);
        arm = Assert.Single(CombatValidation.Participant(s, Encounter(s), A).Anatomy!);
        Assert.False(arm.Functional);
        Assert.False(arm.TemporaryReconstruction);
    }

}
