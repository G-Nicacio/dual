using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed class GenerationDraftPersistenceTests
{
    [PostgresFact]
    public Task StarterCatalogAndSavedDraftConfirmAllFourBudgetsAtomicallyAndPrivately() => ConfirmAtLevel(1);

    [PostgresFact]
    public Task ExpandedCatalogConfirmsLevelTwoWithPrerequisites() => ConfirmAtLevel(2);

    [PostgresFact]
    public Task ExpandedCatalogConfirmsLevelThreeWithPrerequisites() => ConfirmAtLevel(3);

    [PostgresFact]
    public Task ExpandedCatalogConfirmsLevelFourWithPrerequisites() => ConfirmAtLevel(4);

    [PostgresFact]
    public Task GeneticDraftConfirmationPreservesIndividualPotentialAndStock() => ConfirmAtLevel(4, true);

    [PostgresFact]
    public Task HybridDemonicUnawarenessConfirmsWithoutInferringFormOrAccess() => ConfirmAtLevel(2, true, "hybrid-demonic-unawareness", equipment: true);

    [PostgresFact]
    public Task HybridDivineUnawarenessConfirmsWithoutInferringFormOrAccess() => ConfirmAtLevel(4, true, "hybrid-divine-unawareness");

    [PostgresFact]
    public Task HybridDemonicConflictConfirmsWithoutActiveForm() => ConfirmAtLevel(2, true, "hybrid-demonic-conflict");

    [PostgresFact]
    public Task HybridDivineCoexistenceConfirmsWithoutActiveForm() => ConfirmAtLevel(4, true, "hybrid-divine-coexistence");

    [PostgresFact]
    public Task HybridDemonicAcceptanceConfirmsWithEmptyChoices() => ConfirmAtLevel(2, true, "hybrid-demonic-acceptance-empty", equipment: true, vox: true);

    [PostgresFact]
    public Task HybridDivineAcceptanceConfirmsWithEmptyChoices() => ConfirmAtLevel(4, true, "hybrid-divine-acceptance-empty");

    [PostgresFact]
    public Task HybridDemonicAssimilationConfirmsWithoutFiniteLedger() => ConfirmAtLevel(2, true, "hybrid-demonic-assimilation-empty", equipment: true, vox: true);

    [PostgresFact]
    public Task HybridDivineAssimilationConfirmsWithoutFiniteLedger() => ConfirmAtLevel(4, true, "hybrid-divine-assimilation-empty");

    [PostgresFact]
    public Task AcceptanceNarrativeChoicesAreSealedAndPersisted() => ConfirmAtLevel(2, true, "hybrid-demonic-acceptance-empty", capacities: true);

    [PostgresFact]
    public Task AssimilationNarrativeChoicesAreSealedAndPersisted() => ConfirmAtLevel(2, true, "hybrid-divine-assimilation-empty", capacities: true);

    [PostgresFact]
    public Task PureOriginCannotConfirmWithoutItsCanonicalArsenal() => ConfirmAtLevel(6, false, "pure-demon");

    [PostgresFact]
    public Task PureDemonRegistersDistinctPrivateInnatesWithoutVoxOrExecutors() => ConfirmAtLevel(2, true, "pure-demon", equipment: true, innate: true);

    [PostgresFact]
    public Task PureGoddessRegistersDistinctPrivateInnatesAndEligibleVox() => ConfirmAtLevel(4, true, "pure-goddess", vox: true, innate: true);

    [PostgresFact]
    public Task ConfirmWithManualEquipmentCreatesIndependentPrivateCopiesAtomically() => ConfirmAtLevel(2, equipment: true);

    [PostgresFact]
    public Task ConfirmWithAssistedEquipmentReplaysIndividualApprovedPlans() => ConfirmAtLevel(2, equipment: true, assisted: true);

    [PostgresFact]
    public Task ConfirmWithExplicitVoxKnowledgePreservesBudgetsAndPrivacy() => ConfirmAtLevel(2, equipment: true, vox: true);

    [PostgresFact]
    public Task PureDemonLevelSixFillsEveryBudget() => ConfirmAtLevel(6, true, "pure-demon", innate: true);

    [PostgresFact]
    public Task PureGoddessLevelFiveFillsEveryBudget() => ConfirmAtLevel(5, true, "pure-goddess", innate: true);

    [PostgresFact]
    public Task HumanRelicBondIsSealedExclusiveAndAtomic() => ConfirmAtLevel(3, genetic: true, relic: true);

    [PostgresFact]
    public Task HybridRelicPreservesAcceptanceAndPrivateBond() => ConfirmAtLevel(3, genetic: true, originPreset: "hybrid-demonic-acceptance-empty", capacities: true, relic: true);

    [PostgresFact]
    public Task HybridRelicPreservesAssimilationAndPrivateBond() => ConfirmAtLevel(4, genetic: true, originPreset: "hybrid-divine-assimilation-empty", capacities: true, relic: true);

    [PostgresFact]
    public Task UnawareDemonicHybridRelicPreservesUnknownForm() => ConfirmAtLevel(2, genetic: true, originPreset: "hybrid-demonic-unawareness", relic: true);

    [PostgresFact]
    public Task UnawareDivineHybridRelicPreservesUnknownForm() => ConfirmAtLevel(4, genetic: true, originPreset: "hybrid-divine-unawareness", relic: true);

    // Q09-09: a Imposição pode existir no catálogo da campanha, mas uma ficha comum nunca nasce com ela, nem por plano de Vox.
    [PostgresFact]
    public async Task OrdinaryConfirmedSheetsAreBornWithoutImpositionEvenWhenTheCampaignHasOne()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var store = new CampaignStore(db);
        var gm = await User(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Imposition fixture", default);
        var commands = new CampaignService(store, new Codec(), TimeProvider.System);
        var state = await State(store, campaign);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"))).IsSuccess);
        var imposition = VoxLearningTests.Definition("fixture-imposition") with
        {
            Category = ManifestationCategory.Expansion,
            VoxGrade = null,
            Origin = new(EntityKind.Character, TechniqueId: "fixture-tech"),
            Access = new([], RequiresKnowledge: false, Eligible: true, Known: true),
            Activation = new(ActivationKind.Active, ActionCost: "movement"),
            Duration = new(Unit: "manual"),
            ManualOnly = true
        };
        // Uma técnica precisa de dono: quem tem a Imposição é este personagem, não os NPCs gerados.
        state = await State(store, campaign);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.CreateCharacter, Name: "Dono"))).IsSuccess);
        var owner = Assert.Single((await State(store, campaign)).Characters).Id;
        foreach (var change in new AssetChange[]
        {
            new(AssetAction.SaveSoul, Soul: new("fixture-soul", "Alma QA", owner)),
            new(AssetAction.SaveTechnique, Technique: new("fixture-tech", "Técnica QA", "Fixture", "", "")),
            new(AssetAction.AssignTechnique, TechniqueId: "fixture-tech", SoulId: "fixture-soul"),
            new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [imposition]))
        })
        {
            state = await State(store, campaign);
            var applied = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                AssetChange: change with { Reason = "Fixture" }));
            Assert.True(applied.IsSuccess, applied.Error);
        }
        state = await State(store, campaign);
        Assert.Contains(state.Assets!.Catalog!.Manifestations!, d => d.Category == ManifestationCategory.Expansion);
        GenerationQuickReviewRow[] review = [new(0, false, true, false, "NPC A"), new(1, false, true, false, "NPC B")];
        var draft = Guid.NewGuid();
        var saved = await new GenerationQuickDrafts(new GenerationDraftService(store)).Save(campaign, gm, new(draft, 0, GenerationQuickPreview.Version,
            GenerationSeed.CurrentAlgorithmVersion, new(state.Revision, "42", 2, 4, 1, 10000, .25m), review, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var request = new GenerationStarterRequest(saved.Value!.DraftRevision, state.Revision, review);
        var service = new GenerationStarterConfirmation(store, TimeProvider.System);
        Assert.False((await service.Prepare(campaign, gm, draft,
            request with { InitialVox = [new(imposition.Id, imposition.Version)] })).IsSuccess);
        var prepared = await service.Prepare(campaign, gm, draft, request);
        Assert.True(prepared.IsSuccess, prepared.Error);
        var confirmed = await service.Confirm(campaign, gm, draft, new(Guid.NewGuid(), prepared.Value!.Seal, request));
        Assert.True(confirmed.IsSuccess, confirmed.Error);
        var after = await State(store, campaign);
        var npcs = after.Characters.Where(c => c.Id != owner).ToArray();
        Assert.Equal(2, npcs.Length);
        Assert.All(npcs, npc =>
        {
            Assert.False(TechniqueOriginRules.CanUse(after.Assets!, imposition, npc.Id));
            Assert.NotNull(npc.Sheet!.Resources);
            Assert.Null(npc.Sheet.Resources!.Imposition);
            Assert.DoesNotContain(npc.Sheet.Resources.Policies ?? [], policy => policy.ManifestationId == imposition.Id);
            Assert.DoesNotContain(npc.Sheet.VoxKnowledge?.Learned ?? [], pin => pin.Id == imposition.Id);
        });
        Assert.True(TechniqueOriginRules.CanUse(after.Assets!, imposition, owner));
        Assert.Empty(after.Assets!.Instances ?? []);
        Assert.Single(after.Assets.Catalog!.Manifestations!, d => d.Category == ManifestationCategory.Expansion);
    }

    private static async Task ConfirmAtLevel(int level, bool genetic = false, string? originPreset = null, bool equipment = false, bool assisted = false, bool vox = false, bool capacities = false, bool innate = false, bool relic = false)
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var store = new CampaignStore(db);
        var gm = await User(db);
        var player = await User(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Starter fixture", default);
        var state = await State(store, campaign);
        var commands = new CampaignService(store, new Codec(), TimeProvider.System);
        var invite = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.CreateInvite, Email: player.Email));
        Assert.True(invite.IsSuccess, invite.Error);
        var accept = await commands.Execute(campaign, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.Value!.ProtectedInviteCode));
        Assert.True(accept.IsSuccess, accept.Error);
        state = await State(store, campaign);
        var installed = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"));
        Assert.True(installed.IsSuccess, installed.Error);
        state = await State(store, campaign);
        if (equipment)
        {
            var imported = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                AssetChange: new(AssetAction.ImportCatalog, Catalog: new(Items:
                [new("fixture-pack", "1", "Equipamento privado de teste", ItemKind.Tool, "Fixture", true,
                    AssetVisibility.MasterOnly, WeightKg: 1, MaximumIntegrity: 20),
                 new("fixture-sword", "1", "Espada de teste", ItemKind.Weapon, "Fixture", true,
                     WeightKg: 1, MaximumIntegrity: 20, Weapon: new("swords", [new(1, 6)], [AttributeKind.Strength], 1, 1)),
                 new("fixture-shield", "1", "Escudo de teste", ItemKind.Shield, "Fixture", true,
                     WeightKg: 1, MaximumIntegrity: 20, Defense: new("shield", 0, 2, 0, 0))]), Reason: "Fixture")));
            Assert.True(imported.IsSuccess, imported.Error);
            state = await State(store, campaign);
        }
        var voxDefinition = VoxLearningTests.Definition("fixture-initial-vox") with
        {
            Access = new([], MasteryId: "vox", Eligible: true),
            Activation = new(ActivationKind.Active, ActionCost: "main", Recitation: "Fixture")
        };
        var highVox = VoxLearningTests.Definition("fixture-high-vox", grade: 9);
        if (vox)
        {
            var imported = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                AssetChange: new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [voxDefinition, highVox]), Reason: "Fixture")));
            Assert.True(imported.IsSuccess, imported.Error);
            state = await State(store, campaign);
        }
        if (relic)
        {
            foreach (var change in new AssetChange[]
            {
                new(AssetAction.SaveSoul, Soul: new("relic-soul", "Alma QA")),
                new(AssetAction.SaveTechnique, Technique: new("relic-tech", "Técnica QA", "Fixture", "", "")),
                new(AssetAction.AssignTechnique, TechniqueId: "relic-tech", SoulId: "relic-soul"),
                new(AssetAction.SaveRelic, Relic: new("fixture-relic", "Relíquia QA", "relic-soul", "", "", "", "Original", 30, 100))
            })
            {
                var applied = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                    AssetChange: change with { Reason = "Fixture" }));
                Assert.True(applied.IsSuccess, applied.Error);
                state = await State(store, campaign);
            }
        }
        var playerBefore = JsonSerializer.Serialize(AccessPolicy.Project(state, player.Id));
        var recipe = new GenerationQuickRequest(state.Revision, "42", 2, level, 1, 10000, .25m,
            Genetics: genetic ? new([new(.5m, 1), new(2, 1)], new(500, 1500)) : null, OriginPreset: originPreset,
            Limits: genetic ? new([new(AttributeKind.Speed, Maximum: 3)], [new("medicine", Excluded: true)]) : null);
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC A", "private A"), new(1, false, true, false, "NPC B")];
        var draft = Guid.NewGuid();
        var saved = await new GenerationQuickDrafts(new GenerationDraftService(store)).Save(campaign, gm,
            new(draft, 0, GenerationQuickPreview.Version, Dualidade.Rules.Generation.GenerationSeed.CurrentAlgorithmVersion, recipe, review, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var request = new GenerationStarterRequest(saved.Value!.DraftRevision, state.Revision, review,
            assisted ? [new("fixture-pack", "1", EquipmentPlacement.Carried), new("fixture-sword", "1", EquipmentPlacement.PrimaryHand),
                new("fixture-shield", "1", EquipmentPlacement.ShieldHand)] : equipment ? [new("fixture-pack", "1", EquipmentPlacement.Carried)] : null,
            AssistedEquipment: assisted, InitialVox: vox ? [new(voxDefinition.Id, voxDefinition.Version)] : null,
            InitialAcceptanceCapacities: capacities ? [new("QA fixa", "Fixture narrativa", 500), new("QA variável", "Fixture narrativa", VariableReference: true)] : null,
            InitialInnates: innate ? [new(0, "Inata A", "Conceito A", "Descrição A", "Limite A"), new(1, "Inata B", "Conceito B")] : null,
            InitialRelics: relic ? [new(0, "fixture-relic", "Forma A", true, "Consentimento QA")] : null);
        var service = new GenerationStarterConfirmation(store, TimeProvider.System);
        Assert.Equal("not_found", (await service.Prepare(campaign, player, draft, request)).Error);
        var prepared = await service.Prepare(campaign, gm, draft, request);
        if (originPreset == "pure-demon" && !innate)
        {
            Assert.Equal("generation_innate_invalid_plan", prepared.Error);
            Assert.Empty((await State(store, campaign)).Characters);
            return;
        }
        Assert.True(prepared.IsSuccess, prepared.Error);
        // D09-137: cada concessão digitada aparece na explicação, com o nome dela, e nenhuma aparece sem ter sido digitada.
        var explained = await service.Explain(campaign, gm, draft, new(prepared.Value!.Seal, request));
        Assert.True(explained.IsSuccess, explained.Error);
        Assert.All(explained.Value!.Candidates, row =>
        {
            string[] expected = [.. innate ? new[] { row.Slot == 0 ? "Inata A" : "Inata B" } : [], .. relic && row.Slot == 0 ? new[] { "Relíquia QA" } : [], .. capacities ? new[] { "QA fixa", "QA variável" } : []];
            Assert.Equal(expected, (row.Grants ?? []).Select(item => item.Name));
        });
        if (originPreset?.EndsWith("-unawareness", StringComparison.Ordinal) == true)
        {
            Assert.Equal("generation_vox_access_unavailable", (await service.Prepare(campaign, gm, draft,
                request with { InitialVox = [new("unavailable", "1")] })).Error);
            Assert.Equal("invalid_acceptance_capacities", (await service.Prepare(campaign, gm, draft,
                request with { InitialAcceptanceCapacities = [new("QA", "Fixture", 1)] })).Error);
            Assert.Empty((await State(store, campaign)).Characters);
        }
        if (innate)
        {
            Assert.All(prepared.Value!.Candidates, row => Assert.Equal(request.InitialInnates!.Single(i => i.Slot == row.Slot), row.InitialInnate));
            Assert.Equal("generation_innate_invalid_plan", (await service.Prepare(campaign, gm, draft,
                request with { InitialInnates = null })).Error);
            Assert.Equal("generation_innate_invalid_plan", (await service.Prepare(campaign, gm, draft,
                request with { InitialInnates = [new(0, "A", "A"), new(0, "B", "B")] })).Error);
            Assert.Equal("generation_innate_invalid_plan", (await service.Prepare(campaign, gm, draft,
                request with { InitialInnates = [new(0, "A", ""), new(1, "B", "B")] })).Error);
            if (originPreset == "pure-demon")
                Assert.Equal("generation_vox_access_unavailable", (await service.Prepare(campaign, gm, draft,
                    request with { InitialVox = [new("unavailable", "1")] })).Error);
            Assert.Empty((await State(store, campaign)).Assets?.Techniques ?? []);
        }
        else if (originPreset is null)
        {
            Assert.Equal("generation_innate_invalid_plan", (await service.Prepare(campaign, gm, draft,
                request with { InitialInnates = [new(0, "A", "A"), new(1, "B", "B")] })).Error);
        }
        if (capacities)
        {
            Assert.All(prepared.Value!.Candidates, row => Assert.Equal(request.InitialAcceptanceCapacities!, row.InitialAcceptanceCapacities!));
            Assert.Equal("invalid_acceptance_capacities", (await service.Prepare(campaign, gm, draft,
                request with { InitialAcceptanceCapacities = [new("Excesso", "Fixture", 501)] })).Error);
            Assert.Equal("invalid_acceptance_capacities", (await service.Prepare(campaign, gm, draft,
                request with { InitialAcceptanceCapacities = [new("QA", "Fixture", 1), new("qa", "Fixture", 2)] })).Error);
        }
        else if (originPreset is null)
        {
            Assert.Equal("invalid_acceptance_capacities", (await service.Prepare(campaign, gm, draft,
                request with { InitialAcceptanceCapacities = [new("QA", "Fixture", 1)] })).Error);
        }
        Assert.All(prepared.Value!.Candidates, row =>
        {
            if (genetic)
            {
                Assert.Equal(saved.Value!.Preview.Candidates.Single(c => c.Slot == row.Slot).Genetics, row.Genetics);
                Assert.Equal(row.Genetics!.AttributeBudget, row.Spent.Attributes);
            }
            Assert.Equal(4 * level, row.Spent.Talents);
            Assert.Equal(4 * level, row.Talents.Length);
            var ids = row.Talents.Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
            Assert.Equal(4 * level, ids.Count);
            Assert.All(row.Talents, t => Assert.Contains(Dualidade.Rules.ReviewedStarterTalents.Definitions(), d => d.Id == t.Id && d.Version == t.Version));
            if (ids.Contains("MB02") || ids.Contains("MB03")) Assert.Contains("MB01", ids);
            foreach (var definition in Dualidade.Rules.ReviewedStarterTalents.Definitions().Where(d => ids.Contains(d.Id)))
                Assert.All(definition.Prerequisites, required => Assert.Contains(required, ids));
            if (level == 6) Assert.Equal(new Dualidade.Rules.PassiveCombatBonuses(2, 2, 2, 2), row.Bonuses);
        });
        Assert.Empty((await State(store, campaign)).Characters);
        if (equipment)
        {
            Assert.All(prepared.Value!.Candidates, row =>
            {
                Assert.NotNull(row.Equipment);
                Assert.InRange(row.Equipment!.WeightKg, 1m, assisted ? 3m : 1m);
                Assert.Contains(row.Equipment!.Items, item => item.ModelId == "fixture-pack");
            });
            Assert.Empty((await State(store, campaign)).Assets?.Items ?? []);
            var invalid = request with { Equipment = [new("fixture-pack", "missing", EquipmentPlacement.Carried)] };
            Assert.Equal("generation_equipment_model_unavailable", (await service.Prepare(campaign, gm, draft, invalid)).Error);
            Assert.Empty((await State(store, campaign)).Characters);
        }
        if (vox)
        {
            Assert.All(prepared.Value!.Candidates, row =>
            {
                Assert.NotNull(row.Vox);
                Assert.Equal(new DefinitionPin(voxDefinition.Id, voxDefinition.Version), Assert.Single(row.Vox!.Knowledge.Learned));
            });
            Assert.Equal("vox_definition_unavailable", (await service.Prepare(campaign, gm, draft,
                request with { InitialVox = [new(voxDefinition.Id, "missing")] })).Error);
            Assert.Equal("vox_learning_intelligence_insufficient", (await service.Prepare(campaign, gm, draft,
                request with { InitialVox = [new(voxDefinition.Id, voxDefinition.Version), new(highVox.Id, highVox.Version)] })).Error);
            // D09-072: o pedido chega ao sorteio. Profundidade favorece quem continua outro talento; amplitude, quem não depende de nenhum.
            var continued = (await State(store, campaign)).TalentCatalog!.Where(talent => talent.Prerequisites.Length > 0).Select(talent => talent.Id).ToHashSet(StringComparer.Ordinal);
            var (deep, broad) = ((await service.Prepare(campaign, gm, draft, request with { TalentDepth = 100 })).Value!, (await service.Prepare(campaign, gm, draft, request with { TalentDepth = -100 })).Value!);
            Assert.All(deep.Candidates.Zip(broad.Candidates), pair => Assert.True(Continued(pair.First) > Continued(pair.Second)));
            double Continued(GenerationStarterRow row) => row.TalentPlan!.Chances.Where(item => continued.Contains(item.Id)).Sum(item => item.Chance);
            // D09-108: com chance, cada NPC sabe tudo ou nada, a ficha é a mesma nos dois casos, e Vox inválido é recusado até de quem não saiu.
            var sometimes = Enumerable.Range(1, 99).Select(percent => service.Prepare(campaign, gm, draft, request with { VoxPercent = percent }).Result.Value!).ToArray();
            Assert.Equal([0, 1, 2], sometimes.Select(item => item.Candidates.Count(row => row.Vox is not null)).Distinct());
            Assert.All(sometimes, item => Assert.All(item.Candidates, row => Assert.Equal(JsonSerializer.Serialize(prepared.Value!.Candidates[row.Slot] with { Vox = row.Vox }), JsonSerializer.Serialize(row))));
            Assert.Equal("vox_definition_unavailable", (await service.Prepare(campaign, gm, draft, request with { InitialVox = [new(voxDefinition.Id, "missing")], VoxPercent = .0001m })).Error);
            foreach (var bad in new[] { request with { VoxPercent = 0 }, request with { VoxPercent = 101 }, request with { InitialVox = null, VoxPercent = 5 } })
                Assert.Equal("generation_vox_percent_invalid", (await service.Prepare(campaign, gm, draft, bad)).Error);
            var assistedRequest = request with
            {
                InitialVox = [new(voxDefinition.Id, voxDefinition.Version), new(highVox.Id, highVox.Version)],
                AssistedVoxLimit = 2,
                AssistedVoxPolicy = "only-payable"
            };
            var assistedPreview = await service.Prepare(campaign, gm, draft, assistedRequest);
            Assert.True(assistedPreview.IsSuccess, assistedPreview.Error);
            Assert.All(assistedPreview.Value!.Candidates, row =>
            {
                Assert.Equal(new DefinitionPin(voxDefinition.Id, voxDefinition.Version), Assert.Single(row.Vox!.Knowledge.Learned));
                Assert.Equal(new DefinitionPin(highVox.Id, highVox.Version), Assert.Single(row.Vox!.Assisted!.IntelligenceExcluded));
                Assert.Equal("payable", Assert.Single(row.Vox!.Learned).Payment.Status);
                Assert.Equal(0m, Assert.Single(row.Vox!.Learned).Payment.Cost);
                Assert.Equal(1, row.Vox!.Assisted!.InitiallyPayable);
            });
            Assert.Equal("generation_vox_invalid_plan", (await service.Prepare(campaign, gm, draft,
                assistedRequest with { InitialVox = null })).Error);
            Assert.Equal("starter_confirmation_preview_changed", (await service.Confirm(campaign, gm, draft,
                new(Guid.NewGuid(), assistedPreview.Value!.Seal, assistedRequest with { AssistedVoxLimit = 1 }))).Error);
            Assert.Equal("starter_confirmation_preview_changed", (await service.Confirm(campaign, gm, draft,
                new(Guid.NewGuid(), assistedPreview.Value!.Seal, assistedRequest with { AssistedVoxPolicy = "uniform" }))).Error);
            Assert.Equal("generation_vox_invalid_plan", (await service.Prepare(campaign, gm, draft,
                assistedRequest with { AssistedVoxLimit = null })).Error);
            Assert.Empty((await State(store, campaign)).Characters);
            var without = await service.Prepare(campaign, gm, draft, request with { InitialVox = null });
            Assert.True(without.IsSuccess, without.Error);
            foreach (var row in prepared.Value!.Candidates)
            {
                var ordinary = without.Value!.Candidates.Single(c => c.Slot == row.Slot);
                Assert.Equal(ordinary.Spent, row.Spent);
                Assert.Equal(ordinary.Hp, row.Hp);
                Assert.Equal(ordinary.Energy, row.Energy);
                Assert.Equal(ordinary.Talents, row.Talents);
            }
            Assert.Empty((await State(store, campaign)).Characters);
            Assert.Empty((await State(store, campaign)).Assets?.Items ?? []);
            request = assistedRequest;
            prepared = assistedPreview;
        }
        if (relic)
        {
            Assert.NotNull(prepared.Value!.Candidates[0].InitialRelic);
            Assert.Null(prepared.Value.Candidates[1].InitialRelic);
            var choice = request.InitialRelics![0];
            Assert.Equal("generation_relic_invalid_plan", (await service.Prepare(campaign, gm, draft,
                request with { InitialRelics = [choice with { Consent = false }] })).Error);
            Assert.Equal("generation_relic_invalid_plan", (await service.Prepare(campaign, gm, draft,
                request with { InitialRelics = [choice, choice with { Slot = 1 }] })).Error);
            Assert.Equal("generation_relic_unavailable", (await service.Prepare(campaign, gm, draft,
                request with { InitialRelics = [choice with { RelicId = "missing" }] })).Error);
            Assert.Empty((await State(store, campaign)).Assets?.Bonds ?? []);
        }
        var commit = new GenerationStarterCommit(Guid.NewGuid(), prepared.Value!.Seal, request);
        if (relic)
        {
            Assert.Equal("starter_confirmation_preview_changed", (await service.Confirm(campaign, gm, draft,
                commit with { Selection = request with { InitialRelics = null } })).Error);
            Assert.Empty((await State(store, campaign)).Assets?.Bonds ?? []);
        }
        if (innate)
        {
            Assert.Equal("starter_confirmation_preview_changed", (await service.Confirm(campaign, gm, draft,
                commit with { Selection = request with { InitialInnates = [request.InitialInnates![0] with { Concept = "Alterado" }, request.InitialInnates![1]] } })).Error);
            Assert.Empty((await State(store, campaign)).Assets?.Techniques ?? []);
        }
        if (capacities)
        {
            Assert.Equal("starter_confirmation_preview_changed", (await service.Confirm(campaign, gm, draft,
                commit with { Selection = request with { InitialAcceptanceCapacities = null } })).Error);
            Assert.Empty((await State(store, campaign)).Characters);
        }
        if (vox)
        {
            Assert.Equal("starter_confirmation_preview_changed", (await service.Confirm(campaign, gm, draft,
                commit with { Selection = request with { InitialVox = null, AssistedVoxLimit = null, AssistedVoxPolicy = null } })).Error);
            Assert.Empty((await State(store, campaign)).Characters);
        }
        Assert.Equal("starter_confirmation_preview_changed", (await service.Confirm(campaign, gm, draft, commit with { Seal = new string('A', 64) })).Error);
        Assert.Empty((await State(store, campaign)).Characters);
        if (equipment)
        {
            Assert.Equal("starter_confirmation_preview_changed", (await service.Confirm(campaign, gm, draft,
                commit with { Selection = request with { Equipment = null, AssistedEquipment = false } })).Error);
            Assert.Empty((await State(store, campaign)).Assets?.Items ?? []);
        }
        var attempts = await Task.WhenAll(service.Confirm(campaign, gm, draft, commit), service.Confirm(campaign, gm, draft, commit));
        Assert.All(attempts, attempt => Assert.True(attempt.IsSuccess, attempt.Error));
        Assert.Equal(JsonSerializer.Serialize(attempts[0].Value), JsonSerializer.Serialize(attempts[1].Value));
        var after = await State(store, campaign);
        Assert.Equal(state.Revision + 1, after.Revision);
        if (equipment)
        {
            var items = after.Assets!.Items!;
            var expectedCount = prepared.Value!.Candidates.Sum(row => row.Equipment!.Items.Length);
            Assert.Equal(expectedCount, items.Length);
            Assert.Equal(expectedCount, items.Select(i => i.Id).Distinct().Count());
            Assert.All(after.Characters, ch =>
            {
                var expected = prepared.Value!.Candidates.Single(row => row.Name == ch.Name).Equipment!.Items;
                var actual = items.Where(i => i.OwnerCharacterId == ch.Id).ToArray();
                Assert.Equal(expected.Length, actual.Length);
                Assert.Equal(expected.Select(i => i.ModelId).Order(), actual.Select(i => i.ModelId).Order());
                var copy = Assert.Single(actual, i => i.ModelId == "fixture-pack");
                Assert.Equal("fixture-pack", copy.ModelId);
                Assert.Equal(20m, copy.Integrity);
                Assert.Equal("mochila", copy.Position);
            });
            Assert.Equal(expectedCount, after.Assets!.History!.Count(h => h.CommandId == commit.CommandId && h.Action == "CreateItem"));
        }
        Assert.Equal(2, after.Characters.Count);
        Assert.Equal("private A", after.Characters.Single(ch => ch.Name == "NPC A").GmNotes);
        Assert.All(after.Characters, ch =>
        {
            Assert.False(ch.CampaignVisible);
            Assert.NotNull(ch.Sheet);
            var traits = saved.Value!.Preview.Candidates[ch.Name == "NPC A" ? 0 : 1].Genetics;
            if (genetic)
            {
                Assert.Equal(traits!.Potential, ch.Sheet!.Secrets.Potential);
                Assert.Equal(traits!.EnergyStock, ch.Sheet!.Secrets.EnergyStock!.Value);
            }
            Assert.Equal(new SheetSpent(Dualidade.Rules.SheetRules.Budget(level, traits?.Potential ?? 1).Attributes, 18 + 3 * (level - 1), level + 1, 4 * level), Dualidade.Rules.SheetRules.Spent(ch.Sheet!));
            Assert.False(ch.Sheet!.AllocationPending);
            if (vox)
                Assert.Equal(new DefinitionPin(voxDefinition.Id, voxDefinition.Version), Assert.Single(ch.Sheet!.VoxKnowledge!.Learned));
            if (innate)
            {
                var sheet = ch.Sheet!;
                var assets = after.Assets!;
                var expected = request.InitialInnates!.Single(i => i.Slot == (ch.Name == "NPC A" ? 0 : 1));
                Assert.Equal(originPreset == "pure-demon" ? RacialOrigin.PureDemon : RacialOrigin.PureGoddess, sheet.RacialIdentity!.Origin);
                Assert.Equal(CharacterClass.Supernatural, Dualidade.Rules.SheetRules.Class(sheet));
                Assert.Equal(6, Dualidade.Rules.SheetRules.Cap(sheet));
                Assert.Equal(new ManagedTechniqueAccess(true, false), sheet.ManagedAccess);
                Assert.Null(sheet.AscensionUsage);
                var soul = Assert.Single(assets.Souls!, s => s.CharacterId == ch.Id);
                var ownership = Assert.Single(assets.Ownership!, o => o.SoulId == soul.Id);
                var technique = Assert.Single(assets.Techniques!, t => t.Id == ownership.TechniqueId);
                Assert.Equal(expected.Name, technique.Name);
                Assert.Equal(expected.Concept, technique.Concept);
                Assert.Equal(expected.Description, technique.Description);
                Assert.Equal(expected.Limitations, technique.Limitations);
                Assert.Equal(AssetVisibility.MasterOnly, technique.Visibility);
                Assert.True(Dualidade.Rules.AssetEngine.TechniqueAccess(assets, technique.Id, ch.Id));
                Assert.DoesNotContain(assets.Catalog?.Manifestations ?? [], d => d.Origin.TechniqueId == technique.Id);
                Assert.DoesNotContain(assets.Instances ?? [], i => i.CasterId == ch.Id);
            }
            else if (originPreset is not null)
            {
                var sheet = ch.Sheet!;
                Assert.Equal(RacialOrigin.Hybrid, sheet.RacialIdentity!.Origin);
                Assert.Equal(originPreset.Contains("demonic", StringComparison.Ordinal) ? RacialEnergyNature.Demonic : RacialEnergyNature.Divine, sheet.RacialIdentity.Nature);
                var stage = originPreset.EndsWith("unawareness", StringComparison.Ordinal) ? HybridStage.Unawareness
                    : originPreset.EndsWith("conflict", StringComparison.Ordinal) ? HybridStage.Conflict
                    : originPreset.EndsWith("coexistence", StringComparison.Ordinal) ? HybridStage.Coexistence
                    : originPreset.EndsWith("acceptance-empty", StringComparison.Ordinal) ? HybridStage.Acceptance : HybridStage.Assimilation;
                Assert.Equal(stage, sheet.RacialIdentity.Stage);
                Assert.Null(sheet.AscensionRound);
                Assert.Null(sheet.AssimilationHistory);
                if (capacities)
                    Assert.Equal(request.InitialAcceptanceCapacities!, sheet.AcceptanceCapacities!);
                else if (stage is HybridStage.Acceptance or HybridStage.Assimilation)
                    Assert.Empty(sheet.AcceptanceCapacities!);
                else
                    Assert.Null(sheet.AcceptanceCapacities);
                if (stage == HybridStage.Assimilation)
                {
                    Assert.Null(sheet.ConventionalAscensionActive);
                    Assert.Null(sheet.AscensionUsage);
                    Assert.Equal(Dualidade.Rules.AscensionBudgetKind.Unlimited, Dualidade.Rules.AscensionBudgetRules.Describe(sheet).Kind);
                    var access = Dualidade.Rules.RacialAccessRules.Inspect(sheet);
                    Assert.Equal(sheet.RacialIdentity.Nature == RacialEnergyNature.Demonic
                        ? Dualidade.Rules.RacialForm.AssimilatedDemonic : Dualidade.Rules.RacialForm.AssimilatedDivine, access.Form);
                    Assert.Equal(Dualidade.Rules.RacialEligibility.Eligible, access.Vox);
                    Assert.Equal(Dualidade.Rules.RacialEligibility.Ineligible, access.SolarWeakness);
                    Assert.Equal(Dualidade.Rules.RacialEligibility.Ineligible, access.CursedCorrosionWeakness);
                }
                else if (stage == HybridStage.Unawareness)
                {
                    Assert.Null(sheet.ConventionalAscensionActive);
                    Assert.Null(sheet.AscensionUsage);
                    Assert.Null(sheet.VoxKnowledge);
                    Assert.Equal(Dualidade.Rules.AscensionBudgetKind.Manual, Dualidade.Rules.AscensionBudgetRules.Describe(sheet).Kind);
                    var access = Dualidade.Rules.RacialAccessRules.Inspect(sheet);
                    Assert.Equal(Dualidade.Rules.RacialForm.Unknown, access.Form);
                    Assert.Equal(Dualidade.Rules.RacialEligibility.Unknown, access.Vox);
                    Assert.Equal(Dualidade.Rules.RacialEligibility.Unknown, access.DemonicEnergy);
                    Assert.Equal(Dualidade.Rules.RacialEligibility.Unknown, access.DivineEnergy);
                    Assert.Equal(Dualidade.Rules.RacialEligibility.Ineligible, Dualidade.Rules.RacialEligibilityRules.InstinctiveResurgence(sheet));
                }
                else
                {
                    Assert.False(sheet.ConventionalAscensionActive);
                    Assert.Equal(new AscensionUsage(0), sheet.AscensionUsage);
                    if (stage == HybridStage.Acceptance)
                        Assert.Equal(10, Dualidade.Rules.AscensionBudgetRules.Describe(sheet).RemainingRounds);
                }
                var bound = relic && ch.Name == "NPC A";
                Assert.Equal(bound ? CharacterClass.Supernatural : CharacterClass.Martial, Dualidade.Rules.SheetRules.Class(sheet));
                Assert.Equal(bound, Dualidade.Rules.SheetRules.HasSupernaturalAccess(sheet));
                Assert.Equal("Humano", sheet.Profile.ApparentRace);
            }
        });
        if (innate)
        {
            Assert.Equal(2, after.Assets!.Souls!.Length);
            Assert.Equal(2, after.Assets!.Techniques!.Length);
            Assert.Equal(2, after.Assets!.Ownership!.Length);
            Assert.Equal(6, after.Assets!.History!.Count(h => h.CommandId == commit.CommandId && h.Action is "SaveSoul" or "SaveTechnique" or "AssignTechnique"));
        }
        if (relic)
        {
            var a = after.Characters.Single(ch => ch.Name == "NPC A");
            var b = after.Characters.Single(ch => ch.Name == "NPC B");
            Assert.Equal(CharacterClass.Supernatural, Dualidade.Rules.SheetRules.Class(a.Sheet!));
            Assert.Equal(6, Dualidade.Rules.SheetRules.Cap(a.Sheet!));
            Assert.Equal(new ManagedTechniqueAccess(false, true), a.Sheet!.ManagedAccess);
            Assert.Equal(CharacterClass.Martial, Dualidade.Rules.SheetRules.Class(b.Sheet!));
            var bond = Assert.Single(after.Assets!.Bonds!);
            Assert.Equal(a.Id, bond.BearerId);
            Assert.True(bond.Consent);
            Assert.False(bond.Release);
            Assert.Empty(bond.ManifestationIds);
            Assert.Equal("relic-soul", Assert.Single(after.Assets!.Ownership!).SoulId);
            Assert.Equal(30m, Assert.Single(after.Assets!.Relics!).Integrity);
            Assert.True(Dualidade.Rules.AssetEngine.TechniqueAccess(after.Assets!, "relic-tech", a.Id));
            Assert.False(Dualidade.Rules.AssetEngine.TechniqueAccess(after.Assets!, "relic-tech", b.Id));
            Assert.Single(after.Assets!.History!, h => h.CommandId == commit.CommandId && h.Action == "BindRelic");
            Assert.Empty(after.Assets!.Instances ?? []);
        }
        Assert.Equal(playerBefore, JsonSerializer.Serialize(AccessPolicy.Project(after, player.Id)));
        Assert.Equal("stale_revision", (await service.Confirm(campaign, gm, draft, commit with { CommandId = Guid.NewGuid() })).Error);
        var refreshed = await new GenerationQuickDrafts(new GenerationDraftService(store)).Revalidate(campaign, gm, draft, new(request.ExpectedDraftRevision, after.Revision));
        Assert.True(refreshed.IsSuccess, refreshed.Error);
        Assert.Equal("generation_candidate_already_confirmed", (await service.Prepare(campaign, gm, draft,
            request with { ExpectedDraftRevision = refreshed.Value!.DraftRevision, ExpectedCampaignRevision = after.Revision })).Error);
        Assert.Equal(2, (await State(store, campaign)).Characters.Count);
    }

    internal sealed class Codec : IInviteCodec
    {
        public string Protect(string code) => code;
        public string Unprotect(string code) => code;
    }

    internal static Task<UserIdentity> User(NpgsqlDataSource db) =>
        new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System)
            .Provision($"draft-{Guid.NewGuid():N}@dualidade.test", "Fixture draft", "fixture_password_only_42!");

    internal static async Task<CampaignState> State(CampaignStore store, Guid campaign)
    {
        await using var tx = await store.Begin(campaign, default);
        return tx.State;
    }

    private static async Task<long> Count(NpgsqlDataSource db, string table, Guid campaign)
    {
        // Table names are constants from the tests, never external inputs.
        await using var query = db.CreateCommand($"SELECT count(*) FROM {table} WHERE campaign_id=$1");
        query.Parameters.AddWithValue(campaign);
        return (long)(await query.ExecuteScalarAsync())!;
    }

    [PostgresFact]
    public async Task PrivateDraftRevisionReplayConcurrencyAndStalenessDoNotMutateCampaign()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var player = await User(db);
        var outsider = await User(db);
        var store = new CampaignStore(db);
        var campaigns = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Draft fixture", default);
        var other = await store.Create(outsider.Id, Guid.NewGuid(), "Other fixture", default);
        var invite = await campaigns.Execute(campaign, gm, new(Guid.NewGuid(), 0, CampaignAction.CreateInvite, Email: player.Email));
        Assert.True(invite.IsSuccess, invite.Error);
        var accept = await campaigns.Execute(campaign, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.Value!.ProtectedInviteCode));
        Assert.True(accept.IsSuccess, accept.Error);
        var before = await State(store, campaign);
        var frozen = JsonSerializer.Serialize(before);
        var projected = JsonSerializer.Serialize(AccessPolicy.Project(before, player.Id));
        var events = await Count(db, "campaign_events", campaign);
        var outbox = await Count(db, "campaign_outbox", campaign);
        var service = new GenerationDraftService(store);
        var id = Guid.NewGuid();
        var input = new GenerationDraftWrite(id, 0, before.Revision, 1, "{\"private\":\"DRAFT_SECRET\"}");
        Assert.Equal("not_found", (await service.Save(campaign, player, input)).Error);
        Assert.Equal("not_found", (await service.Save(campaign, outsider, input)).Error);
        Assert.Equal("invalid_generation_draft", (await service.Save(campaign, gm, input with { SnapshotJson = "[]" })).Error);
        Assert.Equal("invalid_generation_draft", (await service.Save(campaign, gm, input with { SchemaVersion = 2 })).Error);
        var saved = await service.Save(campaign, gm, input);
        Assert.True(saved.IsSuccess, saved.Error);
        var first = saved.Value!.Document;
        Assert.Equal(1L, first.Revision);
        Assert.DoesNotContain("DRAFT_SECRET", first.ToString());
        Assert.Equal(first, (await service.Save(campaign, gm, input)).Value!.Document);
        Assert.Equal(first, (await new GenerationDraftService(new CampaignStore(db)).Read(campaign, gm, id)).Value!.Document);
        Assert.Equal("not_found", (await service.Read(campaign, player, id)).Error);
        Assert.Equal("not_found", (await service.Read(campaign, outsider, id)).Error);
        Assert.Equal("not_found", (await service.Read(other, outsider, id)).Error);
        var alternatives = await Task.WhenAll(service.Save(campaign, gm, input with { ExpectedRevision = 1, SnapshotJson = "{\"v\":2}" }),
            service.Save(campaign, gm, input with { ExpectedRevision = 1, SnapshotJson = "{\"v\":3}" }));
        Assert.Single(alternatives, result => result.IsSuccess);
        Assert.Equal("stale_generation_draft_revision", Assert.Single(alternatives, result => !result.IsSuccess).Error);
        Assert.Equal(2L, await Count(db, "generation_draft_revisions", campaign));
        Assert.Equal(frozen, JsonSerializer.Serialize(await State(store, campaign)));
        Assert.Equal(projected, JsonSerializer.Serialize(AccessPolicy.Project(await State(store, campaign), player.Id)));
        Assert.Equal(events, await Count(db, "campaign_events", campaign));
        Assert.Equal(outbox, await Count(db, "campaign_outbox", campaign));
        Assert.True((await campaigns.Execute(campaign, gm, new(Guid.NewGuid(), before.Revision, CampaignAction.RenameCampaign, Name: "Changed"))).IsSuccess);
        Assert.True((await service.Read(campaign, gm, id)).Value!.RequiresRevalidation);
        Assert.Equal("stale_revision", (await service.Save(campaign, gm, input with { ExpectedRevision = 2 })).Error);
    }

    [PostgresFact]
    public async Task ImmortalDraftReplaysPrivatelyWithoutAssetsOrConfirmation()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var outsider = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Immortal draft", default);
        var state = await State(store, campaign);
        var commands = new CampaignService(store, new Codec(), TimeProvider.System);
        var before = JsonSerializer.Serialize(state);
        var recipe = new GenerationQuickRequest(state.Revision, "42", 1, 6, 1, 10000, .25m,
            OriginPreset: "hybrid-divine-unawareness", InitialImmortals: [new(0, "Aquisição QA", "Fonte QA", 5, true)]);
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC A", "Private")];
        var id = Guid.NewGuid();
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var saved = await drafts.Save(campaign, gm, new(id, 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var first = saved.Value!;
        var plan = Assert.Single(first.Preview.ImmortalPlans!);
        Assert.Equal(Assert.Single(recipe.InitialImmortals!), plan.Choice);
        Assert.True(InitialImmortalRules.ValidPlan(plan));
        Assert.Equal(.5m, Assert.Single(first.Preview.Candidates).ProvisionalResources.Control);
        Assert.Null(first.Preview.RelicPlans);
        Assert.Null(first.Preview.FirstEchoPlans);
        Assert.Null(first.Preview.AvatarPlans);
        Assert.Null(first.Preview.ProfanePlans);
        Assert.Equal("not_found", (await drafts.Save(campaign, outsider, new(Guid.NewGuid(), 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion))).Error);
        Assert.Equal(JsonSerializer.Serialize(first), JsonSerializer.Serialize((await drafts.Read(campaign, gm, id)).Value));
        Assert.Equal("not_found", (await drafts.Read(campaign, outsider, id)).Error);
        var altered = recipe with { InitialImmortals = [plan.Choice with { AgeAtAcquisition = 6 }] };
        Assert.Equal("generation_quick_draft_revalidation_required", (await drafts.Save(campaign, gm,
            new(id, 1, GenerationQuickPreview.Version, 1, altered, review, SheetRules.MasteryBudgetVersion))).Error);
        var readiness = new GenerationQuickConfirmationReadiness(store);
        var inspected = await readiness.Inspect(campaign, gm, id, new(1, state.Revision, review));
        Assert.True(inspected.IsSuccess, inspected.Error);
        Assert.False(inspected.Value!.CanConfirm);
        Assert.DoesNotContain("generation_immortal_materialization_pending", inspected.Value.Blockers);
        var starter = new GenerationStarterConfirmation(store, TimeProvider.System);
        var selection = new GenerationStarterRequest(1, state.Revision, review);
        Assert.Equal("generation_immortal_invalid_plan", (await starter.Prepare(campaign, gm, id, selection)).Error);
        Assert.Equal("generation_immortal_invalid_plan", (await starter.Confirm(campaign, gm, id,
            new(Guid.NewGuid(), new string('A', 64), selection))).Error);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        Assert.Equal(0L, await Count(db, "generation_confirmation_receipts", campaign));
        Assert.Equal(0L, await Count(db, "generation_confirmed_candidates", campaign));

        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.RenameCampaign, Name: "Renamed"))).IsSuccess);
        state = await State(store, campaign);
        var changed = JsonSerializer.Serialize(state);
        var copy = await drafts.PrepareRevisionCopy(campaign, gm, id, 1, state.Revision);
        Assert.True(copy.IsSuccess, copy.Error);
        Assert.Equal(JsonSerializer.Serialize(first.Preview with { CampaignRevision = state.Revision }), JsonSerializer.Serialize(copy.Value!.Preview));
        var refreshed = await drafts.Revalidate(campaign, gm, id, new(1, state.Revision));
        Assert.True(refreshed.IsSuccess, refreshed.Error);
        Assert.Equal(2L, refreshed.Value!.DraftRevision);
        Assert.Equal(plan, Assert.Single(refreshed.Value!.Preview.ImmortalPlans!));
        Assert.Equal(changed, JsonSerializer.Serialize(await State(store, campaign)));
        Assert.Equal(2L, await Count(db, "generation_draft_revisions", campaign));
    }

    [PostgresFact]
    public Task InitialDeficitsSurviveTheDraftAndConfirmationWithoutInventingAnEvent() => ConfirmInitialDeficits();

    [PostgresFact]
    public Task InitialDeficitsKeepTheHistoricalDetailOfAnExceptionalOrigin() => ConfirmInitialDeficits(echo: true);

    [PostgresFact]
    public Task InitialDeficitsLeaveAHistoricalImmortalityUntouched() => ConfirmInitialDeficits(immortal: true);

    private static async Task ConfirmInitialDeficits(bool echo = false, bool immortal = false)
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Initial deficits", default);
        var commands = new CampaignService(store, new Codec(), TimeProvider.System);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), (await State(store, campaign)).Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"))).IsSuccess);
        var state = await State(store, campaign);
        InitialImmortal[]? immortals = immortal ? [new(0, "Momento A", "Fonte A", 5, true), new(1, "Momento B", "Fonte B", 15, true)] : null;
        InitialNarrativeInnate[]? innates = immortal ? [new(0, "Inata A", "Conceito A"), new(1, "Inata B", "Conceito B")] : null;
        var command = Guid.NewGuid();
        var recipe = new GenerationQuickRequest(state.Revision, "42", 2, 2, 1, 10000, .25m,
            InitialFirstEchoes: echo ? [new(new(0, "Eco QA", "Fonte QA")), new(new(1, "Eco QA", "Fonte QA"))] : null, InitialImmortals: immortals);
        GenerationQuickReviewRow[] whole = [new(0, false, true, false, "NPC A", "Private"), new(1, false, true, false, "NPC B", "Private")];
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var starter = new GenerationStarterConfirmation(store, TimeProvider.System);
        var id = Guid.NewGuid();
        var sent = recipe;
        Task<Result<GenerationQuickDraftResult>> Save(long revision, GenerationQuickReviewRow[] review) =>
            drafts.Save(campaign, gm, new(id, revision, GenerationQuickPreview.Version, 1, sent, review, SheetRules.MasteryBudgetVersion));
        GenerationStarterRequest Select(long revision, GenerationQuickReviewRow[] review) =>
            new(revision, state.Revision, review, InitialFirstEchoes: recipe.InitialFirstEchoes, InitialInnates: innates,
                InitialImmortals: immortals, ImmortalCommand: immortal ? command : null);
        GenerationQuickReviewRow[] With(GenerationQuickInitialState? initial) => [whole[0] with { InitialState = initial }, whole[1]];

        var first = await Save(0, whole);
        Assert.True(first.IsSuccess, first.Error);
        Assert.DoesNotContain("InitialState", JsonSerializer.Serialize(first.Value));
        var full = await starter.Prepare(campaign, gm, id, Select(1, whole));
        Assert.True(full.IsSuccess, full.Error);
        Assert.DoesNotContain("InitialState", JsonSerializer.Serialize(full.Value));
        var (hp, energy) = (full.Value!.Candidates[0].Hp!.Value, full.Value.Candidates[0].Energy!.Value);

        // Sem fonte, zero, negativo ou vazio não têm leitura: nada é salvo.
        GenerationQuickInitialState[] invalid =
        [
            new(), new(new(1, "")), new(new(1, " Fonte")), new(new(0, "Fonte")), new(Energy: new(-1, "Fonte")), new(new(1.00001m, "Fonte")),
            new(new(1, "Fonte"), new(1, "a\nb")), new(new(1, null!)), new(new(1, new string('a', 301)))
        ];
        foreach (var bad in invalid)
            Assert.Equal("invalid_generation_initial_deficit", (await Save(1, With(bad))).Error);

        // HP 0 ou além do máximo da ficha integral é recusado sem cortar o pedido. Energy pode chegar a zero, não abaixo.
        var revision = 1L;
        foreach (var (state0, error) in new (GenerationQuickInitialState, string?)[]
        {
            (new(new(hp, "Fonte")), "initial_hp_deficit_exceeds_maximum"), (new(new(hp + 1, "Fonte")), "initial_hp_deficit_exceeds_maximum"),
            (new(Energy: new(energy + 1, "Fonte")), "initial_energy_deficit_exceeds_reserve"), (new(Energy: new(energy, "Fonte")), null)
        })
        {
            var review = With(state0);
            Assert.True((await Save(revision, review)).IsSuccess);
            Assert.Equal(error, (await starter.Prepare(campaign, gm, id, Select(++revision, review))).Error);
        }

        // D09-116: a porcentagem que resta é resolvida sobre os máximos da ficha integral, sem reduzi-los.
        foreach (var bad in new GenerationQuickInitialState[]
        {
            new(HpShare: new(0, "Fonte")), new(HpShare: new(101, "Fonte")), new(HpShare: new(10.001m, "Fonte")), new(HpShare: new(10, "")),
            new(EnergyShare: new(-1, "Fonte")), new(new(1, "Fonte"), HpShare: new(50, "Fonte")), new(Energy: new(1, "Fonte"), EnergyShare: new(50, "Fonte"))
        })
            Assert.Equal("invalid_generation_initial_deficit", (await Save(revision, With(bad))).Error);
        foreach (var (hpShare, energyShare) in new (decimal, decimal)[] { (65, 60), (30, 50), (10, 10), (100, 100), (33.33m, 0) })
        {
            var review = With(new(HpShare: new(hpShare, "Preset"), EnergyShare: new(energyShare, "Preset")));
            Assert.True((await Save(revision, review)).IsSuccess);
            var ready = await starter.Prepare(campaign, gm, id, Select(++revision, review));
            Assert.True(ready.IsSuccess, ready.Error);
            var row = ready.Value!.Candidates[0];
            decimal Left(decimal maximum, decimal share) => decimal.Round(maximum * share / 100, 0, MidpointRounding.AwayFromZero);
            InitialResourceDeficit? Missing(decimal maximum, decimal share) => Left(maximum, share) == maximum ? null : new(maximum - Left(maximum, share), "Preset");
            Assert.Equal((Left(hp, hpShare), Left(energy, energyShare)), (row.Hp, row.Energy));
            Assert.Equal(new GenerationStarterDeficits(Missing(hp, hpShare), Missing(energy, energyShare)), row.InitialDeficits);
            Assert.Equal(full.Value.Candidates[1], ready.Value.Candidates[1] with { Talents = full.Value.Candidates[1].Talents }, (a, b) => JsonSerializer.Serialize(a) == JsonSerializer.Serialize(b));
        }
        // Porcentagem tão pequena que o arredondamento zeraria o HP: recusada, não corrigida para 1.
        var nearly = With(new(HpShare: new(0.01m, "Preset")));
        Assert.True((await Save(revision, nearly)).IsSuccess);
        Assert.Equal("initial_hp_deficit_exceeds_maximum", (await starter.Prepare(campaign, gm, id, Select(++revision, nearly))).Error);

        var chosen = With(new(new(3.5m, "Emboscada na estrada, por decisão do mestre"), new(20, "Marcha forçada")));
        Assert.True((await Save(revision++, chosen)).IsSuccess);
        Assert.Equal(chosen, (await drafts.Read(campaign, gm, id)).Value!.Review);
        Assert.Equal(JsonSerializer.Serialize(first.Value!.Preview), JsonSerializer.Serialize((await drafts.Read(campaign, gm, id)).Value!.Preview));
        Assert.Equal("generation_quick_readiness_unsaved_review", (await starter.Prepare(campaign, gm, id, Select(revision, whole))).Error);
        Assert.True((await new GenerationQuickConfirmationReadiness(store).Inspect(campaign, gm, id, new(revision, state.Revision, chosen))).IsSuccess);

        // A campanha anda: copiar e revalidar mantêm o que o mestre escreveu.
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.RenameCampaign, Name: "Renamed"))).IsSuccess);
        state = await State(store, campaign);
        Assert.Equal(chosen, (await drafts.PrepareRevisionCopy(campaign, gm, id, revision, state.Revision)).Value!.Review);
        var refreshed = await drafts.Revalidate(campaign, gm, id, new(revision, state.Revision));
        Assert.True(refreshed.IsSuccess, refreshed.Error);
        Assert.Equal(chosen, refreshed.Value!.Review);
        revision = refreshed.Value.DraftRevision;

        var selection = Select(revision, chosen);
        var prepared = await starter.Prepare(campaign, gm, id, selection);
        Assert.True(prepared.IsSuccess, prepared.Error);
        Assert.Equal((hp - 3.5m, energy - 20), (prepared.Value!.Candidates[0].Hp!.Value, prepared.Value.Candidates[0].Energy!.Value));
        Assert.Equal(chosen[0].InitialState, prepared.Value.Candidates[0].InitialState);
        // O outro candidato não muda em nada.
        Assert.Equal(JsonSerializer.Serialize(full.Value.Candidates[1]), JsonSerializer.Serialize(prepared.Value.Candidates[1]));

        var before = await State(store, campaign);
        var commit = new GenerationStarterCommit(command, prepared.Value.Seal, selection);
        var confirmed = await starter.Confirm(campaign, gm, id, commit);
        Assert.True(confirmed.IsSuccess, confirmed.Error);
        Assert.Equal(JsonSerializer.Serialize(confirmed.Value), JsonSerializer.Serialize((await starter.Confirm(campaign, gm, id, commit)).Value));
        var after = await State(store, campaign);
        var sheets = confirmed.Value!.Characters.Select(entry => after.Characters.Single(character => character.Id == entry.CharacterId).Sheet!).ToArray();
        var hurt = sheets[0];
        Assert.Equal((hp - 3.5m, energy - 20), (hurt.CurrentHp!.Value, hurt.CurrentEnergy!.Value));
        Assert.Equal(hp, SheetRules.HpMaximum(hurt));
        // Só um déficit sem autor nem causa anatômica: sem lesão, parcela, sobrecarga, ação gasta, cura, descanso ou relógio.
        Assert.Equal(3.5m, hurt.Resources!.Health!.UnattributedDeficit);
        Assert.Empty(hurt.Resources.Health.Injuries!);
        Assert.Empty(hurt.Resources.Health.Parcels!);
        Assert.Equal(JsonSerializer.Serialize(sheets[1].Resources), JsonSerializer.Serialize(hurt.Resources with
        { Health = hurt.Resources.Health with { UnattributedDeficit = 0, LastMaximum = sheets[1].Resources!.Health!.LastMaximum } }));
        Assert.Equal(0, sheets[1].Resources!.Health!.UnattributedDeficit);
        Assert.Equal(JsonSerializer.Serialize(before.Timeline), JsonSerializer.Serialize(after.Timeline));
        Assert.Equal(before.Audit.Count + 1, after.Audit.Count);

        // A fonte fica no registro da confirmação, junto do detalhe histórico quando ele existe.
        var detail = JsonNode.Parse(after.Audit[^1].Detail!)!;
        var deficit = Assert.Single(detail["InitialDeficits"]!.AsArray())!;
        Assert.Equal(confirmed.Value.Characters[0].CharacterId, deficit["CharacterId"]!.GetValue<Guid>());
        Assert.Equal("Emboscada na estrada, por decisão do mestre", deficit["Hp"]!["Source"]!.GetValue<string>());
        Assert.Equal(20m, deficit["Energy"]!["Amount"]!.GetValue<decimal>());
        Assert.Equal(echo || immortal ? 2 : null, detail["Historical"]?.AsArray().Count);

        // A consulta do mestre devolve só o déficit, mesmo quando a confirmação também registrou Eco ou Imortalidade.
        var origin = (await store.InitialDeficits(campaign, gm.Id, confirmed.Value.Characters[0].CharacterId, default))!.Value!;
        Assert.Equal((chosen[0].InitialState!.Hp, chosen[0].InitialState!.Energy), (origin.Record!.Hp, origin.Record.Energy));
        Assert.DoesNotMatch("Historical|Eco QA|Momento", JsonSerializer.Serialize(origin));
        Assert.Null((await store.InitialDeficits(campaign, gm.Id, confirmed.Value.Characters[1].CharacterId, default))!.Value!.Record);

        // O déficit não toca na Imortalidade, no coração nem na regeneração: o ferido difere do outro só pela própria história.
        if (immortals is null) { Assert.All(sheets, sheet => Assert.Null(sheet.Immortality)); return; }
        foreach (var (sheet, choice, entry) in sheets.Zip(immortals, detail["Historical"]!.AsArray()))
        {
            var acquisition = new ImmortalAcquisition(command, choice.Moment, choice.Source, choice.AgeAtAcquisition, true);
            Assert.Equal(new ImmortalityState(acquisition, ImmortalHeartState.IntactInBody, ImmortalSurvival.HeartDependent,
                ImmortalRegeneration.HeartDependent, true), sheet.Immortality);
            Assert.Equal(acquisition, entry!["HistoricalImmortality"].Deserialize<ImmortalAcquisition>());
        }
    }

    [PostgresFact]
    public async Task FirstEchoDraftReplaysPrivatelyWithoutReservationOrConfirmation()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var outsider = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "First Echo draft", default);
        var state = await State(store, campaign);
        var commands = new CampaignService(store, new Codec(), TimeProvider.System);
        foreach (var change in new AssetChange[]
        {
            new(AssetAction.SaveSoul, Soul: new("relic-soul", "Alma QA")),
            new(AssetAction.SaveTechnique, Technique: new("relic-tech", "Técnica QA", "Fixture", "", "")),
            new(AssetAction.AssignTechnique, TechniqueId: "relic-tech", SoulId: "relic-soul"),
            new(AssetAction.SaveRelic, Relic: new("fixture-relic", "Relíquia QA", "relic-soul", "", "", "", "Original", 30, 100))
        })
        {
            var applied = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                AssetChange: change with { Reason = "Fixture" }));
            Assert.True(applied.IsSuccess, applied.Error);
            state = await State(store, campaign);
        }
        var before = JsonSerializer.Serialize(state);
        var recipe = new GenerationQuickRequest(state.Revision, "42", 1, 6, 1, 10000, .25m,
            InitialFirstEchoes: [new(new(0, "Eco histórico QA", "Fonte QA"),
                new(0, "fixture-relic", "Forma A", true, "Consentimento QA"))]);
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC A", "Private")];
        var id = Guid.NewGuid();
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var saved = await drafts.Save(campaign, gm, new(id, 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var first = saved.Value!;
        Assert.Single(first.Preview.FirstEchoPlans!);
        Assert.Null(first.Preview.RelicPlans);
        Assert.Equal(.8m, Assert.Single(first.Preview.Candidates).ProvisionalResources.Control);
        Assert.Null(first.Preview.AvatarPlans);
        Assert.Null(first.Preview.ProfanePlans);
        Assert.Equal("not_found", (await drafts.Save(campaign, outsider, new(Guid.NewGuid(), 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion))).Error);
        Assert.Equal(JsonSerializer.Serialize(first), JsonSerializer.Serialize((await drafts.Read(campaign, gm, id)).Value));
        Assert.Equal("not_found", (await drafts.Read(campaign, outsider, id)).Error);
        var readiness = new GenerationQuickConfirmationReadiness(store);
        var inspected = await readiness.Inspect(campaign, gm, id, new(1, state.Revision, review));
        Assert.True(inspected.IsSuccess, inspected.Error);
        Assert.False(inspected.Value!.CanConfirm);
        Assert.DoesNotContain("generation_first_echo_materialization_pending", inspected.Value.Blockers);
        var starter = new GenerationStarterConfirmation(store, TimeProvider.System);
        var selection = new GenerationStarterRequest(1, state.Revision, review);
        Assert.Equal("generation_first_echo_invalid_plan", (await starter.Prepare(campaign, gm, id, selection)).Error);
        Assert.Equal("generation_first_echo_invalid_plan", (await starter.Confirm(campaign, gm, id,
            new(Guid.NewGuid(), new string('A', 64), selection))).Error);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        Assert.Equal(0L, await Count(db, "generation_confirmation_receipts", campaign));
        Assert.Equal(0L, await Count(db, "generation_confirmed_candidates", campaign));

        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.RenameCampaign, Name: "Renamed"))).IsSuccess);
        state = await State(store, campaign);
        var copy = await drafts.PrepareRevisionCopy(campaign, gm, id, 1, state.Revision);
        Assert.True(copy.IsSuccess, copy.Error);
        Assert.Equal(JsonSerializer.Serialize(first.Preview with { CampaignRevision = state.Revision }), JsonSerializer.Serialize(copy.Value!.Preview));
        var refreshed = await drafts.Revalidate(campaign, gm, id, new(1, state.Revision));
        Assert.True(refreshed.IsSuccess, refreshed.Error);
        Assert.Equal(2L, refreshed.Value!.DraftRevision);
        var relic = Assert.Single(state.Assets!.Relics!);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
            AssetChange: new(AssetAction.SaveRelic, Relic: relic with { Name = "Relíquia alterada", Overlays = null }, Reason: "Fixture")))).IsSuccess);
        state = await State(store, campaign);
        var changed = JsonSerializer.Serialize(state);
        Assert.Equal("generation_quick_draft_content_changed", (await drafts.Revalidate(campaign, gm, id, new(2, state.Revision))).Error);
        Assert.Equal("generation_quick_draft_content_changed", (await drafts.PrepareRevisionCopy(campaign, gm, id, 2, state.Revision)).Error);
        Assert.Equal(changed, JsonSerializer.Serialize(await State(store, campaign)));
        Assert.Equal(2L, await Count(db, "generation_draft_revisions", campaign));
        Assert.Empty(state.Assets!.Bonds ?? []);
    }

    [PostgresFact]
    public async Task AvatarDraftReplaysPrivatelyWithoutReservationOrConfirmation()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var outsider = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Avatar draft", default);
        var state = await State(store, campaign);
        var commands = new CampaignService(store, new Codec(), TimeProvider.System);
        foreach (var change in new AssetChange[]
        {
            new(AssetAction.SaveSoul, Soul: new("relic-soul", "Alma QA")),
            new(AssetAction.SaveTechnique, Technique: new("relic-tech", "Técnica QA", "Fixture", "", "")),
            new(AssetAction.AssignTechnique, TechniqueId: "relic-tech", SoulId: "relic-soul"),
            new(AssetAction.SaveRelic, Relic: new("fixture-relic", "Relíquia QA", "relic-soul", "", "", "", "Original", 30, 100))
        })
        {
            var applied = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                AssetChange: change with { Reason = "Fixture" }));
            Assert.True(applied.IsSuccess, applied.Error);
            state = await State(store, campaign);
        }
        var before = JsonSerializer.Serialize(state);
        var recipe = new GenerationQuickRequest(state.Revision, "42", 1, 10, 1, 10000, .25m,
            InitialAvatars: [new(new(0, "Nascimento QA", "Fonte QA"),
                new(0, "fixture-relic", "Forma A", true, "Consentimento QA"))]);
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC A", "Private")];
        var id = Guid.NewGuid();
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var saved = await drafts.Save(campaign, gm, new(id, 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var first = saved.Value!;
        Assert.Single(first.Preview.AvatarPlans!);
        Assert.Null(first.Preview.RelicPlans);
        Assert.Equal("not_found", (await drafts.Save(campaign, outsider, new(Guid.NewGuid(), 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion))).Error);
        Assert.Equal(JsonSerializer.Serialize(first), JsonSerializer.Serialize((await drafts.Read(campaign, gm, id)).Value));
        Assert.Equal("not_found", (await drafts.Read(campaign, outsider, id)).Error);
        var readiness = new GenerationQuickConfirmationReadiness(store);
        var inspected = await readiness.Inspect(campaign, gm, id, new(1, state.Revision, review));
        Assert.True(inspected.IsSuccess, inspected.Error);
        Assert.False(inspected.Value!.CanConfirm);
        Assert.Contains("generation_avatar_materialization_pending", inspected.Value.Blockers);
        var starter = new GenerationStarterConfirmation(store, TimeProvider.System);
        var selection = new GenerationStarterRequest(1, state.Revision, review);
        Assert.Equal("generation_avatar_materialization_pending", (await starter.Prepare(campaign, gm, id, selection)).Error);
        Assert.Equal("generation_avatar_materialization_pending", (await starter.Confirm(campaign, gm, id,
            new(Guid.NewGuid(), new string('A', 64), selection))).Error);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        Assert.Equal(0L, await Count(db, "generation_confirmation_receipts", campaign));
        Assert.Equal(0L, await Count(db, "generation_confirmed_candidates", campaign));

        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.RenameCampaign, Name: "Renamed"))).IsSuccess);
        state = await State(store, campaign);
        var copy = await drafts.PrepareRevisionCopy(campaign, gm, id, 1, state.Revision);
        Assert.True(copy.IsSuccess, copy.Error);
        Assert.Equal(JsonSerializer.Serialize(first.Preview with { CampaignRevision = state.Revision }), JsonSerializer.Serialize(copy.Value!.Preview));
        var refreshed = await drafts.Revalidate(campaign, gm, id, new(1, state.Revision));
        Assert.True(refreshed.IsSuccess, refreshed.Error);
        Assert.Equal(2L, refreshed.Value!.DraftRevision);
        var relic = Assert.Single(state.Assets!.Relics!);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
            AssetChange: new(AssetAction.SaveRelic, Relic: relic with { Name = "Relíquia alterada", Overlays = null }, Reason: "Fixture")))).IsSuccess);
        state = await State(store, campaign);
        var changed = JsonSerializer.Serialize(state);
        Assert.Equal("generation_quick_draft_content_changed", (await drafts.Revalidate(campaign, gm, id, new(2, state.Revision))).Error);
        Assert.Equal("generation_quick_draft_content_changed", (await drafts.PrepareRevisionCopy(campaign, gm, id, 2, state.Revision)).Error);
        Assert.Equal(changed, JsonSerializer.Serialize(await State(store, campaign)));
        Assert.Equal(2L, await Count(db, "generation_draft_revisions", campaign));
        Assert.Empty(state.Assets!.Bonds ?? []);
    }

    [PostgresFact]
    public async Task ProfaneDraftReplaysPrivatelyWithoutReservationOrExplicitConfirmationPlan()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var outsider = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Profane draft", default);
        var state = await State(store, campaign);
        var commands = new CampaignService(store, new Codec(), TimeProvider.System);
        foreach (var change in new AssetChange[]
        {
            new(AssetAction.SaveSoul, Soul: new("relic-soul", "Alma QA")),
            new(AssetAction.SaveTechnique, Technique: new("relic-tech", "Técnica QA", "Fixture", "", "")),
            new(AssetAction.AssignTechnique, TechniqueId: "relic-tech", SoulId: "relic-soul"),
            new(AssetAction.SaveRelic, Relic: new("fixture-relic", "Relíquia QA", "relic-soul", "", "", "", "Original", 30, 100))
        })
        {
            var applied = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                AssetChange: change with { Reason = "Fixture" }));
            Assert.True(applied.IsSuccess, applied.Error);
            state = await State(store, campaign);
        }
        var before = JsonSerializer.Serialize(state);
        var recipe = new GenerationQuickRequest(state.Revision, "42", 1, 6, 1, 10000, .25m,
            OriginPreset: "profane-authored", InitialProfanes: [new(0, "Transformação QA", new(0, "Inata QA", "Conceito QA"),
                new(0, "fixture-relic", "Forma A", true, "Consentimento QA"))]);
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC A", "Private")];
        var id = Guid.NewGuid();
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var saved = await drafts.Save(campaign, gm, new(id, 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var first = saved.Value!;
        Assert.Single(first.Preview.ProfanePlans!);
        Assert.Null(first.Preview.RelicPlans);
        Assert.Equal("not_found", (await drafts.Save(campaign, outsider, new(Guid.NewGuid(), 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion))).Error);
        Assert.Equal(JsonSerializer.Serialize(first), JsonSerializer.Serialize((await drafts.Read(campaign, gm, id)).Value));
        Assert.Equal("not_found", (await drafts.Read(campaign, outsider, id)).Error);
        var readiness = new GenerationQuickConfirmationReadiness(store);
        var inspected = await readiness.Inspect(campaign, gm, id, new(1, state.Revision, review));
        Assert.True(inspected.IsSuccess, inspected.Error);
        Assert.False(inspected.Value!.CanConfirm);
        Assert.Contains("talent_generation_evidence_unavailable", inspected.Value.Blockers);
        var starter = new GenerationStarterConfirmation(store, TimeProvider.System);
        var selection = new GenerationStarterRequest(1, state.Revision, review);
        Assert.Equal("generation_profane_invalid_plan", (await starter.Prepare(campaign, gm, id, selection)).Error);
        Assert.Equal("generation_profane_invalid_plan", (await starter.Confirm(campaign, gm, id,
            new(Guid.NewGuid(), new string('A', 64), selection))).Error);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        Assert.Equal(0L, await Count(db, "generation_confirmation_receipts", campaign));
        Assert.Equal(0L, await Count(db, "generation_confirmed_candidates", campaign));

        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.RenameCampaign, Name: "Renamed"))).IsSuccess);
        state = await State(store, campaign);
        var copy = await drafts.PrepareRevisionCopy(campaign, gm, id, 1, state.Revision);
        Assert.True(copy.IsSuccess, copy.Error);
        Assert.Equal(JsonSerializer.Serialize(first.Preview with { CampaignRevision = state.Revision }), JsonSerializer.Serialize(copy.Value!.Preview));
        var refreshed = await drafts.Revalidate(campaign, gm, id, new(1, state.Revision));
        Assert.True(refreshed.IsSuccess, refreshed.Error);
        Assert.Equal(2L, refreshed.Value!.DraftRevision);
        var relic = Assert.Single(state.Assets!.Relics!);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
            AssetChange: new(AssetAction.SaveRelic, Relic: relic with { Name = "Relíquia alterada", Overlays = null }, Reason: "Fixture")))).IsSuccess);
        state = await State(store, campaign);
        var changed = JsonSerializer.Serialize(state);
        Assert.Equal("generation_quick_draft_content_changed", (await drafts.Revalidate(campaign, gm, id, new(2, state.Revision))).Error);
        Assert.Equal("generation_quick_draft_content_changed", (await drafts.PrepareRevisionCopy(campaign, gm, id, 2, state.Revision)).Error);
        Assert.Equal(changed, JsonSerializer.Serialize(await State(store, campaign)));
        Assert.Equal(2L, await Count(db, "generation_draft_revisions", campaign));
        Assert.Empty(state.Assets!.Bonds ?? []);
    }

    [PostgresFact]
    public async Task HighRelicDraftReplaysWithoutReservationAndRejectsChangedAssetOrMissingCatalog()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var outsider = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "High relic draft", default);
        var state = await State(store, campaign);
        var commands = new CampaignService(store, new Codec(), TimeProvider.System);
        foreach (var change in new AssetChange[]
        {
            new(AssetAction.SaveSoul, Soul: new("relic-soul", "Alma QA")),
            new(AssetAction.SaveTechnique, Technique: new("relic-tech", "Técnica QA", "Fixture", "", "")),
            new(AssetAction.AssignTechnique, TechniqueId: "relic-tech", SoulId: "relic-soul"),
            new(AssetAction.SaveRelic, Relic: new("fixture-relic", "Relíquia QA", "relic-soul", "", "", "", "Original", 30, 100))
        })
        {
            var applied = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                AssetChange: change with { Reason = "Fixture" }));
            Assert.True(applied.IsSuccess, applied.Error);
            state = await State(store, campaign);
        }
        var before = JsonSerializer.Serialize(state);
        var recipe = new GenerationQuickRequest(state.Revision, "42", 1, 6, 1, 10000, .25m,
            OriginPreset: "hybrid-divine-unawareness", InitialRelics: [new(0, "fixture-relic", "Forma A", true, "Consentimento QA")]);
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC A", "Private")];
        var id = Guid.NewGuid();
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var saved = await drafts.Save(campaign, gm, new(id, 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var first = saved.Value!;
        Assert.Single(first.Preview.RelicPlans!);
        Assert.Equal(JsonSerializer.Serialize(first), JsonSerializer.Serialize((await drafts.Read(campaign, gm, id)).Value));
        Assert.Equal("not_found", (await drafts.Read(campaign, outsider, id)).Error);
        var readiness = new GenerationQuickConfirmationReadiness(store);
        var inspected = await readiness.Inspect(campaign, gm, id, new(1, state.Revision, review));
        Assert.True(inspected.IsSuccess, inspected.Error);
        Assert.False(inspected.Value!.CanConfirm);
        Assert.Contains("partial_preview", inspected.Value.Blockers);
        var starter = new GenerationStarterConfirmation(store, TimeProvider.System);
        var selection = new GenerationStarterRequest(1, state.Revision, review, InitialRelics: recipe.InitialRelics);
        Assert.Equal("starter_catalog_not_ready", (await starter.Prepare(campaign, gm, id, selection)).Error);
        Assert.Equal("starter_catalog_not_ready", (await starter.Confirm(campaign, gm, id,
            new(Guid.NewGuid(), new string('A', 64), selection))).Error);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        Assert.Equal(0L, await Count(db, "generation_confirmation_receipts", campaign));
        Assert.Equal(0L, await Count(db, "generation_confirmed_candidates", campaign));

        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.RenameCampaign, Name: "Renamed"))).IsSuccess);
        state = await State(store, campaign);
        var copy = await drafts.PrepareRevisionCopy(campaign, gm, id, 1, state.Revision);
        Assert.True(copy.IsSuccess, copy.Error);
        Assert.Equal(JsonSerializer.Serialize(first.Preview with { CampaignRevision = state.Revision }), JsonSerializer.Serialize(copy.Value!.Preview));
        var refreshed = await drafts.Revalidate(campaign, gm, id, new(1, state.Revision));
        Assert.True(refreshed.IsSuccess, refreshed.Error);
        Assert.Equal(2L, refreshed.Value!.DraftRevision);
        var relic = Assert.Single(state.Assets!.Relics!);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
            AssetChange: new(AssetAction.SaveRelic, Relic: relic with { Name = "Relíquia alterada", Overlays = null }, Reason: "Fixture")))).IsSuccess);
        state = await State(store, campaign);
        var changed = JsonSerializer.Serialize(state);
        Assert.Equal("generation_quick_draft_content_changed", (await drafts.Revalidate(campaign, gm, id, new(2, state.Revision))).Error);
        Assert.Equal("generation_quick_draft_content_changed", (await drafts.PrepareRevisionCopy(campaign, gm, id, 2, state.Revision)).Error);
        Assert.Equal(changed, JsonSerializer.Serialize(await State(store, campaign)));
        Assert.Equal(2L, await Count(db, "generation_draft_revisions", campaign));
        Assert.Empty(state.Assets!.Bonds ?? []);
    }

    [PostgresFact]
    public Task HighRelicHumanLevelFiveConfirmsAtomically() => ConfirmHighRelic(5, null);

    [PostgresFact]
    public Task HighRelicUnawareLevelSixConfirmsAtomically() => ConfirmHighRelic(6, "hybrid-divine-unawareness");

    [PostgresFact]
    public Task HighRelicAssimilatedLevelSixConfirmsAtomically() => ConfirmHighRelic(6, "hybrid-demonic-assimilation-empty");

    private static async Task ConfirmHighRelic(int level, string? origin)
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "High relic draft", default);
        var state = await State(store, campaign);
        var commands = new CampaignService(store, new Codec(), TimeProvider.System);
        foreach (var change in new AssetChange[]
        {
            new(AssetAction.SaveSoul, Soul: new("relic-soul", "Alma QA")),
            new(AssetAction.SaveTechnique, Technique: new("relic-tech", "Técnica QA", "Fixture", "", "")),
            new(AssetAction.AssignTechnique, TechniqueId: "relic-tech", SoulId: "relic-soul"),
            new(AssetAction.SaveRelic, Relic: new("fixture-relic", "Relíquia QA", "relic-soul", "", "", "", "Original", 30, 100))
        })
        {
            var applied = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                AssetChange: change with { Reason = "Fixture" }));
            Assert.True(applied.IsSuccess, applied.Error);
            state = await State(store, campaign);
        }
        var installed = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"));
        Assert.True(installed.IsSuccess, installed.Error);
        state = await State(store, campaign);
        var choice = new InitialCandidateRelic(0, "fixture-relic", "Forma A", true, "Consentimento QA");
        var recipe = new GenerationQuickRequest(state.Revision, "42", 1, level, 1, 10000, .25m,
            OriginPreset: origin, InitialRelics: [choice]);
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC A", "Private")];
        var draft = Guid.NewGuid();
        var saved = await new GenerationQuickDrafts(new GenerationDraftService(store)).Save(campaign, gm,
            new(draft, 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var before = JsonSerializer.Serialize(state);
        var service = new GenerationStarterConfirmation(store, TimeProvider.System);
        var request = new GenerationStarterRequest(1, state.Revision, review, InitialRelics: [choice]);
        Assert.Equal("generation_relic_invalid_plan", (await service.Prepare(campaign, gm, draft,
            request with { InitialRelics = null })).Error);
        Assert.Equal("generation_relic_invalid_plan", (await service.Prepare(campaign, gm, draft,
            request with { InitialRelics = [choice with { PersonalizedForm = "Changed" }] })).Error);
        var prepared = await service.Prepare(campaign, gm, draft, request);
        Assert.True(prepared.IsSuccess, prepared.Error);
        var row = Assert.Single(prepared.Value!.Candidates);
        Assert.Equal(Assert.Single(saved.Value!.Preview.RelicPlans!), row.InitialRelic);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        var commit = new GenerationStarterCommit(Guid.NewGuid(), prepared.Value!.Seal, request);
        Assert.Equal("starter_confirmation_preview_changed", (await service.Confirm(campaign, gm, draft,
            commit with { Seal = new string('A', 64) })).Error);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        var attempts = await Task.WhenAll(service.Confirm(campaign, gm, draft, commit), service.Confirm(campaign, gm, draft, commit));
        Assert.All(attempts, result => Assert.True(result.IsSuccess, result.Error));
        Assert.Equal(JsonSerializer.Serialize(attempts[0].Value), JsonSerializer.Serialize(attempts[1].Value));
        var after = await State(store, campaign);
        Assert.Equal(state.Revision + 1, after.Revision);
        var character = Assert.Single(after.Characters);
        Assert.False(character.CampaignVisible);
        var sheet = character.Sheet!;
        Assert.Equal(level, sheet.Level);
        Assert.Equal(new ManagedTechniqueAccess(false, true), sheet.ManagedAccess);
        Assert.Equal(CharacterClass.Supernatural, Dualidade.Rules.SheetRules.Class(sheet));
        Assert.Equal(6, Dualidade.Rules.SheetRules.Cap(sheet));
        var budget = Dualidade.Rules.SheetRules.Budget(level, 1);
        Assert.Equal(new SheetSpent(budget.Attributes, budget.Skills, budget.Masteries, budget.Talents), Dualidade.Rules.SheetRules.Spent(sheet));
        Assert.Equal(row.Hp, sheet.CurrentHp);
        Assert.Equal(row.Energy, sheet.CurrentEnergy);
        Assert.Null(sheet.VoxKnowledge);
        Assert.Null(sheet.AscensionUsage);
        Assert.Equal(origin is null ? RacialOrigin.Human : RacialOrigin.Hybrid, sheet.RacialIdentity!.Origin);
        if (origin is not null)
            Assert.Equal(origin.Contains("unawareness", StringComparison.Ordinal) ? HybridStage.Unawareness : HybridStage.Assimilation, sheet.RacialIdentity.Stage);
        var assets = after.Assets!;
        Assert.Single(assets.Bonds!);
        Assert.True(Dualidade.Rules.AssetEngine.TechniqueAccess(assets, "relic-tech", character.Id));
        Assert.Equal(JsonSerializer.Serialize(state.Assets!.Ownership), JsonSerializer.Serialize(assets.Ownership));
        Assert.Equal(JsonSerializer.Serialize(state.Assets!.Souls), JsonSerializer.Serialize(assets.Souls));
        Assert.Equal(1L, await Count(db, "generation_confirmation_receipts", campaign));
        Assert.Equal(1L, await Count(db, "generation_confirmed_candidates", campaign));
    }

    [PostgresFact]
    public Task HighRelicBatchPreservesUnconfirmedSlot() => HighRelicBatchContinuation("confirm");

    [PostgresFact]
    public Task HighRelicBatchRejectsChangedRemainingRelic() => HighRelicBatchContinuation("change");

    [PostgresFact]
    public Task HighRelicBatchRejectsRemainingRelicOccupiedByAnotherDraft() => HighRelicBatchContinuation("occupy");

    private static async Task HighRelicBatchContinuation(string scenario)
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "High relic batch", default);
        var state = await State(store, campaign);
        var commands = new CampaignService(store, new Codec(), TimeProvider.System);
        foreach (var suffix in new[] { "a", "b" })
        {
            foreach (var change in new AssetChange[]
            {
                new(AssetAction.SaveSoul, Soul: new($"soul-{suffix}", $"Alma {suffix}")),
                new(AssetAction.SaveTechnique, Technique: new($"tech-{suffix}", $"Técnica {suffix}", "Fixture", "", "")),
                new(AssetAction.AssignTechnique, TechniqueId: $"tech-{suffix}", SoulId: $"soul-{suffix}"),
                new(AssetAction.SaveRelic, Relic: new($"relic-{suffix}", $"Relíquia {suffix}", $"soul-{suffix}", "", "", "", "Original", 30, 100))
            })
            {
                var applied = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                    AssetChange: change with { Reason = "Fixture" }));
                Assert.True(applied.IsSuccess, applied.Error);
                state = await State(store, campaign);
            }
        }
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"))).IsSuccess);
        state = await State(store, campaign);
        var a = new InitialCandidateRelic(0, "relic-a", "Forma A", true, "Consentimento QA");
        var b = new InitialCandidateRelic(1, "relic-b", "Forma B", true, "Consentimento QA");
        var recipe = new GenerationQuickRequest(state.Revision, "42", 2, 5, 1, 10000, .25m, InitialRelics: [a, b]);
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC A"), new(1, true, false, false, "NPC B")];
        var draft = Guid.NewGuid();
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var starter = new GenerationStarterConfirmation(store, TimeProvider.System);
        var save = new GenerationQuickDraftRequest(draft, 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion);
        var saved = await drafts.Save(campaign, gm, save);
        Assert.True(saved.IsSuccess, saved.Error);
        var first = new GenerationStarterRequest(1, state.Revision, review, InitialRelics: [a]);
        var preparedA = await starter.Prepare(campaign, gm, draft, first);
        Assert.True(preparedA.IsSuccess, preparedA.Error);
        var commitA = new GenerationStarterCommit(Guid.NewGuid(), preparedA.Value!.Seal, first);
        var confirmedA = await starter.Confirm(campaign, gm, draft, commitA);
        Assert.True(confirmedA.IsSuccess, confirmedA.Error);
        state = await State(store, campaign);
        Assert.Single(state.Characters);
        Assert.Equal("relic-a", Assert.Single(state.Assets!.Bonds!).RelicId);
        Assert.Equal("generation_relic_unavailable", GenerationQuickPreview.Build(state, gm.Id, recipe with { ExpectedRevision = state.Revision }).Error);
        Assert.Equal("generation_candidate_already_confirmed", (await drafts.PrepareRevisionCopy(campaign, gm, draft, 1, state.Revision)).Error);
        var refreshed = await drafts.Revalidate(campaign, gm, draft, new(1, state.Revision));
        Assert.True(refreshed.IsSuccess, refreshed.Error);
        Assert.Equal(JsonSerializer.Serialize(saved.Value!.Preview with { CampaignRevision = state.Revision }), JsonSerializer.Serialize(refreshed.Value!.Preview));
        Assert.Equal("generation_candidate_already_confirmed", (await starter.Prepare(campaign, gm, draft,
            first with { ExpectedDraftRevision = 2, ExpectedCampaignRevision = state.Revision })).Error);
        var both = review.Select(row => row with { Selected = true }).ToArray();
        save = save with { ExpectedDraftRevision = 2, Recipe = recipe with { ExpectedRevision = state.Revision }, Review = both };
        Assert.True((await drafts.Save(campaign, gm, save)).IsSuccess);
        var mixed = new GenerationStarterRequest(3, state.Revision, both, InitialRelics: [a, b]);
        Assert.Equal("generation_candidate_already_confirmed", (await starter.Prepare(campaign, gm, draft, mixed)).Error);
        Assert.Equal("generation_candidate_already_confirmed", (await starter.Confirm(campaign, gm, draft,
            new(Guid.NewGuid(), new string('A', 64), mixed))).Error);
        Assert.Equal(1L, await Count(db, "generation_confirmed_candidates", campaign));
        review = review.Select(row => row with { Selected = row.Slot == 1 }).ToArray();
        save = save with { ExpectedDraftRevision = 3, Review = review };
        var savedB = await drafts.Save(campaign, gm, save);
        Assert.True(savedB.IsSuccess, savedB.Error);
        var requestB = new GenerationStarterRequest(4, state.Revision, review, InitialRelics: [b]);
        var inspected = await new GenerationQuickConfirmationReadiness(store).Inspect(campaign, gm, draft, new(4, state.Revision, review));
        Assert.True(inspected.IsSuccess, inspected.Error);
        Assert.Equal(1, Assert.Single(inspected.Value!.Selected).Slot);
        var preparedB = await starter.Prepare(campaign, gm, draft, requestB);
        Assert.True(preparedB.IsSuccess, preparedB.Error);
        Assert.Equal(1, Assert.Single(preparedB.Value!.Candidates).Slot);
        if (scenario == "change")
        {
            var relic = state.Assets!.Relics!.Single(r => r.Id == b.RelicId);
            Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                AssetChange: new(AssetAction.SaveRelic, Relic: relic with { Name = "Alterada", Overlays = null }, Reason: "Fixture")))).IsSuccess);
        }
        else if (scenario == "occupy")
        {
            var other = Guid.NewGuid();
            var otherChoice = b with { Slot = 0 };
            GenerationQuickReviewRow[] otherReview = [new(0, false, true, false, "Outro NPC")];
            var otherRecipe = recipe with { ExpectedRevision = state.Revision, Quantity = 1, InitialRelics = [otherChoice] };
            Assert.True((await drafts.Save(campaign, gm, new(other, 0, GenerationQuickPreview.Version, 1, otherRecipe, otherReview, SheetRules.MasteryBudgetVersion))).IsSuccess);
            var otherRequest = new GenerationStarterRequest(1, state.Revision, otherReview, InitialRelics: [otherChoice]);
            var otherPrepared = await starter.Prepare(campaign, gm, other, otherRequest);
            Assert.True(otherPrepared.IsSuccess, otherPrepared.Error);
            Assert.True((await starter.Confirm(campaign, gm, other, new(Guid.NewGuid(), otherPrepared.Value!.Seal, otherRequest))).IsSuccess);
        }
        else
        {
            var before = JsonSerializer.Serialize(await State(store, campaign));
            Assert.Equal(JsonSerializer.Serialize(state), before);
            var confirmedB = await starter.Confirm(campaign, gm, draft, new(Guid.NewGuid(), preparedB.Value!.Seal, requestB));
            Assert.True(confirmedB.IsSuccess, confirmedB.Error);
            var after = await State(store, campaign);
            Assert.Equal(2, after.Characters.Count);
            Assert.Equal(2, after.Assets!.Bonds!.Length);
            Assert.Equal(after.Characters.Single(ch => ch.Name == "NPC B").Id, after.Assets!.Bonds!.Single(bond => bond.RelicId == b.RelicId).BearerId);
            Assert.Equal(2L, await Count(db, "generation_confirmed_candidates", campaign));
            Assert.Equal(2L, await Count(db, "generation_confirmation_receipts", campaign));
            Assert.Equal(JsonSerializer.Serialize(confirmedA.Value), JsonSerializer.Serialize((await starter.Confirm(campaign, gm, draft, commitA)).Value));
            Assert.Equal(JsonSerializer.Serialize(after), JsonSerializer.Serialize(await State(store, campaign)));
            return;
        }
        state = await State(store, campaign);
        var unchanged = JsonSerializer.Serialize(state);
        Assert.Equal(scenario == "change" ? "generation_quick_draft_content_changed" : "generation_relic_unavailable",
            (await drafts.Revalidate(campaign, gm, draft, new(4, state.Revision))).Error);
        Assert.Equal("stale_revision", (await starter.Confirm(campaign, gm, draft, new(Guid.NewGuid(), preparedB.Value!.Seal, requestB))).Error);
        Assert.Equal(unchanged, JsonSerializer.Serialize(await State(store, campaign)));
        Assert.Equal(4L, (await drafts.Read(campaign, gm, draft)).Value!.DraftRevision);
        Assert.DoesNotContain(state.Characters, ch => ch.Name == "NPC B");
    }

    [PostgresFact]
    public Task HighRelicBatchIsolatesChangedUnconsumedSlot() => HighRelicBatchIsolation(false);

    [PostgresFact]
    public Task HighRelicBatchIsolatesOccupiedUnconsumedSlot() => HighRelicBatchIsolation(true);

    private static async Task HighRelicBatchIsolation(bool occupy)
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "High relic batch", default);
        var state = await State(store, campaign);
        var commands = new CampaignService(store, new Codec(), TimeProvider.System);
        foreach (var suffix in new[] { "a", "b", "c" })
        {
            foreach (var change in new AssetChange[]
            {
                new(AssetAction.SaveSoul, Soul: new($"soul-{suffix}", $"Alma {suffix}")),
                new(AssetAction.SaveTechnique, Technique: new($"tech-{suffix}", $"Técnica {suffix}", "Fixture", "", "")),
                new(AssetAction.AssignTechnique, TechniqueId: $"tech-{suffix}", SoulId: $"soul-{suffix}"),
                new(AssetAction.SaveRelic, Relic: new($"relic-{suffix}", $"Relíquia {suffix}", $"soul-{suffix}", "", "", "", "Original", 30, 100))
            })
            {
                var applied = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                    AssetChange: change with { Reason = "Fixture" }));
                Assert.True(applied.IsSuccess, applied.Error);
                state = await State(store, campaign);
            }
        }
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"))).IsSuccess);
        state = await State(store, campaign);
        var a = new InitialCandidateRelic(0, "relic-a", "Forma A", true, "Consentimento QA");
        var b = new InitialCandidateRelic(1, "relic-b", "Forma B", true, "Consentimento QA");
        var c = new InitialCandidateRelic(2, "relic-c", "Forma C", true, "Consentimento QA");
        var recipe = new GenerationQuickRequest(state.Revision, "42", 3, 5, 1, 10000, .25m, InitialRelics: [a, b, c]);
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC A"), new(1, true, false, false, "NPC B"), new(2, true, false, false, "NPC C")];
        var draft = Guid.NewGuid();
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var starter = new GenerationStarterConfirmation(store, TimeProvider.System);
        var save = new GenerationQuickDraftRequest(draft, 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion);
        var saved = await drafts.Save(campaign, gm, save);
        Assert.True(saved.IsSuccess, saved.Error);
        var first = new GenerationStarterRequest(1, state.Revision, review, InitialRelics: [a]);
        var preparedA = await starter.Prepare(campaign, gm, draft, first);
        Assert.True(preparedA.IsSuccess, preparedA.Error);
        Assert.True((await starter.Confirm(campaign, gm, draft, new(Guid.NewGuid(), preparedA.Value!.Seal, first))).IsSuccess);
        state = await State(store, campaign);
        if (occupy)
        {
            var other = Guid.NewGuid();
            var choice = b with { Slot = 0 };
            GenerationQuickReviewRow[] otherReview = [new(0, false, true, false, "Outro NPC")];
            var otherRecipe = recipe with { ExpectedRevision = state.Revision, Quantity = 1, InitialRelics = [choice] };
            Assert.True((await drafts.Save(campaign, gm, new(other, 0, GenerationQuickPreview.Version, 1, otherRecipe, otherReview, SheetRules.MasteryBudgetVersion))).IsSuccess);
            var otherRequest = new GenerationStarterRequest(1, state.Revision, otherReview, InitialRelics: [choice]);
            var otherPrepared = await starter.Prepare(campaign, gm, other, otherRequest);
            Assert.True(otherPrepared.IsSuccess, otherPrepared.Error);
            Assert.True((await starter.Confirm(campaign, gm, other, new(Guid.NewGuid(), otherPrepared.Value!.Seal, otherRequest))).IsSuccess);
        }
        else
        {
            var relic = state.Assets!.Relics!.Single(r => r.Id == b.RelicId);
            Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                AssetChange: new(AssetAction.SaveRelic, Relic: relic with { Name = "Alterada", Overlays = null }, Reason: "Fixture")))).IsSuccess);
        }
        state = await State(store, campaign);
        var before = JsonSerializer.Serialize(state);
        var reason = occupy ? "generation_relic_unavailable" : "generation_quick_draft_content_changed";
        var refreshed = await drafts.Revalidate(campaign, gm, draft, new(1, state.Revision));
        Assert.True(refreshed.IsSuccess, refreshed.Error);
        var failure = Assert.Single(refreshed.Value!.Preview.RelicFailures!);
        Assert.Equal(new GenerationQuickRelicFailure(1, reason), failure);
        Assert.Equal(JsonSerializer.Serialize(saved.Value!.Preview.Candidates), JsonSerializer.Serialize(refreshed.Value.Preview.Candidates));
        Assert.Equal(JsonSerializer.Serialize(saved.Value.Preview.RelicPlans), JsonSerializer.Serialize(refreshed.Value.Preview.RelicPlans));
        review = review.Select(row => row with { Selected = row.Slot != 0 }).ToArray();
        save = save with { ExpectedDraftRevision = 2, Recipe = recipe with { ExpectedRevision = state.Revision }, Review = review };
        Assert.True((await drafts.Save(campaign, gm, save)).IsSuccess);
        var inspected = await new GenerationQuickConfirmationReadiness(store).Inspect(campaign, gm, draft, new(3, state.Revision, review));
        Assert.True(inspected.IsSuccess, inspected.Error);
        Assert.Contains(reason, inspected.Value!.Selected.Single(row => row.Slot == 1).Blockers);
        Assert.DoesNotContain(reason, inspected.Value.Selected.Single(row => row.Slot == 2).Blockers);
        var mixed = new GenerationStarterRequest(3, state.Revision, review, InitialRelics: [b, c]);
        Assert.Equal(reason, (await starter.Prepare(campaign, gm, draft, mixed)).Error);
        Assert.Equal(reason, (await starter.Confirm(campaign, gm, draft, new(Guid.NewGuid(), new string('A', 64), mixed))).Error);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        review = review.Select(row => row with { Selected = row.Slot == 2 }).ToArray();
        Assert.True((await drafts.Save(campaign, gm, save with { ExpectedDraftRevision = 3, Review = review })).IsSuccess);
        var request = new GenerationStarterRequest(4, state.Revision, review, InitialRelics: [c]);
        var prepared = await starter.Prepare(campaign, gm, draft, request);
        Assert.True(prepared.IsSuccess, prepared.Error);
        Assert.Equal(2, Assert.Single(prepared.Value!.Candidates).Slot);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        Assert.True((await starter.Confirm(campaign, gm, draft, new(Guid.NewGuid(), prepared.Value.Seal, request))).IsSuccess);
        var after = await State(store, campaign);
        Assert.Contains(after.Characters, ch => ch.Name == "NPC C");
        Assert.DoesNotContain(after.Characters, ch => ch.Name == "NPC B");
        Assert.Equal(after.Characters.Single(ch => ch.Name == "NPC C").Id, after.Assets!.Bonds!.Single(bond => bond.RelicId == c.RelicId).BearerId);
        Assert.Equal(occupy ? 3L : 2L, await Count(db, "generation_confirmed_candidates", campaign));
    }

    [PostgresFact]
    public Task ProfaneLevelOneConfirmsBothAccessesAtomically() => ConfirmProfane(1);

    [PostgresFact]
    public Task ProfaneLevelSixConfirmsBothAccessesAtomically() => ConfirmProfane(6);

    private static async Task ConfirmProfane(int level)
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Profane confirmation", default);
        var state = await State(store, campaign);
        var commands = new CampaignService(store, new Codec(), TimeProvider.System);
        foreach (var change in new AssetChange[]
        {
            new(AssetAction.SaveSoul, Soul: new("relic-soul", "Alma QA")),
            new(AssetAction.SaveTechnique, Technique: new("relic-tech", "Técnica QA", "Fixture", "", "")),
            new(AssetAction.AssignTechnique, TechniqueId: "relic-tech", SoulId: "relic-soul"),
            new(AssetAction.SaveRelic, Relic: new("fixture-relic", "Relíquia QA", "relic-soul", "", "", "", "Original", 30, 100))
        })
        {
            var applied = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                AssetChange: change with { Reason = "Fixture" }));
            Assert.True(applied.IsSuccess, applied.Error);
            state = await State(store, campaign);
        }
        var installed = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"));
        Assert.True(installed.IsSuccess, installed.Error);
        state = await State(store, campaign);
        var choice = new InitialProfane(0, "Transformação QA", new(0, "Inata QA", "Conceito QA"),
            new(0, "fixture-relic", "Forma A", true, "Consentimento QA"));
        var recipe = new GenerationQuickRequest(state.Revision, "42", 1, level, 1, 10000, .25m,
            OriginPreset: "profane-authored", InitialProfanes: [choice]);
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC A", "Private")];
        var draft = Guid.NewGuid();
        var saved = await new GenerationQuickDrafts(new GenerationDraftService(store)).Save(campaign, gm,
            new(draft, 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var before = JsonSerializer.Serialize(state);
        var service = new GenerationStarterConfirmation(store, TimeProvider.System);
        var outsider = await User(db);
        var request = new GenerationStarterRequest(1, state.Revision, review, InitialProfanes: [choice]);
        Assert.Equal("generation_profane_invalid_plan", (await service.Prepare(campaign, gm, draft,
            request with { InitialProfanes = null })).Error);
        Assert.Equal("generation_profane_invalid_plan", (await service.Prepare(campaign, gm, draft,
            request with { InitialProfanes = [choice with { Innate = choice.Innate with { Concept = "Changed" } }] })).Error);
        Assert.Equal("not_found", (await service.Prepare(campaign, outsider, draft, request)).Error);
        Assert.Equal("not_found", (await service.Confirm(campaign, outsider, draft,
            new(Guid.NewGuid(), new string('A', 64), request))).Error);
        var prepared = await service.Prepare(campaign, gm, draft, request);
        Assert.True(prepared.IsSuccess, prepared.Error);
        var row = Assert.Single(prepared.Value!.Candidates);
        var storedPlan = Assert.Single(saved.Value!.Preview.ProfanePlans!);
        Assert.Equal(new InitialProfanePlan(storedPlan.Choice, storedPlan.RelicPlan), row.InitialProfane);
        Assert.Null(row.InitialInnate);
        Assert.Null(row.InitialRelic);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        var commit = new GenerationStarterCommit(Guid.NewGuid(), prepared.Value!.Seal, request);
        Assert.Equal("starter_confirmation_preview_changed", (await service.Confirm(campaign, gm, draft,
            commit with { Seal = new string('A', 64) })).Error);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        var attempts = await Task.WhenAll(service.Confirm(campaign, gm, draft, commit), service.Confirm(campaign, gm, draft, commit));
        Assert.All(attempts, result => Assert.True(result.IsSuccess, result.Error));
        Assert.Equal(JsonSerializer.Serialize(attempts[0].Value), JsonSerializer.Serialize(attempts[1].Value));
        var after = await State(store, campaign);
        Assert.Equal(state.Revision + 1, after.Revision);
        var character = Assert.Single(after.Characters);
        Assert.False(character.CampaignVisible);
        var sheet = character.Sheet!;
        Assert.Equal(level, sheet.Level);
        Assert.Equal(new ManagedTechniqueAccess(true, true), sheet.ManagedAccess);
        Assert.Equal(CharacterClass.Supernatural, Dualidade.Rules.SheetRules.Class(sheet));
        Assert.Equal(6, Dualidade.Rules.SheetRules.Cap(sheet));
        var budget = Dualidade.Rules.SheetRules.Budget(level, 1);
        Assert.Equal(new SheetSpent(budget.Attributes, budget.Skills, budget.Masteries, budget.Talents), Dualidade.Rules.SheetRules.Spent(sheet));
        Assert.Equal(row.Hp, sheet.CurrentHp);
        Assert.Equal(row.Energy, sheet.CurrentEnergy);
        Assert.Null(sheet.VoxKnowledge);
        Assert.Null(sheet.AscensionUsage);
        Assert.Equal(new RacialIdentity(RacialOrigin.Profane, null, null, choice.TransformationSource), sheet.RacialIdentity);
        var assets = after.Assets!;
        var bond = Assert.Single(assets.Bonds!);
        Assert.Equal(character.Id, bond.BearerId);
        Assert.True(Dualidade.Rules.AssetEngine.TechniqueAccess(assets, "relic-tech", character.Id));
        Assert.Contains(Assert.Single(state.Assets!.Ownership!), assets.Ownership!);
        Assert.Contains(Assert.Single(state.Assets!.Souls!), assets.Souls!);
        var soul = Assert.Single(assets.Souls!, item => item.CharacterId == character.Id);
        var ownership = Assert.Single(assets.Ownership!, item => item.SoulId == soul.Id);
        var innate = Assert.Single(assets.Techniques!, item => item.Id == ownership.TechniqueId);
        Assert.Equal(choice.Innate.Name, innate.Name);
        Assert.Equal(choice.Innate.Concept, innate.Concept);
        Assert.Equal(AssetVisibility.MasterOnly, innate.Visibility);
        Assert.Equal(2, assets.Ownership!.Length);
        Assert.Equal(4, assets.History!.Count(item => item.CommandId == commit.CommandId));
        Assert.Equal(1L, await Count(db, "generation_confirmation_receipts", campaign));
        Assert.Equal(1L, await Count(db, "generation_confirmed_candidates", campaign));
    }

    [PostgresFact]
    public Task ProfaneBatchPreservesUnconfirmedSlot() => ProfaneBatchContinuation();

    private static async Task ProfaneBatchContinuation()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Profane continuity", default);
        var state = await State(store, campaign);
        var commands = new CampaignService(store, new Codec(), TimeProvider.System);
        foreach (var suffix in new[] { "a", "b" })
        {
            foreach (var change in new AssetChange[]
            {
                new(AssetAction.SaveSoul, Soul: new($"soul-{suffix}", $"Alma {suffix}")),
                new(AssetAction.SaveTechnique, Technique: new($"tech-{suffix}", $"Técnica {suffix}", "Fixture", "", "")),
                new(AssetAction.AssignTechnique, TechniqueId: $"tech-{suffix}", SoulId: $"soul-{suffix}"),
                new(AssetAction.SaveRelic, Relic: new($"relic-{suffix}", $"Relíquia {suffix}", $"soul-{suffix}", "", "", "", "Original", 30, 100))
            })
            {
                var applied = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                    AssetChange: change with { Reason = "Fixture" }));
                Assert.True(applied.IsSuccess, applied.Error);
                state = await State(store, campaign);
            }
        }
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"))).IsSuccess);
        state = await State(store, campaign);
        var a = new InitialProfane(0, "Transformação A", new(0, "Inata A", "Conceito QA"),
            new(0, "relic-a", "Forma A", true, "Consentimento QA"));
        var b = new InitialProfane(1, "Transformação B", new(1, "Inata B", "Conceito QA"),
            new(1, "relic-b", "Forma B", true, "Consentimento QA"));
        var recipe = new GenerationQuickRequest(state.Revision, "42", 2, 5, 1, 10000, .25m, OriginPreset: "profane-authored", InitialProfanes: [a, b]);
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC A"), new(1, true, false, false, "NPC B")];
        var draft = Guid.NewGuid();
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var starter = new GenerationStarterConfirmation(store, TimeProvider.System);
        var save = new GenerationQuickDraftRequest(draft, 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion);
        var saved = await drafts.Save(campaign, gm, save);
        Assert.True(saved.IsSuccess, saved.Error);
        var first = new GenerationStarterRequest(1, state.Revision, review, InitialProfanes: [a]);
        var preparedA = await starter.Prepare(campaign, gm, draft, first);
        Assert.True(preparedA.IsSuccess, preparedA.Error);
        var commitA = new GenerationStarterCommit(Guid.NewGuid(), preparedA.Value!.Seal, first);
        var confirmedA = await starter.Confirm(campaign, gm, draft, commitA);
        Assert.True(confirmedA.IsSuccess, confirmedA.Error);
        state = await State(store, campaign);
        Assert.Single(state.Characters);
        Assert.Equal("relic-a", Assert.Single(state.Assets!.Bonds!).RelicId);
        Assert.Equal("generation_relic_unavailable", GenerationQuickPreview.Build(state, gm.Id, recipe with { ExpectedRevision = state.Revision }).Error);
        Assert.Equal("generation_candidate_already_confirmed", (await drafts.PrepareRevisionCopy(campaign, gm, draft, 1, state.Revision)).Error);
        var refreshed = await drafts.Revalidate(campaign, gm, draft, new(1, state.Revision));
        Assert.True(refreshed.IsSuccess, refreshed.Error);
        Assert.Equal(JsonSerializer.Serialize(saved.Value!.Preview with { CampaignRevision = state.Revision }), JsonSerializer.Serialize(refreshed.Value!.Preview));
        Assert.Equal("generation_candidate_already_confirmed", (await starter.Prepare(campaign, gm, draft,
            first with { ExpectedDraftRevision = 2, ExpectedCampaignRevision = state.Revision })).Error);
        var both = review.Select(row => row with { Selected = true }).ToArray();
        save = save with { ExpectedDraftRevision = 2, Recipe = recipe with { ExpectedRevision = state.Revision }, Review = both };
        Assert.True((await drafts.Save(campaign, gm, save)).IsSuccess);
        var mixed = new GenerationStarterRequest(3, state.Revision, both, InitialProfanes: [a, b]);
        Assert.Equal("generation_candidate_already_confirmed", (await starter.Prepare(campaign, gm, draft, mixed)).Error);
        Assert.Equal("generation_candidate_already_confirmed", (await starter.Confirm(campaign, gm, draft,
            new(Guid.NewGuid(), new string('A', 64), mixed))).Error);
        Assert.Equal(1L, await Count(db, "generation_confirmed_candidates", campaign));
        review = review.Select(row => row with { Selected = row.Slot == 1 }).ToArray();
        save = save with { ExpectedDraftRevision = 3, Review = review };
        var savedB = await drafts.Save(campaign, gm, save);
        Assert.True(savedB.IsSuccess, savedB.Error);
        var requestB = new GenerationStarterRequest(4, state.Revision, review, InitialProfanes: [b]);
        var inspected = await new GenerationQuickConfirmationReadiness(store).Inspect(campaign, gm, draft, new(4, state.Revision, review));
        Assert.True(inspected.IsSuccess, inspected.Error);
        Assert.Equal(1, Assert.Single(inspected.Value!.Selected).Slot);
        var preparedB = await starter.Prepare(campaign, gm, draft, requestB);
        Assert.True(preparedB.IsSuccess, preparedB.Error);
        Assert.Equal(1, Assert.Single(preparedB.Value!.Candidates).Slot);
        var before = JsonSerializer.Serialize(await State(store, campaign));
        Assert.Equal(JsonSerializer.Serialize(state), before);
        var confirmedB = await starter.Confirm(campaign, gm, draft, new(Guid.NewGuid(), preparedB.Value!.Seal, requestB));
        Assert.True(confirmedB.IsSuccess, confirmedB.Error);
        var after = await State(store, campaign);
        Assert.Equal(2, after.Characters.Count);
        Assert.Equal(2, after.Assets!.Bonds!.Length);
        Assert.Equal(after.Characters.Single(ch => ch.Name == "NPC B").Id, after.Assets!.Bonds!.Single(bond => bond.RelicId == b.Relic.RelicId).BearerId);
        Assert.Equal(2L, await Count(db, "generation_confirmed_candidates", campaign));
        Assert.Equal(2L, await Count(db, "generation_confirmation_receipts", campaign));
        Assert.Equal(JsonSerializer.Serialize(confirmedA.Value), JsonSerializer.Serialize((await starter.Confirm(campaign, gm, draft, commitA)).Value));
        Assert.Equal(JsonSerializer.Serialize(after), JsonSerializer.Serialize(await State(store, campaign)));
        Assert.Equal(4, after.Assets!.Ownership!.Length);
    }

    [PostgresFact]
    public Task ProfaneBatchIsolatesChangedUnconsumedSlot() => ProfaneBatchIsolation(false);

    [PostgresFact]
    public Task ProfaneBatchIsolatesOccupiedUnconsumedSlot() => ProfaneBatchIsolation(true);

    private static async Task ProfaneBatchIsolation(bool occupy)
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Profane batch", default);
        var state = await State(store, campaign);
        var commands = new CampaignService(store, new Codec(), TimeProvider.System);
        foreach (var suffix in new[] { "a", "b", "c" })
        {
            foreach (var change in new AssetChange[]
            {
                new(AssetAction.SaveSoul, Soul: new($"soul-{suffix}", $"Alma {suffix}")),
                new(AssetAction.SaveTechnique, Technique: new($"tech-{suffix}", $"Técnica {suffix}", "Fixture", "", "")),
                new(AssetAction.AssignTechnique, TechniqueId: $"tech-{suffix}", SoulId: $"soul-{suffix}"),
                new(AssetAction.SaveRelic, Relic: new($"relic-{suffix}", $"Relíquia {suffix}", $"soul-{suffix}", "", "", "", "Original", 30, 100))
            })
            {
                var applied = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                    AssetChange: change with { Reason = "Fixture" }));
                Assert.True(applied.IsSuccess, applied.Error);
                state = await State(store, campaign);
            }
        }
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"))).IsSuccess);
        state = await State(store, campaign);
        var a = new InitialProfane(0, "Transformação A", new(0, "Inata A", "Conceito QA"),
            new(0, "relic-a", "Forma A", true, "Consentimento QA"));
        var b = new InitialProfane(1, "Transformação B", new(1, "Inata B", "Conceito QA"),
            new(1, "relic-b", "Forma B", true, "Consentimento QA"));
        var c = new InitialProfane(2, "Transformação C", new(2, "Inata C", "Conceito QA"),
            new(2, "relic-c", "Forma C", true, "Consentimento QA"));
        var recipe = new GenerationQuickRequest(state.Revision, "42", 3, 5, 1, 10000, .25m, OriginPreset: "profane-authored", InitialProfanes: [a, b, c]);
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC A"), new(1, true, false, false, "NPC B"), new(2, true, false, false, "NPC C")];
        var draft = Guid.NewGuid();
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var starter = new GenerationStarterConfirmation(store, TimeProvider.System);
        var save = new GenerationQuickDraftRequest(draft, 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion);
        var saved = await drafts.Save(campaign, gm, save);
        Assert.True(saved.IsSuccess, saved.Error);
        var first = new GenerationStarterRequest(1, state.Revision, review, InitialProfanes: [a]);
        var preparedA = await starter.Prepare(campaign, gm, draft, first);
        Assert.True(preparedA.IsSuccess, preparedA.Error);
        Assert.True((await starter.Confirm(campaign, gm, draft, new(Guid.NewGuid(), preparedA.Value!.Seal, first))).IsSuccess);
        state = await State(store, campaign);
        Assert.Equal("generation_candidate_already_confirmed", (await drafts.PrepareRevisionCopy(campaign, gm, draft, 1, state.Revision)).Error);
        if (occupy)
        {
            var other = Guid.NewGuid();
            var choice = b with { Slot = 0, Innate = b.Innate with { Slot = 0 }, Relic = b.Relic with { Slot = 0 } };
            GenerationQuickReviewRow[] otherReview = [new(0, false, true, false, "Outro NPC")];
            var otherRecipe = recipe with { ExpectedRevision = state.Revision, Quantity = 1, InitialProfanes = [choice] };
            Assert.True((await drafts.Save(campaign, gm, new(other, 0, GenerationQuickPreview.Version, 1, otherRecipe, otherReview, SheetRules.MasteryBudgetVersion))).IsSuccess);
            var otherRequest = new GenerationStarterRequest(1, state.Revision, otherReview, InitialProfanes: [choice]);
            var otherPrepared = await starter.Prepare(campaign, gm, other, otherRequest);
            Assert.True(otherPrepared.IsSuccess, otherPrepared.Error);
            Assert.True((await starter.Confirm(campaign, gm, other, new(Guid.NewGuid(), otherPrepared.Value!.Seal, otherRequest))).IsSuccess);
        }
        else
        {
            var relic = state.Assets!.Relics!.Single(r => r.Id == b.Relic.RelicId);
            Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                AssetChange: new(AssetAction.SaveRelic, Relic: relic with { Name = "Alterada", Overlays = null }, Reason: "Fixture")))).IsSuccess);
        }
        state = await State(store, campaign);
        var before = JsonSerializer.Serialize(state);
        var reason = occupy ? "generation_relic_unavailable" : "generation_quick_draft_content_changed";
        var refreshed = await drafts.Revalidate(campaign, gm, draft, new(1, state.Revision));
        Assert.True(refreshed.IsSuccess, refreshed.Error);
        var failure = Assert.Single(refreshed.Value!.Preview.RelicFailures!);
        Assert.Equal(new GenerationQuickRelicFailure(1, reason), failure);
        Assert.Equal(JsonSerializer.Serialize(saved.Value!.Preview.Candidates), JsonSerializer.Serialize(refreshed.Value.Preview.Candidates));
        Assert.Equal(JsonSerializer.Serialize(saved.Value.Preview.ProfanePlans), JsonSerializer.Serialize(refreshed.Value.Preview.ProfanePlans));
        review = review.Select(row => row with { Selected = row.Slot != 0 }).ToArray();
        save = save with { ExpectedDraftRevision = 2, Recipe = recipe with { ExpectedRevision = state.Revision }, Review = review };
        Assert.True((await drafts.Save(campaign, gm, save)).IsSuccess);
        var inspected = await new GenerationQuickConfirmationReadiness(store).Inspect(campaign, gm, draft, new(3, state.Revision, review));
        Assert.True(inspected.IsSuccess, inspected.Error);
        Assert.Contains(reason, inspected.Value!.Selected.Single(row => row.Slot == 1).Blockers);
        Assert.DoesNotContain(reason, inspected.Value.Selected.Single(row => row.Slot == 2).Blockers);
        var mixed = new GenerationStarterRequest(3, state.Revision, review, InitialProfanes: [b, c]);
        Assert.Equal(reason, (await starter.Prepare(campaign, gm, draft, mixed)).Error);
        Assert.Equal(reason, (await starter.Confirm(campaign, gm, draft, new(Guid.NewGuid(), new string('A', 64), mixed))).Error);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        review = review.Select(row => row with { Selected = row.Slot == 2 }).ToArray();
        Assert.True((await drafts.Save(campaign, gm, save with { ExpectedDraftRevision = 3, Review = review })).IsSuccess);
        var request = new GenerationStarterRequest(4, state.Revision, review, InitialProfanes: [c]);
        var prepared = await starter.Prepare(campaign, gm, draft, request);
        Assert.True(prepared.IsSuccess, prepared.Error);
        Assert.Equal(2, Assert.Single(prepared.Value!.Candidates).Slot);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        Assert.True((await starter.Confirm(campaign, gm, draft, new(Guid.NewGuid(), prepared.Value.Seal, request))).IsSuccess);
        var after = await State(store, campaign);
        Assert.Contains(after.Characters, ch => ch.Name == "NPC C");
        Assert.DoesNotContain(after.Characters, ch => ch.Name == "NPC B");
        Assert.Equal(after.Characters.Single(ch => ch.Name == "NPC C").Id, after.Assets!.Bonds!.Single(bond => bond.RelicId == c.Relic.RelicId).BearerId);
        Assert.Equal(occupy ? 3L : 2L, await Count(db, "generation_confirmed_candidates", campaign));
        Assert.Equal(occupy ? 3L : 2L, await Count(db, "generation_confirmation_receipts", campaign));
        Assert.Equal(occupy ? 6 : 5, after.Assets!.Ownership!.Length);
        Assert.Equal(occupy ? 6 : 5, after.Assets!.Souls!.Length);
        Assert.Equal(occupy ? 6 : 5, after.Assets!.Techniques!.Length);
        Assert.Equal(occupy ? 3 : 2, after.Assets!.Bonds!.Length);
    }

    [PostgresFact]
    public Task AvatarMartialLevelSixConfirmsAcquisition() => ConfirmAvatar(6, false, null);

    [PostgresFact]
    public Task AvatarSupernaturalLevelOneConfirmsAcquisitionAndRelic() => ConfirmAvatar(1, true, null);

    [PostgresFact]
    public Task AvatarHybridLevelSixConfirmsAcquisitionAndRelic() => ConfirmAvatar(6, true, "hybrid-divine-unawareness");

    private static async Task ConfirmAvatar(int level, bool supernatural, string? origin)
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Avatar confirmation", default);
        var state = await State(store, campaign);
        var commands = new CampaignService(store, new Codec(), TimeProvider.System);
        foreach (var change in new AssetChange[]
        {
            new(AssetAction.SaveSoul, Soul: new("relic-soul", "Alma QA")),
            new(AssetAction.SaveTechnique, Technique: new("relic-tech", "Técnica QA", "Fixture", "", "")),
            new(AssetAction.AssignTechnique, TechniqueId: "relic-tech", SoulId: "relic-soul"),
            new(AssetAction.SaveRelic, Relic: new("fixture-relic", "Relíquia QA", "relic-soul", "", "", "", "Original", 30, 100))
        })
        {
            var applied = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                AssetChange: change with { Reason = "Fixture" }));
            Assert.True(applied.IsSuccess, applied.Error);
            state = await State(store, campaign);
        }
        var installed = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"));
        Assert.True(installed.IsSuccess, installed.Error);
        state = await State(store, campaign);
        var choice = new GenerationQuickAvatarChoice(new(0, "Momento QA", "Fonte QA"),
            supernatural ? new(0, "fixture-relic", "Forma A", true, "Consentimento QA") : null);
        var recipe = new GenerationQuickRequest(state.Revision, "42", 1, level, 1, 10000, .25m,
            OriginPreset: origin, InitialAvatars: [choice]);
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC A", "Private")];
        var draft = Guid.NewGuid();
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var saved = await drafts.Save(campaign, gm, new(draft, 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var before = JsonSerializer.Serialize(state);
        var service = new GenerationStarterConfirmation(store, TimeProvider.System);
        var outsider = await User(db);
        var command = Guid.NewGuid();
        var request = new GenerationStarterRequest(1, state.Revision, review, InitialAvatars: [choice], AvatarCommand: command);
        Assert.Equal("generation_avatar_invalid_plan", (await service.Prepare(campaign, gm, draft,
            request with { InitialAvatars = null })).Error);
        Assert.Equal("generation_avatar_invalid_plan", (await service.Prepare(campaign, gm, draft,
            request with { AvatarCommand = null })).Error);
        Assert.Equal("generation_avatar_invalid_plan", (await service.Prepare(campaign, gm, draft,
            request with { InitialAvatars = [choice with { Acquisition = choice.Acquisition with { Moment = "Changed" } }] })).Error);
        Assert.Equal("not_found", (await service.Prepare(campaign, outsider, draft, request)).Error);
        var prepared = await service.Prepare(campaign, gm, draft, request);
        Assert.True(prepared.IsSuccess, prepared.Error);
        var row = Assert.Single(prepared.Value!.Candidates);
        Assert.Equal(new AvatarAcquisition(command, choice.Acquisition.Moment, choice.Acquisition.Source), row.AvatarAcquisition);
        Assert.Equal(Assert.Single(saved.Value!.Preview.AvatarPlans!).RelicPlan, row.InitialRelic);
        Assert.Null(row.InitialInnate);
        Assert.Null(row.InitialProfane);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        var commit = new GenerationStarterCommit(command, prepared.Value!.Seal, request);
        Assert.Equal("not_found", (await service.Confirm(campaign, outsider, draft, commit)).Error);
        Assert.Equal("generation_avatar_invalid_plan", (await service.Confirm(campaign, gm, draft,
            commit with { CommandId = Guid.NewGuid() })).Error);
        Assert.Equal("starter_confirmation_preview_changed", (await service.Confirm(campaign, gm, draft,
            commit with { Seal = new string('A', 64) })).Error);
        var otherCommand = Guid.NewGuid();
        Assert.Equal("starter_confirmation_preview_changed", (await service.Confirm(campaign, gm, draft,
            commit with { CommandId = otherCommand, Selection = request with { AvatarCommand = otherCommand } })).Error);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        var attempts = await Task.WhenAll(service.Confirm(campaign, gm, draft, commit), service.Confirm(campaign, gm, draft, commit));
        Assert.All(attempts, result => Assert.True(result.IsSuccess, result.Error));
        Assert.Equal(JsonSerializer.Serialize(attempts[0].Value), JsonSerializer.Serialize(attempts[1].Value));
        var after = await State(store, campaign);
        Assert.Equal(state.Revision + 1, after.Revision);
        var character = Assert.Single(after.Characters);
        Assert.False(character.CampaignVisible);
        var sheet = character.Sheet!;
        Assert.Equal(row.AvatarAcquisition, sheet.AvatarAcquisition);
        Assert.Equal("Humano", sheet.Profile.ApparentRace);
        Assert.Equal(origin is null ? RacialOrigin.Human : RacialOrigin.Hybrid, sheet.RacialIdentity!.Origin);
        if (origin is not null)
        {
            Assert.Equal(RacialEnergyNature.Divine, sheet.RacialIdentity.Nature);
            Assert.Equal(HybridStage.Unawareness, sheet.RacialIdentity.Stage);
        }
        Assert.Equal(level, sheet.Level);
        Assert.Equal(new ManagedTechniqueAccess(false, supernatural), sheet.ManagedAccess);
        Assert.Equal(supernatural ? CharacterClass.Supernatural : CharacterClass.Martial, Dualidade.Rules.SheetRules.Class(sheet));
        Assert.Equal(supernatural ? 10 : 6, Dualidade.Rules.SheetRules.Cap(sheet));
        var budget = Dualidade.Rules.SheetRules.Budget(level, 1);
        Assert.Equal(new SheetSpent(budget.Attributes, budget.Skills, budget.Masteries, budget.Talents), Dualidade.Rules.SheetRules.Spent(sheet));
        Assert.Equal(row.Hp, sheet.CurrentHp);
        Assert.Equal(row.Energy, sheet.CurrentEnergy);
        Assert.Null(sheet.VoxKnowledge);
        Assert.Equal("", sheet.Secrets.AvatarAspect);
        Assert.False(sheet.Secrets.Access?.Avatar == true);
        if (supernatural)
            Assert.Equal(character.Id, Assert.Single(after.Assets!.Bonds!).BearerId);
        else
            Assert.Empty(after.Assets!.Bonds ?? []);
        Assert.Equal(JsonSerializer.Serialize(state.Assets!.Ownership), JsonSerializer.Serialize(after.Assets!.Ownership));
        Assert.Equal(JsonSerializer.Serialize(state.Assets!.Souls), JsonSerializer.Serialize(after.Assets!.Souls));
        Assert.Equal(JsonSerializer.Serialize(state.Assets!.Techniques), JsonSerializer.Serialize(after.Assets!.Techniques));
        Assert.Equal(1L, await Count(db, "generation_confirmation_receipts", campaign));
        Assert.Equal(1L, await Count(db, "generation_confirmed_candidates", campaign));
        Assert.Equal("generation_candidate_already_confirmed", (await drafts.PrepareRevisionCopy(campaign, gm, draft, 1, after.Revision)).Error);
        var refreshed = await drafts.Revalidate(campaign, gm, draft, new(1, after.Revision));
        Assert.True(refreshed.IsSuccess, refreshed.Error);
        Assert.Equal("generation_candidate_already_confirmed", (await service.Prepare(campaign, gm, draft,
            request with { ExpectedDraftRevision = 2, ExpectedCampaignRevision = after.Revision, AvatarCommand = Guid.NewGuid() })).Error);
        Assert.Equal(JsonSerializer.Serialize(after), JsonSerializer.Serialize(await State(store, campaign)));
    }

    [PostgresFact]
    public Task AvatarBatchIsolatesChangedUnconsumedSlot() => AvatarBatchIsolation(false);

    [PostgresFact]
    public Task AvatarBatchIsolatesOccupiedUnconsumedSlot() => AvatarBatchIsolation(true);

    private static async Task AvatarBatchIsolation(bool occupy)
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Avatar batch", default);
        var state = await State(store, campaign);
        var commands = new CampaignService(store, new Codec(), TimeProvider.System);
        foreach (var suffix in new[] { "a", "b", "c" })
        {
            foreach (var change in new AssetChange[]
            {
                new(AssetAction.SaveSoul, Soul: new($"soul-{suffix}", $"Alma {suffix}")),
                new(AssetAction.SaveTechnique, Technique: new($"tech-{suffix}", $"Técnica {suffix}", "Fixture", "", "")),
                new(AssetAction.AssignTechnique, TechniqueId: $"tech-{suffix}", SoulId: $"soul-{suffix}"),
                new(AssetAction.SaveRelic, Relic: new($"relic-{suffix}", $"Relíquia {suffix}", $"soul-{suffix}", "", "", "", "Original", 30, 100))
            })
            {
                var applied = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                    AssetChange: change with { Reason = "Fixture" }));
                Assert.True(applied.IsSuccess, applied.Error);
                state = await State(store, campaign);
            }
        }
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"))).IsSuccess);
        state = await State(store, campaign);
        var a = new GenerationQuickAvatarChoice(new(0, "Momento A", "Fonte QA"),
            new(0, "relic-a", "Forma A", true, "Consentimento QA"));
        var b = new GenerationQuickAvatarChoice(new(1, "Momento B", "Fonte QA"),
            new(1, "relic-b", "Forma B", true, "Consentimento QA"));
        var c = new GenerationQuickAvatarChoice(new(2, "Momento C", "Fonte QA"),
            new(2, "relic-c", "Forma C", true, "Consentimento QA"));
        var recipe = new GenerationQuickRequest(state.Revision, "42", 3, 5, 1, 10000, .25m, InitialAvatars: [a, b, c]);
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC A"), new(1, true, false, false, "NPC B"), new(2, true, false, false, "NPC C")];
        var draft = Guid.NewGuid();
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var starter = new GenerationStarterConfirmation(store, TimeProvider.System);
        var save = new GenerationQuickDraftRequest(draft, 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion);
        var saved = await drafts.Save(campaign, gm, save);
        Assert.True(saved.IsSuccess, saved.Error);
        var first = new GenerationStarterRequest(1, state.Revision, review, InitialAvatars: [a], AvatarCommand: Guid.NewGuid());
        var preparedA = await starter.Prepare(campaign, gm, draft, first);
        Assert.True(preparedA.IsSuccess, preparedA.Error);
        Assert.True((await starter.Confirm(campaign, gm, draft, new(first.AvatarCommand!.Value, preparedA.Value!.Seal, first))).IsSuccess);
        state = await State(store, campaign);
        Assert.Equal("generation_candidate_already_confirmed", (await drafts.PrepareRevisionCopy(campaign, gm, draft, 1, state.Revision)).Error);
        if (occupy)
        {
            var other = Guid.NewGuid();
            var choice = b with { Acquisition = b.Acquisition with { Slot = 0 }, Relic = b.Relic! with { Slot = 0 } };
            GenerationQuickReviewRow[] otherReview = [new(0, false, true, false, "Outro NPC")];
            var otherRecipe = recipe with { ExpectedRevision = state.Revision, Quantity = 1, InitialAvatars = [choice] };
            Assert.True((await drafts.Save(campaign, gm, new(other, 0, GenerationQuickPreview.Version, 1, otherRecipe, otherReview, SheetRules.MasteryBudgetVersion))).IsSuccess);
            var otherRequest = new GenerationStarterRequest(1, state.Revision, otherReview, InitialAvatars: [choice], AvatarCommand: Guid.NewGuid());
            var otherPrepared = await starter.Prepare(campaign, gm, other, otherRequest);
            Assert.True(otherPrepared.IsSuccess, otherPrepared.Error);
            Assert.True((await starter.Confirm(campaign, gm, other, new(otherRequest.AvatarCommand!.Value, otherPrepared.Value!.Seal, otherRequest))).IsSuccess);
        }
        else
        {
            var relic = state.Assets!.Relics!.Single(r => r.Id == b.Relic!.RelicId);
            Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                AssetChange: new(AssetAction.SaveRelic, Relic: relic with { Name = "Alterada", Overlays = null }, Reason: "Fixture")))).IsSuccess);
        }
        state = await State(store, campaign);
        var before = JsonSerializer.Serialize(state);
        var reason = occupy ? "generation_relic_unavailable" : "generation_quick_draft_content_changed";
        var refreshed = await drafts.Revalidate(campaign, gm, draft, new(1, state.Revision));
        Assert.True(refreshed.IsSuccess, refreshed.Error);
        var failure = Assert.Single(refreshed.Value!.Preview.RelicFailures!);
        Assert.Equal(new GenerationQuickRelicFailure(1, reason), failure);
        Assert.Equal(JsonSerializer.Serialize(saved.Value!.Preview.Candidates), JsonSerializer.Serialize(refreshed.Value.Preview.Candidates));
        Assert.Equal(JsonSerializer.Serialize(saved.Value.Preview.AvatarPlans), JsonSerializer.Serialize(refreshed.Value.Preview.AvatarPlans));
        review = review.Select(row => row with { Selected = row.Slot != 0 }).ToArray();
        save = save with { ExpectedDraftRevision = 2, Recipe = recipe with { ExpectedRevision = state.Revision }, Review = review };
        Assert.True((await drafts.Save(campaign, gm, save)).IsSuccess);
        var inspected = await new GenerationQuickConfirmationReadiness(store).Inspect(campaign, gm, draft, new(3, state.Revision, review));
        Assert.True(inspected.IsSuccess, inspected.Error);
        Assert.Contains(reason, inspected.Value!.Selected.Single(row => row.Slot == 1).Blockers);
        Assert.DoesNotContain(reason, inspected.Value.Selected.Single(row => row.Slot == 2).Blockers);
        var mixed = new GenerationStarterRequest(3, state.Revision, review, InitialAvatars: [b, c], AvatarCommand: Guid.NewGuid());
        Assert.Equal(reason, (await starter.Prepare(campaign, gm, draft, mixed)).Error);
        Assert.Equal(reason, (await starter.Confirm(campaign, gm, draft, new(mixed.AvatarCommand!.Value, new string('A', 64), mixed))).Error);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        review = review.Select(row => row with { Selected = row.Slot == 2 }).ToArray();
        Assert.True((await drafts.Save(campaign, gm, save with { ExpectedDraftRevision = 3, Review = review })).IsSuccess);
        var request = new GenerationStarterRequest(4, state.Revision, review, InitialAvatars: [c], AvatarCommand: Guid.NewGuid());
        var prepared = await starter.Prepare(campaign, gm, draft, request);
        Assert.True(prepared.IsSuccess, prepared.Error);
        Assert.Equal(2, Assert.Single(prepared.Value!.Candidates).Slot);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        Assert.True((await starter.Confirm(campaign, gm, draft, new(request.AvatarCommand!.Value, prepared.Value.Seal, request))).IsSuccess);
        var after = await State(store, campaign);
        Assert.Contains(after.Characters, ch => ch.Name == "NPC C");
        Assert.DoesNotContain(after.Characters, ch => ch.Name == "NPC B");
        Assert.Equal(after.Characters.Single(ch => ch.Name == "NPC C").Id, after.Assets!.Bonds!.Single(bond => bond.RelicId == c.Relic!.RelicId).BearerId);
        Assert.Equal(occupy ? 3L : 2L, await Count(db, "generation_confirmed_candidates", campaign));
        Assert.Equal(occupy ? 3L : 2L, await Count(db, "generation_confirmation_receipts", campaign));
        Assert.Equal(3, after.Assets!.Ownership!.Length);
        Assert.Equal(3, after.Assets!.Souls!.Length);
        Assert.Equal(3, after.Assets!.Techniques!.Length);
        Assert.Equal(occupy ? 3 : 2, after.Assets!.Bonds!.Length);
        Assert.All(after.Characters, character => Assert.NotNull(character.Sheet!.AvatarAcquisition));
        Assert.Equal(request.AvatarCommand!.Value, after.Characters.Single(ch => ch.Name == "NPC C").Sheet!.AvatarAcquisition!.CommandId);
    }

    [PostgresFact]
    public Task FirstEchoMartialLevelSixConfirmsHistory() => ConfirmFirstEcho(6, false, null);

    [PostgresFact]
    public Task FirstEchoRelicLevelOneConfirmsHistory() => ConfirmFirstEcho(1, true, null);

    [PostgresFact]
    public Task FirstEchoHybridLevelSixConfirmsHistory() => ConfirmFirstEcho(6, true, "hybrid-divine-unawareness");

    [PostgresFact]
    public Task FirstEchoPureDemonConfirmsPrivateInnate() => ConfirmFirstEcho(6, false, "pure-demon");

    [PostgresFact]
    public Task FirstEchoPureGoddessConfirmsPrivateInnate() => ConfirmFirstEcho(6, false, "pure-goddess");

    private static async Task ConfirmFirstEcho(int level, bool relicAccess, string? origin)
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "First Echo confirmation", default);
        var state = await State(store, campaign);
        var commands = new CampaignService(store, new Codec(), TimeProvider.System);
        foreach (var change in new AssetChange[]
        {
            new(AssetAction.SaveSoul, Soul: new("relic-soul", "Alma QA")),
            new(AssetAction.SaveTechnique, Technique: new("relic-tech", "Técnica QA", "Fixture", "", "")),
            new(AssetAction.AssignTechnique, TechniqueId: "relic-tech", SoulId: "relic-soul"),
            new(AssetAction.SaveRelic, Relic: new("fixture-relic", "Relíquia QA", "relic-soul", "", "", "", "Original", 30, 100))
        })
        {
            var applied = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                AssetChange: change with { Reason = "Fixture" }));
            Assert.True(applied.IsSuccess, applied.Error);
            state = await State(store, campaign);
        }
        var installed = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"));
        Assert.True(installed.IsSuccess, installed.Error);
        state = await State(store, campaign);
        var pure = origin is "pure-demon" or "pure-goddess";
        var choice = new GenerationQuickFirstEchoChoice(new(0, "Momento QA", "Fonte QA"),
            relicAccess ? new(0, "fixture-relic", "Forma A", true, "Consentimento QA") : null);
        var recipe = new GenerationQuickRequest(state.Revision, "42", 1, level, 1, 10000, .25m,
            OriginPreset: origin, InitialFirstEchoes: [choice]);
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC A", "Private")];
        var draft = Guid.NewGuid();
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var saved = await drafts.Save(campaign, gm, new(draft, 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var before = JsonSerializer.Serialize(state);
        var service = new GenerationStarterConfirmation(store, TimeProvider.System);
        var outsider = await User(db);
        var command = Guid.NewGuid();
        var request = new GenerationStarterRequest(1, state.Revision, review,
            InitialInnates: pure ? [new(0, "Inata QA", "Conceito QA")] : null, InitialFirstEchoes: [choice]);
        Assert.Equal("generation_first_echo_invalid_plan", (await service.Prepare(campaign, gm, draft,
            request with { InitialFirstEchoes = null })).Error);
        Assert.Equal("generation_first_echo_invalid_plan", (await service.Prepare(campaign, gm, draft,
            request with { InitialFirstEchoes = [choice with { Acquisition = choice.Acquisition with { Moment = "Changed" } }] })).Error);
        if (pure)
            Assert.Equal("generation_innate_invalid_plan", (await service.Prepare(campaign, gm, draft, request with { InitialInnates = null })).Error);
        Assert.Equal("not_found", (await service.Prepare(campaign, outsider, draft, request)).Error);
        var prepared = await service.Prepare(campaign, gm, draft, request);
        Assert.True(prepared.IsSuccess, prepared.Error);
        var row = Assert.Single(prepared.Value!.Candidates);
        Assert.Equal(choice.Acquisition, row.InitialFirstEcho!.Choice);
        Assert.Equal(Assert.Single(saved.Value!.Preview.FirstEchoPlans!).RelicPlan, row.InitialRelic);
        Assert.Equal(request.InitialInnates?.Single(), row.InitialInnate);
        Assert.Null(row.AvatarAcquisition);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        var commit = new GenerationStarterCommit(command, prepared.Value!.Seal, request);
        Assert.Equal("not_found", (await service.Confirm(campaign, outsider, draft, commit)).Error);
        Assert.Equal("starter_confirmation_preview_changed", (await service.Confirm(campaign, gm, draft,
            commit with { Seal = new string('A', 64) })).Error);
        if (pure)
            Assert.Equal("starter_confirmation_preview_changed", (await service.Confirm(campaign, gm, draft,
                commit with { Selection = request with { InitialInnates = [new(0, "Changed", "Conceito QA")] } })).Error);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        var attempts = await Task.WhenAll(service.Confirm(campaign, gm, draft, commit), service.Confirm(campaign, gm, draft, commit));
        Assert.All(attempts, result => Assert.True(result.IsSuccess, result.Error));
        Assert.Equal(JsonSerializer.Serialize(attempts[0].Value), JsonSerializer.Serialize(attempts[1].Value));
        var after = await State(store, campaign);
        Assert.Equal(state.Revision + 1, after.Revision);
        var character = Assert.Single(after.Characters);
        Assert.False(character.CampaignVisible);
        var sheet = character.Sheet!;
        Assert.True(sheet.Secrets.Access?.FirstEcho == true);
        Assert.Null(sheet.AvatarAcquisition);
        Assert.Equal(2, Dualidade.Rules.EnergyRules.ControlLevel(sheet));
        Assert.Equal(level, sheet.Level);
        Assert.Equal(new ManagedTechniqueAccess(pure, relicAccess), sheet.ManagedAccess);
        Assert.Equal(pure || relicAccess ? CharacterClass.Supernatural : CharacterClass.Martial, Dualidade.Rules.SheetRules.Class(sheet));
        Assert.Equal(pure || relicAccess ? 10 : 6, Dualidade.Rules.SheetRules.Cap(sheet));
        var budget = Dualidade.Rules.SheetRules.Budget(level, 1);
        Assert.Equal(new SheetSpent(budget.Attributes, budget.Skills, budget.Masteries, budget.Talents), Dualidade.Rules.SheetRules.Spent(sheet));
        Assert.Equal(row.Hp, sheet.CurrentHp);
        Assert.Equal(row.Energy, sheet.CurrentEnergy);
        Assert.Null(sheet.History);
        Assert.Null(sheet.Resources!.RacialEffects);
        Assert.False(sheet.Resources!.PaidThisRound);
        Assert.False(sheet.Resources!.ActedThisRound);
        Assert.Equal(0, sheet.Resources!.Overload);
        Assert.Empty(sheet.Resources!.Health!.Parcels!);
        Assert.Empty(sheet.Resources!.Health!.Injuries!);
        if (origin == "hybrid-divine-unawareness")
        {
            Assert.Equal(RacialOrigin.Hybrid, sheet.RacialIdentity!.Origin);
            Assert.Equal(RacialEnergyNature.Divine, sheet.RacialIdentity.Nature);
            Assert.Equal(HybridStage.Unawareness, sheet.RacialIdentity.Stage);
            Assert.Equal("Humano", sheet.Profile.ApparentRace);
        }
        if (relicAccess)
            Assert.Equal(character.Id, Assert.Single(after.Assets!.Bonds!).BearerId);
        else
            Assert.Empty(after.Assets!.Bonds ?? []);
        Assert.Contains(Assert.Single(state.Assets!.Ownership!), after.Assets!.Ownership!);
        Assert.Equal(pure ? 2 : 1, after.Assets!.Ownership!.Length);
        Assert.Equal(pure ? 2 : 1, after.Assets!.Souls!.Length);
        Assert.Equal(pure ? 2 : 1, after.Assets!.Techniques!.Length);
        if (pure)
        {
            Assert.Equal(origin == "pure-demon" ? RacialOrigin.PureDemon : RacialOrigin.PureGoddess, sheet.RacialIdentity!.Origin);
            var soul = Assert.Single(after.Assets!.Souls!, item => item.CharacterId == character.Id);
            var ownership = Assert.Single(after.Assets!.Ownership!, item => item.SoulId == soul.Id);
            var technique = Assert.Single(after.Assets!.Techniques!, item => item.Id == ownership.TechniqueId);
            Assert.Equal("Inata QA", technique.Name);
            Assert.Equal(AssetVisibility.MasterOnly, technique.Visibility);
        }
        Assert.Empty(after.Assets!.Catalog?.Manifestations ?? []);
        var audit = Assert.Single(after.Audit, item => item.CommandId == command);
        Assert.Equal("ConfirmGeneration", audit.Action);
        using var detail = JsonDocument.Parse(audit.Detail!);
        var entry = Assert.Single(detail.RootElement.EnumerateArray().ToArray());
        Assert.Equal(character.Id, entry.GetProperty("CharacterId").GetGuid());
        Assert.Equal("quick-0", entry.GetProperty("CandidateId").GetString());
        Assert.Equal(choice.Acquisition, entry.GetProperty("HistoricalFirstEcho").Deserialize<InitialFirstEcho>());
        Assert.Equal(1L, await Count(db, "generation_confirmation_receipts", campaign));
        Assert.Equal(1L, await Count(db, "generation_confirmed_candidates", campaign));
        Assert.Equal("generation_candidate_already_confirmed", (await drafts.PrepareRevisionCopy(campaign, gm, draft, 1, after.Revision)).Error);
        var refreshed = await drafts.Revalidate(campaign, gm, draft, new(1, after.Revision));
        Assert.True(refreshed.IsSuccess, refreshed.Error);
        Assert.Equal("generation_candidate_already_confirmed", (await service.Prepare(campaign, gm, draft,
            request with { ExpectedDraftRevision = 2, ExpectedCampaignRevision = after.Revision })).Error);
        Assert.Equal(JsonSerializer.Serialize(after), JsonSerializer.Serialize(await State(store, campaign)));
    }

    [PostgresFact]
    public Task FirstEchoBatchIsolatesChangedUnconsumedSlot() => FirstEchoBatchIsolation(false);

    [PostgresFact]
    public Task FirstEchoBatchIsolatesOccupiedUnconsumedSlot() => FirstEchoBatchIsolation(true);

    private static async Task FirstEchoBatchIsolation(bool occupy)
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "First Echo batch", default);
        var state = await State(store, campaign);
        var commands = new CampaignService(store, new Codec(), TimeProvider.System);
        foreach (var suffix in new[] { "a", "b", "c" })
        {
            foreach (var change in new AssetChange[]
            {
                new(AssetAction.SaveSoul, Soul: new($"soul-{suffix}", $"Alma {suffix}")),
                new(AssetAction.SaveTechnique, Technique: new($"tech-{suffix}", $"Técnica {suffix}", "Fixture", "", "")),
                new(AssetAction.AssignTechnique, TechniqueId: $"tech-{suffix}", SoulId: $"soul-{suffix}"),
                new(AssetAction.SaveRelic, Relic: new($"relic-{suffix}", $"Relíquia {suffix}", $"soul-{suffix}", "", "", "", "Original", 30, 100))
            })
            {
                var applied = await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                    AssetChange: change with { Reason = "Fixture" }));
                Assert.True(applied.IsSuccess, applied.Error);
                state = await State(store, campaign);
            }
        }
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"))).IsSuccess);
        state = await State(store, campaign);
        var a = new GenerationQuickFirstEchoChoice(new(0, "Momento A", "Fonte QA"),
            new(0, "relic-a", "Forma A", true, "Consentimento QA"));
        var b = new GenerationQuickFirstEchoChoice(new(1, "Momento B", "Fonte QA"),
            new(1, "relic-b", "Forma B", true, "Consentimento QA"));
        var c = new GenerationQuickFirstEchoChoice(new(2, "Momento C", "Fonte QA"),
            new(2, "relic-c", "Forma C", true, "Consentimento QA"));
        var recipe = new GenerationQuickRequest(state.Revision, "42", 3, 5, 1, 10000, .25m, InitialFirstEchoes: [a, b, c]);
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC A"), new(1, true, false, false, "NPC B"), new(2, true, false, false, "NPC C")];
        var draft = Guid.NewGuid();
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var starter = new GenerationStarterConfirmation(store, TimeProvider.System);
        var save = new GenerationQuickDraftRequest(draft, 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion);
        var saved = await drafts.Save(campaign, gm, save);
        Assert.True(saved.IsSuccess, saved.Error);
        var first = new GenerationStarterRequest(1, state.Revision, review, InitialFirstEchoes: [a]);
        var preparedA = await starter.Prepare(campaign, gm, draft, first);
        Assert.True(preparedA.IsSuccess, preparedA.Error);
        Assert.True((await starter.Confirm(campaign, gm, draft, new(Guid.NewGuid(), preparedA.Value!.Seal, first))).IsSuccess);
        state = await State(store, campaign);
        Assert.Equal("generation_candidate_already_confirmed", (await drafts.PrepareRevisionCopy(campaign, gm, draft, 1, state.Revision)).Error);
        if (occupy)
        {
            var other = Guid.NewGuid();
            var choice = b with { Acquisition = b.Acquisition with { Slot = 0 }, Relic = b.Relic! with { Slot = 0 } };
            GenerationQuickReviewRow[] otherReview = [new(0, false, true, false, "Outro NPC")];
            var otherRecipe = recipe with { ExpectedRevision = state.Revision, Quantity = 1, InitialFirstEchoes = [choice] };
            Assert.True((await drafts.Save(campaign, gm, new(other, 0, GenerationQuickPreview.Version, 1, otherRecipe, otherReview, SheetRules.MasteryBudgetVersion))).IsSuccess);
            var otherRequest = new GenerationStarterRequest(1, state.Revision, otherReview, InitialFirstEchoes: [choice]);
            var otherPrepared = await starter.Prepare(campaign, gm, other, otherRequest);
            Assert.True(otherPrepared.IsSuccess, otherPrepared.Error);
            Assert.True((await starter.Confirm(campaign, gm, other, new(Guid.NewGuid(), otherPrepared.Value!.Seal, otherRequest))).IsSuccess);
        }
        else
        {
            var relic = state.Assets!.Relics!.Single(r => r.Id == b.Relic!.RelicId);
            Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision, CampaignAction.Assets,
                AssetChange: new(AssetAction.SaveRelic, Relic: relic with { Name = "Alterada", Overlays = null }, Reason: "Fixture")))).IsSuccess);
        }
        state = await State(store, campaign);
        var before = JsonSerializer.Serialize(state);
        var reason = occupy ? "generation_relic_unavailable" : "generation_quick_draft_content_changed";
        var refreshed = await drafts.Revalidate(campaign, gm, draft, new(1, state.Revision));
        Assert.True(refreshed.IsSuccess, refreshed.Error);
        var failure = Assert.Single(refreshed.Value!.Preview.RelicFailures!);
        Assert.Equal(new GenerationQuickRelicFailure(1, reason), failure);
        Assert.Equal(JsonSerializer.Serialize(saved.Value!.Preview.Candidates), JsonSerializer.Serialize(refreshed.Value.Preview.Candidates));
        Assert.Equal(JsonSerializer.Serialize(saved.Value.Preview.FirstEchoPlans), JsonSerializer.Serialize(refreshed.Value.Preview.FirstEchoPlans));
        review = review.Select(row => row with { Selected = row.Slot != 0 }).ToArray();
        save = save with { ExpectedDraftRevision = 2, Recipe = recipe with { ExpectedRevision = state.Revision }, Review = review };
        Assert.True((await drafts.Save(campaign, gm, save)).IsSuccess);
        var inspected = await new GenerationQuickConfirmationReadiness(store).Inspect(campaign, gm, draft, new(3, state.Revision, review));
        Assert.True(inspected.IsSuccess, inspected.Error);
        Assert.Contains(reason, inspected.Value!.Selected.Single(row => row.Slot == 1).Blockers);
        Assert.DoesNotContain(reason, inspected.Value.Selected.Single(row => row.Slot == 2).Blockers);
        var mixed = new GenerationStarterRequest(3, state.Revision, review, InitialFirstEchoes: [b, c]);
        Assert.Equal(reason, (await starter.Prepare(campaign, gm, draft, mixed)).Error);
        Assert.Equal(reason, (await starter.Confirm(campaign, gm, draft, new(Guid.NewGuid(), new string('A', 64), mixed))).Error);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        review = review.Select(row => row with { Selected = row.Slot == 2 }).ToArray();
        Assert.True((await drafts.Save(campaign, gm, save with { ExpectedDraftRevision = 3, Review = review })).IsSuccess);
        var request = new GenerationStarterRequest(4, state.Revision, review, InitialFirstEchoes: [c]);
        var prepared = await starter.Prepare(campaign, gm, draft, request);
        Assert.True(prepared.IsSuccess, prepared.Error);
        Assert.Equal(2, Assert.Single(prepared.Value!.Candidates).Slot);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        var commandC = Guid.NewGuid();
        Assert.True((await starter.Confirm(campaign, gm, draft, new(commandC, prepared.Value.Seal, request))).IsSuccess);
        var after = await State(store, campaign);
        Assert.Contains(after.Characters, ch => ch.Name == "NPC C");
        Assert.DoesNotContain(after.Characters, ch => ch.Name == "NPC B");
        Assert.Equal(after.Characters.Single(ch => ch.Name == "NPC C").Id, after.Assets!.Bonds!.Single(bond => bond.RelicId == c.Relic!.RelicId).BearerId);
        Assert.Equal(occupy ? 3L : 2L, await Count(db, "generation_confirmed_candidates", campaign));
        Assert.Equal(occupy ? 3L : 2L, await Count(db, "generation_confirmation_receipts", campaign));
        Assert.Equal(3, after.Assets!.Ownership!.Length);
        Assert.Equal(3, after.Assets!.Souls!.Length);
        Assert.Equal(3, after.Assets!.Techniques!.Length);
        Assert.Equal(occupy ? 3 : 2, after.Assets!.Bonds!.Length);
        Assert.All(after.Characters, character => Assert.True(character.Sheet!.Secrets.Access?.FirstEcho == true));
        var characterC = Assert.Single(after.Characters, ch => ch.Name == "NPC C");
        Assert.Null(characterC.Sheet!.AvatarAcquisition);
        Assert.Equal(2, Dualidade.Rules.EnergyRules.ControlLevel(characterC.Sheet!));
        var audit = Assert.Single(after.Audit, item => item.CommandId == commandC);
        Assert.Equal("ConfirmGeneration", audit.Action);
        using var detail = JsonDocument.Parse(audit.Detail!);
        var entry = Assert.Single(detail.RootElement.EnumerateArray().ToArray());
        Assert.Equal(characterC.Id, entry.GetProperty("CharacterId").GetGuid());
        Assert.Equal("quick-2", entry.GetProperty("CandidateId").GetString());
        Assert.Equal(c.Acquisition, entry.GetProperty("HistoricalFirstEcho").Deserialize<InitialFirstEcho>());
    }

    [PostgresFact]
    public async Task FirstEchoMultiSelectionPreservesHistoryForNonConsecutiveSlots()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "First Echo multi selection", default);
        var state = await State(store, campaign);
        var commands = new CampaignService(store, new Codec(), TimeProvider.System);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"))).IsSuccess);
        state = await State(store, campaign);
        var a = new GenerationQuickFirstEchoChoice(new(0, "Momento A", "Fonte A"));
        var b = new GenerationQuickFirstEchoChoice(new(1, "Momento B", "Fonte B"));
        var c = new GenerationQuickFirstEchoChoice(new(2, "Momento C", "Fonte C"));
        var recipe = new GenerationQuickRequest(state.Revision, "42", 3, 6, 1, 10000, .25m,
            InitialFirstEchoes: [a, b, c]);
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC A"), new(1, true, false, false, "NPC B"), new(2, true, true, false, "NPC C")];
        var draft = Guid.NewGuid();
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var starter = new GenerationStarterConfirmation(store, TimeProvider.System);
        var saved = await drafts.Save(campaign, gm, new(draft, 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var request = new GenerationStarterRequest(1, state.Revision, review, InitialFirstEchoes: [c, a]);
        var prepared = await starter.Prepare(campaign, gm, draft, request);
        Assert.True(prepared.IsSuccess, prepared.Error);
        Assert.Equal(new[] { 0, 2 }, prepared.Value!.Candidates.Select(row => row.Slot).ToArray());
        Assert.Equal(new[] { a.Acquisition, c.Acquisition }, prepared.Value!.Candidates.Select(row => row.InitialFirstEcho!.Choice).ToArray());
        Assert.Equal(JsonSerializer.Serialize(state), JsonSerializer.Serialize(await State(store, campaign)));
        var command = Guid.NewGuid();
        var commit = new GenerationStarterCommit(command, prepared.Value!.Seal, request);
        Assert.True((await starter.Confirm(campaign, gm, draft, commit)).IsSuccess);
        var after = await State(store, campaign);
        Assert.Equal(2, after.Characters.Count);
        Assert.DoesNotContain(after.Characters, ch => ch.Name == "NPC B");
        var audit = Assert.Single(after.Audit, item => item.CommandId == command);
        Assert.Equal("ConfirmGeneration", audit.Action);
        using var detail = JsonDocument.Parse(audit.Detail!);
        var entries = detail.RootElement.EnumerateArray().ToArray();
        Assert.Equal(2, entries.Length);
        foreach (var choice in new[] { a, c })
        {
            var slot = choice.Acquisition.Slot;
            var character = Assert.Single(after.Characters, ch => ch.Name == (slot == 0 ? "NPC A" : "NPC C"));
            var entry = Assert.Single(entries, item => item.GetProperty("CandidateId").GetString() == $"quick-{slot}");
            Assert.Equal(character.Id, entry.GetProperty("CharacterId").GetGuid());
            Assert.Equal(choice.Acquisition, entry.GetProperty("HistoricalFirstEcho").Deserialize<InitialFirstEcho>());
            Assert.True(character.Sheet!.Secrets.Access?.FirstEcho == true);
            Assert.Null(character.Sheet!.AvatarAcquisition);
            Assert.Equal(2, Dualidade.Rules.EnergyRules.ControlLevel(character.Sheet!));
        }
        Assert.Equal(2L, await Count(db, "generation_confirmed_candidates", campaign));
        Assert.Equal(1L, await Count(db, "generation_confirmation_receipts", campaign));
        Assert.True((await starter.Confirm(campaign, gm, draft, commit)).IsSuccess);
        Assert.Equal(JsonSerializer.Serialize(after), JsonSerializer.Serialize(await State(store, campaign)));
    }

    [PostgresFact]
    public Task ImmortalHumanLevelOneConfirmsHistoryAndInnate() => ConfirmImmortal(1, null);

    [PostgresFact]
    public Task ImmortalHumanLevelSixConfirmsHistoryAndInnate() => ConfirmImmortal(6, null);

    [PostgresFact]
    public Task ImmortalDivineUnawarenessConfirmsHistoryAndInnate() => ConfirmImmortal(6, "hybrid-divine-unawareness");

    [PostgresFact]
    public Task ImmortalDemonicAssimilationConfirmsHistoryAndInnate() => ConfirmImmortal(6, "hybrid-demonic-assimilation-empty");

    private static async Task ConfirmImmortal(int level, string? origin)
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var outsider = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Immortal confirmation", default);
        var state = await State(store, campaign);
        var commands = new CampaignService(store, new Codec(), TimeProvider.System);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"))).IsSuccess);
        state = await State(store, campaign);
        var choice = new InitialImmortal(0, "Momento QA", "Fonte QA", 5, true);
        var innate = new InitialNarrativeInnate(0, "Inata QA", "Conceito QA");
        var recipe = new GenerationQuickRequest(state.Revision, "42", 1, level, 1, 10000, .25m,
            OriginPreset: origin, InitialImmortals: [choice]);
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC A", "Private")];
        var draft = Guid.NewGuid();
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var saved = await drafts.Save(campaign, gm, new(draft, 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var before = JsonSerializer.Serialize(state);
        var service = new GenerationStarterConfirmation(store, TimeProvider.System);
        var command = Guid.NewGuid();
        var request = new GenerationStarterRequest(1, state.Revision, review, InitialInnates: [innate],
            InitialImmortals: [choice], ImmortalCommand: command);
        Assert.Equal("generation_immortal_invalid_plan", (await service.Prepare(campaign, gm, draft,
            request with { ImmortalCommand = null })).Error);
        Assert.Equal("generation_immortal_invalid_plan", (await service.Prepare(campaign, gm, draft,
            request with { ImmortalCommand = Guid.Empty })).Error);
        Assert.Equal("generation_immortal_invalid_plan", (await service.Prepare(campaign, gm, draft,
            request with { InitialImmortals = null })).Error);
        Assert.Equal("generation_immortal_invalid_plan", (await service.Prepare(campaign, gm, draft,
            request with { InitialImmortals = [choice with { AgeAtAcquisition = 6 }] })).Error);
        Assert.Equal("generation_innate_invalid_plan", (await service.Prepare(campaign, gm, draft,
            request with { InitialInnates = null })).Error);
        Assert.Equal("generation_innate_invalid_plan", (await service.Prepare(campaign, gm, draft,
            request with { InitialInnates = [innate with { Slot = 1 }] })).Error);
        Assert.Equal("generation_immortal_invalid_plan", (await service.Prepare(campaign, gm, draft,
            request with { InitialRelics = [] })).Error);
        Assert.Equal("generation_vox_access_unavailable", (await service.Prepare(campaign, gm, draft,
            request with { InitialVox = [] })).Error);
        Assert.Equal("not_found", (await service.Prepare(campaign, outsider, draft, request)).Error);
        var prepared = await service.Prepare(campaign, gm, draft, request);
        Assert.True(prepared.IsSuccess, prepared.Error);
        var row = Assert.Single(prepared.Value!.Candidates);
        Assert.Equal(innate, row.InitialInnate);
        Assert.Equal(new ImmortalAcquisition(command, choice.Moment, choice.Source, choice.AgeAtAcquisition, true), row.Immortality!.Acquisition);
        Assert.Null(row.InitialRelic);
        Assert.Null(row.AvatarAcquisition);
        Assert.Null(row.InitialFirstEcho);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        Assert.Equal(0L, await Count(db, "generation_confirmation_receipts", campaign));
        Assert.Equal(0L, await Count(db, "generation_confirmed_candidates", campaign));
        var commit = new GenerationStarterCommit(command, prepared.Value!.Seal, request);
        Assert.Equal("not_found", (await service.Confirm(campaign, outsider, draft, commit)).Error);
        Assert.Equal("generation_immortal_invalid_plan", (await service.Confirm(campaign, gm, draft,
            commit with { CommandId = Guid.NewGuid() })).Error);
        var changedCommand = Guid.NewGuid();
        Assert.Equal("starter_confirmation_preview_changed", (await service.Confirm(campaign, gm, draft,
            commit with { CommandId = changedCommand, Selection = request with { ImmortalCommand = changedCommand } })).Error);
        Assert.Equal("starter_confirmation_preview_changed", (await service.Confirm(campaign, gm, draft,
            commit with { Selection = request with { InitialInnates = [innate with { Name = "Alterada" }] } })).Error);
        Assert.Equal(before, JsonSerializer.Serialize(await State(store, campaign)));
        var attempts = await Task.WhenAll(service.Confirm(campaign, gm, draft, commit), service.Confirm(campaign, gm, draft, commit));
        Assert.All(attempts, result => Assert.True(result.IsSuccess, result.Error));
        Assert.Equal(JsonSerializer.Serialize(attempts[0].Value), JsonSerializer.Serialize(attempts[1].Value));
        var after = await State(store, campaign);
        Assert.Equal(state.Revision + 1, after.Revision);
        var character = Assert.Single(after.Characters);
        AssertConfirmedImmortal(after, character, choice, innate, command);
        var sheet = character.Sheet!;
        Assert.Equal(level, sheet.Level);
        Assert.Equal(row.Immortality, sheet.Immortality);
        var budget = Dualidade.Rules.SheetRules.Budget(level, 1);
        Assert.Equal(new SheetSpent(budget.Attributes, budget.Skills, budget.Masteries, budget.Talents), Dualidade.Rules.SheetRules.Spent(sheet));
        Assert.Equal(row.Hp, sheet.CurrentHp);
        Assert.Equal(row.Energy, sheet.CurrentEnergy);
        Assert.Equal(1, Dualidade.Rules.EnergyRules.ControlLevel(sheet));
        Assert.Null(sheet.History);
        Assert.Null(sheet.Resources!.RacialEffects);
        Assert.False(sheet.Resources!.PaidThisRound);
        Assert.False(sheet.Resources!.ActedThisRound);
        Assert.Equal(0, sheet.Resources!.Overload);
        Assert.Empty(sheet.Resources!.Health!.Parcels!);
        Assert.Empty(sheet.Resources!.Health!.Injuries!);
        Assert.Equal(origin is null ? RacialOrigin.Human : RacialOrigin.Hybrid, sheet.RacialIdentity!.Origin);
        if (origin == "hybrid-divine-unawareness")
        {
            Assert.Equal(RacialEnergyNature.Divine, sheet.RacialIdentity.Nature);
            Assert.Equal(HybridStage.Unawareness, sheet.RacialIdentity.Stage);
            Assert.Equal("Humano", sheet.Profile.ApparentRace);
        }
        if (origin == "hybrid-demonic-assimilation-empty")
        {
            Assert.Equal(RacialEnergyNature.Demonic, sheet.RacialIdentity.Nature);
            Assert.Equal(HybridStage.Assimilation, sheet.RacialIdentity.Stage);
            Assert.Equal("Humano", sheet.Profile.ApparentRace);
        }
        Assert.Single(after.Assets!.Souls!);
        Assert.Single(after.Assets!.Ownership!);
        Assert.Single(after.Assets!.Techniques!);
        Assert.Empty(after.Assets!.Bonds ?? []);
        Assert.Empty(after.Assets!.Catalog?.Manifestations ?? []);
        Assert.Empty(after.Assets!.Instances ?? []);
        Assert.Equal(1L, await Count(db, "generation_confirmation_receipts", campaign));
        Assert.Equal(1L, await Count(db, "generation_confirmed_candidates", campaign));
        Assert.Equal("generation_candidate_already_confirmed", (await drafts.PrepareRevisionCopy(campaign, gm, draft, 1, after.Revision)).Error);
        var refreshed = await drafts.Revalidate(campaign, gm, draft, new(1, after.Revision));
        Assert.True(refreshed.IsSuccess, refreshed.Error);
        Assert.Equal("generation_candidate_already_confirmed", (await service.Prepare(campaign, gm, draft,
            request with { ExpectedDraftRevision = 2, ExpectedCampaignRevision = after.Revision })).Error);
        Assert.Equal(JsonSerializer.Serialize(after), JsonSerializer.Serialize(await State(store, campaign)));
    }

    private static void AssertConfirmedImmortal(CampaignState state, CharacterRecord character, InitialImmortal choice,
        InitialNarrativeInnate innate, Guid command)
    {
        Assert.False(character.CampaignVisible);
        var sheet = character.Sheet!;
        var acquisition = new ImmortalAcquisition(command, choice.Moment, choice.Source, choice.AgeAtAcquisition, true);
        var expected = new ImmortalityState(acquisition, ImmortalHeartState.IntactInBody, ImmortalSurvival.HeartDependent,
            ImmortalRegeneration.HeartDependent, true);
        Assert.Equal(expected, sheet.Immortality);
        Assert.Equal(new ManagedTechniqueAccess(true, false), sheet.ManagedAccess);
        Assert.Equal(CharacterClass.Supernatural, Dualidade.Rules.SheetRules.Class(sheet));
        Assert.Equal(6, Dualidade.Rules.SheetRules.Cap(sheet));
        Assert.False(sheet.Secrets.Access?.FirstEcho == true);
        Assert.False(sheet.Secrets.Access?.Avatar == true);
        Assert.Null(sheet.AvatarAcquisition);
        Assert.Null(Dualidade.Rules.SheetRules.Project(sheet, false).Private);
        Assert.Equal(expected, Dualidade.Rules.SheetRules.Project(sheet, true).Private!.Immortality);
        var soul = Assert.Single(state.Assets!.Souls!, item => item.CharacterId == character.Id);
        var owner = Assert.Single(state.Assets!.Ownership!, item => item.SoulId == soul.Id);
        var technique = Assert.Single(state.Assets!.Techniques!, item => item.Id == owner.TechniqueId);
        Assert.Equal(innate.Name, technique.Name);
        Assert.Equal(innate.Concept, technique.Concept);
        Assert.Equal(AssetVisibility.MasterOnly, technique.Visibility);
        Assert.False(technique.Sealed);
        Assert.True(Dualidade.Rules.AssetEngine.TechniqueAccess(state.Assets!, technique.Id, character.Id));
        Assert.All(state.Characters.Where(other => other.Id != character.Id), other =>
            Assert.False(Dualidade.Rules.AssetEngine.TechniqueAccess(state.Assets!, technique.Id, other.Id)));
        var audit = Assert.Single(state.Audit, item => item.CommandId == command);
        Assert.Equal("ConfirmGeneration", audit.Action);
        using var detail = JsonDocument.Parse(audit.Detail!);
        var entry = Assert.Single(detail.RootElement.EnumerateArray().ToArray(), item =>
            item.GetProperty("CandidateId").GetString() == $"quick-{choice.Slot}");
        Assert.Equal(character.Id, entry.GetProperty("CharacterId").GetGuid());
        Assert.Equal(acquisition, entry.GetProperty("HistoricalImmortality").Deserialize<ImmortalAcquisition>());
    }

    [PostgresFact]
    public async Task ImmortalMultiSelectionAndContinuationPreserveIndividualHistoryAndInnates()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Immortal batch", default);
        var state = await State(store, campaign);
        var commands = new CampaignService(store, new Codec(), TimeProvider.System);
        Assert.True((await commands.Execute(campaign, gm, new(Guid.NewGuid(), state.Revision,
            CampaignAction.InstallReviewedStarterTalents, Reason: "experimental fixture"))).IsSuccess);
        state = await State(store, campaign);
        InitialImmortal[] choices = [new(0, "Momento A", "Fonte A", 5, true), new(1, "Momento B", "Fonte B", 15, true), new(2, "Momento C", "Fonte C", 40, true)];
        InitialNarrativeInnate[] innates = [new(0, "Inata A", "Conceito A"), new(1, "Inata B", "Conceito B"), new(2, "Inata C", "Conceito C")];
        var recipe = new GenerationQuickRequest(state.Revision, "42", 3, 6, 1, 10000, .25m, InitialImmortals: choices);
        GenerationQuickReviewRow[] review = [new(0, true, true, false, "NPC A"), new(1, true, false, false, "NPC B"), new(2, true, true, false, "NPC C")];
        var draft = Guid.NewGuid();
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var starter = new GenerationStarterConfirmation(store, TimeProvider.System);
        var saved = await drafts.Save(campaign, gm, new(draft, 0, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var command = Guid.NewGuid();
        var request = new GenerationStarterRequest(1, state.Revision, review, InitialInnates: [innates[2], innates[0]],
            InitialImmortals: [choices[2], choices[0]], ImmortalCommand: command);
        var prepared = await starter.Prepare(campaign, gm, draft, request);
        Assert.True(prepared.IsSuccess, prepared.Error);
        Assert.Equal(new[] { 0, 2 }, prepared.Value!.Candidates.Select(row => row.Slot).ToArray());
        Assert.Equal(JsonSerializer.Serialize(state), JsonSerializer.Serialize(await State(store, campaign)));
        var commit = new GenerationStarterCommit(command, prepared.Value!.Seal, request);
        Assert.True((await starter.Confirm(campaign, gm, draft, commit)).IsSuccess);
        state = await State(store, campaign);
        Assert.Equal(2, state.Characters.Count);
        Assert.DoesNotContain(state.Characters, ch => ch.Name == "NPC B");
        var a = Assert.Single(state.Characters, ch => ch.Name == "NPC A");
        var c = Assert.Single(state.Characters, ch => ch.Name == "NPC C");
        AssertConfirmedImmortal(state, a, choices[0], innates[0], command);
        AssertConfirmedImmortal(state, c, choices[2], innates[2], command);
        Assert.Equal(2L, await Count(db, "generation_confirmed_candidates", campaign));
        Assert.Equal(1L, await Count(db, "generation_confirmation_receipts", campaign));
        Assert.True((await starter.Confirm(campaign, gm, draft, commit)).IsSuccess);
        Assert.Equal(JsonSerializer.Serialize(state), JsonSerializer.Serialize(await State(store, campaign)));
        Assert.Equal("generation_candidate_already_confirmed", (await drafts.PrepareRevisionCopy(campaign, gm, draft, 1, state.Revision)).Error);
        var refreshed = await drafts.Revalidate(campaign, gm, draft, new(1, state.Revision));
        Assert.True(refreshed.IsSuccess, refreshed.Error);
        Assert.Equal(JsonSerializer.Serialize(saved.Value!.Preview.Candidates), JsonSerializer.Serialize(refreshed.Value!.Preview.Candidates));
        Assert.Equal(JsonSerializer.Serialize(saved.Value.Preview.ImmortalPlans), JsonSerializer.Serialize(refreshed.Value.Preview.ImmortalPlans));
        review = review.Select(row => row with { Selected = row.Slot != 2 }).ToArray();
        recipe = recipe with { ExpectedRevision = state.Revision };
        Assert.True((await drafts.Save(campaign, gm, new(draft, 2, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion))).IsSuccess);
        var mixed = new GenerationStarterRequest(3, state.Revision, review, InitialInnates: [innates[0], innates[1]],
            InitialImmortals: [choices[0], choices[1]], ImmortalCommand: Guid.NewGuid());
        Assert.Equal("generation_candidate_already_confirmed", (await starter.Prepare(campaign, gm, draft, mixed)).Error);
        Assert.Equal(JsonSerializer.Serialize(state), JsonSerializer.Serialize(await State(store, campaign)));
        review = review.Select(row => row with { Selected = row.Slot == 1 }).ToArray();
        Assert.True((await drafts.Save(campaign, gm, new(draft, 3, GenerationQuickPreview.Version, 1, recipe, review, SheetRules.MasteryBudgetVersion))).IsSuccess);
        var commandB = Guid.NewGuid();
        var next = new GenerationStarterRequest(4, state.Revision, review, InitialInnates: [innates[1]],
            InitialImmortals: [choices[1]], ImmortalCommand: commandB);
        var preparedB = await starter.Prepare(campaign, gm, draft, next);
        Assert.True(preparedB.IsSuccess, preparedB.Error);
        Assert.Equal(1, Assert.Single(preparedB.Value!.Candidates).Slot);
        Assert.True((await starter.Confirm(campaign, gm, draft, new(commandB, preparedB.Value!.Seal, next))).IsSuccess);
        var after = await State(store, campaign);
        Assert.Equal(3, after.Characters.Count);
        AssertConfirmedImmortal(after, Assert.Single(after.Characters, ch => ch.Name == "NPC B"), choices[1], innates[1], commandB);
        AssertConfirmedImmortal(after, Assert.Single(after.Characters, ch => ch.Id == a.Id), choices[0], innates[0], command);
        AssertConfirmedImmortal(after, Assert.Single(after.Characters, ch => ch.Id == c.Id), choices[2], innates[2], command);
        Assert.All(state.Assets!.Ownership!, item => Assert.Contains(item, after.Assets!.Ownership!));
        Assert.All(state.Assets!.Souls!, item => Assert.Contains(item, after.Assets!.Souls!));
        Assert.All(state.Assets!.Techniques!, item => Assert.Contains(item, after.Assets!.Techniques!));
        Assert.Equal(3, after.Assets!.Ownership!.Length);
        Assert.Equal(3, after.Assets!.Souls!.Length);
        Assert.Equal(3, after.Assets!.Techniques!.Length);
        Assert.Equal(3L, await Count(db, "generation_confirmed_candidates", campaign));
        Assert.Equal(2L, await Count(db, "generation_confirmation_receipts", campaign));
    }

    [PostgresFact]
    public async Task QuickDraftRebuildsOnServerPersistsReviewAndProtectsCampaign()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var outsider = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Quick draft", default);
        var other = await store.Create(outsider.Id, Guid.NewGuid(), "Other quick draft", default);
        var before = await State(store, campaign);
        var service = new GenerationQuickDrafts(new GenerationDraftService(store));
        var recipe = new GenerationQuickRequest(before.Revision, "18446744073709551615", 2, 4, 1, 10000, 0.25m);
        var input = new GenerationQuickDraftRequest(Guid.NewGuid(), 0, GenerationQuickPreview.Version, 1, recipe,
            [new(1, false, false, true), new(0, true, true, false, "Nome → 🐉", "Descrição")], SheetRules.MasteryBudgetVersion);
        Assert.Equal("not_found", (await service.Save(campaign, outsider, input)).Error);
        Assert.Equal("invalid_generation_quick_review", (await service.Save(campaign, gm, input with { Review = [new(0, true, true, true), new(1, false, false, false)] })).Error);
        Assert.Equal("generation_quick_draft_version_invalid", (await service.Save(campaign, gm, input with { RecipeVersion = "old" })).Error);
        Assert.Equal(0L, await Count(db, "generation_draft_revisions", campaign));
        var saved = await service.Save(campaign, gm, input);
        Assert.True(saved.IsSuccess, saved.Error);
        var first = saved.Value!;
        Assert.Equal(1L, first.DraftRevision);
        Assert.False(first.RequiresRevalidation);
        Assert.Equal("Nome → 🐉", first.Review[0].Name);
        Assert.Contains("confirmation", first.Preview.Pending);
        Assert.Equal(JsonSerializer.Serialize(GenerationQuickPreview.Build(before, gm.Id, recipe).Value), JsonSerializer.Serialize(first.Preview));
        Assert.Equal(1L, (await service.Save(campaign, gm, input)).Value!.DraftRevision);
        var loaded = await new GenerationQuickDrafts(new GenerationDraftService(new CampaignStore(db))).Read(campaign, gm, input.DraftId);
        Assert.Equal(JsonSerializer.Serialize(first), JsonSerializer.Serialize(loaded.Value));
        Assert.Equal("not_found", (await service.Read(campaign, outsider, input.DraftId)).Error);
        Assert.Equal("not_found", (await service.Read(other, outsider, input.DraftId)).Error);
        Assert.Equal("stale_generation_draft_revision", (await service.Save(campaign, gm, input with { Review = [new(0, false, false, false), new(1, false, false, false)] })).Error);
        Assert.Equal(1L, await Count(db, "generation_draft_revisions", campaign));
        Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(await State(store, campaign)));
        var campaigns = new CampaignService(store, new Codec(), TimeProvider.System);
        Assert.True((await campaigns.Execute(campaign, gm, new(Guid.NewGuid(), before.Revision, CampaignAction.RenameCampaign, Name: "New revision"))).IsSuccess);
        Assert.True((await service.Read(campaign, gm, input.DraftId)).Value!.RequiresRevalidation);
        Assert.Equal("stale_revision", (await service.Save(campaign, gm, input with { ExpectedDraftRevision = 1 })).Error);
    }

    [PostgresFact]
    public async Task LegacyQuickDraftIsReadableButCannotBeRevalidatedCopiedSavedOrConfirmedAfterMasteryBudgetChange()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Legacy mastery preview", default);
        var before = await State(store, campaign);
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var draftId = Guid.NewGuid();
        var recipe = new GenerationQuickRequest(before.Revision, "42", 2, 1, 1, 10000, 0.25m);
        var review = new[] { new GenerationQuickReviewRow(0, true, true, false, "Nome histórico", "Descrição histórica"),
            new GenerationQuickReviewRow(1, false, false, false) };
        var input = new GenerationQuickDraftRequest(draftId, 0, GenerationQuickPreview.Version, 1, recipe, review,
            SheetRules.MasteryBudgetVersion);
        var saved = await drafts.Save(campaign, gm, input);
        Assert.True(saved.IsSuccess, saved.Error);
        Assert.Equal(2, saved.Value!.Preview.Budget.Masteries);
        Assert.Equal(SheetRules.MasteryBudgetVersion, saved.Value.Preview.MasteryBudgetVersion);
        Assert.Equal("generation_quick_draft_mastery_budget_version_invalid",
            (await drafts.Save(campaign, gm, input with { MasteryBudgetVersion = null })).Error);

        var documentService = new GenerationDraftService(store);
        var document = (await documentService.Read(campaign, gm, draftId)).Value!.Document;
        var json = JsonNode.Parse(document.SnapshotJson)!.AsObject();
        json["Preview"]!.AsObject().Remove("MasteryBudgetVersion");
        var legacyJson = json.ToJsonString();
        var legacyHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(legacyJson)));
        await using (var connection = await db.OpenConnectionAsync())
        await using (var transaction = await connection.BeginTransactionAsync())
        {
            await using var update = new NpgsqlCommand("UPDATE generation_draft_revisions SET snapshot_json=$1,snapshot_hash=$2 WHERE campaign_id=$3 AND draft_id=$4 AND revision=$5", connection, transaction);
            update.Parameters.AddWithValue(legacyJson); update.Parameters.AddWithValue(legacyHash);
            update.Parameters.AddWithValue(campaign); update.Parameters.AddWithValue(draftId); update.Parameters.AddWithValue(document.Revision);
            Assert.Equal(1, await update.ExecuteNonQueryAsync());
            await transaction.CommitAsync();
        }

        var reopened = await new GenerationQuickDrafts(new GenerationDraftService(new CampaignStore(db))).Read(campaign, gm, draftId);
        Assert.True(reopened.IsSuccess, reopened.Error);
        Assert.True(reopened.Value!.RequiresRevalidation);
        Assert.Equal("mastery_budget_version_changed", reopened.Value.StaleReason);
        Assert.Null(reopened.Value.Preview.MasteryBudgetVersion);
        Assert.Equal("Nome histórico", reopened.Value.Review[0].Name);
        Assert.True(reopened.Value.Review[0].Favorite);
        var page = await drafts.List(campaign, gm);
        Assert.True(page.IsSuccess, page.Error);
        Assert.Equal("mastery_budget_version_changed", Assert.Single(page.Value!.Items).StaleReason);

        Assert.Equal("generation_quick_draft_mastery_budget_version_invalid",
            (await drafts.Revalidate(campaign, gm, draftId, new(1, before.Revision))).Error);
        Assert.Equal("generation_quick_draft_mastery_budget_version_invalid",
            (await drafts.PrepareRevisionCopy(campaign, gm, draftId, 1, before.Revision)).Error);
        Assert.Equal("generation_quick_draft_mastery_budget_version_invalid",
            (await new GenerationQuickConfirmationReadiness(store).Inspect(campaign, gm, draftId,
                new(1, before.Revision, review))).Error);
        Assert.Equal("generation_quick_draft_mastery_budget_version_invalid",
            (await new GenerationStarterConfirmation(store, TimeProvider.System).Prepare(campaign, gm, draftId,
                new(1, before.Revision, review))).Error);
        Assert.Equal("generation_quick_draft_mastery_budget_version_invalid",
            (await drafts.Save(campaign, gm, input with { ExpectedDraftRevision = 1 })).Error);
        Assert.Equal(1L, await Count(db, "generation_draft_revisions", campaign));
        Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(await State(store, campaign)));
    }

    [PostgresFact]
    public async Task ConfirmationReadinessRebuildsSavedSelectionAndNeverCreatesCharacters()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var outsider = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Confirmation readiness", default);
        var other = await store.Create(gm.Id, Guid.NewGuid(), "Other readiness", default);
        var before = await State(store, campaign);
        var drafts = new GenerationQuickDrafts(new GenerationDraftService(store));
        var review = new GenerationQuickReviewRow[] { new(0, true, true, false, "Privado"), new(1, false, true, false, " ", "Descrição"), new(2, false, false, true) };
        var input = new GenerationQuickDraftRequest(Guid.NewGuid(), 0, GenerationQuickPreview.Version, 1,
            new(before.Revision, "42", 3, 4, 1, 10000, 0.25m), review, SheetRules.MasteryBudgetVersion);
        Assert.True((await drafts.Save(campaign, gm, input)).IsSuccess);
        var check = new GenerationQuickConfirmationReadiness(store);
        var request = new GenerationQuickReadinessRequest(1, before.Revision, review);
        var result = await check.Inspect(campaign, gm, input.DraftId, request);
        Assert.True(result.IsSuccess, result.Error);
        var report = result.Value!;
        Assert.False(report.CanConfirm);
        Assert.Equal(new[] { 0, 1 }, report.Selected.Select(row => row.Slot));
        Assert.All(report.Selected, row => Assert.Equal(16, row.TalentPointsRequired));
        Assert.Contains("talent_generation_evidence_unavailable", report.Blockers);
        Assert.Contains("confirmation", report.Pending);
        Assert.Equal(0, report.TalentDefinitionsWithGenerationEvidence);
        Assert.DoesNotContain("name_required_or_invalid", report.Selected[0].Blockers);
        Assert.Contains("name_required_or_invalid", report.Selected[1].Blockers);
        Assert.Contains("description_mapping_unavailable", report.Selected[1].Blockers);
        Assert.Equal("not_found", (await check.Inspect(campaign, outsider, input.DraftId, request with { ExpectedDraftRevision = -1 })).Error);
        Assert.Equal("not_found", (await check.Inspect(other, gm, input.DraftId, request)).Error);
        Assert.Equal("stale_generation_draft_revision", (await check.Inspect(campaign, gm, input.DraftId, request with { ExpectedDraftRevision = 2 })).Error);
        Assert.Equal("generation_quick_readiness_unsaved_review", (await check.Inspect(campaign, gm, input.DraftId,
            request with { Review = [review[0] with { Name = "Changed" }, review[1], review[2]] })).Error);
        Assert.Equal("stale_revision", (await check.Inspect(campaign, gm, input.DraftId, request with { ExpectedCampaignRevision = -1 })).Error);
        Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(await State(store, campaign)));
        Assert.Equal(1L, await Count(db, "generation_draft_revisions", campaign));
        Assert.Equal(0L, await Count(db, "generation_confirmation_receipts", campaign));
        Assert.Equal(0L, await Count(db, "generation_confirmed_candidates", campaign));
        var emptyReview = review.Select(row => row with { Selected = false }).ToArray();
        Assert.True((await drafts.Save(campaign, gm, input with { ExpectedDraftRevision = 1, Review = emptyReview })).IsSuccess);
        var empty = (await check.Inspect(campaign, gm, input.DraftId, request with { ExpectedDraftRevision = 2, Review = emptyReview })).Value!;
        Assert.Empty(empty.Selected);
        Assert.Contains("selection_empty", empty.Blockers);
        Assert.False(empty.CanConfirm);
    }

    [PostgresFact]
    public async Task ConfirmationReadinessRejectsNonReproducibleStoredPreview()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Changed readiness", default);
        var state = await State(store, campaign);
        var drafts = new GenerationDraftService(store);
        var preview = GenerationQuickPreview.Build(state, gm.Id, new(state.Revision, "42", 1, 1, 1, 10000, 0.25m)).Value!;
        var review = new GenerationQuickReviewRow[] { new(0, false, true, false, "NPC") };
        var id = Guid.NewGuid();
        // Even a correctly hashed server document must reproduce its mechanical contents.
        var altered = new GenerationQuickDraftSnapshot("quick-partial-review-v1", preview with { Seed = "43" }, review);
        Assert.True((await drafts.Save(campaign, gm, new(id, 0, state.Revision, 1, JsonSerializer.Serialize(altered)))).IsSuccess);
        var check = new GenerationQuickConfirmationReadiness(store);
        Assert.Equal("generation_quick_draft_content_changed", (await check.Inspect(campaign, gm, id, new(1, state.Revision, review))).Error);
        Assert.Equal(JsonSerializer.Serialize(state), JsonSerializer.Serialize(await State(store, campaign)));
        Assert.Equal(0L, await Count(db, "generation_confirmation_receipts", campaign));
    }

    [PostgresFact]
    public async Task QuickDraftListIsPrivatePagedLatestOnlyAndDoesNotChangeCampaign()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var outsider = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Quick draft list", default);
        var other = await store.Create(gm.Id, Guid.NewGuid(), "Other draft list", default);
        var drafts = new GenerationDraftService(store);
        var service = new GenerationQuickDrafts(drafts);
        var recipe = new GenerationQuickRequest(0, "42", 1, 1, 1, 10000, 0.25m);
        var firstId = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var rawId = Guid.Parse("00000000-0000-0000-0000-000000000002");
        var lastId = Guid.Parse("00000000-0000-0000-0000-000000000003");
        var input = new GenerationQuickDraftRequest(firstId, 0, GenerationQuickPreview.Version, 1, recipe,
            [new(0, false, false, false)], SheetRules.MasteryBudgetVersion);
        var frozen = JsonSerializer.Serialize(await State(store, campaign));
        Assert.True((await service.Save(campaign, gm, input)).IsSuccess);
        Assert.True((await service.Save(campaign, gm, input with
        {
            ExpectedDraftRevision = 1,
            Review = [new(0, true, true, false, "PRIVATE_NAME", "PRIVATE_DESCRIPTION")]
        })).IsSuccess);
        Assert.True((await drafts.Save(campaign, gm, new(rawId, 0, 0, 1, "{}"))).IsSuccess);
        Assert.True((await service.Save(campaign, gm, input with { DraftId = lastId })).IsSuccess);
        Assert.True((await service.Save(other, gm, input with { DraftId = rawId })).IsSuccess);
        Assert.Equal("not_found", (await service.List(campaign, outsider, limit: 0)).Error);
        Assert.Equal("invalid_generation_draft_page", (await service.List(campaign, gm, limit: 21)).Error);
        var first = (await service.List(campaign, gm, limit: 1)).Value!;
        var summary = Assert.Single(first.Items);
        Assert.Equal(firstId, summary.DraftId);
        Assert.Equal(2L, summary.DraftRevision);
        Assert.Equal(1, summary.Selected);
        Assert.Equal(1, summary.Favorites);
        Assert.False(summary.RequiresRevalidation);
        Assert.DoesNotContain("PRIVATE_", JsonSerializer.Serialize(first));
        Assert.Equal(firstId, first.Next);
        var skipped = (await service.List(campaign, gm, first.Next, 1)).Value!;
        Assert.Empty(skipped.Items);
        Assert.Equal(rawId, skipped.Next);
        var last = (await service.List(campaign, gm, skipped.Next, 1)).Value!;
        Assert.Equal(lastId, Assert.Single(last.Items).DraftId);
        Assert.Null(last.Next);
        Assert.Equal(rawId, Assert.Single((await service.List(other, gm)).Value!.Items).DraftId);
        Assert.Equal(4L, await Count(db, "generation_draft_revisions", campaign));
        Assert.Equal(frozen, JsonSerializer.Serialize(await State(store, campaign)));
        var campaigns = new CampaignService(store, new Codec(), TimeProvider.System);
        Assert.True((await campaigns.Execute(campaign, gm, new(Guid.NewGuid(), 0, CampaignAction.RenameCampaign, Name: "Changed"))).IsSuccess);
        Assert.All((await service.List(campaign, gm)).Value!.Items, item => Assert.True(item.RequiresRevalidation));
    }

    [PostgresFact]
    public async Task QuickDraftRevalidationPreservesReviewAndRejectsChangedMechanicalContent()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var outsider = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Revalidation fixture", default);
        var drafts = new GenerationDraftService(store);
        var service = new GenerationQuickDrafts(drafts);
        var input = new GenerationQuickDraftRequest(Guid.NewGuid(), 0, GenerationQuickPreview.Version, 1,
            new(0, "42", 2, 4, 1, 10000, 0.25m), [new(0, true, true, false, "Privado"), new(1, false, false, true)], SheetRules.MasteryBudgetVersion);
        var original = (await service.Save(campaign, gm, input)).Value!;
        var firstDocument = (await drafts.Read(campaign, gm, input.DraftId)).Value!.Document;
        Assert.Equal("generation_quick_draft_already_current", (await service.Revalidate(campaign, gm, input.DraftId, new(1, 0))).Error);
        Assert.Equal("generation_quick_draft_revalidation_required", (await service.Save(campaign, gm,
            input with { ExpectedDraftRevision = 1, Recipe = input.Recipe with { Seed = "43" } })).Error);
        var campaigns = new CampaignService(store, new Codec(), TimeProvider.System);
        Assert.True((await campaigns.Execute(campaign, gm, new(Guid.NewGuid(), 0, CampaignAction.RenameCampaign, Name: "Renamed"))).IsSuccess);
        var frozen = JsonSerializer.Serialize(await State(store, campaign));
        Assert.Equal("not_found", (await service.Revalidate(campaign, outsider, input.DraftId, new(1, 1))).Error);
        Assert.Equal("not_found", (await service.Revalidate(campaign, gm, Guid.NewGuid(), new(1, 1))).Error);
        Assert.Equal("stale_revision", (await service.Revalidate(campaign, gm, input.DraftId, new(1, 0))).Error);
        Assert.Equal("generation_quick_draft_revalidation_required", (await service.Save(campaign, gm,
            input with { ExpectedDraftRevision = 1, Recipe = input.Recipe with { ExpectedRevision = 1 } })).Error);
        var attempts = await Task.WhenAll(service.Revalidate(campaign, gm, input.DraftId, new(1, 1)),
            service.Revalidate(campaign, gm, input.DraftId, new(1, 1)));
        Assert.All(attempts, attempt => Assert.True(attempt.IsSuccess, attempt.Error));
        var updated = attempts[0].Value!;
        Assert.Equal(2L, updated.DraftRevision);
        Assert.False(updated.RequiresRevalidation);
        Assert.Equal(JsonSerializer.Serialize(original.Preview with { CampaignRevision = 1 }), JsonSerializer.Serialize(updated.Preview));
        Assert.Equal(original.Review, updated.Review);
        Assert.Equal(2L, await Count(db, "generation_draft_revisions", campaign));
        Assert.Equal(frozen, JsonSerializer.Serialize(await State(store, campaign)));
        await using (var query = db.CreateCommand("SELECT snapshot_hash FROM generation_draft_revisions WHERE campaign_id=$1 AND revision=1"))
        {
            query.Parameters.AddWithValue(campaign);
            Assert.Equal(firstDocument.SnapshotHash, (string?)await query.ExecuteScalarAsync());
        }
        Assert.True((await campaigns.Execute(campaign, gm, new(Guid.NewGuid(), 1, CampaignAction.SetMasteryCosts,
            MasteryRankCosts: [0, 1, 2, 3, 4, 5], Reason: "fixture"))).IsSuccess);
        var changed = JsonSerializer.Serialize(await State(store, campaign));
        Assert.Equal("generation_quick_draft_content_changed", (await service.Revalidate(campaign, gm, input.DraftId, new(2, 2))).Error);
        Assert.True((await service.Read(campaign, gm, input.DraftId)).Value!.RequiresRevalidation);
        Assert.Equal(2L, await Count(db, "generation_draft_revisions", campaign));
        Assert.Equal(changed, JsonSerializer.Serialize(await State(store, campaign)));
    }

    [PostgresFact]
    public async Task QuickRegenerationBranchPersistsAndRevalidatesWithoutReplacingOriginal()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var outsider = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Quick branch", default);
        var before = await State(store, campaign);
        var service = new GenerationQuickDrafts(new GenerationDraftService(store));
        var recipe = new GenerationQuickRequest(before.Revision, "1", 2, 4, 1, 10000, 0.25m);
        var input = new GenerationQuickDraftRequest(Guid.NewGuid(), 0, GenerationQuickPreview.Version, 1, recipe,
            [new(0, true, true, false, "Same individual"), new(1, false, false, false)], SheetRules.MasteryBudgetVersion);
        var first = await service.Save(campaign, gm, input);
        Assert.True(first.IsSuccess, first.Error);
        var regenerated = input with { Recipe = recipe with { SeedOverrides = [new(0, "2", "3")] } };
        Assert.Equal("generation_quick_draft_revalidation_required", (await service.Save(campaign, gm,
            regenerated with { ExpectedDraftRevision = 1 })).Error);
        var branch = regenerated with { DraftId = Guid.NewGuid() };
        Assert.Equal("not_found", (await service.Save(campaign, outsider, branch)).Error);
        var saved = await service.Save(campaign, gm, branch);
        Assert.True(saved.IsSuccess, saved.Error);
        Assert.Equal("3", Assert.Single(saved.Value!.Preview.SeedOverrides!).MasteriesSeed);
        Assert.Equal(first.Value!.Review, saved.Value!.Review);
        Assert.Equal(JsonSerializer.Serialize(first.Value), JsonSerializer.Serialize((await service.Read(campaign, gm, input.DraftId)).Value));
        Assert.Equal(JsonSerializer.Serialize(before), JsonSerializer.Serialize(await State(store, campaign)));
        var campaigns = new CampaignService(store, new Codec(), TimeProvider.System);
        Assert.True((await campaigns.Execute(campaign, gm, new(Guid.NewGuid(), before.Revision, CampaignAction.RenameCampaign, Name: "Changed"))).IsSuccess);
        var revision = (await State(store, campaign)).Revision;
        var updated = await service.Revalidate(campaign, gm, branch.DraftId, new(1, revision));
        Assert.True(updated.IsSuccess, updated.Error);
        Assert.Equal(JsonSerializer.Serialize(saved.Value!.Preview with { CampaignRevision = revision }), JsonSerializer.Serialize(updated.Value!.Preview));
        Assert.Equal(3L, await Count(db, "generation_draft_revisions", campaign));
    }

    [PostgresFact]
    public async Task QuickDraftCannotReadOrReplaceOtherDocumentKinds()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Other document kind", default);
        var drafts = new GenerationDraftService(store);
        var id = Guid.NewGuid();
        var raw = new GenerationDraftWrite(id, 0, 0, 1, "{}");
        Assert.True((await drafts.Save(campaign, gm, raw)).IsSuccess);
        var service = new GenerationQuickDrafts(drafts);
        Assert.Equal("generation_quick_draft_format_invalid", (await service.Read(campaign, gm, id)).Error);
        var input = new GenerationQuickDraftRequest(id, 1, GenerationQuickPreview.Version, 1,
            new(0, "1", 1, 1, 1, 10000, 0.25m), [new(0, false, false, false)], SheetRules.MasteryBudgetVersion);
        Assert.Equal("generation_quick_draft_format_invalid", (await service.Save(campaign, gm, input)).Error);
        Assert.Equal("{}", (await drafts.Read(campaign, gm, id)).Value!.Document.SnapshotJson);
        Assert.Equal(1L, await Count(db, "generation_draft_revisions", campaign));
    }

    [PostgresFact]
    public async Task FailedAppendRollsBackAndInvalidStoredDigestCannotBeReadOrOverwritten()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var store = new CampaignStore(db);
        var service = new GenerationDraftService(store);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Rollback fixture", default);
        var frozen = JsonSerializer.Serialize(await State(store, campaign));
        var input = new GenerationDraftWrite(Guid.NewGuid(), 0, 0, 1, "{}");
        Assert.True((await service.Save(campaign, gm, input)).IsSuccess);
        await using (var fail = db.CreateCommand("ALTER TABLE generation_draft_revisions ADD CONSTRAINT fixture_draft_reject CHECK(false) NOT VALID"))
            await fail.ExecuteNonQueryAsync();
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => service.Save(campaign, gm, input with { ExpectedRevision = 1, SnapshotJson = "{\"v\":2}" }));
            Assert.Equal(1L, await Count(db, "generation_draft_revisions", campaign));
            Assert.Equal(frozen, JsonSerializer.Serialize(await State(store, campaign)));
        }
        finally
        {
            await using var cleanup = db.CreateCommand("ALTER TABLE generation_draft_revisions DROP CONSTRAINT fixture_draft_reject");
            await cleanup.ExecuteNonQueryAsync();
        }
        await using (var tamper = db.CreateCommand("UPDATE generation_draft_revisions SET snapshot_hash=repeat('0',64) WHERE campaign_id=$1"))
        {
            tamper.Parameters.AddWithValue(campaign);
            await tamper.ExecuteNonQueryAsync();
        }
        Assert.Equal("generation_draft_integrity_invalid", (await service.Read(campaign, gm, input.DraftId)).Error);
        Assert.Equal("generation_draft_integrity_invalid", (await service.Save(campaign, gm, input with { ExpectedRevision = 1 })).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(await State(store, campaign)));
    }

    [PostgresFact]
    public async Task HistoricalRevisionCopyRebuildsWithoutWritingAndPreservesOriginalHistory()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await User(db);
        var outsider = await User(db);
        var store = new CampaignStore(db);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Historical copy", default);
        var other = await store.Create(gm.Id, Guid.NewGuid(), "Other historical copy", default);
        var service = new GenerationQuickDrafts(new GenerationDraftService(store));
        var recipe = new GenerationQuickRequest(0, "42", 1, 1, 1, 10000, 0.25m,
            SkillPriorities: ["stealth"], MasteryPriorities: ["martial-arts"],
            Limits: new([new(AttributeKind.Strength, Maximum: 3)], [new("medicine", Excluded: true)]));
        var input = new GenerationQuickDraftRequest(Guid.NewGuid(), 0, GenerationQuickPreview.Version, 1, recipe,
            [new(0, true, true, false, "First", "Original")], SheetRules.MasteryBudgetVersion);
        var original = await service.Save(campaign, gm, input);
        Assert.True(original.IsSuccess, original.Error);
        Assert.NotNull(original.Value!.Preview.Limits);
        var readiness = await new GenerationQuickConfirmationReadiness(store).Inspect(campaign, gm, input.DraftId, new(1, 0, input.Review));
        Assert.True(readiness.IsSuccess, readiness.Error);
        var latest = await service.Save(campaign, gm, input with
        {
            ExpectedDraftRevision = 1,
            Review = [new(0, false, false, false, "Second", "Changed")]
        });
        Assert.True(latest.IsSuccess, latest.Error);
        Assert.Equal("not_found", (await service.PrepareRevisionCopy(campaign, outsider, input.DraftId, -1, -1)).Error);
        Assert.Equal("not_found", (await service.PrepareRevisionCopy(other, gm, input.DraftId, 1, 0)).Error);
        Assert.Equal("not_found", (await service.PrepareRevisionCopy(campaign, gm, input.DraftId, 3, 0)).Error);
        Assert.Equal("invalid_generation_draft", (await service.PrepareRevisionCopy(campaign, gm, input.DraftId, 0, 0)).Error);
        var campaigns = new CampaignService(store, new Codec(), TimeProvider.System);
        Assert.True((await campaigns.Execute(campaign, gm, new(Guid.NewGuid(), 0, CampaignAction.RenameCampaign, Name: "Changed"))).IsSuccess);
        var frozen = JsonSerializer.Serialize(await State(store, campaign));
        Assert.Equal("stale_revision", (await service.PrepareRevisionCopy(campaign, gm, input.DraftId, 1, 0)).Error);
        var copy = await service.PrepareRevisionCopy(campaign, gm, input.DraftId, 1, 1);
        Assert.True(copy.IsSuccess, copy.Error);
        Assert.Equal(1L, copy.Value!.DraftRevision);
        Assert.False(copy.Value.RequiresRevalidation);
        Assert.Equal(input.Review, copy.Value.Review);
        Assert.Equal(JsonSerializer.Serialize(original.Value!.Preview with { CampaignRevision = 1 }),
            JsonSerializer.Serialize(copy.Value.Preview));
        Assert.Equal(2L, await Count(db, "generation_draft_revisions", campaign));
        var current = (await service.Read(campaign, gm, input.DraftId)).Value!;
        Assert.Equal(2L, current.DraftRevision);
        Assert.Equal(latest.Value!.Review, current.Review);
        var branch = await service.Save(campaign, gm, input with { DraftId = Guid.NewGuid(), Recipe = recipe with { ExpectedRevision = 1 } });
        Assert.True(branch.IsSuccess, branch.Error);
        Assert.Equal(1L, branch.Value!.DraftRevision);
        Assert.NotEqual(input.DraftId, branch.Value.DraftId);
        Assert.Equal(3L, await Count(db, "generation_draft_revisions", campaign));
        var revalidated = await service.Revalidate(campaign, gm, input.DraftId, new(2, 1));
        Assert.True(revalidated.IsSuccess, revalidated.Error);
        Assert.Equal(JsonSerializer.Serialize(copy.Value.Preview), JsonSerializer.Serialize(revalidated.Value!.Preview));
        Assert.Equal(frozen, JsonSerializer.Serialize(await State(store, campaign)));
    }

}
