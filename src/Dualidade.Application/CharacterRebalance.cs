using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

// Keep é o que o mestre travou: o valor atual não muda. Attribute e Mastery são as mesmas âncoras da escolha inteligente.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CharacterRebalanceRequest([property: JsonRequired] long ExpectedRevision, [property: JsonRequired] OptimizationFocus Focus, [property: JsonRequired] decimal Coherence,
    [property: JsonRequired] bool Careful, [property: JsonRequired] AttributeKind[] KeepAttributes, [property: JsonRequired] string[] KeepSkills, AttributeKind? Attribute = null, string? Mastery = null);
// Investments e SkillPoints são as listas completas que a edição administrativa espera. Vazias juntas quando não há troca melhor.
public sealed record CharacterRebalanceSuggestion(long CampaignRevision, Guid CharacterId, string Version, OptimizationOutcome Outcome,
    AttributeInvestment[] BeforeInvestments, SkillInvestment[] BeforeSkills, AttributeInvestment[] Investments, SkillInvestment[] SkillPoints);

// D09-164 e D09-171: sugere uma divisão melhor dos pontos que um NPC já gastou, respeitando o que o mestre travou. Só lê: quem muda a
// ficha é a edição administrativa, com motivo, prévia e histórico, e por isso a sugestão já passa pelas recusas dela. Talentos e postos de
// maestria não têm troca administrativa: continuam como estão e entram na conta.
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
        var points = sheet.Attributes.Sum(entry => (long)entry.InvestedPoints);
        if (points > int.MaxValue)
            return Fail("numeric_overflow");
        // A maestria que a ficha não tem não pode ser âncora: ranks não mudam aqui.
        if (request.Mastery is { } anchor && !sheet.Masteries.Any(entry => entry.GroupId == anchor && entry.Rank > 0))
            return Fail("invalid_character_rebalance");
        var improved = CandidateOptimization.Improve(sheet,
            sheet.Attributes.ToDictionary(entry => entry.Kind, entry => request.KeepAttributes.Contains(entry.Kind) ? new OptimizationBound(entry.InvestedPoints, entry.InvestedPoints) : new(0, (int)points)),
            sheet.Skills.ToDictionary(entry => entry.Id, entry => request.KeepSkills.Contains(entry.Id, StringComparer.Ordinal) ? new OptimizationBound(entry.Points, entry.Points) : new(0, 10), StringComparer.Ordinal),
            sheet.Masteries.ToDictionary(entry => entry.GroupId, entry => new OptimizationBound(entry.Rank, entry.Rank), StringComparer.Ordinal),
            new(1, request.Coherence, request.Careful, request.Focus, request.Attribute, request.Mastery), new GenerationSeed(0, GenerationSeed.CurrentAlgorithmVersion, Version, Version, Version), Version, 0, ReviewedStarterTalents.Bonuses(state, sheet));
        if (!improved.IsSuccess)
            return Fail(improved.Error == "invalid_candidate_optimization" ? "invalid_character_rebalance" : improved.Error!);
        AttributeInvestment[] before = [.. sheet.Attributes.Select(entry => new AttributeInvestment(entry.Kind, entry.InvestedPoints))];
        SkillInvestment[] beforeSkills = [.. sheet.Skills.Select(entry => new SkillInvestment(entry.Id, entry.Points))];
        AttributeInvestment[] investments = [.. before.Select(entry => entry with { InvestedPoints = improved.Value!.Attributes[entry.Kind] })];
        SkillInvestment[] skills = [.. beforeSkills.Select(entry => entry with { Points = improved.Value!.Skills[entry.Id] })];
        var same = investments.SequenceEqual(before) && skills.SequenceEqual(beforeSkills);
        // Sem troca, ainda se confere se a ficha aceitaria uma: "nada melhor" não pode esconder um contexto que a edição não alcança.
        var prepared = GenerationAdministrativeEdit.Prepare(state, character, new(SheetAction.AdministrativeRebalance, Reason: Version, Investments: investments, SkillPoints: skills), true);
        if (!prepared.IsSuccess && !(same && prepared.Error == "administrative_rebalance_no_change"))
            return Fail(prepared.Error!);
        return Result<CharacterRebalanceSuggestion>.Success(new(state.Revision, character, Version, improved.Value!.Outcome, before, beforeSkills, same ? [] : investments, same ? [] : skills));
    }
}
