using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Explicit master-selected ordinary inventory. This does not confer automatic-generation gates.
// D09-084 e 085: os números de defesa que o mestre vai usar no perfil de combate com esta peça. O combate lê o perfil, não o item, então só ele pode dizer.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record EquipmentDefenseProfile([property: JsonRequired] ArmorKind Armor, [property: JsonRequired] int DefenseBonus, [property: JsonRequired] int BlockBonus);
public sealed record ManualEquipmentChoice(string ModelId, string Version, EquipmentPlacement Placement, int Quantity = 1,
    // Só vem quando o mestre digitou a integridade inicial. Ausente é a máxima do modelo.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Integrity = null,
    // D09-095: peça ocasional da mochila, em porcentagem por candidato. Ausente é sempre.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Percent = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] EquipmentDefenseProfile? Profile = null);
// Só as que saíram no sorteio. Sem Fits, a peça passaria da carga confortável e ficou de fora.
public sealed record OccasionalEquipment(string ModelId, string Version, decimal Percent, bool Fits);
public sealed record ManualEquipmentRow(string ModelId, string Version, string Name, EquipmentPlacement Placement,
    int Quantity, decimal Integrity, decimal WeightKg, decimal? UnitPrice, string ModelFingerprint,
    // Só quando a peça começa abaixo da máxima, para a tela e o histórico dizerem de quanto.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? MaximumIntegrity = null);
public sealed record ManualEquipmentPlan(ManualEquipmentRow[] Items, decimal WeightKg, decimal ComfortableKg, decimal TransportKg,
    decimal? TotalPrice, int HandsUsed,
    // Só vem quando o mestre digitou pesos por raridade: a chance real de cada alternativa para este candidato.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] EquipmentChance[]? Chances = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] LegendaryEquipmentOutcome? Legendary = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] EquipmentAdvice[]? Advice = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] OccasionalEquipment[]? Occasional = null);

public static class ManualCandidateEquipment
{
    public const string InvalidIntegrity = "generation_equipment_integrity_invalid";
    public const string InvalidPercent = "generation_equipment_percent_invalid";
    public const string InvalidProfile = "generation_equipment_defense_profile_invalid";

    // D09-091: na mochila, cada linha é uma cópia própria, com a integridade dela. A peça que às vezes não vem continua única por modelo, porque é por ele que sai no sorteio.
    internal static bool Repeats(CampaignState state, ManualEquipmentChoice[] choices) => choices.GroupBy(c => (c.ModelId, c.Version, c.Placement))
        .Any(copies => copies.Count() > 1 && (copies.Key.Placement != EquipmentPlacement.Carried || copies.Any(copy => copy.Percent is not null)
            // O que empilha usa a quantidade: duas linhas iguais seriam o mesmo pedido escrito duas vezes.
            || copies.GroupBy(copy => copy.Integrity).Any(same => same.Count() > 1) && state.Assets?.Catalog?.Items?.Any(m => m.Id == copies.Key.ModelId && m.Version == copies.Key.Version && !InventoryRules.CanStack(m.Kind)) != true));

    // Armadura sem tipo e escudo com tipo de armadura não têm leitura. O teto é técnico, não regra.
    private static bool Fits(EquipmentDefenseProfile profile, EquipmentPlacement placement) => Enum.IsDefined(profile.Armor) && profile.DefenseBonus is >= 0 and <= 1000 && profile.BlockBonus is >= 0 and <= 1000
        && (placement == EquipmentPlacement.WornArmor && profile.Armor != ArmorKind.None || placement == EquipmentPlacement.ShieldHand && profile.Armor == ArmorKind.None);

    // Limite técnico do número digitado, não regra de RPG: até aqui um double guarda o valor sem trocar nenhum algarismo.
    private const int MaximumDigits = 15;

    // Algarismos significativos de um valor positivo, sem converter: decimal.MaxValue não cabe na volta de um double e lançaria exceção.
    private static int Digits(decimal value)
    {
        var bits = decimal.GetBits(value);
        var digits = new UInt128((uint)bits[2], (ulong)(uint)bits[1] << 32 | (uint)bits[0]);
        while (digits != 0 && digits % 10 == 0)
            digits /= 10;
        return digits.ToString(CultureInfo.InvariantCulture).Length;
    }

    // O que se sabe do conjunto sem conhecer quem vai usar: modelos, versões, posições e mãos. A carga depende da ficha.
    public static Result<(ManualEquipmentRow[] Rows, int Hands)> Check(CampaignState state, ManualEquipmentChoice[] choices)
    {
        static Result<(ManualEquipmentRow[], int)> Fail(string code) => Result<(ManualEquipmentRow[], int)>.Fail(code);
        if (choices is null || choices.Length > 12 || choices.Any(c => c is null || !AssetCatalogRules.Text(c.ModelId, 100)
            || !AssetCatalogRules.Text(c.Version, 100) || !Enum.IsDefined(c.Placement) || c.Quantity is < 1 or > 100)
            || Repeats(state, choices)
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
            // Zero seria peça destruída, que o inventário trata como outro estado. Acima da máxima não é corrigido: é recusado.
            // Mais de 15 algarismos também: a tela lê números em ponto flutuante e devolveria outro valor sem avisar.
            if (choice.Integrity is { } initial && (initial <= 0 || initial > model.MaximumIntegrity || Digits(initial) > MaximumDigits))
                return Fail(InvalidIntegrity);
            // O que vai na mão ou no corpo define a construção; só a mochila aceita peça que às vezes não vem.
            if (choice.Percent is { } percent && (choice.Placement != EquipmentPlacement.Carried || !RareEvent.ValidPercent(percent)))
                return Fail(InvalidPercent);
            if (choice.Profile is { } profile && !Fits(profile, choice.Placement))
                return Fail(InvalidProfile);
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
            rows.Add(new(model.Id, model.Version, model.Name, choice.Placement, choice.Quantity, choice.Integrity ?? model.MaximumIntegrity,
                model.WeightKg!.Value, model.Price, Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(model))),
                choice.Integrity < model.MaximumIntegrity ? model.MaximumIntegrity : null));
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

    // Soma ao conjunto pronto as peças ocasionais que saíram, uma a uma e na ordem do catálogo, se a carga continuar confortável.
    public static Result<ManualEquipmentPlan> AddOccasional(CampaignState state, SheetState sheet, ManualEquipmentPlan plan, ManualEquipmentChoice[] occasional, GenerationSeed seed, ulong slot)
    {
        var known = Check(state, occasional);
        if (!known.IsSuccess)
            return Fail(known.Error!);
        ManualEquipmentChoice[] held = [.. plan.Items.Select(item => new ManualEquipmentChoice(item.ModelId, item.Version, item.Placement, item.Quantity, item.MaximumIntegrity is null ? null : item.Integrity))];
        var (current, outcome) = (plan, new List<OccasionalEquipment>());
        foreach (var choice in occasional.OrderBy(c => c.ModelId, StringComparer.Ordinal).ThenBy(c => c.Version, StringComparer.Ordinal))
        {
            if (choice.Percent is not { } percent)
                return Fail(InvalidPercent);
            if (!RareEvent.Occurs(percent, seed, "starter", slot, $"occasional-equipment-v1/{choice.ModelId}/{choice.Version}"))
                continue;
            var next = Prepare(state, sheet, [.. held, choice with { Percent = null }]);
            if (!next.IsSuccess && next.Error != "equipment_load_limit")
                return next;
            var fits = next.IsSuccess && next.Value!.WeightKg <= next.Value.ComfortableKg;
            outcome.Add(new(choice.ModelId, choice.Version, percent, fits));
            if (!fits)
                continue;
            held = [.. held, choice with { Percent = null }];
            current = next.Value!;
        }
        return Result<ManualEquipmentPlan>.Success(current with { Chances = plan.Chances, Legendary = plan.Legendary, Advice = plan.Advice, Occasional = outcome.Count == 0 ? null : [.. outcome] });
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
        }, row.Integrity, row.Quantity, WeightKg: row.WeightKg,
        History: row.MaximumIntegrity is { } maximum ? [reason, FormattableString.Invariant($"Integridade inicial {row.Integrity} de {maximum}, digitada pelo mestre na preparação; sem evento de dano registrado")] : [reason],
        Destroyed: false);

    private static Result<ManualEquipmentPlan> Fail(string code) => Result<ManualEquipmentPlan>.Fail(code);
}
