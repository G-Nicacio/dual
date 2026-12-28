using System.Globalization;
using System.Text.RegularExpressions;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

// D09-164 e D09-171: o que o NPC já tem e que depende dos pontos. A troca pode deixar tudo como está ou melhorar, nunca tirar dele o uso
// de uma peça, de um Vox aprendido ou da própria carga. Requisito que já não era cumprido não impede nada, porque nada se perde.
internal static partial class AdministrativeRebalanceLimits
{
    // Refeito pelo sistema a cada comando; não é efeito que alguém ligou.
    public static bool Derived(AttributeModifier modifier) => modifier.Id.StartsWith(EquipmentAttributeRules.ModifierPrefix, StringComparison.Ordinal)
        || modifier.Id.StartsWith(CyberneticsRules.ModifierPrefix, StringComparison.Ordinal);

    public static SheetState Refresh(CampaignState state, Guid character, SheetState sheet) =>
        CyberneticsRules.Attributes(state, CyberneticsRules.Body(state, character), EquipmentAttributeRules.Apply(state, character, sheet), null);

    public static string? Broken(CampaignState state, Guid character, SheetState before, SheetState after)
    {
        var (old, next) = (Bases(before), Bases(after));
        var items = (state.Assets?.Items ?? []).Where(item => item.OwnerCharacterId == character).ToArray();
        foreach (var item in items)
        {
            var model = (state.Assets!.Catalog?.Items ?? []).FirstOrDefault(entry => entry.Id == item.ModelId && entry.Version == item.ModelVersion);
            if (model?.Mechanics?.BaseStrength is { } strength && Lost(AttributeKind.Strength, strength))
                return "administrative_rebalance_breaks_equipment";
            if (string.IsNullOrWhiteSpace(model?.Weapon?.Requirements))
                continue;
            // Requisito escrito que o sistema não sabe ler: nenhum atributo pode cair enquanto a peça for dele.
            if (StrengthText().Match(model.Weapon.Requirements) is { Success: true } text
                ? Lost(AttributeKind.Strength, decimal.Parse(text.Groups[1].Value, CultureInfo.InvariantCulture)) : next.Any(pair => pair.Value < old[pair.Key]))
                return "administrative_rebalance_breaks_equipment";
        }
        if (items.Length > 0 && Burden(Refresh(state, character, after)) > Burden(Refresh(state, character, before)))
            return "administrative_rebalance_breaks_equipment";
        if (before.VoxKnowledge is { } vox)
        {
            foreach (var pin in vox.Learned)
            {
                // Sem a definição não há como saber a INT que ele pede.
                var grade = (state.Assets?.Catalog?.Manifestations ?? []).FirstOrDefault(entry => entry.Id == pin.Id && entry.Version == pin.Version)?.VoxGrade;
                if (grade is { } known && VoxRules.Baseline(known) is { IsSuccess: true, Value: { } baseline } ? Lost(AttributeKind.Intelligence, baseline.LearningIntelligence)
                    : next[AttributeKind.Intelligence] < old[AttributeKind.Intelligence])
                    return "administrative_rebalance_breaks_vox";
            }
            if (vox.Original is not null && (Lost(AttributeKind.Intelligence, VoxRules.MinimumOriginalIntelligence) || Rank(after) < Rank(before)))
                return "administrative_rebalance_breaks_vox";
            if (VoxRules.LearningSlots(after, state) is { IsSuccess: true } slots && VoxRules.LearningSlots(before, state) is { IsSuccess: true } had
                && vox.Learned.Length > slots.Value && slots.Value < had.Value)
                return "administrative_rebalance_breaks_vox";
        }
        return null;

        bool Lost(AttributeKind kind, decimal required) => old[kind] >= required && next[kind] < required;
        // Peso desconhecido não muda com a troca, e a comparação continua sendo só da força.
        int Burden(SheetState sheet) => InventoryRules.Load(character, sheet, items) is { WeightKg: { } total } load
            ? total > load.TransportKg ? 2 : total > load.ComfortableKg ? 1 : 0 : 0;
        static int Rank(SheetState sheet) => sheet.Masteries.FirstOrDefault(entry => entry.GroupId == "vox")?.Rank ?? 0;
    }

    // O menor investimento de cada atributo que não quebra nada, com os outros parados. É o piso que a busca recebe.
    public static int Floor(CampaignState state, Guid character, SheetState sheet, AttributeKind kind)
    {
        var (low, high) = (0, sheet.Attributes.Single(entry => entry.Kind == kind).InvestedPoints);
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            var trial = sheet with { Attributes = [.. sheet.Attributes.Select(entry => entry.Kind == kind ? entry with { InvestedPoints = middle } : entry)] };
            if (Broken(state, character, sheet, trial) is null)
                high = middle;
            else
                low = middle + 1;
        }
        return high;
    }

    // Só a mudança de postos do Vox que não apaga vaga em uso nem a autoria de um Vox próprio.
    public static int VoxRankFloor(CampaignState state, Guid character, SheetState sheet)
    {
        var rank = sheet.Masteries.FirstOrDefault(entry => entry.GroupId == "vox")?.Rank ?? 0;
        while (rank > 0 && Broken(state, character, sheet, sheet with { Masteries = [.. sheet.Masteries.Select(entry => entry.GroupId == "vox" ? entry with { Rank = rank - 1 } : entry)] }) is null)
            rank--;
        return rank;
    }

    private static Dictionary<AttributeKind, decimal> Bases(SheetState sheet) => SheetRules.Derive(sheet).Value!.ToDictionary(entry => entry.Kind, entry => entry.Base);

    [GeneratedRegex(@"^FOR (\d{1,4}) base$", RegexOptions.CultureInvariant)]
    private static partial Regex StrengthText();
}
