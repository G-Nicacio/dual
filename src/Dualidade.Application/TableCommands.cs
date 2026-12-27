using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

public sealed partial class CampaignService
{
    private sealed record PreparedTable(CampaignState State, TablePreview Preview);
    private static bool Undone(string action) => action is "Combat" or "Arena" or "Resources" or "Assets" or "ChangeSheet";
    // A correção pode atravessar o que ela desfaz e o que ela nem toca: TableRules.Restore parte do estado
    // atual, então nome, notas, registros, convites e pausa continuam como estão. Permissões, conhecimento,
    // membros, catálogos e fichas novas seguem sendo barreira.
    private static bool Crossable(string action) => Undone(action)
        || action is nameof(CampaignAction.EditCharacter) or nameof(CampaignAction.RenameCampaign) or nameof(CampaignAction.CreateEntry) or nameof(CampaignAction.EditEntry)
        or nameof(CampaignAction.CreateInvite) or nameof(CampaignAction.RevokeInvite) or "Table.Pause" or "Table.Resume";
    private static string? TablePermission(CampaignState s, Guid actor, CampaignCommand command) => !AccessPolicy.IsMember(s, actor) ? "not_found"
        : !AccessPolicy.IsGameMaster(s, actor) ? "forbidden" : command.TableChange is null ? "invalid_table_command" : null;
    private static string? PauseGuard(CampaignState s, Guid actor, CampaignCommand c)
    {
        if ((s.Encounters ?? []).Any(e => e.Pending?.Kind == "racial-enclosure") && AccessPolicy.IsGameMaster(s, actor)
            && c.Action == CampaignAction.Arena && c.ArenaChange?.Action is ArenaAction.UpsertEntity or ArenaAction.RemoveEntity or ArenaAction.PlaceToken) return null;
        if ((s.Encounters ?? []).Any(e => e.DivineMaintenance is not null || e.RegenerationWindow is not null || e.AnatomyProtections is not null || e.DamageReroll is not null || e.Pending?.Kind is "racial-enclosure" or "racial-manifestation")
            && c.Action is CampaignAction.Resources or CampaignAction.Assets or CampaignAction.ChangeSheet or CampaignAction.Arena or CampaignAction.Economy or CampaignAction.Cybernetics or CampaignAction.Ritual
                or CampaignAction.ImportTalents or CampaignAction.ImportMasteries or CampaignAction.SetMasteryCosts)
            return "combat_resolution_pending";
        if (s.Table?.Paused != true) return null;
        var gm = AccessPolicy.IsGameMaster(s, actor);
        return c.Action switch
        {
            CampaignAction.Combat => gm && c.CombatChange is { } combat && TableRules.CombatArbitration(combat.Action) ? null : "session_paused",
            CampaignAction.Arena => gm && c.ArenaChange?.Action is ArenaAction.SaveMap or ArenaAction.OpenMap or ArenaAction.UpsertEntity or ArenaAction.RemoveEntity or ArenaAction.PlaceToken or ArenaAction.Cancel ? null : "session_paused",
            CampaignAction.Resources => gm && c.ResourceChange is { } resources && !ResourceEngine.IsGlobal(resources.Action) ? null : "session_paused",
            CampaignAction.Assets or CampaignAction.ChangeSheet or CampaignAction.Economy or CampaignAction.Cybernetics or CampaignAction.Check or CampaignAction.Ritual => gm ? null : "session_paused",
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
            if (after.Any(a => !Crossable(a.Action))
                || !saved.Characters.Select(c => c.Id).Order().SequenceEqual(current.Characters.Select(c => c.Id).Order())) return Result<PreparedTable>.Fail("correction_barrier");
            if (L09RestorationRules.Barrier(current, saved) is { } l09Barrier) return Result<PreparedTable>.Fail(l09Barrier);
            if (L08RestorationRules.Barrier(current, saved) is { } l08Barrier) return Result<PreparedTable>.Fail(l08Barrier);
            // Não atravessar uma concessão irreversível, nem restaurar um flag legado divergente.
            if (current.Characters.Any(ch =>
            {
                var old = saved.Characters.Single(s => s.Id == ch.Id).Sheet;
                return ch.Sheet?.AvatarAcquisition != old?.AvatarAcquisition
                    || (ch.Sheet?.Secrets.Access?.Avatar == true) != (old?.Secrets.Access?.Avatar == true);
            })) return Result<PreparedTable>.Fail("avatar_correction_barrier");
            // Visibilidade é uma autorização, não deve ser reaberta por restauração genérica.
            if (current.Characters.Any(ch => (ch.Sheet?.Disclosure ?? SheetDisclosure.None)
                != (saved.Characters.Single(s => s.Id == ch.Id).Sheet?.Disclosure ?? SheetDisclosure.None)))
                return Result<PreparedTable>.Fail("disclosure_correction_barrier");
            // Assimilação é irreversível, inclusive quando a identidade foi registrada inicialmente nesse estágio.
            if (current.Characters.Any(ch =>
            {
                var old = saved.Characters.Single(s => s.Id == ch.Id).Sheet;
                return ch.Sheet is { RacialIdentity.Stage: HybridStage.Assimilation } sheet
                    && (old?.RacialIdentity != sheet.RacialIdentity || old?.AssimilationHistory != sheet.AssimilationHistory);
            })) return Result<PreparedTable>.Fail("assimilation_correction_barrier");
            // Não restaurar uma concessão excepcional já consumida nem reabrir sua integridade.
            if (current.Characters.Any(ch => ch.Sheet?.Resurgence != saved.Characters.Single(s => s.Id == ch.Id).Sheet?.Resurgence))
                return Result<PreparedTable>.Fail("resurgence_correction_barrier");
            // Não apagar uma escolha fixa da Aceitação por restauração genérica de snapshot.
            if (current.Characters.Any(ch => ch.Sheet?.AcceptanceCapacities is { } choices
                && (saved.Characters.Single(s => s.Id == ch.Id).Sheet?.AcceptanceCapacities is not { } previous
                    || !choices.SequenceEqual(previous))))
                return Result<PreparedTable>.Fail("acceptance_correction_barrier");
            // Conhecimento confirmado não pode ser apagado por correção genérica.
            if (current.Characters.Any(ch => !VoxLearningRules.SameKnowledge(ch.Sheet?.VoxKnowledge,
                saved.Characters.Single(s => s.Id == ch.Id).Sheet?.VoxKnowledge)))
                return Result<PreparedTable>.Fail("vox_knowledge_correction_barrier");
            if (current.Characters.Any(ch => ch.Sheet?.VoxMasterBonusUsed != saved.Characters.Single(s => s.Id == ch.Id).Sheet?.VoxMasterBonusUsed))
                return Result<PreparedTable>.Fail("vox_master_bonus_correction_barrier");
            // Não ressuscitar recitação interrompida, nem devolver ações investidas por correção genérica.
            if ((current.Assets?.Recitations?.Length ?? 0) > 0 || (saved.Assets?.Recitations?.Length ?? 0) > 0)
                return Result<PreparedTable>.Fail("vox_recitation_correction_barrier");
            // Inclui explicitamente ações dependentes de outros participantes; recibos/eventos não são apagados.
            dependents.AddRange(after.Select(a => $"{a.Sequence}: {current.Members.FirstOrDefault(m => m.UserId == a.ActorId)?.DisplayName ?? "Participante"} · {a.Action}{(a.Detail is null ? "" : "." + a.Detail)}{(a.TargetId is { } target ? " · " + current.Characters.FirstOrDefault(c => c.Id == target)?.Name : "")}{(Undone(a.Action) ? "" : " · mantida")}"));
            var commandIds = await tx.CommandsAfter(saved.Revision, ct);
            try { result = TableRules.Restore(current, saved, command, commandIds, c.Reason); }
            catch (InvalidOperationException error) { return Result<PreparedTable>.Fail(error.Message); }
            changes.Add($"Restaurar estado de jogo da revisão {saved.Revision}; manter permissões, auditoria e recibos atuais. Rolagens consumidas não serão reutilizadas.");
            changes.Add($"Tempo: {current.Timeline?.Seconds ?? 0} → {saved.Timeline?.Seconds ?? 0} segundos; inventário, mapa e turnos retornam juntos.");
        }
        else
        {
            var applied = TableRules.Apply(current, command, c); if (!applied.IsSuccess) return Result<PreparedTable>.Fail(applied.Error!); result = applied.Value!;
            changes.Add(c.Action switch
            {
                TableAction.Pause => "Pausar ações voluntárias; conservar reação e trajetória pendentes.",
                TableAction.Resume => "Retomar da mesma janela, posição e recursos.",
                TableAction.MigrateEncounter => "Aplicar perfis e revisões escolhidos aos próximos usos; conservar HP, saldos, integridade, iniciativa, posição, custos gastos e manifestações já ativas.",
                TableAction.SetTeams => "Atualizar alianças táticas e invalidar prévias anteriores.",
                _ => "Atualizar controle desta ficha; revalidar projeções e conexões abertas."
            });
            if (c.Action == TableAction.SetController) changes.Add($"{(c.Control ? "Atribuir" : "Revogar")} controle de {current.Characters.Single(ch => ch.Id == c.CharacterId).Name} para {current.Members.Single(m => m.UserId == c.UserId).DisplayName}.");
            foreach (var team in c.Action == TableAction.SetTeams ? c.Teams! : []) changes.Add($"{current.Characters.Single(ch => ch.Id == team.CharacterId).Name}: aliança {team.Team ?? "sem aliança"}.");
            if (c.Action == TableAction.MigrateEncounter)
            {
                changes.Add("Versão executável do encontro: " + c.RuleVersion);
                var old = CombatEngine.Find(current, c.EncounterId)!; var next = CombatEngine.Find(result, c.EncounterId)!;
                foreach (var p in old.Participants)
                    foreach (var field in typeof(CombatProfile).GetProperties())
                    {
                        var before = JsonSerializer.Serialize(field.GetValue(p.Profile)); var after = JsonSerializer.Serialize(field.GetValue(next.Participants.Single(n => n.Profile.CharacterId == p.Profile.CharacterId).Profile));
                        if (before != after) changes.Add($"{current.Characters.Single(ch => ch.Id == p.Profile.CharacterId).Name} · {field.Name}: {before} → {after}");
                    }
                foreach (var pin in c.Pins ?? []) changes.Add($"Próximos usos de {pin.Id}: revisão {pin.Version}; instâncias ativas conservadas.");
            }
        }
        foreach (var before in current.Characters)
        {
            var next = result.Characters.Single(c => c.Id == before.Id);
            if (JsonSerializer.Serialize(before.Sheet) != JsonSerializer.Serialize(next.Sheet)) changes.Add($"{before.Name}: HP {before.Sheet?.CurrentHp} → {next.Sheet?.CurrentHp}; Energy {before.Sheet?.CurrentEnergy} → {next.Sheet?.CurrentEnergy}; nível {before.Sheet?.Level} → {next.Sheet?.Level}. Alocações, políticas e demais dados da ficha retornam ao estado escolhido.");
        }
        if (c.Action == TableAction.Correct)
        {
            foreach (var encounter in result.Encounters ?? [])
                foreach (var p in encounter.Participants)
                {
                    var old = (current.Encounters ?? []).FirstOrDefault(e => e.Id == encounter.Id)?.Participants.FirstOrDefault(n => n.Profile.CharacterId == p.Profile.CharacterId);
                    if (old is null) continue;
                    var name = current.Characters.Single(ch => ch.Id == p.Profile.CharacterId).Name;
                    if (old.Profile.Position != p.Profile.Position) changes.Add($"{name}: posição {old.Profile.Position} → {p.Profile.Position}.");
                    if (JsonSerializer.Serialize(old.Conditions) != JsonSerializer.Serialize(p.Conditions)) changes.Add($"{name}: condições [{string.Join(", ", (old.Conditions ?? []).Select(n => n.DefinitionId))}] → [{string.Join(", ", (p.Conditions ?? []).Select(n => n.DefinitionId))}].");
                    if (old.ReactionsUsed != p.ReactionsUsed) changes.Add($"{name}: reações usadas {old.ReactionsUsed} → {p.ReactionsUsed}.");
                }
            var oldTurn = CombatEngine.Find(current, null)?.Turn; var nextTurn = CombatEngine.Find(result, null)?.Turn;
            if (JsonSerializer.Serialize(oldTurn) != JsonSerializer.Serialize(nextTurn)) changes.Add($"Turno: principal disponível {oldTurn?.MainAvailable} → {nextTurn?.MainAvailable}; bônus {oldTurn?.BonusAvailable} → {nextTurn?.BonusAvailable}; movimento gasto {oldTurn?.MovementSpent} → {nextTurn?.MovementSpent}.");
            // A prévia é reservada ao mestre. Restaurar uma instância também restaura
            // sua proveniência, efeitos aplicados e agenda, não apenas o saldo da ficha.
            static string Status(ManifestationInstance? instance) => instance is null ? "ausente" : instance.Status == InstanceStatus.Active ? "ativa" : "encerrada";
            foreach (var id in (current.Assets?.Instances ?? []).Select(i => i.Id).Union((result.Assets?.Instances ?? []).Select(i => i.Id)))
            {
                var old = (current.Assets?.Instances ?? []).FirstOrDefault(i => i.Id == id);
                var next = (result.Assets?.Instances ?? []).FirstOrDefault(i => i.Id == id);
                if (JsonSerializer.Serialize(old) != JsonSerializer.Serialize(next))
                    changes.Add($"Manifestação {id}: {Status(old)} → {Status(next)}; instância, efeitos e proveniência retornam ao checkpoint.");
            }
            static string Time(decimal? seconds) => seconds?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "—";
            var oldSeals = current.Assets?.CapabilitySeals ?? [];
            var nextSeals = result.Assets?.CapabilitySeals ?? [];
            foreach (var id in oldSeals.Select(seal => seal.Id).Union(nextSeals.Select(seal => seal.Id)))
            {
                var old = oldSeals.FirstOrDefault(seal => seal.Id == id);
                var next = nextSeals.FirstOrDefault(seal => seal.Id == id);
                if (old != next)
                    changes.Add($"Selo {id}: {(old is null ? "ausente" : old.DefinitionId)} → {(next is null ? "ausente" : next.DefinitionId)}; expiração {Time(old?.ExpiresAt)} → {Time(next?.ExpiresAt)}; liberação {Time(old?.ReleasedAt)} → {Time(next?.ReleasedAt)}.");
            }
            var oldSchedules = (current.Timeline?.Effects ?? []).Where(e => e.ManifestationInstanceId is not null).ToArray();
            var nextSchedules = (result.Timeline?.Effects ?? []).Where(e => e.ManifestationInstanceId is not null).ToArray();
            foreach (var id in oldSchedules.Select(e => e.Id).Union(nextSchedules.Select(e => e.Id)))
            {
                var old = oldSchedules.FirstOrDefault(e => e.Id == id);
                var next = nextSchedules.FirstOrDefault(e => e.Id == id);
                if (JsonSerializer.Serialize(old) != JsonSerializer.Serialize(next))
                    changes.Add($"Agenda {id}: próxima manutenção {Time(old?.NextMaintenanceAt)} → {Time(next?.NextMaintenanceAt)}; expiração {Time(old?.ExpiresAt)} → {Time(next?.ExpiresAt)} segundos; política fixada restaurada.");
            }
            foreach (var id in (current.Assets?.Items ?? []).Select(i => i.Id).Union((result.Assets?.Items ?? []).Select(i => i.Id)))
            {
                var old = (current.Assets?.Items ?? []).FirstOrDefault(i => i.Id == id); var next = (result.Assets?.Items ?? []).FirstOrDefault(i => i.Id == id);
                if (JsonSerializer.Serialize(old) != JsonSerializer.Serialize(next)) changes.Add($"Item {next?.Name ?? old!.Name}: unidades {old?.Quantity ?? 0} → {next?.Quantity ?? 0}; integridade vigente {(old is null ? null : InventoryRules.EffectiveIntegrity(old))} → {(next is null ? null : InventoryRules.EffectiveIntegrity(next))}.");
            }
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
        var barrier = tx.State.Audit.Where(a => !Crossable(a.Action)).Select(a => a.Sequence).DefaultIfEmpty(0).Max();
        return Result<TableCheckpoint[]>.Success((await tx.Checkpoints(ct)).Where(c => c.Revision >= barrier).ToArray());
    }
}
