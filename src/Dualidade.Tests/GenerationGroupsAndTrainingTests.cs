using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using Npgsql;

namespace Dualidade.Tests;

// D09-049: grupo de perícias só orienta o sorteio. D09-068: treino anterior só quando a receita pede, sem gastar ponto e com a parte dele à vista.
public sealed class GenerationGroupsAndTrainingTests
{
    private static readonly Guid Master = Guid.NewGuid();
    private static CampaignState State() => CandidateTalentEligibilityTests.Campaign() with { Members = [new(Master, CampaignRole.GameMaster)] };
    private static GenerationQuickRequest Request(CampaignState state, GenerationQuickLimits? limits, int quantity = 20) =>
        new(state.Revision, "42", quantity, 2, 1, 10000, .5m, VariabilityOverrides: new(), Limits: limits);
    private static GenerationQuickResult Built(CampaignState state, GenerationQuickRequest request)
    {
        var built = GenerationQuickPreview.Build(state, Master, request);
        Assert.True(built.IsSuccess, built.Error);
        return built.Value!;
    }
    private static readonly string[] Social = ["persuasion", "deception", "performance"];

    [Fact]
    public void ASkillGroupIsTheSameAsWeighingEachSkillAndLeavesNoMarkOnTheSheet()
    {
        var state = State();
        var grouped = Built(state, Request(state, new(SkillGroups: [new("Lábia", Social, 6)])));
        var weighed = Built(state, Request(state, new(Skills: [.. Social.Select(id => new GenerationQuickSkillLimit(id, Weight: 6))])));
        Assert.Equal(weighed.Candidates.Select(row => JsonSerializer.Serialize(row)), grouped.Candidates.Select(row => JsonSerializer.Serialize(row)));
        // Prioridade e dois grupos se multiplicam, e a explicação mostra cada parte.
        var request = Request(state, new(SkillGroups: [new("Lábia", Social, 6), new("Palco", ["performance"], 2)]), 1) with { SkillPriorities = ["performance"] };
        Assert.Equal(48, GenerationQuickOdds.Build(state, Master, request).Value!.Skills.Skills.Single(item => item.Id == "performance").Weight);
        var facts = GenerationQuickExplanation.Build(state, Master, request).Value!.Candidates[0].Facts.Single(fact => fact.Property == "skill:performance").Parameters;
        Assert.Equal<GenerationQuickFactDetail>([new(GenerationQuickFactParameter.Priority, 4), new(GenerationQuickFactParameter.Group, 6), new(GenerationQuickFactParameter.Group, 2)], facts);
        // Máximo vale mais que o grupo.
        Assert.All(Built(state, Request(state, new(Skills: [new("deception", Maximum: 1)], SkillGroups: [new("Lábia", Social, 100)]))).Candidates,
            row => Assert.InRange(row.Skills.Single(item => item.Id == "deception").Points, 0, 1));
        foreach (var bad in new GenerationQuickLimits[] { new(SkillGroups: [new("", Social, 6)]), new(SkillGroups: [new("Lábia", [], 6)]), new(SkillGroups: [new("Lábia", Social, 1)]), new(SkillGroups: [new("Lábia", ["magia"], 6)]),
            new(SkillGroups: [new("Lábia", ["deception", "deception"], 6)]), new(SkillGroups: [new("Lábia", Social, 6), new("Lábia", ["insight"], 2)]), new(Skills: [new("deception", Excluded: true)], SkillGroups: [new("Lábia", Social, 6)]) })
            Assert.Equal("invalid_generation_quick_limits", GenerationQuickPreview.Build(state, Master, Request(state, bad)).Error);
    }

    // D09-061: a única maestria sobrenatural cadastrada sai do mesmo orçamento, e só para quem a leitura racial deixa ter Vox.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VoxIsPaidFromTheSameBudgetAndOnlyWhenAskedAndEligible(bool smart)
    {
        var state = State();
        var plain = Request(state, null, 6) with { Optimization = smart ? new(100, 50) : null };
        Assert.All(Built(state, plain).Candidates, row => Assert.DoesNotContain(row.Masteries!, item => item.Id == "vox"));
        Assert.DoesNotContain("VoxRank", JsonSerializer.Serialize(Built(state, plain with { Limits = new(Masteries: [new("bows", 2)]) })));
        var budget = SheetRules.Budget(2).Masteries;
        foreach (var rank in new[] { 1, budget })
            Assert.All(Built(state, plain with { Limits = new(VoxRank: rank) }).Candidates, row =>
            {
                Assert.Equal((rank, rank), (row.Masteries!.Single(item => item.Id == "vox").Rank, row.Masteries!.Single(item => item.Id == "vox").PurchasedPoints));
                Assert.Equal(budget, row.Masteries!.Sum(item => item.PurchasedPoints));
            });
        string? Error(GenerationQuickRequest request) => GenerationQuickPreview.Build(state, Master, request).Error;
        Assert.Equal("generation_vox_mastery_budget", Error(plain with { Limits = new(VoxRank: budget + 1) }));
        foreach (var bad in new[] { 0, 6 })
            Assert.Equal("invalid_generation_quick_limits", Error(plain with { Limits = new(VoxRank: bad) }));
        // Demônio puro não tem Vox, e o Desconhecimento continua arbitrado: sem prova de acesso, o gerador não compra.
        foreach (var (preset, error) in new (string, string?)[]
        {
            ("pure-demon", "generation_vox_mastery_ineligible"), ("hybrid-demonic-unawareness", "generation_vox_mastery_ineligible"), ("pure-goddess", null), ("hybrid-divine-conflict", null)
        })
            Assert.Equal(error, Error(plain with { Quantity = 2, OriginPreset = preset, Optimization = null, Limits = new(VoxRank: 1) }));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PriorTrainingComesFromTheRecipeAndNeverFromTheBudget(bool smart)
    {
        var state = State();
        var plain = Request(state, null) with { Optimization = smart ? new(100, 50) : null };
        Assert.All(Built(state, plain).Candidates, row => Assert.All(row.Masteries!, item => Assert.Equal(item.PurchasedPoints, item.Rank)));
        var request = plain with { Limits = new(Training: [new("bows", [new(3, 1), new(0, 1)]), new("shields", [new(2, 1)])]) };
        var rows = Built(state, request).Candidates;
        static int Trained(GenerationQuickRow row, string id) => row.Masteries!.SingleOrDefault(item => item.Id == id) is { } known ? known.Rank - known.PurchasedPoints : 0;
        Assert.All(rows, row =>
        {
            Assert.Equal(SheetRules.Budget(2).Masteries, row.Masteries!.Sum(item => item.PurchasedPoints));
            Assert.Equal(2, Trained(row, "shields"));
            Assert.Contains(Trained(row, "bows"), new[] { 0, 3 });
            Assert.All(row.Masteries!, item => Assert.True(item.Rank <= 5 && (item.Id is "bows" or "shields" || item.Rank == item.PurchasedPoints)));
        });
        Assert.Equal(2, rows.Select(row => Trained(row, "bows")).Distinct().Count());
        // Regenerar a etapa troca as compras, não o treino que já saiu.
        var again = Built(state, request with { SeedOverrides = [.. Enumerable.Range(0, 20).Select(slot => new GenerationQuickStageSeed(slot, MasteriesSeed: "7"))] }).Candidates;
        Assert.Equal(rows.Select(row => (Trained(row, "bows"), Trained(row, "shields"))), again.Select(row => (Trained(row, "bows"), Trained(row, "shields"))));
        var fact = GenerationQuickExplanation.Build(state, Master, request).Value!.Candidates[0].Facts.Single(item => item.Property == "mastery:shields");
        Assert.Contains(new GenerationQuickFactDetail(GenerationQuickFactParameter.Training, 2), fact.Parameters);
        // Trava abaixo do treino é contradição do pedido, não motivo para apagar um dos dois.
        Assert.Equal("generation_training_exceeds_pin", GenerationQuickPreview.Build(state, Master, request with { SeedOverrides = [new(0, MasteriesSeed: "7", MasteryPins: [new("shields", 1)])] }).Error);
        foreach (var bad in new GenerationQuickTraining[][] { [new("bows", [])], [new("bows", [new(0, 1)])], [new("bows", [new(6, 1)])], [new("bows", [new(1, 0)])], [new("bows", [new(1, 1), new(1, 2)])], [new("vox", [new(1, 1)])],
            [new("bows", [new(1, 1)]), new("bows", [new(2, 1)])] })
            Assert.Equal("invalid_generation_quick_limits", GenerationQuickPreview.Build(state, Master, plain with { Limits = new(Training: bad) }).Error);
        Assert.Equal("generation_stage_masteries_unavailable", GenerationQuickPreview.Build(state with { MasteryRankCosts = [0, 1, 2, 3, 4, 5] }, Master, request with { Optimization = null }).Error);
    }

    [Fact]
    public async Task PriorTrainingReachesTheConfirmedSheetApartFromPurchases()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await GenerationDraftPersistenceTests.User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Training", default);
        Assert.True((await new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System).Execute(campaign, gm, new(Guid.NewGuid(),
            (await GenerationDraftPersistenceTests.State(store, campaign)).Revision, CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"))).IsSuccess);
        var state = await GenerationDraftPersistenceTests.State(store, campaign);
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "A")];
        var id = Guid.NewGuid();
        var saved = await new GenerationQuickDrafts(new GenerationDraftService(store)).Save(campaign, gm, new(id, 0, GenerationQuickPreview.Version, 1, new(state.Revision, "42", 1, 2, 1, 10000, .25m,
            VariabilityOverrides: new(), Optimization: new(100, 50), Limits: new(SkillGroups: [new("Lábia", Social, 6)], Training: [new("shields", [new(2, 1)])])), review, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var service = new GenerationStarterConfirmation(store, TimeProvider.System);
        var request = new GenerationStarterRequest(1, state.Revision, review);
        var prepared = await service.Prepare(campaign, gm, id, request);
        Assert.True(prepared.IsSuccess, prepared.Error);
        var confirmed = await service.Confirm(campaign, gm, id, new(Guid.NewGuid(), prepared.Value!.Seal, request));
        Assert.True(confirmed.IsSuccess, confirmed.Error);
        var sheet = (await GenerationDraftPersistenceTests.State(store, campaign)).Characters.Single(character => character.Name == "A").Sheet!;
        var shields = sheet.Masteries.Single(item => item.GroupId == "shields");
        Assert.Equal(2, shields.Rank - shields.PurchasedPoints);
        Assert.Equal(SheetRules.Budget(2).Masteries, SheetRules.Spent(sheet).Masteries);
    }
}
