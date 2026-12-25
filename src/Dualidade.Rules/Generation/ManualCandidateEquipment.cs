using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Explicit master-selected ordinary inventory. This does not confer automatic-generation gates.
public sealed record ManualEquipmentChoice(string ModelId, string Version, EquipmentPlacement Placement, int Quantity = 1);
public sealed record ManualEquipmentRow(string ModelId, string Version, string Name, EquipmentPlacement Placement,
    int Quantity, decimal Integrity, decimal WeightKg, decimal? UnitPrice, string ModelFingerprint);
public sealed record ManualEquipmentPlan(ManualEquipmentRow[] Items, decimal WeightKg, decimal ComfortableKg, decimal TransportKg,
    decimal? TotalPrice, int HandsUsed,
    // Só vem quando o mestre digitou pesos por raridade: a chance real de cada alternativa para este candidato.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] EquipmentChance[]? Chances = null);

public static class ManualCandidateEquipment
{
    // O que se sabe do conjunto sem conhecer quem vai usar: modelos, versões, posições e mãos. A carga depende da ficha.
    public static Result<(ManualEquipmentRow[] Rows, int Hands)> Check(CampaignState state, ManualEquipmentChoice[] choices)
    {
        static Result<(ManualEquipmentRow[], int)> Fail(string code) => Result<(ManualEquipmentRow[], int)>.Fail(code);
        if (choices is null || choices.Length > 12 || choices.Any(c => c is null || !AssetCatalogRules.Text(c.ModelId, 100)
            || !AssetCatalogRules.Text(c.Version, 100) || !Enum.IsDefined(c.Placement) || c.Quantity is < 1 or > 100)
            || choices.Select(c => (c.ModelId, c.Version, c.Placement)).Distinct().Count() != choices.Length
            || choices.Where(c => c.Placement != EquipmentPlacement.Carried).GroupBy(c => c.Placement).Any(g => g.Count() > 1))
            return Fail("generation_equipment_invalid_plan");
        var models = state.Assets?.Catalog?.Items ?? [];
        var rows = new List<ManualEquipmentRow>();
        var hands = 0;
        foreach (var choice in choices.OrderBy(c => c.Placement).ThenBy(c => c.ModelId, StringComparer.Ordinal).ThenBy(c => c.Version, StringComparer.Ordinal))
        {
            var matches = models.Where(m => m.Id == choice.ModelId && m.Version == choice.Version).ToArray();
            if (matches.Length != 1 || !matches[0].Verified || !AssetCatalogRules.ValidItem(matches[0]) || matches[0].WeightKg is null)
                return Fail("generation_equipment_model_unavailable");
            var model = matches[0];
            if (!InventoryRules.CanStack(model.Kind) && choice.Quantity != 1)
                return Fail("equipment_requires_individual_copy");
            switch (choice.Placement)
            {
                case EquipmentPlacement.PrimaryHand:
                case EquipmentPlacement.SecondaryHand:
                    if (model.Kind != ItemKind.Weapon || model.Weapon is not { Dice.Length: 1 } weapon
                        || !string.IsNullOrWhiteSpace(weapon.Requirements) || !string.IsNullOrWhiteSpace(weapon.Effects)
                        || CombatEquipmentRules.RequiresAmmunition(weapon))
                        return Fail("generation_equipment_weapon_requires_arbitration");
                    hands += weapon.Hands;
                    break;
                case EquipmentPlacement.ShieldHand:
                case EquipmentPlacement.WornArmor:
                    if (model.Kind != (choice.Placement == EquipmentPlacement.ShieldHand ? ItemKind.Shield : ItemKind.Armor)
                        || model.Defense is not { } defense || !string.IsNullOrWhiteSpace(defense.Restrictions))
                        return Fail("generation_equipment_defense_requires_arbitration");
                    if (choice.Placement == EquipmentPlacement.ShieldHand)
                        hands++;
                    break;
            }
            rows.Add(new(model.Id, model.Version, model.Name, choice.Placement, choice.Quantity, model.MaximumIntegrity,
                model.WeightKg!.Value, model.Price, Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(model)))));
        }
        if (hands > 2)
            return Fail("equipment_hands_occupied");
        return Result<(ManualEquipmentRow[], int)>.Success((rows.ToArray(), hands));
    }

    public static Result<ManualEquipmentPlan> Prepare(CampaignState state, SheetState sheet, ManualEquipmentChoice[] choices)
    {
        var known = Check(state, choices);
        if (!known.IsSuccess)
            return Fail(known.Error!);
        var (rows, hands) = known.Value;
        try
        {
            var transient = rows.Select((row, index) => Instance(row, Guid.Empty, $"preview-{index}", "Prévia de equipamento")).ToArray();
            var load = InventoryRules.Load(Guid.Empty, sheet, transient);
            if (load.Incomplete || load.WeightKg is null || load.ComfortableKg is null || load.TransportKg is null)
                return Fail("equipment_load_unknown");
            if (load.WeightKg > load.TransportKg)
                return Fail("equipment_load_limit");
            decimal? price = rows.Any(r => r.UnitPrice is null) ? null : rows.Sum(r => r.UnitPrice!.Value * r.Quantity);
            return Result<ManualEquipmentPlan>.Success(new(rows, load.WeightKg.Value, load.ComfortableKg.Value,
                load.TransportKg.Value, price, hands));
        }
        catch (OverflowException)
        {
            return Fail("numeric_overflow");
        }
    }

    // Only called after replay and the explicit master confirmation. No existing stock is consumed.
    public static ItemInstance Instance(ManualEquipmentRow row, Guid owner, string id, string reason) => new(id,
        row.ModelId, row.Version, row.Name, owner, row.Placement switch
        {
            EquipmentPlacement.Carried => "mochila",
            EquipmentPlacement.WornArmor => "equipado",
            _ => "mão"
        }, row.Placement switch
        {
            EquipmentPlacement.Carried => null,
            EquipmentPlacement.PrimaryHand => "principal",
            EquipmentPlacement.SecondaryHand => "secundária",
            EquipmentPlacement.ShieldHand => "escudo",
            _ => "armadura"
        }, row.Integrity, row.Quantity, WeightKg: row.WeightKg, History: [reason], Destroyed: false);

    private static Result<ManualEquipmentPlan> Fail(string code) => Result<ManualEquipmentPlan>.Fail(code);
}
