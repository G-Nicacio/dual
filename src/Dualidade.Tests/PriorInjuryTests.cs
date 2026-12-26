using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

// D09-123: lesão antiga sorteada, só com autorização do mestre e sem penalidade criada pelo gerador.
[Collection("PostgreSQL")]
public sealed class PriorInjuryTests
{
    private static readonly GenerationSeed Seed = new(42, 1, "rules", "catalog", "template");
    private static PriorInjuryRecipe Recipe(decimal percent, params int[] weights) => new(percent, [.. Enum.GetValues<PriorInjuryKind>().Select((kind, index) => new PriorInjuryWeight(kind, weights.Length == 0 ? 1 : index < weights.Length ? weights[index] : 0))]);
    private static CandidateAttributes Candidate(RacialOrigin origin = RacialOrigin.Human, RacialEnergyNature? nature = null, HybridStage? stage = null)
    {
        const string Source = "Fixture";
        var evidence = origin != RacialOrigin.Hybrid ? null : new VerifiedCandidateIdentity("npc", origin, Source, HybridStage: new(new(origin, nature, stage, Source),
            stage is HybridStage.Acceptance or HybridStage.Assimilation ? [] : null));
        var built = CandidateAttributeGeneration.Build(new("npc", origin, origin is RacialOrigin.Human or RacialOrigin.Hybrid ? CharacterClass.Martial : CharacterClass.Supernatural, 1, "Fixture", nature, stage),
            new(1, FixedEnergyStock: 0), Seed, "r", 0, identityEvidence: evidence);
        Assert.True(built.IsSuccess, built.Error);
        return built.Value!;
    }
    private static PriorInjuryOutcome? Draw(CandidateAttributes candidate, PriorInjuryRecipe recipe, int slot, params (string, string)[] existing) =>
        PriorInjury.Draw(candidate, recipe, existing, 10, Seed, "r", (ulong)slot);

    [Fact]
    public void TheChanceAndTheTypedWeightsAreTheOnesDrawn()
    {
        var human = Candidate();
        const int Slots = 100_000;
        Assert.InRange(Enumerable.Range(0, Slots).Count(slot => Draw(human, Recipe(.5m), slot) is not null), 390, 610);
        var kinds = Enumerable.Range(0, 8_000).Select(slot => Draw(human, Recipe(100, 1, 0, 2, 1), slot)!).ToArray();
        Assert.All(kinds, item => Assert.Null(item.Problem));
        Assert.InRange(kinds.Count(item => item.Kind == PriorInjuryKind.OldScar), 1_800, 2_200);
        Assert.Equal(0, kinds.Count(item => item.Kind == PriorInjuryKind.LostFinger));
        Assert.InRange(kinds.Count(item => item.Kind == PriorInjuryKind.BlindEye), 3_780, 4_220);
        Assert.Equal(10, Enumerable.Range(0, 200).Select(slot => Draw(human, Recipe(100), slot)!).Select(item => (item.Region, item.Condition)).Distinct().Count());
        Assert.Equal(Draw(human, Recipe(100), 3), Draw(human, Recipe(100), 3));
    }

    // Tabela do parecer de 26/12/2026: 0,5% por NPC, dividido pelos pesos. Medido só entre os que tiveram o evento.
    [Fact]
    public void TheApprovedWeightsSplitOneEventIntoTenConditions()
    {
        Assert.Equal((10, 100), (PriorInjury.DefaultWeights.Length, PriorInjury.DefaultWeights.Sum(item => item.Weight)));
        Assert.Equal([(PriorInjuryKind.OldScar, 70), (PriorInjuryKind.LostFinger, 10), (PriorInjuryKind.BlindEye, 4), (PriorInjuryKind.ImpairedLeg, 7), (PriorInjuryKind.DeafEar, 3), (PriorInjuryKind.LostHand, 2),
            (PriorInjuryKind.LostArm, 1), (PriorInjuryKind.LostLeg, 1), (PriorInjuryKind.BlindBothEyes, 1), (PriorInjuryKind.DeafBothEars, 1)], PriorInjury.DefaultWeights.Select(item => (item.Kind, item.Weight)));
        var human = Candidate(); var approved = new PriorInjuryRecipe(100, PriorInjury.DefaultWeights);
        const int Slots = 40_000;
        var drawn = Enumerable.Range(0, Slots).Select(slot => Draw(human, approved, slot)!).GroupBy(item => item.Kind).ToDictionary(group => group.Key, group => group.Count());
        // Cinco desvios-padrão da binomial de cada condição.
        foreach (var (kind, weight) in PriorInjury.DefaultWeights.Select(item => (item.Kind, item.Weight / 100.0)))
            Assert.InRange(drawn[kind], Slots * weight - 5 * Math.Sqrt(Slots * weight * (1 - weight)), Slots * weight + 5 * Math.Sqrt(Slots * weight * (1 - weight)));
        // Mudar os pesos não muda quem recebe o evento, só qual condição sai.
        int[] Who(PriorInjuryRecipe recipe) => [.. Enumerable.Range(0, 20_000).Where(slot => Draw(human, recipe, slot) is not null)];
        Assert.Equal(Who(new(.5m, PriorInjury.DefaultWeights)), Who(Recipe(.5m, 0, 1)));
    }

    [Theory]
    [InlineData(RacialOrigin.Human, null, null, false)]
    [InlineData(RacialOrigin.PureGoddess, RacialEnergyNature.Divine, null, false)]
    [InlineData(RacialOrigin.Hybrid, RacialEnergyNature.Divine, HybridStage.Coexistence, false)]
    [InlineData(RacialOrigin.Hybrid, RacialEnergyNature.Divine, HybridStage.Assimilation, false)]
    [InlineData(RacialOrigin.PureDemon, RacialEnergyNature.Demonic, null, true)]
    [InlineData(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Assimilation, true)]
    [InlineData(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Unawareness, false)]
    [InlineData(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Conflict, false)]
    [InlineData(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Coexistence, false)]
    [InlineData(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Acceptance, false)]
    public void TheBodyDecidesNotTheRace(RacialOrigin origin, RacialEnergyNature? nature, HybridStage? stage, bool regenerates)
    {
        var candidate = Candidate(origin, nature, stage);
        Assert.All(Enumerable.Range(0, 50), slot => Assert.Equal(regenerates ? PriorInjuryProblem.Regeneration : null, Draw(candidate, Recipe(100), slot)!.Problem));
        Assert.Equal(regenerates ? PriorInjuryProblem.Regeneration : null, PriorInjury.Unavailable(candidate));
    }

    [Fact]
    public void WhatTheMasterTypedIsKeptAndTheDrawnOneIsNotRepeated()
    {
        var human = Candidate();
        var drawn = Draw(human, Recipe(100), 0)!;
        Assert.Equal(PriorInjuryProblem.Registered, Draw(human, Recipe(100), 0, (drawn.Region, drawn.Condition))!.Problem);
        Assert.Null(Draw(human, Recipe(100), 0, (drawn.Region, "outra"))!.Problem);
        Assert.Equal(PriorInjuryProblem.Registered, Draw(human, Recipe(100), 0, [.. Enumerable.Range(0, 10).Select(index => ($"r{index}", "c"))])!.Problem);
    }

    [Fact]
    public void AMissingWeightIsRefusedInsteadOfAssumed()
    {
        Assert.True(PriorInjury.Valid(Recipe(.5m)));
        Assert.True(PriorInjury.Valid(new(100, [.. Recipe(1).Weights.Select(item => item with { Weight = item.Kind == PriorInjuryKind.DeafBothEars ? 1_000_000 : 0 })])));
        var full = Recipe(1).Weights;
        foreach (var wrong in new PriorInjuryRecipe[] { Recipe(0), Recipe(100.5m), new(1, [.. Recipe(1).Weights.Select(item => item with { Weight = 0 })]), Recipe(1, -1, 1, 1, 1), Recipe(1, 1_000_001, 1, 1, 1), new(1, full[..3]), new(1, [.. full, full[0]]),
            new(1, [.. full[..9], full[0]]), new(1, full[..5]), new(1, full[1..5]), new(1, null!), new(1, [.. full[..9], null!]), new(1, [.. full[..9], new((PriorInjuryKind)10, 1)]) })
        {
            Assert.False(PriorInjury.Valid(wrong));
            Assert.Throws<ArgumentException>(() => Draw(Candidate(), wrong, 0));
        }
        foreach (var json in new[] { "{}", """{"Percent":1}""", """{"Percent":1,"Weights":[{"Kind":0}]}""", """{"Percent":1,"Weights":[],"Hp":3}""" })
            Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<PriorInjuryRecipe>(json));
    }

    // Receita guardada antes do catálogo de dez continua dando o que dava: as seis novas entram com zero.
    [Fact]
    public void ARecipeFromTheFourKindCatalogKeepsItsOwnDraw()
    {
        PriorInjuryRecipe old = new(40, [.. Recipe(1, 3, 1, 2, 1).Weights.Take(4)]), now = Recipe(40, 3, 1, 2, 1, 0, 0, 0, 0, 0, 0);
        Assert.True(PriorInjury.Valid(old));
        Assert.All(Enumerable.Range(0, 500), slot => Assert.Equal(Draw(Candidate(), now, slot), Draw(Candidate(), old, slot)));
    }

    // A chance de sair e a de entrar na ficha são coisas diferentes.
    [Fact]
    public void TheEffectiveChanceDropsOnlyTheBlockedPart()
    {
        var human = Candidate(); var recipe = new PriorInjuryRecipe(.5m, PriorInjury.DefaultWeights);
        decimal Chance(PriorInjuryRecipe asked, params (string, string)[] existing) => PriorInjury.Effective(human, asked, existing, 10);
        var scar = ("Corpo, lugar a definir pelo mestre", "Cicatriz antiga"); var eyes = ("Os dois olhos", "Cegueira dos dois olhos");
        Assert.Equal((.5m, .5m), (Chance(recipe), Chance(recipe, ("Corpo", "Cicatriz antiga"))));
        Assert.Equal((.15m, .145m), (Chance(recipe, scar), Chance(recipe, scar, eyes)));
        // Dez lesões digitadas: não há onde registrar outra. E a única condição com peso já está lá.
        Assert.Equal(0, Chance(recipe, [.. Enumerable.Range(0, 10).Select(index => ($"r{index}", "c"))]));
        Assert.Equal(0, Chance(Recipe(100, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0), scar));
        // A conta é a do sorteio de verdade.
        var always = recipe with { Percent = 100 };
        Assert.InRange(Enumerable.Range(0, 20_000).Count(slot => Draw(human, always, slot, scar)!.Problem is null) / 200m, 28.5m, 31.5m);
    }

    [PostgresFact]
    public async Task TheDrawnInjuryIsDescriptionInTheSheetAndKeepsItsSource()
    {
        await using var table = await GenerationInitialDeficitOriginTests.Table.Create();
        var typed = new GenerationQuickInitialInjury("braço esquerdo", "fratura mal curada", "Queda antiga");
        var (draft, selection) = await table.Draft(new(Injuries: [typed]), null, null);
        var plain = (await table.Starter.Prepare(table.Campaign, table.Gm, draft, selection)).Value!;
        Assert.All(plain.Candidates, row => Assert.Null(row.PriorInjury));
        Assert.DoesNotContain("PriorInjury", JsonSerializer.Serialize(plain));
        Assert.Equal("generation_prior_injury_invalid", (await table.Starter.Prepare(table.Campaign, table.Gm, draft, selection with { PriorInjury = Recipe(0) })).Error);
        Assert.Equal("generation_legendary_invalid", (await table.Starter.Prepare(table.Campaign, table.Gm, draft, selection with { LegendaryEquipment = new(1) })).Error);

        var asked = selection with { PriorInjury = Recipe(100) };
        var hurt = (await table.Starter.Prepare(table.Campaign, table.Gm, draft, asked)).Value!;
        Assert.NotEqual(plain.Seal, hurt.Seal);
        Assert.All(hurt.Candidates, row => Assert.Equal((null, null, 100m), (row.PriorInjury!.Problem, row.PriorInjuryUnavailable, row.PriorInjuryEffective)));
        // Nenhuma penalidade: HP, Energy, talentos e bônus são os da mesma ficha sem o evento.
        string Numbers(GenerationStarterPreview preview) => JsonSerializer.Serialize(preview.Candidates.Select(row => row with { PriorInjury = null, PriorInjuryEffective = null }));
        Assert.Equal(Numbers(plain), Numbers(hurt));
        Assert.Equal("starter_confirmation_preview_changed", (await table.Starter.Confirm(table.Campaign, table.Gm, draft, new(Guid.NewGuid(), plain.Seal, asked))).Error);
        var confirmed = await table.Starter.Confirm(table.Campaign, table.Gm, draft, new(Guid.NewGuid(), hurt.Seal, asked));
        Assert.True(confirmed.IsSuccess, confirmed.Error);
        var ids = confirmed.Value!.Characters.Select(character => character.CharacterId).ToArray();
        var characters = (await table.State()).Characters;
        for (var index = 0; index < ids.Length; index++)
        {
            var health = characters.Single(character => character.Id == ids[index]).Sheet!.Resources!.Health!;
            var drawn = hurt.Candidates[index].PriorInjury!;
            Assert.Equal(new InjuryRecord($"initial-injury:{health.Injuries!.Length}", drawn.Region, drawn.Condition), health.Injuries[^1]);
            Assert.Equal(index == 0 ? 2 : 1, health.Injuries.Length);
            Assert.Null(health.Injuries[^1].Regeneration);
            var record = (await table.Store.InitialInjuries(table.Campaign, table.Gm.Id, ids[index], default))!.Value!.Record!;
            Assert.Equal(PriorInjury.Source, record.Injuries[^1].Source);
        }
        Assert.Equal(typed.Condition, characters.Single(character => character.Id == ids[0]).Sheet!.Resources!.Health!.Injuries![0].Condition);
    }

    // Dez já digitadas: o sorteio acontece e é contado, mas a lesão não entra na ficha nem empurra uma das dele.
    [PostgresFact]
    public async Task ADrawnInjuryThatCouldNotBeRegisteredNeverReachesTheSheet()
    {
        await using var table = await GenerationInitialDeficitOriginTests.Table.Create();
        GenerationQuickInitialInjury[] typed = [.. Enumerable.Range(0, 10).Select(index => new GenerationQuickInitialInjury($"região {index}", "cicatriz", "Mestre"))];
        var (draft, selection) = await table.Draft(new(Injuries: typed), null, null);
        var asked = selection with { PriorInjury = Recipe(100) };
        var ready = (await table.Starter.Prepare(table.Campaign, table.Gm, draft, asked)).Value!;
        Assert.Equal(PriorInjuryProblem.Registered, ready.Candidates[0].PriorInjury!.Problem);
        var confirmed = await table.Starter.Confirm(table.Campaign, table.Gm, draft, new(Guid.NewGuid(), ready.Seal, asked));
        Assert.True(confirmed.IsSuccess, confirmed.Error);
        var created = confirmed.Value!.Characters[0].CharacterId;
        var health = (await table.State()).Characters.Single(character => character.Id == created).Sheet!.Resources!.Health!;
        Assert.Equal(typed.Select(item => item.Region), health.Injuries!.Select(item => item.Region).Order());
    }

    // Humano regenera como Imortal convencional: nada sorteado entra, e a lesão digitada pelo mestre continua.
    [PostgresFact]
    public async Task AConventionalImmortalNeverReceivesTheDrawnInjury()
    {
        await using var table = await GenerationInitialDeficitOriginTests.Table.Create();
        var revision = (await table.State()).Revision;
        InitialImmortal[] immortals = [new(0, "Momento A", "Fonte A", 25, true), new(1, "Momento B", "Fonte B", 30, true)];
        InitialNarrativeInnate[] innates = [new(0, "Inata A", "Conceito A"), new(1, "Inata B", "Conceito B")];
        var typed = new GenerationQuickInitialInjury("ombro", "cicatriz", "Mestre");
        GenerationQuickReviewRow[] review = [new(0, false, true, false, "Imortal", "", new(Injuries: [typed])), new(1, false, true, false, "Outro", "")];
        Guid draft = Guid.NewGuid(), command = Guid.NewGuid();
        var saved = await new GenerationQuickDrafts(new GenerationDraftService(table.Store)).Save(table.Campaign, table.Gm, new(draft, 0, GenerationQuickPreview.Version, 1,
            new(revision, "42", 2, 2, 1, 10000, .25m, InitialImmortals: immortals), review, Dualidade.Rules.SheetRules.MasteryBudgetVersion));
        Assert.True(saved.IsSuccess, saved.Error);
        var asked = new GenerationStarterRequest(1, revision, review, InitialInnates: innates, InitialImmortals: immortals, ImmortalCommand: command, PriorInjury: Recipe(100));
        var prepared = await table.Starter.Prepare(table.Campaign, table.Gm, draft, asked);
        Assert.True(prepared.IsSuccess, prepared.Error);
        Assert.All(prepared.Value!.Candidates, row => Assert.Equal((PriorInjuryProblem.Regeneration, PriorInjuryProblem.Regeneration, 0m), (row.PriorInjury!.Problem!.Value, row.PriorInjuryUnavailable!.Value, row.PriorInjuryEffective!.Value)));
        var confirmed = await table.Starter.Confirm(table.Campaign, table.Gm, draft, new(command, prepared.Value.Seal, asked));
        Assert.True(confirmed.IsSuccess, confirmed.Error);
        var characters = (await table.State()).Characters;
        InjuryRecord[]? Injuries(int slot) => characters.Single(character => character.Id == confirmed.Value!.Characters[slot].CharacterId).Sheet!.Resources?.Health?.Injuries;
        Assert.Equal(typed.Region, Assert.Single(Injuries(0)!).Region);
        Assert.Empty(Injuries(1) ?? []);
    }
}
