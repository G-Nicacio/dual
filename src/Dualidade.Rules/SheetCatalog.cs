using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules;

public static class SheetCatalog
{
    public static readonly string[] Skills = ["athletics", "acrobatics", "stealth", "sleight-of-hand", "reflexes", "instinct", "perception", "investigation", "insight", "medicine", "knowledge", "manipulation", "persuasion", "deception", "intimidation", "performance"];
    // Famílias verificáveis em 04_CATALOGO_E_IMPORTACAO, sem importar manifestações da fase 08.
    public static readonly MasteryDefinition[] Masteries = [
        new("short-blades", "Lâminas curtas", true, Public: true), new("long-blades", "Lâminas longas", true, Public: true), new("polearms", "Haste", true, Public: true),
        new("blunt", "Contundentes", true, Public: true), new("flexible", "Flexíveis", true, Public: true), new("bows", "Arcos", true, Public: true), new("crossbows", "Bestas", true, Public: true),
        new("firearms", "Armas de fogo", true, Public: true), new("shields", "Escudos", true, Public: true), new("martial-arts", "Artes Marciais", true, Public: true), new("vox", "Vox", false, Public: true),
        // Uma família só para todos os sistemas operacionais; arma embutida usa a família da própria arma.
        new("operating-systems", "Sistemas Operacionais", false, Source: "Projeto Cibernética v1.0, 2.5", Public: true)];
    // Tudo que uma ficha desta campanha pode ter: as públicas, as raciais do sistema e as próprias da campanha, que valem no lugar de uma racial de mesmo id.
    public static MasteryDefinition[] AllMasteries(CampaignState state) => [.. Masteries,
        .. RacialKnowledgeRules.Masteries.Where(own => state.MasteryCatalog?.Any(m => m?.Id == own.Id) != true), .. state.MasteryCatalog ?? []];
    public static bool IsPublishedTalent(TalentDefinition node) => node.Public && node.Verified && !ReviewedMasteryLearning.ReservedRevision(node)
        && TalentRequirementRules.Publishable(node);

    // TalentCatalog é a seleção vigente explícita (uma revisão por ID); histórico pertence ao mesmo catálogo.
    public static bool HistoryIncomplete(CampaignState state) => state.TalentRevisionHistoryIncomplete
        ?? (state.TalentRevisionHistory is null && ((state.TalentCatalog ?? []).Length > 0
            || state.Audit.Any(a => a.Action == "ImportTalents")));
    public static TalentDefinition[] Revisions(CampaignState state) => [.. (state.TalentCatalog ?? []).Concat(state.TalentRevisionHistory ?? [])
        .DistinctBy(t => (t.Id, t.Version))];
    public static TalentDefinition[] HistoryAfterImport(CampaignState state, TalentDefinition[] incoming) =>
        Revisions(state).Where(t => t.Verified && !incoming.Any(n => n.Id == t.Id && n.Version == t.Version)).ToArray();
    public static bool ValidHistory(CampaignState state) => (state.TalentRevisionHistory ?? []).All(t => t is not null && t.Verified
        && t.Prerequisites is not null && t.Prerequisites.All(id => !string.IsNullOrWhiteSpace(id))
        && ValidateStandaloneTalent(t).IsSuccess)
        && (state.TalentRevisionHistory ?? []).Select(t => (t.Id, t.Version)).Distinct().Count() == (state.TalentRevisionHistory ?? []).Length
        && !(state.TalentRevisionHistory ?? []).Any(t => (state.TalentCatalog ?? []).Any(c => c.Id == t.Id && c.Version == t.Version
            && JsonSerializer.Serialize(c) != JsonSerializer.Serialize(t)));

    public static Result<TalentDefinition[]> PrepareImport(CampaignState state, TalentDefinition[] incoming)
    {
        if (!ValidHistory(state)) return Result<TalentDefinition[]>.Fail("invalid_catalog_history");
        var valid = ValidateTalents(incoming);
        if (!valid.IsSuccess) return Result<TalentDefinition[]>.Fail(valid.Error!);
        if (HistoryIncomplete(state) && incoming.Any(n => n.Verified && !Revisions(state).Any(old => old.Verified && old.Id == n.Id && old.Version == n.Version)))
            return Result<TalentDefinition[]>.Fail("talent_revision_history_incomplete");
        if (Revisions(state).Any(old => old.Verified && incoming.Any(next => next.Id == old.Id && next.Version == old.Version
            && JsonSerializer.Serialize(next) != JsonSerializer.Serialize(old)))) return Result<TalentDefinition[]>.Fail("catalog_revision_conflict");
        var revisions = incoming.Concat(HistoryAfterImport(state, incoming)).ToArray();
        if (state.Characters.Any(c => c.Sheet?.Talents.Any(t => !revisions.Any(n => n.Id == t.DefinitionId && n.Version == t.Version
            && n.Cost == t.Cost && IsPublishedTalent(n))) == true)) return Result<TalentDefinition[]>.Fail("acquired_catalog_revision_pinned");
        return Result<TalentDefinition[]>.Success(incoming);
    }

    public static Result<bool> ValidateStandaloneTalent(TalentDefinition node)
    {
        if (!ReviewedStarterTalents.RequiresExactDefinition(node))
            return ValidateTalents([node with { Prerequisites = [] }]);
        if (!ReviewedStarterTalents.IsExact(node) && !ReviewedEnergyFlow.IsExact(node))
            return Result<bool>.Fail("invalid_catalog");
        var originals = ReviewedStarterTalents.Definitions().Append(ReviewedDefensiveWear.Definition()).Append(ReviewedRiposte.Definition()).Append(ReviewedObstinacy.Definition()).Concat(ReviewedVoxStudy.Definitions()).Append(ReviewedReposeRecovery.Definition()).Append(ReviewedItinerant.Definition()).Concat(ReviewedMobility.Definitions()).Concat(ReviewedEnergyFlow.Definitions()).ToArray();
        var required = new HashSet<string>(StringComparer.Ordinal);
        void Include(TalentDefinition item)
        {
            if (!required.Add(item.Id)) return;
            foreach (var id in item.Prerequisites) Include(originals.Single(d => d.Id == id));
        }
        Include(node);
        return ValidateTalents(originals.Where(d => required.Contains(d.Id)).ToArray());
    }

    public static Result<bool> ValidateTalents(TalentDefinition[] nodes)
    {
        if (nodes.Length > 1000 || nodes.Any(n => n is null || string.IsNullOrWhiteSpace(n.Id) || n.Id.Length > 80 || string.IsNullOrWhiteSpace(n.Name)
            || n.Name.Length > 100 || string.IsNullOrWhiteSpace(n.Category) || n.Cost < 1 || n.MinimumLevel is < 1 or > 10 || string.IsNullOrWhiteSpace(n.Source)
            || string.IsNullOrWhiteSpace(n.Version) || n.Description is null || n.Description.Length > 10000 || n.Prerequisites is null || n.Prerequisites.Any(string.IsNullOrWhiteSpace)
            || !TalentRequirementRules.ValidDraft(n) || n.MaxUses < 1 || !Enum.IsDefined(n.RestRecharge) || n.Effects?.Length > 20 || n.Effects?.Count(e => e is not null && e.Kind == TalentEffectKind.AttributeBudgetPotential) > 1
            || n.Effects?.Any(e => e is null || !Enum.IsDefined(e.Kind) || string.IsNullOrWhiteSpace(e.Description) || e.Description.Length > 10000
                || e.Kind == TalentEffectKind.AttributeBudgetPotential && (e.Value is null || e.Value <= 0)) == true)) return Result<bool>.Fail("invalid_catalog");
        if (nodes.Any(n => !StrahlTalentRules.ValidDefinition(n) || !TalentEffects.ValidDefinition(n) || !ReviewedStarterTalents.ValidDefinition(n))) return Result<bool>.Fail("invalid_catalog");
        if (nodes.Select(n => n.Id).Distinct(StringComparer.Ordinal).Count() != nodes.Length) return Result<bool>.Fail("invalid_catalog");
        var byId = nodes.ToDictionary(n => n.Id, StringComparer.Ordinal);
        // Um nó publicado não pode revelar IDs de dependências ainda reservadas/não verificadas.
        if (nodes.Any(n => IsPublishedTalent(n) && n.Prerequisites.Any(id => !byId.TryGetValue(id, out var dependency)
            || !IsPublishedTalent(dependency)))) return Result<bool>.Fail("invalid_catalog");
        var visiting = new HashSet<string>(); var visited = new HashSet<string>();
        bool Visit(string id)
        {
            if (!byId.ContainsKey(id) || visiting.Contains(id)) return false;
            if (visited.Contains(id)) return true;
            visiting.Add(id);
            foreach (var required in byId[id].Prerequisites) if (!Visit(required)) return false;
            visiting.Remove(id); visited.Add(id); return true;
        }
        return nodes.All(n => Visit(n.Id)) ? Result<bool>.Success(true) : Result<bool>.Fail("invalid_catalog");
    }
}
