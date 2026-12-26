using System.Globalization;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

// Parecer de 26/12/2026, 5.3: diversidade e coerência observadas em 0, 25, 50, 75 e 100%.
// As linhas são as mesmas de docs/fase09/mega3-formulas-variabilidade.md. Mudou o número, muda o documento e a versão da conta.
public sealed class GenerationVariabilityReferenceTests
{
    private static readonly Guid Master = Guid.NewGuid();
    private static readonly AttributeKind[] Primary = [AttributeKind.Speed, AttributeKind.Precision], Secondary = [AttributeKind.Strength, AttributeKind.Constitution];
    private static readonly string[] SkillChoices = ["reflexes", "acrobatics", "perception"], MasteryChoices = ["long-blades", "short-blades"];

    private static GenerationQuickResult Built(string seed, int quantity, decimal variability, GenerationQuickOptimization? optimization = null)
    {
        var state = CandidateTalentEligibilityTests.Campaign() with { Members = [new(Master, CampaignRole.GameMaster)] };
        var built = GenerationQuickPreview.Build(state, Master, new(state.Revision, seed, quantity, 4, 1, 10000, variability, 50, Primary, Secondary,
            SkillPriorities: SkillChoices, MasteryPriorities: MasteryChoices, VariabilityOverrides: new(), Optimization: optimization));
        Assert.True(built.IsSuccess, built.Error);
        return built.Value!;
    }
    private static string Percent(decimal value) => (value * 100).ToString("0.0", CultureInfo.InvariantCulture);
    private static string Row(GenerationQuickRow[] people, GenerationQuickRow still, Func<GenerationQuickRow, (string Id, int Points)[]> read, string[] preferred)
    {
        var center = read(still).ToDictionary(item => item.Id, item => item.Points);
        decimal total = center.Values.Sum();
        var rows = people.Select(read).ToArray();
        Assert.All(rows, row => Assert.Equal(total, row.Sum(item => item.Points)));
        // Pontos que mudaram de lugar em relação a quem não varia, e pontos que ficaram no que a receita prefere.
        var moved = rows.Average(row => row.Select(item => item.Id).Union(center.Keys)
            .Sum(id => Math.Abs(row.FirstOrDefault(item => item.Id == id).Points - center.GetValueOrDefault(id))) / 2 / total);
        var kept = rows.Average(row => row.Where(item => preferred.Contains(item.Id)).Sum(item => item.Points) / total);
        return $"{rows.Select(row => string.Join(',', row.OrderBy(item => item.Id, StringComparer.Ordinal))).Distinct().Count()} | {Percent(moved)} | {Percent(kept)}";
    }

    [Theory]
    [InlineData(0, "1 | 0.0 | 55.1", "1 | 0.0 | 51.9", "1 | 0.0 | 40.0")]
    [InlineData(25, "100 | 5.8 | 55.0", "99 | 14.6 | 45.4", "64 | 40.2 | 52.0")]
    [InlineData(50, "100 | 11.7 | 54.9", "100 | 21.6 | 47.4", "64 | 41.0 | 53.8")]
    [InlineData(75, "100 | 17.9 | 54.5", "100 | 25.1 | 48.7", "69 | 42.6 | 52.8")]
    [InlineData(100, "100 | 24.7 | 53.9", "100 | 25.9 | 49.0", "75 | 46.4 | 48.8")]
    public void ObservedDiversityAndCoherenceAreTheDocumentedOnes(int percent, string attributes, string skills, string masteries)
    {
        var still = Built("1", 1, 0).Candidates[0];
        // Cinco lotes de 20, o maior tamanho de uma prévia.
        var people = Enumerable.Range(1, 5).SelectMany(seed => Built(seed.ToString(CultureInfo.InvariantCulture), 20, percent / 100m).Candidates).ToArray();
        var seen = (Row(people, still, row => [.. row.Attributes.Select(item => (item.Kind.ToString(), item.Invested))], [.. Primary.Select(kind => kind.ToString())]),
                Row(people, still, row => [.. row.Skills.Select(item => (item.Id, item.Points))], SkillChoices),
                Row(people, still, row => [.. row.Masteries!.Select(item => (item.Id, item.Rank))], MasteryChoices));
        Assert.True((attributes, skills, masteries) == seen, seen.ToString());
    }

    // Ganho médio de cada medida, em porcentagem do valor que a receita dava sem escolha.
    [Theory]
    [InlineData(0, "0.0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.0 | 0.0")]
    [InlineData(25, "51.5 | 93.1 | -0.4 | -0.4 | 7.7 | 12.5 | 0.0")]
    [InlineData(50, "60.8 | 142.7 | -0.4 | -0.4 | 9.8 | 14.9 | 0.0")]
    [InlineData(75, "77.1 | 166.7 | -0.4 | -0.4 | 11.8 | 16.8 | 0.0")]
    [InlineData(100, "106.1 | 214.5 | 0.1 | 5.3 | 13.9 | 17.3 | -0.1")]
    public void ObservedGainOfEachQualityIsTheDocumentedOne(int quality, string gains)
    {
        var rows = Built("1", 10, .25m, new(quality, 50)).Candidates.Select(row => row.Optimization!.Effects).ToArray();
        var seen = string.Join(" | ", rows[0].Select(effect => effect.Measure).Where(measure => measure != OptimizationMeasure.Coherence)
            .Select(measure => Percent(rows.Select(row => row.Single(item => item.Measure == measure)).Average(item => item.After / item.Before - 1))));
        Assert.True(gains == seen, seen);
    }
}
