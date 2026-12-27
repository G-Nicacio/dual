using System.Text.Json.Serialization;

namespace Dualidade.Domain;

// Cada valor é um gatilho que o combate ou o descanso resolve sozinho. O número fica na definição, nunca aqui.
// Só cresce no fim: o valor é gravado nos catálogos importados.
public enum PerkEffect
{
    // Arma
    MitigationPierce, StrikeAfterMove, FreshImpact, AimedPenalty, KineticCharges, FlankedCritical, SecondTarget, CommittedAim, VariableGeometry,
    DuelCounter, OffhandAccuracy, MartialAdaptation, CalibratedPair, DisciplinedAlternation, OpportunityAccuracy, ContainmentStrike,
    // Manobra
    LeverageManeuver, SecureGrip, GrappleLock, DistanceControl, ReversibleLink, PreservedInertia,
    // Defesa
    DefensiveWear, BluntPadding, SafeAngle, PenaltyRelief, AdaptiveAbsorption, BreakingPoint, EmergencyDeflection, ImpactAnchor, LayeredDefense, SharedBlockWear, JointGuard,
    // Mobilidade
    ExtraMovement, PosturalRecovery, SteadySpin, AssistedSprint, DynamicStance, SelectiveTraction, CorridorBlock,
    // Recuperação
    TreatmentBonus, BleedingCompression, AwakeningSupport, RecoveryCircuit, MeditationRate,
    // Tática
    Initiative, Contingency, CoverCoordination, PreparedResponse, OpeningSignal, RetreatProtocol, DefensivePriority,
    // Cibernética
    FirmwareGuard
}
// Em que modelo o perk cabe. Lista ausente não restringe; o que restringe vem do catálogo, não de palpite pelo nome da peça.
public sealed record PerkFit([property: JsonRequired] ItemKind[] Kinds,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? Families = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PhysicalForm[]? Forms = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? Categories = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Hands = null,
    // Peças que só o autor do catálogo sabe dizer que servem, como um acessório com sensor. Identificador do modelo, sem a revisão.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? Models = null,
    // O que a peça precisa ter e nenhuma ficha declara por si, como sensor ou canal de comunicação. Sem modelos listados, ninguém recebe ainda.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Requires = null,
    // Também cabe em sistema operacional ou implante que o catálogo de cibernética apontar.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Cybernetic = false);
public sealed record PerkRule([property: JsonRequired] PerkEffect Effect, [property: JsonRequired] decimal Value,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] decimal Secondary = 0);
// Sem Rule, o perk existe, aparece na peça e é aplicado pelo mestre. Com Blocked, nenhum modelo pode recebê-lo.
public sealed record PerkDefinition(string Id, string Version, string Name, int Rarity, string Family, string Compatibility, string Trigger, string Effect, string Limit,
    string Source, PerkFit Fit,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PerkRule? Rule = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Blocked = null,
    AssetVisibility Visibility = AssetVisibility.Campaign);

public enum PerkBoostKind { Accuracy, Reactive, Dodge, DodgeOrBlock, Stability, Treatment, NextTurnMovement }
// Benefício já ativado que espera o momento de valer. Some sozinho na rodada, no turno ou no uso indicado.
public sealed record PerkBoost(string PerkId, PerkBoostKind Kind, decimal Value,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? Against = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DefenseChoice? Defense = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? ThroughRound = null,
    // Termina quando esta pessoa começar o próximo turno normal dela.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? UntilTurnOf = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int OwnTurnEnds = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Persistent = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? WeaponId = null);
public sealed record PerkUse(string PerkId, int Round);
public sealed record PerkStrike(int Round, string WeaponId, Guid TargetId, bool Normal, bool Hit, bool Damaged, bool OwnTurn, PhysicalForm? Form = null, bool TwoHanded = false);
public sealed record PerkCharge(string WeaponId, Guid TargetId, int Count, int Round);
public sealed record PerkAbsorption(PhysicalForm Form, int Round);
public sealed record PerkCombatState(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PerkUse[]? Uses = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PerkStrike[]? Strikes = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PerkBoost[]? Boosts = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PerkCharge? Charge = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PerkAbsorption? Absorption = null,
    // Quem este escudo bloqueou desde o último turno do portador.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid[]? Blocked = null);
// O que a tela oferece: qual peça, quanto custa e se a escolha de defesa ou de alvo é necessária.
public sealed record PerkOption(Guid CharacterId, string ItemId, string PerkId, string Name, string Effect, CombatCost Cost, bool NeedsAlly = false, bool NeedsDefense = false, bool OffersAccuracy = false);
