using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Quem sai, e quem precisa sair junto porque depende dele. É o que o mestre vê antes de confirmar.
public sealed record TalentRemovalPackage(string Id, string[] Dependents);
public sealed record CatalogTalentRebalanceResult(DefinitionPin[] Before, DefinitionPin[] After, string[] Protected, TalentRemovalPackage[] Removed, int Spent);

// Devolve os pontos dos talentos comprados e escolhe de novo entre os elegíveis, com a mesma busca do gerador.
public static class CatalogTalentRebalance
{
    // sheet já traz os atributos, as perícias e os postos novos: a utilidade é medida na ficha que vai existir.
    public static Result<CatalogTalentRebalanceResult> Choose(CampaignState state, SheetState sheet, TalentChoiceContext context, OptimizationRecipe recipe,
        decimal coherence, IReadOnlyCollection<string> keep, IReadOnlyCollection<string> drop)
    {
        static Result<CatalogTalentRebalanceResult> Fail(string error) => Result<CatalogTalentRebalanceResult>.Fail(error);
        var owned = sheet.Talents.Select(talent => (Talent: talent, Definition: RebalanceProvenance.Purchased(state, talent))).ToArray();
        var bought = owned.Where(item => item.Definition is not null).ToDictionary(item => item.Talent.DefinitionId, item => item.Definition!, StringComparer.Ordinal);
        var guarded = owned.Where(item => item.Definition is null).Select(item => item.Talent.DefinitionId).ToHashSet(StringComparer.Ordinal);
        if (keep.Concat(drop).Any(id => !bought.ContainsKey(id)) || keep.Intersect(drop, StringComparer.Ordinal).Any())
            return Fail("invalid_character_rebalance");
        var definitions = (state.TalentCatalog ?? []).GroupBy(definition => definition.Id, StringComparer.Ordinal).Where(group => group.Count() == 1).ToDictionary(group => group.Key, group => group.Single(), StringComparer.Ordinal);
        var offered = CatalogTalentPolicies.Policies(state).Select(policy => policy.Definition.Id).Where(definitions.ContainsKey).Concat(bought.Keys).ToHashSet(StringComparer.Ordinal);

        // Pacote é o talento e os pré-requisitos que ainda faltam pagar. O que está protegido já serve de pré-requisito e não custa nada.
        HashSet<string>? Package(string id, HashSet<string> path)
        {
            if (guarded.Contains(id))
                return [];
            if (!offered.Contains(id) || drop.Contains(id) || !path.Add(id) || definitions[id] is not { } definition || definition.Cost < 1
                || !bought.ContainsKey(id) && (definition.MinimumLevel > sheet.Level || !TalentRequirementRules.AllowsAcquisition(definition, sheet)))
                return null;
            var found = new HashSet<string>(StringComparer.Ordinal) { id };
            foreach (var needed in definition.Prerequisites)
            {
                if (Package(needed, path) is not { } inner)
                    return null;
                found.UnionWith(inner);
            }
            path.Remove(id);
            return found;
        }
        var packages = offered.Where(id => !guarded.Contains(id)).Select(id => (Id: id, Package: Package(id, new(StringComparer.Ordinal)))).Where(item => item.Package is not null)
            .OrderBy(item => item.Id, StringComparer.Ordinal).ToDictionary(item => item.Id, item => (IReadOnlyCollection<string>)item.Package!, StringComparer.Ordinal);
        if (keep.Any(id => !packages.ContainsKey(id)))
            return Fail("administrative_rebalance_broken_dependency");
        // Talento protegido que se apoia num comprado prende o comprado.
        var needed = guarded.Where(definitions.ContainsKey).SelectMany(id => definitions[id].Prerequisites).Where(bought.ContainsKey).ToArray();
        if (needed.Any(id => !packages.ContainsKey(id)))
            return Fail("administrative_rebalance_broken_dependency");
        var locked = keep.Concat(needed).SelectMany(id => packages[id]).ToHashSet(StringComparer.Ordinal);
        var budget = bought.Values.Sum(definition => definition.Cost);
        var read = CatalogTalentUtility.Read(sheet, [.. packages.Keys.Select(id => definitions[id])], context, recipe);
        if (!read.IsSuccess)
            return Fail(read.Error!);
        var values = read.Value!.ToDictionary(pair => pair.Key, // Coerência é quanto o que a pessoa já tem vale a mais na comparação.
            pair => pair.Value.Value * (bought.ContainsKey(pair.Key) ? 1 + coherence : 1), StringComparer.Ordinal);
        var chosen = CatalogTalentChoice.Search(packages, definitions, values, locked, budget, CatalogTalentChoice.DefaultSynergy).Chosen;
        // Sem ordem de tirar nada, só muda quando fica melhor do que estava.
        if (drop.Count == 0 && bought.Keys.All(packages.ContainsKey) && CatalogTalentChoice.Worth(chosen, definitions, values) <= CatalogTalentChoice.Worth(bought.Keys, definitions, values))
            chosen = [.. bought.Keys];

        DefinitionPin[] Pins(IEnumerable<string> ids) => [.. ids.Order(StringComparer.Ordinal).Select(id => new DefinitionPin(id, definitions[id].Version))];
        return Result<CatalogTalentRebalanceResult>.Success(new(Pins(bought.Keys), Pins(chosen), [.. guarded.Order(StringComparer.Ordinal)],
            Removed([.. bought.Keys.Where(id => !chosen.Contains(id))], definitions), chosen.Sum(id => definitions[id].Cost)));
    }

    public static TalentRemovalPackage[] Removed(IReadOnlyCollection<string> removed, IReadOnlyDictionary<string, TalentDefinition> definitions)
    {
        bool Depends(string id, string root) => definitions[id].Prerequisites.Any(needed => needed == root || removed.Contains(needed) && Depends(needed, root));
        var packages = removed.Order(StringComparer.Ordinal).Select(id => new TalentRemovalPackage(id, [.. removed.Where(other => other != id && Depends(other, id)).Order(StringComparer.Ordinal)])).ToArray();
        // Quem já aparece como dependente de outro não abre pacote próprio.
        return [.. packages.Where(package => packages.All(other => !other.Dependents.Contains(package.Id)))];
    }
}
