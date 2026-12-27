using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using static Dualidade.Application.GenerationQuickOddsStatus;

namespace Dualidade.Tests;

// O que cada maestria custa quando treino, trava, Vox e competência ocasional aparecem juntos, e o que isso faz com as chances por nível.
public sealed class GenerationMasteryBudgetTests
{
    private const string VoxBudget = "generation_vox_mastery_budget";
    private static readonly Guid Master = Guid.NewGuid();
    private static readonly CampaignState State = CandidateTalentEligibilityTests.Campaign() with { Members = [new(Master, CampaignRole.GameMaster)] };
    private static GenerationQuickRequest Request(int level, GenerationQuickLimits? limits, string seed = "42", int quantity = 20) =>
        new(State.Revision, seed, quantity, level, 1, 10000, .5m, VariabilityOverrides: new(), Limits: limits);
    private static GenerationQuickRequest Drawn(GenerationQuickLimits? limits, string seed) =>
        Request(1, limits, seed, 1) with { LevelChoices = [new(1, 1), new(3, 1)] };
    private static GenerationQuickRow[] Built(GenerationQuickRequest request)
    {
        var built = GenerationQuickPreview.Build(State, Master, request);
        Assert.True(built.IsSuccess, built.Error);
        return built.Value!.Candidates;
    }
    private static GenerationQuickOddsResult Odds(GenerationQuickRequest request)
    {
        var odds = GenerationQuickOdds.Build(State, Master, request);
        Assert.True(odds.IsSuccess, odds.Error);
        return odds.Value!;
    }
    private static GenerationQuickSampleResult Sample(GenerationQuickRequest request)
    {
        var sample = GenerationQuickSample.Build(State, Master, request);
        Assert.True(sample.IsSuccess, sample.Error);
        return sample.Value!;
    }
    private static int Rank(GenerationQuickRow row, string id) => row.Masteries!.SingleOrDefault(item => item.Id == id)?.Rank ?? 0;
    private static string Text(object value) => JsonSerializer.Serialize(value);

    // N2 compra 3 pontos. Treino de arco já vale 2 e escudo está fixado em 3: não sobra compra para uma terceira família.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TrainingInOneFamilyNeverPaysForAnother(bool smart)
    {
        GenerationQuickTraining[] bows = [new("bows", [new(2, 1)])];
        SecondaryTrainingRecipe side = new(100, MasteryRank: 1);
        GenerationQuickStageSeed[] held = [.. Enumerable.Range(0, 20).Select(slot => new GenerationQuickStageSeed(slot, MasteriesSeed: "7", MasteryPins: [new("shields", 3)]))];
        var request = Request(2, new(Secondary: side, Training: bows)) with { Optimization = smart ? new(100, 0) : null };
        var chosen = Built(request).Select(row => row.Secondary!.MasteryId!).ToArray();
        Assert.Contains(chosen, id => id is not ("bows" or "shields"));

        var rows = Built(request with { SeedOverrides = held });
        var plain = Built(request with { SeedOverrides = held, Limits = new(Training: bows) });
        Assert.All(rows, row =>
        {
            // Quem saiu numa família sem lugar segue comum, igual ao lote sem competência. Treino da própria família e trava alta bastam.
            Assert.Equal(chosen[row.Slot] is "bows" or "shields" ? chosen[row.Slot] : null, row.Secondary!.MasteryId);
            Assert.Equal((3, 2), (Rank(row, "shields"), Rank(row, "bows")));
            Assert.Equal(3, row.Masteries!.Sum(item => item.PurchasedPoints));
            if (!smart)
                Assert.Equal(Text(plain[row.Slot]), Text(row with { Secondary = null }));
        });
        // Trava abaixo do treino continua contradição do pedido.
        Assert.Equal("generation_training_exceeds_pin", GenerationQuickPreview.Build(State, Master, request with { SeedOverrides = [new(0, MasteriesSeed: "7", MasteryPins: [new("bows", 1)])] }).Error);
    }

    [Fact]
    public void TrainingInTheSameFamilyAndVoxEnterTheSameBill()
    {
        GenerationQuickTraining[] bows = [new("bows", [new(2, 1)])];
        // N1 compra 2: posto 4 só fecha onde já há treino 2.
        Assert.All(Built(Request(1, new(Secondary: new(100, MasteryRank: 4), Training: bows))), row => Assert.Equal(("bows", 4), (row.Secondary!.MasteryId, Rank(row, "bows"))));
        // Posto 5 não fecha em nenhuma: todos seguem comuns, sem recusa.
        Assert.All(Built(Request(1, new(Secondary: new(100, MasteryRank: 5), Training: bows))), row => Assert.Null(row.Secondary!.MasteryId));
        // N3 compra 4, e Vox leva 3: sobra 1, e posto 2 só cabe em cima do treino.
        Assert.All(Built(Request(3, new(Secondary: new(100, MasteryRank: 2), Training: bows, VoxRank: 3))), row =>
            Assert.Equal(("bows", 3, 4), (row.Secondary!.MasteryId, Rank(row, "vox"), row.Masteries!.Sum(item => item.PurchasedPoints))));
        // Vox 4 gasta tudo; a trava de outra família não cabe, e o erro é o do Vox.
        Assert.Equal(VoxBudget, GenerationQuickPreview.Build(State, Master, Request(3, new(Training: bows, VoxRank: 4)) with
        { SeedOverrides = [new(0, MasteriesSeed: "7", MasteryPins: [new("shields", 1)])] }).Error);
    }

    // N1 compra 2 e N3 compra 4: Vox 3 cabe em um e não no outro, seja qual for a seed do lote.
    [Fact]
    public void ALevelThatCannotPayVoxIsExcludedAndTheOthersKeepTheirOdds()
    {
        var first = Enumerable.Range(1, 60).Select(seed => $"{seed}").GroupBy(seed => Built(Drawn(null, seed))[0].Level!.Value).ToDictionary(group => group.Key, group => group.First());
        var limits = new GenerationQuickLimits(VoxRank: 3);
        Assert.Equal(VoxBudget, GenerationQuickPreview.Build(State, Master, Drawn(limits, first[1])).Error);
        Assert.Equal(3, Rank(Built(Drawn(limits, first[3]))[0], "vox"));

        var odds = Odds(Drawn(limits, first[1]));
        Assert.Equal([(1, Excluded), (3, Feasible)], odds.Levels!.Select(row => (row.Level, row.Status)));
        Assert.Equal<string?[]>([VoxBudget, null], [.. odds.Levels!.Select(row => row.Cause)]);
        Assert.Equal(Text(odds), Text(Odds(Drawn(limits, first[3]))));
        // Vale também quando o Potencial é sorteado: os dois Potenciais cabem no nível que sobra.
        Assert.All(Odds(Drawn(limits, "42") with { Genetics = new([new(1, 1), new(2, 1)]) }).Potentials, row => Assert.Equal((Feasible, null), (row.Status, row.Cause)));

        var sample = Sample(Drawn(limits, first[1]));
        Assert.Equal(Text(sample), Text(Sample(Drawn(limits, first[3]))));
        Assert.InRange(sample.Accepted, 140, 260);
        Assert.All(sample.Masteries, row => Assert.Equal(sample.Accepted, row.Values.Sum(value => value.Count)));
        // Aceitas e recusadas fecham a amostra, com o motivo; e o Vox pedido aparece no posto fixado.
        Assert.Equal([new(VoxBudget, sample.Asked - sample.Accepted)], sample.Refused!);
        Assert.Equal([new(3, sample.Accepted)], sample.Masteries.Single(row => row.Id == "vox").Values);
        var free = Sample(Drawn(null, "42"));
        Assert.Null(free.Refused);
        Assert.DoesNotContain(free.Masteries, row => row.Id == "vox");

        // Com nível fixo não há outro nível para cair: é defeito da receita, com nome.
        var one = Request(1, limits, quantity: 1);
        Assert.Equal((VoxBudget, VoxBudget), (GenerationQuickOdds.Build(State, Master, one).Error, GenerationQuickSample.Build(State, Master, one).Error));
        // Nenhum nível pedido paga Vox 5: todos excluídos, amostra vazia, e a consulta responde.
        Assert.All(Odds(Drawn(new(VoxRank: 5), "42")).Levels!, row => Assert.Equal(Excluded, row.Status));
        Assert.Equal(0, Sample(Drawn(new(VoxRank: 5), "42")).Accepted);
        // Defeito que vale para todos continua recusado.
        Assert.Equal("generation_vox_mastery_ineligible", GenerationQuickOdds.Build(State, Master, Drawn(limits, "42") with { OriginPreset = "pure-demon" }).Error);
        Assert.Equal("generation_vox_mastery_ineligible", GenerationQuickSample.Build(State, Master, Drawn(limits, "42") with { OriginPreset = "pure-demon" }).Error);
        Assert.Equal("invalid_generation_quick_request", GenerationQuickSample.Build(State, Master, Drawn(limits, "x")).Error);
        Assert.Equal("invalid_generation_quick_request", GenerationQuickSample.Build(State, Master, Drawn(limits, "42") with { Quantity = 21 }).Error);
    }

    // Dez famílias no posto 5 são 50 postos. N1 compra 2 e N3 compra 4: com 47 já treinados, N1 fecha e N3 não.
    [Fact]
    public void TrainingThatFillsEveryFamilyIsNamedAndNeverPassesForCertain()
    {
        string[] families = [.. SheetCatalog.Masteries.Where(group => group.Conventional).Select(group => group.Id)];
        GenerationQuickLimits Trained(params GenerationQuickTrainingRank[] last) => new(Training: [.. families[1..].Select(id => new GenerationQuickTraining(id, [new(5, 1)])), new(families[0], last)]);
        var certain = Drawn(Trained(new GenerationQuickTrainingRank(2, 1)), "42");
        Assert.Equal("generation_training_saturated", GenerationQuickPreview.Build(State, Master, Request(3, certain.Limits, quantity: 1)).Error);
        Assert.Equal("generation_training_saturated", GenerationQuickOdds.Build(State, Master, Request(3, certain.Limits, quantity: 1)).Error);
        Assert.Equal("generation_training_saturated", GenerationQuickSample.Build(State, Master, Request(3, certain.Limits, quantity: 1)).Error);
        Assert.Equal([(1, Feasible, null), (3, Excluded, "generation_training_saturated")], Odds(certain).Levels!.Select(row => (row.Level, row.Status, row.Cause)).ToArray<(int, GenerationQuickOddsStatus, string?)>());

        // Quando só alguns treinos enchem, a chance daquele nível fica desconhecida, tenha o teste passado ou não.
        foreach (var seed in Enumerable.Range(1, 8))
        {
            var some = Request(3, Trained(new GenerationQuickTrainingRank(0, 1), new GenerationQuickTrainingRank(4, 1)), $"{seed}", 1);
            Assert.Equal(Unknown, Odds(some).Skills.Status);
            var levels = Odds(some with { LevelChoices = [new(1, 1), new(3, 1)] }).Levels!;
            Assert.All(levels, row => Assert.Equal((Unknown, "generation_training_saturated"), (row.Status, row.Cause)));
        }
        var sample = Sample(Request(3, Trained(new GenerationQuickTrainingRank(0, 1), new GenerationQuickTrainingRank(4, 1)), quantity: 1));
        Assert.InRange(sample.Accepted, 140, 260);
        Assert.Equal([new("generation_training_saturated", sample.Asked - sample.Accepted)], sample.Refused!);
    }

    [Fact]
    public void TheLimitCheckNeverBlamesALimitForWhatVoxCosts()
    {
        GenerationQuickLimitRow[] Rows(GenerationQuickLimits limits)
        {
            var check = GenerationQuickLimitCheck.Build(State, Master, Drawn(limits, "42"));
            Assert.True(check.IsSuccess, check.Error);
            return check.Value!.Potentials;
        }
        // Os limites cabem nos dois níveis; o que falta no N1 é orçamento de maestria.
        var rows = Rows(new(Skills: [new("stealth", Minimum: 2)], VoxRank: 3));
        Assert.Equal([(1, Excluded, VoxBudget, 0), (3, Feasible, null, 0)], rows.Select(row => (row.Level!.Value, row.Status, row.Cause, row.Conflicts.Length)).ToArray<(int, GenerationQuickOddsStatus, string?, int)>());
        // Atributo impossível: só o grupo dele é apontado, sem levar junto a perícia, que cabe.
        rows = Rows(new([new(AttributeKind.Strength, 900)], [new("stealth", Minimum: 2)], VoxRank: 3));
        Assert.All(rows, row => Assert.Equal((Excluded, null, GenerationQuickLimitGroup.Attributes), (row.Status, row.Cause, Assert.Single(row.Conflicts).Group)));
        // Trava de maestria de um candidato que não cabe ao lado do Vox não derruba a conferência dos limites.
        var pinned = GenerationQuickLimitCheck.Build(State, Master, Request(3, new(Skills: [new("stealth", Minimum: 2)], VoxRank: 4), quantity: 1) with
        { SeedOverrides = [new(0, "7", "7", SkillPins: [new("stealth", 3)], MasteryPins: [new("shields", 1)])] });
        Assert.Equal(Unknown, Assert.Single(pinned.Value!.Pinned!).Status);
    }
}
