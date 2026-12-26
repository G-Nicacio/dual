using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using Npgsql;
using static Dualidade.Application.GenerationQuickOddsStatus;

namespace Dualidade.Tests;

// D09-014: os pesos daqui são só de teste; nenhum é padrão nem sugestão do gerador.
public sealed class GenerationLevelDrawTests
{
    private static readonly Guid Master = Guid.NewGuid();
    private static readonly Guid Player = Guid.NewGuid();
    private static readonly GenerationQuickLevelChoice[] Four = [new(4, 4), new(1, 1), new(3, 3), new(2, 2)];

    private static CampaignState State() => CandidateTalentEligibilityTests.Campaign() with
    {
        Members = [new(Master, CampaignRole.GameMaster), new(Player, CampaignRole.Player)]
    };
    private static GenerationQuickRequest Request(CampaignState state, params GenerationQuickLevelChoice[]? levels) =>
        new(state.Revision, "42", 20, 1, 1, 10000, 0.25m, LevelChoices: levels);
    private static GenerationQuickResult Built(CampaignState state, GenerationQuickRequest request)
    {
        var result = GenerationQuickPreview.Build(state, Master, request);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }
    private static string? Error(CampaignState state, GenerationQuickRequest request) => GenerationQuickPreview.Build(state, Master, request).Error;
    private static string Json<T>(T value) => JsonSerializer.Serialize(value);

    [Fact]
    public void EachCandidateIsExactlyTheOneOfTheFixedLevelItDrew()
    {
        var state = State();
        var genetics = new GenerationQuickGenetics([new(0.5m, 1), new(2, 1)], new(500, 1500));
        foreach (var recipe in new[] { Request(state, Four), Request(state, Four) with { Genetics = genetics, Variability = 1, Specialization = 50,
            Primary = [AttributeKind.Strength, AttributeKind.Speed], Secondary = [AttributeKind.Will, AttributeKind.Precision] } })
        {
            var drawn = Built(state, recipe);
            Assert.Equal([1, 2, 3, 4], drawn.LevelChoices!.Select(choice => choice.Level));
            Assert.Equal([1, 2, 3, 4], drawn.Candidates.Select(row => row.Level!.Value).Distinct().Order());
            Assert.Equal(Json(drawn), Json(Built(state, recipe with { LevelChoices = Four.Reverse().ToArray() })));
            var fixedLevels = Enumerable.Range(1, 4).ToDictionary(level => level, level => Built(state, recipe with { Level = level, LevelChoices = null }));
            Assert.All(drawn.Candidates, row =>
            {
                Assert.Equal(Json(fixedLevels[row.Level!.Value].Candidates[row.Slot]), Json(row with { Level = null, Budget = null }));
                Assert.Equal(SheetRules.Budget(row.Level.Value, row.Genetics?.Potential ?? 1), row.Budget);
                Assert.Equal(row.Budget!.Attributes, row.Attributes.Sum(attribute => attribute.Cost + attribute.Invested));
                Assert.Equal(row.Budget.Skills, row.Skills.Sum(skill => skill.Points));
                Assert.Equal(row.Budget.Masteries, row.Masteries!.Sum(mastery => mastery.PurchasedPoints));
            });
            // Sem o sorteio, nada novo aparece na prévia gravada.
            foreach (var row in fixedLevels.Values)
                foreach (var name in new[] { "LevelChoices", "\"Level\":null", "\"Budget\":null" })
                    Assert.DoesNotContain(name, Json(row));
            Assert.All(fixedLevels.Values.SelectMany(row => row.Candidates), row => Assert.Equal((null, null), (row.Level, row.Budget)));
        }
    }

    [Fact]
    public void LevelsFollowTheTypedWeightsAndIgnoreRegeneration()
    {
        var state = State();
        var counts = new int[5];
        for (var seed = 1; seed <= 300; seed++)
            foreach (var row in Built(state, Request(state, Four) with { Seed = $"{seed}" }).Candidates)
                counts[row.Level!.Value]++;
        // 6000 sorteios, pesos 1:2:3:4. Qui-quadrado com 3 graus de liberdade: 16,27 corresponde a 0,1%.
        Assert.Equal(6000, counts.Sum());
        Assert.True(Enumerable.Range(1, 4).Sum(level => Math.Pow(counts[level] - 600.0 * level, 2) / (600.0 * level)) < 16.27, string.Join(',', counts));

        // Nível e Potencial são independentes: com pesos iguais, os quatro pares têm a mesma frequência.
        var paired = Request(state, new(1, 1), new(4, 1)) with { Genetics = new([new(1, 1), new(2, 1)]) };
        var pairs = Enumerable.Range(1, 100).SelectMany(seed => Built(state, paired with { Seed = $"{seed}" }).Candidates)
            .CountBy(row => (row.Level!.Value, row.Genetics!.Potential)).ToDictionary();
        Assert.True(new[] { (1, 1m), (1, 2m), (4, 1m), (4, 2m) }.Sum(pair => Math.Pow(pairs.GetValueOrDefault(pair) - 500, 2) / 500) < 16.27,
            string.Join(' ', pairs));

        var plain = Built(state, Request(state, Four));
        var rerolled = Built(state, Request(state, Four) with { SeedOverrides = [.. Enumerable.Range(0, 20).Select(slot => new GenerationQuickStageSeed(slot, "7", "8", "9"))] });
        Assert.Equal(plain.Candidates.Select(row => (row.Level, row.Budget)), rerolled.Candidates.Select(row => (row.Level, row.Budget)));
        Assert.NotEqual(Json(plain.Candidates), Json(rerolled.Candidates));
        Assert.All(Built(state, Request(state, new GenerationQuickLevelChoice(3, 1))).Candidates, row => Assert.Equal(3, row.Level));
    }

    [Fact]
    public void InvalidWeightsAndIndividualPlansAreRefusedByName()
    {
        var state = State();
        GenerationQuickLevelChoice[][] invalid = [[], [new(0, 1)], [new(5, 1)], [new(1, 0)], [new(1, 1_000_001)], [new(1, 1), new(1, 2)], [null!],
            [new(1, 1), new(2, 1), new(3, 1), new(4, 1), new(4, 1)]];
        foreach (var levels in invalid)
        {
            Assert.Equal("invalid_generation_quick_levels", Error(state, Request(state, levels)));
            Assert.Equal("invalid_generation_quick_levels", GenerationQuickOdds.Build(state, Master, Request(state, levels)).Error);
        }
        Assert.Null(Error(state, Request(state, new(1, 1), new(4, 1_000_000))));
        // O teto do sorteio é o da origem: puro vai até N6, humano e híbrido continuam no N4.
        Assert.Null(Error(state, Request(state, null) with { OriginPreset = "pure-demon", Level = 5 }));
        var six = Enumerable.Range(1, 6).Select(level => new GenerationQuickLevelChoice(level, 1)).ToArray();
        foreach (var pure in new[] { "pure-demon", "pure-goddess" })
        {
            var high = Built(state, Request(state, six) with { OriginPreset = pure });
            Assert.Contains(high.Candidates, row => row.Level is 5 or 6);
            Assert.All(high.Candidates, row => Assert.Equal(Json(Built(state, Request(state, null) with { OriginPreset = pure, Level = row.Level!.Value }).Candidates[row.Slot]),
                Json(row with { Level = null, Budget = null })));
            Assert.Equal("invalid_generation_quick_levels", Error(state, Request(state, new GenerationQuickLevelChoice(7, 1)) with { OriginPreset = pure }));
        }
        Assert.Equal("invalid_generation_quick_levels", Error(state, Request(state, six) with { OriginPreset = "hybrid-demonic-conflict" }));

        var one = Request(state, null) with { Quantity = 1 };
        GenerationQuickRequest[] planned =
        [
            one with { InitialNaturals = [new(Guid.NewGuid(), 0, AttributeKind.Will, 11, 0, "Fonte")] },
            one with { InitialImmortals = [new(0, "Momento", "Fonte", 5, true)] },
            one with { InitialFirstEchoes = [new(new(0, "Momento", "Fonte"))] },
            one with { InitialAvatars = [new(new(0, "Momento", "Fonte"))] }
        ];
        var limits = new GenerationQuickLimits([new(AttributeKind.Strength, 2)]);
        Assert.All(planned, recipe =>
        {
            Assert.Null(Error(state, recipe));
            Assert.Equal("generation_level_plan_unsupported", Error(state, recipe with { LevelChoices = Four }));
            Assert.Equal("generation_level_plan_unsupported", GenerationQuickOdds.Build(state, Master, recipe with { LevelChoices = Four }).Error);
            Assert.Equal("generation_level_plan_unsupported", GenerationQuickLimitCheck.Build(state, Master, recipe with { LevelChoices = Four, Limits = limits }).Error);
        });
        Assert.Equal("not_found", GenerationQuickPreview.Build(state, Player, Request(state, Four)).Error);
    }

    [Fact]
    public void TheThreeQueriesAgreeOnTheFixedLevelBehindTheDraw()
    {
        var state = State();
        var limits = new GenerationQuickLimits([new(AttributeKind.Strength, 2)]);
        // O nível fixo não é usado no sorteio, mas continua sendo dado da receita: fora do teto da origem, as três recusam igual.
        foreach (var (preset, level, accepted) in new[] { (null, 0, false), (null, 1, true), (null, 4, true), (null, 5, false), (null, 7, false),
            ("pure-demon", 0, false), ("pure-demon", 6, true), ("pure-demon", 7, false), ("hybrid-divine-conflict", 5, false), ((string?)"unknown", 1, false) })
        {
            var recipe = Request(state, new GenerationQuickLevelChoice(1, 1)) with { OriginPreset = preset, Level = level, Limits = limits };
            var error = Error(state, recipe);
            Assert.Equal(accepted ? null : preset == "unknown" ? "invalid_generation_origin_preset" : "invalid_generation_quick_request", error);
            Assert.Equal(error, GenerationQuickOdds.Build(state, Master, recipe).Error);
            Assert.Equal(error, GenerationQuickLimitCheck.Build(state, Master, recipe).Error);
            Assert.Equal(error, Error(state, recipe with { LevelChoices = null }));
        }
    }

    [Fact]
    public void OddsAndLimitsAreCheckedPerLevelAndOnlyCloseWhenProven()
    {
        var state = State();
        var recipe = Request(state, Four) with { Genetics = new([new(1, 1), new(4, 3)], new(500, 1500)) };
        GenerationQuickOddsResult Odds(params GenerationQuickAttributeLimit[] limits)
        {
            var odds = GenerationQuickOdds.Build(state, Master, recipe with { Limits = limits.Length == 0 ? null : new(limits) });
            Assert.True(odds.IsSuccess, odds.Error);
            return odds.Value!;
        }
        int Floor(int level, decimal potential) => SheetRules.Budget(level, potential).Attributes - 5;

        var open = Odds();
        Assert.Equal([(1, 1), (2, 2), (3, 3), (4, 4)], open.Levels!.Select(row => (row.Level, row.Weight)));
        Assert.All(open.Levels!, row => Assert.Equal(Feasible, row.Status));
        Assert.All(open.Potentials, row => Assert.Equal((Feasible, null), (row.Status, row.Cause)));
        Assert.Equal(Feasible, open.Stock!.Status);
        // Um orçamento de perícias por nível: a mistura ainda não é calculada, e não aparece como se fosse.
        Assert.Equal((Unknown, 0), (open.Skills.Status, open.Skills.DrawnPoints));
        Assert.Empty(open.Skills.Skills);
        Assert.Null(GenerationQuickOdds.Build(state, Master, recipe with { LevelChoices = null }).Value!.Levels);

        // Piso que só o Potencial maior paga em qualquer nível: a exclusão é do Potencial, e os níveis seguem com a chance pedida.
        var potential = Odds(new GenerationQuickAttributeLimit(AttributeKind.Strength, Floor(4, 1) + 1));
        Assert.Equal([Excluded, Feasible], potential.Potentials.Select(row => row.Status));
        Assert.All(potential.Levels!, row => Assert.Equal(Feasible, row.Status));

        // Piso que o Potencial maior paga sempre e o menor só no N4: os dois lados se misturam, e nenhuma chance própria é afirmada.
        var mixed = Odds(new GenerationQuickAttributeLimit(AttributeKind.Strength, Floor(4, 1) - 5));
        Assert.Equal([Unknown, Feasible], mixed.Potentials.Select(row => row.Status));
        Assert.Equal([Unknown, Unknown, Unknown, Feasible], mixed.Levels!.Select(row => row.Status));

        // Piso que só o N4 com o Potencial maior paga: exclusões provadas dos dois lados.
        var single = Odds(new GenerationQuickAttributeLimit(AttributeKind.Strength, Floor(4, 4) - 5));
        Assert.Equal([Excluded, Feasible], single.Potentials.Select(row => row.Status));
        Assert.Equal([Excluded, Excluded, Excluded, Feasible], single.Levels!.Select(row => row.Status));

        var none = Odds(new GenerationQuickAttributeLimit(AttributeKind.Strength, 1_000_000));
        Assert.All(none.Levels!, row => Assert.Equal(Excluded, row.Status));
        Assert.Equal(Excluded, none.Skills.Status);

        // A conferência mostra cada par, e o par bate com o que a prévia de nível e Potencial fixos aceita.
        var limited = recipe with { Limits = new([new(AttributeKind.Strength, Floor(4, 1) - 5)]) };
        var check = GenerationQuickLimitCheck.Build(state, Master, limited);
        Assert.True(check.IsSuccess, check.Error);
        Assert.Equal(Enumerable.Range(1, 4).SelectMany(level => new[] { (level, 1m), (level, 4m) }), check.Value!.Potentials.Select(row => (row.Level!.Value, row.Potential)));
        Assert.All(check.Value.Potentials, row => Assert.Equal(row.Status == Feasible,
            Error(state, limited with { LevelChoices = null, Genetics = null, Level = row.Level!.Value, Potential = row.Potential }) is null));
        Assert.Contains(check.Value.Potentials, row => row.Status == Excluded);
        Assert.All(GenerationQuickLimitCheck.Build(state, Master, limited with { LevelChoices = null }).Value!.Potentials, row => Assert.Null(row.Level));

        // E a prévia sorteada só passa quando todo par sorteado cabe.
        for (var seed = 1; seed <= 60; seed++)
        {
            var few = limited with { Seed = $"{seed}", Quantity = 2 };
            var pairs = Built(state, few with { Limits = null }).Candidates.Select(row => (row.Level, row.Genetics!.Potential));
            Assert.Equal(pairs.All(pair => check.Value.Potentials.Single(row => (row.Level, row.Potential) == pair).Status == Feasible)
                ? null : "generation_quick_limits_infeasible", Error(state, few));
        }
    }

    [PostgresFact]
    public async Task OptionalRelicChosenAtConfirmationKeepsEachDrawnLevel()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await GenerationDraftPersistenceTests.User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Level draw relic", default);
        var commands = new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System);
        Task<CampaignState> Now() => GenerationDraftPersistenceTests.State(store, campaign);
        async Task Run(CampaignCommand command) => Assert.True((await commands.Execute(campaign, gm, command)).IsSuccess);
        await Run(new(Guid.NewGuid(), (await Now()).Revision, CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"));
        foreach (var name in new[] { "a", "b" })
            foreach (var change in new AssetChange[]
            {
                new(AssetAction.SaveSoul, Soul: new($"soul-{name}", "Alma QA")),
                new(AssetAction.SaveTechnique, Technique: new($"tech-{name}", "Técnica QA", "Fixture", "", "")),
                new(AssetAction.AssignTechnique, TechniqueId: $"tech-{name}", SoulId: $"soul-{name}"),
                new(AssetAction.SaveRelic, Relic: new($"relic-{name}", "Relíquia QA", $"soul-{name}", "", "", "", "Original", 30, 100))
            })
                await Run(new(Guid.NewGuid(), (await Now()).Revision, CampaignAction.Assets, AssetChange: change with { Reason = "Fixture" }));
        var state = await Now();
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var starter = new GenerationStarterConfirmation(store, TimeProvider.System);
        GenerationQuickReviewRow[] review = [.. Enumerable.Range(0, 6).Select(slot => new GenerationQuickReviewRow(slot, false, true, false, $"NPC {slot}", ""))];
        var recipe = new GenerationQuickRequest(state.Revision, "42", 6, 1, 1, 10000, .25m, LevelChoices: [new(1, 1), new(4, 1)]);
        var id = Guid.NewGuid();
        var saved = await drafts.Save(campaign, gm, new(id, 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var levels = saved.Value!.Preview.Candidates.Select(row => row.Level!.Value).ToArray();
        var (low, high) = (Array.IndexOf(levels, 1), Array.IndexOf(levels, 4));
        Assert.True(low >= 0 && high >= 0);

        InitialCandidateRelic first = new(low, "relic-a", "Forma A", true, "Consentimento QA"), second = new(high, "relic-b", "Forma B", true, "Consentimento QA");
        var plain = new GenerationStarterRequest(1, state.Revision, review);
        async Task<string?> Refused(params InitialCandidateRelic[] relics) => (await starter.Prepare(campaign, gm, id, plain with { InitialRelics = relics })).Error;
        Assert.Equal("generation_relic_invalid_plan", await Refused(first, second with { RelicId = "relic-a" }));
        Assert.Equal("generation_relic_invalid_plan", await Refused(first, second with { Slot = low }));
        Assert.Equal("generation_relic_invalid_plan", await Refused(first, second with { Consent = false }));
        Assert.Equal("generation_relic_unavailable", await Refused(first, second with { RelicId = "missing" }));

        var without = (await starter.Prepare(campaign, gm, id, plain)).Value!;
        var selection = plain with { InitialRelics = [first, second] };
        var prepared = await starter.Prepare(campaign, gm, id, selection);
        Assert.True(prepared.IsSuccess, prepared.Error);
        // O vínculo é a única diferença: nível, gastos, recursos e talentos são os da mesma ficha sem Relíquia.
        Assert.Equal(levels, prepared.Value!.Candidates.Select(row => row.Level!.Value));
        Assert.Equal(new[] { low, high }.Order(), prepared.Value.Candidates.Where(row => row.InitialRelic is not null).Select(row => row.Slot));
        Assert.Equal(Json(without.Candidates), Json(prepared.Value.Candidates.Select(row => row with { InitialRelic = null })));
        Assert.Equal((4, 16), (prepared.Value.Candidates[low].Spent.Talents, prepared.Value.Candidates[high].Spent.Talents));

        var commit = new GenerationStarterCommit(Guid.NewGuid(), prepared.Value.Seal, selection);
        Assert.Equal("starter_confirmation_preview_changed", (await starter.Confirm(campaign, gm, id, commit with { Selection = plain })).Error);
        var confirmed = await starter.Confirm(campaign, gm, id, commit);
        Assert.True(confirmed.IsSuccess, confirmed.Error);
        Assert.Equal(Json(confirmed.Value), Json((await starter.Confirm(campaign, gm, id, commit)).Value));
        var after = await Now();
        Assert.Equal(state.Characters.Count + 6, after.Characters.Count);
        Assert.Equal(2, after.Assets!.Bonds!.Length);
        for (var slot = 0; slot < 6; slot++)
        {
            var character = after.Characters.Single(entry => entry.Name == $"NPC {slot}");
            var sheet = character.Sheet!;
            var bound = slot == low || slot == high;
            Assert.Equal(levels[slot], sheet.Level);
            Assert.Equal((without.Candidates[slot].Spent, without.Candidates[slot].Hp, without.Candidates[slot].Energy), (SheetRules.Spent(sheet), sheet.CurrentHp, sheet.CurrentEnergy));
            Assert.Equal(bound ? CharacterClass.Supernatural : CharacterClass.Martial, SheetRules.Class(sheet));
            Assert.Equal(bound ? 6 : 4, SheetRules.Cap(sheet));
            Assert.Equal(bound ? new ManagedTechniqueAccess(false, true) : null, sheet.ManagedAccess);
            Assert.Equal(bound ? slot == low ? "relic-a" : "relic-b" : null, after.Assets.Bonds.SingleOrDefault(bond => bond.BearerId == character.Id)?.RelicId);
        }

        // Relíquia já vinculada não serve a outro candidato, e o mesmo candidato não é criado duas vezes.
        var again = Guid.NewGuid();
        Assert.True((await drafts.Save(campaign, gm, new(again, 0, GenerationQuickPreview.Version, 1, recipe with { ExpectedRevision = after.Revision }, review, SheetRules.MasteryBudgetVersion))).IsSuccess);
        Assert.Equal("generation_relic_unavailable", (await starter.Prepare(campaign, gm, again, new(1, after.Revision, review, InitialRelics: [first]))).Error);
        Assert.True((await drafts.Revalidate(campaign, gm, id, new(1, after.Revision))).IsSuccess);
        Assert.Equal("generation_candidate_already_confirmed", (await starter.Prepare(campaign, gm, id, new(2, after.Revision, review))).Error);
    }

    [PostgresFact]
    public async Task DrawnLevelsSurviveDraftCopyRevalidationAndConfirmation()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await GenerationDraftPersistenceTests.User(db);
        var outsider = await GenerationDraftPersistenceTests.User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Level draw", default);
        var commands = new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System);
        Task<CampaignState> Now() => GenerationDraftPersistenceTests.State(store, campaign);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), (await Now()).Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"))).IsSuccess);
        var state = await Now();
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var starter = new GenerationStarterConfirmation(store, TimeProvider.System);
        var recipe = new GenerationQuickRequest(state.Revision, "42", 6, 1, 1, 10000, .25m, LevelChoices: [new(1, 1), new(2, 1), new(4, 1)]);
        GenerationQuickReviewRow[] review = [.. Enumerable.Range(0, 6).Select(slot => new GenerationQuickReviewRow(slot, false, true, false, $"NPC {slot}", ""))];
        Task<Result<GenerationQuickDraftResult>> Save(UserIdentity who, Guid draft, long revision, GenerationQuickRequest sent) =>
            drafts.Save(campaign, who, new(draft, revision, GenerationQuickPreview.Version, 1, sent, review, SheetRules.MasteryBudgetVersion));

        var id = Guid.NewGuid();
        Assert.Equal("not_found", (await Save(outsider, id, 0, recipe)).Error);
        var saved = await Save(gm, id, 0, recipe);
        Assert.True(saved.IsSuccess, saved.Error);
        var levels = saved.Value!.Preview.Candidates.Select(row => row.Level!.Value).ToArray();
        Assert.Equal([1, 2, 4], levels.Distinct().Order());
        // Trocar os pesos ou voltar ao nível fixo no mesmo rascunho não passa em silêncio.
        foreach (var other in new GenerationQuickLevelChoice[]?[] { null, [new(1, 1), new(2, 1), new(4, 2)] })
            Assert.Equal("generation_quick_draft_revalidation_required", (await Save(gm, id, 1, recipe with { LevelChoices = other })).Error);
        Assert.Equal("generation_quick_draft_revalidation_required", (await Save(gm, id, 1, recipe with { Level = 2 })).Error);
        var plain = Guid.NewGuid();
        Assert.True((await Save(gm, plain, 0, recipe with { LevelChoices = null })).IsSuccess);
        var listed = (await drafts.List(campaign, gm)).Value!.Items;
        Assert.True(listed.Single(item => item.DraftId == id).LevelDrawn);
        Assert.DoesNotContain("LevelDrawn", Json(listed.Single(item => item.DraftId == plain)));

        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.RenameCampaign, Name: "Renamed"))).IsSuccess);
        state = await Now();
        var expected = Json(saved.Value.Preview with { CampaignRevision = state.Revision });
        var copy = await drafts.PrepareRevisionCopy(campaign, gm, id, 1, state.Revision);
        Assert.True(copy.IsSuccess, copy.Error);
        Assert.Equal(expected, Json(copy.Value!.Preview));
        var refreshed = await drafts.Revalidate(campaign, gm, id, new(1, state.Revision));
        Assert.True(refreshed.IsSuccess, refreshed.Error);
        Assert.Equal(expected, Json(refreshed.Value!.Preview));

        var ready = await new GenerationQuickConfirmationReadiness(store).Inspect(campaign, gm, id, new(2, state.Revision, review));
        Assert.True(ready.IsSuccess, ready.Error);
        Assert.Equal(levels.Select(level => 4 * level), ready.Value!.Selected.Select(row => row.TalentPointsRequired));

        var selection = new GenerationStarterRequest(2, state.Revision, review);
        Assert.Equal("not_found", (await starter.Prepare(campaign, outsider, id, selection)).Error);
        var prepared = await starter.Prepare(campaign, gm, id, selection);
        Assert.True(prepared.IsSuccess, prepared.Error);
        Assert.Equal(levels, prepared.Value!.Candidates.Select(row => row.Level!.Value));
        var commit = new GenerationStarterCommit(Guid.NewGuid(), prepared.Value.Seal, selection);
        var confirmed = await starter.Confirm(campaign, gm, id, commit);
        Assert.True(confirmed.IsSuccess, confirmed.Error);
        Assert.Equal(Json(confirmed.Value), Json((await starter.Confirm(campaign, gm, id, commit)).Value));
        var after = await Now();
        var sheets = confirmed.Value!.Characters.Select(entry => after.Characters.Single(character => character.Id == entry.CharacterId).Sheet!).ToArray();
        Assert.Equal(levels, sheets.Select(sheet => sheet.Level));
        Assert.All(sheets, sheet =>
        {
            var budget = SheetRules.Budget(sheet.Level);
            var spent = SheetRules.Spent(sheet);
            Assert.Equal((budget.Attributes, budget.Skills, budget.Masteries, budget.Talents), (spent.Attributes, spent.Skills, spent.Masteries, spent.Talents));
        });

        // Documento gravado fora do formato, mesmo com o resumo certo: nível fora dos pesos ou faltando em um candidato não abre.
        var original = (await new GenerationDraftService(store).Read(campaign, gm, id)).Value!.Document;
        async Task<string?> Reopen(Action<JsonNode> change)
        {
            var snapshot = JsonNode.Parse(original.SnapshotJson)!;
            change(snapshot["Preview"]!);
            var json = snapshot.ToJsonString();
            await using var update = db.CreateCommand("UPDATE generation_draft_revisions SET snapshot_json=$1,snapshot_hash=$2 WHERE campaign_id=$3 AND draft_id=$4 AND revision=$5");
            update.Parameters.AddWithValue(json);
            update.Parameters.AddWithValue(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))));
            update.Parameters.AddWithValue(campaign); update.Parameters.AddWithValue(id); update.Parameters.AddWithValue(original.Revision);
            Assert.Equal(1, await update.ExecuteNonQueryAsync());
            return (await drafts.Read(campaign, gm, id)).Error;
        }
        Assert.Null(await Reopen(_ => { }));
        foreach (var change in new Action<JsonNode>[]
        {
            preview => preview["Candidates"]![0]!["Level"] = 3,
            preview => preview["Candidates"]![0]!.AsObject().Remove("Level"),
            preview => preview["Candidates"]![0]!.AsObject().Remove("Budget"),
            preview => preview.AsObject().Remove("LevelChoices"),
            preview =>
            {
                preview.AsObject().Remove("LevelChoices");
                foreach (var row in preview["Candidates"]!.AsArray())
                    row!.AsObject().Remove("Budget");
            },
            preview => preview["LevelChoices"]![0]!["Weight"] = 0,
            preview => preview["InitialNaturals"] = JsonNode.Parse(Json(new[] { new GenerationQuickNaturalGrant(Guid.NewGuid(), 0, AttributeKind.Will, 11, 0, "Fonte") }))
        })
            Assert.Equal("generation_quick_draft_format_invalid", await Reopen(change));
    }
}
