namespace Dualidade.Domain;

public enum AssetVisibility { MasterOnly, Controller, Campaign }
public enum ItemKind { Weapon, Shield, Armor, Consumable, Ammunition, Tool, Accessory }
public enum EntityKind { Character, Item, Relic, Construction, Manifestation, Scenery }
public enum PropertyType { Number, Text, Boolean }
public enum PropertyBinding { Independent, Strength, Speed, Constitution, Precision, Intelligence, Will, Weight, Integrity }
public enum EraseBehavior { Unavailable, DefaultValue, Manual }
public enum ManifestationCategory { Vox, VoxZero, Racial, DemonicArt, Innate, Relic, Expansion, Release, Special }
public enum ActivationKind { Active, Passive, Automatic }
public enum ResolutionKind { Manual, Attack, Save, Contest, Automatic }
public enum EffectOperation { Manual, Damage, Heal, Energy, Condition, Anatomy, Property, Movement, Entity, Access, Integrity, SealCapability }
public enum InstanceStatus { Active, Ended }
public enum AssetAction
{
    ImportCatalog, SaveSoul, SaveTechnique, AssignTechnique, SaveRelic, BindRelic, EndBond, SetConsent,
    Retake, CreateItem, MoveItem, WearItem, RepairItem, ConsumeItem, SaveEntity, RegisterProperty, ChangeProperty,
    RestoreProperty, StartScope, EndScope, RecordManifestation, EndManifestation, RecordConquest, SetRelease, ApplyManifestationEffect, SeparateEquipment, ResolveManifestationImmediate, RecordScheduledManifestation, CastKnownVox, BeginVoxRecitation, ResolveVoxRecitation, CancelVoxRecitation, StartVoxRecitationClock, PauseVoxRecitationClock, CastReactiveVox, CastOriginalVox, ReleaseCapabilitySeal, RevealRelicManifestation, ActivateRelicRelease, EndRelicRelease, ActivateImposition, RecordBloodSample, SaveTechniqueReading, ReloadItem
}
public enum PropertyAction { Erase, Write, EraseAndWrite }
public sealed record DiceTerm(int Count, int Sides);
public sealed record WeaponDefinition(string Family, DiceTerm[] Dice, AttributeKind[] AllowedAttributes, decimal ReachMetres,
    int Hands, string Requirements = "", string Effects = "");
public sealed record DefenseDefinition(string Category, decimal PassiveBonus, decimal BlockBonus, decimal ParryBonus,
    decimal MitigationFraction, string Restrictions = "");
public sealed record ItemModel(string Id, string Version, string Name, ItemKind Kind, string Source, bool Verified = false,
    AssetVisibility Visibility = AssetVisibility.MasterOnly, decimal? WeightKg = null, decimal? Price = null,
    decimal MaximumIntegrity = 0, int Rarity = 0, WeaponDefinition? Weapon = null, DefenseDefinition? Defense = null,
    string Interaction = "", string Description = "",
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ItemMechanics? Mechanics = null,
    // Um perk por peça, da mesma raridade, fixado na criação do modelo.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] DefinitionPin? Perk = null,
    // Só raro, épico e lendário: o atributo que a raridade desta peça aumenta. A parte e o teto são da raridade, não do modelo.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] EquipmentAttribute? Attribute = null);
// Place é o lugar do corpo que a peça disputa, e Limit quantas cabem nele, como dez anéis nos dedos.
public sealed record EquipmentAttribute(AttributeKind Kind, string? Place = null, int Limit = 1);
public sealed record ItemInstance(string Id, string ModelId, string ModelVersion, string Name, Guid OwnerCharacterId,
    string Position, string? Slot, decimal Integrity, int Quantity = 1, int Ammunition = 0, decimal? WeightKg = null,
    string[]? History = null, PhysicalPropertyOverlay[]? Overlays = null, bool? Destroyed = null,
    // O perk de uso único desta cópia já foi gasto. Só uma reparação de metade da integridade o devolve; trocar de dono não.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool PerkSpent = false,
    // Que munição está no carregador, quando ela é especial.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] DefinitionPin? Loaded = null);
public sealed record SoulRecord(string Id, string Name, Guid? CharacterId = null, bool FrederickException = false);
public sealed record Technique(string Id, string Name, string Concept, string Description, string Limitations,
    bool FormerlyOwnedByFrederick = false, AssetVisibility Visibility = AssetVisibility.MasterOnly, bool Sealed = false);
// D09-105: avaliação qualitativa do mestre para uma técnica particular. Fica à parte da técnica e de qualquer efeito, e nenhum motor a lê.
// Eixo ausente é não avaliado, nunca zero.
public enum TechniqueReadingAxis { Attack, Endurance, Energy, Mobility, Skills }
public enum TechniqueReadingLevel { None, Little, Much, Central }
public sealed record TechniqueReadingEntry([property: System.Text.Json.Serialization.JsonRequired] TechniqueReadingAxis Axis, [property: System.Text.Json.Serialization.JsonRequired] TechniqueReadingLevel Level,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Note = null);
public sealed record TechniqueReading(string TechniqueId, string Source, TechniqueReadingEntry[] Axes);
public sealed record TechniqueOwnership(string TechniqueId, string SoulId);
public sealed record Relic(string Id, string Name, string OriginalSoulId, string Personality, string History, string InnerWorld,
    string Form, decimal Integrity, decimal MaximumIntegrity, string NarrativeReserve = "", AssetVisibility Visibility = AssetVisibility.MasterOnly,
    PhysicalPropertyOverlay[]? Overlays = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ReleaseIncompatibility? ReleaseConstraint = null);
public sealed record ReleaseIncompatibility(string GroupId, string Source);
public sealed record RelicManifestationLearning(string DefinitionId, string DefinitionVersion, string? TechniqueId, string InstanceId);
public sealed record RelicManifestationRevelation(string DefinitionId, string DefinitionVersion, string? TechniqueId, Guid CommandId, decimal At);
public sealed record RelicBond(string Id, string RelicId, Guid BearerId, decimal Start, decimal? End, string PersonalizedForm,
    string[] ManifestationIds, bool Consent, bool Release = false, string Notes = "", RelicManifestationLearning[]? LearnedManifestations = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    RelicManifestationRevelation[]? Revelations = null);
public sealed record GenericEntity(string Id, string Name, EntityKind Kind, Guid? ControllerCharacterId = null,
    AssetVisibility Visibility = AssetVisibility.MasterOnly);
public sealed record PropertyValue(decimal? Number = null, string? Text = null, bool? Boolean = null);
public sealed record PropertyDefinition(string Key, string Version, string Name, PropertyType Type, string Unit,
    EntityKind[] AppliesTo, EraseBehavior OnErase, string Source, decimal? Minimum = null, decimal? Maximum = null,
    PropertyValue? DefaultValue = null, string[]? AllowedText = null, AssetVisibility Visibility = AssetVisibility.MasterOnly);
public sealed record EntityProperty(string Id, string EntityId, EntityKind EntityKind, string DefinitionKey, string DefinitionVersion,
    PropertyBinding Binding = PropertyBinding.Independent, PropertyValue? Value = null, PropertyValue? Written = null,
    bool Erased = false, decimal? ExpiresAt = null, AssetVisibility Visibility = AssetVisibility.MasterOnly,
    bool ManualConsequence = false);
// Overlay é a única escrita temporária; o campo original e seus investimentos/modificadores permanecem na origem.
public sealed record PhysicalPropertyOverlay(string PropertyId, PropertyBinding Binding, bool Unavailable = false, decimal? WrittenValue = null);
public sealed record ManagedTechniqueAccess(bool Innate, bool Relic);
public sealed record ManifestationOrigin(EntityKind EntityKind, string? TechniqueId = null, string? RelicId = null, string? SourceId = null);
public sealed record ManifestationAccess(string[] Requirements, bool RequiresKnowledge = true, string? MasteryId = null,
    bool Eligible = false, bool Known = false, bool RequiresRelease = false);
public sealed record ManifestationActivation(ActivationKind Kind, string ActionCost = "manual", string Trigger = "",
    string Recitation = "", string Interruption = "", string FailurePolicy = "manual");
public enum StrahlVariantKind { Vernichtungsstrahl, Lebensraubstrahl }
public enum StrahlSalvoKind { Salvenstrahl, Splitterstrahl }
public sealed record ManifestationTargeting(string Targets = "manual", decimal? RangeMetres = null, string Area = "",
    bool LineOfSight = false, bool LineOfEffect = false, ResolutionKind Resolution = ResolutionKind.Manual,
    AttributeKind? Attribute = null, decimal? Difficulty = null, string Defense = "",
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool VoxHalfDamageOnSave = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool VoxSharedSave = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    StrahlSalvoKind? StrahlSalvo = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    StrahlVariantKind? StrahlVariant = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool Hartowanie = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Trwanie = false, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Regeneration = false, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RacialCapabilitySpec? Racial = null);
public sealed record ManifestationDuration(decimal? Seconds = null, string Unit = "seconds", string Tick = "",
    string Termination = "manual", string Stacking = "manual", bool SurvivesAccessLoss = false, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? RequiresConcentration = null);
// Identidade estável de uma capacidade, não de toda a Técnica ou Relíquia.
public sealed record CapabilitySealSpec(Guid CharacterId, string DefinitionId, decimal? DurationSeconds = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? DestructionAnchorItemId = null);
public sealed record CapabilitySeal(string Id, Guid CharacterId, string DefinitionId, string SourceInstanceId,
    int EffectOrder, decimal Start, decimal? ExpiresAt, decimal? ReleasedAt = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? DestructionAnchorItemId = null);
public sealed record TargetPropertySelector(string DefinitionKey, string DefinitionVersion);
public sealed record StructuredEffect(int Order, EffectOperation Operation, string OnResult, string Description,
    decimal? Amount = null, string? ReferenceId = null, HealthParcelKind? DamageKind = null,
    HealingRestriction Restrictions = HealingRestriction.None, HealingMethod HealingMethod = HealingMethod.Cure,
    PropertyAction? PropertyAction = null, PropertyValue? PropertyValue = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    decimal? PropertyDurationSeconds = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    CapabilitySealSpec? CapabilitySeal = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    TargetPropertySelector? TargetProperty = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    DiceTerm? VoxDice = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    DamageType? VoxDamageType = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    bool? VoxIntegrityRepair = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxConditionSpec? VoxCondition = null);
public sealed record ManifestationDefinition(string Id, string Version, string Name, string PublicDescription, string Mechanics,
    ManifestationCategory Category, ManifestationOrigin Origin, ManifestationAccess Access, ManifestationActivation Activation,
    ManifestationTargeting Targeting, ManifestationDuration Duration, StructuredEffect[] Effects, string Source,
    bool Verified = false, bool ManualOnly = true, AssetVisibility Visibility = AssetVisibility.MasterOnly,
    string[]? EnergyPolicyIds = null, string[]? MaintenancePolicyIds = null, int? MaximumUses = null, decimal? CooldownSeconds = null,
    string ResourceCosts = "", string Presentation = "", string? InheritsId = null, string? InheritsVersion = null, string[]? ExplicitOverrides = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int? VoxGrade = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    Guid? VoxOriginalCreatorId = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] TechniqueAmplificationParameter[]? AmplifiableParameters = null);
public sealed record DefinitionPin(string Id, string Version);
public sealed record CatalogScope(string Id, decimal Start, decimal? End, DefinitionPin[] Pins);
// Evidência reservada da ativação efetivamente resolvida pelo servidor. Não é autorização de uso.
public sealed record ManifestationActivationTrace(Guid CampaignId, long BaseRevision, Guid CommandId, string ScopeId,
    string RuleVersion, ManifestationOrigin Origin, string? ValidatedBondId, string DefinitionFingerprint,
    EnergyPolicy[] PaymentPolicies, int FingerprintVersion = 1);
// Agenda explícita de um adaptador autorizado; não inferida de texto livre.
public sealed record ManifestationSchedule(string EffectId, decimal? ExpiresAt, decimal? FirstMaintenanceAt,
    decimal? IntervalSeconds, EnergyPolicy? MaintenancePolicy, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] EnergyPolicy[]? MaintenanceGroup = null);
public sealed record ManifestationInstance(string Id, string DefinitionId, string DefinitionVersion, Guid CasterId,
    string? BondId, Guid[] Targets, string Space, string Parameters, decimal OwnCostPaid, decimal AmbientCostPaid,
    decimal VitalCostPaid, decimal Start, decimal? End, InstanceStatus Status, string[] Dependencies, StructuredEffect[] Effects,
    string DefinitionSource, string Arbitration, int[]? AppliedEffectOrders = null, string ResolutionOutcome = "manual", ManifestationActivationTrace? ActivationTrace = null, ManifestationSchedule? Schedule = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ImmediateEffectTarget[]? ImmediateTargets = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxRecitationTrace? Recitation = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxReactionRequest? VoxReaction = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int? VoxOriginalMasteryRank = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool VoxOriginalPassive = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxHealingCast? VoxHealing = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxHealingReceipt? VoxHealingResult = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxDamageCast? VoxDamage = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxDamageReceipt? VoxDamageResult = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxHealingCast? VoxIntegrity = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxIntegrityReceipt? VoxIntegrityResult = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxConditionCast? VoxCondition = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxConditionReceipt? VoxConditionResult = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxDamageReceipt[]? VoxAreaDamageResults = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxHealingReceipt[]? VoxAreaHealingResults = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxConditionReceipt[]? VoxAreaConditionResults = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxAreaExclusion[]? VoxAreaExclusions = null);
public sealed record ConqueredProperty(string Id, string SoulId, string PropertyId, string AuthorizedException, decimal At);
public sealed record OwnershipTransfer(string TechniqueId, string? PreviousSoulId, string NewSoulId);
public sealed record ArbitrationEvidence(string Source, string Revision, string Consequence, string Lifecycle, string Reversal);
public sealed record AssetHistory(Guid CommandId, string Action, string EntityId, decimal At, string Reason, OwnershipTransfer? Transfer = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ArbitrationEvidence? Arbitration = null);
public sealed record AssetCatalog(ItemModel[]? Items = null, ManifestationDefinition[]? Manifestations = null, PropertyDefinition[]? Properties = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] PerkDefinition[]? Perks = null);
// Referências históricas de origem não são fontes ativas, ownership ou permissões.
public sealed record CatalogTechniqueOrigin(string Id);
public sealed record CatalogSoulOrigin(string Id, bool? FrederickException);
public sealed record CatalogRelicOrigin(string Id, string? OriginalSoulId, decimal? MaximumIntegrity);
public sealed record AssetCatalogOrigins(CatalogTechniqueOrigin[]? Techniques = null, CatalogSoulOrigin[]? Souls = null,
    CatalogRelicOrigin[]? Relics = null);
public sealed record AssetState(AssetCatalog? Catalog = null, SoulRecord[]? Souls = null, Technique[]? Techniques = null,
    TechniqueOwnership[]? Ownership = null, Relic[]? Relics = null, RelicBond[]? Bonds = null, ItemInstance[]? Items = null,
    GenericEntity[]? Entities = null, EntityProperty[]? Properties = null, ManifestationInstance[]? Instances = null,
    CatalogScope[]? Scopes = null, ConqueredProperty[]? Conquests = null, AssetHistory[]? History = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxRecitation[]? Recitations = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    CapabilitySeal[]? CapabilitySeals = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    BloodSampleEvidence[]? BloodSamples = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    AssetCatalogOrigins? CatalogOrigins = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    TechniqueReading[]? TechniqueReadings = null);
public sealed record ImmediateEffectTarget(int Order, Guid CharacterId);
// Entrada de arbitragem explícita; custo, expiração e vínculo são resolvidos pelo servidor.
public sealed record ManifestationScheduleRequest(decimal? FirstMaintenanceAt = null, decimal? IntervalSeconds = null);
public sealed record AssetChange(AssetAction Action, string? Id = null, string? Reason = null, AssetCatalog? Catalog = null,
    SoulRecord? Soul = null, Technique? Technique = null, string? SoulId = null, string? TechniqueId = null, Relic? Relic = null,
    string? RelicId = null, Guid? CharacterId = null, string? Form = null, string[]? ManifestationIds = null, bool Consent = false,
    bool Release = false, string? Notes = null, string? ModelId = null, string? ModelVersion = null, string? Name = null,
    string? Position = null, string? Slot = null, decimal Amount = 0, int Quantity = 1, int Ammunition = 0,
    GenericEntity? Entity = null, EntityProperty? Property = null, PropertyAction PropertyAction = PropertyAction.Erase,
    PropertyValue? Value = null, decimal? ExpiresAt = null, string? DefinitionId = null, string? DefinitionVersion = null,
    string? BondId = null, Guid[]? Targets = null, string? Space = null, string? Parameters = null, string? ScopeId = null,
    int? EffectOrder = null, string[]? HealingParcelIds = null, bool ManualAcknowledgement = false, string? ResolutionOutcome = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ImmediateEffectTarget[]? ImmediateTargets = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ManifestationScheduleRequest? ScheduleRequest = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool VoxUseMovement = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool VoxUseMasterBonus = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxReactionRequest? VoxReaction = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int[]? VoxRolls = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int? VoxResolutionRoll = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxAreaSave[]? VoxAreaSaves = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    VoxAreaHealingTarget[]? VoxAreaHealingTargets = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] BloodSampleEvidence? BloodSample = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ArbitrationEvidence? Arbitration = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] TechniqueReading? TechniqueReading = null);
public sealed record ItemView(string Id, string Name, string ModelId, string ModelVersion, Guid OwnerCharacterId, string Position,
    string? Slot, string IntegrityBand, int Quantity, int Ammunition, decimal? WeightKg, decimal? ExactIntegrity = null, int? AccuracyBonus = null,
    bool Destroyed = false, bool NeedsSeparation = false, decimal? BaseIntegrity = null,
    // Nome da munição especial no carregador.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Loaded = null);
public sealed record TechniqueView(string Id, string Name, string Concept, string Description, string Limitations, Guid[] AccessibleBy);
public sealed record RelicView(string Id, string Name, string Form, string IntegrityBand, string? BondId, Guid? BearerId, bool Consent, bool Release, string? TechniqueId);
public sealed record PropertyView(string Id, string EntityId, EntityKind EntityKind, string Name, string Unit, PropertyValue? Value,
    bool Unavailable, bool ManualConsequence);
public sealed record ManifestationView(string Id, string DefinitionId, string DefinitionVersion, Guid CasterId, InstanceStatus Status, decimal Start, decimal? End);
public sealed record LoadView(Guid CharacterId, decimal? WeightKg, decimal? ComfortableKg, decimal? TransportKg, decimal? LiftKg,
    bool Incomplete, string State);
public sealed record ArbitrationAuditView(Guid Id, long Sequence, Guid ActorId, string Action, Guid? TargetId, DateTimeOffset At,
    string? Reason, string? Detail, ArbitrationEvidence Arbitration, Guid? CommandId, Guid[]? RevertedByCorrections);
public sealed record AssetView(ItemModel[] Models, ManifestationDefinition[] Definitions, PropertyDefinition[] PropertyDefinitions,
    ItemView[] Items, TechniqueView[] Techniques, RelicView[] Relics, PropertyView[] Properties, ManifestationView[] Instances,
    LoadView[] Loads, AssetState? Private,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    DefinitionPin[]? ExecutableOriginalDefinitions = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    DefinitionPin[]? PassiveOriginalDefinitions = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    DefinitionPin[]? AutomaticOriginalDefinitions = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    DefinitionPin[]? ExecutableVoxDefinitions = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    DefinitionPin[]? ReactiveVoxDefinitions = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ArbitrationAuditView[]? ArbitrationAudit = null,
    // Só os perks das peças que esta pessoa enxerga; o mestre vê a biblioteca inteira.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] PerkDefinition[]? Perks = null);

public enum TechniqueParameterKind { Damage, Range, Duration, TargetCount, EntityCount, Attribute }
public sealed record TechniqueAmplificationParameter(string Id, TechniqueParameterKind Kind, decimal BaseValue, string Source);
