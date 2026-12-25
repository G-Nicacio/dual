using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;

namespace Dualidade.Tests;

public sealed class GenerationQuickOddsTests
{
    private static readonly Guid Master = Guid.NewGuid();
    private static readonly Guid Player = Guid.NewGuid();
    private static CampaignState State() => CandidateTalentEligibilityTests.Campaign() with
    {
        Members = [new(Master, CampaignRole.GameMaster), new(Player, CampaignRole.Player)]
    };
    private static GenerationQuickRequest Request(CampaignState state) => new(state.Revision, "42", 1, 4, 1, 10000, 0.25m,
        Genetics: new([new(2, 1), new(0.5m, 7), new(1, 2)], new(500, 1500)));

    private static decimal[] Bases(CampaignState state, decimal potential) => GenerationQuickPreview.Build(state, Master,
        Request(state) with { Genetics = null, Potential = potential }).Value!.Candidates[0].Attributes.Select(a => a.Base).ToArray();

    [Fact]
    public void ExclusionMatchesExactlyWhatTheRealDrawRefuses()
    {
        var state = State();
        // Um piso que só o Potencial maior paga e, ao contrário, tetos que só o menor respeita.
        var floor = (int)Bases(state, 1).Sum() - 4;
        var ceiling = (int)Math.Ceiling(Bases(state, 0.5m).Sum() / 6) + 1;
        var kinds = Enum.GetValues<AttributeKind>();
        (GenerationQuickLimits Limits, decimal[] Feasible)[] cases =
        [
            (new([new(AttributeKind.Strength, floor)]), [2]),
            (new(kinds.Select(kind => new GenerationQuickAttributeLimit(kind, Maximum: ceiling)).ToArray()), [0.5m])
        ];
        foreach (var (limits, feasible) in cases)
        {
            var request = Request(state) with { Limits = limits };
            var built = GenerationQuickOdds.Build(state, Master, request);
            Assert.True(built.IsSuccess, built.Error);
            Assert.Equal([0.5m, 1, 2], built.Value!.Potentials.Select(row => row.Potential));
            Assert.Equal([7, 2, 1], built.Value.Potentials.Select(row => row.Weight));
            Assert.All(built.Value.Potentials, row =>
            {
                Assert.Equal(feasible.Contains(row.Potential) ? GenerationQuickOddsStatus.Feasible : GenerationQuickOddsStatus.Excluded, row.Status);
                Assert.Equal(row.Status == GenerationQuickOddsStatus.Feasible ? null : "generation_quick_limits_infeasible", row.Cause);
            });

            // O sorteio continua o mesmo: a mesma seed tira o mesmo Potencial, e a prévia só passa se ele couber.
            var drawn = new HashSet<decimal>();
            for (var seed = 1; seed <= 60; seed++)
            {
                var free = GenerationQuickPreview.Build(state, Master, request with { Seed = $"{seed}", Limits = null }).Value!.Candidates[0].Genetics!.Potential;
                var limited = GenerationQuickPreview.Build(state, Master, request with { Seed = $"{seed}" });
                drawn.Add(free);
                Assert.Equal(feasible.Contains(free), limited.IsSuccess);
                if (limited.IsSuccess) Assert.Equal(free, limited.Value!.Candidates[0].Genetics!.Potential);
                else Assert.Equal("generation_quick_limits_infeasible", limited.Error);
            }
            Assert.Equal(3, drawn.Count);
            // A resposta não depende da seed nem da quantidade.
            Assert.Equal(JsonSerializer.Serialize(built.Value), JsonSerializer.Serialize(GenerationQuickOdds.Build(state, Master,
                request with { Seed = "7", Quantity = 20, SeedOverrides = [new(0, "9", AttributesSeed: "9")] }).Value));
        }
    }

    [Fact]
    public void OnlyTheMasterAsksAndOnlyWhenSomethingIsDrawn()
    {
        var state = State(); var request = Request(state);
        Assert.Equal("not_found", GenerationQuickOdds.Build(state, Player, request).Error);
        Assert.Equal("not_found", GenerationQuickOdds.Build(state, Guid.NewGuid(), request with { Genetics = null }).Error);
        Assert.Equal("stale_revision", GenerationQuickOdds.Build(state, Master, request with { ExpectedRevision = state.Revision + 1 }).Error);
        // Genética fixa ainda deixa o sorteio de perícias.
        var genetic = GenerationQuickOdds.Build(state, Master, request with { Genetics = null }).Value!;
        Assert.Empty(genetic.Potentials); Assert.Null(genetic.Stock); Assert.Equal(16, genetic.Skills.Skills.Length);
        Assert.Equal("invalid_generation_quick_genetics", GenerationQuickOdds.Build(state, Master, request with { Genetics = new() }).Error);
        Assert.Equal("invalid_generation_quick_genetics", GenerationQuickOdds.Build(state, Master, request with { Genetics = new([new(1, 1), new(1, 2)]) }).Error);
        Assert.Equal("invalid_generation_quick_request", GenerationQuickOdds.Build(state, Master, request with { Quantity = 21 }).Error);
        // Receita inválida é erro da receita, não Potencial excluído.
        Assert.Equal("invalid_generation_quick_limits", GenerationQuickOdds.Build(state, Master, request with { Limits = new([new(AttributeKind.Strength)]) }).Error);
        Assert.All(GenerationQuickOdds.Build(state, Master, request).Value!.Potentials, row => Assert.Equal(GenerationQuickOddsStatus.Feasible, row.Status));
    }

    [Fact]
    public void StockIsTheAskedRangeAndOnlyFeasibleWhenTheEngineBuildsBothEnds()
    {
        var state = State(); var request = Request(state);
        var both = GenerationQuickOdds.Build(state, Master, request).Value!;
        Assert.Equal(new GenerationQuickStockOdds(500, 1500, GenerationQuickOddsStatus.Feasible), both.Stock);
        // Só o estoque sorteado: nenhum Potencial entra na conta. Só o Potencial: a resposta não ganha campo novo.
        var alone = GenerationQuickOdds.Build(state, Master, request with { Genetics = new(StockRange: new(0, 1_000_000_000)) }).Value!;
        Assert.Empty(alone.Potentials);
        Assert.Equal(new GenerationQuickStockOdds(0, 1_000_000_000, GenerationQuickOddsStatus.Feasible), alone.Stock);
        var potentials = GenerationQuickOdds.Build(state, Master, request with { Genetics = new(request.Genetics!.PotentialChoices) }).Value!;
        Assert.DoesNotContain("stock", JsonSerializer.Serialize(potentials, JsonSerializerOptions.Web), StringComparison.OrdinalIgnoreCase);
        // Um Potencial excluído não muda o estoque dos outros; todos excluídos deixam a efetiva sem conta.
        var floor = (int)Bases(state, 1).Sum() - 4;
        var some = GenerationQuickOdds.Build(state, Master, request with { Limits = new([new(AttributeKind.Strength, floor)]) }).Value!;
        Assert.Contains(some.Potentials, row => row.Status == GenerationQuickOddsStatus.Excluded);
        Assert.Equal(GenerationQuickOddsStatus.Feasible, some.Stock!.Status);
        Assert.Equal(GenerationQuickOddsStatus.Excluded, GenerationQuickOdds.Build(state, Master, request with { Limits = new([new(AttributeKind.Strength, int.MaxValue)]) }).Value!.Stock!.Status);
        Assert.Equal("invalid_generation_quick_genetics", GenerationQuickOdds.Build(state, Master, request with { Genetics = new(StockRange: new(2, 1)) }).Error);
    }

    [Fact]
    public void StockDrawNeverChangesAttributesSkillsOrWhoFits()
    {
        var state = State();
        var request = Request(state) with { Quantity = 20, Limits = new([new(AttributeKind.Strength, (int)Bases(state, 0.5m)[0])]) };
        string Shape(GenerationQuickResult result) => JsonSerializer.Serialize(result.Candidates.Select(row => new { row.Slot, row.Genetics!.Potential, row.Attributes, row.Skills }));
        GenerationQuickResult Draw(GenerationQuickStockRange? range) => GenerationQuickPreview.Build(state, Master,
            request with { Genetics = request.Genetics! with { StockRange = range } }).Value!;
        var fixedStock = Draw(null); var low = Draw(new(0, 0)); var wide = Draw(new(0, 1_000_000_000));
        Assert.Equal(Shape(fixedStock), Shape(low)); Assert.Equal(Shape(fixedStock), Shape(wide));
        Assert.All(wide.Candidates, row => Assert.InRange(row.Genetics!.EnergyStock, 0, 1_000_000_000));
        Assert.True(wide.Candidates.Select(row => row.Genetics!.EnergyStock).Distinct().Count() > 1);
    }

    // A tela promete a mesma chance para cada inteiro da faixa. Seeds fixas: o resultado é sempre o mesmo.
    [Fact]
    public void EveryIntegerOfTheStockRangeIsDrawnEvenly()
    {
        var state = State();
        var request = Request(state) with { Quantity = 20, Genetics = new(StockRange: new(7, 10)) };
        var seen = Enumerable.Range(1, 100)
            .SelectMany(seed => GenerationQuickPreview.Build(state, Master, request with { Seed = $"{seed}" }).Value!.Candidates)
            .CountBy(row => row.Genetics!.EnergyStock).ToDictionary();
        Assert.Equal([7L, 8L, 9L, 10L], seen.Keys.Order());
        // 2.000 sorteios, 500 esperados por valor; 80 são mais de quatro desvios padrão.
        Assert.All(seen.Values, count => Assert.InRange(count, 420, 580));
    }

    [Fact]
    public void PlansPerCandidateAreUnknownInsteadOfExcluded()
    {
        var state = State();
        var request = Request(state) with
        {
            Quantity = 2,
            InitialAvatars = [new(new(0, "Momento", "Fonte")), new(new(1, "Momento", "Fonte"))]
        };
        Assert.All(GenerationQuickOdds.Build(state, Master, request).Value!.Potentials, row => Assert.Equal(GenerationQuickOddsStatus.Feasible, row.Status));
        var limited = GenerationQuickOdds.Build(state, Master, request with { Limits = new([new(AttributeKind.Strength, int.MaxValue)]) });
        Assert.True(limited.IsSuccess, limited.Error);
        Assert.All(limited.Value!.Potentials, row => Assert.Equal(GenerationQuickOddsStatus.Unknown, row.Status));
        Assert.Equal(GenerationQuickOddsStatus.Unknown, limited.Value!.Stock!.Status);
        // Mesmo quando tudo cabe, a conta de perícias não foi demonstrada para planos.
        Assert.Equal(GenerationQuickOddsStatus.Unknown, GenerationQuickOdds.Build(state, Master, request).Value!.Skills.Status);
        Assert.Empty(limited.Value.Skills.Skills);
    }
}
