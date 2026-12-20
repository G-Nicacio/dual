namespace Dualidade.Domain;

public enum RacialCapabilityKind { Instinct, Flight, Doskonalosc, Blutspur, Cisza, Przeskok, Kotwica, Zbrojownia, Bastion, Klatka, Hollenschrei, Odbicie, Rozbicie }
public enum RacialMaintenanceBoundary { NextGlobalBoundary, FollowingGlobalBoundary }
// Contrato tipado na revisão de Manifestation; ausência não concede conhecimento/acesso.
public sealed record RacialCapabilitySpec(RacialCapabilityKind Kind, string[]? RequiredRegions = null,
    decimal? ApprovedDurationSeconds = null, string? DurationSource = null,
    RacialBarrierSpec? Barrier = null, RacialMaintenanceBoundary? ApprovedMaintenanceBoundary = null,
    string? MaintenanceSource = null, string? AcceptanceSelectionName = null, decimal? AmmunitionReferenceCost = null, decimal? ApprovedHartowanieReduction = null, string? AmplificationSource = null);
public sealed record RacialBarrierSpec(BodyDimensions Body, string Source, decimal Thickness, bool BlocksVision,
    bool BlocksEffect, bool BlocksMovement, bool BlocksTeleport = false);
public sealed record RacialCapabilityRequest(DefinitionPin Definition, bool End = false, string? ActiveId = null,
    string? ChosenTechniqueId = null, string? ChosenRelicId = null, string? BloodSampleId = null,
    Position3? Destination = null, string? ModelId = null, string? ModelVersion = null,
    string? EntityId = null, bool Reroll = false, decimal? FirstMaintenanceAt = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool BonusActivation = false, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Fortress = false);
public sealed record BloodSampleEvidence(string Id, Guid HolderId, Guid TargetId, string Source, Guid CommandId);
public sealed record RacialActiveCapability(string Id, DefinitionPin Definition, RacialCapabilityKind Kind,
    decimal Start, decimal? ExpiresAt, int MasteryRank, string Source, string? ChosenTechniqueId = null,
    string? ChosenRelicId = null, Guid? TrackedTargetId = null, bool RerollUsed = false,
    string? EntityId = null, decimal? Integrity = null, decimal? MaximumIntegrity = null,
    decimal? CreatorWill = null, decimal? ReferenceCost = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] int? RemainingOwnTurns = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool SkipActivationTurn = false, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] Guid? ProtectedId = null);
public sealed record RacialMaterialization(string ItemId, Guid CreatorId, DefinitionPin Definition, string Source);
public sealed record RacialArsenalState(RacialActiveCapability[] Active, RacialMaterialization[]? Materializations = null);
public sealed record RacialCapabilityView(Guid ActorId, DefinitionPin Definition, RacialCapabilityKind Kind, string Name,
    int MasteryRank, bool Available, string Action, decimal? EnergyCost, string Status,
    string? ActiveId = null, decimal? ExpiresAt = null, bool RerollAvailable = false, string[]? MaterializedIds = null, decimal? RemainingCapacity = null);
public sealed record BloodSampleView(string Id, Guid HolderId, string Label);
public sealed record BloodTrackingView(string ActiveId, decimal RangeMetres, Position3? ExactPosition,
    Position3? Direction, bool WithinRange);
public sealed record RacialArsenalView(RacialCapabilityView[] Capabilities, BloodSampleView[] Samples,
    BloodTrackingView[] Tracks, RacialStructureView[]? Structures = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RacialFormationView? Formation = null);
public sealed record RacialStructureView(string Id, string Name);
public sealed record RacialResponse(RacialCapabilityKind Kind, Guid ActorId, DefinitionPin Definition,
    decimal Absorption = 0, decimal ForcedFraction = 1, decimal StabilityBonus = 0, Guid? RedirectTarget = null, bool Evaded = false);
public sealed record RacialInterruptionVictim(Guid CharacterId, int Natural, decimal Total, bool Passed,
    bool Decided = false, bool Applied = false);
public sealed record RacialInterruptionResolution(Guid ActorId, DefinitionPin Definition, int Rank, decimal Magnitude,
    decimal Difficulty, RacialInterruptionVictim[] Victims, int Index = 0);
public sealed record RacialInterruptionView(Guid ActorId, string Name, int Natural, decimal Total, decimal Difficulty);
public sealed record PinnedAttackRoll(int Natural, decimal Total);
public sealed record PaidReflectedAttack(CombatAttack Attack, SheetState Before, SheetState Paid,
    PinnedAttackRoll Roll, Guid ReflectorId, Position3 Origin, EnergyUseOutcome? Strahl = null, StrahlBenefits? Benefits = null);

public sealed record AmbientIsolation(string SourceId, Position3 Position, BodyDimensions Body, bool Inside);

public sealed record RacialFormationVictim(Guid CharacterId, int Natural, decimal Total, bool Passed, Position3? Origin = null);
public sealed record RacialFormation(string RootId, decimal Difficulty, RacialFormationVictim[] Victims, int Index = 0, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] PendingResolution? After = null);
public sealed record RacialFormationView(Guid ActorId, int Natural, decimal Total, decimal Difficulty, bool Passed, bool Arbitration = false, Position3? SuggestedDestination = null);
