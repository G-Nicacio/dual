using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

// D09-188 e D09-193: estimativa contada em gerações reais, para o que não tem fórmula.
public sealed class GenerationQuickSampleTests
{
    private static readonly Guid Master = Guid.NewGuid();
    private static readonly Guid Player = Guid.NewGuid();
    private static readonly CampaignState State = CandidateTalentEligibilityTests.Campaign() with
    {
        Members = [new(Master, CampaignRole.GameMaster), new(Player, CampaignRole.Player)]
    };
    private static GenerationQuickRequest Request => new(State.Revision, "42", 3, 3, 1, 10000, 0.5m);
    private static GenerationQuickSampleResult Sample(GenerationQuickRequest request)
    {
        var result = GenerationQuickSample.Build(State, Master, request);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    [Fact]
    public void TheSampleCountsRealPreviewsAgreesWithTheExactOddsAndIgnoresTheSeedOfTheBatch()
    {
        var request = Request with { SkillPriorities = ["stealth"] };
        var sample = Sample(request);
        Assert.Equal((GenerationQuickSample.Size, GenerationQuickSample.Size), (sample.Asked, sample.Accepted));
        Assert.All(sample.Attributes, row => Assert.Equal(sample.Accepted, row.Values.Sum(value => value.Count)));
        Assert.All(sample.Skills.Concat(sample.Masteries), row => Assert.Equal(sample.Accepted, row.Values.Sum(value => value.Count)));
        // Os orçamentos fecham na média, porque fecham em cada ficha.
        var budget = GenerationQuickPreview.Build(State, Master, request).Value!.Budget;
        Assert.Equal(budget.Skills * sample.Accepted, sample.Skills.Sum(row => row.Values.Sum(value => value.Value * value.Count)));
        Assert.Equal(budget.Masteries * sample.Accepted, sample.Masteries.Sum(row => row.Values.Sum(value => value.Value * value.Count)));
        // Onde existe conta exata, a amostra concorda com ela dentro de cinco desvios.
        var exact = GenerationQuickOdds.Build(State, Master, request).Value!.Skills;
        Assert.Equal(GenerationQuickOddsStatus.Feasible, exact.Status);
        foreach (var skill in exact.Skills)
        {
            var seen = (double)sample.Skills.Single(row => row.Id == skill.Id).Values.Where(value => value.Value > 0).Sum(value => value.Count) / sample.Accepted;
            Assert.InRange(seen, skill.AtLeastOne - 5 * Math.Sqrt(skill.AtLeastOne * (1 - skill.AtLeastOne) / sample.Accepted) - 1e-9, skill.AtLeastOne + 5 * Math.Sqrt(skill.AtLeastOne * (1 - skill.AtLeastOne) / sample.Accepted) + 1e-9);
        }
        Assert.Equal(JsonSerializer.Serialize(sample), JsonSerializer.Serialize(Sample(request with { Seed = "7", Quantity = 1 })));
    }

    [Fact]
    public void WithoutVariabilityTheAttributesAreCertainAndWithItTheySpread()
    {
        Assert.All(Sample(Request with { Variability = 0 }).Attributes, row => Assert.Single(row.Values));
        Assert.All(Sample(Request).Attributes, row => Assert.True(row.Values.Length > 3));
        // A prioridade de maestria muda a divisão, e a contagem mostra quanto.
        var preferred = Sample(Request with { MasteryPriorities = ["short-blades"] }).Masteries.Single(row => row.Id == "short-blades");
        var plain = Sample(Request).Masteries.Single(row => row.Id == "short-blades");
        Assert.True(preferred.Values.Sum(value => value.Value * value.Count) > plain.Values.Sum(value => value.Value * value.Count));
    }

    [Fact]
    public void WhatTheLimitsRefuseIsCountedAndARecipeDefectOrAPlanIsRefusedByName()
    {
        // Só um dos Potenciais paga o mínimo: a amostra diz quantas gerações foram recusadas e conta só as aceitas.
        var floor = (int)GenerationQuickPreview.Build(State, Master, Request with { Variability = 0 }).Value!.Candidates[0].Attributes.Sum(row => row.Base) - 4;
        var some = Sample(Request with { Genetics = new([new(1, 1), new(2, 1)]), Limits = new([new(AttributeKind.Strength, floor)]) });
        Assert.InRange(some.Accepted, 1, some.Asked - 1);
        Assert.All(some.Attributes, row => Assert.Equal(some.Accepted, row.Values.Sum(value => value.Count)));
        Assert.Equal(0, Sample(Request with { Limits = new([new(AttributeKind.Strength, 900)]) }).Accepted);

        Assert.Equal("not_found", GenerationQuickSample.Build(State, Player, Request).Error);
        Assert.Equal("stale_revision", GenerationQuickSample.Build(State, Master, Request with { ExpectedRevision = State.Revision + 1 }).Error);
        Assert.Equal(GenerationQuickPreview.Build(State, Master, Request with { Variability = 2 }).Error, GenerationQuickSample.Build(State, Master, Request with { Variability = 2 }).Error);
        Assert.Equal("generation_sample_plan_unsupported", GenerationQuickSample.Build(State, Master, Request with { InitialNaturals = [new(Guid.NewGuid(), 0, AttributeKind.Will, 10000, 0, "Fixture")] }).Error);
    }

    [Fact]
    public void TheSmartChoiceIsMeasuredAfterItRunsInASmallerSample()
    {
        var sample = Sample(Request with { Optimization = new(100, 0) });
        Assert.Equal((GenerationQuickSample.SearchedSize, GenerationQuickSample.SearchedSize), (sample.Asked, sample.Accepted));
        Assert.NotEqual(JsonSerializer.Serialize(sample.Attributes[0]), JsonSerializer.Serialize(Sample(Request).Attributes[0]));
    }
}
