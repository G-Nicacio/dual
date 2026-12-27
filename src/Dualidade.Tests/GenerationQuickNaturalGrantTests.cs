using System.Text.Json;
using System.Text.Json.Nodes;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using Npgsql;

namespace Dualidade.Tests;

// D09-027: valores de teste, sem relação com personagem ou preset do cânone.
public sealed class GenerationQuickNaturalGrantTests
{
    private static readonly Guid Master = Guid.NewGuid();
    private static readonly Guid Player = Guid.NewGuid();
    private const string Source = "Concessão de teste do mestre";
    private static readonly GenerationQuickNaturalGrant Grant = new(Guid.NewGuid(), 1, AttributeKind.Will, 777, 0, Source);

    private static CampaignState State() => CandidateTalentEligibilityTests.Campaign() with
    {
        Members = [new(Master, CampaignRole.GameMaster), new(Player, CampaignRole.Player)]
    };
    private static GenerationQuickRequest Request(CampaignState state, params GenerationQuickNaturalGrant[]? grants) =>
        new(state.Revision, "42", 3, 4, 1, 10000, 0.25m, InitialNaturals: grants);
    private static GenerationQuickResult Built(CampaignState state, GenerationQuickRequest request)
    {
        var result = GenerationQuickPreview.Build(state, Master, request);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }
    private static string? Error(CampaignState state, GenerationQuickRequest request) => GenerationQuickPreview.Build(state, Master, request).Error;
    private static string Json<T>(T value) => JsonSerializer.Serialize(value);

    [Fact]
    public void GrantChangesOnlyItsCandidateAndTheRestIsBuiltAroundIt()
    {
        var state = State();
        var plain = Built(state, Request(state, null));
        Assert.DoesNotContain("InitialNaturals", Json(plain));
        Assert.Equal(Json(plain), Json(Built(state, Request(state, []))));

        GenerationQuickNaturalGrant paid = new(Guid.NewGuid(), 1, AttributeKind.Strength, 11, 25, Source);
        var preview = Built(state, Request(state, Grant, paid));
        Assert.Equal([paid, Grant], preview.InitialNaturals!);
        Assert.Equal(Json(plain.Candidates[0]), Json(preview.Candidates[0]));
        Assert.Equal(Json(plain.Candidates[2]), Json(preview.Candidates[2]));
        Assert.Equal(plain.Budget, preview.Budget);
        Assert.Equal(plain.Pending, preview.Pending);

        var own = preview.Candidates[1];
        var von = own.Attributes.Single(attribute => attribute.Kind == AttributeKind.Will);
        Assert.Equal((777m, 0, 777m + von.Invested), (von.Natural, von.Cost, von.Base));
        var strength = own.Attributes.Single(attribute => attribute.Kind == AttributeKind.Strength);
        Assert.Equal((11m, 25), (strength.Natural, strength.Cost));
        // Custo declarado, investimento e naturais comuns continuam somando exatamente o orçamento de sempre.
        Assert.Equal(preview.Budget.Attributes, own.Attributes.Sum(attribute => attribute.Cost + attribute.Invested));
        Assert.All(own.Attributes.Where(attribute => attribute.Kind is not (AttributeKind.Strength or AttributeKind.Will)), attribute =>
        {
            Assert.InRange(attribute.Natural, 1, 10);
            Assert.Equal(attribute.Natural, attribute.Cost);
        });
        Assert.Equal(preview.Budget.Skills, own.Skills.Sum(skill => skill.Points));
    }

    [Fact]
    public void NoDrawEverProducesAnExtraordinaryNaturalOrLosesTheGrantedOne()
    {
        var state = State();
        for (var seed = 1; seed <= 60; seed++)
        {
            var request = Request(state, Grant) with
            {
                Seed = $"{seed}",
                Variability = 1,
                SeedOverrides = [new(0, $"{seed}", AttributesSeed: $"{seed + 100}"), new(1, $"{seed}", AttributesSeed: $"{seed + 200}",
                    AttributePins: [new(AttributeKind.Speed, 3)])]
            };
            var preview = Built(state, request);
            foreach (var row in preview.Candidates)
                foreach (var attribute in row.Attributes)
                    if (row.Slot == 1 && attribute.Kind == AttributeKind.Will)
                        Assert.Equal((777m, 0), (attribute.Natural, attribute.Cost));
                    else
                        Assert.InRange(attribute.Natural, 1, 10);
            Assert.Equal(3, preview.Candidates[1].Attributes.Single(attribute => attribute.Kind == AttributeKind.Speed).Invested);
        }
    }

    [Fact]
    public void InvalidGrantsAreRefusedByNameAndNothingIsAdjusted()
    {
        var state = State();
        GenerationQuickNaturalGrant[][] invalid =
        [
            [Grant with { Value = 10 }], [Grant with { Value = -777 }], [Grant with { Value = 1_000_001 }], [Grant with { BudgetCost = -1 }],
            [Grant with { BudgetCost = 1_000_001 }], [Grant with { Slot = 3 }], [Grant with { Slot = -1 }], [Grant with { Kind = (AttributeKind)99 }],
            [Grant with { Source = "" }], [Grant with { Source = null! }], [Grant with { Source = " x" }], [Grant with { Source = "a\nb" }],
            [Grant with { Source = new('a', 301) }], [Grant, Grant with { Id = Guid.NewGuid(), Value = 12 }], [Grant, Grant with { Slot = 0 }],
            [Grant with { Id = Guid.Empty }], [null!]
        ];
        foreach (var grants in invalid)
            Assert.Equal("invalid_generation_natural_grant", Error(state, Request(state, grants)));
        Assert.Null(Error(state, Request(state, Grant with { Value = 11 })));
        Assert.Null(Error(state, Request(state, Grant with { Value = 1_000_000, Source = new('a', 300) })));

        // O custo declarado precisa caber com ao menos 1 natural em cada um dos outros cinco atributos.
        var budget = Built(state, Request(state, null)).Budget.Attributes;
        Assert.Null(Error(state, Request(state, Grant with { BudgetCost = budget - 5 })));
        Assert.Equal("candidate_natural_cost_exceeds_budget", Error(state, Request(state, Grant with { BudgetCost = budget - 4 })));

        // Somar com outra condição excepcional vale: cada uma traz só o que é dela.
        InitialImmortal[] immortals = [.. Enumerable.Range(0, 3).Select(slot => new InitialImmortal(slot, "Momento", "Fonte", 5, true))];
        Assert.Null(Error(state, Request(state, null) with { InitialImmortals = immortals }));
        Assert.Null(Error(state, Request(state, Grant) with { InitialImmortals = immortals }));
        Assert.Null(Error(state, Request(state, Grant) with
        { InitialFirstEchoes = [.. Enumerable.Range(0, 3).Select(slot => new GenerationQuickFirstEchoChoice(new(slot, "Momento", "Fonte")))] }));
        Assert.Null(Error(state, Request(state, Grant) with
        { InitialAvatars = [.. Enumerable.Range(0, 3).Select(slot => new GenerationQuickAvatarChoice(new(slot, "Momento", "Fonte")))] }));
        Assert.Equal("not_found", GenerationQuickPreview.Build(state, Player, Request(state, Grant)).Error);
    }

    [Fact]
    public void RequestedLimitsAreNeitherLoosenedNorBlamedWithoutProof()
    {
        var state = State();
        GenerationQuickRequest With(GenerationQuickNaturalGrant grant, params GenerationQuickAttributeLimit[] limits) =>
            Request(state, grant) with { Limits = new(limits) };

        Assert.Equal("generation_natural_exceeds_limit", Error(state, With(Grant, new GenerationQuickAttributeLimit(AttributeKind.Will, Maximum: 776))));
        var exact = Built(state, With(Grant, new GenerationQuickAttributeLimit(AttributeKind.Will, Maximum: 777)));
        Assert.Equal(0, exact.Candidates[1].Attributes.Single(attribute => attribute.Kind == AttributeKind.Will).Invested);
        Assert.Null(Error(state, With(Grant, new GenerationQuickAttributeLimit(AttributeKind.Strength, Maximum: 5))));

        // O piso cabe sem a concessão cara e não cabe com ela: o erro não diz que o limite é impossível.
        var budget = exact.Budget.Attributes;
        var floor = new GenerationQuickAttributeLimit(AttributeKind.Strength, Minimum: 30);
        var expensive = With(Grant with { BudgetCost = budget - 10 }, floor);
        Assert.Null(Error(state, expensive with { InitialNaturals = null }));
        Assert.Equal("candidate_natural_cost_exceeds_budget", Error(state, With(Grant with { BudgetCost = budget - 3 }, floor)));
        Assert.Contains(Error(state, expensive), new[] { "generation_natural_limits_infeasible", "candidate_natural_cost_exceeds_budget" });
        // Tetos em tudo com a concessão no máximo: sobra orçamento que ninguém pode receber.
        var ceilings = Enum.GetValues<AttributeKind>().Select(kind =>
            new GenerationQuickAttributeLimit(kind, Maximum: kind == AttributeKind.Will ? 777 : 1 + budget / 6)).ToArray();
        Assert.Null(Error(state, With(Grant, ceilings) with { InitialNaturals = null }));
        Assert.Equal("generation_natural_limits_infeasible", Error(state, With(Grant, ceilings)));

        // As consultas usam o próprio motor: com concessão, a falha fica desconhecida e nenhum limite é apontado.
        var check = GenerationQuickLimitCheck.Build(state, Master, With(Grant, ceilings));
        Assert.True(check.IsSuccess, check.Error);
        var row = Assert.Single(check.Value!.Potentials);
        Assert.Equal(GenerationQuickOddsStatus.Unknown, row.Status);
        Assert.Empty(row.Conflicts);
        var genetics = new GenerationQuickGenetics([new(0.5m, 1), new(1, 1)]);
        var low = SheetRules.Budget(4, 0.5m).Attributes;
        var odds = GenerationQuickOdds.Build(state, Master, Request(state, Grant with { BudgetCost = low }) with { Genetics = genetics });
        Assert.True(odds.IsSuccess, odds.Error);
        Assert.Equal([GenerationQuickOddsStatus.Unknown, GenerationQuickOddsStatus.Feasible], odds.Value!.Potentials.Select(entry => entry.Status));
    }

    [PostgresFact]
    public async Task GrantSurvivesDraftAndConfirmationWithItsSourceAndWithoutExtraAccess()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await GenerationDraftPersistenceTests.User(db);
        var outsider = await GenerationDraftPersistenceTests.User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Natural grant", default);
        var commands = new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System);
        Task<CampaignState> Now() => GenerationDraftPersistenceTests.State(store, campaign);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), (await Now()).Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"))).IsSuccess);
        var state = await Now();
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var starter = new GenerationStarterConfirmation(store, TimeProvider.System);
        GenerationQuickReviewRow[] review = [new(0, false, true, false, "NPC A", "Private"), new(1, false, true, false, "NPC B", "Private",
            new(new(2, "Fonte do déficit")))];
        var recipe = new GenerationQuickRequest(state.Revision, "42", 2, 2, 1, 10000, .25m, InitialNaturals: [Grant with { BudgetCost = 3 }]);
        Task<Result<GenerationQuickDraftResult>> Save(UserIdentity who, Guid id, long revision, GenerationQuickRequest sent) =>
            drafts.Save(campaign, who, new(id, revision, GenerationQuickPreview.Version, 1, sent, review, SheetRules.MasteryBudgetVersion));

        // A mesma população sem concessão, para comparar.
        var plainId = Guid.NewGuid();
        Assert.True((await Save(gm, plainId, 0, recipe with { InitialNaturals = null })).IsSuccess);
        var plain = await starter.Prepare(campaign, gm, plainId, new(1, state.Revision, review));
        Assert.True(plain.IsSuccess, plain.Error);
        Assert.DoesNotContain("InitialNaturals", Json(plain.Value));

        var id = Guid.NewGuid();
        Assert.Equal("not_found", (await Save(outsider, id, 0, recipe)).Error);
        var first = await Save(gm, id, 0, recipe);
        Assert.True(first.IsSuccess, first.Error);
        Assert.Equal(recipe.InitialNaturals!, first.Value!.Preview.InitialNaturals!);
        Assert.Equal("invalid_generation_natural_grant", (await Save(gm, Guid.NewGuid(), 0, recipe with { InitialNaturals = [Grant with { Source = "" }] })).Error);
        // Trocar ou tirar a concessão do mesmo rascunho não passa em silêncio.
        foreach (var other in new GenerationQuickNaturalGrant[]?[] { null, [recipe.InitialNaturals![0] with { Source = "Outra" }] })
            Assert.Equal("generation_quick_draft_revalidation_required", (await Save(gm, id, 1, recipe with { InitialNaturals = other })).Error);
        Assert.Equal(Json(first.Value.Preview), Json((await drafts.Read(campaign, gm, id)).Value!.Preview));
        Assert.Equal("not_found", (await drafts.Read(campaign, outsider, id)).Error);

        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.RenameCampaign, Name: "Renamed"))).IsSuccess);
        state = await Now();
        Assert.Equal("generation_natural_copy_requires_new_grant", (await drafts.PrepareRevisionCopy(campaign, gm, id, 1, state.Revision)).Error);
        Assert.True((await drafts.PrepareRevisionCopy(campaign, gm, plainId, 1, state.Revision)).IsSuccess);
        Assert.Equal(Json(first.Value.Preview), Json((await drafts.Read(campaign, gm, id)).Value!.Preview));
        var refreshed = await drafts.Revalidate(campaign, gm, id, new(1, state.Revision));
        Assert.True(refreshed.IsSuccess, refreshed.Error);
        Assert.Equal(Json(first.Value.Preview with { CampaignRevision = state.Revision }), Json(refreshed.Value!.Preview));
        Assert.True((await new GenerationQuickConfirmationReadiness(store).Inspect(campaign, gm, id, new(2, state.Revision, review))).IsSuccess);

        var selection = new GenerationStarterRequest(2, state.Revision, review);
        Assert.Equal("not_found", (await starter.Prepare(campaign, outsider, id, selection)).Error);
        var prepared = await starter.Prepare(campaign, gm, id, selection);
        Assert.True(prepared.IsSuccess, prepared.Error);
        Assert.Equal(recipe.InitialNaturals!, prepared.Value!.Candidates[1].InitialNaturals!);
        Assert.Equal(Json(plain.Value!.Candidates[0]), Json(prepared.Value.Candidates[0]));
        Assert.Equal(plain.Value.Candidates[1].Spent, prepared.Value.Candidates[1].Spent);

        var before = await Now();
        var commit = new GenerationStarterCommit(Guid.NewGuid(), prepared.Value.Seal, selection);
        Assert.Equal("not_found", (await starter.Confirm(campaign, outsider, id, commit)).Error);
        var confirmed = await starter.Confirm(campaign, gm, id, commit);
        Assert.True(confirmed.IsSuccess, confirmed.Error);
        Assert.Equal(Json(confirmed.Value), Json((await starter.Confirm(campaign, gm, id, commit)).Value));
        var after = await Now();
        Assert.Equal(before.Characters.Count + 2, after.Characters.Count);
        Assert.Equal(before.Audit.Count + 1, after.Audit.Count);

        var sheets = confirmed.Value!.Characters.Select(entry => after.Characters.Single(character => character.Id == entry.CharacterId).Sheet!).ToArray();
        var natural = sheets[1].Attributes.Single(attribute => attribute.Kind == AttributeKind.Will);
        Assert.Equal((777m, 3), (natural.NaturalValue, natural.NaturalBudgetCost));
        Assert.All(sheets[0].Attributes, attribute => Assert.InRange(attribute.NaturalValue, 1, 10));
        // Só o atributo é extraordinário: classe, cap, raça, acesso, Potencial e nível são os do NPC comum ao lado.
        Assert.Equal(SheetRules.Class(sheets[0]), SheetRules.Class(sheets[1]));
        Assert.Equal(SheetRules.Cap(sheets[0]), SheetRules.Cap(sheets[1]));
        Assert.Equal(sheets[0].RacialIdentity, sheets[1].RacialIdentity);
        Assert.Equal(Json(sheets[0].Secrets.Access), Json(sheets[1].Secrets.Access));
        Assert.Equal(Json(sheets[0].ManagedAccess), Json(sheets[1].ManagedAccess));
        Assert.Equal((sheets[0].Secrets.Potential, sheets[0].Secrets.EnergyStock, sheets[0].Level), (sheets[1].Secrets.Potential, sheets[1].Secrets.EnergyStock, sheets[1].Level));

        // A fonte não vai para a ficha; fica no registro privado, ao lado do déficit.
        Assert.DoesNotContain(Source, Json(sheets));
        var detail = JsonNode.Parse(after.Audit[^1].Detail!)!;
        Assert.Null(detail["Historical"]);
        Assert.Single(detail["InitialDeficits"]!.AsArray());
        var record = Assert.Single(detail["InitialNaturals"]!.AsArray())!;
        Assert.Equal(confirmed.Value.Characters[1].CharacterId, record["CharacterId"]!.GetValue<Guid>());
        var entry = Assert.Single(record["Attributes"]!.AsArray())!;
        Assert.Equal((777, 3, Source), (entry["Value"]!.GetValue<int>(), entry["BudgetCost"]!.GetValue<int>(), entry["Source"]!.GetValue<string>()));
        Assert.Equal(Grant.Id, entry["Id"]!.GetValue<Guid>());
        // Repetir a confirmação devolveu o recibo; preparar o mesmo NPC de novo é recusado.
        Assert.Equal(Json(confirmed.Value), Json((await starter.Confirm(campaign, gm, id, commit)).Value));
    }

    // Cada condição é criada duas vezes, com e sem a concessão: só o atributo e a conta dele podem mudar.
    [PostgresFact]
    public async Task GrantAndExceptionalConditionEachKeepOnlyWhatIsTheirs()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await GenerationDraftPersistenceTests.User(db);
        var store = new CampaignStore(db);
        var commands = new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System);
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var starter = new GenerationStarterConfirmation(store, TimeProvider.System);
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC A", "Private")];
        InitialCandidateRelic relic = new(0, "fixture-relic", "Forma A", true, "Fonte da Relíquia");
        var profane = new InitialProfane(0, "Transformação", new(0, "Inata QA", "Conceito QA"), relic);
        InitialImmortal immortal = new(0, "Momento", "Fonte da imortalidade", 5, true);
        GenerationQuickAvatarChoice avatar = new(new(0, "Momento", "Fonte do Avatar"), relic);
        GenerationQuickFirstEchoChoice echo = new(new(0, "Momento", "Fonte do Eco"), relic);
        var command = Guid.NewGuid();
        GenerationQuickRequest At(int level, string? origin = null) => new(0, "42", 1, level, 1, 10000, .25m, OriginPreset: origin);
        GenerationStarterRequest Pick() => new(1, 0, review);
        (string Name, GenerationQuickRequest Recipe, GenerationStarterRequest Pick)[] cases =
        [
            ("Relíquia na confirmação", At(2), Pick() with { InitialRelics = [relic] }),
            ("Relíquia planejada", At(5) with { InitialRelics = [relic] }, Pick() with { InitialRelics = [relic] }),
            ("Avatar", At(5) with { InitialAvatars = [avatar] }, Pick() with { InitialAvatars = [avatar], AvatarCommand = command }),
            ("Primeiro Eco", At(5) with { InitialFirstEchoes = [echo] }, Pick() with { InitialFirstEchoes = [echo] }),
            ("Profano", At(5, "profane-authored") with { InitialProfanes = [profane] }, Pick() with { InitialProfanes = [profane] }),
            ("Imortalidade", At(5) with { InitialImmortals = [immortal] },
                Pick() with { InitialImmortals = [immortal], ImmortalCommand = command, InitialInnates = [new(0, "Inata QA", "Conceito QA")] })
        ];
        foreach (var (name, recipe, pick) in cases)
        {
            var plain = await Create(name, recipe, pick, null);
            var granted = await Create(name, recipe, pick, Grant with { Id = Guid.NewGuid(), Slot = 0, BudgetCost = 3 });
            var will = granted.Attributes.Single(attribute => attribute.Kind == AttributeKind.Will);
            Assert.True((777m, 3) == (will.NaturalValue, will.NaturalBudgetCost), name);
            Assert.All(plain.Attributes, attribute => Assert.InRange(attribute.NaturalValue, 1, 10));
            Assert.Equal(SheetRules.Spent(plain).Attributes, SheetRules.Spent(granted).Attributes);
            Assert.Equal((SheetRules.Class(plain), SheetRules.Cap(plain), plain.Level, plain.Secrets.Potential, plain.Secrets.EnergyStock),
                (SheetRules.Class(granted), SheetRules.Cap(granted), granted.Level, granted.Secrets.Potential, granted.Secrets.EnergyStock));
            Assert.Equal(plain.RacialIdentity, granted.RacialIdentity);
            Assert.Equal(Json(plain.Secrets.Access), Json(granted.Secrets.Access));
            Assert.Equal(Json(plain.ManagedAccess), Json(granted.ManagedAccess));
            Assert.Equal(plain.AvatarAcquisition is null, granted.AvatarAcquisition is null);
            Assert.Equal(Json(plain.Immortality), Json(granted.Immortality));
        }

        async Task<SheetState> Create(string name, GenerationQuickRequest recipe, GenerationStarterRequest pick, GenerationQuickNaturalGrant? grant)
        {
            var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Natural e condição", default);
            foreach (var change in new AssetChange[]
            {
                new(AssetAction.SaveSoul, Soul: new("relic-soul", "Alma QA")),
                new(AssetAction.SaveTechnique, Technique: new("relic-tech", "Técnica QA", "Fixture", "", "")),
                new(AssetAction.AssignTechnique, TechniqueId: "relic-tech", SoulId: "relic-soul"),
                new(AssetAction.SaveRelic, Relic: new("fixture-relic", "Relíquia QA", "relic-soul", "", "", "", "Original", 30, 100))
            })
                Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), (await GenerationDraftPersistenceTests.State(store, campaign)).Revision,
                    CampaignAction.Assets, AssetChange: change with { Reason = "Fixture" }))).IsSuccess);
            Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), (await GenerationDraftPersistenceTests.State(store, campaign)).Revision,
                CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"))).IsSuccess);
            var revision = (await GenerationDraftPersistenceTests.State(store, campaign)).Revision;
            var id = Guid.NewGuid();
            var saved = await drafts.Save(campaign, gm, new(id, 0, GenerationQuickPreview.Version, 1,
                recipe with { ExpectedRevision = revision, InitialNaturals = grant is null ? null : [grant] }, review, SheetRules.MasteryBudgetVersion));
            Assert.True(saved.IsSuccess, $"{name}: {saved.Error}");
            Assert.True((await drafts.Read(campaign, gm, id)).IsSuccess, name);
            var selection = pick with { ExpectedCampaignRevision = revision };
            var prepared = await starter.Prepare(campaign, gm, id, selection);
            Assert.True(prepared.IsSuccess, $"{name}: {prepared.Error}");
            var confirmed = await starter.Confirm(campaign, gm, id, new(command, prepared.Value!.Seal, selection));
            Assert.True(confirmed.IsSuccess, $"{name}: {confirmed.Error}");
            return Assert.Single((await GenerationDraftPersistenceTests.State(store, campaign)).Characters).Sheet!;
        }
    }

    [PostgresFact]
    public async Task OneGrantCreatesAtMostOneCharacterWhateverDraftItTravelsThrough()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await GenerationDraftPersistenceTests.User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "One grant", default);
        var commands = new CampaignService(store, new GenerationDraftPersistenceTests.Codec(), TimeProvider.System);
        Task<CampaignState> Now() => GenerationDraftPersistenceTests.State(store, campaign);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), (await Now()).Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"))).IsSuccess);
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var starter = new GenerationStarterConfirmation(store, TimeProvider.System);
        GenerationQuickReviewRow[] review = [new(0, false, false, false, "Comum", ""), new(1, false, true, false, "Concedido", "")];
        var recipe = new GenerationQuickRequest((await Now()).Revision, "42", 2, 1, 1, 10000, .25m, InitialNaturals: [Grant]);
        async Task<Guid> Saved(GenerationQuickRequest sent)
        {
            var id = Guid.NewGuid();
            var saved = await drafts.Save(campaign, gm, new(id, 0, GenerationQuickPreview.Version, 1,
                sent with { ExpectedRevision = (await Now()).Revision }, review, SheetRules.MasteryBudgetVersion));
            Assert.True(saved.IsSuccess, saved.Error);
            return id;
        }
        async Task<string?> Confirm(Guid id, long revision, GenerationQuickReviewRow[] rows)
        {
            var selection = new GenerationStarterRequest(revision, (await Now()).Revision, rows);
            var prepared = await starter.Prepare(campaign, gm, id, selection);
            return prepared.IsSuccess ? (await starter.Confirm(campaign, gm, id, new(Guid.NewGuid(), prepared.Value!.Seal, selection))).Error : prepared.Error;
        }

        // Regenerar perícias continua com o mesmo indivíduo, mas é gravado em outro rascunho.
        var original = await Saved(recipe);
        var regenerated = await Saved(recipe with { SeedOverrides = [new(1, "7")] });
        Assert.Null(await Confirm(original, 1, review));
        var after = await Now();
        Assert.Equal("generation_natural_copy_requires_new_grant", (await drafts.PrepareRevisionCopy(campaign, gm, original, 1, after.Revision)).Error);
        Assert.True((await drafts.Revalidate(campaign, gm, regenerated, new(1, after.Revision))).IsSuccess);
        Assert.Equal("generation_natural_already_used", await Confirm(regenerated, 2, review));
        Assert.Equal("generation_natural_already_used", await Confirm(await Saved(recipe), 1, review));
        Assert.Equal(Json(after), Json(await Now()));

        // O registro usado não depende da auditoria guardada no estado, que é podada.
        await using (var trim = db.CreateCommand("UPDATE app_campaigns SET state=jsonb_set(state,'{Audit}','[]') WHERE id=$1"))
        {
            trim.Parameters.AddWithValue(campaign);
            Assert.Equal(1, await trim.ExecuteNonQueryAsync());
        }
        Assert.Empty((await Now()).Audit);
        Assert.Equal("generation_natural_already_used", await Confirm(await Saved(recipe), 1, review));

        // O NPC comum do mesmo lote continua livre, e uma nova atribuição de valores iguais é uma decisão nova.
        GenerationQuickReviewRow[] common = [review[0] with { Selected = true }, review[1] with { Selected = false }];
        review = common;
        var renewed = recipe with { InitialNaturals = [Grant with { Id = Guid.NewGuid() }] };
        Assert.Null(await Confirm(await Saved(renewed), 1, common));
        review = [common[0] with { Selected = false }, common[1] with { Selected = true }];
        Assert.Null(await Confirm(await Saved(renewed), 1, review));
        Assert.Equal(3, (await Now()).Characters.Count);
    }
}
