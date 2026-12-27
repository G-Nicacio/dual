using System.Text.Json.Serialization;

namespace Dualidade.Domain;

// Cibernética: sistemas operacionais, implantes, Quickhacks e IA. O motor conhece efeitos; nomes, números e modelos chegam pelo catálogo da campanha.

public enum CyberKind { OperatingSystem, Implant }
public enum CyberArchitecture { Neutral, Acceleration, Overdrive, Synchrony, Intrusion, Integration, Symbiosis }
public enum CyberPurpose { Civil, Professional, Military, Aesthetic }
public enum CyberCondition { Certified, Refurbished, Modified, Counterfeit, Defective, Experimental }
// Strike é declarado junto com um golpe; Reaction, junto com a resposta a um ataque.
public enum CyberCost { Bonus, Main, Movement, Reaction, BonusOrReaction, Strike, Free }
// Quando a propriedade vale. AfterEnd cobre o resto da rodada em que terminou e a seguinte; AfterFull, a rodada seguinte à duração máxima.
public enum CyberPhase { Passive, Active, AfterEnd, AfterFull }
public enum CyberPropertyKind
{
    // Não resolve nada sozinho: o texto da propriedade diz o que o mestre aplica.
    Narrative,
    AttributeFraction, EffectiveAttributeFraction, Accuracy, CriticalMargin, GuaranteedCritical, CriticalDamage, PhysicalDamage, AimedRelief,
    PhysicalReduction, SkillBonus, DefenseBonus, MovementFraction, MovementMultiplier, LeapMultiplier, CarryFraction, ForcedMovementReduction,
    MainActions, BonusActions, MovementActions, Reactions, HealFraction,
    IntegrationFraction, IntegrationMultiplier, IntegrationCost, ChargeMaximum, ChargePerTurn, SystemCost, ImplantCost, QuickhackCost, QuickhackCooldown,
    AmplifyPassive, AmplifyActive, DigitalAttack, DigitalDefense, DigitalDefenseAfterHack, HackBacklash, WeaponWear, Incapacitated,
    SystemDisabled, ImplantDisabled, ImplantActivationBlocked, TrackingDefense,
    // Desligam os perks de uma peça; gastam implantes defensivos quando seguram um golpe; gastam o implante ligado no meio da ativação do sistema; ferem quem vai até a duração máxima.
    PerksSuppressed, DefensiveImplantWear, ImplantUseWear, Overheat
}
public sealed record CyberProperty(CyberPropertyKind Kind, decimal Value = 0, CyberPhase Phase = CyberPhase.Passive,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AttributeKind? Attribute = null,
    // Teto do bônus somado, separado do teto genérico de raridade.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Cap = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PhysicalForm? Form = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? SkillId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Text = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Amplifiable = false,
    // Vale mesmo com o sistema desligado: é matéria, não assistência.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Structural = false);
// Rounds zero resolve na hora. Quickhack aponta para a operação que a ativação executa, dentro de Radius.
public sealed record CyberActivation(CyberCost Cost, decimal Charge, decimal Maintenance = 0, int Rounds = 0, int Cooldown = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? QuickhackId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Radius = null,
    // Quem ativa escolhe um destes atributos; as propriedades sem atributo usam a escolha.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AttributeKind[]? Choices = null,
    // Revisão da operação. Em branco no pacote, a importação carimba a única que veio com ele; duas revisões sem dizer qual é recusado.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? QuickhackVersion = null);
public sealed record CyberWeapon(string Family, DiceTerm[] Dice, AttributeKind[] Attributes, decimal ReachMetres, bool Melee = true,
    PhysicalForm? Form = null, DamageType Type = DamageType.Physical, string? AmmunitionType = null);
public sealed record QuickhackSlots(int Rare, int Epic, int Legendary);
// Peso zero tira a operação do sorteio; quem não aparece pesa 1. Guaranteed entra antes, ocupando vaga da própria raridade.
public sealed record QuickhackWeight(string Id, int Weight);
// Perfil de sorteio do modelo. Com Manufacturer, vale só para cópias daquele fabricante e substitui o perfil geral.
public sealed record QuickhackLibrary([property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] QuickhackWeight[]? Weights = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? Guaranteed = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Manufacturer = null);
public sealed record CyberModel(string Id, string Version, string Name, CyberKind Kind, string Source, int[] Rarities, decimal Integration, decimal BasePrice,
    CyberProperty[] Properties, bool Verified = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CyberArchitecture? Architecture = null,
    // Só em sistemas: a carga da raridade comum. Integration, num sistema, é a capacidade; num implante, a ocupação.
    decimal Charge = 0, CyberPurpose Purpose = CyberPurpose.Civil,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CyberActivation? Activation = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CyberWeapon? Weapon = null,
    // Garra e semelhantes: não são arma com dano próprio, somam ao golpe desarmado como a peça de vestir.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] UnarmedRule? Unarmed = null,
    // Dois implantes que ocupam o mesmo lugar não coexistem. Regions é só descrição do corpo.
    string[]? Occupies = null, string[]? Regions = null, decimal MaximumIntegrity = 100, string Description = "",
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] QuickhackSlots? Slots = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool AmbientControl = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Mind = false,
    // Peças do comércio que viram este modelo, uma por raridade e revisão exatas. Instalar a partir de uma delas consome a unidade.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CyberItem[]? Items = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] QuickhackLibrary[]? Libraries = null,
    // Perks da biblioteca de equipamento que este modelo carrega. Vale o da mesma raridade da cópia instalada.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DefinitionPin[]? Perks = null);
public sealed record CyberItem(string ModelId, string Version, int Rarity);
public sealed record CyberDefect(string Id, string Version, string Name, string Source, CyberProperty[] Properties, string Description = "",
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CyberArchitecture? Architecture = null);

public enum QuickhackStepKind
{
    // Sem execução própria: o teste e o pagamento valem, a consequência é do mestre.
    Narrative, Reveal, Impose, Fortify, DrainCharge, DisableImplant, WearImplant, WearSystem, HostDamage, EndSustained, DisableSystem, Incapacitate, Counter, Reflect, Spread, Command
}
public sealed record QuickhackStep(QuickhackStepKind Kind, decimal Value = 0, int Rounds = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CyberProperty? Property = null,
    // Além da intrusão, o alvo resiste com VON. Com WillEnds, repete a cada turno e o sucesso encerra.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Will = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool WillEnds = false);
public sealed record QuickhackModel(string Id, string Version, string Name, int Tier, decimal Charge, CyberCost Cost, bool Offensive, QuickhackStep[] Steps,
    string Source, int Cooldown, string Description = "", string Category = "", bool Verified = false,
    // Letal ou proibido: uma mente legal contida nunca executa, mesmo mandada.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Restricted = false);
public sealed record CyberCatalog(CyberModel[]? Models = null, CyberDefect[]? Defects = null, QuickhackModel[]? Quickhacks = null);

public sealed record CyberDefectInstance(string DefectId, string DefectVersion, bool Known = false);
public sealed record CyberUnit(string Id, string ModelId, string ModelVersion, int Rarity, decimal Integrity, CyberCondition Condition = CyberCondition.Certified,
    CyberDefectInstance[]? Defects = null, string? Manufacturer = null, string? Provenance = null,
    // Operações desta cópia: sorteadas uma vez ao instalar, nunca refeitas.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DefinitionPin[]? Quickhacks = null);
// Uma ativação cobre rodadas globais inteiras. Through é a última rodada já paga.
public sealed record CyberActive(string UnitId, string EncounterId, int StartedRound, int ThroughRound, int LastRound, bool PayWithEnergy = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AttributeKind? Attribute = null);
public sealed record CyberCooldown(string Id, string EncounterId, int ReadyRound);
public sealed record CyberEffect(string Id, string Name, string EncounterId, int FromRound, int ThroughRound, CyberProperty Property,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? UnitId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? QuickhackId = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? SourceCharacter = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? WillDifficulty = null,
    // Defeito que causou o efeito. Enquanto não for diagnosticado, quem joga sente o efeito sem saber o nome.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? DefectId = null);
// Mente digital: entidade à parte do corpo que a hospeda. Sem HP biológico, alma, Energy, FOR ou CON.
public sealed record CyberMind(string Name, bool Contained, decimal Intelligence, decimal Precision, decimal Will, decimal Integrity, decimal MaximumIntegrity,
    decimal Charge, decimal MaximumCharge, DefinitionPin[]? Quickhacks = null, string Personality = "", bool MayAttack = false, string[]? Capabilities = null);
public sealed record CyberBody(Guid CharacterId, CyberUnit System, CyberUnit[]? Implants = null, decimal Charge = 0, CyberActive[]? Active = null,
    CyberCooldown[]? Cooldowns = null, CyberEffect[]? Effects = null, CyberMind? Mind = null, Guid[]? RevealedTo = null,
    // Origem que o mestre autorizou. Se a pessoa mudar de origem, a autorização não vai junto.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] RacialOrigin? ApprovedOrigin = null);
// Números de referência que o CCO pode calibrar sem mexer no motor.
public sealed record CyberSettings(decimal EnergyPerCharge = 100, decimal RecoveryPerMinute = .10m, decimal[]? MasteryReduction = null);
public sealed record CyberneticsState(CyberCatalog Catalog, CyberBody[]? Bodies = null, CyberSettings? Settings = null);

public enum CyberAction
{
    Import, Configure, InstallSystem, InstallImplant, RemoveImplant, SetCharge, AddDefect, RemoveDefect, RevealDefect, SetIntegrity, SetMind, LearnQuickhack, Use, Recharge,
    // O sim do mestre depois da cirurgia, para quem virou Híbrido ou Profano com o corpo já modificado.
    ApproveOrigin
}
public sealed record CyberChange(CyberAction Action, string Reason, Guid? CharacterId = null, CyberCatalog? Catalog = null, CyberSettings? Settings = null,
    string? ModelId = null, string? ModelVersion = null, string? UnitId = null, int Rarity = 0, CyberCondition Condition = CyberCondition.Certified,
    string? Manufacturer = null, string? Provenance = null, string? ItemId = null, string? DefectId = null, decimal? Amount = null,
    CyberMind? Mind = null, DefinitionPin[]? Quickhacks = null, bool PayWithEnergy = false,
    // Origem que o catálogo não resolve sozinho, como a híbrida, pede o sim explícito do mestre.
    bool ApproveOrigin = false);

public sealed record CyberOption(string Id, string Name, string UnitId, CyberCost Cost, decimal Charge, decimal Energy, int Rounds, string Effect, bool Ready, int? ReadyRound,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Active = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AttributeKind[]? Choices = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool NeedsTarget = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool NeedsUnit = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool ByMind = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Reach = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool NeedsInner = false);
// Operação paga, aguardando a resposta do alvo da vez.
public sealed record PendingQuickhack(DefinitionPin Definition, Guid[] Targets, int Index, string? UnitId = null, bool ByMind = false,
    // Quem já teve a chance de defender o alvo da vez e deixou passar.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid[]? Asked = null);
public sealed record CyberUnitView(string Id, string Name, int Rarity, decimal Integration, string IntegrityBand, bool Working, string Description,
    string[] Effects, string[] Defects, string? Manufacturer = null,
    // Só para o mestre, como a integridade exata de qualquer peça. Dizer "contrafeito" ou "defeituoso" ao jogador entregaria o que ainda não foi diagnosticado.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Integrity = null, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? MaximumIntegrity = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CyberCondition? Condition = null, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Provenance = null);
public sealed record CyberBodyView(Guid CharacterId, CyberArchitecture Architecture, CyberUnitView System, CyberUnitView[] Implants, decimal Charge, decimal MaximumCharge,
    decimal IntegrationUsed, decimal IntegrationMaximum, int MasteryRank, decimal CostReduction, bool CanPayWithEnergy, CyberOption[] Options, string[] Effects, CyberMind? Mind = null,
    // Por que o sistema não responde a este corpo. Só o mestre recebe: a razão pode ser um segredo da ficha.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Blocked = null);
public sealed record CyberSightView(Guid CharacterId, string System, string[] Implants);
public sealed record CyberneticsView(CyberBodyView[] Bodies, CyberSightView[] Scanned, CyberCatalog? Catalog = null, CyberSettings? Settings = null);
