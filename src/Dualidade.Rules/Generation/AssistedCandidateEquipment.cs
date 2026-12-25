using System.Globalization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Explicitly nominated alternatives, not blanket automatic-generation authorization.
public static class AssistedCandidateEquipment
{
    public static Result<ManualEquipmentPlan> Prepare(CampaignState state, SheetState sheet,
        ManualEquipmentChoice[] choices, GenerationSeed seed, ulong slot)
    {
        if (choices is null || choices.Length is < 1 or > 12 || choices.Any(c => c is null)
            || choices.Select(c => (c.ModelId, c.Version, c.Placement)).Distinct().Count() != choices.Length)
            return Result<ManualEquipmentPlan>.Fail("generation_equipment_invalid_plan");
        var ordered = choices.OrderBy(c => c.Placement).ThenBy(c => c.ModelId, StringComparer.Ordinal)
            .ThenBy(c => c.Version, StringComparer.Ordinal).ToArray();
        foreach (var choice in ordered)
        {
            var validated = ManualCandidateEquipment.Prepare(state, sheet, [choice]);
            if (!validated.IsSuccess && validated.Error != "equipment_load_limit")
                return validated;
        }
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
                selected.Add(choice);
                Visit(depth + 1, weight * (1 + rank) / (rarity * rarity));
                selected.RemoveAt(selected.Count - 1);
            }
        }
        Visit(0, 1);
        if (failure is not null)
            return Result<ManualEquipmentPlan>.Fail(failure);
        // Prefer comfortable load; mandatory carried items may already exceed that threshold.
        var comfortable = plans.Where(p => p.Plan.WeightKg <= p.Plan.ComfortableKg).ToArray();
        var pool = comfortable.Length > 0 ? comfortable : plans.ToArray();
        if (pool.Length == 0)
            return Result<ManualEquipmentPlan>.Fail("equipment_load_limit");
        var distribution = new CategoricalDistribution(pool.Select((p, i) => new WeightedCategory(i.ToString(CultureInfo.InvariantCulture), p.Weight)));
        var index = int.Parse(distribution.Sample(seed.CreateStream("starter", slot, "assisted-equipment-v1")), CultureInfo.InvariantCulture);
        return Result<ManualEquipmentPlan>.Success(pool[index].Plan);
    }
}
