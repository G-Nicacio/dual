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

// Munição especial: fura parte da armadura, vira contundente, queima um dos dados ou derruba sem matar.
public enum AmmunitionEffect { Piercing, Blunt, Incendiary, NonLethal }
// Efeito em área de arma, granada ou lançador. Sem dado e com WeaponDamage, o dano é o da própria arma e ela só dispara em área.
// Rounds é quanto dura a condição; ZoneRounds, a região que fica: com dano ela queima, com Obscures ela tapa a vista.
public enum BlastSave { None, Reflexes, Constitution, Will }
public sealed record BlastRule([property: JsonRequired] decimal Radius, [property: JsonRequired] BlastSave Save,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DiceTerm[]? Dice = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool WeaponDamage = false,
    DamageType Type = DamageType.Physical,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PhysicalForm? Form = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ConditionId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int Rounds = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] decimal AttackPenalty = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int ZoneRounds = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Obscures = false);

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
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] UnarmedRule? Unarmed = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AmmunitionEffect? Round = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] BlastRule? Blast = null,
    // O mesmo ataque pode ser dividido entre dois alvos, metade do dano em cada um.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Split = false);
