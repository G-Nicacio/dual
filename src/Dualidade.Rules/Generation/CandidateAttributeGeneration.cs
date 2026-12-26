using System.Collections.ObjectModel;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public sealed record PotentialChoice(string Id, decimal Value, double Weight);
public sealed record EnergyStockRange(NumericDistribution Distribution, decimal Minimum, decimal Maximum);
public sealed record PotentialStockDependency(decimal MinimumPotential, EnergyStockRange Stock);
public sealed record AttributePreference(decimal Weight = 1, decimal? Minimum = null, decimal? Maximum = null,
    decimal? Fixed = null, bool Locked = false);
public sealed record VerifiedNaturalAttribute(decimal Value, int BudgetCost, string Source);
public sealed record VerifiedNaturalAttributes(string CandidateId, IReadOnlyDictionary<AttributeKind, VerifiedNaturalAttribute> Grants);

public sealed record CandidateGeneticsRecipe(decimal? FixedPotential = null,
    IReadOnlyList<PotentialChoice>? PotentialChoices = null, decimal? FixedEnergyStock = null,
    EnergyStockRange? EnergyStock = null, IReadOnlyList<PotentialStockDependency>? Dependencies = null,
    IReadOnlyDictionary<AttributeKind, AttributePreference>? Attributes = null, decimal Variability = 0,
    bool RigidAttributeProfile = false, decimal? FallbackEnergyStock = null, EnergyStockRange? FallbackEnergyDistribution = null);

public sealed record GeneratedTrait(decimal? Value, string Source);
public sealed record GeneratedAttribute(AttributeAllocation Allocation, AttributeDerived Derived, string NaturalSource,
    string InvestmentSource);

public sealed class CandidateAttributes
{
    internal CandidateAttributes(string candidateId, ResolvedCandidateIdentity identity, GeneratedTrait potential, GeneratedTrait energyStock,
        int budget, GeneratedAttribute[] attributes, IReadOnlyDictionary<AttributeKind, AttributePreference> resolvedPreferences,
        decimal effectivePotential)
    {
        CandidateId = candidateId;
        Identity = identity;
        Potential = potential;
        EnergyStock = energyStock;
        Budget = budget;
        EffectivePotential = effectivePotential;
        ResolvedPreferences = resolvedPreferences;
        Attributes = Array.AsReadOnly(attributes);
    }

    internal string CandidateId { get; }
    public ResolvedCandidateIdentity Identity { get; }
    public GeneratedTrait Potential { get; }
    public GeneratedTrait EnergyStock { get; }
    public int Budget { get; }
    public decimal EffectivePotential { get; }
    internal IReadOnlyDictionary<AttributeKind, AttributePreference> ResolvedPreferences { get; }
    public IReadOnlyList<GeneratedAttribute> Attributes { get; }

    internal SheetState Project(SkillAllocation[] skills) => SheetRules.Create() with
    {
        Level = Identity.Level,
        Attributes = Attributes.Select(entry => entry.Allocation).ToArray(),
        Skills = skills,
        Secrets = new(Potential: Potential.Value!.Value, EnergyStock: EnergyStock.Value,
            Access: new(FirstEcho: Identity.Exceptions.HasFlag(CandidateIdentityException.FirstEcho))),
        HistoricalClass = Identity.Class,
        RacialIdentity = Identity.RealIdentity,
        AcceptanceCapacities = Identity.AcceptanceCapacities?.ToArray()
    };
}

public static class CandidateAttributeGeneration
{
    public static IReadOnlyDictionary<AttributeKind, AttributePreference> Specialization(
        IReadOnlyList<AttributeKind> primary, IReadOnlyList<AttributeKind> secondary, int intensity)
    {
        ArgumentNullException.ThrowIfNull(primary);
        ArgumentNullException.ThrowIfNull(secondary);
        if (primary.Count != 2 || secondary.Count != 2 || primary.Concat(secondary).Distinct().Count() != 4
            || primary.Concat(secondary).Any(kind => !Enum.IsDefined(kind)))
            throw new ArgumentException("Specialization requires two primary and two distinct secondary attributes.");

        var (first, second, third) = intensity switch
        {
            0 => (1, 1, 1),
            25 => (45, 32, 23),
            50 => (55, 29, 16),
            75 => (65, 25, 10),
            100 => (80, 15, 5),
            _ => throw new ArgumentOutOfRangeException(nameof(intensity))
        };
        return new ReadOnlyDictionary<AttributeKind, AttributePreference>(Enum.GetValues<AttributeKind>().ToDictionary(
            kind => kind, kind => new AttributePreference(primary.Contains(kind) ? first : secondary.Contains(kind) ? second : third)));
    }

    public static Result<CandidateAttributes> Build(CandidateIdentityRequest request, CandidateGeneticsRecipe recipe,
        GenerationSeed seed, string recipeId, ulong slot, IdentitySelection selection = IdentitySelection.Ordinary,
        VerifiedCandidateIdentity? identityEvidence = null, VerifiedNaturalAttributes? naturalEvidence = null)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(seed);
        var identity = CandidateIdentityRules.Resolve(request, selection, identityEvidence);
        if (!identity.IsSuccess)
            return Fail(identity.Error!);
        if (naturalEvidence is not null && (selection != IdentitySelection.AuthorAssigned
            || naturalEvidence.CandidateId != request.CandidateId || naturalEvidence.Grants is null))
            return Fail("candidate_natural_grant_unverified");

        try
        {
            if (recipe.Variability is < 0 or > 1)
                return Fail("invalid_attribute_variability");
            var potential = Potential(recipe, seed, recipeId, slot);
            var budget = SheetRules.Budget(identity.Value!.Level, potential.Value!.Value).Attributes;
            var stock = Stock(recipe, potential.Value.Value, seed, recipeId, slot);
            return Allocate(request.CandidateId, identity.Value, recipe, naturalEvidence, potential, stock, budget,
                seed.CreateStream(recipeId, slot, "attribute-preferences"), potential.Value.Value);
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

    private static GeneratedTrait Potential(CandidateGeneticsRecipe recipe, GenerationSeed seed, string recipeId, ulong slot)
    {
        if (recipe.FixedPotential is { } fixedValue && recipe.PotentialChoices is null && fixedValue > 0)
            return new(fixedValue, "recipe/fixed-potential");
        if (recipe.FixedPotential is not null || recipe.PotentialChoices is not { } choices || choices.Any(c => c.Value <= 0))
            throw new ArgumentException("invalid_candidate_potential");

        var distribution = new CategoricalDistribution(choices.Select(c => new WeightedCategory(c.Id, c.Weight)));
        var picked = distribution.Sample(seed.CreateStream(recipeId, slot, "potential"));
        return new(choices.Single(c => c.Id == picked).Value, $"recipe/potential/{picked}");
    }

    private static GeneratedTrait Stock(CandidateGeneticsRecipe recipe, decimal potential,
        GenerationSeed seed, string recipeId, ulong slot)
    {
        var dependencies = (recipe.Dependencies ?? []).OrderBy(d => d.MinimumPotential).ToArray();
        var hasFallback = recipe.FallbackEnergyStock is not null || recipe.FallbackEnergyDistribution is not null;
        if (dependencies.Any(d => d.MinimumPotential <= 0 || !ValidStock(d.Stock))
            || dependencies.Select(d => d.MinimumPotential).Distinct().Count() != dependencies.Length
            || recipe.FixedEnergyStock is < 0 || recipe.FallbackEnergyStock is < 0
            || recipe.FixedEnergyStock is not null && (dependencies.Length != 0 || recipe.EnergyStock is not null || hasFallback)
            || recipe.EnergyStock is not null && (dependencies.Length != 0 || hasFallback || !ValidStock(recipe.EnergyStock))
            || recipe.FallbackEnergyDistribution is not null
                && (recipe.FallbackEnergyStock is not null || !ValidStock(recipe.FallbackEnergyDistribution)))
            throw new ArgumentException("invalid_energy_stock_recipe");

        var dependency = dependencies.LastOrDefault(d => d.MinimumPotential <= potential);
        var range = dependency?.Stock ?? recipe.EnergyStock ?? recipe.FallbackEnergyDistribution;
        if (range is null)
            return recipe.FixedEnergyStock is { } fixedStock ? new(fixedStock, "recipe/fixed-stock")
                : recipe.FallbackEnergyStock is { } fallbackStock ? new(fallbackStock, "recipe/fallback-stock")
                : new(null, "unknown");

        var value = range.Distribution.Sample(seed.CreateStream(recipeId, slot, "energy-stock"));
        var stock = checked((decimal)value);
        if (stock < range.Minimum || stock > range.Maximum || value != 0 && stock == 0)
            throw new ArgumentException("energy_stock_outside_recipe_or_numeric_domain");
        return new(stock, dependency is not null ? FormattableString.Invariant($"recipe/stock/potential>={dependency.MinimumPotential}") : recipe.EnergyStock is not null ? "recipe/stock" : "recipe/fallback-stock");
    }

    private static bool ValidStock(EnergyStockRange range) =>
        range.Distribution is not null && range.Minimum >= 0 && range.Maximum >= range.Minimum;

    private static Result<CandidateAttributes> Allocate(string candidateId, ResolvedCandidateIdentity identity, CandidateGeneticsRecipe recipe,
        VerifiedNaturalAttributes? evidence, GeneratedTrait potential, GeneratedTrait stock, int budget, GenerationRandom? random, decimal effectivePotential)
    {
        var conventional = SheetRules.Create();
        var naturals = conventional.Attributes;
        var sources = new string[naturals.Length];
        var preferences = recipe.Attributes ?? new ReadOnlyDictionary<AttributeKind, AttributePreference>(
            new Dictionary<AttributeKind, AttributePreference>());
        if (preferences.Keys.Any(kind => !Enum.IsDefined(kind)) || evidence?.Grants.Keys.Any(kind => !Enum.IsDefined(kind)) == true)
            return Fail("unknown_candidate_attribute");

        var reduced = ReduceConventionalNaturals(naturals, preferences, evidence, budget);
        var resolved = new Dictionary<AttributeKind, AttributePreference>();
        var allocation = new AllocationPreference[naturals.Length];
        for (var index = 0; index < naturals.Length; index++)
        {
            var natural = naturals[index];
            sources[index] = reduced[index] ? "motor/conventional-natural-reduced" : "motor/conventional-natural";
            if (evidence?.Grants.TryGetValue(natural.Kind, out var grant) == true)
            {
                if (grant.Value < 1 || grant.BudgetCost < 0 || string.IsNullOrWhiteSpace(grant.Source))
                    return Fail("invalid_candidate_natural_grant");
                natural = natural with { NaturalValue = grant.Value, NaturalBudgetCost = grant.BudgetCost };
                sources[index] = grant.Source;
                naturals[index] = natural;
            }

            var preference = preferences.GetValueOrDefault(natural.Kind) ?? new();
            if (preference.Weight < 0 || preference.Locked && preference.Fixed is null
                || preference.Minimum is < 1 || preference.Maximum is < 1 || preference.Fixed is < 1
                || preference.Minimum > preference.Maximum || preference.Fixed < preference.Minimum || preference.Fixed > preference.Maximum)
                return Fail("invalid_candidate_attribute_preference");
            var minimum = decimal.Max(0, decimal.Ceiling((preference.Minimum ?? natural.NaturalValue) - natural.NaturalValue));
            var maximum = decimal.Min(budget, decimal.Floor((preference.Maximum ?? decimal.MaxValue) - natural.NaturalValue));
            if (preference.Fixed is { } fixedValue)
            {
                var delta = fixedValue - natural.NaturalValue;
                if (delta < minimum || delta > maximum || delta != decimal.Truncate(delta))
                    return Fail("candidate_attribute_fixed_infeasible");
                minimum = maximum = delta;
            }
            if (minimum > maximum)
                return Fail("candidate_attribute_bounds_infeasible");
            var weight = preference.Weight;
            if (recipe.Variability != 0 && !recipe.RigidAttributeProfile)
            {
                var unit = (decimal)(random!.NextUInt64() >> 12) / 4503599627370496m;
                weight *= 1 + recipe.Variability * (2 * unit - 1);
            }
            resolved.Add(natural.Kind, preference with { Weight = weight });
            allocation[index] = new((int)minimum, (int)maximum, weight);
        }

        var cost = naturals.Sum(natural => (long)natural.NaturalBudgetCost);
        if (cost > budget)
            return Fail(evidence?.Grants.Count > 0 ? "candidate_natural_cost_exceeds_budget" : "candidate_natural_minimum_exceeds_budget");
        var result = CandidatePointAllocation.Allocate(budget - (int)cost, allocation);
        if (!result.IsSuccess)
            return Fail(result.Error!);
        var attributes = naturals.Select((natural, index) => natural with { InvestedPoints = result.Value![index] }).ToArray();
        var partial = conventional with { Level = identity.Level, Attributes = attributes };
        if (SheetRules.Spent(partial).Attributes != budget)
            return Fail("candidate_attribute_budget_not_satisfied");
        var derived = SheetRules.Derive(partial);
        if (!derived.IsSuccess)
            return Fail(derived.Error!);

        return Result<CandidateAttributes>.Success(new(candidateId, identity, potential, stock, budget,
            attributes.Select((attribute, index) => new GeneratedAttribute(attribute, derived.Value![index], sources[index],
                preferences.GetValueOrDefault(attribute.Kind) is { Fixed: not null } ? "recipe/fixed" : "recipe/proportional")).ToArray(), new ReadOnlyDictionary<AttributeKind, AttributePreference>(resolved), effectivePotential));
    }

    private static bool[] ReduceConventionalNaturals(AttributeAllocation[] naturals,
        IReadOnlyDictionary<AttributeKind, AttributePreference> preferences, VerifiedNaturalAttributes? evidence, int budget)
    {
        var ordinary = Enumerable.Range(0, naturals.Length)
            .Where(index => evidence?.Grants.ContainsKey(naturals[index].Kind) != true).ToArray();
        var changed = new bool[naturals.Length];
        foreach (var index in ordinary)
        {
            var current = naturals[index];
            var preference = preferences.GetValueOrDefault(current.Kind);
            var upper = preference?.Fixed ?? preference?.Maximum;
            if (upper is >= 1 && upper < current.NaturalValue)
                Reduce(index, (int)(current.NaturalValue - decimal.Floor(upper.Value)));
        }

        long required = 0;
        var available = new int[naturals.Length];
        for (var index = 0; index < naturals.Length; index++)
        {
            var current = naturals[index];
            var preference = preferences.GetValueOrDefault(current.Kind);
            var lower = preference?.Fixed ?? preference?.Minimum ?? 1;
            var authored = evidence?.Grants.GetValueOrDefault(current.Kind);
            var naturalValue = authored?.Value ?? current.NaturalValue;
            var investment = decimal.Ceiling(decimal.Max(0, lower - naturalValue));
            // A required investment above the complete budget is reported by the regular bounds check.
            required += (authored?.BudgetCost ?? current.NaturalBudgetCost) + (long)decimal.Min((long)budget + 1, investment);
            if (authored is null)
                available[index] = (int)decimal.Max(0, current.NaturalValue - decimal.Ceiling(decimal.Max(1, lower)));
        }

        var deficit = required - budget;
        foreach (var tier in ordinary.GroupBy(index => preferences.GetValueOrDefault(naturals[index].Kind)?.Weight ?? 1)
            .OrderBy(group => group.Key))
        {
            if (deficit <= 0)
                break;
            var indices = tier.ToArray();
            var release = (int)Math.Min(deficit, indices.Sum(index => available[index]));
            var reductions = CandidatePointAllocation.Allocate(release,
                indices.Select(index => new AllocationPreference(0, available[index], 1)).ToArray()).Value!;
            for (var i = 0; i < indices.Length; i++)
                Reduce(indices[i], reductions[i]);
            deficit -= release;
        }
        return changed;

        void Reduce(int index, int amount)
        {
            if (amount == 0)
                return;
            var current = naturals[index];
            naturals[index] = current with { NaturalValue = current.NaturalValue - amount, NaturalBudgetCost = current.NaturalBudgetCost - amount };
            changed[index] = true;
        }
    }

    // Pins constrain invested points only. The realized naturals and the already sampled weights
    // are reused, so the allocator cannot finance a pin by changing the candidate's genetics.
    public static Result<CandidateAttributes> PinInvestments(CandidateAttributes original, IReadOnlyDictionary<AttributeKind, int> pins)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(pins);
        if (pins.Count == 0 || pins.Keys.Any(kind => !Enum.IsDefined(kind)) || pins.Values.Any(points => points < 0))
            return Fail("invalid_candidate_attribute_pins");
        var naturals = original.Attributes.ToDictionary(entry => entry.Allocation.Kind,
            entry => new VerifiedNaturalAttribute(entry.Allocation.NaturalValue, entry.Allocation.NaturalBudgetCost, entry.NaturalSource));
        var preferences = original.ResolvedPreferences.ToDictionary(entry => entry.Key, entry => entry.Value);
        foreach (var (kind, points) in pins)
        {
            var value = naturals[kind].Value + points;
            preferences[kind] = preferences[kind] with { Fixed = value, Locked = true };
        }
        return Allocate(original.CandidateId, original.Identity, new(Attributes: preferences), new(original.CandidateId, naturals),
            original.Potential, original.EnergyStock, original.Budget, null, original.EffectivePotential);
    }

    // Entre quanto e quanto cada investimento pode variar pelos limites e travas da receita. O orçamento não entra aqui.
    public static IReadOnlyDictionary<AttributeKind, OptimizationBound> InvestmentBounds(CandidateAttributes candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        return candidate.Attributes.ToDictionary(entry => entry.Allocation.Kind, entry =>
        {
            var preference = candidate.ResolvedPreferences[entry.Allocation.Kind];
            var natural = entry.Allocation.NaturalValue;
            return preference.Fixed is not null ? new OptimizationBound(entry.Allocation.InvestedPoints, entry.Allocation.InvestedPoints)
                : new((int)decimal.Max(0, decimal.Ceiling((preference.Minimum ?? natural) - natural)),
                    (int)decimal.Min(candidate.Budget, decimal.Floor((preference.Maximum ?? decimal.MaxValue) - natural)));
        });
    }

    // Nova divisão dos mesmos pontos, sem virar trava: o que passa do mínimo de cada um vira o peso dele, e o que a receita já fixava segue fixo.
    // Assim um talento que aumenta o orçamento depois ainda consegue rebalancear a ficha.
    public static Result<CandidateAttributes> Redistribute(CandidateAttributes original, IReadOnlyDictionary<AttributeKind, int> investments)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(investments);
        if (investments.Count != original.Attributes.Count || original.Attributes.Any(entry => investments.GetValueOrDefault(entry.Allocation.Kind, -1) < 0))
            return Fail("invalid_candidate_attribute_redistribution");
        var naturals = original.Attributes.ToDictionary(entry => entry.Allocation.Kind,
            entry => new VerifiedNaturalAttribute(entry.Allocation.NaturalValue, entry.Allocation.NaturalBudgetCost, entry.NaturalSource));
        var bounds = InvestmentBounds(original);
        if (bounds.Any(entry => investments[entry.Key] < entry.Value.Minimum || investments[entry.Key] > entry.Value.Maximum))
            return Fail("candidate_attribute_bounds_infeasible");
        var preferences = original.ResolvedPreferences.ToDictionary(entry => entry.Key,
            entry => entry.Value with { Weight = investments[entry.Key] - bounds[entry.Key].Minimum });
        var result = Allocate(original.CandidateId, original.Identity, new(Attributes: preferences), new(original.CandidateId, naturals),
            original.Potential, original.EnergyStock, original.Budget, null, original.EffectivePotential);
        return !result.IsSuccess || result.Value!.Attributes.All(entry => entry.Allocation.InvestedPoints == investments[entry.Allocation.Kind])
            ? result : Fail("candidate_attribute_redistribution_mismatch");
    }

    internal static Result<CandidateAttributes> Rebalance(CandidateAttributes original, decimal effectivePotential)
    {
        if (original.EffectivePotential == effectivePotential)
            return Result<CandidateAttributes>.Success(original);

        var naturals = original.Attributes.ToDictionary(entry => entry.Allocation.Kind,
            entry => new VerifiedNaturalAttribute(entry.Allocation.NaturalValue, entry.Allocation.NaturalBudgetCost,
                entry.NaturalSource));
        var budget = SheetRules.Budget(original.Identity.Level, effectivePotential).Attributes;
        // Use the realized genetic properties and preference weights. Rebalancing consumes no RNG.
        return Allocate(original.CandidateId, original.Identity, new(Attributes: original.ResolvedPreferences),
            new(original.CandidateId, naturals), original.Potential, original.EnergyStock, budget, null, effectivePotential);
    }

    private static Result<CandidateAttributes> Fail(string error) => Result<CandidateAttributes>.Fail(error);
}
