using System.Collections.ObjectModel;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public enum EquipmentPlacement { Carried, PrimaryHand, SecondaryHand, ShieldHand, WornArmor }
public enum EquipmentPreference { Neutral, Required, Favored, Disfavored, Excluded }

public sealed record EquipmentChoice(string Id, DefinitionPin? Item, double Weight = 1,
    EquipmentPreference Preference = EquipmentPreference.Neutral, int Quantity = 1, decimal? Integrity = null,
    AttributeKind? AttackAttribute = null, bool LockAttackAttribute = false);

public sealed record EquipmentPool(string Id, EquipmentPlacement Placement, IReadOnlyList<EquipmentChoice> Choices,
    string? LockedChoice = null);

public sealed record CandidateEquipmentRecipe(IReadOnlyList<EquipmentPool> Pools,
    IReadOnlyDictionary<int, double>? RarityWeights = null, decimal? MaximumPrice = null, bool RequireComfortable = false,
    bool RequirePrimaryWeapon = false, bool Unarmed = false, int CombinationLimit = FiniteConditioning.DefaultCombinationLimit);

public sealed record VerifiedEquipmentOffer(DefinitionPin Item, string Source, bool? RequirementsSatisfied = null,
    string? ExclusiveStockKey = null, bool Relic = false, DefinitionPin? Ammunition = null, int? MinimumMastery = null);

// All offers, gates, requirements and available anatomy come from trusted context.
public sealed record VerifiedEquipmentContext(CampaignState Campaign, string CandidateId, string EligibilityContext,
    IReadOnlyList<CatalogGateEvidence> Evidence, IReadOnlyList<VerifiedEquipmentOffer> Offers, int? AvailableHands);

public sealed record CandidateAttackAttribute(AttributeKind? Chosen, IReadOnlyList<AttributeKind> Allowed, bool Locked,
    string RecipeId, string PoolId, string ChoiceId, ulong CandidateSlot);

public sealed record CandidateInventoryItem(string Slot, DefinitionPin Pin, ItemKind Kind, EquipmentPlacement Placement,
    int Quantity, decimal Integrity, decimal MaximumIntegrity, decimal? WeightKg, decimal? UnitPrice, int Rarity,
    string? WeaponFamily, int? MasteryRank, DefinitionPin? Ammunition, string Source, string? ExclusiveStockKey, CandidateAttackAttribute? OffensiveAttribute = null)
{
    internal ItemModel? ModelSnapshot { get; init; }
}

public sealed record CandidateLoadout(IReadOnlyList<CandidateInventoryItem> Items, decimal WeightKg,
    decimal? TotalPrice, decimal ComfortableKg, decimal TransportKg, int HandsUsed)
{
    public bool Comfortable => WeightKg <= ComfortableKg;
}

public sealed record CandidateEquipmentResult(ConditionedDomain Domain, CandidateLoadout? Selected,
    IReadOnlyDictionary<FiniteCombination, IReadOnlyList<CandidateIssue>> Diagnostics)
{
    public CandidateCheck Status => Selected is not null ? CandidateCheck.Compatible
        : Domain.Status is FiniteSearchStatus.ComputationalLimit or FiniteSearchStatus.Inconclusive ? CandidateCheck.Inconclusive
        : Diagnostics.Values.SelectMany(issues => issues).Any(issue => issue.State == CandidateCheck.MissingEvidence)
            ? CandidateCheck.MissingEvidence : CandidateCheck.ImpossibleInContext;

    internal CandidateFoundation? Source { get; init; }
}

public static class CandidateEquipmentGeneration
{
    private sealed record Choice(CandidateInventoryItem? Item, CandidateIssue? Issue, double Weight, int Hands);
    private sealed record Assessment(CandidateLoadout? Loadout, IReadOnlyList<CandidateIssue> Issues);

    public static Result<CandidateEquipmentResult> Build(CandidateFoundation foundation, CandidateEquipmentRecipe recipe,
        VerifiedEquipmentContext authority, GenerationSeed seed, string recipeId, ulong slot)
    {
        ArgumentNullException.ThrowIfNull(foundation);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(authority);
        ArgumentNullException.ThrowIfNull(seed);
        if (authority.Campaign is null || authority.Campaign.Id != foundation.Talents.SourceCampaignId
            || authority.Campaign.Revision != foundation.Talents.SourceCampaignRevision || authority.CandidateId != foundation.CandidateId
            || string.IsNullOrWhiteSpace(authority.EligibilityContext) || authority.AvailableHands < 0
            || authority.Evidence is null || authority.Evidence.Any(item => item is null)
            || authority.Offers is null || authority.Offers.Any(item => item?.Item is null || !AssetCatalogRules.Text(item.Source)
                || item.MinimumMastery is < 0 or > 5 || item.ExclusiveStockKey is not null && !AssetCatalogRules.Text(item.ExclusiveStockKey))
            || authority.Offers.Select(item => item.Item).Distinct().Count() != authority.Offers.Count)
            return Result<CandidateEquipmentResult>.Fail("invalid_candidate_equipment_evidence");
        if (recipe.MaximumPrice < 0 || recipe.Pools is null || recipe.Pools.Any(pool => pool is null || !Enum.IsDefined(pool.Placement)
            || string.IsNullOrWhiteSpace(pool.Id) || pool.Choices is null || pool.Choices.Count == 0
            || pool.Choices.Any(choice => choice is null || string.IsNullOrWhiteSpace(choice.Id) || !Enum.IsDefined(choice.Preference)
                || choice.Quantity < 1 || choice.Integrity < 0 || choice.LockAttackAttribute && choice.AttackAttribute is null || choice.AttackAttribute is { } attribute && !Enum.IsDefined(attribute)
                || choice.Weight < 0 || !double.IsFinite(choice.Weight))
            || pool.Choices.Select(choice => choice.Id).Distinct(StringComparer.Ordinal).Count() != pool.Choices.Count
            || pool.Choices.Count(choice => choice.Preference == EquipmentPreference.Required) > 1
            || pool.LockedChoice is not null && !pool.Choices.Any(choice => choice.Id == pool.LockedChoice))
            || recipe.Pools.Select(pool => pool.Id).Distinct(StringComparer.Ordinal).Count() != recipe.Pools.Count
            || recipe.Pools.Where(pool => pool.Placement != EquipmentPlacement.Carried).Select(pool => pool.Placement).Distinct().Count()
                != recipe.Pools.Count(pool => pool.Placement != EquipmentPlacement.Carried)
            || recipe.RarityWeights?.Any(pair => pair.Key is < 0 or > 4 || !double.IsFinite(pair.Value) || pair.Value < 0) == true)
            return Result<CandidateEquipmentResult>.Fail("invalid_candidate_equipment_recipe");

        try
        {
            return Select(foundation, recipe, authority, seed, recipeId, slot);
        }
        catch (OverflowException)
        {
            return Result<CandidateEquipmentResult>.Fail("numeric_overflow");
        }
        catch (ArgumentException error)
        {
            return Result<CandidateEquipmentResult>.Fail(error.Message);
        }
        catch (InvalidOperationException error)
        {
            return Result<CandidateEquipmentResult>.Fail(error.Message);
        }
    }

    private static Result<CandidateEquipmentResult> Select(CandidateFoundation foundation, CandidateEquipmentRecipe recipe,
        VerifiedEquipmentContext authority, GenerationSeed seed, string recipeId, ulong slot)
    {
        if (!CandidateEnergyAuthority.Matches(foundation, authority.Campaign))
            return Result<CandidateEquipmentResult>.Fail("candidate_energy_authority_changed");
        var inventory = CatalogGateRules.Inspect(authority.Campaign, foundation.Talents.ProspectiveEnergy);
        if (!inventory.IsSuccess)
            return Result<CandidateEquipmentResult>.Fail(inventory.Error!);
        var entries = inventory.Value!.Where(item => item.Entry.Key.Kind == CatalogDefinitionKind.Item)
            .ToDictionary(item => new DefinitionPin(item.Entry.Key.Id, item.Entry.Key.Version!), item => item.Entry);
        var models = (authority.Campaign.Assets?.Catalog?.Items ?? []).ToDictionary(
            item => new DefinitionPin(item.Id, item.Version));
        var offers = authority.Offers.ToDictionary(item => item.Item);
        var context = VerifiedTalentContext.Scope(authority.Campaign, authority.CandidateId, authority.EligibilityContext);
        var sheet = foundation.Project();
        var pools = recipe.Pools.Count == 0 ? [new EquipmentPool("loadout", EquipmentPlacement.Carried, [new("empty", null)])]
            : recipe.Pools.OrderBy(pool => pool.Id, StringComparer.Ordinal).ToArray();
        var prepared = pools.ToDictionary(pool => pool.Id, pool => pool.Choices.ToDictionary(choice => choice.Id,
            choice => PrepareChoice(pool, choice, recipe, authority, sheet, models, entries, offers, context, recipeId, slot), StringComparer.Ordinal),
            StringComparer.Ordinal);
        var axes = pools.Select(pool => new FiniteChoiceAxis(pool.Id, pool.Choices.Select(choice =>
            new WeightedCategory(choice.Id, prepared[pool.Id][choice.Id].Weight)).ToArray())).ToArray();

        var checks = new Dictionary<IReadOnlyDictionary<string, string>, Assessment>(ReferenceEqualityComparer.Instance);
        ConditionedDomain Compile(bool comfortable)
        {
            checks.Clear();
            return FiniteConditioning.Build(axes, [new("candidate-loadout", row =>
            {
                var check = Evaluate(row.Select(pair => prepared[pair.Key][pair.Value]), recipe, authority.AvailableHands, sheet, comfortable);
                checks.Add(row, check);
                return check.Loadout is not null;
            })], recipe.CombinationLimit);
        }

        var domain = Compile(recipe.RequireComfortable);
        if (!recipe.RequireComfortable && domain.Status == FiniteSearchStatus.ValidDomain
            && domain.Combinations.Any(row => row.Effective?.Numerator.Sign == 1 && checks[row.Choices].Loadout!.Comfortable))
            domain = Compile(true);

        var sampled = domain.Status == FiniteSearchStatus.ValidDomain
            ? checks[domain.Sample(seed.CreateStream(recipeId, slot, "equipment-loadout")).Choices].Loadout : null;
        var diagnostics = domain.Combinations.ToDictionary(row => row, row => checks[row.Choices].Issues);
        return Result<CandidateEquipmentResult>.Success(new(domain, sampled,
            new ReadOnlyDictionary<FiniteCombination, IReadOnlyList<CandidateIssue>>(diagnostics))
        { Source = foundation });
    }

    private static Choice PrepareChoice(EquipmentPool pool, EquipmentChoice choice, CandidateEquipmentRecipe recipe,
        VerifiedEquipmentContext authority, SheetState sheet, Dictionary<DefinitionPin, ItemModel> models,
        Dictionary<DefinitionPin, CatalogInventoryEntry> entries, Dictionary<DefinitionPin, VerifiedEquipmentOffer> offers,
        string context, string recipeId, ulong slot)
    {
        var weight = choice.Weight * (choice.Preference switch { EquipmentPreference.Favored => 2, EquipmentPreference.Disfavored => .5, _ => 1 });
        if (choice.Item is { } pin && models.TryGetValue(pin, out var modelForWeight))
        {
            var rarity = recipe.RarityWeights?.GetValueOrDefault(modelForWeight.Rarity, 1) ?? 1;
            var adjusted = weight * rarity;
            if (weight > 0 && rarity > 0 && adjusted == 0)
                throw new ArgumentException("equipment_weight_underflow");
            weight = adjusted;
        }
        if (!double.IsFinite(weight) || (choice.Weight > 0 && weight == 0
            && (choice.Item is null || !models.TryGetValue(choice.Item, out var known)
                || recipe.RarityWeights?.GetValueOrDefault(known.Rarity, 1) != 0)))
            throw new ArgumentException("equipment_weight_unrepresentable");

        Choice Reject(CandidateCheck state, string code) => new(null, new(state, code, pool.Id), weight, 0);
        var fixedChoice = pool.Choices.SingleOrDefault(item => item.Preference == EquipmentPreference.Required)?.Id;
        if (choice.Preference == EquipmentPreference.Excluded || pool.LockedChoice is not null && pool.LockedChoice != choice.Id
            || fixedChoice is not null && fixedChoice != choice.Id)
            return Reject(CandidateCheck.ImpossibleInContext, "equipment_excluded_or_locked");
        if (choice.Item is not { } item)
            return new(null, null, weight, 0);
        if (!models.TryGetValue(item, out var model) || !entries.TryGetValue(item, out var entry) || !model.Verified)
            return Reject(CandidateCheck.MissingEvidence, "equipment_revision_unavailable");
        if (!offers.TryGetValue(item, out var offer))
            return Reject(CandidateCheck.MissingEvidence, "equipment_offer_unverified");
        if (offer.Relic)
            return Reject(CandidateCheck.ImpossibleInContext, "equipment_relic_not_generated");
        if (recipe.Unarmed && model.Kind == ItemKind.Weapon)
            return Reject(CandidateCheck.Incompatible, "equipment_requires_unarmed");

        var gates = CatalogGateRules.Assess(entry, authority.Evidence, context);
        if (!gates.HasGenerationEvidence)
            return Reject(gates.Gates.Values.Contains(CatalogGateState.Blocked) ? CandidateCheck.ImpossibleInContext
                : CandidateCheck.MissingEvidence, "equipment_generation_gates");
        if (offer.RequirementsSatisfied == false)
            return Reject(CandidateCheck.Incompatible, "equipment_requirements_unmet");
        if (offer.RequirementsSatisfied is null
            && (!string.IsNullOrWhiteSpace(model.Weapon?.Requirements) || !string.IsNullOrWhiteSpace(model.Defense?.Restrictions)))
            return Reject(CandidateCheck.MissingEvidence, "equipment_requirements_unverified");

        var kindMatches = pool.Placement switch
        {
            EquipmentPlacement.PrimaryHand or EquipmentPlacement.SecondaryHand => model.Kind == ItemKind.Weapon,
            EquipmentPlacement.ShieldHand => model.Kind == ItemKind.Shield,
            EquipmentPlacement.WornArmor => model.Kind == ItemKind.Armor,
            _ => true
        };
        var integrity = choice.Integrity ?? model.MaximumIntegrity;
        if (!kindMatches || integrity > model.MaximumIntegrity || !InventoryRules.CanStack(model.Kind) && choice.Quantity != 1
            || integrity == 0 && pool.Placement != EquipmentPlacement.Carried || offer.ExclusiveStockKey is not null && choice.Quantity != 1)
            return Reject(CandidateCheck.Incompatible, "equipment_invalid_placement_or_integrity");
        if (model.Kind == ItemKind.Weapon && model.Weapon is null
            || pool.Placement is EquipmentPlacement.WornArmor or EquipmentPlacement.ShieldHand && model.Defense is null)
            return Reject(CandidateCheck.MissingEvidence, "equipment_profile_missing");

        var rank = model.Weapon is { } weapon ? CombatMath.Mastery(sheet, weapon.Family) : (int?)null;
        if (offer.MinimumMastery is { } minRank && (rank is null || rank < minRank))
            return Reject(CandidateCheck.Incompatible, "equipment_mastery_unmet");
        if (choice.AttackAttribute is { } attack && model.Weapon?.AllowedAttributes.Contains(attack) != true)
            return Reject(CandidateCheck.Incompatible, "equipment_attack_attribute_unavailable");

        var needsAmmo = model.Weapon is { } armed && (CombatEquipmentRules.RequiresAmmunition(armed) || offer.Ammunition is not null)
            && pool.Placement != EquipmentPlacement.Carried;
        if (needsAmmo && offer.Ammunition is null)
            return Reject(CandidateCheck.MissingEvidence, "equipment_ammunition_binding_unknown");

        var hands = pool.Placement switch
        {
            EquipmentPlacement.PrimaryHand or EquipmentPlacement.SecondaryHand => model.Weapon!.Hands,
            EquipmentPlacement.ShieldHand => 1,
            _ => 0
        };
        return new(new(pool.Id, item, model.Kind, pool.Placement, choice.Quantity, integrity, model.MaximumIntegrity,
            model.WeightKg, model.Price, model.Rarity, model.Weapon?.Family, rank, needsAmmo ? offer.Ammunition : null,
            offer.Source, offer.ExclusiveStockKey, model.Weapon is { } profile
                ? new(choice.AttackAttribute, Array.AsReadOnly(profile.AllowedAttributes.Distinct().Order().ToArray()),
                    choice.LockAttackAttribute || pool.LockedChoice == choice.Id && choice.AttackAttribute is not null,
                    recipeId, pool.Id, choice.Id, slot)
                : null)
        {
            ModelSnapshot = model.Weapon is { } data
                ? model with { Weapon = data with { Dice = data.Dice.ToArray(), AllowedAttributes = data.AllowedAttributes.ToArray() } }
                : model
        }, null, weight, hands);
    }

    private static Assessment Evaluate(IEnumerable<Choice> combination, CandidateEquipmentRecipe recipe, int? availableHands,
        SheetState sheet, bool comfortable)
    {
        var choices = combination.ToArray();
        var issues = choices.Where(choice => choice.Issue is not null).Select(choice => choice.Issue!).ToList();
        var items = choices.Select(choice => choice.Item).OfType<CandidateInventoryItem>().ToArray();
        var hands = choices.Sum(choice => choice.Hands);
        void Add(CandidateCheck state, string code) => issues.Add(new(state, code, "loadout"));
        if (hands > 0 && availableHands is null)
            Add(CandidateCheck.MissingEvidence, "equipment_hands_unknown");
        else if (hands > availableHands)
            Add(CandidateCheck.Incompatible, "equipment_hands_occupied");
        if (recipe.RequirePrimaryWeapon && !items.Any(item => item.Placement == EquipmentPlacement.PrimaryHand))
            Add(CandidateCheck.Incompatible, "equipment_primary_required");
        var exclusive = items.Where(item => item.ExclusiveStockKey is not null).Select(item => item.ExclusiveStockKey).ToArray();
        if (exclusive.Distinct(StringComparer.Ordinal).Count() != exclusive.Length)
            Add(CandidateCheck.Incompatible, "equipment_exclusive_duplicate");
        if (items.Any(weapon => weapon.Ammunition is { } pin && !items.Any(ammo => ammo.Pin == pin
            && ammo.Kind == ItemKind.Ammunition && ammo.Integrity > 0)))
            Add(CandidateCheck.Incompatible, "equipment_ammunition_missing");

        // Transient engine inputs only. Empty owner cannot identify a persisted character or reserve stock.
        var transient = items.Select(item => new ItemInstance(item.Slot, item.Pin.Id, item.Pin.Version, item.Pin.Id,
            Guid.Empty, item.Placement == EquipmentPlacement.Carried ? "mochila" : "equipado", null, item.Integrity,
            item.Quantity, WeightKg: item.WeightKg)).ToArray();
        var load = InventoryRules.Load(Guid.Empty, sheet, transient);
        if (load.WeightKg is null || load.ComfortableKg is null || load.TransportKg is null)
            Add(CandidateCheck.MissingEvidence, "equipment_load_unknown");
        else if (load.WeightKg > load.TransportKg || comfortable && load.WeightKg > load.ComfortableKg)
            Add(CandidateCheck.Incompatible, "equipment_load_limit");

        var price = items.Any(item => item.UnitPrice is null) ? (decimal?)null : items.Sum(item => item.UnitPrice!.Value * item.Quantity);
        if (recipe.MaximumPrice is not null && price is null)
            Add(CandidateCheck.MissingEvidence, "equipment_price_unknown");
        else if (price > recipe.MaximumPrice)
            Add(CandidateCheck.Incompatible, "equipment_budget_exceeded");

        return issues.Count != 0 ? new(null, Array.AsReadOnly(issues.ToArray()))
            : new(new(Array.AsReadOnly(items), load.WeightKg!.Value, price, load.ComfortableKg!.Value,
                load.TransportKg!.Value, hands), []);
    }
}
