using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public sealed record InitialResourceDeficit(decimal Amount, string Source);
// Quanto resta do máximo, em porcentagem (D09-116). O máximo e a reserva são sempre os derivados; nenhum deles é reduzido.
// Zero é um pedido válido para Energy, então precisa vir escrito: porcentagem omitida é recusada na leitura.
public sealed record InitialResourceShare([property: JsonRequired] decimal Percent, [property: JsonRequired] string Source);
public sealed record VerifiedInitialInjury(InjuryRecord Injury, string Source);
public sealed record WeightedInitialInjury(string? InjuryId, double Weight);
public sealed record CandidateResourceRecipe(InitialResourceDeficit? HpDeficit = null, InitialResourceDeficit? EnergyDeficit = null,
    IReadOnlyList<WeightedInitialInjury>? InjuryDraw = null, InitialResourceShare? HpShare = null, InitialResourceShare? EnergyShare = null);

public sealed record VerifiedInitialResources(string CandidateId, string Source, int? ControlCategory = null,
    IReadOnlyList<ConditionInstance>? Conditions = null, IReadOnlyList<VerifiedInitialInjury>? Injuries = null,
    IReadOnlyList<VerifiedInitialInjury>? InjuryPool = null, IReadOnlyList<RestUseCounter>? Counters = null,
    IReadOnlyList<PassiveAllocation>? PassivePreference = null);

public sealed record CandidateResourcePreview(decimal HpMaximum, decimal CurrentHp, EnergyDerived? Energy,
    decimal? CurrentEnergy, int? ControlCategory, decimal? Control, string ControlSource, ResourceState InitialState,
    bool PermanentAssimilation, string HpSource, string EnergySource, IReadOnlyList<ConditionInstance> Conditions,
    IReadOnlyList<VerifiedInitialInjury> Injuries, IReadOnlyList<PassiveAllocation> PassivePreference)
{
    internal CandidateFoundation? Source { get; init; }
    internal string? EnergyAuthority { get; init; }
}

public sealed record ExistingResourceObservation(decimal? CurrentHp, decimal? EnergyStock, decimal? CurrentEnergy,
    IReadOnlyList<RestUseCounter>? Counters, LifeState? Life);

public static class CandidateResourceInitialization
{
    // A CandidateSkills snapshot can only be produced by the generation path. The canonical resource
    // command still owns configuration and event history for existing sheets.
    public static Result<CandidateResourcePreview> Initialize(CandidateSkills build, CandidateResourceRecipe recipe,
        GenerationSeed seed, string recipeId, ulong slot, VerifiedInitialResources? evidence = null)
    {
        ArgumentNullException.ThrowIfNull(build);
        return InitializeCore(build.Attributes.CandidateId, build.Attributes.Identity, build.Project(), recipe, seed, recipeId, slot, evidence);
    }

    public static Result<CandidateResourcePreview> Initialize(CandidateFoundation foundation, CandidateResourceRecipe recipe,
        GenerationSeed seed, string recipeId, ulong slot, VerifiedInitialResources? evidence, CampaignState? campaign = null)
    {
        if (!CandidateEnergyAuthority.Matches(foundation, campaign))
            return Fail("candidate_energy_authority_changed");
        var initialized = InitializeCore(foundation.CandidateId, foundation.Attributes.Identity, foundation.Project(),
            recipe, seed, recipeId, slot, evidence, foundation.Talents.ProspectiveEnergy ? campaign : null);
        return initialized.IsSuccess ? Result<CandidateResourcePreview>.Success(initialized.Value! with
        {
            Source = foundation,
            EnergyAuthority = foundation.Talents.EnergyAuthority
        }) : initialized;
    }

    private static Result<CandidateResourcePreview> InitializeCore(string candidateId, ResolvedCandidateIdentity identity,
        SheetState projection, CandidateResourceRecipe recipe, GenerationSeed seed, string recipeId, ulong slot,
        VerifiedInitialResources? evidence, CampaignState? campaign = null)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(seed);
        if (!ValidDeficit(recipe.HpDeficit) || !ValidDeficit(recipe.EnergyDeficit)
            || !ValidShare(recipe.HpShare, recipe.HpDeficit) || !ValidShare(recipe.EnergyShare, recipe.EnergyDeficit))
            return Fail("invalid_initial_resource_deficit");
        if (evidence is not null && (evidence.CandidateId != candidateId
            || string.IsNullOrWhiteSpace(evidence.Source) || evidence.ControlCategory is < 0 or > 4))
            return Fail("invalid_initial_resource_evidence");

        try
        {
            var conditions = (evidence?.Conditions ?? []).OrderBy(condition => condition?.Id, StringComparer.Ordinal).ToArray();
            if (conditions.Any(condition => condition is null || !CombatValidation.Condition(condition))
                || conditions.Select(condition => condition.Id).Distinct(StringComparer.Ordinal).Count() != conditions.Length)
                return Fail("invalid_initial_conditions");

            var counters = evidence?.Counters?.OrderBy(counter => counter?.Id, StringComparer.Ordinal).ToArray();
            if (!ValidCounters(counters))
                return Fail("invalid_initial_counters");
            var passive = (evidence?.PassivePreference ?? []).OrderBy(entry => entry?.Attribute).ToArray();
            if (passive.Any(entry => entry is null || entry.Attribute is < AttributeKind.Strength or > AttributeKind.Precision
                || entry.Amount < 0) || passive.Select(entry => entry.Attribute).Distinct().Count() != passive.Length)
                return Fail("invalid_initial_passive_preference");

            var injuries = InitialInjuries(recipe, evidence, seed, recipeId, slot);
            var sheet = projection with
            {
                Resources = new(ControlLevel: evidence?.ControlCategory, Counters: counters, Passive: [])
            };
            var maximum = SheetRules.HpMaximum(sheet);
            var hp = Remaining(maximum, recipe.HpDeficit, recipe.HpShare);
            if (hp < 0)
                return Fail("initial_hp_deficit_exceeds_maximum");

            EnergyDerived? energy = null;
            decimal? current = null;
            if (sheet.Secrets.EnergyStock.HasValue)
            {
                var derived = EnergyRules.Derive(campaign, sheet);
                if (!derived.IsSuccess)
                    return Fail(derived.Error!);
                energy = derived.Value!;
                current = Remaining(energy.Reserve, recipe.EnergyDeficit, recipe.EnergyShare);
                if (current < 0)
                    return Fail("initial_energy_deficit_exceeds_reserve");
                if (passive.Sum(entry => entry.Amount) > energy.PassivePool)
                    return Fail("initial_passive_preference_exceeds_pool");
            }
            else if (recipe.EnergyDeficit is not null || recipe.EnergyShare is not null || passive.Length > 0)
            {
                return Fail("initial_energy_stock_required");
            }

            sheet = sheet with { CurrentHp = hp, CurrentEnergy = current };
            sheet = sheet with
            {
                Resources = sheet.Resources! with
                {
                    Health = HealthRules.Initialize(sheet) with { Injuries = injuries.Select(entry => entry.Injury).ToArray() }
                }
            };
            var validation = energy is null ? HealthRules.Validate(sheet) : EnergyRules.Validate(sheet);
            if (!validation.IsSuccess)
                return Fail(validation.Error!);

            var category = EnergyRules.ControlLevel(sheet);
            decimal? control = category > 0 ? EnergyRules.ControlMultiplier(category) : null;
            var controlSource = evidence?.ControlCategory is not null ? evidence.Source
                : sheet.Secrets.Access?.FirstEcho == true ? "motor/first-echo" : "motor/conventional-control";
            return Result<CandidateResourcePreview>.Success(new(maximum, hp, energy, current, category, control,
                controlSource, sheet.Resources!, identity.PermanentAssimilation,
                recipe.HpDeficit?.Source ?? recipe.HpShare?.Source ?? "motor/full-hp", recipe.EnergyDeficit?.Source ?? recipe.EnergyShare?.Source
                    ?? (energy is null ? "unknown" : "motor/full-accessible-energy"),
                Array.AsReadOnly(conditions), Array.AsReadOnly(injuries), Array.AsReadOnly(passive)));
        }
        catch (OverflowException)
        {
            return Fail("numeric_overflow");
        }
        catch (ArgumentException error)
        {
            return Fail(error.Message);
        }
        catch (InvalidOperationException error)
        {
            return Fail(error.Message);
        }
    }

    public static ExistingResourceObservation ObserveExisting(SheetState sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        var counters = sheet.Resources?.Counters is { } recorded ? Array.AsReadOnly(recorded.ToArray()) : null;
        return new(sheet.CurrentHp, sheet.Secrets.EnergyStock, sheet.CurrentEnergy, counters, sheet.Resources?.Health?.Life);
    }

    private static VerifiedInitialInjury[] InitialInjuries(CandidateResourceRecipe recipe, VerifiedInitialResources? evidence,
        GenerationSeed seed, string recipeId, ulong slot)
    {
        var injuries = (evidence?.Injuries ?? []).ToArray();
        if (!ValidInjuries(injuries))
            throw new ArgumentException("invalid_initial_injuries");
        if (recipe.InjuryDraw is not { } draw)
            return injuries.OrderBy(entry => entry.Injury.Id, StringComparer.Ordinal).ToArray();
        if (evidence?.InjuryPool is not { Count: > 0 } pool || !ValidInjuries(pool))
            throw new ArgumentException("initial_injury_draw_unverified");

        var approved = pool.ToDictionary(entry => entry.Injury.Id, StringComparer.Ordinal);
        if (draw.Any(entry => entry.InjuryId is { } id && (!approved.ContainsKey(id) || injuries.Any(i => i.Injury.Id == id))))
            throw new ArgumentException("invalid_initial_injury_choice");

        var distribution = new CategoricalDistribution(draw.Select(entry =>
            new WeightedCategory(entry.InjuryId is { } id ? $"injury/{id}" : "none", entry.Weight)));
        var sampled = distribution.Sample(seed.CreateStream(recipeId, slot, "initial-injury"));
        if (sampled != "none")
            injuries = [.. injuries, approved[sampled["injury/".Length..]]];
        return injuries.OrderBy(entry => entry.Injury.Id, StringComparer.Ordinal).ToArray();
    }

    private static bool ValidDeficit(InitialResourceDeficit? deficit) =>
        deficit is null || deficit.Amount >= 0 && !string.IsNullOrWhiteSpace(deficit.Source);

    private static bool ValidShare(InitialResourceShare? share, InitialResourceDeficit? deficit) =>
        share is null || deficit is null && share.Percent is >= 0 and <= 100 && !string.IsNullOrWhiteSpace(share.Source);

    // Arredondamento do motor, do meio para cima. A reserva pode ter fração: 100% é o máximo exato, e arredondar nunca passa dele.
    private static decimal Remaining(decimal maximum, InitialResourceDeficit? deficit, InitialResourceShare? share) =>
        share is null ? maximum - (deficit?.Amount ?? 0)
            : share.Percent == 100 ? maximum : Math.Min(maximum, Numbers.RoundAway(maximum * share.Percent / 100));

    private static bool ValidInjuries(IReadOnlyList<VerifiedInitialInjury> injuries) =>
        injuries.All(entry => entry?.Injury is { } injury && !string.IsNullOrWhiteSpace(entry.Source)
            && !string.IsNullOrWhiteSpace(injury.Id) && !string.IsNullOrWhiteSpace(injury.Region)
            && !string.IsNullOrWhiteSpace(injury.Condition)
            && (injury.Regeneration is not { } regen || Enum.IsDefined(regen.Kind) && Enum.IsDefined(regen.Origin) && !regen.Reconstructed))
        && injuries.Select(entry => entry.Injury.Id).Distinct(StringComparer.Ordinal).Count() == injuries.Count;

    private static bool ValidCounters(RestUseCounter[]? counters) => counters is null
        || counters.All(counter => counter is not null && !string.IsNullOrWhiteSpace(counter.Id)
            && counter.Value >= 0 && counter.Maximum >= counter.Value && Enum.IsDefined(counter.Recharge) && Enum.IsDefined(counter.Reset))
        && counters.Select(counter => counter.Id).Distinct(StringComparer.Ordinal).Count() == counters.Length;

    private static Result<CandidateResourcePreview> Fail(string error) => Result<CandidateResourcePreview>.Fail(error);
}
