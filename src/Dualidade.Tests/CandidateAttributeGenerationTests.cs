using Dualidade.Domain;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class CandidateAttributeGenerationTests
{
    [Theory]
    [InlineData(1, 120)]
    [InlineData(2, 180)]
    [InlineData(3, 270)]
    [InlineData(4, 405)]
    [InlineData(5, 608)]
    [InlineData(6, 911)]
    [InlineData(7, 1367)]
    [InlineData(8, 2050)]
    [InlineData(9, 3075)]
    [InlineData(10, 4613)]
    public void SpendsEveryAttributeBudgetAtPotentialOne(int level, int budget)
    {
        var request = new CandidateIdentityRequest("npc", RacialOrigin.PureGoddess, CharacterClass.Supernatural, level,
            Exceptions: level > 6 ? CandidateIdentityException.FirstEcho : CandidateIdentityException.None);
        var evidence = new VerifiedCandidateIdentity("npc", RacialOrigin.PureGoddess, "fixture", FirstEcho: "author fixture");
        var build = Value(CandidateAttributeGeneration.Build(request, new(1), Seed(), "recipe", 0,
            IdentitySelection.AuthorAssigned, evidence));
        Assert.Equal(budget, build.Budget);
        Assert.Equal(budget, build.Attributes.Sum(a => a.Allocation.NaturalBudgetCost + a.Allocation.InvestedPoints));
        Assert.All(build.Attributes, a => Assert.Equal(10m, a.Allocation.NaturalValue));
        Assert.InRange(build.Attributes.Max(a => a.Allocation.InvestedPoints) - build.Attributes.Min(a => a.Allocation.InvestedPoints), 0, 1);
    }

    [Fact]
    public void PotentialAndEnergyUseIndependentStreamsUnlessDependencyIsConfigured()
    {
        var range = new EnergyStockRange(new UniformDistribution(100, 200), 100, 200);
        var first = Value(Build(new(1.5m, EnergyStock: range)));
        var second = Value(Build(new(PotentialChoices: [new("low", 1, 1), new("high", 2, 1)], EnergyStock: range)));
        Assert.Equal(first.EnergyStock, second.EnergyStock);
        Assert.Equal(180, first.Budget);
        var dependent = Value(Build(new(2, FallbackEnergyStock: 100, Dependencies:
            [new(2, new(new FixedNumericDistribution(500), 500, 500))])));
        Assert.Equal(500m, dependent.EnergyStock.Value);
        Assert.Contains("potential", dependent.EnergyStock.Source);
        Assert.Null(Value(Build(new(1))).EnergyStock.Value);
    }

    [Fact]
    public void ExtraordinaryNaturalNeedsIndividualEvidenceAndNeverComesFromRandomRecipe()
    {
        var grant = new VerifiedNaturalAttributes("npc", new Dictionary<AttributeKind, VerifiedNaturalAttribute>
        {
            [AttributeKind.Will] = new(10_000, 0, "author grant")
        });
        Assert.Equal("candidate_natural_grant_unverified", Build(new(1), grant).Error);
        var profile = new Dictionary<AttributeKind, AttributePreference> { [AttributeKind.Will] = new(Fixed: 10_000) };
        Assert.False(Build(new(1, Attributes: profile)).IsSuccess);
        var authorized = Value(Build(new(1, Attributes: profile), grant, IdentitySelection.AuthorAssigned));
        var will = authorized.Attributes.Single(a => a.Allocation.Kind == AttributeKind.Will);
        Assert.Equal(10_000m, will.Allocation.NaturalValue);
        Assert.Equal(0, will.Allocation.NaturalBudgetCost);
        Assert.Equal(0, will.Allocation.InvestedPoints);
        Assert.Equal("author grant", will.NaturalSource);
    }

    [Fact]
    public void LocksCapsAndExtremeSpecializationArePreserved()
    {
        var profile = Enum.GetValues<AttributeKind>().ToDictionary(kind => kind, kind => kind == AttributeKind.Strength
            ? new AttributePreference(100, Minimum: 40, Maximum: 80)
            : new AttributePreference(0, Fixed: 10, Locked: true));
        var build = Value(Build(new(1, Attributes: profile, Variability: 1)));
        Assert.Equal(60, build.Attributes.Single(a => a.Allocation.Kind == AttributeKind.Strength).Allocation.InvestedPoints);
        Assert.All(build.Attributes.Where(a => a.Allocation.Kind != AttributeKind.Strength),
            a => Assert.Equal(0, a.Allocation.InvestedPoints));
        profile[AttributeKind.Strength] = new(Maximum: 50);
        Assert.False(Build(new(1, Attributes: profile)).IsSuccess);
        profile[AttributeKind.Strength] = new(-1);
        Assert.False(Build(new(1, Attributes: profile)).IsSuccess);
    }

    [Fact]
    public void NumericFailuresAreDiagnosedWithoutInventingFreeNaturals()
    {
        Assert.Equal("invalid_candidate_potential", Build(new(0)).Error);
        Assert.Equal("candidate_natural_minimum_exceeds_budget", Build(new(.04m)).Error);
        Assert.Equal("numeric_overflow", Build(new(decimal.MaxValue)).Error);
        Assert.Equal("numeric_overflow", Build(new(1, EnergyStock: new(new FixedNumericDistribution(double.MaxValue), 0, decimal.MaxValue))).Error);
        Assert.False(Build(new(1, EnergyStock: new(new FixedNumericDistribution(-1), 0, 100))).IsSuccess);
    }

    [Theory]
    [InlineData(113, 10)]
    [InlineData(114, 11)]
    public void BreakpointsUseTheAuthoritativeDerivedValues(int strength, int modifier)
    {
        var profile = new Dictionary<AttributeKind, AttributePreference> { [AttributeKind.Strength] = new(Fixed: strength) };
        var recipe = new CandidateGeneticsRecipe(2, Attributes: profile, Variability: .5m);
        var build = Value(Build(recipe));
        Assert.Equal(build.Attributes, Value(Build(recipe)).Attributes);
        Assert.Equal(modifier, build.Attributes.Single(a => a.Allocation.Kind == AttributeKind.Strength).Derived.Modifier);
    }

    [Fact]
    public void ApprovedSpecializationReferenceActsOnPreferencesOnly()
    {
        var primary = new[] { AttributeKind.Strength, AttributeKind.Constitution };
        var secondary = Enum.GetValues<AttributeKind>().Except(primary).Take(2).ToArray();
        var weights = CandidateAttributeGeneration.Specialization(primary, secondary, 75);
        var result = Value(Build(new(1, Attributes: weights)));
        Assert.Equal(39, result.Attributes.Where(a => primary.Contains(a.Allocation.Kind)).Sum(a => a.Allocation.InvestedPoints));
        Assert.Equal(15, result.Attributes.Where(a => secondary.Contains(a.Allocation.Kind)).Sum(a => a.Allocation.InvestedPoints));
        Assert.Equal(120, result.Budget);
    }

    [Fact]
    public void FixedEnergyIsHardAndFallbackAppliesOnlyOutsideTheConfiguredDependency()
    {
        PotentialStockDependency[] dependencies = [new(2, new(new FixedNumericDistribution(500), 500, 500))];
        Assert.Equal("invalid_energy_stock_recipe", Build(new(2, FixedEnergyStock: 100, Dependencies: dependencies)).Error);
        Assert.Equal("invalid_energy_stock_recipe", Build(new(1, FixedEnergyStock: 100, FallbackEnergyStock: 200)).Error);
        Assert.Equal(100m, Value(Build(new(1, FixedEnergyStock: 100))).EnergyStock.Value);

        var fallback = Value(Build(new(1, Dependencies: dependencies, FallbackEnergyStock: 200)));
        Assert.Equal(200m, fallback.EnergyStock.Value);
        Assert.Equal("recipe/fallback-stock", fallback.EnergyStock.Source);
        var distributed = Value(Build(new(1, Dependencies: dependencies,
            FallbackEnergyDistribution: new(new FixedNumericDistribution(250), 250, 250))));
        Assert.Equal(250m, distributed.EnergyStock.Value);
        Assert.Equal("recipe/fallback-stock", distributed.EnergyStock.Source);
    }

    [Fact]
    public void RequestedVariationWorksWithImplicitBalancedPreferencesUnlessProfileIsRigid()
    {
        var balanced = Value(Build(new(1)));
        var varied = Value(Build(new(1, Variability: 1)));
        var rigid = Value(Build(new(1, Variability: 1, RigidAttributeProfile: true)));
        Assert.Equal(balanced.Attributes, rigid.Attributes);
        Assert.NotEqual(balanced.Attributes.Select(a => a.Allocation.InvestedPoints),
            varied.Attributes.Select(a => a.Allocation.InvestedPoints));
        Assert.Equal(varied.Attributes, Value(Build(new(1, Variability: 1))).Attributes);
        Assert.Equal(balanced.Budget, varied.Budget);
    }

    [Theory]
    [InlineData(.25, 30, 5)]
    [InlineData(.1, 12, 2)]
    [InlineData(.05, 6, 1)]
    public void ReducedPotentialUsesConventionalNaturalsWithoutFreeGrants(double potential, int budget, int natural)
    {
        var build = Value(Build(new((decimal)potential)));
        Assert.Equal(budget, build.Budget);
        Assert.All(build.Attributes, item =>
        {
            Assert.Equal(natural, item.Allocation.NaturalValue);
            Assert.Equal(natural, item.Allocation.NaturalBudgetCost);
            Assert.Equal(0, item.Allocation.InvestedPoints);
        });
    }

    [Fact]
    public void LowerNaturalFundsAnotherAttributeAndBothLocksAreMet()
    {
        var desired = new Dictionary<AttributeKind, AttributePreference>
        {
            [AttributeKind.Intelligence] = new(Fixed: 1, Locked: true),
            [AttributeKind.Strength] = new(Weight: 1, Fixed: 79, Locked: true)
        };
        var build = Value(Build(new(1, Attributes: desired)));
        var intelligence = build.Attributes.Single(item => item.Allocation.Kind == AttributeKind.Intelligence);
        var strength = build.Attributes.Single(item => item.Allocation.Kind == AttributeKind.Strength);
        Assert.Equal(1m, intelligence.Allocation.NaturalValue);
        Assert.Equal(1, intelligence.Allocation.NaturalBudgetCost);
        Assert.Equal(69, strength.Allocation.InvestedPoints);
        Assert.Equal(120, build.Attributes.Sum(item => item.Allocation.NaturalBudgetCost + item.Allocation.InvestedPoints));
    }

    [Fact]
    public void ReducedBudgetPreservesAnExtraordinaryNaturalFromAnAuthorizedGrant()
    {
        var grant = new VerifiedNaturalAttributes("npc", new Dictionary<AttributeKind, VerifiedNaturalAttribute>
        {
            [AttributeKind.Will] = new(10_000, 0, "author grant")
        });
        var build = Value(Build(new(.05m), grant, IdentitySelection.AuthorAssigned));
        var will = build.Attributes.Single(item => item.Allocation.Kind == AttributeKind.Will);
        Assert.Equal(10_000m, will.Allocation.NaturalValue);
        Assert.Equal(0, will.Allocation.NaturalBudgetCost);
        Assert.Equal("author grant", will.NaturalSource);
        Assert.Equal(6, build.Attributes.Sum(item => item.Allocation.NaturalBudgetCost + item.Allocation.InvestedPoints));
    }

    internal static GenerationSeed Seed() => new(0x20261221, 1, "rules", "catalog", "recipe");

    internal static Result<CandidateAttributes> Build(CandidateGeneticsRecipe recipe,
        VerifiedNaturalAttributes? grants = null, IdentitySelection selection = IdentitySelection.Ordinary) =>
        CandidateAttributeGeneration.Build(new("npc", RacialOrigin.Human, CharacterClass.Martial, 1),
            recipe, Seed(), "recipe", 0, selection, naturalEvidence: grants);

    internal static CandidateAttributes Value(Result<CandidateAttributes> result)
    {
        Assert.True(result.IsSuccess, result.Error);
        return Assert.IsType<CandidateAttributes>(result.Value);
    }
}
