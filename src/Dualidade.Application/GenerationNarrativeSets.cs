using System.Text.Json;
using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

// Só a lista de nomes e as faixas do mestre, no mesmo formato da preparação. Um campo desconhecido recusa o pedido inteiro.
public sealed record NarrativeSetPin(Guid SetId, long Revision);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record NarrativeSetRequest([property: JsonRequired] Guid SetId, [property: JsonRequired] long ExpectedSetRevision,
    [property: JsonRequired] long ExpectedCampaignRevision, [property: JsonRequired] string Name, [property: JsonRequired] NarrativeRecipe Recipe);
public sealed record NarrativeSetSnapshot(string Kind, string Name, NarrativeRecipe Recipe);
// Com Problem o conjunto não pode ser usado agora, mas continua visível quando dá para ler.
public sealed record NarrativeSetView(Guid SetId, long Revision, long LatestRevision,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] NarrativeRecipe? Recipe,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Problem);
public sealed record NarrativeSetPage(long CurrentCampaignRevision, NarrativeSetView[] Items, int Unreadable, Guid? Next);

// Nomes e faixas reutilizáveis, privados do mestre e por campanha (D09-198). Usar um conjunto só preenche a escolha da preparação.
public sealed class GenerationNarrativeSets(IGenerationDraftStore store)
{
    public const int SchemaVersion = 1004;
    public const int MaximumNameLength = 80;
    private const string Kind = "generation-narrative-set-v1";
    private static readonly JsonSerializerOptions Options = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };
    private readonly GenerationDraftService documents = new(store, SchemaVersion);

    private static bool ValidName(string? name) =>
        name is { Length: > 0 and <= MaximumNameLength } && name == name.Trim() && !name.Any(char.IsControl);

    private static NarrativeRecipe Canonical(NarrativeRecipe recipe) => recipe with
    {
        Bodies = recipe.Bodies?.OrderBy(body => body.Age?.Minimum).ToArray()
    };

    private static NarrativeSetSnapshot? Decode(GenerationDraftDocument document)
    {
        try
        {
            var snapshot = JsonSerializer.Deserialize<NarrativeSetSnapshot>(document.SnapshotJson, Options);
            return snapshot is { Kind: Kind, Recipe: not null } && ValidName(snapshot.Name) && NarrativeTraits.Error(snapshot.Recipe) is null ? snapshot : null;
        }
        catch (JsonException) { return null; }
    }

    private static async Task<NarrativeSetView> View(IGenerationDraftTransaction tx, GenerationDraftDocument document, CancellationToken ct)
    {
        var latest = (await tx.ReadLatest(document.DraftId, ct))?.Revision ?? document.Revision;
        return Decode(document) is { } snapshot
            ? new(document.DraftId, document.Revision, latest, snapshot.Name, snapshot.Recipe, null)
            : new(document.DraftId, document.Revision, latest, null, null, "narrative_set_unreadable");
    }

    public Task<Result<NarrativeSetPage>> List(Guid campaign, UserIdentity actor, Guid? after = null, int limit = 20, CancellationToken ct = default) =>
        documents.ListProjected(campaign, actor, after, limit, async (tx, rows, unreadable, next) =>
        {
            var items = new List<NarrativeSetView>();
            foreach (var row in rows)
                items.Add(await View(tx, row, ct));
            return new NarrativeSetPage(tx.State.Revision, items.ToArray(), unreadable, next);
        }, ct);

    public Task<Result<NarrativeSetView>> Read(Guid campaign, UserIdentity actor, Guid set, long revision, long expectedCampaignRevision,
        CancellationToken ct = default) => documents.ReadRevisionProjected(campaign, actor, set, revision, expectedCampaignRevision,
            async (tx, document) => Result<NarrativeSetView>.Success(await View(tx, document, ct)), ct);

    public async Task<Result<NarrativeSetPin>> Save(Guid campaign, UserIdentity actor, NarrativeSetRequest input, CancellationToken ct = default)
    {
        var saved = await documents.SaveGenerated(campaign, actor, input.SetId, input.ExpectedSetRevision, input.ExpectedCampaignRevision, (tx, previous) =>
        {
            Result<string> Build()
            {
                if (!ValidName(input.Name) || input.Recipe is null)
                    return Result<string>.Fail("invalid_narrative_set");
                // Uma versão nova por cima de uma que não abre esconderia o problema.
                if (previous is not null && Decode(previous) is null)
                    return Result<string>.Fail("narrative_set_unreadable");
                if (NarrativeTraits.Error(input.Recipe) is { } error)
                    return Result<string>.Fail(error);
                var json = JsonSerializer.Serialize(new NarrativeSetSnapshot(Kind, input.Name, Canonical(input.Recipe)), Options);
                return previous is not null && previous.Revision == input.ExpectedSetRevision && previous.SnapshotJson == json
                    ? Result<string>.Fail("narrative_set_unchanged") : Result<string>.Success(json);
            }
            return Task.FromResult(Build());
        }, _ => true, ct);
        return saved.IsSuccess ? Result<NarrativeSetPin>.Success(new(input.SetId, saved.Value!.Document.Revision)) : Result<NarrativeSetPin>.Fail(saved.Error!);
    }
}
