using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// O que a ficha tem e a conta não alcança. Aparece escrito, nunca vira zero.
public enum PowerGap { Weapon, ArmorNumbers, ShieldNumbers, TalentEffects, Relic, Vox, SupernaturalMastery, FirstEcho, Avatar, Immortality, NonconventionalNature }
// Index nulo é "sem conta" ou "sem referência". Sheet, Talents e Protection são a parte de cada camada no índice e somam o total.
public sealed record SheetPowerDimension(OptimizationMeasure Measure, decimal? Value, decimal Reference,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Index,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Sheet,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Talents,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Protection);
public sealed record SheetPowerReport(AttributeKind Attribute, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Mastery,
    SheetPowerDimension[] Dimensions, PowerGap[] Gaps);
// Armadura e escudo com os números do perfil de combate; Unknown diz que a peça está vestida e os números não existem.
public sealed record SheetProtection(EquipmentDefenseProfile? Armor = null, EquipmentDefenseProfile? Shield = null, bool ArmorUnknown = false, bool ShieldUnknown = false);

// D09-126, 128, 156, 169, 170, 195 e 225: índice por área de uma ficha inteira, com a parte de cada fonte. Só lê, não soma as áreas,
// não ordena ninguém e não conhece o nível de ameaça narrativo. A mesma conta serve à ficha preparada e ao personagem da campanha.
public static class SheetPowerReading
{
    public const string Version = "sheet-power-v1";

    // Identifica o que foi autorizado: esta conta, contra esta referência. Versão nova ou referência nova pede autorização nova.
    public static string Fingerprint(PowerReference reference) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
        string.Create(CultureInfo.InvariantCulture, $"{Version}|{reference.Level}|{reference.Potential:G29}|{reference.EnergyStock:G29}"))));

    public static Result<SheetPowerReport> Read(CampaignState state, SheetState sheet, PowerReference reference, SheetProtection protection, bool armed)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(protection);
        var worn = protection is { Armor: null, Shield: null } ? null : new EquipmentDefenseProfile(protection.Armor?.Armor ?? ArmorKind.None,
            (protection.Armor?.DefenseBonus ?? 0) + (protection.Shield?.DefenseBonus ?? 0), (protection.Armor?.BlockBonus ?? 0) + (protection.Shield?.BlockBonus ?? 0));
        var read = CandidateOptimization.Read(sheet, reference, ReviewedStarterTalents.Bonuses(state, sheet), ReviewedStarterTalents.SkillBonuses(state, sheet), worn);
        if (!read.IsSuccess)
            return Result<SheetPowerReport>.Fail(read.Error!);
        var layers = read.Value!;
        var dimensions = layers[2].Dimensions.Select((full, at) =>
        {
            // Armadura vestida sem números deixa a defesa desconhecida: ficar sem ela não seria a ficha certa.
            if (full.Measure == OptimizationMeasure.Endurance && protection.ArmorUnknown)
                return new SheetPowerDimension(full.Measure, null, full.Reference, null, null, null, null);
            var (bare, talented) = (layers[0].Dimensions[at].Index, layers[1].Dimensions[at].Index);
            return new(full.Measure, full.Value, full.Reference, full.Index, bare, talented - bare, full.Index - talented);
        }).ToArray();
        return Result<SheetPowerReport>.Success(new(layers[2].Attribute, layers[2].Mastery, dimensions, [.. Gaps(state, sheet, protection, armed)]));
    }

    private static IEnumerable<PowerGap> Gaps(CampaignState state, SheetState sheet, SheetProtection protection, bool armed)
    {
        if (armed) yield return PowerGap.Weapon;
        if (protection.ArmorUnknown) yield return PowerGap.ArmorNumbers;
        if (protection.ShieldUnknown) yield return PowerGap.ShieldNumbers;
        var measured = ReviewedStarterTalents.CountedInCombatMath(state, sheet);
        if (sheet.Talents.Any(talent => !measured.Contains(talent.DefinitionId))) yield return PowerGap.TalentEffects;
        var access = sheet.Secrets.Access;
        if (access?.Relic == true) yield return PowerGap.Relic;
        if (sheet.VoxKnowledge is not null) yield return PowerGap.Vox;
        if (sheet.Masteries.Any(mastery => mastery.Rank > 0 && SheetCatalog.Masteries.All(group => group.Id != mastery.GroupId || !group.Conventional))) yield return PowerGap.SupernaturalMastery;
        if (access?.FirstEcho == true) yield return PowerGap.FirstEcho;
        if (access?.Avatar == true || sheet.AvatarAcquisition is not null) yield return PowerGap.Avatar;
        if (sheet.Immortality is not null) yield return PowerGap.Immortality;
        if (access is { Innate: true } or { OtherSupernatural: true } || sheet.RacialIdentity is { Nature: RacialEnergyNature.Demonic or RacialEnergyNature.Divine }) yield return PowerGap.NonconventionalNature;
    }
}
