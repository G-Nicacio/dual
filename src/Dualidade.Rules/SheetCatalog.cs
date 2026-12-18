using Dualidade.Domain;

namespace Dualidade.Rules;

public static class SheetCatalog
{
    public static readonly string[] Skills = ["athletics", "acrobatics", "stealth", "sleight-of-hand", "reflexes", "instinct", "perception", "investigation", "insight", "medicine", "knowledge", "manipulation", "persuasion", "deception", "intimidation", "performance"];
    // Famílias verificáveis em 04_CATALOGO_E_IMPORTACAO, sem importar manifestações da fase 08.
    public static readonly MasteryDefinition[] Masteries = [
        new("short-blades", "Lâminas curtas", true, Public: true), new("long-blades", "Lâminas longas", true, Public: true), new("polearms", "Haste", true, Public: true),
        new("blunt", "Contundentes", true, Public: true), new("flexible", "Flexíveis", true, Public: true), new("bows", "Arcos", true, Public: true), new("crossbows", "Bestas", true, Public: true),
        new("firearms", "Armas de fogo", true, Public: true), new("shields", "Escudos", true, Public: true), new("martial-arts", "Artes Marciais", true, Public: true), new("vox", "Vox", false, Public: true)];
    public static bool IsPublishedTalent(TalentDefinition node) => node.Public && node.Verified && !TalentRequirementRules.HasTypedPrerequisites(node);

    public static Result<bool> ValidateTalents(TalentDefinition[] nodes)
    {
        if (nodes.Length > 1000 || nodes.Any(n => n is null || string.IsNullOrWhiteSpace(n.Id) || n.Id.Length > 80 || string.IsNullOrWhiteSpace(n.Name)
            || n.Name.Length > 100 || string.IsNullOrWhiteSpace(n.Category) || n.Cost < 1 || n.MinimumLevel is < 1 or > 10 || string.IsNullOrWhiteSpace(n.Source)
            || string.IsNullOrWhiteSpace(n.Version) || n.Description is null || n.Description.Length > 10000 || n.Prerequisites is null || n.Prerequisites.Any(string.IsNullOrWhiteSpace)
            || !TalentRequirementRules.ValidDraft(n) || n.MaxUses < 1 || !Enum.IsDefined(n.RestRecharge) || n.Effects?.Length > 20 || n.Effects?.Count(e => e is not null && e.Kind == TalentEffectKind.AttributeBudgetPotential) > 1
            || n.Effects?.Any(e => e is null || !Enum.IsDefined(e.Kind) || string.IsNullOrWhiteSpace(e.Description) || e.Description.Length > 10000
                || e.Kind == TalentEffectKind.AttributeBudgetPotential && (e.Value is null || e.Value <= 0)) == true)) return Result<bool>.Fail("invalid_catalog");
        if (nodes.Any(n => !StrahlTalentRules.ValidDefinition(n))) return Result<bool>.Fail("invalid_catalog");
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
