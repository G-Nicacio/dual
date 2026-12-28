using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class GenerationAdministrativeEditTests
{
    private static readonly Guid Gm = Guid.NewGuid();
    private static readonly Guid Player = Guid.NewGuid();
    private static readonly Guid Npc = Guid.NewGuid();

    private static SheetState Sheet()
    {
        var sheet = SheetRules.Create();
        sheet = sheet with
        {
            RacialIdentity = new(RacialOrigin.Human, RacialEnergyNature.Human, null, "fixture"),
            Secrets = sheet.Secrets with { EnergyStock = 10_000 },
            Attributes = sheet.Attributes.Select(a => a with
            {
                InvestedPoints = a.Kind == AttributeKind.Constitution ? 10 : a.Kind == AttributeKind.Will ? 20 : 0
            }).ToArray(),
            Skills = sheet.Skills.Select(s => s with { Points = s.Id == "manipulation" ? 5 : 0, ExternalBonus = s.Id == "medicine" ? 2 : 0 }).ToArray(),
            Masteries = [new("martial-arts", 2, 123, 2)],
            Talents = [new("fixture", "1", 4, MaxUses: 3, RemainingUses: 1)],
            AllocationLocked = true,
            CurrentHp = 50,
            CurrentEnergy = 1500,
            History = [new(Guid.NewGuid(), "Fixture", 1, 1, 0, DateTimeOffset.UnixEpoch)]
        };
        return sheet with
        {
            Resources = new(ControlLevel: 1, Counters: [new("uses", "Uses", 1, 3, RechargeKind.Long)],
                Health: HealthRules.Initialize(sheet) with
                {
                    UnattributedDeficit = SheetRules.HpMaximum(sheet) - 57,
                    Parcels = [new("wound", HealthParcelKind.Conventional, "fixture", 10, 7, HealingRestriction.NoRegeneration, 0)],
                    Injuries = [new("injury", "arm", "fixture")]
                })
        };
    }

    private static CampaignState State(SheetState? sheet = null) => new(Guid.NewGuid(), "Fixture", 7,
        [new(Gm, CampaignRole.GameMaster), new(Player, CampaignRole.Player)],
        [new(Npc, "Private", "", "", "SECRET", false, null, Sheet: sheet ?? Sheet())], [], [], [], [], [], [], []);

    private static SheetChange Move(SheetState sheet) => new(SheetAction.AdministrativeRebalance, Reason: "Correction fixture",
        Investments: sheet.Attributes.Select(a => new AttributeInvestment(a.Kind, a.Kind == AttributeKind.Strength ? 30 : 0)).ToArray(),
        SkillPoints: sheet.Skills.Select(s => new SkillInvestment(s.Id, s.Id == "medicine" ? 5 : 0)).ToArray());

    [Fact]
    public void ReallocationPreservesAcquisitionsHistoryAndSpentResources()
    {
        var state = State();
        var before = state.Characters.Single().Sheet!;
        var snapshot = JsonSerializer.Serialize(state);
        var result = GenerationAdministrativeEdit.Prepare(state, Npc, Move(before), true);
        Assert.True(result.IsSuccess, result.Error);
        var after = result.Value!;
        Assert.Equal(SheetRules.Spent(before), SheetRules.Spent(after));
        Assert.Equal(before.Attributes.Select(a => (a.Kind, a.NaturalValue, a.NaturalBudgetCost)), after.Attributes.Select(a => (a.Kind, a.NaturalValue, a.NaturalBudgetCost)));
        Assert.Same(before.Masteries, after.Masteries);
        Assert.Same(before.Talents, after.Talents);
        Assert.Same(before.History, after.History);
        Assert.Same(before.Secrets, after.Secrets);
        Assert.Equal(before.AllocationLocked, after.AllocationLocked);
        Assert.Equal(before.AllocationPending, after.AllocationPending);
        Assert.Equal(2, after.Skills.Single(s => s.Id == "medicine").ExternalBonus);
        Assert.Equal(before.CurrentHp, after.CurrentHp);
        Assert.Equal(1000m, after.CurrentEnergy);
        var previousResources = before.Resources!;
        var currentResources = after.Resources!;
        var previousHealth = previousResources.Health!;
        var currentHealth = currentResources.Health!;
        Assert.Equal(SheetRules.HpMaximum(after), currentHealth.LastMaximum);
        Assert.True(currentHealth.RequiresArbitration);
        Assert.Equal(previousHealth.Parcels, currentHealth.Parcels);
        Assert.Equal(previousHealth.Injuries, currentHealth.Injuries);
        Assert.Equal(previousHealth.UnattributedDeficit, currentHealth.UnattributedDeficit);
        Assert.Same(previousResources.Counters, currentResources.Counters);
        Assert.Equal(snapshot, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void AdministrativeEditPreservesRecordedLegacyMasteryOverspendWithoutConvertingRankToPoints()
    {
        var before = Sheet() with { Masteries = [new("martial-arts", 2, 123, 3)] };
        Assert.Equal(2, SheetRules.Budget(1).Masteries);
        Assert.Equal(3, SheetRules.Spent(before).Masteries);
        Assert.True(SheetRules.Validate(before).IsSuccess);
        var state = State(before);
        var result = GenerationAdministrativeEdit.Prepare(state, Npc, Move(before), true);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(before.Masteries, result.Value!.Masteries);
        Assert.Equal(3, SheetRules.Spent(result.Value).Masteries);
        Assert.Equal(2, result.Value.Masteries.Single().Rank);
    }

    [Fact]
    public void IncreasingCapacityNeverRefillsOrResurrects()
    {
        var before = Sheet();
        before = before with
        {
            CurrentHp = 0,
            CurrentEnergy = 100,
            Resources = before.Resources! with { Health = before.Resources!.Health! with { Life = LifeState.Dead, DeathFailures = 3 } }
        };
        var change = new SheetChange(SheetAction.AdministrativeRebalance, Reason: "Fixture",
            Investments: before.Attributes.Select(a => new AttributeInvestment(a.Kind, a.Kind == AttributeKind.Constitution ? 30 : 0)).ToArray());
        var result = GenerationAdministrativeEdit.Prepare(State(before), Npc, change, true);
        Assert.True(result.IsSuccess, result.Error);
        var after = result.Value!;
        Assert.True(SheetRules.HpMaximum(after) > SheetRules.HpMaximum(before));
        Assert.Equal(0m, after.CurrentHp);
        Assert.Equal(100m, after.CurrentEnergy);
        var health = after.Resources!.Health!;
        Assert.Equal(LifeState.Dead, health.Life);
        Assert.Equal(3, health.DeathFailures);
    }

    [Fact]
    public void RejectsPlayerAccessAndPlayerControlledCharacter()
    {
        var state = State();
        var change = Move(state.Characters.Single().Sheet!);
        Assert.Equal("forbidden", GenerationAdministrativeEdit.Prepare(state, Npc, change, false).Error);
        state.Access.Add(new(Npc, Player, true));
        Assert.Equal("administrative_rebalance_player_controlled", GenerationAdministrativeEdit.Prepare(state, Npc, change, true).Error);
    }

    [Fact]
    public void RejectsNewPointsMalformedAllocationsAndSnapshotInjection()
    {
        var state = State();
        var before = state.Characters.Single().Sheet!;
        var change = Move(before);
        var snapshot = JsonSerializer.Serialize(state);
        Assert.Equal("administrative_rebalance_spend_changed", GenerationAdministrativeEdit.Prepare(state, Npc,
            change with { Investments = change.Investments!.Select(a => a with { InvestedPoints = 0 }).ToArray() }, true).Error);
        Assert.Equal("invalid_administrative_rebalance", GenerationAdministrativeEdit.Prepare(state, Npc,
            change with { Investments = [.. change.Investments!.Skip(1), change.Investments![1]] }, true).Error);
        Assert.Equal("invalid_administrative_rebalance", GenerationAdministrativeEdit.Prepare(state, Npc,
            change with { CurrentHp = 100 }, true).Error);
        Assert.Equal("invalid_administrative_rebalance", GenerationAdministrativeEdit.Prepare(state, Npc,
            change with { Reason = "" }, true).Error);
        Assert.Equal("administrative_rebalance_no_change", GenerationAdministrativeEdit.Prepare(state, Npc,
            new(SheetAction.AdministrativeRebalance, Reason: "Fixture", Investments: before.Attributes.Select(a => new AttributeInvestment(a.Kind, a.InvestedPoints)).ToArray()), true).Error);
        Assert.Equal(snapshot, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void UnsupportedIdentityAndActiveContextsFailClosed()
    {
        var before = Sheet();
        var change = Move(before);
        Assert.Equal("administrative_rebalance_unsupported_context", GenerationAdministrativeEdit.Prepare(State(before with { RacialIdentity = null }), Npc, change, true).Error);
        Assert.Equal("administrative_rebalance_unsupported_context", GenerationAdministrativeEdit.Prepare(State(before with
        {
            Modifiers = [new("temp", AttributeKind.Strength, ModifierLayer.Temporary, ModifierOperation.Add, 1)]
        }), Npc, change, true).Error);
        var state = State(before) with { Timeline = new(ActiveRestId: Guid.NewGuid()) };
        Assert.Equal("administrative_rebalance_unsafe_boundary", GenerationAdministrativeEdit.Prepare(state, Npc, change, true).Error);
    }

    // D09-164 e D09-171.
    [Fact]
    public void TheSuggestionKeepsWhatTheMasterLockedSpendsTheSamePointsAndFitsTheAdministrativeEdit()
    {
        var state = State();
        var before = state.Characters.Single().Sheet!;
        var frozen = JsonSerializer.Serialize(state);
        CharacterRebalanceRequest ask = new(7, new(3, 3, 0, 1, 1), .5m, true, [AttributeKind.Will], ["manipulation"]);
        Result<CharacterRebalanceSuggestion> Suggest(CharacterRebalanceRequest request, CampaignState? other = null, Guid? actor = null) => CharacterRebalance.Suggest(other ?? state, actor ?? Gm, Npc, request);
        var found = Suggest(ask).Value!;
        Assert.Equal((OptimizationStatus.Improved, 7L), (found.Outcome.Status, found.CampaignRevision));
        Assert.Equal(20, found.Investments.Single(entry => entry.Kind == AttributeKind.Will).InvestedPoints);
        Assert.Equal(5, found.SkillPoints.Single(entry => entry.Id == "manipulation").Points);
        Assert.Equal((30, 5), (found.Investments.Sum(entry => entry.InvestedPoints), found.SkillPoints.Sum(entry => entry.Points)));
        Assert.NotEqual(found.BeforeInvestments, found.Investments);
        Assert.Equal(JsonSerializer.Serialize(found), JsonSerializer.Serialize(Suggest(ask).Value));
        // A lista sugerida entra inteira na edição administrativa e só muda o que ela já podia mudar.
        var applied = GenerationAdministrativeEdit.Prepare(state, Npc, new(SheetAction.AdministrativeRebalance, Reason: "Sugestão aceita", Investments: found.Investments, SkillPoints: found.SkillPoints), true);
        Assert.True(applied.IsSuccess, applied.Error);
        Assert.Equal(SheetRules.Spent(before), SheetRules.Spent(applied.Value!));
        Assert.Same(before.Masteries, applied.Value!.Masteries);
        Assert.Equal(frozen, JsonSerializer.Serialize(state));
        // Pedir de novo sobre o resultado não volta atrás: ou nada melhor, ou melhor ainda.
        var again = Suggest(ask, State(applied.Value)).Value!;
        var attack = again.Outcome.Effects.Single(effect => effect.Measure == OptimizationMeasure.Attack);
        Assert.True(attack.After >= attack.Before || again.Outcome.Status != OptimizationStatus.NothingBetter);

        // Tudo travado não tem o que mover, e isso não é erro.
        var stuck = Suggest(ask with { KeepAttributes = Enum.GetValues<AttributeKind>(), KeepSkills = SheetCatalog.Skills }).Value!;
        Assert.Equal((OptimizationStatus.NothingBetter, 0, 0), (stuck.Outcome.Status, stuck.Investments.Length, stuck.SkillPoints.Length));
    }

    [Fact]
    public void TheSuggestionRefusesWhatTheEditRefusesAndNeverAnswersAPlayer()
    {
        CharacterRebalanceRequest ask = new(7, new(), 0, false, [], []);
        string? Error(CharacterRebalanceRequest request, CampaignState? state = null, Guid? actor = null, Guid? target = null) => CharacterRebalance.Suggest(state ?? State(), actor ?? Gm, target ?? Npc, request).Error;
        Assert.Null(Error(ask));
        Assert.Equal("not_found", Error(ask, actor: Player));
        Assert.Equal("not_found", Error(ask, target: Guid.NewGuid()));
        Assert.Equal("stale_revision", Error(ask with { ExpectedRevision = 6 }));
        foreach (var bad in new[] { ask with { KeepAttributes = [(AttributeKind)9] }, ask with { KeepSkills = ["voar"] }, ask with { KeepSkills = ["stealth", "stealth"] }, ask with { Coherence = 2 },
            ask with { Focus = new(0, 0, 0, 0, 0) }, ask with { Mastery = "bows" } })
            Assert.Equal("invalid_character_rebalance", Error(bad));
        // Mesmo sem nada para mover, ficha fora do recorte da edição não recebe um falso "já está boa".
        Assert.Equal("administrative_rebalance_unsupported_context", Error(ask with { KeepAttributes = Enum.GetValues<AttributeKind>(), KeepSkills = SheetCatalog.Skills }, State(Sheet() with { RacialIdentity = null })));
    }

    private static SheetState With(SheetState sheet, params (AttributeKind Kind, int Points)[] points) => sheet with
    {
        Attributes = [.. sheet.Attributes.Select(a => a with { InvestedPoints = points.FirstOrDefault(p => p.Kind == a.Kind).Points })]
    };
    private static SheetChange Points(SheetState sheet, params (AttributeKind Kind, int Points)[] points) => new(SheetAction.AdministrativeRebalance, Reason: "Fixture",
        Investments: [.. With(sheet, points).Attributes.Select(a => new AttributeInvestment(a.Kind, a.InvestedPoints))]);
    private static decimal Base(SheetState sheet, AttributeKind kind) => SheetRules.Derive(sheet).Value!.Single(a => a.Kind == kind).Base;
    private static CampaignState Armed(SheetState sheet, decimal required, string text = "", decimal weight = 1, EquipmentAttribute? bonus = null) => State(sheet) with
    {
        Assets = new(new(Items: [new("maca", "1", "Maça", ItemKind.Weapon, "fixture", true, AssetVisibility.Campaign, weight, MaximumIntegrity: 10, Rarity: bonus is null ? 0 : 4,
                Weapon: new("blunt", [new(1, 6)], [AttributeKind.Strength], 1, 1, text), Mechanics: required > 0 ? new(BaseStrength: required) : null, Attribute: bonus)]),
            Items: [new("i", "maca", "1", "Maça", Npc, "mão", null, 10, WeightKg: weight)])
    };

    // D09-164 e D09-171: qualquer raça, com peça, Vox ou Relíquia. O que muda é o que a troca não pode tirar.
    [Theory]
    [InlineData(RacialOrigin.PureDemon, RacialEnergyNature.Demonic)]
    [InlineData(RacialOrigin.PureGoddess, RacialEnergyNature.Divine)]
    public void SupernaturalNpcsMoveAttributesAndSkillsToo(RacialOrigin origin, RacialEnergyNature nature)
    {
        var before = Sheet() with { RacialIdentity = new(origin, nature, null, "fixture"), HistoricalClass = CharacterClass.Supernatural };
        var changed = GenerationAdministrativeEdit.Prepare(State(before), Npc, Move(before), true);
        Assert.True(changed.IsSuccess, changed.Error);
        Assert.Equal(SheetRules.Spent(before), SheetRules.Spent(changed.Value!));
        Assert.True(CharacterRebalance.Suggest(State(before), Gm, Npc, new(7, new(9, 1, 0, 1, 1), 0, false, [], [])).Value!.Investments.Length > 0);
    }

    [Fact]
    public void TheMoveNeverTakesAwayAWeaponTheNpcCouldUse()
    {
        var sheet = With(Sheet(), (AttributeKind.Strength, 20), (AttributeKind.Constitution, 10));
        var required = Base(With(sheet, (AttributeKind.Strength, 15)), AttributeKind.Strength);
        SheetChange low = Points(sheet, (AttributeKind.Strength, 14), (AttributeKind.Constitution, 16)), enough = Points(sheet, (AttributeKind.Strength, 15), (AttributeKind.Constitution, 15));
        foreach (var state in new[] { Armed(sheet, required), Armed(sheet, 0, $"FOR {required:0} base") })
        {
            Assert.Equal("administrative_rebalance_breaks_equipment", GenerationAdministrativeEdit.Prepare(state, Npc, low, true).Error);
            Assert.True(GenerationAdministrativeEdit.Prepare(state, Npc, enough, true).IsSuccess);
        }
        // Requisito que o sistema não lê segura a queda de qualquer atributo; requisito que já não era cumprido não segura nada.
        Assert.Equal("administrative_rebalance_breaks_equipment", GenerationAdministrativeEdit.Prepare(Armed(sheet, 0, "treino da casa"), Npc, enough, true).Error);
        Assert.True(GenerationAdministrativeEdit.Prepare(Armed(sheet, 5000), Npc, low, true).IsSuccess);
        // Peso: o que era confortável não pode virar carga pesada.
        Assert.Equal("administrative_rebalance_breaks_equipment", GenerationAdministrativeEdit.Prepare(Armed(sheet, 0, weight: Base(sheet, AttributeKind.Strength) * 2), Npc, low, true).Error);
        // A sugestão já nasce dentro do limite.
        var found = CharacterRebalance.Suggest(Armed(sheet, required), Gm, Npc, new(7, new(0, 10, 0, 0, 0), 0, false, [], []));
        Assert.True(found.IsSuccess, found.Error);
        Assert.InRange(found.Value!.Investments.Single(a => a.Kind == AttributeKind.Strength).InvestedPoints, 15, 20);
    }

    [Fact]
    public void TheWornAttributeBonusIsRebuiltFromTheNewBase()
    {
        var sheet = With(Sheet(), (AttributeKind.Strength, 20), (AttributeKind.Constitution, 10));
        var state = Armed(sheet, 0, bonus: new(AttributeKind.Strength));
        var worn = EquipmentAttributeRules.Apply(state, Npc, sheet);
        Assert.NotEmpty(worn.Modifiers);
        state = state with { Characters = [state.Characters.Single() with { Sheet = worn }] };
        var changed = GenerationAdministrativeEdit.Prepare(state, Npc, Points(worn, (AttributeKind.Strength, 30)), true);
        Assert.True(changed.IsSuccess, changed.Error);
        Assert.Equal(EquipmentAttributeRules.Apply(state, Npc, changed.Value!).Modifiers, changed.Value!.Modifiers);
        Assert.True(changed.Value!.Modifiers.Single().Value > worn.Modifiers.Single().Value);
    }

    [Fact]
    public void TheMoveNeverBreaksAVoxAlreadyLearned()
    {
        var sheet = With(Sheet(), (AttributeKind.Intelligence, 20), (AttributeKind.Constitution, 10)) with { Masteries = [new("vox", 4, 0, 2)] };
        var grade = Enumerable.Range(0, 10).Last(g => VoxRules.Baseline(g).Value!.LearningIntelligence <= Base(sheet, AttributeKind.Intelligence));
        Assert.True(grade > 0);
        sheet = sheet with { VoxKnowledge = new([new("voz", "1")]) };
        // Definição que a mesa não tem mais: não se sabe a INT pedida, então ela não cai.
        Assert.Equal("administrative_rebalance_breaks_vox", GenerationAdministrativeEdit.Prepare(State(sheet), Npc, Points(sheet, (AttributeKind.Intelligence, 19), (AttributeKind.Constitution, 11)), true).Error);
        Assert.True(GenerationAdministrativeEdit.Prepare(State(sheet), Npc, Points(sheet, (AttributeKind.Intelligence, 30)), true).IsSuccess);
        // Dez Vox aprendidos usam as vagas do posto 4.
        var full = sheet with { VoxKnowledge = new([.. Enumerable.Range(0, 10).Select(i => new DefinitionPin($"voz-{i}", "1"))]) };
        Assert.Equal("administrative_rebalance_breaks_vox", GenerationAdministrativeEdit.Prepare(State(full), Npc, new(SheetAction.AdministrativeRebalance, Reason: "Fixture", MasteryInvestments: [new("vox", 1), new("blunt", 1)]), true).Error);
    }
}
