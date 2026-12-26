using System.Numerics;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class GenerationSkillOddsTests
{
    private static readonly string[] Ids = SheetCatalog.Skills.Order(StringComparer.Ordinal).ToArray();

    // Enumeração exata, em frações, do próprio sorteio ponto a ponto: a fórmula precisa dar o mesmo.
    private static (BigInteger Up, BigInteger Down)[][] Enumerate(int budget, (int Minimum, int Maximum, int Weight)[] bounds)
    {
        var states = new Dictionary<string, (int[] Points, BigInteger Up, BigInteger Down)>
        { ["start"] = (bounds.Select(b => b.Minimum).ToArray(), 1, 1) };
        for (var spent = bounds.Sum(b => b.Minimum); spent < budget; spent++)
        {
            var next = new Dictionary<string, (int[] Points, BigInteger Up, BigInteger Down)>();
            foreach (var (points, up, down) in states.Values)
            {
                var active = Enumerable.Range(0, bounds.Length).Where(i => points[i] < bounds[i].Maximum).ToArray();
                var even = active.All(i => bounds[i].Weight == 0);
                var sum = active.Sum(i => even ? 1 : bounds[i].Weight);
                foreach (var i in active.Where(i => even || bounds[i].Weight > 0))
                {
                    var moved = points.ToArray(); moved[i]++;
                    var (a, b) = (up * (even ? 1 : bounds[i].Weight), down * sum);
                    if (next.TryGetValue(string.Join(',', moved), out var old))
                        (a, b) = (a * old.Down + old.Up * b, b * old.Down);
                    var common = BigInteger.GreatestCommonDivisor(a, b);
                    next[string.Join(',', moved)] = (moved, a / common, b / common);
                }
            }
            states = next;
        }
        return bounds.Select((bound, i) => Enumerable.Range(1, bound.Maximum).Select(k => states.Values
            .Where(state => state.Points[i] >= k).Aggregate((Up: BigInteger.Zero, Down: BigInteger.One), (sum, state) =>
                (sum.Up * state.Down + state.Up * sum.Down, sum.Down * state.Down))).ToArray()).ToArray();
    }

    [Fact]
    public void FormulaMatchesTheExactEnumerationOfTheDraw()
    {
        // As perícias não citadas ficam excluídas. N1 tem 18 pontos.
        (int Minimum, int Maximum, int Weight)[][] cases =
        [
            [(0, 10, 1), (0, 10, 1), (0, 10, 1)],
            [(0, 10, 4), (0, 10, 1), (0, 10, 1), (0, 3, 9)],
            [(2, 5, 1), (0, 10, 7), (1, 10, 2), (4, 4, 5)],
            [(0, 6, 3), (0, 6, 0), (0, 6, 1), (0, 6, 0), (0, 2, 1)],
            [(0, 10, 1), (0, 10, 1000000), (0, 4, 1)],
            [(0, 10, 2), (0, 8, 1)],
            [(9, 10, 1), (9, 10, 3), (0, 10, 1)],
            [(9, 10, 1), (8, 10, 3), (0, 10, 1)]
        ];
        foreach (var bounds in cases)
        {
            var preferences = Ids.Select((id, i) => (id, preference: i < bounds.Length
                ? new SkillPreference(bounds[i].Weight, bounds[i].Minimum, bounds[i].Maximum) : new SkillPreference(Excluded: true)))
                .ToDictionary(pair => pair.id, pair => pair.preference, StringComparer.Ordinal);
            var odds = CandidateSkillGeneration.Odds(1, preferences);
            Assert.True(odds.IsSuccess, odds.Error);
            var exact = Enumerate(18, bounds);
            for (var i = 0; i < bounds.Length; i++)
            {
                Assert.Equal(bounds[i].Maximum, odds.Value![i].AtLeast.Length);
                for (var k = 0; k < bounds[i].Maximum; k++)
                {
                    var value = odds.Value[i].AtLeast[k];
                    var (up, down) = exact[i][k];
                    Assert.Equal(up.IsZero ? 0 : Math.Exp(BigInteger.Log(up) - BigInteger.Log(down)), value, 1e-9);
                    // Certeza e impossibilidade só quando a enumeração as prova; nunca por arredondamento.
                    Assert.Equal(up.IsZero, value == 0);
                    Assert.Equal(up == down, value == 1);
                }
            }
            Assert.All(odds.Value!.Skip(bounds.Length), row => Assert.Empty(row.AtLeast));
        }
    }

    [Fact]
    public void ExpectedPointsAlwaysAddUpToTheBudgetAtEveryLevel()
    {
        for (var level = 1; level <= 10; level++)
        {
            var odds = CandidateSkillGeneration.Odds(level, new Dictionary<string, SkillPreference>
            {
                ["athletics"] = new(4),
                ["stealth"] = new(1000000, 0, 7),
                ["insight"] = new(0),
                ["medicine"] = new(1, 2, 9)
            }).Value!;
            Assert.Equal(18 + 3 * (level - 1), odds.Sum(row => row.Mean), 1e-7);
            Assert.All(odds, row => Assert.All(row.AtLeast.Zip(row.AtLeast.Skip(1)), pair => Assert.True(pair.Second <= pair.First + 1e-12)));
        }
        Assert.Equal("candidate_allocation_infeasible", CandidateSkillGeneration.Odds(1,
            Ids.ToDictionary(id => id, _ => new SkillPreference(1, 0, 1))).Error);
    }

    [Fact]
    public void MinimumsThatSpendTheWholeBudgetLeaveNothingToDraw()
    {
        var master = Guid.NewGuid();
        var state = CandidateTalentEligibilityTests.Campaign() with { Members = [new(master, CampaignRole.GameMaster)] };
        GenerationQuickSkillOdds Ask(int second) => GenerationQuickOdds.Build(state, master, new(state.Revision, "1", 1, 1, 1, 10000, 0,
            Limits: new(Skills: [new("athletics", Minimum: 9), new("stealth", Minimum: second)]))).Value!.Skills;

        var spent = Ask(9);
        Assert.Equal(0, spent.DrawnPoints);
        Assert.All(spent.Skills, row =>
        {
            var owned = row.Id is "athletics" or "stealth";
            Assert.Null(row.FirstPoint);
            Assert.Equal((owned ? 9 : 0, owned ? 1 : 0, 0), (row.Mean, row.AtLeastOne, row.AtMaximum));
        });

        // Com um ponto restante, a chance no primeiro ponto é a própria chance final das outras.
        var one = Ask(8);
        Assert.Equal(1, one.DrawnPoints);
        Assert.All(one.Skills, row => Assert.Equal(1.0 / 16, row.FirstPoint!.Value, 1e-12));
        Assert.All(one.Skills.Where(row => row.Id is not ("athletics" or "stealth")), row => Assert.Equal(1.0 / 16, row.AtLeastOne, 1e-9));
        Assert.Equal(1.0 / 16, one.Skills.Single(row => row.Id == "athletics").AtMaximum, 1e-9);
        Assert.Equal(0, one.Skills.Single(row => row.Id == "stealth").AtMaximum);
    }

    // Um peso de um milhão contra peso 1: quase certo não é certo, e quase impossível não é impossível.
    [Fact]
    public void RoundingNeverTurnsAnExtremeChanceIntoCertainty()
    {
        var odds = CandidateSkillGeneration.Odds(1, Ids.ToDictionary(id => id,
            id => new SkillPreference(id == "athletics" ? 1000000 : 1), StringComparer.Ordinal)).Value!;
        var heavy = odds.Single(row => row.Id == "athletics").AtLeast; var light = odds.Single(row => row.Id == "stealth").AtLeast;
        Assert.All(heavy.Concat(light), value => Assert.True(value is > 0 and < 1, $"{value:R}"));
        Assert.True(heavy[0] > 1 - 1e-12); Assert.True(light[9] < 1e-4);
    }

    // Frequência do gerador verdadeiro contra a teoria. Seeds fixas: o resultado é sempre o mesmo.
    [Fact]
    public void TheRealGeneratorFollowsTheTheory()
    {
        var master = Guid.NewGuid();
        var state = CandidateTalentEligibilityTests.Campaign() with { Members = [new(master, CampaignRole.GameMaster)] };
        var request = new GenerationQuickRequest(state.Revision, "1", 20, 4, 1, 10000, 0.5m, SkillPriorities: ["stealth", "insight"],
            Limits: new(Skills: [new("athletics", Maximum: 3), new("medicine", Excluded: true), new("persuasion", Minimum: 2, Weight: 6)]));
        var answer = GenerationQuickOdds.Build(state, master, request);
        Assert.True(answer.IsSuccess, answer.Error);
        var theory = answer.Value!.Skills;
        Assert.Equal(GenerationQuickOddsStatus.Feasible, theory.Status);
        Assert.Equal(25, theory.DrawnPoints);
        Assert.Equal(1, theory.Skills.Sum(row => row.FirstPoint ?? 0), 1e-9);
        Assert.Null(theory.Skills.Single(row => row.Id == "medicine").FirstPoint);
        var drawn = Enumerable.Range(1, 100).SelectMany(seed =>
            GenerationQuickPreview.Build(state, master, request with { Seed = $"{seed}" }).Value!.Candidates).ToArray();
        foreach (var row in theory.Skills)
        {
            var points = drawn.Select(candidate => candidate.Skills.Single(skill => skill.Id == row.Id).Points).ToArray();
            // 2.000 fichas: a tolerância passa de quatro desvios padrão em todos os casos.
            Assert.InRange(points.Average() - row.Mean, -0.2, 0.2);
            Assert.InRange(points.Count(value => value >= 1) / 2000.0 - row.AtLeastOne, -0.045, 0.045);
            Assert.InRange(points.Count(value => value == row.Maximum) / 2000.0 - row.AtMaximum, -0.045, 0.045);
        }
        // Peso não é chance final: peso 4 não dá quatro vezes a média de peso 1.
        var weighted = theory.Skills.Single(row => row.Id == "stealth"); var plain = theory.Skills.Single(row => row.Id == "deception");
        Assert.True(weighted.Mean < 4 * plain.Mean);
    }
}
