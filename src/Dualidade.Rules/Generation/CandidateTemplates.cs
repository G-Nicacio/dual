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
        var inherited = TemplateInheritance.Resolve<TemplateComponentKind, TemplateComponentPin>(pin,
            key => _revisions.TryGetValue(key, out var revision)
                ? new(key, revision.Parents, revision.Components.ToDictionary(component => component.Kind)) : null,
            (left, right) => left == right, visitLimit);
        if (!inherited.IsSuccess)
            return Result<ResolvedCandidateTemplate>.Fail(inherited.Error!);
        var resolved = new ResolvedCandidateTemplate(pin, inherited.Value!.Ancestry,
            Array.AsReadOnly(inherited.Value.Parts.Values.Select(source => source.Value).OrderBy(item => item.Kind).ToArray()));
        if (!Enum.GetValues<TemplateComponentKind>().All(kind => resolved.Components.Any(component => component.Kind == kind)))
            return Result<ResolvedCandidateTemplate>.Fail("template_components_incomplete");
        return resolved.Components.All(available) ? Result<ResolvedCandidateTemplate>.Success(resolved)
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
