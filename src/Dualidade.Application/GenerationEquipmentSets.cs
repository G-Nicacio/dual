using System.Text.Json;
using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

// Só a escolha do mestre: modelos versionados, posição, quantidade, integridade inicial, modo e pesos. Dono, cópia, preço, estoque e Relíquia
// não têm campo aqui, e um campo desconhecido recusa o pedido inteiro em vez de ser ignorado.
// Campo ausente também recusa: posição omitida não vira mochila, nem modo omitido vira manual. Só a quantidade tem o padrão de sempre, 1,
// e a integridade ausente é a máxima do modelo.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record EquipmentSetItem([property: JsonRequired] string ModelId, [property: JsonRequired] string Version,
    [property: JsonRequired] EquipmentPlacement Placement, int Quantity = 1,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Integrity = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Percent = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] EquipmentDefenseProfile? Profile = null);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record EquipmentSetRecipe([property: JsonRequired] bool Assisted, [property: JsonRequired] EquipmentSetItem[] Items,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] EquipmentRarityWeight[]? RarityWeights = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] LegendaryEquipmentRecipe? Legendary = null);
public sealed record EquipmentSetPin(Guid SetId, long Revision);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record EquipmentSetRequest([property: JsonRequired] Guid SetId, [property: JsonRequired] long ExpectedSetRevision,
    [property: JsonRequired] long ExpectedCampaignRevision, [property: JsonRequired] string Name, [property: JsonRequired] EquipmentSetRecipe Recipe);
public sealed record EquipmentSetSnapshot(string Kind, string Name, EquipmentSetRecipe Recipe);
// Com Problem o conjunto não pode ser usado agora. A receita continua visível quando dá para ler, para o mestre saber o que falta.
public sealed record EquipmentSetView(Guid SetId, long Revision, long LatestRevision,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Name,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] EquipmentSetRecipe? Recipe,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Problem);
public sealed record EquipmentSetPage(long CurrentCampaignRevision, EquipmentSetView[] Items, int Unreadable, Guid? Next);

// Conjuntos de equipamento reutilizáveis, privados do mestre e por campanha (D09-086). Guardar não cria item nem entrega nada:
// usar um conjunto só preenche a escolha da preparação, que continua conferindo a ficha e pedindo confirmação.
public sealed class GenerationEquipmentSets(IGenerationDraftStore store)
{
    public const int SchemaVersion = 1002;
    public const int MaximumNameLength = 80;
    private const string Kind = "generation-equipment-set-v1";
    private static readonly JsonSerializerOptions Options = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };
    private readonly GenerationDraftService documents = new(store, SchemaVersion);

    private static bool ValidName(string? name) =>
        name is { Length: > 0 and <= MaximumNameLength } && name == name.Trim() && !name.Any(char.IsControl);

    // As mesmas recusas da preparação, menos a carga: ela depende da ficha de quem vai usar.
    private static string? Error(CampaignState state, EquipmentSetRecipe recipe)
    {
        if (recipe.Items is not { Length: > 0 } items || items.Any(item => item is null))
            return "generation_equipment_invalid_plan";
        var choices = items.Select(item => new ManualEquipmentChoice(item.ModelId, item.Version, item.Placement, item.Quantity, item.Integrity, item.Percent, item.Profile)).ToArray();
        return recipe.Assisted ? AssistedCandidateEquipment.Error(state, choices, recipe.RarityWeights, recipe.Legendary)
            : recipe.Legendary is not null ? "generation_legendary_invalid" : recipe.RarityWeights is not null ? "generation_equipment_rarity_weights_invalid" : ManualCandidateEquipment.Check(state, choices).Error;
    }

    private static EquipmentSetRecipe Canonical(EquipmentSetRecipe recipe) => recipe with
    {
        Items = recipe.Items.OrderBy(item => item.Placement).ThenBy(item => item.ModelId, StringComparer.Ordinal)
            .ThenBy(item => item.Version, StringComparer.Ordinal).ToArray(),
        RarityWeights = recipe.RarityWeights?.OrderBy(weight => weight.Rarity).ToArray()
    };

    private static EquipmentSetSnapshot? Decode(GenerationDraftDocument document)
    {
        try
        {
            var snapshot = JsonSerializer.Deserialize<EquipmentSetSnapshot>(document.SnapshotJson, Options);
            return snapshot is { Kind: Kind, Recipe.Items.Length: > 0 and <= 12 } && ValidName(snapshot.Name)
                && snapshot.Recipe.Items.All(item => item is not null) && snapshot.Recipe.RarityWeights?.All(weight => weight is not null) != false ? snapshot : null;
        }
        catch (JsonException) { return null; }
    }

    private static async Task<EquipmentSetView> View(IGenerationDraftTransaction tx, GenerationDraftDocument document, CancellationToken ct)
    {
        var latest = (await tx.ReadLatest(document.DraftId, ct))?.Revision ?? document.Revision;
        return Decode(document) is { } snapshot
            ? new(document.DraftId, document.Revision, latest, snapshot.Name, snapshot.Recipe, Error(tx.State, snapshot.Recipe))
            : new(document.DraftId, document.Revision, latest, null, null, "equipment_set_unreadable");
    }

    public Task<Result<EquipmentSetPage>> List(Guid campaign, UserIdentity actor, Guid? after = null, int limit = 20, CancellationToken ct = default) =>
        documents.ListProjected(campaign, actor, after, limit, async (tx, rows, unreadable, next) =>
        {
            var items = new List<EquipmentSetView>();
            foreach (var row in rows)
                items.Add(await View(tx, row, ct));
            return new EquipmentSetPage(tx.State.Revision, items.ToArray(), unreadable, next);
        }, ct);

    public Task<Result<EquipmentSetView>> Read(Guid campaign, UserIdentity actor, Guid set, long revision, long expectedCampaignRevision,
        CancellationToken ct = default) => documents.ReadRevisionProjected(campaign, actor, set, revision, expectedCampaignRevision,
            async (tx, document) => Result<EquipmentSetView>.Success(await View(tx, document, ct)), ct);

    public async Task<Result<EquipmentSetPin>> Save(Guid campaign, UserIdentity actor, EquipmentSetRequest input, CancellationToken ct = default)
    {
        var saved = await documents.SaveGenerated(campaign, actor, input.SetId, input.ExpectedSetRevision, input.ExpectedCampaignRevision, (tx, previous) =>
        {
            Result<string> Build()
            {
                if (!ValidName(input.Name) || input.Recipe is null)
                    return Result<string>.Fail("invalid_equipment_set");
                // Uma versão nova por cima de uma que não abre esconderia o problema.
                if (previous is not null && Decode(previous) is null)
                    return Result<string>.Fail("equipment_set_unreadable");
                if (Error(tx.State, input.Recipe) is { } error)
                    return Result<string>.Fail(error);
                var json = JsonSerializer.Serialize(new EquipmentSetSnapshot(Kind, input.Name, Canonical(input.Recipe)), Options);
                return previous is not null && previous.Revision == input.ExpectedSetRevision && previous.SnapshotJson == json
                    ? Result<string>.Fail("equipment_set_unchanged") : Result<string>.Success(json);
            }
            return Task.FromResult(Build());
        }, _ => true, ct);
        return saved.IsSuccess ? Result<EquipmentSetPin>.Success(new(input.SetId, saved.Value!.Document.Revision)) : Result<EquipmentSetPin>.Fail(saved.Error!);
    }
}
