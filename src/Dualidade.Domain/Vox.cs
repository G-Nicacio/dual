namespace Dualidade.Domain;

// Conhecimento persistido por ficha. O original não integra a projeção convencional.
// O grau zero convencional é um truque; a criação original não tem grau convencional.
public sealed record VoxOriginal(Guid CreatorId, DefinitionPin Definition, string MasteryId, string ResearchEvidence);
public sealed record VoxKnowledge(DefinitionPin[] Learned, VoxOriginal? Original = null);
public sealed record VoxLearningView(int Slots, DefinitionPin[] Learned,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    bool? MasterBonusAvailable = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxOriginal? Original = null);

// Progresso reservado: a duração real é aferida pelo mestre, não pelo relógio da campanha.
public sealed record VoxRecitation(string Id, Guid CasterId, DefinitionPin Definition, string ScopeId, string EncounterId,
    int FirstRound, int LastCommittedRound, int CommittedActions, Guid[] Targets, string? Space, string? Parameters,
    VoxRecitationClock? Clock = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool UseMovement = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool UseMasterBonus = false,
    // A ação bônus veio de um talento, e não do uso do Mestre de Vox.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool TalentBonus = false);
public sealed record VoxRecitationClock(decimal ElapsedSeconds, DateTimeOffset? RunningSince = null);
public sealed record VoxRecitationTrace(decimal ElapsedSeconds, int CommittedActions, bool Known, bool Amplified,
    int MasteryRank, int ExtraDice, decimal AccuracyBonus, decimal MagnitudeMultiplier,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool UseMovement = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool UseMasterBonus = false);

// Aferição e janela ficcional declaradas pelo mestre, não pelo relógio de turno.
public sealed record VoxReactionRequest(string WindowId, decimal? ElapsedSeconds = null, decimal? WindowSeconds = null, bool? Correct = null);

// Registro reservado da cura convencional, fixado na conclusão da conjuração.
public sealed record VoxHealingCast(decimal Intelligence, int MasteryRank, int ExtraDice, decimal MagnitudeMultiplier,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool Area = false);
public sealed record VoxAreaHealingTarget(Guid TargetId, string[] ParcelIds);
public sealed record VoxHealingReceipt(int Order, Guid TargetId, int[] Rolls, decimal Magnitude, decimal HpRestored);

// Resolução ofensiva convencional; valores do conjurador fixados no cast. Área arbitrada pelo GM usa um lote atômico.
public sealed record VoxDamageCast(decimal Intelligence, int ExtraDice, decimal MagnitudeMultiplier, decimal AccuracyBonus,
    ResolutionKind Resolution, AttributeKind? SaveAttribute, string EncounterId, int Round, bool ExtraTurn, int Level, long TurnSequence,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool Area = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool HalfDamageOnSave = false);
public sealed record VoxAreaSave(Guid TargetId, int Natural);
public sealed record VoxAreaExclusion(Guid TargetId, string Reason);
public sealed record VoxDamageReceipt(int Order, Guid TargetId, int Natural, decimal Total, decimal Difficulty, bool Hit, bool Critical,
    int[] Rolls, decimal Magnitude, DamageResolution? Damage, decimal HpLost,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool Partial = false);

// Recibo de integridade de uma cópia física, não de Relíquia.
public sealed record VoxIntegrityReceipt(int Order, string ItemId, Guid OwnerId, bool Repair, int[] Rolls,
    decimal Magnitude, decimal Before, decimal After);

// Condição convencional de duração finita, resistência binária por alvo.
public sealed record VoxConditionSpec(string DefinitionId, int Remaining, TickUnit Unit = TickUnit.TargetTurn,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool Remove = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int? BleedingGrade = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxPeriodicDamageSpec? PeriodicDamage = null);
public sealed record VoxPeriodicDamageSpec(DiceTerm Dice, DamageType Type);
public sealed record VoxPeriodicCast(decimal Intelligence, int ExtraDice, decimal MagnitudeMultiplier);
public sealed record VoxConditionCast(decimal Difficulty, AttributeKind? Attribute, string EncounterId, int Round, bool ExtraTurn, long TurnSequence,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool Area = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxPeriodicCast? PeriodicDamage = null);
public sealed record VoxConditionReceipt(int Order, Guid TargetId, int Natural, decimal Total, decimal Difficulty,
    bool Resisted, bool Applied, string DefinitionId, string? ConditionId,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool Removal = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int[]? PeriodicRolls = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    decimal? PeriodicMagnitude = null);
