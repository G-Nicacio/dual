namespace Dualidade.Domain;

public enum EnergyCategory { Conventional, Vox, Strahl, Relic }
public enum EnergyOrigin { Own, Ambient }
public enum ActivityKind { Combat, Everyday, Repose, Meditation, Sleep, Watch }
public enum RestEligibility { Undecided, None, Short, Long }
// Cena: termina no fim do combate, num descanso ou depois de 1 hora de jogo (decisão do CEO de 27/12/2026).
public enum RechargeKind { None, Short, Long, Scene }
public enum CounterReset { Maximum, Zero }
public enum LifeState { Unrecorded, Alive, Dying, Dead }
public enum HealthParcelKind { Conventional, Solar, Cursed, Other, VitalCost }
[Flags] public enum HealingRestriction { None = 0, NoRegeneration = 1, NoCure = 2, MasterDecision = 4 }
public enum HealingMethod { Cure, Regeneration }
public enum HealthAction { Initialize, Damage, Heal, RegisterPriorWound, ReconcileLedger, MarkDead, RecordInjury, BeginTrwanie, EndTrwanie, ClassifyRegeneration }
public enum TimedEffectKind { Maintenance, ModifierExpiry, Decision, PropertyExpiry, ManifestationExpiry }
public enum RestStatus { Active, Paused, Completed, Cancelled }
public enum ResourceAction
{
    Initialize, Configure, Pay, AllocatePassive, OpenPassiveWindow, ClosePassiveWindow,
    Health, RegisterTimedEffect, CancelTimedEffect, AdvanceTime, Rest, ContinueRest, CancelRest, ResolveDecision, ApproveRestUses, SetBalance, ResolveOverloads, SetSolarExposure, PrepareEnergy
}
public sealed record EnergyPolicy(string Id, string Name, string Version, EnergyCategory Category, decimal ReferenceCost,
    bool KnownToController = false, EnergyOrigin Origin = EnergyOrigin.Own, decimal? ControlOverride = null,
    bool SurchargeApplies = true, bool Maintenance = false, bool IgnoreLimit = false, bool VitalPayment = false,
    bool EcoEligible = false, bool AmbientApproved = false, string Source = "", string? ManifestationId = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] Position3? AmbientPosition = null);
public sealed record ManifestationOverload(string ManifestationId, int Accumulations = 0, bool UsedThisRound = false);
public sealed record EnergyPolicyBinding(string PolicyId, string ManifestationId);
// Histórico privado de definições efetivamente observadas; não representa autorização de uso.
public sealed record EnergyPolicyRevision(Guid CharacterId, EnergyPolicy Policy, long EarliestKnownAtRevision);
// Identidade conhecida mesmo quando a definição histórica não pode mais ser reconstruída.
public sealed record EnergyPolicyIdentityBinding(Guid CharacterId, string PolicyId, string ManifestationId);
public sealed record PassiveAllocation(AttributeKind Attribute, decimal Amount);
public sealed record RestUseCounter(string Id, string Name, int Value, int Maximum, RechargeKind Recharge,
    CounterReset Reset = CounterReset.Maximum, bool KnownToController = false);
// Proveniência reservada produzida pelo motor; ausência não prova origem convencional.
public enum DamageSourceNature { Unspecified, Divine, Demonic }
public sealed record DamageComponentSource(Guid? CharacterId = null, string? InstanceId = null,
    string? DefinitionId = null, string? DefinitionVersion = null, DamageSourceNature Nature = DamageSourceNature.Unspecified, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RecoveryOrigin? Recovery = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] Guid? ReflectorId = null);
public sealed record ImpactParcelTrace(string ImpactId, DamageType? Type = null, bool? Direct = null, DamageComponentSource? Source = null);
public sealed record HealthParcel(string Id, HealthParcelKind Kind, string Origin, decimal Applied, decimal Remaining,
    HealingRestriction Restrictions, decimal GameTime,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ImpactParcelTrace? Impact = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RecoveryOrigin? Recovery = null);
public sealed record InjuryRecord(string Id, string Region, string Condition, bool Neurological = false, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RegenerationInjury? Regeneration = null);
public sealed record DeferredAnatomy(string RegionId, int Severity, bool Aimed, decimal MaximumAtImpact);
public sealed record DeferredHealthComponent(string Id, HealthParcelKind Kind, string Origin, decimal Amount,
    HealingRestriction Restrictions, DamageType? Type = null, bool? Direct = null, DamageComponentSource? Source = null);
public sealed record DeferredHealthImpact(string Id, decimal At, DeferredHealthComponent[] Components, bool Critical = false, DeferredAnatomy[]? Anatomy = null);
public sealed record MaximumReductionSource(string Id, AttributeModifier? Modifier = null, PhysicalPropertyOverlay? Property = null,
    AttributeAllocation? Constitution = null, AttributeAllocation? PreviousConstitution = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] AutomaticConstitution? Automatic = null);
// Quanto de CON vinha das peças e dos implantes ao entrar na Trwanie e quanto restava ao encerrar.
public sealed record AutomaticConstitution(decimal Entry, decimal Settled);
public sealed record MaximumNeutralization(string SettlementId, decimal At, decimal Amount, MaximumReductionSource Source, bool Released = false);
public sealed record TrwanieState(decimal FrozenHp, decimal? StartedAt, string Source, DeferredHealthImpact[] Impacts,
    MaximumReductionSource[]? MaximumSourcesAtEntry = null, int? MasteryRank = null);
public sealed record TrwanieSettlement(string Id, decimal At, decimal FrozenHp, decimal Total, decimal Applied, decimal Overkill,
    decimal Maximum, DeferredHealthImpact[] Impacts, bool AttributionPending, HealthParcel[]? PriorParcels = null, decimal PriorUnattributedDeficit = 0,
    // A Auréola quebrou com Trwanie ativo: a dívida ficou registrada, mas nunca foi cobrada.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Discarded = false);
public sealed record HealthState(LifeState Life = LifeState.Unrecorded, decimal LastMaximum = 0, decimal UnattributedDeficit = 0,
    bool RequiresArbitration = false, bool Frozen = false, int DeathFailures = 0, HealthParcel[]? Parcels = null, InjuryRecord[]? Injuries = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] TrwanieState? Trwanie = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] TrwanieSettlement[]? TrwanieSettlements = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] MaximumNeutralization[]? MaximumNeutralizations = null,
    // Só durante o comando: o placar do encontro absorve e limpa antes de gravar.
    [property: System.Text.Json.Serialization.JsonIgnore] VitalFact[]? Journal = null);
// Estado da própria técnica inata, separado dos vínculos de Relíquias.
public sealed record ImpositionAttemptRecord(Guid CommandId, decimal At, int Attempt, int RiskPercent, int? Percentile, bool Injured, decimal EnergyPaid);
public sealed record ImpositionState(int Attempts = 0, string? ActiveInstanceId = null,
    decimal? ActiveCooldownRounds = null, decimal? CooldownUntil = null, string? InjuryId = null,
    ImpositionAttemptRecord? LastAttempt = null);
public sealed record ResourceState(decimal? ControlOverride = null, decimal LimitAdjustment = 0, bool VitalPaymentEligible = false,
    int Overload = 0, bool PaidThisRound = false, bool ActedThisRound = false, decimal RecoveryRemainder = 0,
    decimal? PassiveWindowRound = null, PassiveAllocation[]? Passive = null, EnergyPolicy[]? Policies = null,
    RestUseCounter[]? Counters = null, HealthState? Health = null, ManifestationOverload[]? ManifestationOverloads = null,
    EnergyPolicyBinding[]? PolicyBindings = null, int? ControlLevel = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RacialEffectsState? RacialEffects = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RegenerationState? Regeneration = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ImpositionState? Imposition = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RacialArsenalState? Arsenal = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] AmbientIsolation[]? AmbientIsolation = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] EnergyPreparation? Prepared = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] EnergyRhythm? Rhythm = null);
// Talento escolhido antes do uso. Só é gasto quando o uso realmente aproveita o efeito.
// Fica preso à aquisição e à revisão escolhidas: outro talento com o mesmo efeito não a sustenta nem paga por ela.
public sealed record EnergyPreparation(TalentEffectKind Effect, string TalentId, string Version);
// A última manifestação paga, para quem alterna. Só existe em quem tem o talento.
// OwnTurn: em combate, o alívio só volta quando começa outro turno da própria pessoa, normal ou extra.
public sealed record EnergyRhythm(string Last, decimal? ReliefRound = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool OwnTurn = false);
// Descontos dos talentos autorizados, já resolvidos. Duas fontes para o mesmo custo não somam.
public sealed record EnergySavings(decimal Technique = 0, decimal Vox = 0, decimal? Step = null, decimal? VoxStep = null, decimal Upkeep = 0, decimal VoxUpkeep = 0,
    int Relief = 0, string InnateIds = "");
public sealed record EnergyDerived(decimal Stock, decimal Protected, decimal Reserve, decimal Limit, decimal Control, decimal PassivePool, decimal CapabilityCostMultiplier = 1,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] EnergySavings? Savings = null);
public sealed record EnergyUseOutcome(SheetState Sheet, decimal OwnCost, decimal AmbientCost, decimal VitalCost);
public sealed record HealthCommand(HealthAction Action, decimal Amount = 0, HealthParcelKind Kind = HealthParcelKind.Conventional,
    string Origin = "", HealingRestriction Restrictions = HealingRestriction.None, HealingMethod Method = HealingMethod.Cure,
    string[]? ParcelIds = null, decimal[]? Allocations = null, decimal? InitialHp = null,
    decimal? UnattributedDeficit = null, InjuryRecord? Injury = null, bool Critical = false, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RecoveryOrigin? Recovery = null)
{
    // Só o motor marca: capacidade com prioridade própria, como a drenagem de Strahl e o Carmim. Um pedido de fora nunca chega com isto.
    [System.Text.Json.Serialization.JsonIgnore] public bool OwnAllocation { get; init; }
}
public sealed record TimedResourceEffect(string Id, Guid CharacterId, TimedEffectKind Kind, decimal? ExpiresAt,
    decimal? NextMaintenanceAt = null, decimal IntervalSeconds = 10, string? PolicyId = null, string? ModifierId = null,
    bool Dangerous = false, string Source = "", EnergyPolicy? PinnedPolicy = null, string? PropertyId = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? ManifestationInstanceId = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] EnergyPolicy[]? MaintenanceGroup = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? RacialInstanceId = null);
public sealed record ActivityInterval(decimal StartOffset, decimal EndOffset, ActivityKind Activity, ActivityKind? WatchAs = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Renewed = false);
public sealed record RestParticipantPlan(Guid CharacterId, ActivityInterval[] Activities, decimal RecoveryMultiplier = 1,
    RestEligibility Eligibility = RestEligibility.Undecided, bool Interrupted = false, string Conditions = "",
    string Food = "", string Accommodation = "", string ApprovalReason = "",
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Renewal = false);
public sealed record RestRequest(decimal DurationSeconds, RestParticipantPlan[] Participants);
public sealed record RestApproval(Guid CharacterId, RestEligibility Eligibility, string Reason);
public sealed record RestUseResult(string Id, string Name, int? Before, int? After, bool KnownToController);
public sealed record RestParticipantResult(Guid CharacterId, decimal BeforeEnergy, decimal AfterEnergy, decimal? BeforeHp,
    decimal? AfterHp, bool UsesPending, bool UsesDecided, RestUseResult[]? Uses = null);
public sealed record RestRecord(Guid Id, decimal Start, decimal TargetEnd, RestStatus Status, RestParticipantPlan[] Plans,
    RestParticipantResult[] Results);
public sealed record PendingTimeDecision(string EffectId, Guid CharacterId, decimal At, string Reason);
public sealed record CampaignTimeline(decimal Seconds = 0, TimedResourceEffect[]? Effects = null,
    PendingTimeDecision? Decision = null, RestRecord[]? Rests = null, Guid? ActiveRestId = null);
public sealed record ResourceChange(ResourceAction Action, ResourceState? Configuration = null, string[]? PolicyIds = null,
    bool Simultaneous = false, PassiveAllocation[]? Passive = null, HealthCommand? Health = null,
    TimedResourceEffect? Effect = null, string? EffectId = null, decimal Seconds = 0, RestRequest? Rest = null,
    Guid? RestId = null, RestApproval[]? Approvals = null, bool Approve = false, string? Reason = null, decimal? Balance = null,
    ManifestationOverload[]? Overloads = null, SolarExposure? Exposure = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] TalentEffectKind? Prepare = null);
public sealed record EnergyPolicyView(string Id, string Name, decimal ReferenceCost, bool Maintenance, string? ManifestationId = null,
    int? Overload = null, decimal? EffectiveCost = null);
public sealed record ResourcePrivateView(decimal Stock, decimal Protected, HealthState Health, EnergyPolicy[] Policies,
    decimal? ControlOverride = null, decimal LimitAdjustment = 0, bool VitalPaymentEligible = false,
    ManifestationOverload[]? ManifestationOverloads = null, bool OverloadResolutionRequired = false,
    int LegacyOverload = 0, bool LegacyPaidThisRound = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RacialEffectsState? RacialEffects = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ImpositionState? Imposition = null);
public sealed record ResourceView(decimal Reserve, decimal Limit, decimal Control, int Overload, decimal Balance,
    PassiveAllocation[] Passive, decimal PassivePool, bool PassiveWindowOpen, LifeState Life, EnergyPolicyView[] Policies,
    RestUseCounter[] Counters, ResourcePrivateView? Private, int? ControlLevel = null, bool ControlResolutionRequired = false,
    bool Frozen = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] TalentEffectKind? Prepared = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] EnergyPreparationView[]? Preparations = null);
public sealed record EnergyPreparationView(TalentEffectKind Effect, string TalentId, int? RemainingUses);
public sealed record RestResultView(Guid RestId, decimal Start, decimal TargetEnd, RestStatus Status, RestParticipantResult[] Results);
public sealed record TimelinePrivateView(TimedResourceEffect[] Effects, PendingTimeDecision? Decision, RestRecord[] Rests);
public sealed record TimelineView(decimal Seconds, RestResultView[] Rests, TimelinePrivateView? Private);
