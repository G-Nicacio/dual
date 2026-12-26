using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

// Só parâmetros reutilizáveis. Relíquia, identidade, aquisição, concessão natural, trava, seed e quantidade não têm campo aqui,
// e um campo desconhecido recusa o pedido inteiro em vez de ser ignorado.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record GenerationTemplateRecipe(int Level, decimal Potential, decimal EnergyStock, decimal Variability, int Specialization,
    AttributeKind[] Primary, AttributeKind[] Secondary,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? SkillPriorities = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? MasteryPriorities = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickGenetics? Genetics = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickLimits? Limits = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickLevelChoice[]? LevelChoices = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? OriginPreset = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickVariability? VariabilityOverrides = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? ExtremeChance = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickOptimization? Optimization = null);
public sealed record GenerationTemplatePin(Guid TemplateId, long Revision);
// Conjuntos guardados que acompanham o template (D09-158), cada um numa versão fixa. É referência: não copia o conteúdo, não entra na receita
// nem no sorteio, e não é herdado das bases. Usar continua sendo um gesto do mestre na preparação.
public sealed record GenerationTemplateSet([property: JsonRequired] Guid SetId, [property: JsonRequired] long Revision,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Name = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? LatestRevision = null);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record GenerationTemplateKit(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationTemplateSet? Equipment = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationTemplateSet? Talents = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationTemplateSet? Archetype = null);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record GenerationTemplateRequest(Guid TemplateId, long ExpectedTemplateRevision, long ExpectedCampaignRevision,
    string RecipeVersion, int AlgorithmVersion, string Name, GenerationTemplatePin[] Parents, string[] Own, GenerationTemplateRecipe Recipe,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationTemplateKit? Kit = null);
public sealed record GenerationTemplateSnapshot(string Kind, string RecipeVersion, int AlgorithmVersion, string Name,
    GenerationTemplatePin[] Parents, SortedDictionary<string, JsonElement> Own,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationTemplateKit? Kit = null);

public sealed record GenerationTemplateParent(Guid TemplateId, long Revision, string? Name, long LatestRevision);
// Problem e Recipe nunca vêm juntos: template que não pode ser usado aparece com o motivo, em vez de sumir da lista.
public sealed record GenerationTemplateView(Guid TemplateId, long Revision, long LatestRevision,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Name,
    GenerationTemplateParent[] Parents, string[] Own,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationTemplateRecipe? Recipe,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyDictionary<string, GenerationTemplatePin>? Sources,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Problem,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationTemplateKit? Kit = null);
public sealed record GenerationTemplatePage(long CurrentCampaignRevision, GenerationTemplateView[] Items, int Unreadable, Guid? Next);

// Biblioteca privada do mestre, por campanha (D09-159, D09-160, D09-172). Publicar só acrescenta uma revisão: nada aqui
// alcança ficha, rascunho ou template já gravado. Usa a tabela de revisões privadas, sem migração, com a própria versão de formato.
public sealed class GenerationTemplates(IGenerationDraftStore store)
{
    public const int SchemaVersion = 1001;
    public const int MaximumNameLength = 80;
    // Limites operacionais da tela, não regras de RPG.
    public const int MaximumParents = 8;
    public const int MaximumLineage = 64;
    private const string Kind = "generation-template-v1";
    public static readonly string[] Parts = ["origin", "level", "potential", "energyStock", "variability", "specialization",
        "skillPriorities", "masteryPriorities", "limits"];
    private static readonly JsonSerializerOptions Options = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true
    };

    private sealed record LevelPart(int Level,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickLevelChoice[]? Choices = null);
    private sealed record PotentialPart(decimal Potential,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickPotentialChoice[]? Choices = null);
    private sealed record StockPart(decimal Stock,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickStockRange? Range = null);
    // Só para template com variabilidade por categoria ou escolha inteligente; sem elas, a parte continua sendo o número sozinho.
    private sealed record VariabilityPart(decimal General,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickVariability? Overrides = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickOptimization? Optimization = null);
    private sealed record SpecializationPart(int Percent, AttributeKind[] Primary, AttributeKind[] Secondary,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? ExtremeChance = null);
    private sealed record Lineage(ResolvedTemplate<string, JsonElement> Template, GenerationTemplateRecipe Recipe);

    private readonly GenerationDraftService documents = new(store, SchemaVersion);

    private static decimal Plain(decimal value) => decimal.Parse(value.ToString("G29", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
    private static decimal? Plain(decimal? value) => value is { } number ? Plain(number) : null;
    private static JsonElement Json<T>(T value) => JsonSerializer.SerializeToElement(value, Options);
    private static DefinitionPin Pin(GenerationTemplatePin pin) => new(pin.TemplateId.ToString("D"), pin.Revision.ToString(CultureInfo.InvariantCulture));
    private static GenerationTemplatePin Unpin(DefinitionPin pin) => new(Guid.ParseExact(pin.Id, "D"), long.Parse(pin.Version, CultureInfo.InvariantCulture));

    // A própria prévia valida a receita. Limite que não fecha com uma seed não torna a receita inválida: quem diz isso é a geração.
    private static Result<GenerationTemplateRecipe> Canonical(CampaignState state, Guid actor, GenerationTemplateRecipe recipe)
    {
        var built = GenerationQuickPreview.Build(state, actor, new(state.Revision, "0", 1, recipe.Level, recipe.Potential, recipe.EnergyStock,
            recipe.Variability, recipe.Specialization, recipe.Primary, recipe.Secondary, SkillPriorities: recipe.SkillPriorities,
            MasteryPriorities: recipe.MasteryPriorities, Genetics: recipe.Genetics, OriginPreset: recipe.OriginPreset, Limits: recipe.Limits,
            LevelChoices: recipe.LevelChoices, VariabilityOverrides: recipe.VariabilityOverrides, ExtremeChance: recipe.ExtremeChance, Optimization: recipe.Optimization));
        if (!built.IsSuccess && built.Error != GenerationQuickPreview.LimitsInfeasible)
            return Result<GenerationTemplateRecipe>.Fail(built.Error!);
        return Result<GenerationTemplateRecipe>.Success(recipe with
        {
            Potential = Plain(recipe.Potential),
            EnergyStock = Plain(recipe.EnergyStock),
            Variability = Plain(recipe.Variability),
            Primary = recipe.Primary ?? [],
            Secondary = recipe.Secondary ?? [],
            SkillPriorities = GenerationQuickPreview.CanonicalPriorities(recipe.SkillPriorities),
            MasteryPriorities = GenerationQuickPreview.CanonicalPriorities(recipe.MasteryPriorities),
            Genetics = recipe.Genetics is { } genetics ? new(genetics.PotentialChoices?.OrderBy(choice => choice.Potential)
                .Select(choice => choice with { Potential = Plain(choice.Potential) }).ToArray(), genetics.StockRange) : null,
            Limits = GenerationQuickPreview.CanonicalLimits(recipe.Limits),
            LevelChoices = recipe.LevelChoices?.OrderBy(choice => choice.Level).ToArray(),
            VariabilityOverrides = recipe.VariabilityOverrides is { } own ? new(Plain(own.Attributes), Plain(own.Skills), Plain(own.Masteries)) : null,
            ExtremeChance = Plain(recipe.ExtremeChance)
        });
    }

    private static JsonElement Part(GenerationTemplateRecipe recipe, string part) => part switch
    {
        "origin" => Json(recipe.OriginPreset),
        "level" => Json(new LevelPart(recipe.Level, recipe.LevelChoices)),
        "potential" => Json(new PotentialPart(recipe.Potential, recipe.Genetics?.PotentialChoices)),
        "energyStock" => Json(new StockPart(recipe.EnergyStock, recipe.Genetics?.StockRange)),
        "variability" => recipe.VariabilityOverrides is not null || recipe.Optimization is not null
            ? Json(new VariabilityPart(recipe.Variability, recipe.VariabilityOverrides, recipe.Optimization)) : Json(recipe.Variability),
        "specialization" => Json(new SpecializationPart(recipe.Specialization, recipe.Primary, recipe.Secondary, recipe.ExtremeChance)),
        "skillPriorities" => Json(recipe.SkillPriorities),
        "masteryPriorities" => Json(recipe.MasteryPriorities),
        "limits" => Json(recipe.Limits),
        _ => throw new ArgumentOutOfRangeException(nameof(part))
    };

    private static GenerationTemplateRecipe Compose(IReadOnlyDictionary<string, TemplateSource<JsonElement>> parts)
    {
        T Read<T>(string part) => parts[part].Value.Deserialize<T>(Options)!;
        var level = Read<LevelPart>("level");
        var potential = Read<PotentialPart>("potential");
        var stock = Read<StockPart>("energyStock");
        var specialization = Read<SpecializationPart>("specialization");
        var byCategory = parts["variability"].Value.ValueKind == JsonValueKind.Object ? Read<VariabilityPart>("variability") : null;
        return new(level.Level, potential.Potential, stock.Stock, byCategory?.General ?? Read<decimal>("variability"), specialization.Percent,
            specialization.Primary, specialization.Secondary, Read<string[]?>("skillPriorities"), Read<string[]?>("masteryPriorities"),
            potential.Choices is null && stock.Range is null ? null : new(potential.Choices, stock.Range),
            Read<GenerationQuickLimits?>("limits"), level.Choices, Read<string?>("origin"), byCategory?.Overrides, specialization.ExtremeChance, byCategory?.Optimization);
    }

    // O selo só prova que o texto não mudou depois de gravado, não que o conteúdo tenha a forma certa.
    private static bool ValidPart(string part, JsonElement value)
    {
        bool Is<T>() => value.Deserialize<T>(Options) is not null;
        return part switch
        {
            "level" => Is<LevelPart>(),
            "potential" => Is<PotentialPart>(),
            "energyStock" => Is<StockPart>(),
            "variability" => value.ValueKind == JsonValueKind.Object ? Is<VariabilityPart>() : Is<decimal>(),
            "specialization" => Is<SpecializationPart>(),
            "skillPriorities" or "masteryPriorities" => value.ValueKind == JsonValueKind.Null || Is<string[]>(),
            "limits" => value.ValueKind == JsonValueKind.Null || Is<GenerationQuickLimits>(),
            "origin" => value.ValueKind == JsonValueKind.Null || Is<string>(),
            _ => false
        };
    }

    private static bool CurrentRecipe(GenerationTemplateSnapshot snapshot) =>
        snapshot.RecipeVersion == GenerationQuickPreview.Version && snapshot.AlgorithmVersion == GenerationSeed.CurrentAlgorithmVersion;

    private static bool ValidShape(string? name, GenerationTemplatePin[]? parents, IEnumerable<string>? own) =>
        name is { Length: > 0 and <= MaximumNameLength } && name == name.Trim() && !name.Any(char.IsControl)
        && parents is { Length: <= MaximumParents } && parents.All(pin => pin is not null && pin.TemplateId != Guid.Empty && pin.Revision > 0)
        && parents.Select(pin => pin.TemplateId).Distinct().Count() == parents.Length
        && own is not null && own.All(part => Parts.Contains(part, StringComparer.Ordinal)) && own.Distinct(StringComparer.Ordinal).Count() == own.Count();

    private static (GenerationTemplateSet? Set, int Schema)[] Sets(GenerationTemplateKit kit) =>
        [(kit.Equipment, GenerationEquipmentSets.SchemaVersion), (kit.Talents, GenerationTalentSets.SchemaVersion), (kit.Archetype, GenerationArchetypes.SchemaVersion)];
    // Nome e versão mais nova são da leitura: gravado, o conjunto é só id e versão.
    private static bool ValidKit(GenerationTemplateKit? kit) => kit is null
        || Sets(kit).Any(entry => entry.Set is not null) && Sets(kit).All(entry => entry.Set is null or { Revision: > 0, Name: null, LatestRevision: null } && entry.Set?.SetId != Guid.Empty);

    // Mesma conferência de uma base: a versão citada precisa ser desta campanha, desta biblioteca e estar íntegra.
    private static async Task<GenerationTemplateSet?> Named(IGenerationDraftTransaction tx, GenerationTemplateSet set, int schema, CancellationToken ct)
    {
        if (await tx.ReadRevision(set.SetId, set.Revision, ct) is not { } document || document.Revision != set.Revision
            || !GenerationDraftService.Valid(document, tx.State.Id, set.SetId, schema))
            return null;
        try
        {
            using var json = JsonDocument.Parse(document.SnapshotJson);
            return json.RootElement.TryGetProperty("Name", out var name) && name.ValueKind == JsonValueKind.String
                ? set with { Name = name.GetString(), LatestRevision = (await tx.ReadLatest(set.SetId, ct))?.Revision ?? set.Revision } : null;
        }
        catch (JsonException) { return null; }
    }

    // Conjunto que não pode mais ser lido aparece sem nome, em vez de derrubar o template: a receita não depende dele.
    private static async Task<GenerationTemplateKit?> ReadKit(IGenerationDraftTransaction tx, GenerationTemplateKit? kit, CancellationToken ct)
    {
        async Task<GenerationTemplateSet?> Read(GenerationTemplateSet? set, int schema) => set is null ? null : await Named(tx, set, schema, ct) ?? set;
        return kit is null ? null : new(await Read(kit.Equipment, GenerationEquipmentSets.SchemaVersion),
            await Read(kit.Talents, GenerationTalentSets.SchemaVersion), await Read(kit.Archetype, GenerationArchetypes.SchemaVersion));
    }

    private static GenerationTemplateSnapshot? Decode(GenerationDraftDocument document)
    {
        try
        {
            var snapshot = JsonSerializer.Deserialize<GenerationTemplateSnapshot>(document.SnapshotJson, Options);
            return snapshot is not null && snapshot.Kind == Kind && ValidShape(snapshot.Name, snapshot.Parents, snapshot.Own?.Keys) && ValidKit(snapshot.Kit)
                && (snapshot.Parents.Length > 0 || snapshot.Own!.Count == Parts.Length)
                // A forma das partes só é conhecida para a receita atual; de uma versão antiga, o motivo mostrado é a versão.
                && (!CurrentRecipe(snapshot) || snapshot.Own!.All(part => ValidPart(part.Key, part.Value))) ? snapshot : null;
        }
        catch (JsonException) { return null; }
    }

    // Uma base citada não passou pela conferência da lista: selo, campanha, identidade e formato são conferidos antes de ler qualquer campo dela.
    private static GenerationTemplateSnapshot? Trusted(IGenerationDraftTransaction tx, GenerationDraftDocument document, GenerationTemplatePin pin) =>
        document.Revision == pin.Revision && GenerationDraftService.Valid(document, tx.State.Id, pin.TemplateId, SchemaVersion) ? Decode(document) : null;

    // Lê cada ancestral na revisão citada. Citar o próprio template, mesmo numa revisão antiga dele, já é ciclo.
    private static async Task<Result<Lineage>> Resolve(IGenerationDraftTransaction tx, Guid template, long revision,
        GenerationTemplateSnapshot root, CancellationToken ct)
    {
        var nodes = new Dictionary<DefinitionPin, TemplateNode<string, JsonElement>>();
        void Add(GenerationTemplatePin pin, GenerationTemplateSnapshot snapshot) =>
            nodes[Pin(pin)] = new(Pin(pin), snapshot.Parents.Select(Pin).ToArray(), snapshot.Own);
        Add(new(template, revision), root);
        if (!CurrentRecipe(root))
            return Result<Lineage>.Fail("template_recipe_version_unavailable");
        var pending = new Queue<GenerationTemplatePin>(root.Parents);
        while (pending.TryDequeue(out var pin))
        {
            if (pin.TemplateId == template)
                return Result<Lineage>.Fail("template_inheritance_cycle");
            if (nodes.ContainsKey(Pin(pin)))
                continue;
            if (nodes.Count > MaximumLineage)
                return Result<Lineage>.Fail("template_resolution_limit");
            // A leitura é sempre da campanha travada: template de outra campanha simplesmente não existe aqui.
            if (await tx.ReadRevision(pin.TemplateId, pin.Revision, ct) is not { } document)
                return Result<Lineage>.Fail("template_revision_unavailable");
            if (Trusted(tx, document, pin) is not { } snapshot)
                return Result<Lineage>.Fail("template_revision_unreadable");
            if (snapshot.RecipeVersion != root.RecipeVersion || snapshot.AlgorithmVersion != root.AlgorithmVersion)
                return Result<Lineage>.Fail("template_recipe_version_unavailable");
            Add(pin, snapshot);
            foreach (var parent in snapshot.Parents)
                pending.Enqueue(parent);
        }
        var resolved = TemplateInheritance.Resolve(Pin(new GenerationTemplatePin(template, revision)), key => nodes.GetValueOrDefault(key), JsonElement.DeepEquals);
        if (!resolved.IsSuccess)
            return Result<Lineage>.Fail(resolved.Error!);
        try { return Result<Lineage>.Success(new(resolved.Value!, Compose(resolved.Value!.Parts))); }
        catch (Exception error) when (error is JsonException or KeyNotFoundException) { return Result<Lineage>.Fail("template_revision_unreadable"); }
    }

    private static async Task<GenerationTemplateView> View(IGenerationDraftTransaction tx, Guid actor, GenerationDraftDocument document, CancellationToken ct)
    {
        var latest = (await tx.ReadLatest(document.DraftId, ct))?.Revision ?? document.Revision;
        if (Decode(document) is not { } snapshot)
            return new(document.DraftId, document.Revision, latest, null, [], [], null, null, "template_revision_unreadable");
        var parents = new List<GenerationTemplateParent>();
        foreach (var pin in snapshot.Parents)
        {
            var parent = await tx.ReadRevision(pin.TemplateId, pin.Revision, ct);
            parents.Add(new(pin.TemplateId, pin.Revision, parent is null ? null : Trusted(tx, parent, pin)?.Name,
                (await tx.ReadLatest(pin.TemplateId, ct))?.Revision ?? pin.Revision));
        }
        var lineage = await Resolve(tx, document.DraftId, document.Revision, snapshot, ct);
        // A receita que sai daqui passa pela mesma validação e pela mesma forma de quem entra: valor fora da regra não vira template utilizável.
        if (lineage.IsSuccess && (Canonical(tx.State, actor, lineage.Value!.Recipe).Value is not { } recipe
            || Parts.Any(part => !JsonElement.DeepEquals(Part(recipe, part), lineage.Value.Template.Parts[part].Value))))
            lineage = Result<Lineage>.Fail("template_revision_unreadable");
        return new(document.DraftId, document.Revision, latest, snapshot.Name, parents.ToArray(),
            Parts.Where(snapshot.Own.ContainsKey).ToArray(), lineage.Value?.Recipe,
            lineage.Value?.Template.Parts.ToDictionary(part => part.Key, part => Unpin(part.Value.From)), lineage.Error, await ReadKit(tx, snapshot.Kit, ct));
    }

    public Task<Result<GenerationTemplatePage>> List(Guid campaign, UserIdentity actor, Guid? after = null, int limit = 20, CancellationToken ct = default) =>
        documents.ListProjected(campaign, actor, after, limit, async (tx, rows, unreadable, next) =>
        {
            var items = new List<GenerationTemplateView>();
            foreach (var row in rows)
                items.Add(await View(tx, actor.Id, row, ct));
            return new GenerationTemplatePage(tx.State.Revision, items.ToArray(), unreadable, next);
        }, ct);

    public Task<Result<GenerationTemplateView>> Read(Guid campaign, UserIdentity actor, Guid template, long revision, long expectedCampaignRevision,
        CancellationToken ct = default) => documents.ReadRevisionProjected(campaign, actor, template, revision, expectedCampaignRevision,
            async (tx, document) => Result<GenerationTemplateView>.Success(await View(tx, actor.Id, document, ct)), ct);

    public async Task<Result<GenerationTemplatePin>> Save(Guid campaign, UserIdentity actor, GenerationTemplateRequest input, CancellationToken ct = default)
    {
        var saved = await documents.SaveGenerated(campaign, actor, input.TemplateId, input.ExpectedTemplateRevision, input.ExpectedCampaignRevision,
            async (tx, previous) =>
            {
                if (input.RecipeVersion != GenerationQuickPreview.Version || input.AlgorithmVersion != GenerationSeed.CurrentAlgorithmVersion)
                    return Result<string>.Fail("template_recipe_version_unavailable");
                if (input.Recipe is null || !ValidShape(input.Name, input.Parents, input.Own) || !ValidKit(input.Kit))
                    return Result<string>.Fail("invalid_generation_template");
                if (input.Parents.Length == 0 && input.Own.Length != Parts.Length)
                    return Result<string>.Fail("template_part_without_parent");
                foreach (var (set, schema) in input.Kit is null ? [] : Sets(input.Kit))
                    if (set is not null && await Named(tx, set, schema, ct) is null)
                        return Result<string>.Fail("template_set_unavailable");
                // Sem abrir a versão atual, ninguém sabe o que ela herda: uma versão nova por cima esconderia essa perda.
                // Versão de receita antiga passa: nome e bases dela são legíveis, e publicar com a receita atual é o caminho de recuperação.
                if (previous is not null && (await View(tx, actor.Id, previous, ct)).Problem is ("template_revision_unreadable" or "template_revision_unavailable") and var problem)
                    return Result<string>.Fail(problem);
                var recipe = Canonical(tx.State, actor.Id, input.Recipe);
                if (!recipe.IsSuccess)
                    return Result<string>.Fail(recipe.Error!);
                var own = new SortedDictionary<string, JsonElement>(input.Own.ToDictionary(part => part, part => Part(recipe.Value!, part)), StringComparer.Ordinal);
                var snapshot = new GenerationTemplateSnapshot(Kind, input.RecipeVersion, input.AlgorithmVersion, input.Name,
                    input.Parents.OrderBy(pin => pin.TemplateId).ToArray(), own, input.Kit);
                var lineage = await Resolve(tx, input.TemplateId, checked(input.ExpectedTemplateRevision + 1), snapshot, ct);
                if (!lineage.IsSuccess)
                    return Result<string>.Fail(lineage.Error!);
                // O que o mestre viu precisa ser o que fica gravado: parte herdada diferente da receita pedida é recusada, não trocada.
                if (Parts.Any(part => !JsonElement.DeepEquals(lineage.Value!.Template.Parts[part].Value, Part(recipe.Value!, part))))
                    return Result<string>.Fail("template_part_differs_from_parent");
                var json = JsonSerializer.Serialize(snapshot, Options);
                return previous is not null && previous.Revision == input.ExpectedTemplateRevision && previous.SnapshotJson == json
                    ? Result<string>.Fail("template_unchanged") : Result<string>.Success(json);
            }, _ => true, ct);
        return saved.IsSuccess ? Result<GenerationTemplatePin>.Success(new(input.TemplateId, saved.Value!.Document.Revision))
            : Result<GenerationTemplatePin>.Fail(saved.Error!);
    }
}
