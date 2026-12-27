namespace Dualidade.Domain;

public enum NavigationMode { Walk, Fly, Climb, Swim }
public enum ArenaAction { SaveMap, OpenMap, UpsertEntity, RemoveEntity, PlaceToken, Move, MoveAndAttack, Continue, Cancel, Teleport, Jump, Pass }
public sealed record SpatialBounds(Position3 Minimum, Position3 Maximum);
public sealed record BodyDimensions(decimal Width, decimal Depth, decimal Height);
public sealed record SpatialTrigger(string Id, string Source, ConditionInstance? Condition = null, DamageComponent[]? Damage = null, bool Once = true, bool Known = false);
public sealed record SpatialEntity(string Id, string Name, Position3 Position, BodyDimensions Body,
    bool BlocksMovement = true, bool BlocksVision = true, bool BlocksEffect = true,
    decimal TerrainMultiplier = 1, int CoverBonus = 0, decimal? Integrity = null, bool Active = true,
    bool Public = false, Guid[]? KnownToCharacters = null, SpatialTrigger? Trigger = null,
    NavigationMode? TerrainMode = null, string Source = "", string[]? Properties = null, bool Triggered = false, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] MundaneRuptureApproval? Rupture = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool ConventionalDifficultTerrain = false,
    // Some quando esta rodada do encontro começa.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] int? UntilRound = null);
public sealed record NavigationSettings(decimal Resolution, decimal Tolerance = .00001m, int MaximumNodes = 100000);
public sealed record MapDefinition(string Id, string Version, string Name, string Source, SpatialBounds Bounds,
    NavigationSettings Settings, SpatialEntity[] Entities);
public sealed record NavigationProfile(Guid CharacterId, BodyDimensions Body, NavigationMode[] Modes, string Source,
    string[]? IntangibleObstacleIds = null, decimal? TeleportRange = null, decimal? TeleportCost = null,
    bool PublicPosition = false, Guid[]? PositionKnownToCharacters = null, decimal? VisionRange = null, decimal? PublicThreatRange = null,
    CombatCost? TeleportActionCost = null, string[]? TeleportEnergyPolicyIds = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] DefinitionPin? RacialFlight = null, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] decimal? RacialFlightMultiplier = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool ReviewedLightSteps = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool IgnoresDifficultTerrain = false);
public sealed record SpatialToken(Guid CharacterId, Position3 Position, BodyDimensions Body, string? Team, decimal? KnownThreatRange = null);
public sealed record SpatialScene(SpatialBounds Bounds, NavigationSettings Settings, SpatialEntity[] Entities, SpatialToken[] Tokens);
public sealed record SpatialPlan(Guid ActorId, NavigationMode Mode, Position3[] Path, decimal Cost, decimal Available,
    bool CanComplete, bool Partial, Guid? TargetId, string? AttackId, string[] KnownRisks, string Fingerprint, int ExpandedNodes = 0);
public sealed record SpatialTrajectory(Guid ActorId, NavigationMode Mode, Position3[] Path, int Index, Guid? TargetId,
    string? AttackId, string PerceptionFingerprint, string[] ResolvedTriggers, bool NeedsConfirmation = false,
    Position3? LastLegalPosition = null, decimal LastLegalMovementSpent = 0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? StrahlPaymentApproval = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool StrahlAmplified = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? ConventionalPaymentApproval = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool UsePerk = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? CyberId = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool CyberEnergy = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] HeavyStrike Heavy = HeavyStrike.None,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] FollowStrike Follow = FollowStrike.None,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool Jumping = false,
    // Por dentro de quem se passa, e quem não ganha oportunidade com este trajeto.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] Guid? Passing = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] Guid[]? Unthreatened = null);
public sealed record MapInstance(MapDefinition Definition, string EncounterId, NavigationProfile[] Profiles,
    SpatialEntity[] DynamicEntities, long GeometryRevision = 0, SpatialTrajectory? Trajectory = null);
public sealed record ArenaRevision(Guid ActorId, long Revision);
public sealed record ArenaState(MapDefinition[] Definitions, MapInstance? Instance = null, ArenaRevision[]? Revisions = null);
public sealed record ArenaChange(ArenaAction Action, string? Reason = null, MapDefinition? Definition = null,
    string? MapId = null, string? MapVersion = null, string? EncounterId = null, NavigationProfile[]? Profiles = null,
    SpatialEntity? Entity = null, string? EntityId = null, Guid? ActorId = null, Guid? TargetId = null,
    string? AttackId = null, Position3? Destination = null, NavigationMode Mode = NavigationMode.Walk,
    bool AllowPartial = false, string? PlanFingerprint = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool StrahlAmplified = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool UsePerk = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? CyberId = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] bool CyberEnergy = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] HeavyStrike Heavy = HeavyStrike.None,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] FollowStrike Follow = FollowStrike.None);
public sealed record ArenaTokenView(Guid CharacterId, Position3 Position, BodyDimensions Body, decimal? Hp, decimal? HpMaximum);
public sealed record ArenaTrajectoryView(Guid ActorId, Position3[] RemainingPath, bool NeedsConfirmation, bool StrahlAmplified = false);
public sealed record ArenaView(long Revision, string? MapId, string? MapVersion, string Name, SpatialBounds? Bounds,
    NavigationSettings? Settings, SpatialEntity[] Entities, ArenaTokenView[] Tokens, NavigationProfile[] Profiles,
    ArenaTrajectoryView? Trajectory, MapDefinition[]? Definitions = null, string? EncounterId = null);
public sealed record ArenaPreview(ArenaView? View, SpatialPlan? Plan, Position3[] Reachable, string Summary, decimal EnergyCost = 0, CombatCost? ActionCost = null,
    decimal VitalCost = 0, LifeState? LifeAfter = null, StrahlBenefits? Strahl = null);

public sealed record MundaneRuptureApproval(string Id, decimal ReferenceCost, decimal Difficulty, decimal MaximumIntegrity, string Source, string Reason, bool Consumed = false, string? ItemId = null, string? ItemFingerprint = null, Position3? OwnerPosition = null);
