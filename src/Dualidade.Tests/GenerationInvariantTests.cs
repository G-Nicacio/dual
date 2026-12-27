using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using static Dualidade.Tests.CandidateMechanicalEvaluationTests;

namespace Dualidade.Tests;

// D09-222: propriedades e fronteiras de regras já fechadas. Os valores esperados são escritos aqui, não lidos do motor.
public sealed class GenerationInvariantTests
{
    private static readonly Guid Master = Guid.Parse("fa0c06c1-9e7d-444a-a70b-467ec98af049");
    // P06/P07: 120 × 1,5^(N-1), 18 + 3 × (N-1) e N+1.
    private static readonly int[] AttributeBudget = [120, 180, 270, 405, 608, 911, 1367, 2050, 3075, 4613];
    private static readonly int[] SkillBudget = [18, 21, 24, 27, 30, 33, 36, 39, 42, 45];

    private static CampaignState State() => CandidateTalentEligibilityTests.Campaign() with
    {
        Members = [new(Master, CampaignRole.GameMaster)]
    };

    [Fact]
    public void EveryRandomRecipeIsEitherWhollyLegalOrRefusedExactlyWhenItCannotFit()
    {
        var state = State();
        var frozen = JsonSerializer.Serialize(state);
        var random = new Random(20261225);
        int built = 0, refused = 0, tightMaximum = 0, tightMinimum = 0, reductions = 0;
        for (var trial = 0; trial < 1500; trial++)
        {
            var level = random.Next(1, 5);
            var potential = new[] { 1m, 1.5m, 2m }[random.Next(3)];
            var budget = (int)Math.Round(AttributeBudget[level - 1] * potential, MidpointRounding.AwayFromZero);
            // Três pressões para chegar perto da fronteira: receita solta, mínimos altos e máximos baixos.
            var pressure = trial % 3;
            var attributes = Enum.GetValues<AttributeKind>().Where(_ => pressure > 0 || random.Next(2) == 0).Select(kind =>
            {
                if (pressure == 1)
                    return new GenerationQuickAttributeLimit(kind, random.Next(Math.Max(1, budget / 6 - 20), budget / 6 + 16));
                if (pressure == 2)
                    return new GenerationQuickAttributeLimit(kind, Maximum: random.Next(budget / 6 - 10, budget / 6 + 16));
                int? minimum = random.Next(3) == 0 ? random.Next(10, budget / 3) : null;
                int? maximum = random.Next(3) > 0 ? random.Next(minimum ?? 10, budget / 2) : null;
                return new GenerationQuickAttributeLimit(kind, minimum, maximum, minimum is null && maximum is null ? 3 : null);
            }).ToArray();
            var skills = SheetCatalog.Skills.Where(_ => random.Next(4) > 0).Select(id =>
            {
                if (random.Next(4) == 0)
                    return new GenerationQuickSkillLimit(id, Excluded: true);
                if (pressure == 2)
                    return new GenerationQuickSkillLimit(id, Maximum: random.Next(0, 5));
                int? minimum = random.Next(4) == 0 ? random.Next(1, 7) : null;
                return new GenerationQuickSkillLimit(id, minimum, random.Next(minimum ?? 0, 6 + (minimum ?? 0) / 2), Weight: random.Next(1, 9));
            }).ToArray();
            var request = new GenerationQuickRequest(state.Revision, $"{trial}", 2, level, potential, 10_001, random.Next(5) / 4m,
                Limits: attributes.Length + skills.Length == 0 ? null : new(attributes.Length == 0 ? null : attributes, skills.Length == 0 ? null : skills));

            // Conta própria: cabe quando a soma dos mínimos não passa do orçamento e a dos máximos o alcança.
            // O natural convencional 10 só cede, até 1, quando os mínimos pedidos não caberiam com ele inteiro.
            int Lowest(int natural) => Enum.GetValues<AttributeKind>().Sum(kind => Math.Max(natural, attributes.SingleOrDefault(a => a.Kind == kind)?.Minimum ?? natural));
            var highest = Enum.GetValues<AttributeKind>().Sum(kind => (long)(attributes.SingleOrDefault(a => a.Kind == kind)?.Maximum ?? budget));
            var fewest = skills.Sum(s => s.Minimum ?? 0);
            var most = SheetCatalog.Skills.Sum(id => skills.SingleOrDefault(s => s.Id == id) is { } s ? s.Excluded ? 0 : s.Maximum ?? 10 : 10);
            var points = SkillBudget[level - 1];
            var fits = Lowest(1) <= budget && budget <= highest && fewest <= points && points <= most;

            var result = GenerationQuickPreview.Build(state, Master, request);
            Assert.True(result.IsSuccess == fits, $"{trial}: {result.Error} {JsonSerializer.Serialize(request)}");
            if (!fits)
            {
                Assert.Equal("generation_quick_limits_infeasible", result.Error);
                Assert.Null(result.Value);
                refused++;
                continue;
            }
            built++;
            Assert.Equal(2, result.Value!.Candidates.Length);
            foreach (var row in result.Value.Candidates)
            {
                Assert.Equal(6, row.Attributes.Select(a => a.Kind).Distinct().Count());
                Assert.All(row.Attributes, a => { Assert.InRange(a.Natural, 1, 10); Assert.Equal(a.Natural, a.Cost); Assert.True(a.Invested >= 0); });
                var reduced = row.Attributes.Any(a => a.Natural != 10);
                Assert.Equal(Lowest(10) > budget, reduced);
                if (reduced) reductions++;
                Assert.Equal(budget, row.Attributes.Sum(a => a.Cost + a.Invested));
                Assert.Equal(16, row.Skills.Select(s => s.Id).Distinct().Count());
                Assert.All(row.Skills, s => Assert.InRange(s.Points, 0, 10));
                Assert.Equal(points, row.Skills.Sum(s => s.Points));
                Assert.All(row.Masteries!, m => { Assert.InRange(m.Rank, 0, 5); Assert.Equal(m.Rank, m.PurchasedPoints); Assert.Equal(0, m.Experience); });
                Assert.Equal(level + 1, row.Masteries!.Sum(m => m.PurchasedPoints));
                foreach (var limit in attributes)
                {
                    var total = row.Attributes.Single(a => a.Kind == limit.Kind) is var a ? a.Natural + a.Invested : 0;
                    Assert.InRange(total, limit.Minimum ?? 1, limit.Maximum ?? budget);
                    if (total == limit.Maximum) tightMaximum++;
                }
                foreach (var limit in skills)
                {
                    var bought = row.Skills.Single(s => s.Id == limit.Id).Points;
                    Assert.InRange(bought, limit.Minimum ?? 0, limit.Excluded ? 0 : limit.Maximum ?? 10);
                    if (limit.Minimum == bought) tightMinimum++;
                }
                Assert.Equal(row.ProvisionalResources.HpMaximum, row.ProvisionalResources.CurrentHp);
                Assert.Equal(row.ProvisionalResources.Reserve, row.ProvisionalResources.CurrentEnergy);
                Assert.Equal(501m, row.ProvisionalResources.Protected);
                Assert.InRange(row.ProvisionalResources.Reserve, 0, 10_001 - 501);
            }
        }
        Assert.Equal(frozen, JsonSerializer.Serialize(state));
        // A prova não vale se quase tudo couber, quase nada couber ou nenhum limite apertar.
        Assert.True(built > 300 && refused > 200 && tightMaximum > 100 && tightMinimum > 100 && reductions > 10,
            $"{built}/{refused}/{tightMaximum}/{tightMinimum}/{reductions}");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    public void EveryLevelBuysExactlyItsSkillsAndMasteriesAndNeverPassesMaster(int level)
    {
        var identity = new CandidateIdentityRequest("npc", RacialOrigin.PureGoddess, CharacterClass.Supernatural, level,
            Exceptions: level > 6 ? CandidateIdentityException.FirstEcho : CandidateIdentityException.None);
        var attributes = CandidateAttributeGenerationTests.Value(CandidateAttributeGeneration.Build(identity, new(1),
            CandidateAttributeGenerationTests.Seed(), "recipe", 0, IdentitySelection.AuthorAssigned,
            new("npc", RacialOrigin.PureGoddess, "fixture", FirstEcho: "author fixture")));
        Assert.Equal(level, attributes.Identity.Level);
        var skills = CandidateSkillGenerationTests.Value(CandidateSkillGenerationTests.Build(new(IncrementalSampling: true), attributes: attributes));
        Assert.Equal(SkillBudget[level - 1], skills.Budget);
        Assert.Equal(SkillBudget[level - 1], skills.Skills.Sum(skill => skill.Allocation.Points));
        Assert.All(skills.Skills, skill => Assert.InRange(skill.Allocation.Points, 0, 10));

        // Dois grupos guardam dez ranks: N9 fecha os dois em Mestre e N10 não tem onde gastar o décimo primeiro ponto.
        var two = CandidateMasteryGenerationTests.Build(new(), skills: skills);
        if (level == 10)
        {
            Assert.Equal("candidate_allocation_infeasible", two.Error);
            Assert.Null(two.Value);
        }
        else
        {
            var bought = CandidateMasteryGenerationTests.Value(two).Masteries;
            Assert.Equal(level + 1, bought.Sum(mastery => mastery.Progress.PurchasedPoints));
            Assert.All(bought, mastery => Assert.InRange(mastery.Progress.Rank, 0, 5));
            if (level == 9)
                Assert.All(bought, mastery => Assert.Equal(5, mastery.Progress.Rank));
        }
        var authority = CandidateMasteryGenerationTests.Authority();
        var three = CandidateMasteryGenerationTests.Value(CandidateMasteryGenerationTests.Build(new(),
            authority with { Groups = [.. authority.Groups, new(new("c", "Synthetic group C", false), "fixture", true, true)] }, skills));
        Assert.Equal(level + 1, three.Masteries.Sum(mastery => mastery.Progress.PurchasedPoints));
        Assert.All(three.Masteries, mastery => Assert.InRange(mastery.Progress.Rank, 0, 5));
    }

    [Fact]
    public void TrainingAtMasterLeavesNoRankToBuyInThatGroup()
    {
        var authority = CandidateMasteryGenerationTests.Authority(training: [new("a", 5, "approved training")]);
        var training = new Dictionary<string, IReadOnlyList<WeightedTrainingRank>> { ["a"] = [new(5, 1)] };
        var result = CandidateMasteryGenerationTests.Value(CandidateMasteryGenerationTests.Build(new(PriorTraining: training), authority));
        Assert.Equal(new MasteryProgress("a", 5, 0, 0), result.Masteries.Single(m => m.Progress.GroupId == "a").Progress);
        Assert.Equal(new MasteryProgress("b", 2, 0, 2), result.Masteries.Single(m => m.Progress.GroupId == "b").Progress);
        Assert.Equal("candidate_allocation_infeasible", CandidateMasteryGenerationTests.Build(
            new(new Dictionary<string, MasteryRankPreference> { ["b"] = new(Maximum: 1) }, training), authority).Error);
    }

    [Fact]
    public void OpenEncounterItsDiceAndTheClockNeverChangeAPreview()
    {
        var plain = State();
        var request = new GenerationQuickRequest(plain.Revision, "77", 6, 4, 1, 10_000, 1);
        var expected = JsonSerializer.Serialize(GenerationQuickPreview.Build(plain, Master, request).Value!.Candidates);
        var arena = GenerationPlacementTests.ArenaFixture(plain);
        var encounter = Assert.Single(arena.Encounters!);
        foreach (var (cursor, seed, clock) in new[] { (0, "fixture-seed", 0m), (1, "fixture-seed", 60m), (977, "another", 86_400m) })
        {
            var state = arena with
            {
                Encounters = [encounter with { RandomCursor = cursor, Seed = seed }],
                Timeline = (arena.Timeline ?? new()) with { Seconds = clock }
            };
            var before = JsonSerializer.Serialize(state);
            var result = GenerationQuickPreview.Build(state, Master, request with { ExpectedRevision = state.Revision });
            Assert.True(result.IsSuccess, result.Error);
            Assert.Equal(expected, JsonSerializer.Serialize(result.Value!.Candidates));
            Assert.Equal(before, JsonSerializer.Serialize(state));
        }
    }

    [Fact]
    public void ARareChoiceHasNoHiddenQuotaInsideABatch()
    {
        // Peso 1 contra 19, lotes de 20: a média é um raro por lote, mas a decisão é por candidato, sem garantia nem teto.
        const int batches = 2000;
        var state = State();
        var rare = Enumerable.Range(1, batches).Select(seed => GenerationQuickPreview.Build(state, Master,
            new(state.Revision, $"{seed}", 20, 1, 1, 10_000, 0, LevelChoices: [new(1, 19), new(4, 1)])).Value!
            .Candidates.Count(row => row.Level == 4)).ToArray();
        // Binomial(20; 0,05): 0,3585 sem nenhum, 0,2642 com dois ou mais. A tolerância passa de quatro desvios padrão.
        Assert.InRange(rare.Count(count => count == 0) / (double)batches, 0.3585 - 0.045, 0.3585 + 0.045);
        Assert.InRange(rare.Count(count => count >= 2) / (double)batches, 0.2642 - 0.045, 0.2642 + 0.045);
        Assert.InRange(rare.Average(), 0.9, 1.1);
    }

    [Fact]
    public void RulesNeverReachDatabaseWebOrTheLayersAboveThem()
    {
        static string[] References(System.Reflection.Assembly assembly) => assembly.GetReferencedAssemblies().Select(name => name.Name!).ToArray();
        static string[] Own(System.Reflection.Assembly assembly) => References(assembly).Where(name => name.StartsWith("Dualidade", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal).ToArray();
        var domain = typeof(CampaignState).Assembly;
        var rules = typeof(CandidateAttributeGeneration).Assembly;
        var application = typeof(GenerationQuickPreview).Assembly;
        Assert.Empty(Own(domain));
        Assert.Equal(["Dualidade.Domain"], Own(rules));
        Assert.Equal(["Dualidade.Domain", "Dualidade.Rules"], Own(application));
        foreach (var assembly in new[] { domain, rules, application })
            Assert.DoesNotContain(References(assembly), name => name.StartsWith("Npgsql", StringComparison.Ordinal)
                || name.StartsWith("Microsoft.", StringComparison.Ordinal) || name.StartsWith("System.Data", StringComparison.Ordinal)
                || name is "System.Net.Http" or "System.Net.Sockets" or "System.Net.WebSockets");
    }

    [Fact]
    public void LoadIsAcceptedAtTheExactLimitAndRefusedJustAboveIt()
    {
        // Carga por FOR efetiva: confortável 2 ×, transporte 5 ×. FOR 10 dá 20 kg e 50 kg.
        static Result<ManualEquipmentPlan> Carry(decimal weight)
        {
            var pack = new ItemModel("pack", "1", "Fixture", ItemKind.Consumable, "Fixture", true, WeightKg: weight, MaximumIntegrity: 1);
            var state = new CampaignState(Guid.NewGuid(), "Fixture", 0, [], [], [], [], [], [], [], [], [], Assets: new(Catalog: new(Items: [pack])));
            return ManualCandidateEquipment.Prepare(state, SheetRules.Create(), [new("pack", "1", EquipmentPlacement.Carried)]);
        }
        var exact = Carry(50);
        Assert.True(exact.IsSuccess, exact.Error);
        Assert.Equal((50m, 20m, 50m), (exact.Value!.WeightKg, exact.Value.ComfortableKg, exact.Value.TransportKg));
        Assert.Equal("equipment_load_limit", Carry(50.001m).Error);
    }

    [Fact]
    public void ResistanceWithoutATradeOffNeverLowersAnyDefenseMetric()
    {
        var build = Preview();
        foreach (var amount in new[] { 1m, 7m, 11m, 40m })
        {
            var scenario = new ReferenceDefenseScenario(Reference(), ArmorKind.None, AttackerAccuracy: 2,
                IncomingDamage: [new(DamageType.Physical, amount), new(DamageType.Radiant, 7)], ImmediateBarrier: 0);
            var without = CandidateMechanicalEvaluation.Defense(build, scenario);
            var with = CandidateMechanicalEvaluation.Defense(build, scenario with { Traits = [new(DamageType.Physical, Resistant: true)] });
            Assert.True(Measure(with, "defense.reference-damage").Value < Measure(without, "defense.reference-damage").Value
                || amount == 1 && Measure(with, "defense.reference-damage").Value == Measure(without, "defense.reference-damage").Value);
            Assert.Equal(without.Where(metric => metric.Id != "defense.reference-damage"), with.Where(metric => metric.Id != "defense.reference-damage"));

            var profile = CandidateUtilityTests.Profile("defense", "defense.reference-damage", EvaluationDimension.Defense, "hp", 100);
            profile = profile with { Weights = [profile.Weights[0] with { Normalization = MetricNormalization.BoundedDecrease }] };
            decimal Score(IReadOnlyList<MechanicalMetric> metrics) => CandidateUtility.Evaluate(
                metrics.Select(metric => new DimensionMetric(EvaluationDimension.Defense, metric)).ToArray(), profile).Value!.Score!.Value;
            Assert.True(Score(with) >= Score(without));
        }
    }

    [Theory]
    [InlineData(double.Epsilon)]
    [InlineData(1e-9)]
    [InlineData(1.0)]
    [InlineData(1e300)]
    public void SoftmaxStaysFiniteAtExtremeTemperaturesAndNeverKeepsAWorseBuild(double temperature)
    {
        var original = CandidateRefinementTests.Make(1);
        var better = CandidateRefinementTests.Make(20);
        var profile = CandidateUtilityTests.Profile("fixture", "attack.expected", EvaluationDimension.Offense, "hp", 50, temperature);
        for (ulong slot = 0; slot < 20; slot++)
        {
            CandidateRefinementMove Move(string id, CandidateBuildPreview build) => new(id, RefinementChange.Attributes, _ => Result<CandidateBuildPreview>.Success(build));
            var result = CandidateRefinement.Search(original, profile, [Move("better", better), Move("worse", CandidateRefinementTests.Make(.01m))],
                build => CandidateMechanicalEvaluation.Attack(build, Attack(accuracy: 5), Scenario(22))
                    .Select(metric => new DimensionMetric(EvaluationDimension.Offense, metric)).ToArray(),
                _ => true, CandidateAttributeGenerationTests.Seed(), "fixture", slot, 40);
            Assert.Equal(RefinementOutcome.Improved, result.Outcome);
            Assert.Same(better, result.Candidate);
        }
    }

    // Q09-16: o log só recebe código, contagem e a causa já filtrada por SafeFailure. Lê o código porque um campo novo vazaria sem nenhum erro aparecer.
    [Fact]
    public void EveryLogLineOfTheProductCarriesOnlyIdentifiersCountsAndFilteredCauses()
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Here())!, ".."));
        var calls = new[] { "Dualidade.Api", "Dualidade.Application", "Dualidade.Infrastructure", "Dualidade.Rules", "Dualidade.Domain" }
            .SelectMany(project => Directory.EnumerateFiles(Path.Combine(root, project), "*.cs", SearchOption.AllDirectories))
            .Where(file => !file.Replace('\\', '/').Contains("/obj/", StringComparison.Ordinal))
            .SelectMany(file => File.ReadLines(file)).Where(line => System.Text.RegularExpressions.Regex.IsMatch(line, @"(?<!Math)\.Log(Trace|Debug|Information|Warning|Error|Critical)?\(")).ToArray();
        Assert.NotEmpty(calls);
        Assert.All(calls, line =>
        {
            Assert.DoesNotContain("$\"", line);
            var values = System.Text.RegularExpressions.Regex.Match(line, "\"[^\"]*\"(?<values>[^;]*);").Groups["values"].Value;
            Assert.Matches(@"^(, (correlationId|count|SafeFailure\.Describe\(error\)))*\)$", values);
        });
    }
    private static string Here([System.Runtime.CompilerServices.CallerFilePath] string path = "") => path;
}
