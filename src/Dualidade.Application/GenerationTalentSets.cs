using System.Text.Json;
using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

// Só as preferências por talento, no mesmo formato da preparação. Ficha, seed, pontos e concessão não têm campo aqui,
// e um campo desconhecido ou ausente recusa o pedido inteiro.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TalentSetRecipe([property: JsonRequired] StarterTalentPreference[] Preferences);
public sealed record TalentSetPin(Guid SetId, long Revision);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TalentSetRequest([property: JsonRequired] Guid SetId, [property: JsonRequired] long ExpectedSetRevision,
    [property: JsonRequired] long ExpectedCampaignRevision, [property: JsonRequired] string Name, [property: JsonRequired] TalentSetRecipe Recipe);
public sealed record TalentSetSnapshot(string Kind, string Name, TalentSetRecipe Recipe);
// Com Problem as preferências não podem ser usadas agora, mas continuam visíveis quando dá para ler.
public sealed record TalentSetView(Guid SetId, long Revision, long LatestRevision,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] TalentSetRecipe? Recipe,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Problem);
public sealed record TalentSetPage(long CurrentCampaignRevision, TalentSetView[] Items, int Unreadable, Guid? Next);

// Preferências de talento reutilizáveis, privadas do mestre e por campanha (D09-078). Guardar não concede talento:
// usar um conjunto só preenche a escolha da preparação, que continua conferindo cada candidato e pedindo confirmação.
public sealed class GenerationTalentSets(IGenerationDraftStore store)
{
    public const int SchemaVersion = 1003;
    public const int MaximumNameLength = 80;
    private const string Kind = "generation-talent-set-v1";
    private static readonly JsonSerializerOptions Options = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };
    private readonly GenerationDraftService documents = new(store, SchemaVersion);

    private static bool ValidName(string? name) =>
        name is { Length: > 0 and <= MaximumNameLength } && name == name.Trim() && !name.Any(char.IsControl);

    private static TalentSetSnapshot? Decode(GenerationDraftDocument document)
    {
        try
        {
            var snapshot = JsonSerializer.Deserialize<TalentSetSnapshot>(document.SnapshotJson, Options);
            // Aqui só a forma. Se cada talento ainda pode ser usado, quem responde é a mesma conferência da preparação.
            return snapshot is { Kind: Kind, Recipe.Preferences.Length: > 0 } && ValidName(snapshot.Name)
                && StarterTalentPreferences.Canonical(snapshot.Recipe.Preferences, snapshot.Recipe.Preferences.Select(item => item?.Id ?? "").ToArray()) is not null ? snapshot : null;
        }
        catch (JsonException) { return null; }
    }

    private static async Task<TalentSetView> View(IGenerationDraftTransaction tx, GenerationDraftDocument document, CancellationToken ct)
    {
        var latest = (await tx.ReadLatest(document.DraftId, ct))?.Revision ?? document.Revision;
        return Decode(document) is { } snapshot
            ? new(document.DraftId, document.Revision, latest, snapshot.Name, snapshot.Recipe,
                CatalogTalentPolicies.CheckPreferences(tx.State, snapshot.Recipe.Preferences, CatalogTalentPolicies.Policies(tx.State)).Error)
            : new(document.DraftId, document.Revision, latest, null, null, "talent_set_unreadable");
    }

    public Task<Result<TalentSetPage>> List(Guid campaign, UserIdentity actor, Guid? after = null, int limit = 20, CancellationToken ct = default) =>
        documents.ListProjected(campaign, actor, after, limit, async (tx, rows, unreadable, next) =>
        {
            var items = new List<TalentSetView>();
            foreach (var row in rows)
                items.Add(await View(tx, row, ct));
            return new TalentSetPage(tx.State.Revision, items.ToArray(), unreadable, next);
        }, ct);

    public Task<Result<TalentSetView>> Read(Guid campaign, UserIdentity actor, Guid set, long revision, long expectedCampaignRevision,
        CancellationToken ct = default) => documents.ReadRevisionProjected(campaign, actor, set, revision, expectedCampaignRevision,
            async (tx, document) => Result<TalentSetView>.Success(await View(tx, document, ct)), ct);

    public async Task<Result<TalentSetPin>> Save(Guid campaign, UserIdentity actor, TalentSetRequest input, CancellationToken ct = default)
    {
        var saved = await documents.SaveGenerated(campaign, actor, input.SetId, input.ExpectedSetRevision, input.ExpectedCampaignRevision, (tx, previous) =>
        {
            Result<string> Build()
            {
                if (!ValidName(input.Name) || input.Recipe is null)
                    return Result<string>.Fail("invalid_talent_set");
                // Uma versão nova por cima de uma que não abre esconderia o problema.
                if (previous is not null && Decode(previous) is null)
                    return Result<string>.Fail("talent_set_unreadable");
                var preferences = CatalogTalentPolicies.CheckPreferences(tx.State, input.Recipe.Preferences, CatalogTalentPolicies.Policies(tx.State));
                if (!preferences.IsSuccess)
                    return Result<string>.Fail(preferences.Error!);
                var json = JsonSerializer.Serialize(new TalentSetSnapshot(Kind, input.Name, new(preferences.Value!)), Options);
                return previous is not null && previous.Revision == input.ExpectedSetRevision && previous.SnapshotJson == json
                    ? Result<string>.Fail("talent_set_unchanged") : Result<string>.Success(json);
            }
            return Task.FromResult(Build());
        }, _ => true, ct);
        return saved.IsSuccess ? Result<TalentSetPin>.Success(new(input.SetId, saved.Value!.Document.Revision)) : Result<TalentSetPin>.Fail(saved.Error!);
    }
}
