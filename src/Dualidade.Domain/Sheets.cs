namespace Dualidade.Domain;

public enum AttributeKind { Strength, Speed, Constitution, Precision, Intelligence, Will }
public enum ModifierLayer { Permanent, Temporary }
public enum ModifierOperation { Add, Multiply, Override }
public enum CharacterClass { Martial, Supernatural }
public enum SheetAction
{
    Initialize, EditProfile, Configure, Allocate, AddModifier, ExpireModifier, GrantExperience,
    BuyMastery, GrantMastery, AcquireTalent, FinishAllocation, SetAllocationLock, SetResourceSnapshot, AdvanceLevel, RecordRacialIdentity, RecordAscensionUsage, AcquireAvatar, AdvanceHybridStage, RecordInactiveAscension, SetDisclosure, InitializeVoxKnowledge, LearnVox, ReviseVoxKnowledge, RegisterVoxOriginal, ReviseVoxOriginal, AdministrativeRebalance, SetSurvival, AwardLearning, RecordRacialKnowledge
}
public enum SurvivalCategory { Player, Boss, ImportantNpc, ExceptionalWill, Miniboss, CommonNpc }
// Sem categoria, vale a leitura automática; Override é a exceção individual do mestre, nos dois sentidos.
public sealed record SurvivalPolicy(SurvivalCategory? Category = null, bool? Override = null);
public sealed record AttributeAllocation(AttributeKind Kind, decimal NaturalValue, int NaturalBudgetCost, int InvestedPoints);
public sealed record AttributeInvestment(AttributeKind Kind, int InvestedPoints);
public sealed record SkillInvestment(string Id, int Points);
public sealed record AttributeModifier(string Id, AttributeKind Attribute, ModifierLayer Layer, ModifierOperation Operation,
    decimal Value, int Priority = 0, bool Active = true);
public sealed record AttributeDerived(AttributeKind Kind, decimal Base, decimal Effective, decimal Modifier, bool Available = true);
public sealed record SkillAllocation(string Id, int Points, int ExternalBonus = 0);
// Experience is the archived integer XP from before percentage learning. Nothing earns, converts or resets it.
// LearningPercent is the progress towards the next rank, awarded at the end of a combat or by a GM lesson. It is omitted at zero,
// so older sheets keep the same JSON.
public sealed record MasteryProgress(string GroupId, int Rank, long Experience, int PurchasedPoints = 0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    decimal LearningPercent = 0);
public sealed record MasteryDefinition(string Id, string Name, bool Conventional, bool Shared = true, string Source = "01_REGRAS_NORMATIVAS + 04_CATALOGO_E_IMPORTACAO", bool Public = false);
public enum TalentEffectKind
{
    Manual, AttributeBudgetPotential, StrahlProjection, StrahlConcentratedDamage, StrahlProximity, StrahlDevastation, PassiveDodge, PassiveBlock, PassiveParry, PassiveMovement, StarterDash, StarterFirstTurnMovement, StarterObservation, StarterEloquence, ReviewedContextualCheck, ReviewedDefensiveWear, ReviewedRiposte, ReviewedObstinacy, ReviewedVoxLearningSlots, ReviewedReposeRecovery, ReviewedItinerantRecitation, ReviewedDifficultTerrain, ReviewedFallDamage, ReviewedEnergyFlow, ReviewedMasteryLearning,
    // Mirar e os talentos de atirador. Os números vêm da definição.
    Aim, AimIgnoresPartialCover, AimCriticalMargin, AimByMovement, AimIgnoresHighCover, AimAfterMove, MovingShot,
    // Duelista, defesa, desarmado, distância e mobilidade: gatilhos que o combate reconhece sozinho.
    ExposedCritical, MissOpening, MissOpeningPersists, MissOpeningDie, DefendedOpening, RhythmBreak, ExposedCriticalDie, CounterDie, CounterCritical, DodgeOpening, DodgeGuard, BlockResidual,
    UnarmedAlternation, UnarmedAlternationDie, GroundStrike, FlankAccuracy, ImpulseDie, CoveringFire, StandUpShare, IgnoresDifficultTerrain, BonusDash, BonusDisengage, BonusStance,
    // Golpe Pesado e a modalidade de compromisso total.
    HeavyPenalty, HeavyDamage, HeavySteadyPenalty, CommittedPenalty, CommittedDamage, HeavyWear, HeavyProneDie, HeavyBlockPierce, HeavyImpulse,
    // Energy: custo, sobretaxa, manutenção, vazão e descanso.
    TechniqueSaving, VoxSaving, SurchargeStep, VoxSurchargeStep, UpkeepSaving, VoxUpkeepSaving, SurchargeRelief, SurchargeWaiver, VoxSurchargeWaiver, DoubleLimit,
    MeditationRecovery, SleepRecovery, MeditationRenewal,
    // Ataque adicional no próprio turno: a segunda arma, a nova tentativa e a sequência desarmada.
    OffhandShare, OffhandSameTarget, OffhandOtherTarget, OffhandAfterMiss, OffhandContrast, OffhandCross, OffhandFree, SecondAttempt, ComboStrike, DualGuard,
    // Finta, Desafio e manobras que um golpe abre.
    QuickFeint, FeintBonus, FeintSlip, FeintPierce, FeintUnanswered, FreeFeint, Challenge,
    UnarmedGrapple, UnarmedTrip, HeldTrip, HeavyTrip, HeavyPush, Supremacy, EscapeHardship, HeldStaysDown, ProjectionDamage, ProjectionThrow,
    Sweep, SweepAll, SplitStrike, ImpulseSlip, BlockStands, ParryRecovery,
    // Passo curto depois de atacar, movimento devolvido, Bloqueio reforçado e acerto dos Vox.
    RecoilStep, DanceStep, MovementRecovery, BlockHalving, VoxStrike, VoxRecited,
    // Raciais demoníacos: regeneração, Instinto, Blutspur e Höllenschrei.
    RegenerationLimit, RegenerationSaving, AnatomySaving, FreeRegeneration, InstinctEdge, TrackingReach, RoarDifficulty, TrackedAccuracy,
    // Raciais divinos: Zbrojownia, voo, Przeskok, Bastion, Klatka, Rozbicie, Odbicie, Cisza, Trwanie e Doskonałość.
    ForgeIntegrity, QuickForge, FlightMovement, LeapReach, BastionResistance, CageIntegrity, RuptureBonus, ReflectionSaving, SilenceBonus, SustainedRounds, PerfectionSurcharge, PerfectionAmplification,
    // Defesa própria e do aliado, sobrevivência, e o que um golpe ou empurrão abre.
    EvasiveStep, ReflexRetry, GuardingHelp, AllyBlock, DeathGrace, Indomitable, GiantManeuver, ImpactTrip, TwinOpportunity, SupernaturalRetry,
    // Vigilância e movimento.
    Vigil, VigilStops, VigilBonus, PursuitMovement, JumpReach, NarrowPassage, SafePassage, TargetDance,
    // Aprendizado de maestria.
    LearningNatural, LearningTransfer, LearningFormal, LearningNovice,
    // Testes que se repetem sozinhos, Vox e percepção de Energy.
    MentalRetry, InsightRetry, SocialRetry, IncantationRetry, IncantationGuard, QuickVox, StrikeVox,
    SignatureMemory, FreeAnalysis, SenseBand, MeditationEntry, HiddenShot, MotiveReading, StructureDamage,
    // Rituais: tempo de preparo, custo, erro percebido antes de começar e troca de componente auxiliar.
    RitualPreparation, RitualSaving, RitualFlaws, RitualSubstitution
}
public enum ReviewedCheckContext { EnergyAnalysis, DetectableEnergy, DemonicRitualKnowledge, EvidenceConnection, InsightAgainstDeception, MedicalDiagnosis, FalseIdentity, DirectIntimidation, AreaAttackReflex, PhysicalCondition, FallOrForcedMovement, RitualRecords, MentalCondition, SupernaturalFear, MentalManipulation, MentalConditionRecovery, VoxResearch, MovementAcrobatics, EnergyInterferenceResistance }
public sealed record ReviewedCheckBonus(string TalentId, ReviewedCheckContext Context, string? SkillId, string Label, int Bonus, decimal? SkillTotal);
public sealed record TalentEffect(TalentEffectKind Kind, string Description, decimal? Value = null);
public enum TalentRequirementKind { CharacterClass, LearnedCapability, UnspecifiedCapability }
public sealed record TalentRequirement(TalentRequirementKind Kind, string SourceText, string Source,
    CharacterClass? RequiredClass = null, string? CapabilityName = null);
public sealed record TalentDefinition(string Id, string Name, string Category, int Cost, int MinimumLevel,
    string[] Prerequisites, string Description, string Source, string Version, bool Verified, bool Public, int? MaxUses = null, TalentEffect[]? Effects = null, RechargeKind RestRecharge = RechargeKind.None,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    TalentRequirement[]? TypedPrerequisites = null);
public sealed record TalentExecutorAuthorization(DefinitionPin Definition, string Fingerprint, Guid? ActorId, string Reason);
public sealed record TalentAcquisition(string DefinitionId, string Version, int Cost, decimal? BudgetPotential = null, int? MaxUses = null, int? RemainingUses = null, RechargeKind RestRecharge = RechargeKind.None);
public sealed record SheetProfile(string Titles = "", string Portrait = "", string Biography = "", string ApparentRace = "",
    decimal? Age = null, decimal? HeightMetres = null, decimal? WeightKg = null);
public sealed record ProgressionAccess(bool Innate = false, bool Relic = false, bool OtherSupernatural = false, bool FirstEcho = false, bool Avatar = false);
[Flags]
public enum SheetDisclosure
{
    None = 0, RealRace = 1, Nature = 2, Threat = 4, Avatar = 8, AvatarAspect = 16,
    Potential = 32, EnergyStock = 64, Innate = 128, Relic = 256, OtherSupernatural = 512,
    FirstEcho = 1024, RacialOrigin = 2048, RacialNature = 4096, HybridStage = 8192,
    All = 16383
}
public sealed record SheetSecrets(string RealRace = "", string Nature = "", string Threat = "", string AvatarAspect = "",
    decimal Potential = 1, decimal? EnergyStock = null, ProgressionAccess? Access = null,
    // Escritas uma vez pelo mestre; quem tem o talento de negociação as recebe do sistema.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Motivations = null);
public sealed record SheetState(SheetProfile Profile, SheetSecrets Secrets, int Level, long Experience,
    AttributeAllocation[] Attributes, SkillAllocation[] Skills, MasteryProgress[] Masteries, TalentAcquisition[] Talents,
    AttributeModifier[] Modifiers, decimal? CurrentHp, decimal? CurrentEnergy, bool AllocationPending, bool AllocationLocked,
    string? PendingEncounterOverride = null, SheetHistoryEntry[]? History = null, ResourceState? Resources = null,
    PhysicalPropertyOverlay[]? PropertyOverlays = null, ManagedTechniqueAccess? ManagedAccess = null,
    CharacterClass? HistoricalClass = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    RacialIdentity? RacialIdentity = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    AvatarAcquisition? AvatarAcquisition = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    AscensionUsage? AscensionUsage = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    bool? ConventionalAscensionActive = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    AscensionRoundUse? AscensionRound = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    AcceptanceCapacity[]? AcceptanceCapacities = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    AssimilationHistory? AssimilationHistory = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    ResurgenceUse? Resurgence = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    SheetDisclosure Disclosure = SheetDisclosure.None,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxKnowledge? VoxKnowledge = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool VoxMasterBonusUsed = false,
    // Assinaturas de Energy que a pessoa já identificou e guardou.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] Guid[]? Signatures = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    ImmortalityState? Immortality = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    SurvivalPolicy? Survival = null,
    // Quando começou a cena desta pessoa. Só existe para quem tem talento por cena; sem registro, conta do início do relógio.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] decimal? SceneStartedAt = null,
    // Capacidades raciais aprendidas. As intrínsecas vêm com a natureza e não aparecem aqui.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RacialAbility[]? RacialKnowledge = null);
public sealed record SheetHistoryEntry(Guid CommandId, string Action, int PreviousLevel, int NewLevel, long GrantedExperience, DateTimeOffset At);
public sealed record SheetBudget(int Attributes, int Skills, int Masteries, int Talents);
public sealed record SheetSpent(int Attributes, int Skills, int Masteries, int Talents);
public sealed record SheetPrivateView(SheetSecrets Secrets, AttributeAllocation[] NaturalAllocations, AttributeModifier[] Modifiers,
    CharacterClass? HistoricalClass = null, int? LevelCap = null, bool ClassResolutionRequired = false, long HistoricalExperience = 0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    RacialIdentity? RacialIdentity = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    AvatarAcquisition? AvatarAcquisition = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    AscensionUsage? AscensionUsage = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    bool? ConventionalAscensionActive = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    AscensionRoundUse? AscensionRound = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    AcceptanceCapacity[]? AcceptanceCapacities = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    AssimilationHistory? AssimilationHistory = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    ResurgenceUse? Resurgence = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    SheetDisclosure Disclosure = SheetDisclosure.None,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    ImmortalityState? Immortality = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    SurvivalPolicy? Survival = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    bool? SurvivesAtZero = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    RacialAbility[]? RacialKnowledge = null);
public sealed record SheetView(SheetProfile Profile, int Level, SheetBudget Budget, SheetSpent Spent,
    AttributeDerived[] Attributes, SkillAllocation[] Skills, MasteryProgress[] Masteries, TalentAcquisition[] Talents,
    decimal HpMaximum, decimal? CurrentHp, decimal? CurrentEnergy, bool AllocationPending, bool AllocationLocked,
    bool CanEnterEncounter, string[] PendingRules, SheetHistoryEntry[] History, AttributeInvestment[] Investments, SheetPrivateView? Private, ResourceView? Resources = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    Dictionary<string, object?>? Disclosed = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxLearningView? Vox = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    Dictionary<string, int>? TalentSkillBonuses = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    ReviewedCheckBonus[]? ContextualTalentBonuses = null);
// Base de um aprendizado fora do combate, para a maestria escolhida. Os fatores e os talentos entram sozinhos.
public sealed record LearningLesson(decimal PercentagePoints, bool Formal);
public sealed record SheetChange(SheetAction Action, SheetProfile? Profile = null, SheetSecrets? Secrets = null,
    AttributeAllocation[]? Attributes = null, SkillAllocation[]? Skills = null, AttributeModifier? Modifier = null,
    string? ModifierId = null, long LevelExperience = 0, long MasteryExperience = 0, string[]? RelevantMasteries = null,
    string? MasteryId = null, int Rank = 0, string? TalentId = null, string? Reason = null, bool Locked = false,
    decimal? CurrentHp = null, decimal? CurrentEnergy = null, AttributeInvestment[]? Investments = null, SkillInvestment[]? SkillPoints = null,
    CharacterClass? HistoricalClass = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    RacialIdentity? RacialIdentity = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    AscensionUsage? AscensionUsage = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? AvatarMoment = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    HybridStage? TargetHybridStage = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    AcceptanceCapacity[]? AcceptanceCapacities = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    SheetDisclosure? Disclosure = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    DefinitionPin? VoxDefinition = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    SurvivalPolicy? Survival = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] LearningLesson? Lesson = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RacialAbility[]? RacialKnowledge = null,
    // Rebalanceamento administrativo: as listas completas do que é comprado depois da troca. Aprendido, treinado e concedido ficam fora delas.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] MasteryInvestment[]? MasteryInvestments = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] DefinitionPin[]? TalentInvestments = null);
public sealed record MasteryInvestment(string Id, int PurchasedPoints);
