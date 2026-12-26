using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

// D09-058 e 065: competência fora do foco, só quando pedida, dentro do mesmo orçamento.
public sealed class SecondaryTrainingTests
{
    private static readonly Guid Master = Guid.NewGuid();
    private static readonly CampaignState State = CandidateTalentEligibilityTests.Campaign() with { Members = [new(Master, CampaignRole.GameMaster)] };
    private static GenerationQuickRequest Request(GenerationQuickLimits? limits, int quantity = 20) => new(State.Revision, "42", quantity, 4, 1, 10000, .25m,
        SkillPriorities: ["athletics"], MasteryPriorities: ["long-blades"], VariabilityOverrides: new(), Limits: limits);
    private static GenerationQuickResult Built(GenerationQuickRequest request)
    {
        var built = GenerationQuickPreview.Build(State, Master, request);
        Assert.True(built.IsSuccess, built.Error);
        return built.Value!;
    }
    private static int Points(GenerationQuickRow row, string id) => row.Skills.Single(item => item.Id == id).Points;
    private static int Rank(GenerationQuickRow row, string id) => row.Masteries!.Single(item => item.Id == id).Rank;

    [Fact]
    public void TheDrawnCompetenceIsOutsideTheFocusAndSpendsTheSameBudget()
    {
        var plain = Built(Request(null));
        var result = Built(Request(new(Secondary: new(100, 4, 2))));
        Assert.Equal(new SecondaryTrainingRecipe(100, 4, 2), result.Limits!.Secondary);
        foreach (var row in result.Candidates)
        {
            var before = plain.Candidates[row.Slot];
            var (skill, mastery) = (row.Secondary!.SkillId!, row.Secondary.MasteryId!);
            Assert.NotEqual("athletics", skill);
            Assert.NotEqual("long-blades", mastery);
            Assert.True(Points(row, skill) >= 4 && Rank(row, mastery) >= 2);
            Assert.Equal(before.Skills.Sum(item => item.Points), row.Skills.Sum(item => item.Points));
            Assert.Equal(before.Masteries!.Sum(item => item.Rank), row.Masteries!.Sum(item => item.Rank));
            Assert.Equal(JsonSerializer.Serialize(before.Attributes), JsonSerializer.Serialize(row.Attributes));
        }
        Assert.True(result.Candidates.Select(row => row.Secondary!.SkillId).Distinct().Count() > 5);
        Assert.True(result.Candidates.Select(row => row.Secondary!.MasteryId).Distinct().Count() > 3);
        // Sem o pedido nada muda, nem no texto guardado; e quem não foi sorteado sai igual ao de antes.
        Assert.DoesNotContain("econdary\":{", JsonSerializer.Serialize(plain));
        var some = Built(Request(new(Secondary: new(30, 4))));
        Assert.InRange(some.Candidates.Count(row => row.Secondary is not null), 1, 14);
        Assert.All(some.Candidates, row => Assert.Null(row.Secondary?.MasteryId));
        Assert.All(some.Candidates.Where(row => row.Secondary is null), row => Assert.Equal(JsonSerializer.Serialize(plain.Candidates[row.Slot]), JsonSerializer.Serialize(row)));
        Assert.Equal(JsonSerializer.Serialize(some), JsonSerializer.Serialize(Built(Request(new(Secondary: new(30, 4))))));
    }

    [Fact]
    public void LimitsPinsAndTheSmartChoiceKeepTheirWord()
    {
        // Só sobra Medicina: o resto está excluído ou é prioridade.
        GenerationQuickSkillLimit[] only = [.. SheetCatalog.Skills.Where(id => id is not ("athletics" or "medicine" or "stealth" or "perception")).Select(id => new GenerationQuickSkillLimit(id, Excluded: true)),
            new("stealth", Maximum: 2), new("perception", Minimum: 3)];
        var narrow = Built(Request(new(Skills: only, Secondary: new(100, 3)), 5));
        Assert.All(narrow.Candidates, row => Assert.Equal(("medicine", true), (row.Secondary!.SkillId, Points(row, "medicine") >= 3)));
        // Não cabe: o candidato segue comum, e a resposta diz que saiu sem lugar.
        var full = Built(Request(new(Skills: [.. only.Select(limit => limit.Id == "perception" ? new(limit.Id, Minimum: 10) : limit)], Secondary: new(100, 10)), 2) with { Level = 1 });
        Assert.All(full.Candidates, row => Assert.Equal(new SecondaryTrainingOutcome(null, null), row.Secondary));

        var asked = Request(new(Secondary: new(100, 4, 2)), 3) with { Optimization = new(100, 0) };
        Assert.All(Built(asked).Candidates, row => Assert.True(Points(row, row.Secondary!.SkillId!) >= 4 && Rank(row, row.Secondary.MasteryId!) >= 2));

        // Trava abaixo do pedido vale mais, e a escolha não pula para outra perícia.
        var first = Built(asked with { Optimization = null }).Candidates[0];
        var id = first.Secondary!.SkillId!;
        var pinned = Built(asked with { Optimization = null, SeedOverrides = [new(0, "7", SkillPins: [new(id, 1)])] }).Candidates[0];
        Assert.Equal((null, first.Secondary.MasteryId, 1), (pinned.Secondary!.SkillId, pinned.Secondary.MasteryId, Points(pinned, id)));
        // Travas em outras perícias gastam 25 dos 27 pontos: 4 não cabem mais, e o candidato segue com as travas.
        GenerationQuickSkillPin[] held = [.. new[] { "athletics", "stealth", "perception", "medicine" }.Where(item => item != id).Take(3).Select((item, at) => new GenerationQuickSkillPin(item, at == 2 ? 5 : 10))];
        var crowded = Built(asked with { Optimization = null, SeedOverrides = [new(0, "7", SkillPins: held)] }).Candidates[0];
        Assert.Null(crowded.Secondary!.SkillId);
        Assert.All(held, pin => Assert.Equal(pin.Points, Points(crowded, pin.Id)));
        // Mínimos e travas juntos (27 pontos): 10 + 10 de mínimo e 7 travados já fecham o orçamento, e 1 ponto a mais não cabe.
        string[] free = [.. SheetCatalog.Skills.Where(item => item != "athletics").Take(3)];
        GenerationQuickRequest Tight(int third, int asked, GenerationQuickSkillLimit? extra = null) => Request(new(Skills: [new(free[0], Minimum: 10), new(free[1], Minimum: 10), .. extra is null ? [] : new[] { extra }],
            Secondary: new(100, asked)), 1) with
        { SeedOverrides = [new(0, "7", SkillPins: [new(free[2], third)])] };
        foreach (var smart in new GenerationQuickOptimization?[] { null, new(100, 0) })
        {
            var held27 = Built(Tight(7, 1) with { Optimization = smart }).Candidates[0];
            Assert.Equal(new SecondaryTrainingOutcome(null, null), held27.Secondary);
            Assert.Equal((10, 10, 7), (Points(held27, free[0]), Points(held27, free[1]), Points(held27, free[2])));
            // Com um ponto livre, entra. A perícia travada que também tem mínimo conta uma vez só.
            var fits = Built(Tight(6, 1, new(free[2], Minimum: 5)) with { Optimization = smart }).Candidates[0];
            Assert.Equal((1, 27), (Points(fits, fits.Secondary!.SkillId!), fits.Skills.Sum(item => item.Points)));
        }
        // Nova semente da etapa não troca a competência.
        Assert.Equal(first.Secondary, Built(asked with { Optimization = null, SeedOverrides = [new(0, "7", "8")] }).Candidates[0].Secondary);
    }

    [Fact]
    public void IncompleteOrOutOfRangeRequestsAreRefused()
    {
        foreach (var bad in new SecondaryTrainingRecipe[] { new(0, 3), new(101, 3), new(10), new(10, 0), new(10, 11), new(10, null, 0), new(10, null, 6) })
            Assert.Equal("invalid_generation_quick_limits", GenerationQuickPreview.Build(State, Master, Request(new(Secondary: bad))).Error);
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<SecondaryTrainingRecipe>("""{"SkillPoints":3}"""));
        var odds = GenerationQuickOdds.Build(State, Master, Request(new(Secondary: new(5, 3))));
        Assert.Equal(GenerationQuickOddsStatus.Unknown, odds.Value!.Skills.Status);
    }
}
