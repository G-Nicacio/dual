using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

// Contagem exata, não peso: o lote sai com estes números ou não sai.
public sealed record GenerationCompositeLevelCount(int Level, int Count);
public sealed record GenerationCompositePotentialCount(decimal Potential, int Count);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record GenerationCompositeGroup(string Name, int Quantity, GenerationTemplateRecipe Recipe,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationCompositeLevelCount[]? Levels = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationCompositePotentialCount[]? Potentials = null);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record GenerationCompositeRequest(long ExpectedRevision, string Seed, GenerationCompositeGroup[] Groups);

// Cada parte é um lote comum, com a própria seed: rascunho, replay e confirmação são os que já existem.
// Preview e Error nunca vêm juntos, e uma parte que falhou não é completada por outra.
public sealed record GenerationCompositePart(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Level,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Potential,
    int Requested, string Seed,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickResult? Preview,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Error);
public sealed record GenerationCompositeGroupResult(string Name, int Requested, int Generated, GenerationCompositePart[] Parts);
public sealed record GenerationCompositeResult(long CampaignRevision, string Seed, string RecipeVersion, int AlgorithmVersion,
    int Requested, int Generated, GenerationCompositeGroupResult[] Groups);

// Lote composto (D09-010, D09-011, D09-146). Só leitura: não grava, não reserva e não confirma nada.
public static class GenerationComposites
{
    // Limites operacionais da tela, não regras de RPG. O total é o mesmo teto de uma prévia comum.
    public const int MaximumGroups = 8;
    public const int MaximumCandidates = 20;
    public const int MaximumNameLength = 60;

    private sealed record Part(int? Level, decimal? Potential, int Count, string Seed, GenerationTemplateRecipe Recipe);

    private static bool ValidName(string? name) =>
        name is { Length: > 0 and <= MaximumNameLength } && name == name.Trim() && !name.Any(char.IsControl)
        // Texto com escrita ambígua daria duas seeds para o mesmo nome na tela. A conferência de runas vem antes porque IsNormalized lança em Unicode quebrado.
        && !name.EnumerateRunes().Contains(Rune.ReplacementChar) && name.IsNormalized(NormalizationForm.FormC);

    private static string Text(decimal value) => value.ToString("G29", CultureInfo.InvariantCulture);

    // O endereço da seed é o nome do grupo e o valor da cota. Ordem, acréscimo, remoção ou falha de outro grupo não entram na conta.
    private static string Derive(GenerationSeed seed, string group, string part) =>
        seed.DeriveSubSeed(group, 0, $"composite-part-v1:{part}").ToString(CultureInfo.InvariantCulture);

    private static Result<Part[]> Parts(GenerationSeed seed, GenerationCompositeGroup group)
    {
        var recipe = group.Recipe;
        if (group.Levels is null && group.Potentials is null)
            return Result<Part[]>.Success([new(null, null, group.Quantity, Derive(seed, group.Name, "all"), recipe)]);
        // Combinar as duas exigiria escolher sozinho qual nível fica com qual Potencial. Quem decide isso é o mestre, com um grupo por combinação.
        if (group.Levels is not null && group.Potentials is not null)
            return Result<Part[]>.Fail("generation_composite_quota_axes");
        var counts = group.Levels?.Select(item => item?.Count ?? 0).ToArray() ?? group.Potentials!.Select(item => item?.Count ?? 0).ToArray();
        if (counts.Length == 0 || counts.Any(count => count < 1)
            || group.Levels?.DistinctBy(item => item.Level).Count() is { } levels && levels != counts.Length
            || group.Potentials?.DistinctBy(item => item.Potential).Count() is { } potentials && potentials != counts.Length)
            return Result<Part[]>.Fail("invalid_generation_composite_quota");
        if (counts.Sum(count => (long)count) != group.Quantity)
            return Result<Part[]>.Fail("generation_composite_quota_mismatch");
        return Result<Part[]>.Success(group.Levels is { } byLevel
            ? byLevel.OrderBy(item => item.Level).Select(item => new Part(item.Level, null, item.Count, Derive(seed, group.Name, FormattableString.Invariant($"level:{item.Level}")),
                recipe with { Level = item.Level, LevelChoices = null })).ToArray()
            : group.Potentials!.OrderBy(item => item.Potential).Select(item => new Part(null, item.Potential, item.Count, Derive(seed, group.Name, $"potential:{Text(item.Potential)}"),
                recipe with { Potential = item.Potential, Genetics = recipe.Genetics?.StockRange is { } stock ? new(StockRange: stock) : null })).ToArray());
    }

    public static Result<GenerationCompositeResult> Build(CampaignState state, Guid actor, GenerationCompositeRequest request)
    {
        if (!AccessPolicy.IsGameMaster(state, actor))
            return Result<GenerationCompositeResult>.Fail("not_found");
        if (request.ExpectedRevision != state.Revision)
            return Result<GenerationCompositeResult>.Fail("stale_revision");
        if (request.Seed is not { Length: > 0 and <= 20 } || !ulong.TryParse(request.Seed, NumberStyles.None, CultureInfo.InvariantCulture, out var raw)
            || request.Groups is not { Length: > 0 and <= MaximumGroups } groups
            || groups.Any(group => group is null || group.Recipe is null || group.Quantity < 1 || !ValidName(group.Name))
            || groups.Select(group => group.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != groups.Length)
            return Result<GenerationCompositeResult>.Fail("invalid_generation_composite");
        if (groups.Sum(group => (long)group.Quantity) > MaximumCandidates)
            return Result<GenerationCompositeResult>.Fail("generation_composite_candidate_limit");
        var seed = new GenerationSeed(raw, GenerationSeed.CurrentAlgorithmVersion, GenerationQuickPreview.Version, "composite", "composite-v1");
        // Pedido malformado derruba tudo antes de gerar; receita que não fecha derruba só a própria parte.
        var plans = new List<(GenerationCompositeGroup Group, Part[] Parts)>();
        foreach (var group in groups)
        {
            var parts = Parts(seed, group);
            if (!parts.IsSuccess)
                return Result<GenerationCompositeResult>.Fail(parts.Error!);
            plans.Add((group, parts.Value!));
        }
        var results = plans.Select(plan =>
        {
            var parts = plan.Parts.Select(part =>
            {
                var recipe = part.Recipe;
                var built = GenerationQuickPreview.Build(state, actor, new(state.Revision, part.Seed, part.Count, recipe.Level, recipe.Potential, recipe.EnergyStock,
                    recipe.Variability, recipe.Specialization, recipe.Primary, recipe.Secondary, SkillPriorities: recipe.SkillPriorities,
                    MasteryPriorities: recipe.MasteryPriorities, Genetics: recipe.Genetics, OriginPreset: recipe.OriginPreset, Limits: recipe.Limits,
                    LevelChoices: recipe.LevelChoices));
                return new GenerationCompositePart(part.Level, part.Potential, part.Count, part.Seed, built.Value, built.Error);
            }).ToArray();
            return new GenerationCompositeGroupResult(plan.Group.Name, plan.Group.Quantity, parts.Sum(part => part.Preview?.Candidates.Length ?? 0), parts);
        }).ToArray();
        return Result<GenerationCompositeResult>.Success(new(state.Revision, raw.ToString(CultureInfo.InvariantCulture), GenerationQuickPreview.Version,
            GenerationSeed.CurrentAlgorithmVersion, results.Sum(group => group.Requested), results.Sum(group => group.Generated), results));
    }
}
