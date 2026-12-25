using Dualidade.Domain;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class CandidateTemplateTests
{
    private static DefinitionPin Pin(string id, string version = "1") => new(id, version);
    private static TemplateComponentPin Recipe(string version = "1") => new(TemplateComponentKind.Recipe, Pin("recipe", version));
    private static TemplateComponentPin[] Components() =>
        [Recipe(), new(TemplateComponentKind.Archetype, Pin("archetype")), new(TemplateComponentKind.Loadout, Pin("loadout"))];
    private static CandidateTemplateLibrary Library(params CandidateTemplateRevision[] revisions) =>
        Assert.IsType<CandidateTemplateLibrary>(CandidateTemplateLibrary.Create(revisions).Value);

    [Fact]
    public void ChildPinsOldRevisionEvenWhenNewRevisionIsAvailable()
    {
        var library = Library(new(Pin("parent"), [], Components()),
            new(Pin("parent", "2"), [], [.. Components().Skip(1), Recipe("2")]),
            new(Pin("child"), [Pin("parent")], []));
        var child = library.Resolve(Pin("child"), _ => true).Value!;
        Assert.Contains(Recipe(), child.Components);
        Assert.DoesNotContain(Recipe("2"), child.Components);
        Assert.Contains(Pin("parent"), child.Ancestry);
    }

    [Fact]
    public void ConflictingParentsRequireAnExplicitChildOverride()
    {
        var first = new CandidateTemplateRevision(Pin("a"), [], Components());
        var second = new CandidateTemplateRevision(Pin("b"), [], [.. Components().Skip(1), Recipe("2")]);
        var child = new CandidateTemplateRevision(Pin("c"), [Pin("b"), Pin("a")], []);
        Assert.Equal("template_inheritance_conflict", Library(first, second, child).Resolve(child.Pin, _ => true).Error);
        var resolved = Library(first, second, child with { Components = [Recipe("3")] }).Resolve(child.Pin, _ => true);
        Assert.True(resolved.IsSuccess, resolved.Error);
        Assert.Contains(Recipe("3"), resolved.Value!.Components);
    }

    [Fact]
    public void DiamondInheritanceIsDeterministicAndDoesNotDuplicatePins()
    {
        var root = new CandidateTemplateRevision(Pin("root"), [], Components());
        var left = new CandidateTemplateRevision(Pin("left"), [root.Pin], []);
        var right = new CandidateTemplateRevision(Pin("right"), [root.Pin], []);
        var child = new CandidateTemplateRevision(Pin("child"), [left.Pin, right.Pin], []);
        var a = Library(root, left, right, child).Resolve(child.Pin, _ => true).Value!;
        var b = Library(child with { Parents = [right.Pin, left.Pin] }, right, left, root).Resolve(child.Pin, _ => true).Value!;
        Assert.Equal(3, a.Components.Count);
        Assert.Equal(3, a.Ancestry.Count);
        Assert.Equal(a.Components.ToArray(), b.Components.ToArray());
        Assert.Equal(a.Ancestry.ToArray(), b.Ancestry.ToArray());
    }

    [Fact]
    public void CycleMissingRevisionAndLimitHaveSeparateDiagnostics()
    {
        var a = new CandidateTemplateRevision(Pin("a"), [Pin("b")], Components());
        var b = new CandidateTemplateRevision(Pin("b"), [Pin("a")], []);
        Assert.Equal("template_inheritance_cycle", Library(a, b).Resolve(a.Pin, _ => true).Error);
        Assert.Equal("template_revision_unavailable", Library(a).Resolve(a.Pin, _ => true).Error);
        Assert.Equal("template_resolution_limit", Library(a, b with { Parents = [] }).Resolve(a.Pin, _ => true, 1).Error);
    }

    [Fact]
    public void IncompleteAndUnavailableComponentPinsAreNotReplaced()
    {
        var template = new CandidateTemplateRevision(Pin("a"), [], Components());
        Assert.Equal("template_components_incomplete", Library(template with { Components = [Recipe()] }).Resolve(template.Pin, _ => true).Error);
        Assert.Equal("template_component_revision_unavailable", Library(template).Resolve(template.Pin, component => component.Kind != TemplateComponentKind.Recipe).Error);
    }

    [Fact]
    public void LibrarySnapshotsInputsAndDuplicateOnlyCopiesDefinitionReferences()
    {
        var components = Components();
        var template = new CandidateTemplateRevision(Pin("a"), [], components);
        var library = Library(template);
        components[0] = Recipe("changed");
        var copy = library.Duplicate(template.Pin, Pin("new"), _ => true).Value!;
        Assert.Contains(Recipe(), copy.Components);
        Assert.Empty(copy.Parents);
        Assert.Equal("new", copy.Pin.Id);
        Assert.Equal("template_destination_exists_or_invalid", library.Duplicate(template.Pin, template.Pin, _ => true).Error);
        Assert.Equal("invalid_template_revisions", CandidateTemplateLibrary.Create([template, template]).Error);
    }
}
