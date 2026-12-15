using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

public enum CampaignAction
{
    CreateCharacter, EditCharacter, AssignCharacter, GrantVisibility, RevokeCharacter,
    RemoveMember, CreateEntry, GrantKnowledge, RevokeKnowledge, CreateInvite, AcceptInvite, RenameCampaign, RevokeInvite, EditEntry,
    ChangeSheet, ImportTalents, SetMasteryCosts, ImportMasteries, Resources, Assets
}
public sealed record CampaignCommand(Guid CommandId, long ExpectedRevision, CampaignAction Action,
    Guid? TargetId = null, Guid? UserId = null, string? Name = null, string? PublicNotes = null,
    string? PlayerNotes = null, string? GmNotes = null, bool? CampaignVisible = null,
    Guid? ShortcutId = null, EntrySurface Surface = EntrySurface.Help, string? Body = null,
    string? Email = null, string? InviteCode = null, bool ClearShortcut = false, SheetChange? SheetChange = null,
    TalentDefinition[]? TalentCatalog = null, int[]? MasteryRankCosts = null, string? Reason = null, MasteryDefinition[]? MasteryCatalog = null, ResourceChange? ResourceChange = null, AssetChange? AssetChange = null);
public sealed record CampaignAck(Guid CommandId, Guid? CreatedId = null, string? ProtectedInviteCode = null);
public sealed record CampaignReceipt(string Fingerprint, CampaignAck Ack);
public interface IInviteCodec
{
    string Protect(string code);
    string Unprotect(string protectedCode);
}
public interface ICampaignTransaction : IAsyncDisposable
{
    CampaignState State { get; }
    Task<CampaignReceipt?> FindReceipt(Guid actor, Guid commandId, CancellationToken ct);
    Task Commit(CampaignState state, Guid actor, CampaignCommand command, CampaignReceipt receipt, CancellationToken ct);
}
public interface ICampaignStore
{
    Task<Guid> Create(Guid actor, Guid commandId, string name, CancellationToken ct);
    Task<IReadOnlyList<(Guid Id, string Name)>> List(Guid actor, CancellationToken ct);
    Task<ICampaignTransaction> Begin(Guid campaign, CancellationToken ct);
    // A projeção e seu consumo acontecem sob o mesmo lock usado por revogações.
    Task<T> WithProjection<T>(Guid campaign, Guid actor, Func<CampaignView?, Task<T>> consume, CancellationToken ct);
}

public sealed class CampaignService(ICampaignStore store, IInviteCodec codes, TimeProvider clock)
{
    private static string? AssetPermission(CampaignState state, Guid actor, CampaignCommand command)
    {
        if (!AccessPolicy.IsMember(state, actor)) return "not_found";
        if (command.Action != CampaignAction.Assets || command.AssetChange is not { } change) return "invalid_asset_command";
        if (AccessPolicy.IsGameMaster(state, actor)) return null;
        if (command.UserId is not null || command.Name is not null || command.GmNotes is not null || command.SheetChange is not null || command.ResourceChange is not null) return "forbidden";
        if (change.Action is not (AssetAction.MoveItem or AssetAction.ConsumeItem)) return "forbidden";
        var item = (state.Assets?.Items ?? []).FirstOrDefault(i => i.Id == change.Id);
        if (item is null || !AccessPolicy.CanControl(state, actor, item.OwnerCharacterId)) return "not_found";
        if (command.TargetId != item.OwnerCharacterId || change.CharacterId is not null || change.Catalog is not null || change.Property is not null
            || change.Value is not null || change.Soul is not null || change.Technique is not null || change.Relic is not null || change.Entity is not null
            || change.Amount != 0 || change.ModelId is not null || change.ModelVersion is not null || change.SoulId is not null || change.TechniqueId is not null
            || change.RelicId is not null || change.Consent || change.Release || change.DefinitionId is not null || change.ManifestationIds is not null
            || change.ExpiresAt is not null || change.Targets is not null || change.ScopeId is not null || change.EffectOrder is not null || change.HealingParcelIds is not null || change.ManualAcknowledgement || change.ResolutionOutcome is not null) return "forbidden";
        return null;
    }
    public async Task<Result<CampaignView>> PreviewAssets(Guid campaign, UserIdentity actor, CampaignCommand command, CancellationToken ct = default)
    {
        await using var tx = await store.Begin(campaign, ct); var error = AssetPermission(tx.State, actor.Id, command);
        if (error is not null) return Result<CampaignView>.Fail(error);
        var revision = AccessPolicy.IsGameMaster(tx.State, actor.Id) ? tx.State.Revision : tx.State.Characters.Single(c => c.Id == command.TargetId).Revision;
        if (command.ExpectedRevision != revision) return Result<CampaignView>.Fail("stale_revision");
        var result = AssetEngine.Apply(tx.State, command.CommandId, command.AssetChange!);
        return result.IsSuccess ? Result<CampaignView>.Success(AccessPolicy.Project(result.Value!, actor.Id)!) : Result<CampaignView>.Fail(result.Error!);
    }
    private static string? ResourcePermission(CampaignState state, Guid actor, CampaignCommand command)
    {
        if (!AccessPolicy.IsMember(state, actor)) return "not_found";
        if (command.ResourceChange is not { } change) return "invalid_resource_command";
        var gm = AccessPolicy.IsGameMaster(state, actor);
        if (ResourceEngine.IsGlobal(change.Action)) return gm ? null : "forbidden";
        var permission = SheetPermission(state, actor, command.TargetId); if (permission is not null) return permission;
        if (!gm)
        {
            if (change.Action is not (ResourceAction.Pay or ResourceAction.AllocatePassive) || change.Configuration is not null || change.Health is not null
                || change.Effect is not null || change.Rest is not null || change.Approvals is not null || change.Seconds != 0 || change.Reason is not null || change.Balance is not null) return "forbidden";
            var policies = state.Characters.Single(c => c.Id == command.TargetId).Sheet?.Resources?.Policies ?? [];
            if (change.PolicyIds?.Any(id => !policies.Any(p => p.Id == id && p.KnownToController)) == true) return "energy_policy_unavailable";
        }
        return null;
    }
    public async Task<Result<CampaignView>> PreviewResources(Guid campaign, UserIdentity actor, CampaignCommand command, CancellationToken ct = default)
    {
        await using var tx = await store.Begin(campaign, ct); var permission = ResourcePermission(tx.State, actor.Id, command);
        if (permission is not null) return Result<CampaignView>.Fail(permission);
        var gm = AccessPolicy.IsGameMaster(tx.State, actor.Id);
        var expected = gm ? tx.State.Revision : tx.State.Characters.Single(c => c.Id == command.TargetId).Revision;
        if (command.ExpectedRevision != expected) return Result<CampaignView>.Fail("stale_revision");
        var result = ResourceEngine.Apply(tx.State, command.CommandId, command.TargetId, command.ResourceChange!);
        return result.IsSuccess ? Result<CampaignView>.Success(AccessPolicy.Project(result.Value!, actor.Id)!) : Result<CampaignView>.Fail(result.Error!);
    }
    private static string? SheetPermission(CampaignState state, Guid actor, Guid? id)
    {
        var character = state.Characters.Find(c => c.Id == id);
        if (character is null || !AccessPolicy.CanView(state, actor, character)) return "not_found";
        return AccessPolicy.CanControl(state, actor, character.Id) ? null : "forbidden";
    }
    private static Result<SheetState> ApplySheet(CharacterRecord character, SheetChange change, bool gm, CampaignState state)
    {
        if (change.Action == SheetAction.Initialize)
            return !gm ? Result<SheetState>.Fail("forbidden") : character.Sheet is not null ? Result<SheetState>.Fail("sheet_already_initialized")
                : Result<SheetState>.Success(SheetRules.Create());
        return character.Sheet is null ? Result<SheetState>.Fail("sheet_not_initialized")
            : SheetRules.Change(character.Sheet, change, gm, state.TalentCatalog ?? [], state.MasteryRankCosts, [.. SheetCatalog.Masteries, .. state.MasteryCatalog ?? []]);
    }
    public async Task<Result<SheetView>> PreviewSheet(Guid campaign, UserIdentity actor, CampaignCommand command, CancellationToken ct = default)
    {
        await using var tx = await store.Begin(campaign, ct);
        var error = SheetPermission(tx.State, actor.Id, command.TargetId);
        if (error is not null) return Result<SheetView>.Fail(error);
        var gm = AccessPolicy.IsGameMaster(tx.State, actor.Id); var character = tx.State.Characters.Find(c => c.Id == command.TargetId)!;
        if (command.ExpectedRevision != (gm ? tx.State.Revision : character.Revision)) return Result<SheetView>.Fail("stale_revision");
        if (command.SheetChange is null) return Result<SheetView>.Fail("invalid_command");
        var result = ApplySheet(character, command.SheetChange, gm, tx.State);
        return result.IsSuccess ? Result<SheetView>.Success(SheetRules.Project(result.Value!, gm)) : Result<SheetView>.Fail(result.Error!);
    }
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    public async Task<Result<CampaignAck>> Execute(Guid campaign, UserIdentity actor, CampaignCommand command, CancellationToken ct = default)
    {
        await using var tx = await store.Begin(campaign, ct);
        var state = tx.State;
        var gm = AccessPolicy.IsGameMaster(state, actor.Id);
        var character = state.Characters.Find(c => c.Id == command.TargetId);
        var accepting = command.Action == CampaignAction.AcceptInvite;
        if (!accepting && !AccessPolicy.IsMember(state, actor.Id)) return Result<CampaignAck>.Fail("not_found");
        if (command.Action == CampaignAction.Assets)
        {
            var permission = AssetPermission(state, actor.Id, command);
            if (permission is not null) return Result<CampaignAck>.Fail(permission);
        }
        else if (command.Action == CampaignAction.Resources)
        {
            var permission = ResourcePermission(state, actor.Id, command);
            if (permission is not null) return Result<CampaignAck>.Fail(permission);
        }
        else if (command.Action == CampaignAction.ChangeSheet)
        {
            var permission = SheetPermission(state, actor.Id, command.TargetId);
            if (permission is not null) return Result<CampaignAck>.Fail(permission);
            if (command.SheetChange is null) return Result<CampaignAck>.Fail("invalid_command");
            if (!gm && (command.SheetChange.Action is not (SheetAction.Allocate or SheetAction.BuyMastery or SheetAction.AcquireTalent or SheetAction.FinishAllocation)
                || command.SheetChange.Secrets is not null || command.SheetChange.CurrentHp is not null || command.SheetChange.CurrentEnergy is not null)) return Result<CampaignAck>.Fail("forbidden");
        }
        else if (command.Action == CampaignAction.EditCharacter)
        {
            if (character is null || !AccessPolicy.CanView(state, actor.Id, character)) return Result<CampaignAck>.Fail("not_found");
            if (!AccessPolicy.CanControl(state, actor.Id, character.Id)) return Result<CampaignAck>.Fail("forbidden");
            if (!gm && (command.Name is not null || command.PublicNotes is not null || command.GmNotes is not null || command.ShortcutId is not null || command.CampaignVisible is not null || command.ClearShortcut))
                return Result<CampaignAck>.Fail("forbidden");
        }
        else if (!accepting && !gm) return Result<CampaignAck>.Fail("forbidden");
        if (command.CommandId == Guid.Empty || !Enum.IsDefined(command.Action) || !Enum.IsDefined(command.Surface)) return Result<CampaignAck>.Fail("invalid_command");
        if (new[] { command.Name, command.PublicNotes, command.PlayerNotes, command.GmNotes, command.Body, command.Email, command.InviteCode }.Any(s => s?.Length > 10000))
            return Result<CampaignAck>.Fail("invalid_command");
        if (command.Name?.Length > 100 || command.Email?.Length > 254) return Result<CampaignAck>.Fail("invalid_command");
        var fingerprint = Hash(JsonSerializer.Serialize(command));
        var receipt = await tx.FindReceipt(actor.Id, command.CommandId, ct);
        if (receipt is not null)
            return receipt.Fingerprint == fingerprint ? Result<CampaignAck>.Success(receipt.Ack) : Result<CampaignAck>.Fail("idempotency_conflict");
        var expected = command.Action is (CampaignAction.EditCharacter or CampaignAction.ChangeSheet or CampaignAction.Resources or CampaignAction.Assets) && !gm ? character!.Revision : state.Revision;
        if (!accepting && command.ExpectedRevision != expected) return Result<CampaignAck>.Fail("stale_revision");
        Guid? created = null; Guid? auditTarget = command.TargetId; string? protectedCode = null;
        var now = clock.GetUtcNow();
        switch (command.Action)
        {
            case CampaignAction.Assets:
                var assets = AssetEngine.Apply(state, command.CommandId, command.AssetChange!);
                if (!assets.IsSuccess) return Result<CampaignAck>.Fail(assets.Error!);
                var nextAssets = assets.Value!;
                foreach (var old in state.Characters)
                {
                    var index = nextAssets.Characters.FindIndex(c => c.Id == old.Id); var next = nextAssets.Characters[index];
                    var inventoryChanged = AssetProjection.CharacterFingerprint(state, old.Id) != AssetProjection.CharacterFingerprint(nextAssets, old.Id);
                    if (inventoryChanged || old.Sheet is not null && next.Sheet is not null && JsonSerializer.Serialize(SheetRules.Project(old.Sheet, false, state.Timeline?.Seconds ?? 0)) != JsonSerializer.Serialize(SheetRules.Project(next.Sheet, false, nextAssets.Timeline?.Seconds ?? 0)))
                        nextAssets.Characters[index] = next with { Revision = checked(old.Revision + 1) };
                }
                state = nextAssets; break;
            case CampaignAction.Resources:
                var resources = ResourceEngine.Apply(state, command.CommandId, command.TargetId, command.ResourceChange!);
                if (!resources.IsSuccess) return Result<CampaignAck>.Fail(resources.Error!);
                var nextResources = resources.Value!;
                foreach (var oldCharacter in state.Characters)
                {
                    var index = nextResources.Characters.FindIndex(c => c.Id == oldCharacter.Id); var nextCharacter = nextResources.Characters[index];
                    if (AssetProjection.CharacterFingerprint(state, oldCharacter.Id) != AssetProjection.CharacterFingerprint(nextResources, oldCharacter.Id)
                        || oldCharacter.Sheet is not null && nextCharacter.Sheet is not null
                        && JsonSerializer.Serialize(SheetRules.Project(oldCharacter.Sheet, false, state.Timeline?.Seconds ?? 0)) != JsonSerializer.Serialize(SheetRules.Project(nextCharacter.Sheet, false, nextResources.Timeline?.Seconds ?? 0)))
                        nextResources.Characters[index] = nextCharacter with { Revision = checked(oldCharacter.Revision + 1) };
                }
                state = nextResources; break;
            case CampaignAction.ImportMasteries:
                var definitions = command.MasteryCatalog;
                if (string.IsNullOrWhiteSpace(command.Reason) || definitions is null || definitions.Length > 200
                    || definitions.Any(d => d is null || string.IsNullOrWhiteSpace(d.Id) || d.Id.Length > 80 || string.IsNullOrWhiteSpace(d.Name) || d.Name.Length > 100 || string.IsNullOrWhiteSpace(d.Source) || !d.Public)
                    || definitions.Select(d => d.Id).Distinct().Count() != definitions.Length || definitions.Any(d => SheetCatalog.Masteries.Any(existing => existing.Id == d.Id))) return Result<CampaignAck>.Fail("invalid_catalog");
                if (state.Characters.Any(c => c.Sheet?.Masteries.Any(m => !SheetCatalog.Masteries.Any(d => d.Id == m.GroupId) && !definitions.Any(d => d.Id == m.GroupId)) == true)) return Result<CampaignAck>.Fail("acquired_catalog_revision_pinned");
                if ((state.MasteryCatalog ?? []).Any(old => state.Characters.Any(c => c.Sheet?.Masteries.Any(m => m.GroupId == old.Id) == true)
                    && definitions.Any(next => next.Id == old.Id && JsonSerializer.Serialize(next) != JsonSerializer.Serialize(old)))) return Result<CampaignAck>.Fail("acquired_catalog_revision_pinned");
                state = state with { MasteryCatalog = definitions }; break;
            case CampaignAction.ChangeSheet:
                var changed = ApplySheet(character!, command.SheetChange!, gm, state);
                if (!changed.IsSuccess) return Result<CampaignAck>.Fail(changed.Error!);
                var oldView = character!.Sheet is null ? "" : JsonSerializer.Serialize(SheetRules.Project(character.Sheet, false));
                var newSheet = changed.Value!;
                var sheetChanged = oldView != JsonSerializer.Serialize(SheetRules.Project(newSheet, false));
                if (sheetChanged)
                    newSheet = newSheet with
                    {
                        History = [.. newSheet.History ?? [], new(command.CommandId, command.SheetChange!.Action.ToString(),
                        character.Sheet?.Level ?? 1, newSheet.Level, command.SheetChange.LevelExperience, now)]
                    };
                state.Characters[state.Characters.IndexOf(character)] = character with { Sheet = newSheet, Revision = checked(character.Revision + (sheetChanged ? 1 : 0)) };
                break;
            case CampaignAction.ImportTalents:
                if (command.TalentCatalog is null || string.IsNullOrWhiteSpace(command.Reason)) return Result<CampaignAck>.Fail("reason_required");
                var catalog = SheetCatalog.ValidateTalents(command.TalentCatalog);
                if (!catalog.IsSuccess) return Result<CampaignAck>.Fail(catalog.Error!);
                if ((state.TalentCatalog ?? []).Any(old => old.Verified && command.TalentCatalog.Any(next => next.Id == old.Id && next.Version == old.Version
                    && JsonSerializer.Serialize(next) != JsonSerializer.Serialize(old)))) return Result<CampaignAck>.Fail("catalog_revision_conflict");
                if (state.Characters.Any(c => c.Sheet?.Talents.Any(t => !command.TalentCatalog.Any(n => n.Id == t.DefinitionId && n.Version == t.Version && n.Cost == t.Cost && n.Public && n.Verified)) == true))
                    return Result<CampaignAck>.Fail("acquired_catalog_revision_pinned");
                state = state with { TalentCatalog = command.TalentCatalog }; break;
            case CampaignAction.SetMasteryCosts:
                if (string.IsNullOrWhiteSpace(command.Reason) || command.MasteryRankCosts is not { Length: 6 } || command.MasteryRankCosts[0] != 0 || command.MasteryRankCosts.Skip(1).Any(c => c < 1)) return Result<CampaignAck>.Fail("invalid_mastery_policy");
                state = state with { MasteryRankCosts = command.MasteryRankCosts }; break;
            case CampaignAction.CreateCharacter:
                if (string.IsNullOrWhiteSpace(command.Name)) return Result<CampaignAck>.Fail("invalid_command");
                created = Guid.NewGuid();
                state.Characters.Add(new(created.Value, command.Name.Trim(), command.PublicNotes ?? "", "", command.GmNotes ?? "", command.CampaignVisible ?? false, null));
                break;
            case CampaignAction.EditCharacter:
                if (command.Name is not null && string.IsNullOrWhiteSpace(command.Name)) return Result<CampaignAck>.Fail("invalid_command");
                if (gm && command.ShortcutId is { } link && !state.Characters.Any(c => c.Id == link && c.Id != character!.Id)) return Result<CampaignAck>.Fail("invalid_command");
                // Revisão do jogador só muda junto com os campos que ele pode observar.
                var publicChanged = command.Name is not null && command.Name != character!.Name || command.PublicNotes is not null && command.PublicNotes != character!.PublicNotes || command.PlayerNotes is not null && command.PlayerNotes != character!.PlayerNotes;
                state.Characters[state.Characters.IndexOf(character!)] = character! with
                {
                    Name = command.Name?.Trim() ?? character!.Name,
                    PublicNotes = command.PublicNotes ?? character!.PublicNotes,
                    PlayerNotes = command.PlayerNotes ?? character!.PlayerNotes,
                    GmNotes = command.GmNotes ?? character!.GmNotes,
                    ShortcutId = gm && command.ClearShortcut ? null : gm ? command.ShortcutId ?? character!.ShortcutId : character!.ShortcutId,
                    CampaignVisible = gm ? command.CampaignVisible ?? character!.CampaignVisible : character!.CampaignVisible,
                    Revision = checked(character!.Revision + (publicChanged ? 1 : 0))
                };
                break;
            case CampaignAction.AssignCharacter:
            case CampaignAction.GrantVisibility:
            case CampaignAction.RevokeCharacter:
                if (character is null || command.UserId is not { } user || !state.Members.Any(m => m.UserId == user && m.Role == CampaignRole.Player)) return Result<CampaignAck>.Fail("invalid_command");
                state.Access.RemoveAll(a => a.CharacterId == character.Id && a.UserId == user);
                state.Grants.RemoveAll(g => g.CharacterId == character.Id && g.UserId == user);
                if (command.Action == CampaignAction.AssignCharacter) state.Access.Add(new(character.Id, user, true));
                if (command.Action == CampaignAction.GrantVisibility) state.Grants.Add(new(character.Id, user));
                state.Notifications.Add(new(Guid.NewGuid(), user, character.Id, "Acesso à ficha atualizado."));
                break;
            case CampaignAction.RemoveMember:
                if (command.UserId is not { } removed || !state.Members.Any(m => m.UserId == removed && m.Role == CampaignRole.Player)) return Result<CampaignAck>.Fail("invalid_command");
                state.Members.RemoveAll(m => m.UserId == removed);
                state.Access.RemoveAll(a => a.UserId == removed); state.Grants.RemoveAll(g => g.UserId == removed);
                state.Knowledge.RemoveAll(k => k.UserId == removed); state.Notifications.RemoveAll(n => n.RecipientId == removed);
                break;
            case CampaignAction.CreateEntry:
                if (string.IsNullOrWhiteSpace(command.Name) || command.Body is null) return Result<CampaignAck>.Fail("invalid_command");
                created = Guid.NewGuid(); state.Entries.Add(new(created.Value, command.Surface, command.Name.Trim(), command.Body, command.CampaignVisible ?? false));
                break;
            case CampaignAction.GrantKnowledge:
            case CampaignAction.RevokeKnowledge:
                if (command.TargetId is not { } entry || !state.Entries.Any(e => e.Id == entry) || command.UserId is not { } learner || !state.Members.Any(m => m.UserId == learner)) return Result<CampaignAck>.Fail("invalid_command");
                state.Knowledge.RemoveAll(k => k.EntryId == entry && k.UserId == learner);
                if (command.Action == CampaignAction.GrantKnowledge) state.Knowledge.Add(new(entry, learner));
                break;
            case CampaignAction.EditEntry:
                var existingEntry = state.Entries.Find(e => e.Id == command.TargetId);
                if (existingEntry is null) return Result<CampaignAck>.Fail("not_found");
                if (command.Name is not null && string.IsNullOrWhiteSpace(command.Name)) return Result<CampaignAck>.Fail("invalid_command");
                state.Entries[state.Entries.IndexOf(existingEntry)] = existingEntry with
                {
                    Title = command.Name?.Trim() ?? existingEntry.Title,
                    Body = command.Body ?? existingEntry.Body,
                    CampaignVisible = command.CampaignVisible ?? existingEntry.CampaignVisible
                };
                break;
            case CampaignAction.CreateInvite:
                if (string.IsNullOrWhiteSpace(command.Email) || !System.Net.Mail.MailAddress.TryCreate(command.Email, out var email)) return Result<CampaignAck>.Fail("invalid_command");
                var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                created = Guid.NewGuid(); protectedCode = codes.Protect(code);
                state.Invites.Add(new(created.Value, email.Address.ToLowerInvariant(), Hash(code), now.AddDays(2), false));
                break;
            case CampaignAction.AcceptInvite:
                var invite = state.Invites.Find(i => !i.Used && i.ExpiresAt > now && i.Email == actor.Email.ToLowerInvariant() && i.TokenHash == Hash(command.InviteCode ?? ""));
                if (invite is null) return Result<CampaignAck>.Fail("not_found");
                auditTarget = invite.Id;
                if (!AccessPolicy.IsMember(state, actor.Id)) state.Members.Add(new(actor.Id, CampaignRole.Player, actor.DisplayName));
                state.Invites[state.Invites.IndexOf(invite)] = invite with { Used = true };
                break;
            case CampaignAction.RevokeInvite:
                var revoked = state.Invites.Find(i => i.Id == command.TargetId);
                if (revoked is null) return Result<CampaignAck>.Fail("invalid_command");
                state.Invites[state.Invites.IndexOf(revoked)] = revoked with { Used = true }; break;
            case CampaignAction.RenameCampaign:
                if (string.IsNullOrWhiteSpace(command.Name)) return Result<CampaignAck>.Fail("invalid_command");
                state = state with { Name = command.Name.Trim() }; break;
            default: return Result<CampaignAck>.Fail("invalid_command");
        }
        state = state with { Revision = checked(state.Revision + 1) };
        state.Audit.Add(new(Guid.NewGuid(), state.Revision, actor.Id, command.Action.ToString(), auditTarget ?? created, now, command.UserId, command.AssetChange?.Reason ?? command.ResourceChange?.Reason ?? command.SheetChange?.Reason ?? command.Reason));
        var ack = new CampaignAck(command.CommandId, created, protectedCode);
        await tx.Commit(state, actor.Id, command, new(fingerprint, ack), ct);
        return Result<CampaignAck>.Success(ack);
    }
}
public sealed class IdempotencyConflictException : Exception;
