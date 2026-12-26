using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;

namespace Dualidade.Tests;

// D09-029: ordem entre maestrias preferidas. É só peso: não limita, não garante e não autoriza rank.
public sealed class GenerationMasteryWeightTests
{
    private static readonly Guid Master = Guid.NewGuid();
    private static CampaignState State() => CandidateTalentEligibilityTests.Campaign() with { Members = [new(Master, CampaignRole.GameMaster)] };
    private static GenerationQuickRequest Request(CampaignState state) => new(state.Revision, "42", 3, 4, 1, 10000, .25m);
    private static int Rank(GenerationQuickRow row, string id) => row.Masteries!.SingleOrDefault(item => item.Id == id)?.Rank ?? 0;

    [Fact]
    public void WeightOrdersTheFamiliesAndSpendsTheSameBudget()
    {
        var state = State();
        var plain = GenerationQuickPreview.Build(state, Master, Request(state)).Value!;
        var request = Request(state) with { MasteryPriorities = ["shields"], Limits = new(Masteries: [new("blunt", 2)]) };
        var weighted = GenerationQuickPreview.Build(state, Master, request).Value!;
        Assert.All(weighted.Candidates, row =>
        {
            Assert.True(Rank(row, "shields") > Rank(row, "blunt") && Rank(row, "blunt") >= Rank(row, "bows"));
            Assert.Equal(plain.Candidates[0].Masteries!.Sum(item => item.PurchasedPoints), row.Masteries!.Sum(item => item.PurchasedPoints));
        });
        // Peso 4 é exatamente a prioridade, e peso 1 é não pedir nada.
        string Masteries(GenerationQuickRequest asked) => JsonSerializer.Serialize(GenerationQuickPreview.Build(state, Master, asked).Value!.Candidates.Select(row => row.Masteries));
        Assert.Equal(Masteries(Request(state) with { MasteryPriorities = ["bows"] }), Masteries(Request(state) with { Limits = new(Masteries: [new("bows", 4)]) }));
        Assert.Equal(Masteries(Request(state)), Masteries(Request(state) with { Limits = new(Masteries: [new("bows", 1)]) }));
        Assert.Equal(JsonSerializer.Serialize(plain.Candidates.Select(row => new { row.Attributes, row.Skills })), JsonSerializer.Serialize(weighted.Candidates.Select(row => new { row.Attributes, row.Skills })));
        var fact = GenerationQuickExplanation.Build(state, Master, request).Value!.Candidates[0].Facts.Single(item => item.Property == "mastery:blunt");
        Assert.Equal((GenerationQuickFactParameter.Weight, 2m), (fact.Parameters.Single().Kind, fact.Parameters.Single().Value));
    }

    [Fact]
    public void UnreadableWeightsAreRefusedAndAConflictingPolicyIsNotIgnored()
    {
        var state = State();
        foreach (var bad in new GenerationQuickMasteryLimit[][] { [new("vox", 1)], [new("unknown", 1)], [new("blunt", 0)], [new("blunt", 1_000_001)], [new("blunt", 1), new("blunt", 2)], [null!] })
            Assert.Equal("invalid_generation_quick_limits", GenerationQuickPreview.Build(state, Master, Request(state) with { Limits = new(Masteries: bad) }).Error);
        Assert.Equal("invalid_generation_quick_limits", GenerationQuickPreview.Build(state, Master,
            Request(state) with { MasteryPriorities = ["blunt"], Limits = new(Masteries: [new("blunt", 2)]) }).Error);
        Assert.Equal("generation_stage_masteries_unavailable", GenerationQuickPreview.Build(state with { MasteryRankCosts = [0, 1, 2, 3, 4, 5] }, Master,
            Request(state) with { Limits = new(Masteries: [new("blunt", 2)]) }).Error);
        // Receita sem peso de maestria mantém o formato antigo, e a ordem digitada não importa.
        Assert.DoesNotContain("Masteries", JsonSerializer.Serialize(GenerationQuickPreview.Build(state, Master, Request(state) with { Limits = new(Skills: [new("stealth", 1)]) }).Value!.Limits));
        Assert.Equal(["blunt", "shields"], GenerationQuickPreview.Build(state, Master, Request(state) with { Limits = new(Masteries: [new("shields", 3), new("blunt", 2)]) }).Value!.Limits!.Masteries!.Select(item => item.Id));
        // Conferir limites não perde o peso nem trata peso como limite.
        var check = GenerationQuickLimitCheck.Build(state, Master, Request(state) with { Limits = new([new(AttributeKind.Strength, 11)], Masteries: [new("blunt", 2)]) });
        Assert.True(check.IsSuccess, check.Error);
    }
}
