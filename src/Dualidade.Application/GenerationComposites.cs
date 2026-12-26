using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

// Contagem exata, não peso: o lote sai com estes números ou não sai.
public sealed record GenerationCompositeLevelCount(int Level, int Count);
public sealed record GenerationCompositePotentialCount(decimal Potential, int Count);
// "human" ou o nome de um preset de origem. Count é contagem exata; Weight é peso digitado pelo mestre e só influencia o sorteio. Peso zero é exclusão explícita, então precisa vir escrito: omitido não vira zero.
public sealed record GenerationCompositeOriginCount(string Origin, int Count);
public sealed record GenerationCompositeOriginWeight([property: JsonRequired] string Origin, [property: JsonRequired] int Weight);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record GenerationCompositeGroup(string Name, int Quantity, GenerationTemplateRecipe Recipe,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationCompositeLevelCount[]? Levels = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationCompositePotentialCount[]? Potentials = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationCompositeOriginCount[]? Origins = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationCompositeOriginWeight[]? OriginWeights = null);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record GenerationCompositeRequest(long ExpectedRevision, string Seed, GenerationCompositeGroup[] Groups);

// Cada parte é um lote comum, com a própria seed: rascunho, replay e confirmação são os que já existem.
// Preview e Error nunca vêm juntos, e uma parte que falhou não é completada por outra.
public sealed record GenerationCompositePart(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Level,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Potential,
    int Requested, string Seed,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickResult? Preview,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Error,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Origin = null);
// Requested é a chance pelos pesos digitados. Effective é a que valeu entre as origens possíveis no nível da receita; ausente quando nada foi sorteado.
public sealed record GenerationCompositeOriginOdds(string Origin, int Weight, double Requested,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? Effective, int Drawn);
public sealed record GenerationCompositeGroupResult(string Name, int Requested, int Generated, GenerationCompositePart[] Parts,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationCompositeOriginOdds[]? OriginOdds = null);
public sealed record GenerationCompositeResult(long CampaignRevision, string Seed, string RecipeVersion, int AlgorithmVersion,
    int Requested, int Generated, GenerationCompositeGroupResult[] Groups);

// Lote composto (D09-009, D09-010, D09-011, D09-144, D09-146). Só leitura: não grava, não reserva e não confirma nada.
public static class GenerationComposites
{
    // Limites operacionais da tela, não regras de RPG. O total é o mesmo teto de uma prévia comum.
    public const int MaximumGroups = 8;
    public const int MaximumCandidates = 20;
    public const int MaximumNameLength = 60;

    public const string Human = "human";
    public const string OriginLevel = "generation_composite_origin_level";
    public const string OriginWeightless = "generation_composite_origin_weightless";

    private sealed record Part(int? Level, decimal? Potential, int Count, string Seed, GenerationTemplateRecipe Recipe, string? Origin = null, string? Error = null);
    private sealed record Plan(Part[] Parts, GenerationCompositeOriginOdds[]? Odds = null);

    private static bool ValidName(string? name) =>
        name is { Length: > 0 and <= MaximumNameLength } && name == name.Trim() && !name.Any(char.IsControl)
        // Texto com escrita ambígua daria duas seeds para o mesmo nome na tela. A conferência de runas vem antes porque IsNormalized lança em Unicode quebrado.
        && !name.EnumerateRunes().Contains(Rune.ReplacementChar) && name.IsNormalized(NormalizationForm.FormC);

    private static string Text(decimal value) => value.ToString("G29", CultureInfo.InvariantCulture);

    // O endereço da seed é o nome do grupo e o valor da cota. Ordem, acréscimo, remoção ou falha de outro grupo não entram na conta.
    private static string Derive(GenerationSeed seed, string group, string part) =>
        seed.DeriveSubSeed(group, 0, $"composite-part-v1:{part}").ToString(CultureInfo.InvariantCulture);

    private static Result<Plan> Parts(GenerationSeed seed, GenerationCompositeGroup group)
    {
        var recipe = group.Recipe;
        var axes = new object?[] { group.Levels, group.Potentials, group.Origins, group.OriginWeights }.Count(axis => axis is not null);
        if (axes == 0)
            return Result<Plan>.Success(new([new(null, null, group.Quantity, Derive(seed, group.Name, "all"), recipe)]));
        // Combinar duas exigiria escolher sozinho qual valor de uma fica com qual da outra. Quem decide isso é o mestre, com um grupo por combinação.
        if (axes > 1)
            return Result<Plan>.Fail("generation_composite_quota_axes");
        if (group.OriginWeights is { } weights)
            return Draw(seed, group, weights);
        if (group.Origins?.Any(item => !ValidOrigin(item?.Origin)) == true)
            return Result<Plan>.Fail("invalid_generation_composite_origin");
        var counts = group.Origins?.Select(item => item.Count).ToArray() ?? group.Levels?.Select(item => item?.Count ?? 0).ToArray() ?? group.Potentials!.Select(item => item?.Count ?? 0).ToArray();
        if (counts.Length == 0 || counts.Any(count => count < 1)
            || group.Levels?.DistinctBy(item => item.Level).Count() is { } levels && levels != counts.Length
            || group.Origins?.DistinctBy(item => item.Origin).Count() is { } origins && origins != counts.Length
            || group.Potentials?.DistinctBy(item => item.Potential).Count() is { } potentials && potentials != counts.Length)
            return Result<Plan>.Fail("invalid_generation_composite_quota");
        if (counts.Sum(count => (long)count) != group.Quantity)
            return Result<Plan>.Fail("generation_composite_quota_mismatch");
        if (group.Origins is { } byOrigin)
            return Result<Plan>.Success(new(byOrigin.OrderBy(item => item.Origin, StringComparer.Ordinal).Select(item => OriginPart(seed, group, item.Origin, item.Count)).ToArray()));
        return Result<Plan>.Success(new(group.Levels is { } byLevel
            ? byLevel.OrderBy(item => item.Level).Select(item => new Part(item.Level, null, item.Count, Derive(seed, group.Name, FormattableString.Invariant($"level:{item.Level}")),
                recipe with { Level = item.Level, LevelChoices = null })).ToArray()
            : group.Potentials!.OrderBy(item => item.Potential).Select(item => new Part(null, item.Potential, item.Count, Derive(seed, group.Name, $"potential:{Text(item.Potential)}"),
                recipe with { Potential = item.Potential, Genetics = recipe.Genetics?.StockRange is { } stock ? new(StockRange: stock) : null })).ToArray()));
    }

    // Profano, Avatar, Imortal e primeiro Eco são escolha individual do mestre (D09-017): nenhum entra aqui.
    private static bool ValidOrigin(string? origin) => origin == Human
        || origin is not null && QuickOriginRules.Resolve(origin) is { Origin: not RacialOrigin.Profane };

    // A mesma conta da prévia comum. Humano e híbrido a partir do N5 precisam de uma Relíquia escolhida, que o lote composto não oferece.
    private static bool FixedLevelFits(GenerationTemplateRecipe recipe, string origin) => GenerationQuickPreview.ValidLevel(
        new(0, "0", 1, recipe.Level, recipe.Potential, recipe.EnergyStock, recipe.Variability), QuickOriginRules.Resolve(Preset(origin))!);

    // Com nível sorteado, o nível fixo da receita não é usado por candidato nenhum e não pode tornar uma origem impossível.
    // Um nível do sorteio que alguma origem com peso não alcança é recusado antes de qualquer sorteio: condicionar só a origem mudaria a chance do nível.
    private static bool Fits(GenerationTemplateRecipe recipe, string origin) => recipe.LevelChoices is not null || FixedLevelFits(recipe, origin);

    private static bool DrawnLevelsFit(GenerationQuickLevelChoice[] levels, GenerationCompositeOriginWeight[] weights) => GenerationQuickPreview.ValidLevels(levels,
        weights.Where(item => item.Weight > 0).Min(item => GenerationQuickPreview.DrawnLevelCap(QuickOriginRules.Resolve(Preset(item.Origin))!)));

    private static string? Preset(string origin) => origin == Human ? null : origin;

    private static Part OriginPart(GenerationSeed seed, GenerationCompositeGroup group, string origin, int count)
    {
        var recipe = group.Recipe with { OriginPreset = Preset(origin) };
        // Nível fixo sem uso e acima do teto desta origem: a prévia comum o recusaria, então vai o menor nível do próprio sorteio.
        if (recipe.LevelChoices is { Length: > 0 } levels && levels.All(item => item is not null) && !FixedLevelFits(group.Recipe, origin))
            recipe = recipe with { Level = levels.Min(item => item.Level) };
        return new(null, null, count, Derive(seed, group.Name, $"origin:{origin}"), recipe, origin, Fits(group.Recipe, origin) ? null : OriginLevel);
    }

    // D09-009 e D09-144: origem impossível sai antes do sorteio e as outras dividem a chance. A tela mostra a chance pedida e a que valeu.
    private static Result<Plan> Draw(GenerationSeed seed, GenerationCompositeGroup group, GenerationCompositeOriginWeight[] weights)
    {
        if (weights.Length == 0 || weights.Any(item => !ValidOrigin(item?.Origin) || item!.Weight is < 0 or > 1_000_000) || weights.All(item => item.Weight == 0)
            || weights.DistinctBy(item => item.Origin).Count() != weights.Length)
            return Result<Plan>.Fail("invalid_generation_composite_origin");
        var domain = FiniteConditioning.Build([new("origin", weights.Select(item => new WeightedCategory(item.Origin, item.Weight)).ToArray())],
            [new(OriginLevel, choices => Fits(group.Recipe, choices["origin"]))]);
        // Nível sorteado que a prévia recusaria não pode condicionar origem nenhuma: sem sorteio, sem chance que valeu, só o motivo.
        var reason = group.Recipe.LevelChoices is { } levels && !DrawnLevelsFit(levels, weights) ? "invalid_generation_quick_levels"
            : domain.Status == FiniteSearchStatus.ValidDomain ? null
            : weights.Any(item => Fits(group.Recipe, item.Origin)) ? OriginWeightless : OriginLevel;
        // Cada candidato tem a própria sequência: pedir mais candidatos não muda a origem dos que já existiam.
        string[] drawn;
        try
        {
            drawn = reason is null ? Enumerable.Range(0, group.Quantity)
                .Select(slot => domain.Sample(seed.CreateStream(group.Name, (ulong)slot, "composite-origin-v1")).Choices["origin"]).ToArray() : [];
        }
        catch (InvalidOperationException) { return Result<Plan>.Fail("generation_genetics_sampling_limit"); }
        var odds = domain.Marginals.Select(row => new GenerationCompositeOriginOdds(row.ChoiceId, weights.Single(item => item.Origin == row.ChoiceId).Weight,
            Ratio(row.Requested), reason is null ? Ratio(row.Effective!) : null, drawn.Count(origin => origin == row.ChoiceId))).ToArray();
        return Result<Plan>.Success(new(reason is null ? odds.Where(row => row.Drawn > 0).Select(row => OriginPart(seed, group, row.Origin, row.Drawn)).ToArray()
            : [new(null, null, group.Quantity, Derive(seed, group.Name, "origin"), group.Recipe, null, reason)], odds));
    }

    private static double Ratio(ExactProbability value) => (double)value.Numerator / (double)value.Denominator;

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
        var plans = new List<(GenerationCompositeGroup Group, Plan Plan)>();
        foreach (var group in groups)
        {
            var parts = Parts(seed, group);
            if (!parts.IsSuccess)
                return Result<GenerationCompositeResult>.Fail(parts.Error!);
            plans.Add((group, parts.Value!));
        }
        var results = plans.Select(plan =>
        {
            var parts = plan.Plan.Parts.Select(part =>
            {
                if (part.Error is not null)
                    return new GenerationCompositePart(part.Level, part.Potential, part.Count, part.Seed, null, part.Error, part.Origin);
                var recipe = part.Recipe;
                var built = GenerationQuickPreview.Build(state, actor, new(state.Revision, part.Seed, part.Count, recipe.Level, recipe.Potential, recipe.EnergyStock,
                    recipe.Variability, recipe.Specialization, recipe.Primary, recipe.Secondary, SkillPriorities: recipe.SkillPriorities,
                    MasteryPriorities: recipe.MasteryPriorities, Genetics: recipe.Genetics, OriginPreset: recipe.OriginPreset, Limits: recipe.Limits,
                    LevelChoices: recipe.LevelChoices, VariabilityOverrides: recipe.VariabilityOverrides, ExtremeChance: recipe.ExtremeChance, Optimization: recipe.Optimization));
                return new GenerationCompositePart(part.Level, part.Potential, part.Count, part.Seed, built.Value, built.Error, part.Origin);
            }).ToArray();
            return new GenerationCompositeGroupResult(plan.Group.Name, plan.Group.Quantity, parts.Sum(part => part.Preview?.Candidates.Length ?? 0), parts, plan.Plan.Odds);
        }).ToArray();
        return Result<GenerationCompositeResult>.Success(new(state.Revision, raw.ToString(CultureInfo.InvariantCulture), GenerationQuickPreview.Version,
            GenerationSeed.CurrentAlgorithmVersion, results.Sum(group => group.Requested), results.Sum(group => group.Generated), results));
    }
}
