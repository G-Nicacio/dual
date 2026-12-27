using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using Npgsql;

namespace Dualidade.Tests;

// D09-033, 034, 042 a 045, 051, 054, 056, 133 a 135 e 140: a escolha inteligente só troca de lugar os pontos que o candidato já tem.
public sealed class GenerationOptimizationTests
{
    private static readonly Guid Master = Guid.NewGuid();
    private static CampaignState State() => CandidateTalentEligibilityTests.Campaign() with { Members = [new(Master, CampaignRole.GameMaster)] };
    private static GenerationQuickRequest Request(CampaignState state, GenerationQuickOptimization? optimization, int quantity = 3, int level = 4) =>
        new(state.Revision, "42", quantity, level, 1, 10000, .25m, VariabilityOverrides: new(), Optimization: optimization);
    private static GenerationQuickResult Built(CampaignState state, GenerationQuickRequest request)
    {
        var built = GenerationQuickPreview.Build(state, Master, request);
        Assert.True(built.IsSuccess, built.Error);
        return built.Value!;
    }
    private static string Points(GenerationQuickRow row) => JsonSerializer.Serialize((object[])[row.Attributes, row.Skills, row.Masteries!]);
    private static int Invested(GenerationQuickRow row, AttributeKind kind) => row.Attributes.Single(item => item.Kind == kind).Invested;
    private static decimal After(GenerationQuickRow row, OptimizationMeasure measure) => row.Optimization!.Effects.Single(effect => effect.Measure == measure).After;
    // A mesma conta que ordena as trocas, refeita por fora com os números mostrados e foco igual, sem coerência.
    private static decimal Utility(OptimizationOutcome outcome, bool after = true) => outcome.Effects.Sum(effect =>
    {
        var value = after ? effect.After : effect.Before;
        return value / (value + effect.Mirror) * (effect.Measure is OptimizationMeasure.Attack or OptimizationMeasure.Endurance or OptimizationMeasure.Skills ? 1 : .5m);
    }) / 5;

    [Fact]
    public void WithoutTheChoiceNothingChangesAndQualityZeroChangesNoPoint()
    {
        var state = State();
        var old = Built(state, Request(state, null));
        Assert.DoesNotContain("Optimization", JsonSerializer.Serialize(old));
        var zero = Built(state, Request(state, new(0, 50)));
        Assert.Equal(old.Candidates.Select(Points), zero.Candidates.Select(Points));
        Assert.All(zero.Candidates, row => Assert.Equal((OptimizationStatus.NothingBetter, 1), (row.Optimization!.Status, row.Optimization.Operations)));
        Assert.NotEqual(old.Candidates.Select(Points), Built(state, Request(state, new(100, 50))).Candidates.Select(Points));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(4, false)]
    [InlineData(1, true)]
    [InlineData(4, true)]
    public void EveryPointIsSpentOnceAndTheSameSeedGivesTheSamePeople(int level, bool careful)
    {
        var state = State();
        var request = Request(state, new(100, 30, careful), level: level);
        var plain = Built(state, request with { Optimization = null }).Candidates;
        var rows = Built(state, request).Candidates;
        Assert.Equal(rows.Select(row => JsonSerializer.Serialize(row)), Built(state, request).Candidates.Select(row => JsonSerializer.Serialize(row)));
        Assert.All(rows.Zip(plain), pair =>
        {
            Assert.Equal(pair.Second.Attributes.Select(item => (item.Kind, item.Natural, item.Cost)), pair.First.Attributes.Select(item => (item.Kind, item.Natural, item.Cost)));
            Assert.Equal(pair.Second.Attributes.Sum(item => item.Invested), pair.First.Attributes.Sum(item => item.Invested));
            Assert.Equal(SheetRules.Budget(level).Skills, pair.First.Skills.Sum(item => item.Points));
            Assert.Equal(SheetRules.Budget(level).Masteries, pair.First.Masteries!.Sum(item => item.PurchasedPoints));
            Assert.All(pair.First.Skills, item => Assert.InRange(item.Points, 0, 10));
            Assert.All(pair.First.Masteries!, item => Assert.InRange(item.Rank, 0, 5));
        });
        // Um candidato não depende de quantos vieram junto.
        Assert.Equal(Points(rows[0]), Points(Built(state, request with { Quantity = 1 }).Candidates[0]));
    }

    [Fact]
    public void MoreQualityNeverMeansLessUtilityAndTheReportedNumbersProveTheGain()
    {
        var state = State();
        var steps = new[] { 0, 25, 50, 75, 100 }.Select(quality => Built(state, Request(state, new(quality, 0))).Candidates).ToArray();
        for (var slot = 0; slot < 3; slot++)
        {
            var utilities = steps.Select(rows => Utility(rows[slot].Optimization!)).ToArray();
            Assert.Equal(utilities.Order(), utilities);
            Assert.True(utilities[^1] > utilities[0] + .05m);
            // Qualidade baixa fica mesmo no caminho: ganha, mas menos que a cheia.
            Assert.True(utilities[0] < utilities[1] && utilities[1] < utilities[^1]);
            Assert.Equal(utilities[0], Utility(steps[^1][slot].Optimization!, after: false));
        }
    }

    [Fact]
    public void TalentGainsCompareTheSameSheetWithAndWithoutTheEffect()
    {
        var built = CandidateTalentEligibilityTests.Masteries();
        var none = new Dictionary<string, int>();
        decimal[] Gains(OptimizationFocus focus, IReadOnlyDictionary<string, decimal> weights, params (PassiveCombatBonuses, IReadOnlyDictionary<string, int>)[] effects) =>
            [.. CandidateOptimization.TalentGains(built, new(1, 0, false, focus), weights, [.. effects.Select((effect, index) => (index.ToString(), effect.Item1, effect.Item2))]).Value!
                .OrderBy(item => item.Key, StringComparer.Ordinal).Select(item => item.Value)];
        var even = new Dictionary<string, decimal>();
        // Nada, esquiva alta, movimento, e aparo, que a conta não supõe disponível.
        var all = Gains(new(), even, (default, none), (new(Dodge: 8), none), (new(MovementBeforeConditionMultiplier: 2), none), (new(Parry: 8), none), (default, new Dictionary<string, int> { ["medicine"] = 2 }));
        Assert.Equal((0m, 0m), (all[0], all[3]));
        Assert.True(all[1] > 0 && all[2] > 0 && all[4] > 0, string.Join(' ', all));
        // Foco e pesos do mestre decidem o que vale.
        Assert.Equal(0, Gains(new(1, 1, 0, 0, 0), even, (new(MovementBeforeConditionMultiplier: 2), none))[0]);
        Assert.Equal(0, Gains(new(), new Dictionary<string, decimal> { ["medicine"] = 0 }, (default, new Dictionary<string, int> { ["medicine"] = 2 }))[0]);
        Assert.Equal("invalid_candidate_optimization", CandidateOptimization.TalentGains(built, new(2, 0, false, new()), even, []).Error);
    }

    // D09-074: contra um golpe só vale a melhor reação, então esquiva e bloqueio dividem o mesmo ganho; o que mede coisas diferentes só soma.
    [Fact]
    public void TalentPairsAreWorthWhatTheyAddBeyondEachOneAlone()
    {
        var built = CandidateTalentEligibilityTests.Masteries();
        var none = new Dictionary<string, int>();
        (string, PassiveCombatBonuses, IReadOnlyDictionary<string, int>)[] talents = [("block", new(Block: 8), none), ("dodge", new(Dodge: 8), none),
            ("move", new(MovementBeforeConditionMultiplier: 2), none), ("nothing", new(Parry: 8), none)];
        var recipe = new OptimizationRecipe(1, 0, false, new());
        var alone = CandidateOptimization.TalentGains(built, recipe, new Dictionary<string, decimal>(), talents).Value!;
        var pairs = CandidateOptimization.TalentPairGains(built, recipe, new Dictionary<string, decimal>(), talents, alone).Value!;
        // Quem não vale nada sozinho não entra em par nenhum.
        Assert.Equal([("block", "dodge"), ("block", "move"), ("dodge", "move")], pairs.Select(pair => (pair.First, pair.Second)));
        Assert.True(pairs[0].Gain < 0, pairs[0].ToString());
        Assert.All(pairs.Skip(1), pair => Assert.InRange(pair.Gain, -.0000001m, .0000001m));
    }

    [Fact]
    public void CarefulSearchIsEffortAndNeverEndsWorse()
    {
        var state = State();
        // Sem variabilidade as duas seguem o mesmo caminho, e a cuidadosa só vai mais longe.
        var request = Request(state, new(100, 0), 1, 1) with { Variability = 0 };
        var quick = Built(state, request).Candidates[0].Optimization!;
        var careful = Built(state, request with { Optimization = new(100, 0, true) }).Candidates[0].Optimization!;
        Assert.True(careful.Operations > quick.Operations);
        Assert.True(Utility(careful) >= Utility(quick));
        // O limite vale para toda conta, inclusive as que só escolhem quais trocas tentar.
        Assert.Equal((OptimizationStatus.OperationLimit, CandidateOptimization.QuickOperations), (quick.Status, quick.Operations));
        var wide = Request(state, new(100, 0), 20, 4);
        foreach (var (effort, limit) in new[] { (false, CandidateOptimization.QuickOperations), (true, CandidateOptimization.CarefulOperations) })
        {
            var rows = Built(state, wide with { Optimization = new(100, 0, effort) }).Candidates;
            Assert.All(rows, row => Assert.InRange(row.Optimization!.Operations, 1, limit));
            Assert.All(rows, row => Assert.Equal(row.Optimization!.Status == OptimizationStatus.OperationLimit, row.Optimization.Operations == limit));
        }
    }

    // As conferências rápidas não pagam a busca, mas recusam a mesma receita que a prévia recusaria.
    [Fact]
    public void QuickChecksRefuseTheSameSearchThePreviewRefuses()
    {
        var state = State(); var limits = new GenerationQuickLimits(Skills: [new("medicine", Minimum: 3)]); var master = state.Members.Single(member => member.Role == CampaignRole.GameMaster).UserId;
        void Same(CampaignState campaign, GenerationQuickRequest request, string error)
        {
            Assert.Equal(error, GenerationQuickPreview.Build(campaign, master, request).Error);
            Assert.Equal(error, GenerationQuickLimitCheck.Build(campaign, master, request).Error);
            Assert.Equal(error, GenerationQuickOdds.Build(campaign, master, request).Error);
        }
        var fine = Request(state, new(100, 50), 2) with { Limits = limits };
        Assert.True(GenerationQuickLimitCheck.Build(state, master, fine).IsSuccess); Assert.True(GenerationQuickOdds.Build(state, master, fine).IsSuccess);
        foreach (var bad in new GenerationQuickOptimization[] { new(101, 0), new(-1, 0), new(100, 101), new(100, 0, Focus: new(0, 0, 0, 0, 0)), new(0, 0, Focus: new(11)), new(100, 0, Attribute: (AttributeKind)99), new(100, 0, Mastery: "vox") })
            Same(state, fine with { Optimization = bad }, "invalid_generation_optimization");
        Same(state with { MasteryRankCosts = [0, 1, 2, 3, 4, 5] }, fine, "generation_optimization_masteries_unavailable");
    }

    [Fact]
    public void FocusDecidesWhereThePointsGo()
    {
        var state = State();
        GenerationQuickRow Focused(OptimizationFocus focus) => Built(state, Request(state, new(100, 0, true, focus), 1)).Candidates[0];
        var attack = Focused(new(10, 0, 0, 0, 0));
        var endurance = Focused(new(0, 10, 0, 0, 0));
        var energy = Focused(new(0, 0, 10, 0, 0));
        Assert.Equal([OptimizationMeasure.Attack], attack.Optimization!.Effects.Select(effect => effect.Measure));
        Assert.True(Invested(endurance, AttributeKind.Constitution) > Invested(attack, AttributeKind.Constitution) + 50);
        Assert.True(Invested(energy, AttributeKind.Will) > Invested(endurance, AttributeKind.Will) + 50);
        Assert.Equal(10, energy.Skills.Single(item => item.Id == "manipulation").Points);
        // D09-051: o efeito de Instinto e Reflexos na defesa entra inteiro, sem desconto para equilibrar com as outras perícias.
        Assert.True(endurance.Skills.Where(item => item.Id is "instinct" or "reflexes").Sum(item => item.Points) >= 10);
        // Quem só quer atacar junta os ranks numa família só, porque o acerto usa uma.
        Assert.Equal(5, attack.Masteries!.Max(item => item.Rank));
    }

    [Fact]
    public void TheAnchorDefinesWhichAttackIsMeasured()
    {
        var state = State();
        var row = Built(state, Request(state, new(100, 0, true, new(1, 0, 0, 0, 0), AttributeKind.Intelligence, "bows"), 1)).Candidates[0];
        Assert.Equal((AttributeKind.Intelligence, "bows"), (row.Optimization!.Attribute, row.Optimization.Mastery));
        Assert.Equal(5, row.Masteries!.Single(item => item.Id == "bows").Rank);
        Assert.True(Invested(row, AttributeKind.Intelligence) > 200);
        // Sem âncora, o ataque é sempre físico.
        Assert.All(Built(state, Request(state, new(100, 0))).Candidates, free =>
            Assert.Contains(free.Optimization!.Attribute, new[] { AttributeKind.Strength, AttributeKind.Speed, AttributeKind.Precision }));
    }

    [Fact]
    public void CoherenceKeepsTheDivisionTheRecipeDrew()
    {
        var state = State();
        decimal Kept(int coherence) => Built(state, Request(state, new(100, coherence))).Candidates.Zip(Built(state, Request(state, null)).Candidates)
            .Average(pair => (decimal)pair.First.Attributes.Zip(pair.Second.Attributes).Sum(item => Math.Abs(item.First.Invested - item.Second.Invested)));
        var (free, half, full) = (Kept(0), Kept(50), Kept(100));
        Assert.True(full < half && half < free, $"{free} {half} {full}");
        Assert.DoesNotContain(Built(state, Request(state, new(100, 0))).Candidates[0].Optimization!.Effects, effect => effect.Measure == OptimizationMeasure.Coherence);
    }

    [Fact]
    public void LimitsAndLocksAlwaysWin()
    {
        var state = State();
        var request = Request(state, new(100, 0, true), 2) with
        {
            Limits = new([new(AttributeKind.Intelligence, Minimum: 60), new(AttributeKind.Speed, Maximum: 40)],
                [new("instinct", Maximum: 2), new("reflexes", Excluded: true), new("performance", Minimum: 5)]),
            SeedOverrides = [new(1, SkillsSeed: "7", MasteriesSeed: "7", AttributesSeed: "7", AttributePins: [new(AttributeKind.Precision, 3)],
                SkillPins: [new("manipulation", 1)], MasteryPins: [new("flexible", 2)])]
        };
        var rows = Built(state, request).Candidates;
        Assert.All(rows, row =>
        {
            Assert.True(row.Attributes.Single(item => item.Kind == AttributeKind.Intelligence).Base >= 60);
            Assert.True(row.Attributes.Single(item => item.Kind == AttributeKind.Speed).Base <= 40);
            Assert.InRange(row.Skills.Single(item => item.Id == "instinct").Points, 0, 2);
            Assert.Equal(0, row.Skills.Single(item => item.Id == "reflexes").Points);
            Assert.True(row.Skills.Single(item => item.Id == "performance").Points >= 5);
        });
        Assert.Equal((3, 1, 2), (Invested(rows[1], AttributeKind.Precision), rows[1].Skills.Single(item => item.Id == "manipulation").Points,
            rows[1].Masteries!.Single(item => item.Id == "flexible").Rank));
        // Tudo fixado: não há o que trocar, e a ficha sai exatamente como o mestre deixou.
        var fixedRow = rows[1];
        var all = Built(state, request with
        {
            SeedOverrides = [new(1, "7", "7", "7", fixedRow.Attributes.Select(item => new GenerationQuickAttributePin(item.Kind, item.Invested)).ToArray(),
                fixedRow.Skills.Select(item => new GenerationQuickSkillPin(item.Id, item.Points)).ToArray(),
                SheetCatalog.Masteries.Where(group => group.Conventional).Select(group => new GenerationQuickMasteryPin(group.Id,
                    fixedRow.Masteries!.SingleOrDefault(item => item.Id == group.Id)?.Rank ?? 0)).ToArray())]
        }).Candidates[1];
        Assert.Equal(Points(fixedRow), Points(all));
        Assert.Equal(OptimizationStatus.NothingBetter, all.Optimization!.Status);
    }

    [Fact]
    public void ExtremeEventAndMasterGrantsAreRespected()
    {
        var state = State();
        var extreme = Request(state, new(100, 0)) with { ExtremeChance = 100 };
        Assert.All(Built(state, extreme).Candidates.Zip(Built(state, extreme with { Optimization = null }).Candidates), pair =>
        {
            Assert.Equal(pair.Second.Extreme, pair.First.Extreme);
            Assert.Equal(pair.Second.Extreme!.Points, Invested(pair.First, pair.First.Extreme!.Kind!.Value));
        });
        // Natural concedido não muda, e o retorno marginal dele aparece: quem já tem Força enorme não investe mais nela.
        var granted = Request(state, new(100, 0, Focus: new(1, 1, 0, 0, 0)), 1) with
        { InitialNaturals = [new(Guid.NewGuid(), 0, AttributeKind.Strength, 5000, 0, "Concessão do mestre")] };
        var row = Built(state, granted).Candidates[0];
        Assert.Equal(5000, row.Attributes.Single(item => item.Kind == AttributeKind.Strength).Natural);
        Assert.True(Invested(row, AttributeKind.Strength) < 20);
        Assert.True(Invested(row, AttributeKind.Constitution) > 100);
    }

    // D09-020 e 044: a mesma receita e a mesma seed, com e sem o natural. O que já é alto rende menos por ponto, e a busca leva os pontos para outro lugar.
    [Theory]
    [InlineData(AttributeKind.Strength)]
    [InlineData(AttributeKind.Constitution)]
    [InlineData(AttributeKind.Will)]
    public void AHigherNaturalMovesTheInvestmentElsewhere(AttributeKind kind)
    {
        var state = State();
        var request = Request(state, new(100, 0, true), 1);
        var common = Built(state, request).Candidates[0];
        var born = Built(state, request with { InitialNaturals = [new(Guid.NewGuid(), 0, kind, 2000, 10, "Concessão do mestre")] }).Candidates[0];
        Assert.True(Invested(common, kind) > 0, Points(common));
        Assert.True(Invested(born, kind) < Invested(common, kind), $"{Invested(common, kind)} {Invested(born, kind)}");
        Assert.Equal(common.Attributes.Sum(item => item.Invested), born.Attributes.Sum(item => item.Invested));
    }

    // D09-063: todo pacote de postos possível numa família, medido um por um com o resto da ficha parado. A busca chega ao melhor deles.
    [Fact]
    public void TheSearchReachesTheBestRankPackageAmongAllOfThem()
    {
        var state = State();
        var request = Request(state, new(100, 0, true, new(1, 0, 0, 0, 0), Mastery: "bows"), 1, 2) with { Variability = 0 };
        var found = Built(state, request).Candidates[0];
        var budget = SheetRules.Budget(2).Masteries;
        var conventional = SheetCatalog.Masteries.Where(group => group.Conventional).Select(group => group.Id).ToArray();
        decimal Measured(int rank)
        {
            var left = budget - rank;
            var pins = conventional.Select(id => { var own = id == "bows" ? rank : Math.Min(5, left); left -= id == "bows" ? 0 : own; return new GenerationQuickMasteryPin(id, own); }).ToArray();
            return After(Built(state, request with
            {
                Optimization = request.Optimization! with { Quality = 0 },
                SeedOverrides = [new(0, "42", "42", "42",
                [.. found.Attributes.Select(item => new GenerationQuickAttributePin(item.Kind, item.Invested))], [.. found.Skills.Select(item => new GenerationQuickSkillPin(item.Id, item.Points))], pins)]
            }).Candidates[0], OptimizationMeasure.Attack);
        }
        var packages = Enumerable.Range(0, Math.Min(5, budget) + 1).Select(Measured).ToArray();
        Assert.True(packages.Distinct().Count() > 1);
        Assert.Equal(packages.Max(), After(found, OptimizationMeasure.Attack));
    }

    [Fact]
    public void ImpossibleChoicesAreRefused()
    {
        var state = State();
        string? Error(GenerationQuickRequest request) => GenerationQuickPreview.Build(state, Master, request).Error;
        foreach (var wrong in new GenerationQuickOptimization[] { new(-1, 0), new(101, 0), new(50, 101), new(50, 0, Focus: new(0, 0, 0, 0, 0)),
            new(50, 0, Focus: new(11)), new(50, 0, Attribute: (AttributeKind)9), new(50, 0, Mastery: "vox"), new(50, 0, Mastery: "nada") })
            Assert.Equal("invalid_generation_optimization", Error(Request(state, wrong)));
        Assert.Equal("generation_optimization_plan_unsupported", Error(Request(state, new(50, 50), 1) with { InitialImmortals = [new(0, "Momento", "Fonte", 30, true)] }));
        Assert.Equal("generation_optimization_masteries_unavailable", GenerationQuickPreview.Build(state with { MasteryRankCosts = [0, 1, 2, 3, 4, 5] }, Master, Request(state, new(50, 50))).Error);
    }

    [Fact]
    public void ExplanationAndOddsDoNotPretendTheDrawDecided()
    {
        var state = State();
        var request = Request(state, new(100, 50), 1) with { SeedOverrides = [new(0, AttributesSeed: "7", AttributePins: [new(AttributeKind.Will, 20, GenerationPinOrigin.Manual)])] };
        var facts = GenerationQuickExplanation.Build(state, Master, request).Value!.Candidates[0].Facts;
        Assert.Equal(GenerationQuickFactOrigin.Manual, facts.Single(fact => fact.Property == $"attribute:{(int)AttributeKind.Will}").Origin);
        Assert.Equal(5 + 16 + 10, facts.Count(fact => fact.Origin == GenerationQuickFactOrigin.Optimized));
        Assert.DoesNotContain(facts, fact => fact.Origin is GenerationQuickFactOrigin.Drawn or GenerationQuickFactOrigin.WeightsDrawn);
        Assert.DoesNotContain(GenerationQuickExplanation.Build(state, Master, request with { Optimization = new(0, 50) }).Value!.Candidates[0].Facts,
            fact => fact.Origin == GenerationQuickFactOrigin.Optimized);
        Assert.Equal(GenerationQuickOddsStatus.Unknown, GenerationQuickOdds.Build(state, Master, request).Value!.Skills.Status);
        Assert.Equal(GenerationQuickOddsStatus.Feasible, GenerationQuickOdds.Build(state, Master, request with { Optimization = null }).Value!.Skills.Status);
    }

    [Fact]
    public void ArchetypePopulationsStayDiverseWhileKeepingTheirPreferences()
    {
        var state = State();
        var rows = Built(state, Request(state, new(100, 50), 20) with
        {
            Specialization = 50,
            Primary = [AttributeKind.Speed, AttributeKind.Precision],
            Secondary = [AttributeKind.Strength, AttributeKind.Constitution],
            SkillPriorities = ["acrobatics"],
            MasteryPriorities = ["long-blades"]
        }).Candidates;
        Assert.True(rows.Select(Points).Distinct().Count() >= 15);
        Assert.All(rows, row => Assert.True(Invested(row, AttributeKind.Speed) + Invested(row, AttributeKind.Precision) > Invested(row, AttributeKind.Intelligence) + Invested(row, AttributeKind.Will)));
        Assert.True(rows.Count(row => row.Masteries!.MaxBy(item => item.Rank)!.Id == "long-blades") >= 12);
    }

    [Fact]
    public void TheCompositeBatchCarriesTheChoice()
    {
        var state = State();
        var recipe = new GenerationTemplateRecipe(2, 1, 10000, 0, 0, [], [], Optimization: new(100, 20));
        var part = GenerationComposites.Build(state, Master, new(state.Revision, "7", [new("Guarda", 2, recipe)])).Value!.Groups[0].Parts[0].Preview!;
        Assert.Equal(new(100, 20), part.Optimization);
        Assert.All(part.Candidates, row => Assert.NotNull(row.Optimization));
    }

    [PostgresFact]
    public async Task TheChoiceSurvivesDraftCopyRevalidationAndConfirmation()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await GenerationDraftPersistenceTests.User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Optimization", default);
        var commands = new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), (await GenerationDraftPersistenceTests.State(store, campaign)).Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"))).IsSuccess);
        var state = await GenerationDraftPersistenceTests.State(store, campaign);
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var recipe = new GenerationQuickRequest(state.Revision, "42", 2, 2, 1, 10000, .25m, Optimization: new(100, 50, Focus: new(2), Mastery: "bows"));
        GenerationQuickReviewRow[] review = [new(0, false, true, false, "A"), new(1, false, true, false, "B")];
        var id = Guid.NewGuid();
        Task<Result<GenerationQuickDraftResult>> Save(long revision, GenerationQuickRequest sent) =>
            drafts.Save(campaign, gm, new(id, revision, GenerationQuickPreview.Version, 1, sent, review, SheetRules.MasteryBudgetVersion));
        var saved = await Save(0, recipe);
        Assert.True(saved.IsSuccess, saved.Error);
        Assert.Equal("generation_quick_draft_revalidation_required", (await Save(1, recipe with { Optimization = null })).Error);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.RenameCampaign, Name: "Renamed"))).IsSuccess);
        state = await GenerationDraftPersistenceTests.State(store, campaign);
        var expected = JsonSerializer.Serialize(saved.Value!.Preview with { CampaignRevision = state.Revision });
        Assert.Equal(expected, JsonSerializer.Serialize((await drafts.PrepareRevisionCopy(campaign, gm, id, 1, state.Revision)).Value!.Preview));
        Assert.Equal(expected, JsonSerializer.Serialize((await drafts.Revalidate(campaign, gm, id, new(1, state.Revision))).Value!.Preview));
        Assert.True((await new GenerationQuickConfirmationReadiness(store).Inspect(campaign, gm, id, new(2, state.Revision, review))).IsSuccess);
        var prepared = await new GenerationStarterConfirmation(store, TimeProvider.System).Prepare(campaign, gm, id, new(2, state.Revision, review));
        Assert.True(prepared.IsSuccess, prepared.Error);
    }
}
