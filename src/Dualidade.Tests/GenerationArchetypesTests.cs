using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;

namespace Dualidade.Tests;

// D09-035: arquétipos do mestre, reutilizáveis e versionados.
[Collection("PostgreSQL")]
public sealed class GenerationArchetypesTests
{
    [PostgresFact]
    public async Task AnOwnArchetypeKeepsItsVersionsPrivatelyAndNeverTouchesTheCampaign()
    {
        await using var table = await GenerationInitialDeficitOriginTests.Table.Create();
        var other = await GenerationDraftPersistenceTests.User(table.Db);
        var revision = (await table.State()).Revision;
        var library = new GenerationArchetypes(table.Store);
        var id = Guid.NewGuid();
        var recipe = new ArchetypeRecipe(50, [AttributeKind.Speed, AttributeKind.Strength], [AttributeKind.Precision, AttributeKind.Constitution], ["stealth", "athletics"], ["bows"], ["medicine"]);
        Task<Result<ArchetypeSetPin>> Save(long expected, ArchetypeRecipe? asked, string name = "Batedor", UserIdentity? actor = null) =>
            library.Save(table.Campaign, actor ?? table.Gm, new(id, expected, revision, name, asked!));
        foreach (var bad in new ArchetypeRecipe?[] { null, recipe with { Strength = 60 }, recipe with { Primary = [AttributeKind.Speed] }, recipe with { Secondary = [AttributeKind.Speed, AttributeKind.Precision] },
            recipe with { Primary = [(AttributeKind)9, AttributeKind.Speed] }, recipe with { Skills = ["voar"] }, recipe with { Skills = ["medicine"] }, recipe with { Masteries = ["vox"] }, recipe with { LesserMasteries = [] },
            recipe with { Strength = 0 }, new(0, [], [], [], []), recipe with { Skills = null! } })
            Assert.Equal("invalid_archetype_set", (await Save(0, bad)).Error);
        Assert.Equal("invalid_archetype_set", (await Save(0, recipe, " Batedor")).Error);
        Assert.Equal("not_found", (await Save(0, recipe, actor: other)).Error);
        Assert.Equal(new ArchetypeSetPin(id, 1), (await Save(0, recipe)).Value);
        // Ordem não é mudança.
        Assert.Equal("archetype_set_unchanged", (await Save(1, recipe with { Skills = ["athletics", "stealth"], Primary = [AttributeKind.Strength, AttributeKind.Speed] })).Error);
        Assert.Equal(2, (await Save(1, recipe with { Strength = 75 })).Value!.Revision);
        Assert.Equal("stale_generation_draft_revision", (await Save(1, recipe)).Error);
        var old = (await library.Read(table.Campaign, table.Gm, id, 1, revision)).Value!;
        Assert.Equal((1L, 2L, 50, null), (old.Revision, old.LatestRevision, old.Recipe!.Strength, old.Problem));
        Assert.Equal(75, Assert.Single((await library.List(table.Campaign, table.Gm)).Value!.Items).Recipe!.Strength);
        Assert.Equal("not_found", (await library.List(table.Campaign, other)).Error);
        Assert.Empty((await new GenerationNarrativeSets(table.Store).List(table.Campaign, table.Gm)).Value!.Items);
        Assert.Empty((await new GenerationQuickDrafts(new GenerationDraftService(table.Store)).List(table.Campaign, table.Gm)).Value!.Items);
        Assert.Equal(revision, (await table.State()).Revision);
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ArchetypeRecipe>("""{"Strength":0,"Primary":[],"Secondary":[],"Skills":["stealth"],"Masteries":[],"Bonus":5}"""));
    }
}
