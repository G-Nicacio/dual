using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

// Keep é o que o mestre travou: o valor atual não muda. Attribute e Mastery são as mesmas âncoras da escolha inteligente.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CharacterRebalanceRequest([property: JsonRequired] long ExpectedRevision, [property: JsonRequired] OptimizationFocus Focus, [property: JsonRequired] decimal Coherence,
    [property: JsonRequired] bool Careful, [property: JsonRequired] AttributeKind[] KeepAttributes, [property: JsonRequired] string[] KeepSkills, AttributeKind? Attribute = null, string? Mastery = null,
    // Ranks e Talents põem na conta os postos e os talentos comprados. DropTalents saem de qualquer jeito; Keep… não mudam. Role é o papel do arquétipo.
    bool Ranks = false, bool Talents = false, string[]? KeepMasteries = null, string[]? KeepTalents = null, string[]? DropTalents = null, SpecializationRole? Role = null);
// Investments e SkillPoints são as listas completas que a edição administrativa espera. Vazias juntas quando não há troca melhor.
public sealed record CharacterRebalanceSuggestion(long CampaignRevision, Guid CharacterId, string Version, OptimizationOutcome Outcome,
    AttributeInvestment[] BeforeInvestments, SkillInvestment[] BeforeSkills, AttributeInvestment[] Investments, SkillInvestment[] SkillPoints,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CharacterRankRebalance? Ranks = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CharacterTalentRebalance? Talents = null);
// Learned é o que não volta: aprendizado, treino e concessão. Protected é registro antigo que não separa comprado de aprendido.
public sealed record CharacterRankRow(string Id, int Learned, int Before, int After, bool Protected = false);
public sealed record CharacterRankRebalance(CharacterRankRow[] Rows, MasteryInvestment[] Investments);
public sealed record CharacterTalentRebalance(CatalogTalentRebalanceResult Choice, DefinitionPin[] Investments);

// D09-164 e D09-171: sugere uma divisão melhor dos pontos que um NPC já gastou, respeitando o que o mestre travou. Só lê: quem muda a
// ficha é a edição administrativa, com motivo, prévia e histórico, e por isso a sugestão já passa pelas recusas dela. Talentos e
// postos só entram quando o mestre pede: volta o que foi comprado, e o que foi aprendido, treinado ou concedido fica.
public static class CharacterRebalance
{
    public const string Version = "character-rebalance-v1";

    public static Result<CharacterRebalanceSuggestion> Suggest(CampaignState state, Guid actor, Guid character, CharacterRebalanceRequest request)
    {
        static Result<CharacterRebalanceSuggestion> Fail(string error) => Result<CharacterRebalanceSuggestion>.Fail(error);
        if (!AccessPolicy.IsGameMaster(state, actor) || state.Characters.SingleOrDefault(item => item.Id == character) is not { Sheet: { } sheet })
            return Fail("not_found");
        if (request.ExpectedRevision != state.Revision)
            return Fail("stale_revision");
        if (request.KeepAttributes.Any(kind => !Enum.IsDefined(kind)) || request.KeepAttributes.Distinct().Count() != request.KeepAttributes.Length
            || request.KeepSkills.Any(id => !SheetCatalog.Skills.Contains(id, StringComparer.Ordinal)) || request.KeepSkills.Distinct(StringComparer.Ordinal).Count() != request.KeepSkills.Length)
            return Fail("invalid_character_rebalance");
        var progress = sheet.Masteries.ToDictionary(entry => entry.GroupId, StringComparer.Ordinal);
        var kept = request.KeepMasteries ?? [];
        if (request.Role is { } role && !Enum.IsDefined(role) || kept.Any(id => !progress.ContainsKey(id)) || !request.Ranks && kept.Length > 0
            || !request.Talents && (request.KeepTalents ?? request.DropTalents) is { Length: > 0 })
            return Fail("invalid_character_rebalance");
        // Ficha sem origem ou classe registrada não move atributo nem perícia. Nela os dois ficam travados e o resto segue.
        var settled = GenerationAdministrativeEdit.Prepare(state, character, new(SheetAction.AdministrativeRebalance, Reason: Version,
            Investments: [.. sheet.Attributes.Select(entry => new AttributeInvestment(entry.Kind, entry.InvestedPoints))]), true) is { Error: "administrative_rebalance_unsupported_context" } && (request.Ranks || request.Talents);
        var points = sheet.Attributes.Sum(entry => (long)entry.InvestedPoints);
        if (points > int.MaxValue)
            return Fail("numeric_overflow");
        // A maestria que a ficha não tem não pode ser âncora: ranks não mudam aqui.
        if (!request.Ranks && request.Mastery is { } anchor && !sheet.Masteries.Any(entry => entry.GroupId == anchor && entry.Rank > 0))
            return Fail("invalid_character_rebalance");
        var improved = CandidateOptimization.Improve(sheet,
            sheet.Attributes.ToDictionary(entry => entry.Kind, entry => settled || request.KeepAttributes.Contains(entry.Kind) ? new OptimizationBound(entry.InvestedPoints, entry.InvestedPoints) : new(AdministrativeRebalanceLimits.Floor(state, character, sheet, entry.Kind), (int)points)),
            sheet.Skills.ToDictionary(entry => entry.Id, entry => settled || request.KeepSkills.Contains(entry.Id, StringComparer.Ordinal) ? new OptimizationBound(entry.Points, entry.Points) : new(0, 10), StringComparer.Ordinal),
            Bounds(),
            new(1, request.Coherence, request.Careful, request.Focus, request.Attribute, request.Mastery, 0, request.Ranks ? request.Role ?? SpecializationRole.Generalist : null), new GenerationSeed(0, GenerationSeed.CurrentAlgorithmVersion, Version, Version, Version), Version, 0, ReviewedStarterTalents.Bonuses(state, sheet),
            request.Ranks ? RacialSpecialization.RankWorth(sheet, request.Role ?? SpecializationRole.Generalist) : null);
        if (!improved.IsSuccess)
            return Fail(improved.Error == "invalid_candidate_optimization" ? "invalid_character_rebalance" : improved.Error!);
        AttributeInvestment[] before = [.. sheet.Attributes.Select(entry => new AttributeInvestment(entry.Kind, entry.InvestedPoints))];
        SkillInvestment[] beforeSkills = [.. sheet.Skills.Select(entry => new SkillInvestment(entry.Id, entry.Points))];
        AttributeInvestment[] investments = [.. before.Select(entry => entry with { InvestedPoints = improved.Value!.Attributes[entry.Kind] })];
        SkillInvestment[] skills = [.. beforeSkills.Select(entry => entry with { Points = improved.Value!.Skills[entry.Id] })];
        CharacterRankRebalance? ranks = null;
        if (request.Ranks)
        {
            CharacterRankRow[] rows = [.. improved.Value!.Masteries.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => (pair.Key, Rank: pair.Value, Old: progress.GetValueOrDefault(pair.Key) ?? new(pair.Key, 0, 0)))
                .Where(item => item.Rank > 0 || item.Old.Rank > 0).Select(item => new CharacterRankRow(item.Key, RebalanceProvenance.Learned(item.Old), item.Old.PurchasedPoints,
                    RebalanceProvenance.Protected(item.Old) ? item.Old.PurchasedPoints : item.Rank - RebalanceProvenance.Learned(item.Old), RebalanceProvenance.Protected(item.Old)))];
            ranks = new(rows, rows.All(row => row.Before == row.After) ? [] : [.. rows.Where(row => !row.Protected).Select(row => new MasteryInvestment(row.Id, row.After))]);
        }
        CharacterTalentRebalance? talents = null;
        if (request.Talents)
        {
            // A utilidade é medida na ficha que vai existir, já com os pontos e os postos novos.
            var future = sheet with
            {
                Attributes = [.. sheet.Attributes.Select(entry => entry with { InvestedPoints = improved.Value!.Attributes[entry.Kind] })],
                Skills = [.. sheet.Skills.Select(entry => entry with { Points = improved.Value!.Skills[entry.Id] })],
                Masteries = [.. improved.Value!.Masteries.Where(pair => pair.Value > 0).Select(pair => (progress.GetValueOrDefault(pair.Key) ?? new(pair.Key, 0, 0)) with { Rank = pair.Value })]
            };
            var weapons = (state.Assets?.Items ?? []).Where(item => item.OwnerCharacterId == character)
                .Select(item => state.Assets!.Catalog?.Items?.FirstOrDefault(model => model.Id == item.ModelId && model.Version == item.ModelVersion)).OfType<ItemModel>().ToArray();
            var choice = CatalogTalentRebalance.Choose(state, future, new(request.Role ?? SpecializationRole.Generalist, new Dictionary<string, decimal>(),
                    weapons.Where(model => model.Weapon is not null).Select(model => model.Weapon!.Family).Distinct(StringComparer.Ordinal).ToDictionary(id => id, _ => 1m, StringComparer.Ordinal), false,
                    weapons.Any(model => model.Kind == ItemKind.Shield), sheet.VoxKnowledge is { Learned.Length: > 0 }),
                new(1, 0, false, request.Focus, request.Attribute, null), request.Coherence, request.KeepTalents ?? [], request.DropTalents ?? []);
            if (!choice.IsSuccess)
                return Fail(choice.Error!);
            talents = new(choice.Value!, choice.Value!.After.SequenceEqual(choice.Value.Before) ? [] : choice.Value.After);
        }
        // O que não mudou não vai no pedido de edição.
        var moved = !investments.SequenceEqual(before) || !skills.SequenceEqual(beforeSkills);
        var same = !moved && ranks is not { Investments.Length: > 0 } && (talents is null || talents.Choice.After.SequenceEqual(talents.Choice.Before));
        // Sem troca, ainda se confere se a ficha aceitaria uma: "nada melhor" não pode esconder um contexto que a edição não alcança.
        var prepared = GenerationAdministrativeEdit.Prepare(state, character, new(SheetAction.AdministrativeRebalance, Reason: Version, Investments: moved || same && !settled ? investments : null, SkillPoints: moved ? skills : null,
            MasteryInvestments: ranks is { Investments.Length: > 0 } ? ranks.Investments : same && settled ? [.. sheet.Masteries.Select(entry => new MasteryInvestment(entry.GroupId, entry.PurchasedPoints))] : null,
            TalentInvestments: talents is null || talents.Choice.After.SequenceEqual(talents.Choice.Before) ? null : talents.Choice.After), true);
        if (!prepared.IsSuccess && !(same && prepared.Error == "administrative_rebalance_no_change"))
            return Fail(prepared.Error!);
        return Result<CharacterRebalanceSuggestion>.Success(new(state.Revision, character, Version, improved.Value!.Outcome, before, beforeSkills, moved ? investments : [], moved ? skills : [], ranks, talents));

        // Sem pedido, todo posto fica preso onde está. Com ele, o aprendido é o chão de cada família, e registro protegido não sai do lugar.
        Dictionary<string, OptimizationBound> Bounds() => sheet.Masteries.Select(entry => entry.GroupId)
            .Concat(request.Ranks ? SheetCatalog.Masteries.Where(group => group.Conventional).Select(group => group.Id)
                .Concat(RacialKnowledgeRules.Known(sheet).Select(RacialKnowledgeRules.Mastery).OfType<string>()) : []).Distinct(StringComparer.Ordinal).ToDictionary(id => id, id =>
            {
                var entry = progress.GetValueOrDefault(id) ?? new(id, 0, 0);
                return !request.Ranks || kept.Contains(id, StringComparer.Ordinal) || RebalanceProvenance.Protected(entry) || !Movable(id)
                    ? new OptimizationBound(entry.Rank, entry.Rank) : new(id == "vox" ? Math.Max(RebalanceProvenance.Learned(entry), AdministrativeRebalanceLimits.VoxRankFloor(state, character, sheet)) : RebalanceProvenance.Learned(entry), !Grows(id) ? entry.Rank : entry.LearningPercent > 0 ? Math.Max(4, entry.Rank) : 5);
            }, StringComparer.Ordinal);

        // Família própria da campanha não tem utilidade medida, e por isso fica onde está.
        static bool Movable(string id) => id == "vox" || RacialKnowledgeRules.ByMastery(id) is not null || SheetCatalog.Masteries.Any(group => group.Conventional && group.Id == id);
        // As mesmas recusas da edição administrativa: ponto comprado sempre pode sair, mas só entra em capacidade que a pessoa conhece e em Vox de quem pode usá-lo.
        bool Grows(string id) => SheetCatalog.Masteries.Any(group => group.Conventional && group.Id == id)
            || (RacialKnowledgeRules.ByMastery(id) is { } ability ? RacialKnowledgeRules.Knows(sheet, ability) : id == "vox" && RacialAccessRules.Inspect(sheet).Vox == RacialEligibility.Eligible);
    }
}
