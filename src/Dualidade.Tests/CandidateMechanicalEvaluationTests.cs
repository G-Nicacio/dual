using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class CandidateMechanicalEvaluationTests
{
    [Fact]
    public void EnumeratesNaturalOneTwentyAndCriticalDamageWithRealFloor()
    {
        var build = Preview();
        var attack = Attack(accuracy: 11);
        var metrics = CandidateMechanicalEvaluation.Attack(build, attack, Scenario(22));
        // The fixture's strength is 20 (MOD 3): a d20 from 8 through 20 hits.
        Assert.Equal(.65m, Measure(metrics, "attack.hit").Value);
        Assert.Equal(.05m, Measure(metrics, "attack.critical").Value);
        Assert.Equal(6.75m, Measure(metrics, "attack.expected").Value);
        Assert.Equal(3.25m, Measure(metrics, "attack.expected-capped").Value);
        Assert.Equal(10m, Measure(metrics, "attack.raw-max").Value);
    }

    [Fact]
    public void APrecisionBenefitIncreasesExpectedDamageWithoutChangingRawDamage()
    {
        var build = Preview();
        var scenario = Scenario(22);
        var lower = CandidateMechanicalEvaluation.Attack(build, Attack(accuracy: 1), scenario);
        var higher = CandidateMechanicalEvaluation.Attack(build, Attack(accuracy: 8), scenario);
        Assert.Equal(Measure(lower, "attack.raw-max").Value, Measure(higher, "attack.raw-max").Value);
        Assert.True(Measure(higher, "attack.expected").Value > Measure(lower, "attack.expected").Value);
        var immune = CandidateMechanicalEvaluation.Attack(build, Attack(accuracy: 8),
            scenario with { Traits = [new(DamageType.Physical, Immune: true)] });
        Assert.Equal(0, Measure(immune, "attack.expected").Value);
        Assert.Equal(MetricCoverage.Complete, Measure(immune, "attack.expected").Coverage);
    }

    [Fact]
    public void DiceMixtureIsEnumeratedWithNonlinearMitigationInsteadOfMitigatingTheMean()
    {
        var build = Preview();
        var attack = Attack(accuracy: 50) with { FixedDamage = [], Dice = [new(1, 6)] };
        var scenario = Scenario(1) with { Mitigations = [new("threshold", "fixture", NullBelowAmount: 1)] };
        var metrics = CandidateMechanicalEvaluation.Attack(build, attack, scenario);
        // d6 x 20 / 100. Ordinary hits deal 1 on 5,6; critical hits on 4,5,6.
        Assert.InRange(Measure(metrics, "attack.expected").Value!.Value, .324999999999m, .325000000001m);
        var limited = CandidateMechanicalEvaluation.Attack(build, attack, scenario with { OperationLimit = 1 });
        Assert.Null(Measure(limited, "attack.expected").Value);
        Assert.Equal("damage_enumeration_limit", Measure(limited, "attack.expected").Limitation);
    }

    [Fact]
    public void DistanceAndActionConstraintsAreDistinctFromZeroDamage()
    {
        var metrics = CandidateMechanicalEvaluation.Attack(Preview(), Attack(), Scenario(10) with { DistanceMetres = 100 });
        Assert.Equal(MetricCoverage.NotApplicable, Measure(metrics, "attack.expected").Coverage);
        Assert.Null(Measure(metrics, "attack.expected").Value);
        var ordinary = CandidateMechanicalEvaluation.Attack(Preview(), Attack(), Scenario(10) with { DistanceMetres = null });
        Assert.Equal(MetricCoverage.Partial, Measure(ordinary, "attack.hit").Coverage);
    }

    [Fact]
    public void DefenseUsesActualThresholdAndTypedMitigation()
    {
        var build = Preview();
        var scenario = new ReferenceDefenseScenario(Reference(), ArmorKind.None, AttackerAccuracy: 2,
            IncomingDamage: [new(DamageType.Physical, 11), new(DamageType.Radiant, 7)],
            Traits: [new(DamageType.Radiant, Immune: true)], Mitigations: [new("fraction", "fixture", .5m, DamageType.Physical)],
            ImmediateBarrier: 0);
        var metrics = CandidateMechanicalEvaluation.Defense(build, scenario);
        Assert.Equal(build.Resources.HpMaximum, Measure(metrics, "defense.hp-max").Value);
        Assert.True(Measure(metrics, "defense.dodge").Value >= Measure(metrics, "defense.passive").Value);
        Assert.Equal(5m, Measure(metrics, "defense.reference-damage").Value);
        Assert.Null(Measure(metrics, "defense.recovery").Value);
    }

    [Fact]
    public void StaticPolicyUsesActualOverloadAndDoesNotChangeCandidateBalance()
    {
        var build = Preview();
        var policy = new EnergyPolicy("test", "test", "v1", EnergyCategory.Conventional, 100, Source: "fixture");
        var initial = JsonSerializer.Serialize(build.Resources);
        var metrics = CandidateMechanicalEvaluation.Sustainability(build,
            new(Reference(EvaluationHorizon.Sustained), [new(1, policy), new(2, policy),
                new(3, policy with { Id = "maintenance", ManifestationId = "test", Maintenance = true, SurchargeApplies = false, ReferenceCost = 25 })],
                Rounds: 3, RequiresMaintenance: true, UsageLimitKnown: true));
        Assert.Equal(2m, Measure(metrics, "energy.uses").Value);
        Assert.Equal(500m, Measure(metrics, "energy.spent").Value);
        Assert.Equal(50m, Measure(metrics, "energy.maintenance").Value);
        Assert.Equal(initial, JsonSerializer.Serialize(build.Resources));
    }

    [Fact]
    public void FlowFailureIsZeroOpportunitiesButDynamicCostIsUnknown()
    {
        var build = Preview();
        var policy = new EnergyPolicy("test", "test", "v1", EnergyCategory.Conventional, 1_500, Source: "fixture");
        var plan = new ReferenceEnergyPlan(Reference(), [new(1, policy)], 1);
        var limited = CandidateMechanicalEvaluation.Sustainability(build, plan);
        Assert.Equal(0m, Measure(limited, "energy.uses").Value);
        Assert.Equal("energy_limit_exceeded", Measure(limited, "energy.uses").Limitation);
        var unknown = CandidateMechanicalEvaluation.Sustainability(build, plan with { DynamicCosts = true });
        Assert.Null(Measure(unknown, "energy.uses").Value);
    }

    [Fact]
    public void AuthorizedFirstEchoUsesTheSharedCriticalMultiplierWithoutGrantingEcho()
    {
        var build = Preview();
        var before = JsonSerializer.Serialize(build.Resources);
        var attack = Attack(accuracy: 50) with { EchoEligible = true };
        var scenario = Scenario(10) with { Echo = ReferenceEcho.AuthorizedFirst };
        var metrics = CandidateMechanicalEvaluation.Attack(build, attack, scenario);
        Assert.Equal(10.5m, Measure(metrics, "attack.expected").Value);
        Assert.Equal(before, JsonSerializer.Serialize(build.Resources));
        Assert.False(build.Foundation.Attributes.Identity.Exceptions.HasFlag(CandidateIdentityException.FirstEcho));
    }

    internal static CandidateBuildPreview Preview()
    {
        var foundation = CandidateCapabilityGenerationTests.MakeFoundation();
        var equipment = CandidateCapabilityGenerationTests.Equipment(foundation);
        var result = CandidateBuildPreviewRules.Assemble(foundation, equipment, new(), new([]),
            CandidateCapabilityGenerationTests.Authority(), CandidateAttributeGenerationTests.Seed(), "fixture", 0);
        Assert.True(result.IsSuccess, result.Error);
        return Assert.IsType<CandidateBuildPreview>(result.Value);
    }

    internal static EvaluationReference Reference(EvaluationHorizon horizon = EvaluationHorizon.Immediate) =>
        new("synthetic-standard", "v1", "fixture-config-1", horizon);

    internal static ReferenceAttackScenario Scenario(decimal passive) => new(Reference(),
        new(passive, passive, passive, passive), DefenseChoice.None, 100, [], [], DistanceMetres: 1, TargetCurrentHp: 5,
        Crimson: false, Echo: ReferenceEcho.Absent, AvailableActions: 1);

    internal static CombatAttack Attack(decimal accuracy = 0) =>
        new("fixture", "fixture", "fixture", "v1", AttributeKind.Strength, [], FixedDamage: [new(DamageType.Physical, 10)],
            AccuracyBonus: accuracy);

    internal static MechanicalMetric Measure(IReadOnlyList<MechanicalMetric> metrics, string id) =>
        Assert.Single(metrics, metric => metric.Id == id);
}
