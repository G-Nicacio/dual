using System.Globalization;
using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Peso de cada modelo indicado, pela raridade dele. Não é cota nem garantia: só entra no sorteio.
// Os dois campos são obrigatórios no JSON: ausente é recusado, nunca lido como zero. Zero escrito é uma escolha.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record EquipmentRarityWeight([property: JsonRequired] int Rarity, [property: JsonRequired] int Weight);
// Sem ModelId é a posição vazia. Chance zero: peso zero, ou a peça não cabe com o resto nas mãos ou na carga deste candidato.
public sealed record EquipmentChance(EquipmentPlacement Placement, string? ModelId, string? Version, double Chance);

// D09-094: chance por candidato, em porcentagem, de o sorteio usar uma das peças lendárias indicadas. Uma só, seja qual for o número de posições.
// MaximumPrice é o teto de preço do conjunto, quando o mestre digita um: sem preço conhecido, o conjunto não cabe nele.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record LegendaryEquipmentRecipe([property: JsonRequired] decimal Percent,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? MaximumPrice = null);
public enum LegendaryEquipmentProblem
{
    NotNominated, // Nenhuma peça lendária entre as alternativas de posição.
    Unavailable,  // Há peça indicada, mas nenhuma cabe nas mãos, na carga e nos pesos deste candidato.
    Price         // Caberia, mas passa do teto de preço digitado ou não tem preço conhecido.
}
// Só quando o evento saiu. Com Problem, o candidato segue com o sorteio comum, sem peça lendária.
public sealed record LegendaryEquipmentOutcome(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ModelId,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Version,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] LegendaryEquipmentProblem? Problem = null);

// Explicitly nominated alternatives, not blanket automatic-generation authorization.
public static class AssistedCandidateEquipment
{
    public const int MaximumRarityWeight = 1_000_000;
    public const int LegendaryRarity = 4;

    // Alternativas e pesos conferidos sem ficha, para o conjunto reutilizável e para a preparação recusarem a mesma coisa.
    public static string? Error(CampaignState state, ManualEquipmentChoice[] choices, EquipmentRarityWeight[]? rarityWeights,
        LegendaryEquipmentRecipe? legendary = null)
    {
        if (legendary is not null && (!RareEvent.ValidPercent(legendary.Percent) || legendary.MaximumPrice is < 0))
            return "generation_legendary_invalid";
        if (choices is null || choices.Length is < 1 or > 12 || choices.Any(c => c is null)
            || choices.Select(c => (c.ModelId, c.Version, c.Placement)).Distinct().Count() != choices.Length)
            return "generation_equipment_invalid_plan";
        foreach (var choice in choices.OrderBy(c => c.Placement).ThenBy(c => c.ModelId, StringComparer.Ordinal).ThenBy(c => c.Version, StringComparer.Ordinal))
            if (ManualCandidateEquipment.Check(state, [choice]) is { IsSuccess: false } invalid)
                return invalid.Error;
        if (rarityWeights is null)
            return null;
        if (rarityWeights.Length is < 1 or > 5 || rarityWeights.Any(w => w is null || w.Rarity is < 0 or > 4 || w.Weight is < 0 or > MaximumRarityWeight)
            || rarityWeights.Select(w => w.Rarity).Distinct().Count() != rarityWeights.Length)
            return "generation_equipment_rarity_weights_invalid";
        // Raridade sorteável sem peso digitado é recusada: nenhum valor é suposto por ela.
        return choices.Where(c => c.Placement != EquipmentPlacement.Carried).All(choice => rarityWeights.Any(w => w.Rarity
            == state.Assets!.Catalog!.Items!.Single(m => m.Id == choice.ModelId && m.Version == choice.Version).Rarity))
            ? null : "generation_equipment_rarity_weight_missing";
    }

    public static Result<ManualEquipmentPlan> Prepare(CampaignState state, SheetState sheet,
        ManualEquipmentChoice[] choices, GenerationSeed seed, ulong slot, EquipmentRarityWeight[]? rarityWeights = null,
        LegendaryEquipmentRecipe? legendary = null) =>
        Prepare(state, sheet, choices, seed, slot, rarityWeights, legendary, explained: rarityWeights is not null);

    // O mesmo sorteio, com as chances mesmo quando o mestre não digitou pesos. Só para explicar: a ficha preparada não as traz.
    public static Result<EquipmentChance[]> Chances(CampaignState state, SheetState sheet, ManualEquipmentChoice[] choices, GenerationSeed seed, ulong slot,
        EquipmentRarityWeight[]? rarityWeights = null, LegendaryEquipmentRecipe? legendary = null)
    {
        var plan = Prepare(state, sheet, choices, seed, slot, rarityWeights, legendary, explained: true);
        return plan.IsSuccess ? Result<EquipmentChance[]>.Success(plan.Value!.Chances!) : Result<EquipmentChance[]>.Fail(plan.Error!);
    }

    private static Result<ManualEquipmentPlan> Prepare(CampaignState state, SheetState sheet,
        ManualEquipmentChoice[] choices, GenerationSeed seed, ulong slot, EquipmentRarityWeight[]? rarityWeights,
        LegendaryEquipmentRecipe? legendary, bool explained)
    {
        if (Error(state, choices, rarityWeights, legendary) is { } invalid)
            return Result<ManualEquipmentPlan>.Fail(invalid);
        var ordered = choices.OrderBy(c => c.Placement).ThenBy(c => c.ModelId, StringComparer.Ordinal)
            .ThenBy(c => c.Version, StringComparer.Ordinal).ToArray();
        var fixedItems = ordered.Where(c => c.Placement == EquipmentPlacement.Carried).ToArray();
        var baseline = ManualCandidateEquipment.Prepare(state, sheet, fixedItems);
        if (!baseline.IsSuccess)
            return baseline;
        var pins = ordered.Select(c => (c.ModelId, c.Version)).ToHashSet();
        var models = (state.Assets?.Catalog?.Items ?? []).Where(m => pins.Contains((m.Id, m.Version))).ToDictionary(m => (m.Id, m.Version));
        var groups = ordered.Where(c => c.Placement != EquipmentPlacement.Carried).GroupBy(c => c.Placement).ToArray();
        var plans = new List<(ManualEquipmentPlan Plan, double Weight)>();
        var selected = new List<ManualEquipmentChoice>(fixedItems);
        string? failure = null;
        void Visit(int depth, double weight)
        {
            if (depth == groups.Length)
            {
                var plan = ManualCandidateEquipment.Prepare(state, sheet, selected.ToArray());
                if (plan.IsSuccess)
                    plans.Add((plan.Value!, weight));
                else if (plan.Error is not ("equipment_load_limit" or "equipment_hands_occupied"))
                    failure = plan.Error;
                return;
            }
            // Empty positions are legitimate; a trained unarmed fighter need not carry a weapon.
            var group = groups[depth];
            var emptyWeight = group.Key == EquipmentPlacement.PrimaryHand ? 1 + CombatMath.Mastery(sheet, "martial-arts") : 1;
            Visit(depth + 1, weight * emptyWeight);
            foreach (var choice in group)
            {
                var model = models[(choice.ModelId, choice.Version)];
                var rank = model.Weapon is { } weapon ? CombatMath.Mastery(sheet, weapon.Family)
                    : model.Kind == ItemKind.Shield ? CombatMath.Mastery(sheet, "shields") : 0;
                var rarity = 1.0 + model.Rarity;
                // Com pesos digitados, eles ocupam o lugar da redução padrão por raridade. A afinidade com a maestria continua.
                var affinity = rarityWeights is null ? weight * (1 + rank) / (rarity * rarity)
                    : weight * (1 + rank) * rarityWeights.Single(w => w.Rarity == model.Rarity).Weight;
                selected.Add(choice);
                Visit(depth + 1, affinity);
                selected.RemoveAt(selected.Count - 1);
            }
        }
        Visit(0, 1);
        if (failure is not null)
            return Result<ManualEquipmentPlan>.Fail(failure);
        LegendaryEquipmentOutcome? outcome = null;
        if (legendary is not null)
        {
            // Sem o evento, a lendária indicada fica fora do sorteio. Com ele, só entram conjuntos com exatamente uma.
            var counted = plans.Select(p => (Entry: p, Pieces: p.Plan.Items.Count(item => item.Placement != EquipmentPlacement.Carried
                && models[(item.ModelId, item.Version)].Rarity == LegendaryRarity))).ToArray();
            plans = counted.Where(p => p.Pieces == 0).Select(p => p.Entry).ToList();
            if (RareEvent.Occurs(legendary.Percent, seed, "starter", slot, "legendary-equipment-v1/occurs"))
            {
                var fitting = counted.Where(p => p is { Pieces: 1, Entry.Weight: > 0 }).Select(p => p.Entry).ToList();
                var payable = fitting.Where(p => legendary.MaximumPrice is not { } ceiling || p.Plan.TotalPrice <= ceiling).ToList();
                outcome = payable.Count > 0 ? new(null, null) : new(null, null, fitting.Count > 0 ? LegendaryEquipmentProblem.Price
                    : groups.Any(group => group.Any(choice => models[(choice.ModelId, choice.Version)].Rarity == LegendaryRarity))
                        ? LegendaryEquipmentProblem.Unavailable : LegendaryEquipmentProblem.NotNominated);
                if (payable.Count > 0)
                    plans = payable;
            }
        }
        // Prefer comfortable load; mandatory carried items may already exceed that threshold.
        var comfortable = plans.Where(p => p.Plan.WeightKg <= p.Plan.ComfortableKg).ToArray();
        var pool = comfortable.Length > 0 ? comfortable : plans.ToArray();
        if (pool.Length == 0)
            return Result<ManualEquipmentPlan>.Fail("equipment_load_limit");
        var distribution = new CategoricalDistribution(pool.Select((p, i) => new WeightedCategory(i.ToString(CultureInfo.InvariantCulture), p.Weight)));
        var index = int.Parse(distribution.Sample(seed.CreateStream("starter", slot, "assisted-equipment-v1")), CultureInfo.InvariantCulture);
        var drawn = pool[index].Plan;
        if (outcome is not null)
        {
            var piece = outcome.Problem is not null ? null : drawn.Items.Single(item => item.Placement != EquipmentPlacement.Carried
                && models[(item.ModelId, item.Version)].Rarity == LegendaryRarity);
            drawn = drawn with { Legendary = outcome with { ModelId = piece?.ModelId, Version = piece?.Version } };
        }
        if (!explained)
            return Result<ManualEquipmentPlan>.Success(drawn);
        var total = pool.Sum(p => p.Weight);
        double Chance(EquipmentPlacement placement, ManualEquipmentChoice? choice) => pool.Where(p => choice is null
            ? p.Plan.Items.All(item => item.Placement != placement)
            : p.Plan.Items.Any(item => item.Placement == placement && item.ModelId == choice.ModelId && item.Version == choice.Version)).Sum(p => p.Weight) / total;
        return Result<ManualEquipmentPlan>.Success(drawn with
        {
            Chances = groups.SelectMany(group => group.Select(choice => new EquipmentChance(group.Key, choice.ModelId, choice.Version, Chance(group.Key, choice)))
                .Append(new(group.Key, null, null, Chance(group.Key, null)))).ToArray()
        });
    }
}
