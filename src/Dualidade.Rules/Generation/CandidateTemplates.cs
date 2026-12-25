using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public enum TemplateComponentKind { Recipe, Archetype, Loadout }
public sealed record TemplateComponentPin(TemplateComponentKind Kind, DefinitionPin Pin);
public sealed record CandidateTemplateRevision(DefinitionPin Pin, IReadOnlyList<DefinitionPin> Parents,
    IReadOnlyList<TemplateComponentPin> Components);
public sealed record ResolvedCandidateTemplate(DefinitionPin Pin, IReadOnlyList<DefinitionPin> Ancestry,
    IReadOnlyList<TemplateComponentPin> Components);

// References only: no candidate identity, evidence, real item instance or historical state is copied.
// The trusted adapter must resolve and authorize the referenced recipe/archetype/loadout revisions.
public sealed class CandidateTemplateLibrary
{
    private readonly Dictionary<DefinitionPin, CandidateTemplateRevision> _revisions;

    private CandidateTemplateLibrary(Dictionary<DefinitionPin, CandidateTemplateRevision> revisions) => _revisions = revisions;

    public static Result<CandidateTemplateLibrary> Create(IReadOnlyList<CandidateTemplateRevision> revisions)
    {
        ArgumentNullException.ThrowIfNull(revisions);
        if (revisions.Any(revision => revision is null || !Valid(revision.Pin) || revision.Parents is null
            || revision.Components is null || revision.Parents.Any(parent => !Valid(parent))
            || revision.Parents.Distinct().Count() != revision.Parents.Count
            || revision.Components.Any(component => component is null || !Enum.IsDefined(component.Kind) || !Valid(component.Pin))
            || revision.Components.Select(component => component.Kind).Distinct().Count() != revision.Components.Count)
            || revisions.Select(revision => revision.Pin).Distinct().Count() != revisions.Count)
            return Result<CandidateTemplateLibrary>.Fail("invalid_template_revisions");
        var copy = revisions.ToDictionary(revision => revision.Pin, revision => revision with
        {
            Parents = Array.AsReadOnly(revision.Parents.ToArray()),
            Components = Array.AsReadOnly(revision.Components.ToArray())
        });
        return Result<CandidateTemplateLibrary>.Success(new(copy));
    }

    public Result<ResolvedCandidateTemplate> Resolve(DefinitionPin pin, Func<TemplateComponentPin, bool> available,
        int visitLimit = 4096)
    {
        ArgumentNullException.ThrowIfNull(available);
        if (!Valid(pin) || visitLimit < 1)
            return Result<ResolvedCandidateTemplate>.Fail("invalid_template_request");
        var active = new HashSet<DefinitionPin>();
        var cache = new Dictionary<DefinitionPin, ResolvedCandidateTemplate>();
        var visits = 0;
        Result<ResolvedCandidateTemplate> Visit(DefinitionPin key, int depth)
        {
            if (active.Contains(key))
                return Result<ResolvedCandidateTemplate>.Fail("template_inheritance_cycle");
            if (visits == visitLimit || depth > 128)
                return Result<ResolvedCandidateTemplate>.Fail("template_resolution_limit");
            visits++;
            if (cache.TryGetValue(key, out var cached))
                return Result<ResolvedCandidateTemplate>.Success(cached);
            if (!_revisions.TryGetValue(key, out var revision))
                return Result<ResolvedCandidateTemplate>.Fail("template_revision_unavailable");
            active.Add(key);
            var own = revision.Components.ToDictionary(component => component.Kind);
            var merged = new Dictionary<TemplateComponentKind, TemplateComponentPin>();
            var ancestry = new HashSet<DefinitionPin>();
            foreach (var parent in revision.Parents.OrderBy(parent => parent.Id, StringComparer.Ordinal)
                .ThenBy(parent => parent.Version, StringComparer.Ordinal))
            {
                var result = Visit(parent, depth + 1);
                if (!result.IsSuccess)
                    return result;
                ancestry.Add(parent);
                var inherited = result.Value!;
                ancestry.UnionWith(inherited.Ancestry);
                foreach (var component in inherited.Components)
                {
                    if (own.ContainsKey(component.Kind))
                        continue;
                    if (merged.TryGetValue(component.Kind, out var existing) && existing != component)
                        return Result<ResolvedCandidateTemplate>.Fail("template_inheritance_conflict");
                    merged[component.Kind] = component;
                }
            }
            foreach (var component in own.Values)
                merged[component.Kind] = component;
            active.Remove(key);
            var resolved = new ResolvedCandidateTemplate(key,
                Array.AsReadOnly(ancestry.OrderBy(item => item.Id, StringComparer.Ordinal).ThenBy(item => item.Version, StringComparer.Ordinal).ToArray()),
                Array.AsReadOnly(merged.Values.OrderBy(item => item.Kind).ToArray()));
            cache.Add(key, resolved);
            return Result<ResolvedCandidateTemplate>.Success(resolved);
        }

        var resolved = Visit(pin, 0);
        if (!resolved.IsSuccess)
            return resolved;
        if (!Enum.GetValues<TemplateComponentKind>().All(kind => resolved.Value!.Components.Any(component => component.Kind == kind)))
            return Result<ResolvedCandidateTemplate>.Fail("template_components_incomplete");
        return resolved.Value!.Components.All(available) ? resolved
            : Result<ResolvedCandidateTemplate>.Fail("template_component_revision_unavailable");
    }

    // A new template ID/revision references the same immutable definitions, not the same character.
    public Result<CandidateTemplateRevision> Duplicate(DefinitionPin source, DefinitionPin destination,
        Func<TemplateComponentPin, bool> available)
    {
        if (!Valid(destination) || _revisions.ContainsKey(destination) || source == destination)
            return Result<CandidateTemplateRevision>.Fail("template_destination_exists_or_invalid");
        var resolved = Resolve(source, available);
        return resolved.IsSuccess
            ? Result<CandidateTemplateRevision>.Success(new(destination, [], resolved.Value!.Components))
            : Result<CandidateTemplateRevision>.Fail(resolved.Error!);
    }

    private static bool Valid(DefinitionPin? pin) => pin is not null && !string.IsNullOrWhiteSpace(pin.Id)
        && !string.IsNullOrWhiteSpace(pin.Version);
}
