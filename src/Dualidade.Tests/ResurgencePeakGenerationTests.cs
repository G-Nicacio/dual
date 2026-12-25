using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class ResurgencePeakGenerationTests
{
    private static readonly ResurgencePeakScope Scope = new(Guid.Parse("10000000-0000-0000-0000-000000000001"), 12,
        Guid.Parse("20000000-0000-0000-0000-000000000002"), "fixture-kit-v1");

    private static Dictionary<AttributeKind, decimal> Weights() => Enum.GetValues<AttributeKind>()
        .ToDictionary(k => k, k => k is AttributeKind.Strength or AttributeKind.Will ? 4m : 1m);

    private static SheetState Original(CharacterClass kind = CharacterClass.Martial, RacialEnergyNature nature = RacialEnergyNature.Demonic)
    {
        var sheet = SheetRules.Create();
        return sheet with
        {
            Level = 3,
            Experience = 1200,
            HistoricalClass = kind,
            RacialIdentity = new(RacialOrigin.Hybrid, nature, HybridStage.Coexistence, "fixture"),
            Secrets = new(Potential: 1.2m, EnergyStock: 10001),
            Attributes = sheet.Attributes.Select(a => a.Kind == AttributeKind.Strength
                ? a with { NaturalValue = 25, NaturalBudgetCost = 10, InvestedPoints = 5 } : a).ToArray(),
            Skills = sheet.Skills.Select(s => s.Id == "manipulation" ? s with { Points = 3 } : s).ToArray(),
            Masteries = [new("martial-arts", 1, 12, 1)],
            Talents = [new("fixture-talent", "v1", 1, MaxUses: 3, RemainingUses: 1)],
            CurrentHp = 0,
            CurrentEnergy = 17,
            Resources = new(ControlLevel: 2, Health: new(Life: LifeState.Dead))
        };
    }

    [Theory]
    [InlineData(CharacterClass.Martial, RacialEnergyNature.Demonic, 6)]
    [InlineData(CharacterClass.Supernatural, RacialEnergyNature.Divine, 10)]
    public void PeakHasItsOwnBudgetAndFullUnprotectedStock(CharacterClass kind, RacialEnergyNature nature, int peak)
    {
        var sheet = Original(kind, nature);
        var result = ResurgencePeakGeneration.Build(sheet, Scope, false, Weights());
        Assert.True(result.IsSuccess, result.Error);
        var value = result.Value!;
        Assert.Equal(peak, value.PeakLevel);
        Assert.Equal(3, value.OriginalLevel);
        Assert.Equal(kind, value.Class);
        Assert.Equal(SheetRules.Budget(peak, 1.2m).Attributes, value.AttributeBudget);
        Assert.Equal(value.AttributeBudget, value.Attributes.Sum(a => a.Allocation.NaturalBudgetCost + a.Allocation.InvestedPoints));
        Assert.Equal(10001m, value.EnergyStock);
        Assert.Equal(501m, value.ProtectedEnergy);
        Assert.Equal(9500m, value.EnergyMaximum);
        Assert.True(value.EnergyMaximum > EnergyRules.Derive(sheet).Value!.Reserve);
        Assert.Equal(300m, value.ExperimentalIntegrity);
        var projection = sheet with { Level = peak, Attributes = value.Attributes.Select(a => a.Allocation).ToArray() };
        Assert.Equal(SheetRules.HpMaximum(projection), value.HpMaximum);
        Assert.False(value.ActivationAvailable);
        Assert.Equal(PowerIndexContext.Resurgence, value.IndexContext);
    }

    [Fact]
    public void PreviewPreservesOriginalAcquisitionsNaturalsAndHistoryAsIndependentSnapshot()
    {
        var sheet = Original();
        var original = JsonSerializer.Serialize(sheet);
        var result = ResurgencePeakGeneration.Build(sheet, Scope, false, Weights()).Value!;
        Assert.Equal(original, JsonSerializer.Serialize(sheet));
        Assert.Equal(original, result.OriginalSheetJson);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(original))), result.OriginalFingerprint);
        Assert.Equal(SheetRules.Spent(sheet), result.PreservedSpent);
        foreach (var attribute in result.Attributes)
        {
            var source = sheet.Attributes.Single(a => a.Kind == attribute.Allocation.Kind);
            Assert.Equal(source.NaturalValue, attribute.Allocation.NaturalValue);
            Assert.Equal(source.NaturalBudgetCost, attribute.Allocation.NaturalBudgetCost);
        }
        sheet.Talents[0] = sheet.Talents[0] with { RemainingUses = 0 };
        var snapshot = JsonSerializer.Deserialize<SheetState>(result.OriginalSheetJson)!;
        Assert.Equal(1, snapshot.Talents[0].RemainingUses);
        Assert.Equal(12L, snapshot.Masteries[0].Experience);
        Assert.Equal(0m, snapshot.CurrentHp);
        Assert.Equal(17m, snapshot.CurrentEnergy);
        Assert.Null(snapshot.Resurgence);
    }

    [Fact]
    public void WeightsProduceRepeatableAllocationWithoutRandomness()
    {
        var sheet = Original();
        var weights = Weights();
        var first = ResurgencePeakGeneration.Build(sheet, Scope, false, weights).Value!;
        var second = ResurgencePeakGeneration.Build(sheet, Scope, false, weights.Reverse().ToDictionary(p => p.Key, p => p.Value)).Value!;
        Assert.Equal(JsonSerializer.Serialize(first), JsonSerializer.Serialize(second));
        Assert.True(first.Attributes.Single(a => a.Allocation.Kind == AttributeKind.Will).Allocation.InvestedPoints
            > first.Attributes.Single(a => a.Allocation.Kind == AttributeKind.Intelligence).Allocation.InvestedPoints);
        Assert.Equal("weighted-proportional", first.AllocationMethod);
    }

    [Fact]
    public void ExplicitOptimizedProposalMustSpendExactlyThePeakAttributeBudget()
    {
        var sheet = Original();
        var total = SheetRules.Budget(6, SheetRules.Potential(sheet)).Attributes - sheet.Attributes.Sum(a => a.NaturalBudgetCost);
        var proposal = Enum.GetValues<AttributeKind>().ToDictionary(k => k, k => k == AttributeKind.Will ? total : 0);
        var result = ResurgencePeakGeneration.Build(sheet, Scope, false, Weights(), proposal);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(total, result.Value!.Attributes.Single(a => a.Allocation.Kind == AttributeKind.Will).Allocation.InvestedPoints);
        Assert.Equal("explicit-investments", result.Value.AllocationMethod);
        proposal[AttributeKind.Will]--;
        Assert.Equal("invalid_resurgence_peak_investments", ResurgencePeakGeneration.Build(sheet, Scope, false, Weights(), proposal).Error);
    }

    [Fact]
    public void EligibilityAndHistoryFailClosedWithoutConsumingOpportunity()
    {
        var sheet = Original();
        Assert.Equal("resurgence_usage_not_confirmed", ResurgencePeakGeneration.Build(sheet, Scope, null, Weights()).Error);
        Assert.Equal("resurgence_already_used_in_campaign", ResurgencePeakGeneration.Build(sheet, Scope, true, Weights()).Error);
        Assert.Equal("resurgence_already_used_in_campaign", ResurgencePeakGeneration.Build(sheet with
        {
            Resurgence = new(Guid.NewGuid(), "previous", 100, 0)
        }, Scope, false, Weights()).Error);
        foreach (var stage in new[] { HybridStage.Unawareness, HybridStage.Assimilation })
            Assert.Equal("resurgence_peak_identity_not_eligible", ResurgencePeakGeneration.Build(sheet with
            {
                RacialIdentity = sheet.RacialIdentity! with { Stage = stage }
            }, Scope, false, Weights()).Error);
        Assert.Equal("invalid_resurgence_peak_scope", ResurgencePeakGeneration.Build(sheet, Scope with { CampaignId = Guid.Empty }, false, Weights()).Error);
    }

    [Fact]
    public void UnknownOrUnsettledEffectsAndInvalidWeightsCannotProduceAPreview()
    {
        var sheet = Original();
        Assert.Equal("resurgence_peak_health_not_confirmed", ResurgencePeakGeneration.Build(sheet with { Resources = null }, Scope, false, Weights()).Error);
        Assert.Equal("resurgence_peak_effect_resolution_required", ResurgencePeakGeneration.Build(sheet with
        {
            Modifiers = [new("temporary", AttributeKind.Strength, ModifierLayer.Temporary, ModifierOperation.Add, 10)]
        }, Scope, false, Weights()).Error);
        var weights = Weights();
        weights.Remove(AttributeKind.Will);
        Assert.Equal("invalid_resurgence_peak_weights", ResurgencePeakGeneration.Build(sheet, Scope, false, weights).Error);
        Assert.False(ResurgencePeakGeneration.Build(sheet with { Secrets = new() }, Scope, false, Weights()).IsSuccess);
    }

    // D09-176: a prévia não decide sobre arsenal. Imposição aberta é recusada e o histórico
    // neurológico segue intacto, sem nova tentativa, cura ou intervalo zerado.
    [Theory]
    [InlineData(CharacterClass.Martial, RacialEnergyNature.Demonic)]
    [InlineData(CharacterClass.Supernatural, RacialEnergyNature.Divine)]
    public void PeakPreviewNeverUnlocksImpositionOrReleaseNorErasesNeurologicalHistory(CharacterClass kind, RacialEnergyNature nature)
    {
        var sheet = Original(kind, nature);
        SheetState With(ImpositionState status) => sheet with { Resources = sheet.Resources! with { Imposition = status } };
        Assert.Equal("resurgence_peak_effect_resolution_required",
            ResurgencePeakGeneration.Build(With(new(1, "open", 2)), Scope, false, Weights()).Error);

        var status = new ImpositionState(2, CooldownUntil: 500, InjuryId: "injury");
        var result = ResurgencePeakGeneration.Build(With(status), Scope, false, Weights());
        Assert.True(result.IsSuccess, result.Error);
        var preview = result.Value!;
        Assert.Equal(status, JsonSerializer.Deserialize<SheetState>(preview.OriginalSheetJson)!.Resources!.Imposition);
        Assert.False(preview.ActivationAvailable);
        Assert.Contains("resurgence_arsenal_and_limit_pending", preview.Pending);
    }

    [Fact]
    public void LivingEligibleHybridCanBePreviewedButNotGrantedAnActivation()
    {
        var sheet = Original();
        sheet = sheet with
        {
            CurrentHp = 1,
            Resources = sheet.Resources! with { Health = new(Life: LifeState.Alive) }
        };
        var result = ResurgencePeakGeneration.Build(sheet, Scope, false, Weights());
        Assert.True(result.IsSuccess, result.Error);
        Assert.False(result.Value!.ActivationAvailable);
        Assert.Contains("resurgence_peak_and_bot_required", result.Value.Pending);
        Assert.Equal(1m, sheet.CurrentHp);
        Assert.Null(sheet.Resurgence);
    }

    private const string EvaluatorVersion = "synthetic-kit-evaluator-1";
    private static readonly EvaluationReference Reference = new("fixture-peak", "v1", "resurgence", EvaluationHorizon.Immediate);

    private static MetricWeight Weight(string id, EvaluationDimension dimension) =>
        new(new(id, Reference), "points", dimension, id, 1, 100000);

    private static CandidateUtilityProfile UtilityProfile() => new("fixture-peak-utility", "v1", EvaluationArchetype.Optimized,
        [Weight("will", EvaluationDimension.Offense), Weight("defense", EvaluationDimension.Defense)]);

    private static PowerIndexProfile IndexProfile() => new("fixture-peak-index", "v1", "synthetic-peak-ref",
        PowerIndexContext.Resurgence, [Weight("will", EvaluationDimension.Offense), Weight("defense", EvaluationDimension.Defense)], 1, 100);

    private static Result<ResurgencePeakMetricFrame> Assess(ResurgencePeakPreview preview)
    {
        var will = preview.Attributes.Single(a => a.Allocation.Kind == AttributeKind.Will).Allocation.InvestedPoints;
        return Result<ResurgencePeakMetricFrame>.Success(ResurgencePeakMetricFrame.Bind(preview, EvaluatorVersion,
            [new(EvaluationDimension.Offense, new("will", "points", Reference, will, MetricCoverage.Complete, "fixture")),
             new(EvaluationDimension.Defense, new("defense", "points", Reference, 100, MetricCoverage.Complete, "fixture"))]));
    }

    [Fact]
    public void PeakSearchRedistributesOnlyInvestmentsAndIsRepeatable()
    {
        var sheet = Original();
        var original = JsonSerializer.Serialize(sheet);
        var result = ResurgencePeakEvaluation.Optimize(sheet, Scope, false, Weights(), UtilityProfile(), EvaluatorVersion, Assess, 1000);
        Assert.True(result.IsSuccess, result.Error);
        var search = result.Value!;
        Assert.Equal(ResurgencePeakSearchOutcome.LocalSearchComplete, search.Outcome);
        Assert.True(search.BestUtility > search.InitialUtility);
        Assert.False(search.GlobalOptimumProven);
        Assert.InRange(search.Operations, 1, 1000);
        Assert.Equal(search.Best.Attributes.Sum(a => a.Allocation.InvestedPoints),
            search.Best.Attributes.Single(a => a.Allocation.Kind == AttributeKind.Will).Allocation.InvestedPoints);
        Assert.Equal(original, search.Best.OriginalSheetJson);
        Assert.Equal(original, JsonSerializer.Serialize(sheet));
        Assert.Equal(SheetRules.Spent(sheet), search.Best.PreservedSpent);
        Assert.Equal(9500m, search.Best.EnergyMaximum);
        Assert.False(search.Best.ActivationAvailable);
        var repeat = ResurgencePeakEvaluation.Optimize(sheet, Scope, false, Weights().Reverse().ToDictionary(p => p.Key, p => p.Value),
            UtilityProfile(), EvaluatorVersion, Assess, 1000);
        Assert.Equal(JsonSerializer.Serialize(search), JsonSerializer.Serialize(repeat.Value));
    }

    [Fact]
    public void PeakSearchLimitKeepsBestKnownWithoutClaimingOptimality()
    {
        var calls = 0;
        Result<ResurgencePeakMetricFrame> Count(ResurgencePeakPreview preview)
        {
            calls++;
            return Assess(preview);
        }
        var result = ResurgencePeakEvaluation.Optimize(Original(), Scope, false, Weights(), UtilityProfile(), EvaluatorVersion, Count, 1);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(ResurgencePeakSearchOutcome.OperationLimit, result.Value!.Outcome);
        Assert.Equal(1, result.Value.Operations);
        Assert.Equal(2, calls);
        Assert.True(result.Value.BestUtility >= result.Value.InitialUtility);
        Assert.False(result.Value.GlobalOptimumProven);
    }

    [Fact]
    public void PeakSearchRejectsIncompleteBaselineAndCannotRewardLostCoverage()
    {
        Result<ResurgencePeakMetricFrame> Incomplete(ResurgencePeakPreview preview)
        {
            var complete = Assess(preview).Value!;
            return Result<ResurgencePeakMetricFrame>.Success(complete with { Metrics = [complete.Metrics[0]] });
        }
        var profile = UtilityProfile() with { MinimumCoverage = .5m };
        var original = Original();
        Assert.Equal("resurgence_peak_utility_incomplete", ResurgencePeakEvaluation.Optimize(original, Scope, false, Weights(),
            profile, EvaluatorVersion, Incomplete, 1000).Error);
        var initial = ResurgencePeakGeneration.Build(original, Scope, false, Weights()).Value!;
        var key = ResurgencePeakEvaluation.AllocationFingerprint(initial);
        var result = ResurgencePeakEvaluation.Optimize(original, Scope, false, Weights(), profile, EvaluatorVersion,
            preview => ResurgencePeakEvaluation.AllocationFingerprint(preview) == key ? Assess(preview) : Incomplete(preview), 1000);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(ResurgencePeakSearchOutcome.ComparisonInconclusive, result.Value!.Outcome);
        Assert.Equal(result.Value.InitialUtility, result.Value.BestUtility);
        Assert.Equal(key, ResurgencePeakEvaluation.AllocationFingerprint(result.Value.Best));
        Assert.Contains("resurgence_peak_utility_incomplete", result.Value.Diagnostics);
    }

    [Fact]
    public void PeakSearchRequiresKnownUsageAndDeterministicPolicyBeforeCallingEvaluator()
    {
        var calls = 0;
        Result<ResurgencePeakMetricFrame> Count(ResurgencePeakPreview preview)
        {
            calls++;
            return Assess(preview);
        }
        Assert.Equal("resurgence_usage_not_confirmed", ResurgencePeakEvaluation.Optimize(Original(), Scope, null, Weights(),
            UtilityProfile(), EvaluatorVersion, Count, 1).Error);
        Assert.Equal("invalid_resurgence_peak_search_policy", ResurgencePeakEvaluation.Optimize(Original(), Scope, false, Weights(),
            UtilityProfile() with { Temperature = 1 }, EvaluatorVersion, Count, 1).Error);
        Assert.Equal("invalid_resurgence_peak_search_policy", ResurgencePeakEvaluation.Optimize(Original(), Scope, false, Weights(),
            UtilityProfile(), EvaluatorVersion, Count, ResurgencePeakEvaluation.MaximumOperations + 1).Error);
        Assert.Equal(0, calls);
    }

    [Fact]
    public void PeakIndexKeepsContextAndProvenanceSeparateFromConventionalIndex()
    {
        var preview = ResurgencePeakGeneration.Build(Original(), Scope, false, Weights()).Value!;
        var result = ResurgencePeakEvaluation.EvaluateIndex(preview, IndexProfile(), EvaluatorVersion, Assess);
        Assert.True(result.IsSuccess, result.Error);
        var index = result.Value!;
        Assert.Equal(preview.Scope, index.Scope);
        Assert.Equal(preview.OriginalFingerprint, index.OriginalFingerprint);
        Assert.Equal(ResurgencePeakEvaluation.AllocationFingerprint(preview), index.AllocationFingerprint);
        Assert.Equal(EvaluatorVersion, index.EvaluatorVersion);
        Assert.Equal(Scope.CharacterId.ToString("D"), index.Assessment.Subject.CandidateId);
        Assert.Equal(PowerIndexContext.Resurgence, index.Assessment.Context);
        Assert.True(index.Assessment.Experimental);
        Assert.True(index.Assessment.CompleteCoverage);
        var conventional = IndexProfile() with { Context = PowerIndexContext.Conventional };
        Assert.Equal("resurgence_power_index_context_required", ResurgencePeakEvaluation.EvaluateIndex(preview, conventional,
            EvaluatorVersion, Assess).Error);
        var ordinary = CandidatePowerIndex.Evaluate(index.Assessment.Subject, conventional, Assess(preview).Value!.Metrics).Value!;
        Assert.False(CandidatePowerIndex.Compare(ordinary, index.Assessment).Comparable);
    }

    [Fact]
    public void PeakIndexRejectsWrongScopeAllocationContextAndEvaluatorVersion()
    {
        var preview = ResurgencePeakGeneration.Build(Original(), Scope, false, Weights()).Value!;
        var frame = Assess(preview).Value!;
        foreach (var wrong in new[]
        {
            frame with { Scope = Scope with { CampaignRevision = Scope.CampaignRevision + 1 } },
            frame with { Scope = Scope with { KitRevision = "another-kit" } },
            frame with { OriginalFingerprint = "another-original" },
            frame with { AllocationFingerprint = "another-allocation" },
            frame with { Context = PowerIndexContext.Conventional },
            frame with { EvaluatorVersion = "another-evaluator" }
        })
        {
            Assert.Equal("resurgence_peak_metric_frame_mismatch", ResurgencePeakEvaluation.EvaluateIndex(preview, IndexProfile(),
                EvaluatorVersion, _ => Result<ResurgencePeakMetricFrame>.Success(wrong)).Error);
        }
    }

    [Fact]
    public void PeakIndexReportsMissingCoverageWithoutFabricatingAValue()
    {
        var preview = ResurgencePeakGeneration.Build(Original(), Scope, false, Weights()).Value!;
        var frame = Assess(preview).Value!;
        var result = ResurgencePeakEvaluation.EvaluateIndex(preview, IndexProfile(), EvaluatorVersion,
            _ => Result<ResurgencePeakMetricFrame>.Success(frame with { Metrics = [frame.Metrics[0]] }));
        Assert.True(result.IsSuccess, result.Error);
        Assert.Null(result.Value!.Assessment.Score);
        Assert.False(result.Value.Assessment.CompleteCoverage);
        Assert.Equal(.5m, result.Value.Assessment.Coverage);
        Assert.Contains("power_index_coverage_insufficient", result.Value.Assessment.Diagnostics);
    }

    [Fact]
    public void PeakSearchDoesNotCompareDifferentMetricSourcesEvenWithCompleteCoverage()
    {
        var original = Original();
        var initial = ResurgencePeakGeneration.Build(original, Scope, false, Weights()).Value!;
        var key = ResurgencePeakEvaluation.AllocationFingerprint(initial);
        Result<ResurgencePeakMetricFrame> ChangedSource(ResurgencePeakPreview preview)
        {
            var frame = Assess(preview).Value!;
            return Result<ResurgencePeakMetricFrame>.Success(ResurgencePeakEvaluation.AllocationFingerprint(preview) == key ? frame
                : frame with { Metrics = frame.Metrics.Select(m => m with { Metric = m.Metric with { Source = "unmatched-source" } }).ToArray() });
        }
        var result = ResurgencePeakEvaluation.Optimize(original, Scope, false, Weights(), UtilityProfile(), EvaluatorVersion, ChangedSource, 1000);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(ResurgencePeakSearchOutcome.ComparisonInconclusive, result.Value!.Outcome);
        Assert.Equal(result.Value.InitialUtility, result.Value.BestUtility);
        Assert.Contains("resurgence_peak_comparison_inconclusive", result.Value.Diagnostics);
    }

    private static ResurgencePeakExitState Exit(ResurgencePeakPreview peak, decimal hp, decimal energy, HealthState? health = null) =>
        new(peak.Scope, peak.OriginalFingerprint, ResurgencePeakEvaluation.AllocationFingerprint(peak),
            new(Guid.NewGuid(), "fixture-encounter", peak.ExperimentalIntegrity, 0, true), hp, energy,
            health ?? new(Life: hp == 0 ? LifeState.Dying : LifeState.Alive, LastMaximum: peak.HpMaximum));

    [Fact]
    public void PeakReturnClampsRemainingBalancesWithoutRestoringOriginalOrPeakResources()
    {
        var original = Original();
        var peak = ResurgencePeakGeneration.Build(original, Scope, false, Weights()).Value!;
        var exit = Exit(peak, peak.HpMaximum, peak.EnergyMaximum);
        var result = ResurgencePeakReturn.Reconcile(original, peak, exit);
        Assert.True(result.IsSuccess, result.Error);
        var value = result.Value!;
        Assert.Equal(original.Level, value.OriginalLevel);
        Assert.Equal(SheetRules.HpMaximum(original), value.CurrentHp);
        Assert.Equal(EnergyRules.Derive(original).Value!.Reserve, value.CurrentEnergy);
        Assert.Equal(value.HpMaximum, value.Health.LastMaximum);
        Assert.False(value.Health.RequiresArbitration);
        Assert.Equal(exit.Use, value.Use);
        Assert.False(value.ActivationAvailable);
        var low = ResurgencePeakReturn.Reconcile(original, peak, Exit(peak, 1, 2)).Value!;
        Assert.Equal(1m, low.CurrentHp);
        Assert.Equal(2m, low.CurrentEnergy);
        Assert.True(low.Health.RequiresArbitration);
    }

    [Fact]
    public void PeakReturnNeverRevivesDyingOrDeadCharacter()
    {
        var original = Original();
        var peak = ResurgencePeakGeneration.Build(original, Scope, false, Weights()).Value!;
        foreach (var life in new[] { LifeState.Dying, LifeState.Dead })
        {
            var exit = Exit(peak, 0, 0, new(Life: life, LastMaximum: peak.HpMaximum, DeathFailures: 2));
            var value = ResurgencePeakReturn.Reconcile(original, peak, exit).Value!;
            Assert.Equal(0m, value.CurrentHp);
            Assert.Equal(0m, value.CurrentEnergy);
            Assert.Equal(life, value.Health.Life);
            Assert.Equal(2, value.Health.DeathFailures);
            Assert.True(value.Use.AwaitingAwakening);
        }
    }

    [Fact]
    public void PeakReturnPreservesWoundsAndInjuriesEvenWhenLedgerRequiresArbitration()
    {
        var original = Original();
        var prior = new HealthParcel("prior", HealthParcelKind.Solar, "fixture", 5, 5, HealingRestriction.NoRegeneration, 1);
        var injury = new InjuryRecord("injury", "arm", "fixture");
        original = original with
        {
            Resources = original.Resources! with
            {
                Health = original.Resources!.Health! with { Parcels = [prior], Injuries = [injury] }
            }
        };
        var before = JsonSerializer.Serialize(original);
        var peak = ResurgencePeakGeneration.Build(original, Scope, false, Weights()).Value!;
        var wound = new HealthParcel("new", HealthParcelKind.Cursed, "fixture", 100, 100, HealingRestriction.NoCure, 2);
        var health = new HealthState(Life: LifeState.Alive, LastMaximum: peak.HpMaximum,
            Parcels: [prior with { Remaining = 0 }, wound], Injuries: [injury]);
        var exit = Exit(peak, peak.HpMaximum - 100, 1, health);
        var value = ResurgencePeakReturn.Reconcile(original, peak, exit).Value!;
        Assert.Equal(health.Parcels!, value.Health.Parcels!);
        Assert.Equal(injury, Assert.Single(value.Health.Injuries!));
        Assert.True(value.Health.RequiresArbitration);
        health.Parcels![1] = wound with { Remaining = 1 };
        Assert.Equal(100m, value.Health.Parcels![1].Remaining);
        Assert.Equal(before, JsonSerializer.Serialize(original));
    }

    [Fact]
    public void PeakReturnRejectsChangedSnapshotOrForgedMaximumAndMismatchedAllocation()
    {
        var original = Original();
        var peak = ResurgencePeakGeneration.Build(original, Scope, false, Weights()).Value!;
        var exit = Exit(peak, 1, 1);
        Assert.Equal("resurgence_return_scope_mismatch", ResurgencePeakReturn.Reconcile(original, peak,
            exit with { Scope = Scope with { CharacterId = Guid.NewGuid() } }).Error);
        Assert.Equal("resurgence_return_scope_mismatch", ResurgencePeakReturn.Reconcile(original, peak,
            exit with { AllocationFingerprint = "different" }).Error);
        Assert.Equal("resurgence_return_peak_mismatch", ResurgencePeakReturn.Reconcile(original, peak with { HpMaximum = peak.HpMaximum + 1 }, exit).Error);
        Assert.Equal("resurgence_return_peak_mismatch", ResurgencePeakReturn.Reconcile(original with { CurrentEnergy = 18 }, peak, exit).Error);
    }

    [Fact]
    public void PeakReturnRequiresBrokenIntegrityAndLegitimateBalances()
    {
        var original = Original();
        var peak = ResurgencePeakGeneration.Build(original, Scope, false, Weights()).Value!;
        var exit = Exit(peak, 1, 1);
        Assert.Equal("resurgence_return_requires_broken_integrity", ResurgencePeakReturn.Reconcile(original, peak,
            exit with { Use = exit.Use with { RemainingIntegrity = 1, AwaitingAwakening = false } }).Error);
        Assert.Equal("resurgence_return_requires_broken_integrity", ResurgencePeakReturn.Reconcile(original, peak,
            exit with { Use = exit.Use with { AwaitingAwakening = false } }).Error);
        Assert.Equal("resurgence_return_invalid_balance", ResurgencePeakReturn.Reconcile(original, peak, exit with { CurrentHp = -1 }).Error);
        Assert.Equal("resurgence_return_invalid_balance", ResurgencePeakReturn.Reconcile(original, peak,
            exit with { CurrentEnergy = peak.EnergyMaximum + 1 }).Error);
    }

    [Fact]
    public void PeakReturnRejectsUnsettledEffectsAndMissingPriorHistory()
    {
        var original = Original();
        original = original with
        {
            Resources = original.Resources! with { Health = original.Resources!.Health! with { Injuries = [new("prior", "arm", "fixture")] } }
        };
        var peak = ResurgencePeakGeneration.Build(original, Scope, false, Weights()).Value!;
        var exit = Exit(peak, 1, 1);
        Assert.Equal("resurgence_return_history_resolution_required", ResurgencePeakReturn.Reconcile(original, peak, exit).Error);
        Assert.Equal("resurgence_return_health_resolution_required", ResurgencePeakReturn.Reconcile(original, peak,
            exit with { Health = exit.Health with { Frozen = true } }).Error);
        Assert.Equal("resurgence_return_invalid_health", ResurgencePeakReturn.Reconcile(original, peak,
            exit with { Health = exit.Health with { Life = LifeState.Dead } }).Error);
    }

    [Fact]
    public void VoluntaryWindowRequiresExplicitExceptionOwnTurnAndFullMovementAction()
    {
        var sheet = Original(nature: RacialEnergyNature.Divine);
        sheet = sheet with { CurrentHp = 1, Resources = sheet.Resources! with { Health = new(Life: LifeState.Alive) } };
        var before = JsonSerializer.Serialize(sheet);
        var missingException = RacialResurgenceRules.AssessVoluntaryWindow(sheet, false, true, true, false, true, true, true);
        Assert.Equal("resurgence_exceptional_circumstance_required", missingException.Reason);
        var wrongTurn = RacialResurgenceRules.AssessVoluntaryWindow(sheet, false, true, true, true, false, true, true);
        Assert.Equal("resurgence_own_turn_required", wrongTurn.Reason);
        var noMovement = RacialResurgenceRules.AssessVoluntaryWindow(sheet, false, true, true, true, true, false, true);
        Assert.Equal("resurgence_movement_action_required", noMovement.Reason);
        Assert.False(noMovement.BotMayProposeRemainingMainAction);
        Assert.Equal(before, JsonSerializer.Serialize(sheet));
    }

    [Fact]
    public void VoluntaryWindowDoesNotResetActionsOrAuthorizeActivation()
    {
        foreach (var nature in new[] { RacialEnergyNature.Divine, RacialEnergyNature.Demonic })
        {
            var sheet = Original(nature: nature);
            sheet = sheet with { CurrentHp = 1, Resources = sheet.Resources! with { Health = new(Life: LifeState.Alive) } };
            foreach (var main in new[] { false, true })
            {
                var value = RacialResurgenceRules.AssessVoluntaryWindow(sheet, false, true, true, true, true, true, main);
                Assert.Equal(RacialEligibility.Eligible, value.Eligibility);
                Assert.True(value.ConsumesFullMovementActionOnFutureActivation);
                Assert.Equal(main, value.BotMayProposeRemainingMainAction);
                Assert.False(value.ActivationAvailable);
            }
            var used = RacialResurgenceRules.AssessVoluntaryWindow(sheet, true, true, true, true, true, true, true);
            Assert.Equal("resurgence_already_used_in_campaign", used.Reason);
            Assert.False(used.ConsumesFullMovementActionOnFutureActivation);
            Assert.False(used.BotMayProposeRemainingMainAction);
        }
    }
}
