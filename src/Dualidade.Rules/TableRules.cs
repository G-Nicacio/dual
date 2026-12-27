using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules;

public static class TableRules
{
    public const string Version = "table-2";
    public static bool SafeBoundary(CampaignState s) => SafeBoundary(s, null);

    // Ao resolver uma manifestação, sua própria etapa pendente não é um conflito.
    internal static bool SafeBoundary(CampaignState s, string? resolvingManifestationId) => s.Arena?.Instance?.Trajectory is null && s.Timeline?.Decision is null && s.Timeline?.ActiveRestId is null
        && !(s.Encounters ?? []).Any(e => e.Pending is not null || e.RegenerationWindow is not null || e.AnatomyProtections is not null || e.DamageReroll is not null || e.RacialInterruption is not null || e.RoundDue || (e.Recoveries?.Length ?? 0) > 0)
        && !(s.Assets?.Instances ?? []).Any(i => i.Id != resolvingManifestationId && i.Status == InstanceStatus.Active && i.Effects.Any(effect => ManifestationEffects.Matches(effect, i.ResolutionOutcome) && !(i.AppliedEffectOrders ?? []).Contains(effect.Order)));
    public static bool CombatArbitration(CombatAction action) => action is CombatAction.AddCondition or CombatAction.RemoveCondition or CombatAction.ExtraTurn or CombatAction.CancelPending or CombatAction.ResolveRecovery or CombatAction.End;
    public static Result<CampaignState> Apply(CampaignState state, Guid command, TableChange change)
    {
        if (!Enum.IsDefined(change.Action) || string.IsNullOrWhiteSpace(change.Reason) || change.Reason.Length > 1000) return Result<CampaignState>.Fail("reason_required");
        var table = state.Table ?? new();
        switch (change.Action)
        {
            case TableAction.Pause:
                return table.Paused ? Result<CampaignState>.Fail("session_already_paused") : Result<CampaignState>.Success(state with { Table = table with { Paused = true } });
            case TableAction.Resume:
                return !table.Paused ? Result<CampaignState>.Fail("session_not_paused") : Result<CampaignState>.Success(state with { Table = table with { Paused = false } });
            case TableAction.SetController:
                if (!state.Characters.Any(c => c.Id == change.CharacterId) || !state.Members.Any(m => m.UserId == change.UserId && m.Role == CampaignRole.Player)) return Result<CampaignState>.Fail("invalid_controller");
                var disclosures = (state.PowerIndexDisclosures ?? []).Where(g => g.UserId != change.UserId || g.CharacterId != change.CharacterId).ToArray();
                return Result<CampaignState>.Success(state with
                {
                    PowerIndexDisclosures = disclosures.Length == 0 ? null : disclosures,
                    Access = [.. state.Access.Where(a => a.UserId != change.UserId || a.CharacterId != change.CharacterId),
                    .. change.Control ? new[] { new CharacterAccess(change.CharacterId!.Value, change.UserId!.Value, true) } : []]
                });
            case TableAction.SetTeams:
            case TableAction.MigrateEncounter:
                var e = CombatEngine.Find(state, change.EncounterId); if (e is null || e.Ended) return Result<CampaignState>.Fail("encounter_unavailable");
                if (change.Action == TableAction.SetTeams)
                {
                    if (e.Started && (!table.Paused || !SafeBoundary(state))) return Result<CampaignState>.Fail("pause_at_safe_boundary");
                    if (change.Teams is null || change.Teams.Any(t => t is null) || change.Teams.Length != e.Participants.Length || change.Teams.Select(t => t.CharacterId).Distinct().Count() != change.Teams.Length
                        || change.Teams.Any(t => !e.Participants.Any(p => p.Profile.CharacterId == t.CharacterId) || t.Team?.Length > 80)) return Result<CampaignState>.Fail("invalid_teams");
                    e = e with { Participants = e.Participants.Select(p => p with { Profile = p.Profile with { Team = change.Teams.Single(t => t.CharacterId == p.Profile.CharacterId).Team } }).ToArray() };
                }
                else
                {
                    if (!table.Paused || !e.Started || !SafeBoundary(state)) return Result<CampaignState>.Fail("pause_at_safe_boundary");
                    if (change.RuleVersion != CombatEngine.Version) return Result<CampaignState>.Fail("unsupported_rules_version");
                    var validated = CombatValidation.Profiles(state, change.Profiles); if (!validated.IsSuccess) return Result<CampaignState>.Fail(validated.Error!);
                    var profiles = validated.Value!;
                    if (!profiles.Select(p => p.CharacterId).Order().SequenceEqual(e.Participants.Select(p => p.Profile.CharacterId).Order())) return Result<CampaignState>.Fail("migration_participants_changed");
                    // Migração de definições não reposiciona, repara, recarrega ou cura participantes.
                    e = e with { RuleVersion = change.RuleVersion, Participants = e.Participants.Select(p => p with { Profile = profiles.Single(n => n.CharacterId == p.Profile.CharacterId) with { Position = p.Profile.Position } }).ToArray() };
                    if (change.Pins is { } pins)
                    {
                        if (pins.Length > 1000 || pins.Any(p => p is null) || pins.Select(p => p.Id).Distinct().Count() != pins.Length || pins.Any(p => !(state.Assets?.Catalog?.Manifestations ?? []).Any(d => d.Id == p.Id && d.Version == p.Version && d.Verified))) return Result<CampaignState>.Fail("invalid_catalog_pin");
                        if (e.ScopeId is null || !(state.Assets?.Scopes ?? []).Any(s => s.Id == e.ScopeId && s.End is null)) return Result<CampaignState>.Fail("catalog_scope_unavailable");
                        state = state with { Assets = state.Assets! with { Scopes = state.Assets!.Scopes!.Select(s => s.Id == e.ScopeId ? s with { Pins = pins } : s).ToArray() } };
                    }
                }
                var session = new CombatSession(state, e, command, null); session.Event(change.Action == TableAction.SetTeams ? "teams_changed" : "rules_migrated", message: change.Reason);
                return Result<CampaignState>.Success(session.Finish());
            default: return Result<CampaignState>.Fail("invalid_table_command");
        }
    }
    public static CampaignState Restore(CampaignState current, CampaignState saved, Guid command, Guid[] invalidated, string reason)
    {
        if (L09RestorationRules.Barrier(current, saved) is { } l09Barrier) throw new InvalidOperationException(l09Barrier);
        if (L08RestorationRules.Barrier(current, saved) is { } barrier) throw new InvalidOperationException(barrier);
        var preservedPolicyHistory = EnergyPolicyRevisionRules.PreserveForRestore(current, saved);
        if (!preservedPolicyHistory.IsSuccess) throw new InvalidOperationException(preservedPolicyHistory.Error!);
        var restoredCharacters = current.Characters.Select(character =>
        {
            var savedSheet = saved.Characters.Single(old => old.Id == character.Id).Sheet;
            if (savedSheet?.Resources is not { } savedResources) return character with { Sheet = savedSheet };
            var bindings = EnergyPolicyRevisionRules.MergeBindings(character.Id, character.Sheet?.Resources,
                savedResources, preservedPolicyHistory.Value!.EnergyPolicyIdentityBindings);
            if (!bindings.IsSuccess) throw new InvalidOperationException(bindings.Error!);
            return character with { Sheet = savedSheet with { Resources = savedResources with { PolicyBindings = bindings.Value } } };
        }).ToList();
        AssetState? restoredAssets = null;
        if (current.Assets is not null || saved.Assets is not null)
        {
            var liveAssets = current.Assets ?? new AssetState();
            var savedAssets = saved.Assets ?? new AssetState();
            AssetCatalog? catalog = null;
            if (liveAssets.Catalog is not null || savedAssets.Catalog is not null)
            {
                var mergedCatalog = AssetCatalogRules.MergePublished(savedAssets.Catalog ?? new(), liveAssets.Catalog ?? new());
                if (!mergedCatalog.IsSuccess) throw new InvalidOperationException(mergedCatalog.Error!);
                catalog = mergedCatalog.Value;
            }
            var origins = AssetCatalogOriginRules.Preserve(liveAssets, savedAssets, catalog);
            if (!origins.IsSuccess) throw new InvalidOperationException(origins.Error!);
            // Somente catálogo publicado e proveniência imutável sobrevivem.
            // Fontes ativas, ownership, bonds, pins, instâncias e histórico de gameplay voltam ao snapshot.
            restoredAssets = savedAssets with { Catalog = catalog, CatalogOrigins = origins.Value };
        }
        var restored = preservedPolicyHistory.Value! with
        {
            Characters = restoredCharacters,
            Assets = restoredAssets,
            Timeline = saved.Timeline,
            Arena = saved.Arena,
            Encounters = (saved.Encounters ?? []).Select(old =>
            {
                var live = (current.Encounters ?? []).FirstOrDefault(e => e.Id == old.Id);
                return live is null ? old : old with { RandomCursor = Math.Max(old.RandomCursor, live.RandomCursor), Seed = live.Seed, Events = live.Events, Revisions = live.Revisions };
            }).ToArray(),
            Table = (current.Table ?? new()) with { Corrections = [.. current.Table?.Corrections ?? [], new(command, saved.Revision, current.Revision, invalidated, reason)] }
        };
        foreach (var e in restored.Encounters ?? [])
        {
            var session = new CombatSession(restored, e, command, null);
            foreach (var participant in e.Participants) session.Event("correction", target: participant.Profile.CharacterId, message: "Estado corrigido pelo mestre em fronteira segura.");
            restored = session.Finish();
        }
        // Revisões de autorização e conteúdo nunca voltam junto com um snapshot antigo.
        return restored with { Arena = restored.Arena is null ? null : restored.Arena with { Revisions = current.Arena?.Revisions } };
    }
}
