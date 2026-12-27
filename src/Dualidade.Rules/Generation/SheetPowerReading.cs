using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// O que a ficha tem e a conta não alcança. Aparece escrito, nunca vira zero.
public enum PowerGap { Weapon, ArmorNumbers, ShieldNumbers, TalentEffects, Relic, Vox, SupernaturalMastery, FirstEcho, Avatar, Immortality, NonconventionalNature, Cybernetics }
// Index nulo é "sem conta" ou "sem referência". Sheet, Talents, Protection e Cybernetics são a parte de cada camada no índice e somam o total.
public sealed record SheetPowerDimension(OptimizationMeasure Measure, decimal? Value, decimal Reference,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Index,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Sheet,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Talents,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Protection,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Cybernetics = null);
public sealed record SheetPowerReport(AttributeKind Attribute, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Mastery,
    SheetPowerDimension[] Dimensions, PowerGap[] Gaps);
// Armadura e escudo com os números do perfil de combate; Unknown diz que a peça está vestida e os números não existem.
public sealed record SheetProtection(EquipmentDefenseProfile? Armor = null, EquipmentDefenseProfile? Shield = null, bool ArmorUnknown = false, bool ShieldUnknown = false);

// D09-126, 128, 156, 169, 170, 195 e 225: índice por área de uma ficha inteira, com a parte de cada fonte. Só lê, não soma as áreas,
// não ordena ninguém e não conhece o nível de ameaça narrativo. A mesma conta serve à ficha preparada e ao personagem da campanha.
public static class SheetPowerReading
{
    public const string Version = "sheet-power-v2";

    // Identifica o que foi autorizado: esta conta, contra esta referência. Versão nova ou referência nova pede autorização nova.
    public static string Fingerprint(PowerReference reference) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
        string.Create(CultureInfo.InvariantCulture, $"{Version}|{reference.Level}|{reference.Potential:G29}|{reference.EnergyStock:G29}"))));

    public static Result<SheetPowerReport> Read(CampaignState state, SheetState sheet, PowerReference reference, SheetProtection protection, bool armed, CyberBody? body = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(protection);
        var worn = protection is { Armor: null, Shield: null } ? null : new EquipmentDefenseProfile(protection.Armor?.Armor ?? ArmorKind.None,
            (protection.Armor?.DefenseBonus ?? 0) + (protection.Shield?.DefenseBonus ?? 0), (protection.Armor?.BlockBonus ?? 0) + (protection.Shield?.BlockBonus ?? 0));
        // A ficha da campanha já guarda o atributo que o implante soma. Ele sai daqui e volta na camada dele, para a parte de cada fonte ser a certa.
        var plain = body is null ? sheet : CyberneticsRules.Attributes(state, null, sheet, null); var installed = body is null ? null : Installed(state, plain, body);
        var read = CandidateOptimization.Read(plain, reference, ReviewedStarterTalents.Bonuses(state, sheet), ReviewedStarterTalents.SkillBonuses(state, sheet), worn, installed);
        if (!read.IsSuccess)
            return Result<SheetPowerReport>.Fail(read.Error!);
        var layers = read.Value!;
        var dimensions = layers[^1].Dimensions.Select((full, at) =>
        {
            // Armadura vestida sem números deixa a defesa desconhecida: ficar sem ela não seria a ficha certa.
            if (full.Measure == OptimizationMeasure.Endurance && protection.ArmorUnknown)
                return new SheetPowerDimension(full.Measure, null, full.Reference, null, null, null, null);
            var (bare, talented) = (layers[0].Dimensions[at].Index, layers[1].Dimensions[at].Index);
            var guarded = layers[2].Dimensions[at].Index;
            return new(full.Measure, full.Value, full.Reference, full.Index, bare, talented - bare, guarded - talented, installed is null ? null : full.Index - guarded);
        }).ToArray();
        return Result<SheetPowerReport>.Success(new(layers[^1].Attribute, layers[^1].Mastery, dimensions, [.. Gaps(state, sheet, protection, armed), .. body is not null && Unmeasured(state, body) ? new[] { PowerGap.Cybernetics } : []]));
    }

    // Só o que está sempre ligado. Ativação depende de carga, de recarga e da cena, e fica na lista do que não entrou.
    private static PowerCybernetics Installed(CampaignState state, SheetState plain, CyberBody body)
    {
        var readings = CyberneticsRules.Read(state, body, null).Where(Counted).ToArray();
        return new(CyberneticsRules.Attributes(state, body, plain, null), readings.Where(r => r.Property.Kind == CyberPropertyKind.SkillBonus).GroupBy(r => r.Property.SkillId!).ToDictionary(g => g.Key, g => (int)g.Sum(r => r.Value), StringComparer.Ordinal),
            (int)CyberneticsRules.Sum(readings, CyberPropertyKind.DefenseBonus), Math.Max(0, 1 + CyberneticsRules.Sum(readings, CyberPropertyKind.MovementFraction))
                * readings.Where(r => r.Property.Kind == CyberPropertyKind.MovementMultiplier).Aggregate(1m, (total, r) => total * r.Value));
    }
    private static bool Counted(CyberneticsRules.Reading r) => r.Property.Kind is CyberPropertyKind.AttributeFraction or CyberPropertyKind.EffectiveAttributeFraction or CyberPropertyKind.DefenseBonus or CyberPropertyKind.MovementFraction or CyberPropertyKind.MovementMultiplier
        || r.Property is { Kind: CyberPropertyKind.SkillBonus, Text: null };
    private static bool Unmeasured(CampaignState state, CyberBody body) => CyberneticsRules.Units(body).Any(u => CyberneticsRules.Model(state, u) is var m && (m.Activation is not null || m.Weapon is not null || m.Unarmed is not null || m.Slots is not null || m.Mind || PerkRules.OfUnit(state, u) is not null))
        || CyberneticsRules.Read(state, body, null).Any(r => !Counted(r));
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
