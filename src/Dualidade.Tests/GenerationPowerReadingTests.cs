using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

// D09-129, D09-169 e D09-170: índice por dimensão, contra uma referência que não depende do candidato.
public sealed class GenerationPowerReadingTests
{
    private static readonly Guid Master = Guid.NewGuid();
    private static CampaignState State() => CandidateTalentEligibilityTests.Campaign() with { Members = [new(Master, CampaignRole.GameMaster)] };
    private static GenerationQuickRequest Recipe(CampaignState state, int level = 4, decimal potential = 1) =>
        new(state.Revision, "42", 5, level, potential, 10000, .25m, VariabilityOverrides: new());
    private static GenerationPowerResult Read(CampaignState state, GenerationPowerRequest request)
    {
        var read = GenerationPowerReading.Build(state, Master, request);
        Assert.True(read.IsSuccess, read.Error);
        return read.Value!;
    }
    private static PowerDimension Of(GenerationPowerRow row, OptimizationMeasure measure) => row.Reading.Dimensions.Single(item => item.Measure == measure);

    [Fact]
    public void EveryDimensionStaysApartWithItsReferenceAndTheCoverageIsDeclared()
    {
        var state = State();
        var recipe = Recipe(state);
        var preview = GenerationQuickPreview.Build(state, Master, recipe).Value!;
        var result = Read(state, new(recipe));
        Assert.Equal(new PowerReference(4, 1, 10000), result.Reference);
        Assert.Equal((6, 11), (result.Measured.Length, result.Unmeasured.Length));
        Assert.Equal(Enum.GetValues<EvaluationDimension>().Order(), result.Measured.Concat(result.Unmeasured).Order());
        Assert.Contains(EvaluationDimension.RulesAuthority, result.Unmeasured);
        Assert.All(result.Candidates, row =>
        {
            Assert.False(row.Partial);
            // Coerência é da busca, não do personagem; benefício de maestria só se mede com um papel.
            Assert.Equal(Enum.GetValues<OptimizationMeasure>().Where(measure => measure is not (OptimizationMeasure.Coherence or OptimizationMeasure.MasteryBenefits)), row.Reading.Dimensions.Select(item => item.Measure));
            Assert.All(row.Reading.Dimensions, item => Assert.Equal(decimal.Round(100 * item.Value / item.Reference, 1, MidpointRounding.AwayFromZero), item.Index));
            // Os números são os da própria prévia.
            Assert.Equal(preview.Candidates[row.Slot].ProvisionalResources.Reserve, Of(row, OptimizationMeasure.EnergyReserve).Value);
            Assert.Equal(preview.Candidates[row.Slot].ProvisionalResources.Limit, Of(row, OptimizationMeasure.EnergyLimit).Value);
        });
        // Consulta não muda a campanha nem a prévia.
        Assert.Equal(preview.Candidates.Select(row => row.ProvisionalResources), GenerationQuickPreview.Build(state, Master, recipe).Value!.Candidates.Select(row => row.ProvisionalResources));
    }

    [Fact]
    public void WithoutAReferenceTheReadingMatchesTheMirrorOfTheSmartChoice()
    {
        var state = State();
        var recipe = Recipe(state) with { Optimization = new(0, 50) };
        var effects = GenerationQuickPreview.Build(state, Master, recipe).Value!.Candidates;
        Assert.All(Read(state, new(recipe)).Candidates, row => Assert.All(effects[row.Slot].Optimization!.Effects.Where(effect => effect.Measure != OptimizationMeasure.Coherence),
            effect => Assert.Equal((effect.After, effect.Mirror), (Of(row, effect.Measure).Value, Of(row, effect.Measure).Reference))));
    }

    [Fact]
    public void TheSameReferenceMakesDifferentLevelsComparableAndAStrongerOneLowersTheIndex()
    {
        var state = State();
        var reference = new PowerReference(2, 1, 10000);
        var low = Read(state, new(Recipe(state, 1), reference));
        var high = Read(state, new(Recipe(state, 4), reference));
        Assert.Equal(low.Opponent, high.Opponent);
        decimal Mean(GenerationPowerResult result, OptimizationMeasure measure) => result.Candidates.Average(row => Of(row, measure).Index!.Value);
        foreach (var measure in new[] { OptimizationMeasure.Attack, OptimizationMeasure.Endurance, OptimizationMeasure.EnergyReserve, OptimizationMeasure.Movement })
        {
            Assert.True(Mean(high, measure) > Mean(low, measure), measure.ToString());
            Assert.True(Mean(Read(state, new(Recipe(state, 1), reference with { Level = 8 })), measure) < Mean(low, measure), measure.ToString());
        }
        // Potencial da referência também conta.
        Assert.True(Mean(Read(state, new(Recipe(state, 1), reference with { Potential = 2 })), OptimizationMeasure.Attack) < Mean(low, OptimizationMeasure.Attack));
    }

    [Fact]
    public void TheReferenceOpponentIsAnEvenlySpentSheetAndNothingElse()
    {
        // Nível 1, conta feita à mão: 120 pontos em seis atributos dão 30 em cada um; 18 perícias com 1 ponto; 2 ranks, um por família.
        var opponent = CandidateOptimization.Opponent(new(1, 1, 0)).Value!;
        var modifier = Numbers.AttributeModifier(new(30));
        Assert.Equal((1, 1m, modifier + 1), (opponent.Level, opponent.Potential, opponent.Attack));
        Assert.True(opponent.Hp > 0 && opponent.Dodge > 0 && opponent.Passive > 0);
        foreach (var level in Enumerable.Range(2, 9))
        {
            var (before, after) = (CandidateOptimization.Opponent(new(level - 1, 1, 0)).Value!, CandidateOptimization.Opponent(new(level, 1, 0)).Value!);
            Assert.True(after.Hp > before.Hp && after.Attack >= before.Attack && after.Dodge >= before.Dodge);
        }
        // Aparo pede postura e contra-ataque, então ele não protege a referência: contra quem só esquiva ou bloqueia, sempre passa mais que o crítico.
        Assert.True(Of(Read(State(), new(Recipe(State()))).Candidates[0], OptimizationMeasure.Attack).Reference > .1m);
        // Estoque zero não vira índice infinito nem zero.
        var state = State();
        Assert.All(Read(state, new(Recipe(state), new(4, 1, 0))).Candidates, row => Assert.Null(Of(row, OptimizationMeasure.EnergyReserve).Index));
    }

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(11, 1, 0)]
    [InlineData(1, 0, 0)]
    [InlineData(1, 11, 0)]
    [InlineData(1, 1, -1)]
    public void AnImpossibleReferenceIsRefused(int level, int potential, int stock)
    {
        var state = State();
        Assert.Equal("invalid_power_reference", CandidateOptimization.Opponent(new(level, potential, stock)).Error);
        Assert.Equal("invalid_power_reference", GenerationPowerReading.Build(state, Master, new(Recipe(state), new(level, potential, stock))).Error);
    }

    [Fact]
    public void OnlyTheMasterReadsAndSpecialNatureIsMarkedAsPartial()
    {
        var state = State();
        Assert.Equal("not_found", GenerationPowerReading.Build(state, Guid.NewGuid(), new(Recipe(state))).Error);
        Assert.Equal("stale_revision", GenerationPowerReading.Build(state, Master, new(Recipe(state) with { ExpectedRevision = state.Revision + 1 })).Error);
        Assert.Equal("invalid_generation_quick_request", GenerationPowerReading.Build(state, Master, new(null!)).Error);
        Assert.All(Read(state, new(Recipe(state, 2) with { OriginPreset = "pure-goddess" })).Candidates, row => Assert.True(row.Partial));
    }

    // D09-062: o dano da prévia conta os mesmos dados que o combate rola em cada posto. Refeito por fora, face a face.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    public void AttackCountsTheDiceTheEngineGivesToEachRank(int rank)
    {
        var seed = CandidateAttributeGenerationTests.Seed();
        var attributes = CandidateAttributeGenerationTests.Value(CandidateAttributeGeneration.Build(new("npc", RacialOrigin.Human, CharacterClass.Martial, 4), new(1), seed, "recipe", 0));
        var skills = CandidateSkillGenerationTests.Value(CandidateSkillGeneration.Build(attributes, new(), seed, "recipe", 0));
        var groups = SheetCatalog.Masteries.Where(group => group.Conventional).Select(group => new VerifiedMasteryGroup(group, group.Source, true, true)).ToArray();
        // Escudo no máximo não vira maestria de ataque; o que a família medida não gasta vai para ele.
        var built = CandidateMasteryGeneration.Build(skills, new(groups.ToDictionary(group => group.Definition.Id, group => new MasteryRankPreference(Maximum: group.Definition.Id == "shields" ? 5 : group.Definition.Id == "long-blades" ? rank : 0, Weight: group.Definition.Id == "long-blades" ? 1000 : 1), StringComparer.Ordinal)),
            new("npc", groups), seed, "recipe", 0);
        Assert.True(built.IsSuccess, built.Error);
        var candidate = built.Value!;
        var blank = SheetRules.Create();
        var sheet = blank with
        {
            Level = skills.Attributes.Identity.Level,
            Attributes = [.. skills.Attributes.Attributes.Select(item => item.Allocation)],
            Skills = [.. skills.Skills.Select(item => item.Allocation)],
            Masteries = [.. candidate.Masteries.Select(item => item.Progress)]
        };
        var best = sheet.Masteries.Where(item => item.GroupId != "shields").Select(item => item.Rank).DefaultIfEmpty(0).Max();
        Assert.Equal(rank, best);
        var reference = new PowerReference(3, 1, 1000);
        var opponent = CandidateOptimization.Opponent(reference).Value!;
        var family = sheet.Masteries.FirstOrDefault(item => item.GroupId != "shields" && item.Rank == best)?.GroupId ?? "blunt";
        decimal Expected(AttributeKind kind)
        {
            var model = new ItemModel("w", "1", "w", ItemKind.Weapon, "Fixture", true, MaximumIntegrity: 1, Weapon: new(family, [new(1, 6)], [kind], 1, 1));
            var minimum = ScenarioReading.Read(sheet, [(EquipmentPlacement.PrimaryHand, model)], default, new ScenarioInput(new(10))).Weapons!.Single().MinimumDamage!.Value;
            var attack = CombatMath.Mod(sheet, kind) + best;
            var values = new DefenseValues(opponent.Passive, opponent.Dodge, opponent.Block, opponent.Parry);
            return new[] { DefenseChoice.None, DefenseChoice.Dodge, DefenseChoice.Block }.Min(choice => Enumerable.Range(1, 20).Sum(face =>
            {
                var (hit, critical) = CombatMath.AttackOutcome(face, face + attack, values, choice, false);
                return !hit ? 0 : (critical ? CombatMath.CriticalMultiplier(sheet.Level, false) : 1) * (choice == DefenseChoice.Block && face + attack <= opponent.Block ? .5m : 1);
            })) / 20 * minimum;
        }
        var read = CandidateOptimization.Read(candidate, reference).Value!.Dimensions.Single(item => item.Measure == OptimizationMeasure.Attack).Value;
        Assert.Equal(new[] { AttributeKind.Strength, AttributeKind.Speed, AttributeKind.Precision }.Max(Expected), read, 3);
    }
}
