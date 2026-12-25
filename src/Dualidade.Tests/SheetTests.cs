using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Application;

namespace Dualidade.Tests;

public sealed class SheetTests
{
    private static SheetState Apply(SheetState sheet, SheetChange change, bool gm = true, TalentDefinition[]? talents = null, int[]? costs = null)
    {
        var result = SheetRules.Change(sheet, change, gm, talents ?? [], costs);
        Assert.True(result.IsSuccess, result.Error); return result.Value!;
    }
    [Theory]
    [InlineData(1, 120)]
    [InlineData(5, 608)]
    [InlineData(6, 911)]
    [InlineData(10, 4613)]
    public void A001_BudgetUsesRoundedBaseline(int level, int expected) => Assert.Equal(expected, SheetRules.Budget(level).Attributes);
    [Fact]
    public void A002_A004_PotentialAndBudgets() { Assert.Equal(6920, SheetRules.Budget(10, 1.5m).Attributes); Assert.Equal(new SheetBudget(4613, 45, 11, 40), SheetRules.Budget(10)); }
    [Fact]
    public void MasteryBudgetVersionIsSeparatedFromGenerationSeedVersion()
    {
        Assert.Equal("sheets-4-mastery-budget-n-plus-one", SheetRules.Version);
        Assert.Equal("sheets-3-milestones", SheetRules.GenerationSeedVersion);
        Assert.Equal("mastery-budget-n-plus-one-v1", SheetRules.MasteryBudgetVersion);
        Assert.Equal(2, SheetRules.Budget(1).Masteries);
        Assert.Equal(11, SheetRules.Budget(10).Masteries);
    }
    [Fact]
    public void A003_NaturalExceptionalCostZero()
    {
        var original = SheetRules.Create();
        var attributes = original.Attributes.Select(a => a.Kind == AttributeKind.Will ? a with { NaturalValue = 5000, NaturalBudgetCost = 0 } : a).ToArray();
        var result = Apply(original, new(SheetAction.Configure, Secrets: original.Secrets, Attributes: attributes, Reason: "Fixture congênita"));
        Assert.Equal(50, SheetRules.Spent(result).Attributes); Assert.Equal(5000, SheetRules.Derive(result).Value!.Single(a => a.Kind == AttributeKind.Will).Effective);
    }
    [Fact]
    public void A005_A006_LayersOverridesAndExpiryDoNotDuplicateInvestment()
    {
        var sheet = SheetRules.Create();
        sheet = Apply(sheet, new(SheetAction.Configure, Secrets: sheet.Secrets with { Potential = 2 }, Reason: "Fixture de orçamento"));
        sheet = Apply(sheet, new(SheetAction.Allocate, Attributes: sheet.Attributes.Select(a => a.Kind == AttributeKind.Strength ? a with { InvestedPoints = 90 } : a).ToArray()));
        sheet = Apply(sheet, new(SheetAction.AddModifier, Modifier: new("add", AttributeKind.Strength, ModifierLayer.Permanent, ModifierOperation.Add, 50), Reason: "Fixture"));
        sheet = Apply(sheet, new(SheetAction.AddModifier, Modifier: new("multiply", AttributeKind.Strength, ModifierLayer.Permanent, ModifierOperation.Multiply, 2), Reason: "Fixture"));
        sheet = Apply(sheet, new(SheetAction.AddModifier, Modifier: new("temporary", AttributeKind.Strength, ModifierLayer.Temporary, ModifierOperation.Add, 20), Reason: "Fixture"));
        Assert.Equal(320, SheetRules.Derive(sheet).Value![0].Effective);
        var spent = SheetRules.Spent(sheet); sheet = Apply(sheet, new(SheetAction.ExpireModifier, ModifierId: "temporary"));
        Assert.Equal(300, SheetRules.Derive(sheet).Value![0].Effective); Assert.Equal(spent, SheetRules.Spent(sheet));
        sheet = Apply(sheet, new(SheetAction.AddModifier, Modifier: new("override", AttributeKind.Strength, ModifierLayer.Permanent, ModifierOperation.Override, 500, 10), Reason: "Fixture"));
        sheet = Apply(sheet, new(SheetAction.AddModifier, Modifier: new("temp-override", AttributeKind.Strength, ModifierLayer.Temporary, ModifierOperation.Override, 900, 10), Reason: "Fixture"));
        sheet = Apply(sheet, new(SheetAction.ExpireModifier, ModifierId: "temp-override"));
        Assert.Equal(500, SheetRules.Derive(sheet).Value![0].Effective); Assert.Equal(spent, SheetRules.Spent(sheet));
        Assert.Equal("modifier_conflict_requires_gm", SheetRules.Change(sheet, new(SheetAction.AddModifier, Modifier: new("tie", AttributeKind.Strength, ModifierLayer.Permanent, ModifierOperation.Override, 600, 10), Reason: "Fixture"), true, [], null).Error);
    }
    [Fact]
    public void A007_LosingRelicKeepsLevelAndIndependentMastery()
    {
        var sheet = SheetRules.Create();
        sheet = Apply(sheet, new(SheetAction.Configure, Secrets: sheet.Secrets with { Access = new(Relic: true, FirstEcho: true) }, Reason: "Fixture"));
        for (var level = 1; level < 8; level++) sheet = Apply(sheet, new(SheetAction.AdvanceLevel, Reason: "Marco sintético"));
        sheet = Apply(sheet, new(SheetAction.GrantMastery, MasteryId: "long-blades", Rank: 4, Reason: "Treino narrativo fictício"));
        sheet = Apply(sheet, new(SheetAction.Configure, Secrets: sheet.Secrets with { Access = new(FirstEcho: true) }, Reason: "Perda de acesso fictícia"));
        Assert.Equal(8, sheet.Level); Assert.Equal(CharacterClass.Supernatural, SheetRules.Class(sheet)); Assert.Equal(10, SheetRules.Cap(sheet)); Assert.Equal(4, sheet.Masteries.Single().Rank);
        Assert.Equal("general_experience_retired", SheetRules.Change(sheet, new(SheetAction.GrantExperience, LevelExperience: 1, Reason: "Teste"), true, [], null).Error);
    }
    [Fact]
    public void A008_LevelReadPreviewAndPendingAllocationDoNotRefillResources()
    {
        var sheet = Apply(SheetRules.Create(), new(SheetAction.SetResourceSnapshot, CurrentHp: 23, CurrentEnergy: 17, Reason: "Fixture parcial"));
        var before = SheetRules.Budget(1); var spent = SheetRules.Spent(sheet);
        var serialized = JsonSerializer.Serialize(sheet);
        _ = SheetRules.Project(sheet, false); _ = SheetRules.Project(sheet, true);
        Assert.Equal(serialized, JsonSerializer.Serialize(sheet));
        sheet = Apply(sheet, new(SheetAction.SetAllocationLock, Locked: true, Reason: "Fixture: mestre autoriza pendência"));
        sheet = Apply(sheet, new(SheetAction.AdvanceLevel, Reason: "Concessão fictícia"));
        Assert.Equal(2, sheet.Level); Assert.Equal(23, sheet.CurrentHp); Assert.Equal(17, sheet.CurrentEnergy);
        Assert.Equal(60, SheetRules.Budget(2).Attributes - before.Attributes); Assert.Equal(spent, SheetRules.Spent(sheet));
        Assert.True(sheet.AllocationPending); Assert.False(SheetRules.CanEnterEncounter(sheet));
        Assert.Equal("allocation_locked", SheetRules.Change(sheet, new(SheetAction.Allocate, Attributes: sheet.Attributes), false, [], null).Error);
        Assert.Equal("forbidden", SheetRules.Change(sheet, new(SheetAction.SetResourceSnapshot, CurrentHp: 70, Reason: "Ataque"), false, [], null).Error);
    }
    [Fact]
    public void A009_MasteryLearningIsIntegralAtGeneralCapAndPurchaseResetsOnlyTheNewProgress()
    {
        var sheet = SheetRules.Create() with { Level = 4, Experience = SheetRules.ExperienceToReach(4) };
        sheet = Apply(sheet, new(SheetAction.GrantExperience, LearningPercent: 30, RelevantMasteries: ["long-blades", "bows"], Reason: "Combate de fixture"));
        Assert.All(sheet.Masteries, m => Assert.Equal(30, m.LearningPercent));
        Assert.Equal("mastery_cost_policy_pending", SheetRules.Change(sheet, new(SheetAction.BuyMastery, MasteryId: "bows", Rank: 1), false, [], null).Error);
        sheet = Apply(sheet, new(SheetAction.BuyMastery, MasteryId: "bows", Rank: 1), false, costs: [0, 1, 1, 1, 1, 1]);
        Assert.Equal(0, sheet.Masteries.Single(m => m.GroupId == "bows").LearningPercent); Assert.Equal(30, sheet.Masteries.Single(m => m.GroupId == "long-blades").LearningPercent);
    }
    [Fact]
    public void MaliciousAllocationAndCatalogGraphsAreRejected()
    {
        var sheet = SheetRules.Create();
        Assert.Equal("invalid_allocation", SheetRules.Change(sheet, new(SheetAction.Allocate, Attributes: sheet.Attributes.Select(a => a with { NaturalValue = 999 }).ToArray()), false, [], null).Error);
        Assert.Equal("invalid_sheet", SheetRules.Change(sheet, new(SheetAction.Allocate, Skills: sheet.Skills.Select(s => s.Id == "athletics" ? s with { Points = 11 } : s).ToArray()), false, [], null).Error);
        Assert.Equal("budget_exceeded", SheetRules.Change(sheet, new(SheetAction.Allocate, Attributes: sheet.Attributes.Select(a => a with { InvestedPoints = 100 }).ToArray()), false, [], null).Error);
        TalentDefinition Node(string id, string[] required) => new(id, id, "fixture", 1, 1, required, "Teste, não cânone", "fixture", "test-1", true, true);
        Assert.False(SheetCatalog.ValidateTalents([Node("a", ["b"])]).IsSuccess);
        Assert.False(SheetCatalog.ValidateTalents([Node("a", ["b"]), Node("b", ["a"])]).IsSuccess);
        Assert.False(SheetCatalog.ValidateTalents([Node("a", ["hidden"]), Node("hidden", []) with { Public = false }]).IsSuccess);
        var nodes = new[] { Node("a", []), Node("b", ["a"]) };
        Assert.True(SheetCatalog.ValidateTalents(nodes).IsSuccess);
        Assert.Equal("talent_unavailable", SheetRules.Change(sheet, new(SheetAction.AcquireTalent, TalentId: "b"), false, nodes, null).Error);
        sheet = Apply(sheet, new(SheetAction.AcquireTalent, TalentId: "a"), false, nodes);
        sheet = Apply(sheet, new(SheetAction.AcquireTalent, TalentId: "b"), false, nodes);
        Assert.Equal(2, sheet.Talents.Length); Assert.Equal(2, SheetRules.Spent(sheet).Talents);
    }
    [Fact]
    public void PrivateNatureStockAndThreatAreNotInControllerProjection()
    {
        var sheet = SheetRules.Create() with { Secrets = new(RealRace: "PRIVATE_RACE", Nature: "PRIVATE_NATURE", Threat: "PRIVATE_NA", EnergyStock: 2_000_001) };
        var view = JsonSerializer.Serialize(SheetRules.Project(sheet, false));
        Assert.DoesNotContain("PRIVATE_", view); Assert.DoesNotContain("2000001", view);
        Assert.Contains("PRIVATE_RACE", JsonSerializer.Serialize(SheetRules.Project(sheet, true)));
    }
    [Fact]
    public void IndividualAndSharedMasteryGroupsUseApprovedIdsWithoutUniversalTechniqueBonuses()
    {
        var definitions = new[] { new MasteryDefinition("fixture-group", "Grupo compartilhado fictício", false, true, "fixture", true),
            new MasteryDefinition("fixture-one", "Manifestação individual fictícia", false, false, "fixture", true) };
        var sheet = SheetRules.Create();
        var changed = SheetRules.Change(sheet, new(SheetAction.GrantExperience, LearningPercent: 30, RelevantMasteries: ["fixture-group", "fixture-one"], Reason: "Fixture"), true, [], null, definitions);
        Assert.True(changed.IsSuccess); Assert.Equal(2, changed.Value!.Masteries.Length); Assert.All(changed.Value.Masteries, m => Assert.Equal(30, m.LearningPercent));
        Assert.Equal("invalid_mastery", SheetRules.Change(sheet, new(SheetAction.GrantExperience, LearningPercent: 30, RelevantMasteries: ["fixture-group", "fixture-group"], Reason: "Fixture"), true, [], null, definitions).Error);
        Assert.False(new MasteryDefinition("draft", "Rascunho", false).Public);
    }
    [Fact]
    public void CompleteAllocationUnlocksReadinessOnlyAfterAllApprovedChoices()
    {
        var sheet = SheetRules.Create();
        var talents = Enumerable.Range(1, 4).Select(i => new TalentDefinition($"fixture-{i}", $"Fixture {i}", "Teste", 1, 1, [], "Não cânone", "fixture", "test-1", true, true)).ToArray();
        sheet = Apply(sheet, new(SheetAction.Allocate, Investments: sheet.Attributes.Select(a => new AttributeInvestment(a.Kind, a.Kind == AttributeKind.Strength ? 60 : 0)).ToArray(),
            SkillPoints: sheet.Skills.Select((s, i) => new SkillInvestment(s.Id, i == 0 ? 10 : i == 1 ? 8 : 0)).ToArray()));
        sheet = Apply(sheet, new(SheetAction.BuyMastery, MasteryId: "bows", Rank: 2), false, costs: [0, 1, 1, 1, 1, 1]);
        foreach (var talent in talents) sheet = Apply(sheet, new(SheetAction.AcquireTalent, TalentId: talent.Id), false, talents);
        sheet = Apply(sheet, new(SheetAction.FinishAllocation), false, talents);
        Assert.False(sheet.AllocationPending); Assert.True(SheetRules.CanEnterEncounter(sheet)); Assert.Null(sheet.CurrentHp); Assert.Null(sheet.CurrentEnergy);
    }
    private static SheetState FullyAllocatedLegacySheet(int level, int purchasedMasteryPoints, bool allocationPending = true)
    {
        var budget = SheetRules.Budget(level);
        var sheet = SheetRules.Create();
        var attributes = sheet.Attributes.Select(a => a.Kind == AttributeKind.Strength
            ? a with { InvestedPoints = budget.Attributes - sheet.Attributes.Sum(x => x.NaturalBudgetCost) }
            : a).ToArray();
        var remainingSkills = budget.Skills;
        var skills = sheet.Skills.Select(s =>
        {
            var points = Math.Min(10, remainingSkills);
            remainingSkills -= points;
            return s with { Points = points };
        }).ToArray();
        Assert.Equal(0, remainingSkills);
        var talents = Enumerable.Range(0, budget.Talents)
            .Select(i => new TalentAcquisition($"legacy-talent-{i}", "legacy-fixture-v1", 1)).ToArray();
        return sheet with
        {
            Level = level,
            Experience = SheetRules.ExperienceToReach(level),
            Attributes = attributes,
            Skills = skills,
            Masteries = [new("bows", 4, 77, purchasedMasteryPoints)],
            Talents = talents,
            AllocationPending = allocationPending
        };
    }

    [Fact]
    public void LegacyMasteryOverspendRemainsValidAndCanFinishAllocationWithoutBuyingMore()
    {
        var sheet = FullyAllocatedLegacySheet(2, 5);
        Assert.True(SheetRules.Validate(sheet).IsSuccess);
        Assert.Equal(3, SheetRules.Budget(2).Masteries);
        Assert.Equal(5, SheetRules.Spent(sheet).Masteries);
        Assert.Equal("allocation_incomplete", SheetRules.Change(sheet with
        { Skills = sheet.Skills.Select((skill, index) => index == 0 ? skill with { Points = skill.Points - 1 } : skill).ToArray() },
            new(SheetAction.FinishAllocation), false, [], null).Error);
        var finished = Apply(sheet, new(SheetAction.FinishAllocation));
        Assert.False(finished.AllocationPending);
        Assert.Equal(new MasteryProgress("bows", 4, 77, 5), finished.Masteries.Single());
        Assert.Equal("budget_exceeded", SheetRules.Change(finished,
            new(SheetAction.BuyMastery, MasteryId: "long-blades", Rank: 1), true, [], [0, 1, 1, 1, 1, 1]).Error);
        var granted = Apply(finished, new(SheetAction.GrantMastery, MasteryId: "long-blades", Rank: 1, Reason: "Concessão GM fixture"));
        Assert.Equal(5, SheetRules.Spent(granted).Masteries);
        Assert.Equal(0, granted.Masteries.Single(m => m.GroupId == "long-blades").PurchasedPoints);
        Assert.True(SheetRules.Validate(granted).IsSuccess);
    }

    [Fact]
    public void LegacyMasteryOverspendSurvivesLevelUpAndUnrelatedEdits()
    {
        var sheet = FullyAllocatedLegacySheet(2, 5, allocationPending: false);
        var advanced = Apply(sheet, new(SheetAction.AdvanceLevel, Reason: "Marco de nível fixture"));
        Assert.Equal(3, advanced.Level);
        Assert.True(advanced.AllocationPending);
        Assert.Equal(5, SheetRules.Spent(advanced).Masteries);
        Assert.Equal(4, SheetRules.Budget(3).Masteries);
        Assert.True(SheetRules.Validate(advanced).IsSuccess);
        var edited = Apply(advanced, new(SheetAction.EditProfile, Profile: advanced.Profile with { Biography = "Edição não relacionada fixture" }));
        Assert.Equal("Edição não relacionada fixture", edited.Profile.Biography);
        Assert.Equal(5, SheetRules.Spent(edited).Masteries);
    }

    [Fact]
    public void NewMasteryPurchaseRequiresUnitCostPolicyEvenWhenTheRequestedRankWouldFit()
    {
        var sheet = SheetRules.Create();
        var purchase = new SheetChange(SheetAction.BuyMastery, MasteryId: "long-blades", Rank: 1);
        // Even when the requested rank itself costs one point, a non-unit campaign vector is
        // historical configuration and cannot price any new purchase under the approved rule.
        var laterNonUnit = SheetRules.Change(sheet, purchase, false, [], [0, 1, 2, 2, 2, 2]);
        Assert.Equal("mastery_cost_policy_incompatible", laterNonUnit.Error);
        Assert.Equal(0, SheetRules.Spent(sheet).Masteries);
        // A non-unit first rank is also blocked even when its configured cost would exactly fit N1.
        var firstRankNonUnit = SheetRules.Change(sheet, purchase, false, [], [0, 2, 2, 2, 2, 2]);
        Assert.Equal("mastery_cost_policy_incompatible", firstRankNonUnit.Error);
        Assert.Equal(0, SheetRules.Spent(sheet).Masteries);

        var explicitlyAdopted = SheetRules.Change(sheet, purchase, false, [], [0, 1, 1, 1, 1, 1]);
        Assert.True(explicitlyAdopted.IsSuccess, explicitlyAdopted.Error);
        Assert.Equal(new MasteryProgress("long-blades", 1, 0, 1), explicitlyAdopted.Value!.Masteries.Single());
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(2, 5)]
    [InlineData(10, 21)]
    public void LegacyMasteryLedgerCannotExceedTheHistoricalCompatibilityCeiling(int level, int historicalMaximum)
    {
        var valid = FullyAllocatedLegacySheet(level, historicalMaximum);
        Assert.True(SheetRules.Validate(valid).IsSuccess);
        Assert.Equal(historicalMaximum, SheetRules.Spent(valid).Masteries);
        Assert.True(SheetRules.Change(valid, new(SheetAction.FinishAllocation), false, [], null).IsSuccess);

        var impossible = valid with { Masteries = [new("bows", 4, 77, historicalMaximum + 1)] };
        Assert.Equal("budget_exceeded", SheetRules.Validate(impossible).Error);
        Assert.Equal("budget_exceeded", SheetRules.Change(impossible,
            new(SheetAction.FinishAllocation), false, [], null).Error);
    }

    [Fact]
    public void A002_TypedPotentialEffectAndUseLimitsRemainStableOnReadAndLevelUp()
    {
        var node = new TalentDefinition("fixture-potential", "Fixture de potencial", "Teste", 1, 1, [], "Não cânone", "fixture", "test-1", true, true, 3,
            [new(TalentEffectKind.AttributeBudgetPotential, "Potencial de teste", 1.5m)]);
        Assert.True(SheetCatalog.ValidateTalents([node]).IsSuccess);
        var sheet = SheetRules.Create() with { Level = 10, Experience = SheetRules.ExperienceToReach(10), Secrets = new(Access: new(Innate: true, FirstEcho: true)) };
        sheet = Apply(sheet, new(SheetAction.AcquireTalent, TalentId: node.Id), false, [node]);
        Assert.Equal(6920, SheetRules.Project(sheet, false).Budget.Attributes);
        sheet = sheet with { Talents = [sheet.Talents.Single() with { RemainingUses = 1 }] };
        _ = SheetRules.Project(sheet, false); Assert.Equal(1, sheet.Talents.Single().RemainingUses);
        var partial = SheetRules.Create() with { Talents = sheet.Talents, CurrentHp = 23, CurrentEnergy = 17 };
        partial = Apply(partial, new(SheetAction.AdvanceLevel, Reason: "Fixture"), talents: [node]);
        Assert.Equal(1, partial.Talents.Single().RemainingUses); Assert.Equal(23, partial.CurrentHp); Assert.Equal(17, partial.CurrentEnergy);
    }
}
