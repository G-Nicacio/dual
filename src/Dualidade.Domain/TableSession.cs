namespace Dualidade.Domain;

public enum TableAction { Pause, Resume, Correct, MigrateEncounter, SetTeams, SetController }
public sealed record TeamAssignment(Guid CharacterId, string? Team);
public sealed record TableChange(TableAction Action, string Reason, long? CheckpointRevision = null, string? Approval = null,
    string? EncounterId = null, string? RuleVersion = null, CombatProfile[]? Profiles = null, DefinitionPin[]? Pins = null,
    TeamAssignment[]? Teams = null, Guid? CharacterId = null, Guid? UserId = null, bool Control = true);
public sealed record TableCorrection(Guid CommandId, long FromRevision, long ThroughRevision, Guid[] InvalidatedCommands, string Reason);
public sealed record TableState(bool Paused = false, TableCorrection[]? Corrections = null);
public sealed record TableView(bool Paused, bool? SafeBoundary = null, TableCorrection[]? Corrections = null);
public sealed record TableCheckpoint(long Revision, string Action, Guid ActorId, DateTimeOffset At);
public sealed record TablePreview(string Summary, string Approval, string[] Changes, string[] DependentActions);
public sealed record DeliveryEvent(long Sequence, string Kind);
public sealed record ProjectionPacket(string StreamId, long Sequence, bool Reset, CampaignView Snapshot, DeliveryEvent[] Events);
