using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

// D09-171, diretriz de 27/12/2026: talentos e postos comprados entram no rebalanceamento; aprendido, treinado e concedido ficam.
public sealed class CharacterRankAndTalentRebalanceTests
{
    private static readonly Guid Gm = Guid.NewGuid();
    private static readonly Guid Npc = Guid.NewGuid();

    private static TalentDefinition Node(string id, int cost, int level = 1, int? uses = null, params string[] needs) =>
        new(id, id, "Fixture", cost, level, needs, "Texto", "fixture", "1", true, true, uses);
    private static readonly TalentDefinition[] Catalog = [Node("raiz", 1), Node("ramo", 1, needs: "raiz"), Node("folha", 2, needs: "ramo"), Node("outro", 2), Node("usos", 2, uses: 3), Node("alto", 2, 9), Node("presente", 1)];

    private static SheetState Sheet(Func<SheetState, SheetState>? change = null)
    {
        var sheet = SheetRules.Create();
        sheet = sheet with
        {
            Level = 4,
            RacialIdentity = new(RacialOrigin.Human, RacialEnergyNature.Human, null, "fixture"),
            Secrets = sheet.Secrets with { EnergyStock = 10_000 },
            // Quatro postos, três comprados e um aprendido: o exemplo da diretriz.
            Masteries = [new("blunt", 4, 77, 3, 12.5m), new("shields", 1, 0)],
            Talents = [new("raiz", "1", 1), new("ramo", "1", 1), new("folha", "1", 2), new("presente", "antiga", 1)],
            AllocationLocked = true,
            AllocationPending = false,
            CurrentHp = 40,
            CurrentEnergy = 900,
            History = [new(Guid.NewGuid(), "Fixture", 1, 1, 0, DateTimeOffset.UnixEpoch)]
        };
        sheet = sheet with { Resources = new(ControlLevel: 1, Counters: [new("uses", "Uses", 1, 3, RechargeKind.Long)], Health: HealthRules.Initialize(sheet) with { UnattributedDeficit = SheetRules.HpMaximum(sheet) - 40 }) };
        return change?.Invoke(sheet) ?? sheet;
    }

    private static CampaignState State(SheetState? sheet = null) => new CampaignState(Guid.NewGuid(), "Fixture", 7, [new(Gm, CampaignRole.GameMaster)],
        [new(Npc, "Private", "", "", "SECRET", false, null, Sheet: sheet ?? Sheet())], [], [], [], [], [], [], []) with
    { TalentCatalog = Catalog, TalentExecutorAuthorizations = [] };

    private static Result<SheetState> Edit(CampaignState state, MasteryInvestment[]? ranks = null, DefinitionPin[]? talents = null) =>
        GenerationAdministrativeEdit.Prepare(state, Npc, new(SheetAction.AdministrativeRebalance, Reason: "Correção", MasteryInvestments: ranks, TalentInvestments: talents), true);
    private static DefinitionPin[] Pins(params string[] ids) => [.. ids.Select(id => new DefinitionPin(id, "1"))];

    [Fact]
    public void BoughtRanksMoveOnePointEachAndWhatWasLearnedStays()
    {
        var before = Sheet();
        var state = State(before);
        var frozen = JsonSerializer.Serialize(state);
        var moved = Edit(state, [new("blunt", 0), new("bows", 3)]);
        Assert.True(moved.IsSuccess, moved.Error);
        var after = moved.Value!;
        Assert.Equal(new("blunt", 1, 77, 0, 12.5m), after.Masteries.Single(item => item.GroupId == "blunt"));
        Assert.Equal(new("bows", 3, 0, 3), after.Masteries.Single(item => item.GroupId == "bows"));
        Assert.Equal(new("shields", 1, 0), after.Masteries.Single(item => item.GroupId == "shields"));
        Assert.Equal(SheetRules.Spent(before), SheetRules.Spent(after));
        // Nada se recupera por causa da troca.
        Assert.Equal((before.CurrentHp, before.CurrentEnergy), (after.CurrentHp, after.CurrentEnergy));
        Assert.Equal(JsonSerializer.Serialize(before.Resources), JsonSerializer.Serialize(after.Resources));
        Assert.Same(before.History, after.History);
        Assert.Same(before.Talents, after.Talents);
        Assert.Equal(frozen, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void RanksRefuseNewPointsMissingFamiliesLearnedExcessAndLegacyRecords()
    {
        var state = State();
        Assert.Equal("administrative_rebalance_spend_changed", Edit(state, [new("blunt", 3), new("bows", 1)]).Error);
        Assert.Equal("invalid_administrative_rebalance", Edit(state, [new("bows", 3)]).Error);
        Assert.Equal("invalid_administrative_rebalance", Edit(state, [new("blunt", 0), new("blunt", 3)]).Error);
        Assert.Equal("invalid_mastery", Edit(state, [new("blunt", 0), new("inventada", 3)]).Error);
        // Um aprendido e cinco comprados passariam do 5.
        Assert.Equal("invalid_mastery", Edit(State(Sheet(sheet => sheet with { Masteries = [new("bows", 1, 0), new("blunt", 5, 0, 5)] })), [new("blunt", 0), new("bows", 5)]).Error);
        // O posto 5 não guarda progresso: a troca para, em vez de apagar o que foi aprendido.
        Assert.Equal("administrative_rebalance_learning_in_progress", Edit(State(Sheet(sheet => sheet with { Masteries = [new("blunt", 4, 0, 3, 10), new("bows", 1, 0, 1)] })), [new("blunt", 4), new("bows", 0)]).Error);
        // Pago mais do que o posto: política antiga de custo. Não dá para separar, então não se mexe.
        var legacy = State(Sheet(sheet => sheet with { Masteries = [new("blunt", 2, 0, 3), new("bows", 1, 0, 1)] }));
        Assert.Equal("administrative_rebalance_protected", Edit(legacy, [new("blunt", 1), new("bows", 3)]).Error);
        Assert.True(Edit(legacy, [new("bows", 0), new("firearms", 1)]).IsSuccess);
    }

    [Fact]
    public void ReturningTheRanksOfARacialMasteryDoesNotUnteachTheAbility()
    {
        var demon = Sheet(sheet => sheet with
        {
            RacialIdentity = new(RacialOrigin.PureDemon, RacialEnergyNature.Demonic, null, "fixture"),
            HistoricalClass = CharacterClass.Supernatural,
            Masteries = [new("racial-strahl", 2, 0, 2)]
        });
        var moved = Edit(State(demon), [new("racial-strahl", 0), new("blunt", 2)]);
        Assert.True(moved.IsSuccess, moved.Error);
        Assert.Equal([RacialAbility.Strahl], moved.Value!.RacialKnowledge!);
        Assert.True(RacialKnowledgeRules.Knows(moved.Value!, RacialAbility.Strahl));
        Assert.Equal("racial_ability_unknown", Edit(State(demon), [new("racial-strahl", 0), new("racial-blutspur", 2)]).Error);
    }

    [Fact]
    public void TalentsChangeWithoutBrokenDependenciesFreshUsesOrLosingGrants()
    {
        var state = State();
        Assert.Equal("administrative_rebalance_broken_dependency", Edit(state, talents: Pins("raiz", "folha")).Error);
        var changed = Edit(state, talents: Pins("raiz", "ramo", "usos"));
        Assert.True(changed.IsSuccess, changed.Error);
        Assert.Equal(["presente", "raiz", "ramo", "usos"], changed.Value!.Talents.Select(item => item.DefinitionId).Order());
        // Rebalancear não é descanso: o talento novo entra sem uso disponível.
        Assert.Equal((3, 0), (changed.Value!.Talents.Single(item => item.DefinitionId == "usos").MaxUses, changed.Value!.Talents.Single(item => item.DefinitionId == "usos").RemainingUses));
        Assert.False(changed.Value!.AllocationPending);
        Assert.Equal("talent_unavailable", Edit(state, talents: Pins("raiz", "ramo", "alto")).Error);
        Assert.Equal("administrative_rebalance_spend_changed", Edit(state, talents: Pins("raiz", "ramo", "folha", "outro")).Error);
        Assert.Equal("administrative_rebalance_protected", Edit(state, talents: Pins("raiz", "ramo", "presente")).Error);
        Assert.Equal("administrative_rebalance_no_change", Edit(state, talents: Pins("raiz", "ramo", "folha")).Error);
        // Sobra que não compra nada volta para o orçamento, à vista.
        Assert.True(Edit(state, talents: Pins("raiz", "ramo")).Value!.AllocationPending);
    }

    [Fact]
    public void TheSuggestionMovesOnlyWhatWasBoughtShowsThePackageAndFitsTheEdit()
    {
        var state = State(Sheet(sheet => sheet with { Masteries = [new("blunt", 3, 77, 3), new("shields", 1, 0)] }));
        CharacterRebalanceRequest ask = new(7, new(3, 3, 0, 1, 1), 0, false, [], [], Ranks: true, Talents: true, DropTalents: ["ramo"], Role: SpecializationRole.Artillery);
        var found = CharacterRebalance.Suggest(state, Gm, Npc, ask);
        Assert.True(found.IsSuccess, found.Error);
        var (ranks, talents) = (found.Value!.Ranks!, found.Value.Talents!);
        Assert.All(ranks.Rows, row => Assert.True(row.After >= 0 && row.Learned + row.After <= 5));
        Assert.Equal((0, 0, 3), (ranks.Rows.Single(row => row.Id == "blunt").Learned, ranks.Rows.Single(row => row.Id == "blunt").After, ranks.Rows.Sum(row => row.After)));
        // O artilheiro sai do contundente para uma família de distância, e a de escudo aprendida continua onde estava.
        Assert.Contains(ranks.Rows, row => row.Id is "firearms" or "bows" or "crossbows" && row.After > 0);
        Assert.Equal(["presente"], talents.Choice.Protected);
        Assert.DoesNotContain(talents.Choice.After, pin => pin.Id is "ramo" or "folha" or "alto");
        var package = Assert.Single(talents.Choice.Removed, item => item.Id == "ramo");
        Assert.Equal(["folha"], package.Dependents);
        var change = new SheetChange(SheetAction.AdministrativeRebalance, Reason: "Sugestão aceita", Investments: found.Value.Investments.Length == 0 ? null : found.Value.Investments,
            SkillPoints: found.Value.SkillPoints.Length == 0 ? null : found.Value.SkillPoints, MasteryInvestments: ranks.Investments, TalentInvestments: talents.Investments);
        var applied = GenerationAdministrativeEdit.Prepare(state, Npc, change, true);
        Assert.True(applied.IsSuccess, applied.Error);
        Assert.Equal(1, applied.Value!.Masteries.Single(item => item.GroupId == "shields").Rank);
        Assert.Equal(JsonSerializer.Serialize(found.Value), JsonSerializer.Serialize(CharacterRebalance.Suggest(state, Gm, Npc, ask).Value));

        Assert.Equal(3, CharacterRebalance.Suggest(state, Gm, Npc, ask with { KeepMasteries = ["blunt"] }).Value!.Ranks!.Rows.Single(row => row.Id == "blunt").After);
        foreach (var bad in new[] { ask with { KeepTalents = ["ramo"] }, ask with { DropTalents = ["presente"] }, ask with { KeepMasteries = ["voar"] }, ask with { Talents = false }, ask with { Role = (SpecializationRole)99 } })
            Assert.Equal("invalid_character_rebalance", CharacterRebalance.Suggest(state, Gm, Npc, bad).Error);
    }

    [Fact]
    public void ANpcOutsideThePointsScopeStillRebalancesRanksAndTalentsButNeverDuringAnEffect()
    {
        var demon = Sheet(sheet => sheet with { RacialIdentity = new(RacialOrigin.PureDemon, RacialEnergyNature.Demonic, null, "fixture"), HistoricalClass = CharacterClass.Supernatural });
        var found = CharacterRebalance.Suggest(State(demon), Gm, Npc, new(7, new(), 0, false, [], [], Ranks: true, Role: SpecializationRole.Duelist));
        Assert.True(found.IsSuccess, found.Error);
        Assert.Empty(found.Value!.Investments);
        Assert.Equal("administrative_rebalance_unsupported_context", CharacterRebalance.Suggest(State(demon), Gm, Npc, new(7, new(), 0, false, [], [])).Error);
        var changed = demon with { Modifiers = [new("temp", AttributeKind.Strength, ModifierLayer.Temporary, ModifierOperation.Add, 1)] };
        Assert.Equal("administrative_rebalance_unsupported_context", Edit(State(changed), [new("blunt", 0), new("bows", 3)]).Error);
    }

    private static SheetState Demon(params MasteryProgress[] masteries) => Sheet(sheet => sheet with
    {
        RacialIdentity = new(RacialOrigin.PureDemon, RacialEnergyNature.Demonic, null, "fixture"),
        HistoricalClass = CharacterClass.Supernatural,
        Masteries = masteries
    });

    // A sugestão usa os mesmos postos que a edição aceita: raciais e de Vox comprados entram na conta, e o que ela devolve precisa passar na edição.
    private static (Dictionary<string, CharacterRankRow> Rows, SheetState After) Suggested(SheetState sheet, SpecializationRole role, params string[] keep)
    {
        var state = State(sheet);
        var found = CharacterRebalance.Suggest(state, Gm, Npc, new(7, new(3, 3, 0, 1, 1), 0, true, [], [], Ranks: true, KeepMasteries: keep, Role: role));
        Assert.True(found.IsSuccess, found.Error);
        var ranks = found.Value!.Ranks!;
        Assert.Equal(ranks.Rows.Sum(row => row.Before), ranks.Rows.Sum(row => row.After));
        var after = sheet;
        if (ranks.Investments.Length > 0)
        {
            var applied = Edit(state, ranks.Investments);
            Assert.True(applied.IsSuccess, applied.Error);
            after = applied.Value!;
        }
        return (ranks.Rows.ToDictionary(row => row.Id, StringComparer.Ordinal), after);
    }

    [Fact]
    public void BoughtRacialRanksMoveInBothDirectionsAndWhatWasLearnedOrLockedStays()
    {
        // Demônio artilheiro com postos demais em Höllenschrei: um aprendido fica, os comprados saem, e Strahl, que ele conhece, recebe.
        var sheet = Demon(new("racial-hollenschrei", 5, 9, 4), new("racial-strahl", 1, 0, 1), new("firearms", 3, 0, 3));
        var (rows, after) = Suggested(sheet, SpecializationRole.Artillery);
        Assert.Equal((1, 4, 0), (rows["racial-hollenschrei"].Learned, rows["racial-hollenschrei"].Before, rows["racial-hollenschrei"].After));
        Assert.True(rows["racial-strahl"].After > 1);
        Assert.Equal(new("racial-hollenschrei", 1, 9), after.Masteries.Single(item => item.GroupId == "racial-hollenschrei"));
        Assert.Equal(SheetRules.Spent(sheet), SheetRules.Spent(after));
        // De racial para arma, quando ainda não há arma, e a capacidade continua sabida.
        var unarmed = Suggested(Demon(new MasteryProgress("racial-hollenschrei", 4, 0, 4)), SpecializationRole.Duelist);
        Assert.Contains(unarmed.Rows.Values, row => SheetCatalog.Masteries.Any(group => group.Conventional && group.Id == row.Id) && row.After > 0);
        Assert.True(RacialKnowledgeRules.Knows(unarmed.After, RacialAbility.Hollenschrei));
        // De arma para racial: famílias espalhadas rendem menos que a regeneração do tanque, que é intrínseca.
        Assert.True(Suggested(Demon(new("blunt", 5, 0, 5), new("bows", 3, 0, 3)), SpecializationRole.Tank).Rows["racial-regeneration"].After > 0);
        // Capacidade que ninguém aprendeu não aparece, travada não muda, registro antigo não muda.
        Assert.DoesNotContain("racial-blutspur", rows.Keys);
        Assert.Equal(4, Suggested(sheet, SpecializationRole.Artillery, "racial-hollenschrei").Rows["racial-hollenschrei"].After);
        Assert.True(Suggested(Demon(new("racial-hollenschrei", 2, 0, 3), new("blunt", 2, 0, 2)), SpecializationRole.Artillery).Rows["racial-hollenschrei"] is { Protected: true, Before: 3, After: 3 });
    }

    [Fact]
    public void BoughtVoxRanksMoveToo()
    {
        // Sem Vox aprendido, o posto comprado não melhora nada hoje e pode ir para a arma; o aprendido fica.
        var (rows, after) = Suggested(Sheet(sheet => sheet with { Masteries = [new("vox", 3, 0, 2)] }), SpecializationRole.Duelist);
        Assert.Equal((1, 0), (rows["vox"].Learned, rows["vox"].After));
        Assert.Equal(1, after.Masteries.Single(item => item.GroupId == "vox").Rank);
    }
}
