using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

public sealed partial class CampaignService
{
    private sealed record PreparedTable(CampaignState State, TablePreview Preview);
    private static bool Undoable(string action) => action is "Combat" or "Arena" or "Resources" or "Assets" or "ChangeSheet";
    private static string? TablePermission(CampaignState s, Guid actor, CampaignCommand command) => !AccessPolicy.IsMember(s, actor) ? "not_found"
        : !AccessPolicy.IsGameMaster(s, actor) ? "forbidden" : command.TableChange is null ? "invalid_table_command" : null;
    private static string? PauseGuard(CampaignState s, Guid actor, CampaignCommand c)
    {
        if (s.Table?.Paused != true) return null;
        var gm = AccessPolicy.IsGameMaster(s, actor);
        return c.Action switch
        {
            CampaignAction.Combat => gm && c.CombatChange is { } combat && TableRules.CombatArbitration(combat.Action) ? null : "session_paused",
            CampaignAction.Arena => gm && c.ArenaChange?.Action is ArenaAction.SaveMap or ArenaAction.OpenMap or ArenaAction.UpsertEntity or ArenaAction.RemoveEntity or ArenaAction.PlaceToken ? null : "session_paused",
            CampaignAction.Resources => gm && c.ResourceChange is { } resources && !ResourceEngine.IsGlobal(resources.Action) ? null : "session_paused",
            CampaignAction.Assets or CampaignAction.ChangeSheet => gm ? null : "session_paused",
            _ => null
        };
    }
    private static async Task<Result<PreparedTable>> PrepareTable(ICampaignTransaction tx, CampaignState current, Guid command, TableChange c, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(c.Reason) || c.Reason.Length > 1000 || !Enum.IsDefined(c.Action)) return Result<PreparedTable>.Fail("reason_required");
        CampaignState result; var changes = new List<string>(); var dependents = new List<string>();
        if (c.Action == TableAction.Correct)
        {
            if (current.Table?.Paused != true || !TableRules.SafeBoundary(current)) return Result<PreparedTable>.Fail("pause_at_safe_boundary");
            var saved = c.CheckpointRevision is { } revision ? await tx.ReadCheckpoint(revision, ct) : null;
            if (saved is null || !TableRules.SafeBoundary(saved) || saved.Revision >= current.Revision) return Result<PreparedTable>.Fail("checkpoint_unavailable");
            var after = current.Audit.Where(a => a.Sequence > saved.Revision).ToArray();
            if (after.Any(a => !Undoable(a.Action) && a.Action is not ("Table.Pause" or "Table.Resume"))
                || !saved.Characters.Select(c => c.Id).Order().SequenceEqual(current.Characters.Select(c => c.Id).Order())) return Result<PreparedTable>.Fail("correction_barrier");
            // Inclui explicitamente ações dependentes de outros participantes; recibos/eventos não são apagados.
            dependents.AddRange(after.Select(a => $"{a.Sequence}: {current.Members.FirstOrDefault(m => m.UserId == a.ActorId)?.DisplayName ?? "Participante"} · {a.Action}"));
            var commandIds = await tx.CommandsAfter(saved.Revision, ct);
            result = TableRules.Restore(current, saved, command, commandIds, c.Reason);
            changes.Add($"Restaurar estado de jogo da revisão {saved.Revision}; manter permissões, auditoria e recibos atuais. Rolagens consumidas não serão reutilizadas.");
            changes.Add($"Tempo: {current.Timeline?.Seconds ?? 0} → {saved.Timeline?.Seconds ?? 0} segundos; inventário, mapa e turnos retornam juntos.");
        }
        else
        {
            var applied = TableRules.Apply(current, command, c); if (!applied.IsSuccess) return Result<PreparedTable>.Fail(applied.Error!); result = applied.Value!;
            changes.Add(c.Action switch { TableAction.Pause => "Pausar ações voluntárias; conservar reação e trajetória pendentes.", TableAction.Resume => "Retomar da mesma janela, posição e recursos.",
                TableAction.MigrateEncounter => "Aplicar perfis e revisões escolhidos aos próximos usos; conservar HP, saldos, integridade, iniciativa, posição, custos gastos e manifestações já ativas.",
                TableAction.SetTeams => "Atualizar alianças táticas e invalidar prévias anteriores.", _ => "Atualizar controle desta ficha; revalidar projeções e conexões abertas." });
            if (c.Action == TableAction.MigrateEncounter)
            {
                var old = CombatEngine.Find(current, c.EncounterId)!; var next = CombatEngine.Find(result, c.EncounterId)!;
                foreach (var p in old.Participants) changes.Add($"{current.Characters.Single(ch => ch.Id == p.Profile.CharacterId).Name}: perfis {NavigationService.Fingerprint(p.Profile)[..12]} → {NavigationService.Fingerprint(next.Participants.Single(n => n.Profile.CharacterId == p.Profile.CharacterId).Profile)[..12]}");
                foreach (var pin in c.Pins ?? []) changes.Add($"Próximos usos de {pin.Id}: revisão {pin.Version}; instâncias ativas conservadas.");
            }
        }
        foreach (var before in current.Characters)
        {
            var next = result.Characters.Single(c => c.Id == before.Id);
            if (JsonSerializer.Serialize(before.Sheet) != JsonSerializer.Serialize(next.Sheet)) changes.Add($"{before.Name}: HP {before.Sheet?.CurrentHp} → {next.Sheet?.CurrentHp}; Energy {before.Sheet?.CurrentEnergy} → {next.Sheet?.CurrentEnergy}.");
        }
        var approval = NavigationService.Fingerprint(new { current.Revision, Change = c with { Approval = null } });
        return Result<PreparedTable>.Success(new(result, new("Confira os efeitos e as ações dependentes antes de confirmar. Motivo registrado: " + c.Reason, approval, changes.ToArray(), dependents.ToArray())));
    }
    public async Task<Result<TablePreview>> PreviewTable(Guid campaign, UserIdentity actor, CampaignCommand command, CancellationToken ct = default)
    {
        await using var tx = await store.Begin(campaign, ct); var permission = TablePermission(tx.State, actor.Id, command);
        if (permission is not null) return Result<TablePreview>.Fail(permission);
        if (command.ExpectedRevision != tx.State.Revision) return Result<TablePreview>.Fail("stale_revision");
        var result = await PrepareTable(tx, tx.State, command.CommandId, command.TableChange!, ct);
        return result.IsSuccess ? Result<TablePreview>.Success(result.Value!.Preview) : Result<TablePreview>.Fail(result.Error!);
    }
    public async Task<Result<TableCheckpoint[]>> TableCheckpoints(Guid campaign, UserIdentity actor, CancellationToken ct = default)
    {
        await using var tx = await store.Begin(campaign, ct);
        if (!AccessPolicy.IsMember(tx.State, actor.Id)) return Result<TableCheckpoint[]>.Fail("not_found");
        if (!AccessPolicy.IsGameMaster(tx.State, actor.Id)) return Result<TableCheckpoint[]>.Fail("forbidden");
        var barrier = tx.State.Audit.Where(a => !Undoable(a.Action) && a.Action is not ("Table.Pause" or "Table.Resume")).Select(a => a.Sequence).DefaultIfEmpty(0).Max();
        return Result<TableCheckpoint[]>.Success((await tx.Checkpoints(ct)).Where(c => c.Revision >= barrier).ToArray());
    }
}
