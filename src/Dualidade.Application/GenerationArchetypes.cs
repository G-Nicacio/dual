using System.Text.Json;
using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

// Preferência de construção do mestre (D09-035), no mesmo formato dos quinze arquétipos do sistema: não é classe, não concede nada e não dispensa requisito.
// Strength é a força da especialização: 0 não usa atributos; 50 e 75 pedem dois principais e dois secundários.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ArchetypeRecipe([property: JsonRequired] int Strength, [property: JsonRequired] AttributeKind[] Primary, [property: JsonRequired] AttributeKind[] Secondary,
    [property: JsonRequired] string[] Skills, [property: JsonRequired] string[] Masteries,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? LesserSkills = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? LesserMasteries = null)
{
    internal bool Valid()
    {
        static bool Listed(string[]? main, string[]? lesser, Func<string, bool> known) => main is not null && lesser is not { Length: 0 } && main.Concat(lesser ?? []) is var all
            && all.All(id => id is not null && known(id)) && all.Distinct(StringComparer.Ordinal).Count() == all.Count();
        return Strength is 0 or 50 or 75 && Primary is not null && Secondary is not null && Primary.Length == (Strength == 0 ? 0 : 2) && Secondary.Length == Primary.Length
            && Primary.Concat(Secondary).All(Enum.IsDefined) && Primary.Concat(Secondary).Distinct().Count() == Primary.Length + Secondary.Length
            && Listed(Skills, LesserSkills, id => SheetCatalog.Skills.Contains(id, StringComparer.Ordinal))
            && Listed(Masteries, LesserMasteries, id => SheetCatalog.Masteries.Any(group => group.Conventional && group.Id == id))
            // Sem nenhuma preferência já existe o Generalista.
            && (Strength != 0 || Skills.Length + Masteries.Length + (LesserSkills?.Length ?? 0) + (LesserMasteries?.Length ?? 0) > 0);
    }
}
public sealed record ArchetypeSetPin(Guid SetId, long Revision);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ArchetypeSetRequest([property: JsonRequired] Guid SetId, [property: JsonRequired] long ExpectedSetRevision,
    [property: JsonRequired] long ExpectedCampaignRevision, [property: JsonRequired] string Name, [property: JsonRequired] ArchetypeRecipe Recipe);
public sealed record ArchetypeSetSnapshot(string Kind, string Name, ArchetypeRecipe Recipe);
// Com Problem o conjunto não pode ser usado agora, mas continua visível quando dá para ler.
public sealed record ArchetypeSetView(Guid SetId, long Revision, long LatestRevision,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ArchetypeRecipe? Recipe,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Problem);
public sealed record ArchetypeSetPage(long CurrentCampaignRevision, ArchetypeSetView[] Items, int Unreadable, Guid? Next);

// Arquétipos próprios, reutilizáveis e versionados, privados do mestre e por campanha. Usar um só preenche a receita, sozinho ou em mistura.
public sealed class GenerationArchetypes(IGenerationDraftStore store)
{
    public const int SchemaVersion = 1005;
    public const int MaximumNameLength = 80;
    private const string Kind = "generation-archetype-set-v1";
    private static readonly JsonSerializerOptions Options = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };
    private readonly GenerationDraftService documents = new(store, SchemaVersion);

    private static bool ValidName(string? name) =>
        name is { Length: > 0 and <= MaximumNameLength } && name == name.Trim() && !name.Any(char.IsControl);

    private static string[]? Sorted(string[]? ids) => ids is null ? null : [.. ids.Order(StringComparer.Ordinal)];
    private static ArchetypeRecipe Canonical(ArchetypeRecipe recipe) => recipe with
    {
        Primary = [.. recipe.Primary.Order()],
        Secondary = [.. recipe.Secondary.Order()],
        Skills = Sorted(recipe.Skills)!,
        Masteries = Sorted(recipe.Masteries)!,
        LesserSkills = Sorted(recipe.LesserSkills),
        LesserMasteries = Sorted(recipe.LesserMasteries)
    };

    private static ArchetypeSetSnapshot? Decode(GenerationDraftDocument document)
    {
        try
        {
            var snapshot = JsonSerializer.Deserialize<ArchetypeSetSnapshot>(document.SnapshotJson, Options);
            return snapshot is { Kind: Kind, Recipe: not null } && ValidName(snapshot.Name) && snapshot.Recipe.Valid() ? snapshot : null;
        }
        catch (JsonException) { return null; }
    }

    private static async Task<ArchetypeSetView> View(IGenerationDraftTransaction tx, GenerationDraftDocument document, CancellationToken ct)
    {
        var latest = (await tx.ReadLatest(document.DraftId, ct))?.Revision ?? document.Revision;
        return Decode(document) is { } snapshot
            ? new(document.DraftId, document.Revision, latest, snapshot.Name, snapshot.Recipe, null)
            : new(document.DraftId, document.Revision, latest, null, null, "archetype_set_unreadable");
    }

    public Task<Result<ArchetypeSetPage>> List(Guid campaign, UserIdentity actor, Guid? after = null, int limit = 20, CancellationToken ct = default) =>
        documents.ListProjected(campaign, actor, after, limit, async (tx, rows, unreadable, next) =>
        {
            var items = new List<ArchetypeSetView>();
            foreach (var row in rows)
                items.Add(await View(tx, row, ct));
            return new ArchetypeSetPage(tx.State.Revision, items.ToArray(), unreadable, next);
        }, ct);

    public Task<Result<ArchetypeSetView>> Read(Guid campaign, UserIdentity actor, Guid set, long revision, long expectedCampaignRevision,
        CancellationToken ct = default) => documents.ReadRevisionProjected(campaign, actor, set, revision, expectedCampaignRevision,
            async (tx, document) => Result<ArchetypeSetView>.Success(await View(tx, document, ct)), ct);

    public async Task<Result<ArchetypeSetPin>> Save(Guid campaign, UserIdentity actor, ArchetypeSetRequest input, CancellationToken ct = default)
    {
        var saved = await documents.SaveGenerated(campaign, actor, input.SetId, input.ExpectedSetRevision, input.ExpectedCampaignRevision, (tx, previous) =>
        {
            Result<string> Build()
            {
                if (!ValidName(input.Name) || input.Recipe?.Valid() != true)
                    return Result<string>.Fail("invalid_archetype_set");
                // Uma versão nova por cima de uma que não abre esconderia o problema.
                if (previous is not null && Decode(previous) is null)
                    return Result<string>.Fail("archetype_set_unreadable");
                var json = JsonSerializer.Serialize(new ArchetypeSetSnapshot(Kind, input.Name, Canonical(input.Recipe)), Options);
                return previous is not null && previous.Revision == input.ExpectedSetRevision && previous.SnapshotJson == json
                    ? Result<string>.Fail("archetype_set_unchanged") : Result<string>.Success(json);
            }
            return Task.FromResult(Build());
        }, _ => true, ct);
        return saved.IsSuccess ? Result<ArchetypeSetPin>.Success(new(input.SetId, saved.Value!.Document.Revision)) : Result<ArchetypeSetPin>.Fail(saved.Error!);
    }
}
