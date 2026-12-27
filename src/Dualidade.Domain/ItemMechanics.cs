using System.Text.Json.Serialization;

namespace Dualidade.Domain;

// Como o dano físico chega ao corpo. Ausente quer dizer não informado, e nenhuma redução específica se aplica por palpite.
public enum PhysicalForm { Slashing, Piercing, Blunt, Projectile }
// Sem forma, vale para o dano físico que não tem linha própria na mesma armadura.
public sealed record ArmorReduction([property: JsonRequired] decimal Fraction,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PhysicalForm? Form = null);
// AfterMove pede metade do deslocamento gasto no próprio turno; FirstAfterMove vale só no primeiro ataque dele. Aimed soma quando o tiro se beneficia de Mirar.
public enum AccuracyCondition { Always, Adjacent, Beyond, FarHalf, Opportunity, AgainstParry, TwoHanded, AfterMove, FirstAfterMove, Aimed }
// Metres só existe em Beyond: o alvo precisa estar além dessa distância.
public sealed record AccuracyRule([property: JsonRequired] AccuracyCondition Condition, [property: JsonRequired] decimal Value,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Metres = null);

// Manobras que a arma favorece, no alcance dela. Value zero só estende o alcance.
public sealed record ManeuverRule([property: JsonRequired] ManeuverKind[] Kinds, [property: JsonRequired] decimal Value);

// Luva, manopla, garra ou greva: o que ela soma ao golpe do próprio corpo. Forms são as formas em que o golpe pode ser convertido.
public sealed record UnarmedRule([property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] decimal Accuracy = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DiceTerm[]? Dice = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PhysicalForm[]? Forms = null,
    // Parte do dano de retorno que a peça evita ao golpear superfície resistente. Nenhum executor calcula esse retorno: quem aplica é o mestre.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] decimal ReturnReduction = 0);

// Regras executáveis do modelo. Um modelo sem este bloco mantém exatamente as contas anteriores a ele.
public sealed record ItemMechanics(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? BaseStrength = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] decimal MovementPenalty = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PhysicalForm[]? Forms = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DiceTerm[]? TwoHandedDice = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AccuracyRule[]? Accuracy = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] decimal ArmorPenetration = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] decimal ParryBonus = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] decimal ExtraDefensiveWear = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ArmorReduction[]? Reductions = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] decimal ProjectileBlockBonus = 0,
    // Arma e munição só combinam quando declaram o mesmo tipo. Com carregador, o ataque gasta carga da própria arma.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? AmmunitionType = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int Magazine = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CombatCost? ReloadCost = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ManeuverRule? Maneuver = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] UnarmedRule? Unarmed = null);
