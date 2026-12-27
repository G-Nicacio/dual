using System.Security.Cryptography;
using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public sealed record ManualVoxRow(DefinitionPin Pin, string Name, int Grade, decimal LearningIntelligence,
    bool HasActionAdapter, bool HasReactionAdapter, string DefinitionFingerprint, InitialVoxPayment Payment);
public sealed record InitialVoxPayment(string Status, decimal? Cost, decimal? Limit, decimal? Balance, string? Diagnostic);
public sealed record ManualVoxPlan(VoxKnowledge Knowledge, int LearningSlots, ManualVoxRow[] Learned,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    AssistedVoxSummary? Assisted = null);
public sealed record AssistedVoxSummary(int MaximumNew, int Eligible, DefinitionPin[] IntelligenceExcluded,
    string Policy, int InitiallyPayable, int PaymentBlocked, int PaymentUnknown,
    // Só na escolha por função: o que cada Vox escolhido faz pela ficha, na ordem em que entrou.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] AssistedVoxFit[]? Fits = null);
public sealed record AssistedVoxFit(DefinitionPin Pin, VoxFunction[] Functions, bool Structured, decimal Value);
public sealed record VoxChoiceContext(SpecializationRole Role, IReadOnlyDictionary<string, decimal> SkillWeights);

// Explicit initial learning only. Never grants automatic-generation gates, mastery, or an activation.
public static class ManualCandidateVox
{
    // A lista de indicados pode ser o catálogo inteiro; quanto cada ficha aprende continua preso aos slots e ao máximo pedido.
    public const int MaximumPool = 256;
    public const string FitPolicy = "fit";
    public static bool ValidPolicy(string policy) => policy is "uniform" or "prefer-payable" or "only-payable" or FitPolicy;

    public static Result<ManualVoxPlan> Prepare(CampaignState state, SheetState sheet, DefinitionPin[] choices)
    {
        if (choices is not { Length: > 0 and <= 28 } || choices.Any(p => p is null || !AssetCatalogRules.Text(p.Id, 100)
            || !AssetCatalogRules.Text(p.Version, 100)) || choices.Select(p => p.Id).Distinct(StringComparer.Ordinal).Count() != choices.Length)
            return Fail("generation_vox_invalid_plan");
        if (sheet.VoxKnowledge is not null || RacialAccessRules.Inspect(sheet).Vox != RacialEligibility.Eligible)
            return Fail("generation_vox_access_unavailable");
        var slots = VoxRules.LearningSlots(sheet);
        if (!slots.IsSuccess)
            return Fail(slots.Error!);
        if (choices.Length > slots.Value)
            return Fail("vox_slots_full");
        var scopes = (state.Assets?.Scopes ?? []).Where(s => s.End is null).ToArray();
        if (scopes.Length > 1)
            return Fail("generation_vox_scope_ambiguous");
        var definitions = state.Assets?.Catalog?.Manifestations ?? [];
        var knowledge = new VoxKnowledge([]);
        var rows = new List<ManualVoxRow>();
        foreach (var pin in choices.OrderBy(p => p.Id, StringComparer.Ordinal))
        {
            var matching = definitions.Where(d => d.Id == pin.Id).ToArray();
            var current = scopes.Length == 0 ? matching.TakeLast(1).ToArray()
                : matching.Where(d => scopes[0].Pins.Contains(new DefinitionPin(d.Id, d.Version))).ToArray();
            if (current.Length != 1 || current[0].Version != pin.Version || !VoxLearningRules.Published(current[0])
                || matching.Count(d => d.Version == pin.Version) != 1)
                return Fail("vox_definition_unavailable");
            var definition = current[0];
            var learned = VoxRules.PrepareLearning(sheet, knowledge, definition);
            if (!learned.IsSuccess)
                return Fail(learned.Error!);
            knowledge = learned.Value!;
            var grade = definition.VoxGrade!.Value;
            var baseline = VoxRules.Baseline(grade).Value!;
            rows.Add(new(pin, definition.Name, grade, baseline.LearningIntelligence, VoxInstantRules.Supported(definition),
                VoxInstantRules.SupportedReaction(definition), Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(definition))),
                AssessPayment(state, sheet, knowledge, definition)));
        }
        return Result<ManualVoxPlan>.Success(new(knowledge, slots.Value, rows.ToArray()));
    }

    // The GM nominates a bounded pool and explicitly confirms the resulting learning plans.
    // Unknown/stale definitions are errors, not silently excluded alternatives.
    // D09-108: o conhecimento inicial inteiro sai, ou não, uma vez por candidato.
    public const string InvalidPercent = "generation_vox_percent_invalid";
    public static bool Occurs(decimal percent, GenerationSeed seed, ulong slot) => RareEvent.Occurs(percent, seed, "starter", slot, "occasional-vox-v1/occurs");
    public static bool ValidPercent(decimal percent) => RareEvent.ValidPercent(percent);

    public static Result<ManualVoxPlan> PrepareAssisted(CampaignState state, SheetState sheet, DefinitionPin[] choices,
        int maximumNew, GenerationSeed seed, ulong slot, string policy = "uniform", VoxChoiceContext? context = null)
    {
        if (!ValidPolicy(policy) || policy == FitPolicy && context is null
            || choices is not { Length: > 0 and <= MaximumPool } || maximumNew is < 1 or > 28
            || choices.Any(p => p is null || !AssetCatalogRules.Text(p.Id, 100) || !AssetCatalogRules.Text(p.Version, 100))
            || choices.Select(p => p.Id).Distinct(StringComparer.Ordinal).Count() != choices.Length)
            return Fail("generation_vox_invalid_plan");
        if (sheet.VoxKnowledge is not null || RacialAccessRules.Inspect(sheet).Vox != RacialEligibility.Eligible)
            return Fail("generation_vox_access_unavailable");
        var slots = VoxRules.LearningSlots(sheet);
        if (!slots.IsSuccess)
            return Fail(slots.Error!);
        var eligible = new List<ManualVoxRow>();
        var excluded = new List<DefinitionPin>();
        foreach (var pin in choices.OrderBy(p => p.Id, StringComparer.Ordinal))
        {
            var individual = Prepare(state, sheet, [pin]);
            if (individual.IsSuccess)
                eligible.Add(individual.Value!.Learned.Single());
            else if (individual.Error == "vox_learning_intelligence_insufficient")
                excluded.Add(pin);
            else
                return Fail(individual.Error!);
        }
        var payable = eligible.Count(row => row.Payment.Status == "payable");
        var blocked = eligible.Count(row => row.Payment.Status == "blocked");
        var summary = new AssistedVoxSummary(maximumNew, eligible.Count, excluded.ToArray(), policy, payable, blocked,
            eligible.Count - payable - blocked);
        if (policy == "only-payable")
            eligible.RemoveAll(row => row.Payment.Status != "payable");
        if (policy == FitPolicy)
            return Fitting(state, sheet, eligible, Math.Min(maximumNew, slots.Value), slots.Value, summary, context!);
        var selected = new List<DefinitionPin>();
        var count = Math.Min(Math.Min(maximumNew, slots.Value), eligible.Count);
        var random = seed.CreateStream("starter", slot, "assisted-vox-v1");
        for (var i = 0; i < count; i++)
        {
            var pool = policy == "prefer-payable" && eligible.Any(row => row.Payment.Status == "payable")
                ? eligible.Where(row => row.Payment.Status == "payable").ToArray() : eligible.ToArray();
            var distribution = new CategoricalDistribution(pool.Select(row => new WeightedCategory(row.Pin.Id, 1)));
            var id = distribution.Sample(random);
            var row = eligible.Single(item => item.Pin.Id == id);
            selected.Add(row.Pin);
            eligible.Remove(row);
        }
        if (selected.Count == 0)
            return Result<ManualVoxPlan>.Success(new(new([]), slots.Value, [], summary));
        var plan = Prepare(state, sheet, selected.ToArray());
        return plan.IsSuccess ? Result<ManualVoxPlan>.Success(plan.Value! with { Assisted = summary }) : plan;
    }

    // Escolha pela função: sem sorteio, porque a ficha já saiu diferente. Vox que ela não paga hoje perde valor; o que o motor não sabe
    // cobrar sozinho não perde nada, porque o mestre o conduz.
    private static Result<ManualVoxPlan> Fitting(CampaignState state, SheetState sheet, List<ManualVoxRow> eligible, int count, int slots, AssistedVoxSummary summary, VoxChoiceContext context)
    {
        var options = eligible.Select(row =>
        {
            var reading = VoxFunctionRules.Read(state.Assets!.Catalog!.Manifestations!.Single(item => item.Id == row.Pin.Id && item.Version == row.Pin.Version));
            return (row.Pin, Reading: reading, Value: VoxFunctionRules.Value(reading, row.Grade, context.Role, context.SkillWeights) * (row.Payment.Status == "blocked" ? .25m : 1));
        }).ToList();
        var fits = new List<AssistedVoxFit>();
        while (fits.Count < count && options.Count > 0)
        {
            var best = options.Select(option => (Option: option, Value: option.Value * VoxFunctionRules.Repeated(fits.Count(fit => fit.Functions.SequenceEqual(option.Reading.Functions)
                || fit.Functions[0] == option.Reading.Functions[0]))))
                .OrderByDescending(item => item.Value).ThenBy(item => item.Option.Pin.Id, StringComparer.Ordinal).First();
            fits.Add(new(best.Option.Pin, best.Option.Reading.Functions, best.Option.Reading.Structured, decimal.Round(best.Value, 2)));
            options.Remove(best.Option);
        }
        summary = summary with { Fits = [.. fits] };
        if (fits.Count == 0)
            return Result<ManualVoxPlan>.Success(new(new([]), slots, [], summary));
        var plan = Prepare(state, sheet, [.. fits.Select(fit => fit.Pin)]);
        return plan.IsSuccess ? Result<ManualVoxPlan>.Success(plan.Value! with { Assisted = summary }) : plan;
    }

    // Isolated initial payment only, not a cast, target validation or a promise of simultaneous use.
    // Discard the proposed state, including overloads, action flags and debits.
    private static InitialVoxPayment AssessPayment(CampaignState state, SheetState sheet, VoxKnowledge knowledge, ManifestationDefinition definition)
    {
        var balance = sheet.CurrentEnergy;
        var derived = EnergyRules.Derive(state, sheet);
        decimal? limit = derived.IsSuccess ? derived.Value!.Limit : null;
        if (!VoxInstantRules.Supported(definition) && !VoxInstantRules.SupportedReaction(definition))
            return new("unknown", null, limit, balance, "vox_cast_requires_adapter");
        var cast = VoxRules.PrepareCast(sheet, knowledge, definition, false);
        if (!cast.IsSuccess)
            return new("unknown", null, limit, balance, cast.Error);
        var policy = VoxInstantRules.ResolvePaymentPolicy(sheet, definition);
        if (!policy.IsSuccess)
            return new("unknown", null, limit, balance, policy.Error);
        var cost = EnergyRules.KnownCost(state, sheet, policy.Value!);
        if (limit is null || balance is null || cost is null || sheet.Resources?.Health is null)
            return new("unknown", cost, limit, balance, "candidate_capability_cost_unknown");
        var payment = EnergyRules.Pay(state, sheet, [policy.Value!], true, 0);
        if (payment.IsSuccess)
            return new("payable", cost, limit, balance, null);
        return new(payment.Error is "insufficient_energy" or "energy_limit_exceeded" or "health_state_blocks_use" ? "blocked" : "unknown",
            cost, limit, balance, payment.Error);
    }

    private static Result<ManualVoxPlan> Fail(string error) => Result<ManualVoxPlan>.Fail(error);
}
