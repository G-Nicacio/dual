namespace Dualidade.Domain;

public enum CampaignRole { Player, GameMaster }
public enum EntrySurface { Catalog, Map, History, Dice, Help, Report }
public sealed record UserIdentity(Guid Id, string Email, string DisplayName);
public sealed record Membership(Guid UserId, CampaignRole Role, string DisplayName = "");
public sealed record CharacterAccess(Guid CharacterId, Guid UserId, bool Control);
public sealed record VisibilityGrant(Guid CharacterId, Guid UserId);
// Private opt-in for an exact versioned IP profile; never part of CampaignView.
public sealed record PowerIndexDisclosureGrant(Guid CharacterId, Guid UserId, string ProfileFingerprint);
public sealed record Knowledge(Guid EntryId, Guid UserId);
public sealed record CharacterRecord(Guid Id, string Name, string PublicNotes, string PlayerNotes,
    string GmNotes, bool CampaignVisible, Guid? ShortcutId, long Revision = 0, SheetState? Sheet = null);
public sealed record ProtectedEntry(Guid Id, EntrySurface Surface, string Title, string Body, bool CampaignVisible);
public sealed record Notification(Guid Id, Guid RecipientId, Guid? CharacterId, string Message);
public sealed record AuditEntry(Guid Id, long Sequence, Guid ActorId, string Action, Guid? TargetId, DateTimeOffset At, Guid? SubjectUserId = null, string? Reason = null, string? Detail = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] ArbitrationEvidence? Arbitration = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] Guid? CommandId = null);
public sealed record CampaignInvite(Guid Id, string Email, string TokenHash, DateTimeOffset ExpiresAt, bool Used);
public sealed record CampaignState(Guid Id, string Name, long Revision, List<Membership> Members,
    List<CharacterRecord> Characters, List<CharacterAccess> Access, List<VisibilityGrant> Grants,
    List<ProtectedEntry> Entries, List<Knowledge> Knowledge, List<Notification> Notifications,
    List<AuditEntry> Audit, List<CampaignInvite> Invites, TalentDefinition[]? TalentCatalog = null, int[]? MasteryRankCosts = null, MasteryDefinition[]? MasteryCatalog = null, CampaignTimeline? Timeline = null, AssetState? Assets = null, Encounter[]? Encounters = null, ArenaState? Arena = null, TableState? Table = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] TalentDefinition[]? TalentRevisionHistory = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] TalentExecutorAuthorization[]? TalentExecutorAuthorizations = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? TalentRevisionHistoryIncomplete = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] PowerIndexDisclosureGrant[]? PowerIndexDisclosures = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] MasteryAptitudeAssignment[]? MasteryAptitudes = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] EnergyPolicyRevision[]? EnergyPolicyRevisionHistory = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] EnergyPolicyIdentityBinding[]? EnergyPolicyIdentityBindings = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] int? SchemaVersion = null,
    // Economia global: ausente até o mestre ligar, e então guardada inteira aqui.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] EconomyState? Economy = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] CyberneticsState? Cybernetics = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] CheckRecord[]? Checks = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RitualState? Rituals = null);

// DTOs são allowlists. Nunca serializar CampaignState diretamente para clientes.
public sealed record CharacterView(Guid Id, string Name, string PublicNotes, string? PlayerNotes,
    string? GmNotes, Guid? ShortcutId, long Revision, bool CanControl, bool? CampaignVisible, SheetView? Sheet = null);
public sealed record EntryView(Guid Id, EntrySurface Surface, string Title, string Body, bool? CampaignVisible = null);
public sealed record MemberView(Guid UserId, CampaignRole Role, string DisplayName);
public sealed record InviteView(Guid Id, string Email, DateTimeOffset ExpiresAt, bool Used);
public sealed record CampaignView(Guid Id, string Name, bool IsGameMaster, long? Revision,
    IReadOnlyList<CharacterView> Characters, IReadOnlyList<EntryView> Entries,
    IReadOnlyList<Notification> Notifications, IReadOnlyList<MemberView> Members, IReadOnlyList<InviteView> Invites,
    TalentDefinition[]? TalentCatalog = null, int[]? MasteryRankCosts = null, MasteryDefinition[]? MasteryCatalog = null, TimelineView? Timeline = null, AssetView? Assets = null, CombatView[]? Encounters = null, ArenaView? Arena = null, TableView? Table = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] TalentDefinition[]? TalentRevisionHistory = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] TalentExecutorAuthorization[]? TalentExecutorAuthorizations = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] DefinitionPin[]? TalentExecutablePins = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] MasteryAptitudeAssignment[]? MasteryAptitudes = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] EconomyView? Economy = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] CyberneticsView? Cybernetics = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] CheckRecord[]? Checks = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] RitualState? Rituals = null);
