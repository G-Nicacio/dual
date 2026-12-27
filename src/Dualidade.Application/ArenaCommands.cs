using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

public sealed partial class CampaignService
{
    private static string? ArenaPermission(CampaignState s, Guid actor, CampaignCommand command)
    {
        if (!AccessPolicy.IsMember(s, actor)) return "not_found";
        if (command.ArenaChange is not { } c || !Enum.IsDefined(c.Action)) return "invalid_arena_command";
        var gm = AccessPolicy.IsGameMaster(s, actor);
        if (gm) return string.IsNullOrWhiteSpace(c.Reason) ? "reason_required" : null;
        if (c.Action is not (ArenaAction.Move or ArenaAction.MoveAndAttack or ArenaAction.Continue or ArenaAction.Cancel or ArenaAction.Teleport or ArenaAction.Jump or ArenaAction.Pass)) return "forbidden";
        if (c.ActorId is not { } id || !s.Characters.Any(ch => ch.Id == id && AccessPolicy.CanView(s, actor, ch))) return "not_found";
        if (!AccessPolicy.CanControl(s, actor, id)) return "forbidden";
        if (c.Mode == NavigationMode.Fly && s.Arena?.Instance is { } flightMap && flightMap.Profiles.Single(p => p.CharacterId == id).RacialFlight is { } flightPin
            && !RacialArsenalProjection.Known(s, actor, CombatEngine.Find(s, flightMap.EncounterId)!.Participants.Single(p => p.Profile.CharacterId == id).Profile).Contains(flightPin)) return "spatial_action_unavailable";
        if (command.TargetId != id || command.UserId is not null || command.Name is not null || command.GmNotes is not null || command.SheetChange is not null || command.ResourceChange is not null || command.AssetChange is not null || command.CombatChange is not null
            || c.Definition is not null || c.Profiles is not null || c.Entity is not null || c.EntityId is not null || c.MapId is not null || c.MapVersion is not null || c.EncounterId is not null || c.Reason is not null) return "forbidden";
        if (s.Arena?.Instance is not { } map || !map.Profiles.Any(p => p.CharacterId == id)) return "not_found";
        if (c.Action == ArenaAction.Teleport && (map.Profiles.Single(p => p.CharacterId == id).TeleportEnergyPolicyIds ?? []).Any(policy => !(s.Characters.Single(ch => ch.Id == id).Sheet?.Resources?.Policies ?? []).Any(p => p.Id == policy && p.KnownToController))) return "spatial_teleport_unavailable";
        if (c.TargetId is { } target && (!s.Characters.Any(ch => ch.Id == target && AccessPolicy.CanView(s, actor, ch)) || !ArenaProjection.CanLocate(s, actor, target))) return "not_found";
        if (c.AttackId is { } attack)
        {
            var e = CombatEngine.Find(s, map.EncounterId); var p = e?.Participants.FirstOrDefault(p => p.Profile.CharacterId == id);
            var known = p?.Profile.Attacks.FirstOrDefault(a => a.Id == attack && a.KnownToController);
            if (known is null || (known.EnergyPolicyIds ?? []).Any(policy => !(s.Characters.Single(ch => ch.Id == id).Sheet?.Resources?.Policies ?? []).Any(p => p.Id == policy && p.KnownToController))) return "combat_attack_unavailable";
        }
        return null;
    }
    public async Task<Result<ArenaPreview>> PreviewArena(Guid campaign, UserIdentity actor, CampaignCommand command, CancellationToken ct = default)
    {
        await using var tx = await store.Begin(campaign, ct); var s = tx.State;
        var permission = ArenaPermission(s, actor.Id, command); if (permission is not null) return Result<ArenaPreview>.Fail(permission);
        var paused = PauseGuard(s, actor.Id, command); if (paused is not null) return Result<ArenaPreview>.Fail(paused);
        if (command.ExpectedRevision != ArenaProjection.Revision(s, actor.Id)) return Result<ArenaPreview>.Fail("stale_revision");
        var c = command.ArenaChange!;
        if (c.Action is ArenaAction.SaveMap or ArenaAction.OpenMap or ArenaAction.UpsertEntity or ArenaAction.RemoveEntity or ArenaAction.PlaceToken)
        {
            var result = ArenaRules.Admin(s, c);
            return result.IsSuccess ? Result<ArenaPreview>.Success(new(ArenaProjection.Project(result.Value!, actor.Id), null, [], "Confira os volumes, visibilidade e capacidades antes de confirmar. Nenhuma alteração foi gravada.")) : Result<ArenaPreview>.Fail(result.Error!);
        }
        if (c.Action == ArenaAction.Cancel)
            return s.Arena?.Instance?.Trajectory?.ActorId == c.ActorId ? Result<ArenaPreview>.Success(new(ArenaProjection.Project(s, actor.Id), null, [], "Cancelar conserva eventos e movimento já executados.")) : Result<ArenaPreview>.Fail("spatial_trajectory_pending");
        if (s.Arena?.Instance is null) return Result<ArenaPreview>.Fail("spatial_map_unavailable");
        var scene = ArenaProjection.Scene(s, actor.Id); var planned = ArenaRules.Plan(s, c, scene, ArenaProjection.NavigationKnowledge(s, actor.Id));
        if (!planned.IsSuccess) return Result<ArenaPreview>.Fail(planned.Error!);
        var participant = CombatValidation.Participant(CombatEngine.Find(s, s.Arena.Instance.EncounterId)!, planned.Value!.ActorId);
        var sheet = CombatValidation.Sheet(s, planned.Value.ActorId); CombatCost? actionCost = null; decimal energy = 0, vital = 0; LifeState? life = null; StrahlBenefits? benefits = null;
        if (c.Action == ArenaAction.Teleport)
        {
            var profile = s.Arena.Instance.Profiles.Single(p => p.CharacterId == c.ActorId); actionCost = profile.TeleportActionCost;
            energy = sheet.CurrentEnergy!.Value - CombatValidation.Payment(sheet, profile.TeleportEnergyPolicyIds, participant.CrimsonRounds > 0, s).Value!.CurrentEnergy!.Value;
        }
        else if (planned.Value.AttackId is { } attackId && !planned.Value.Partial)
        {
            var attack = participant.Profile.Attacks.Single(a => a.Id == attackId); actionCost = FollowStrikes.Cost(c.Follow, attack.Cost);
            if (attack.Strahl is not null)
            {
                var paid = StrahlRules.Prepare(sheet, attack, participant.CrimsonRounds > 0, s.Timeline?.Seconds ?? 0, TalentExecutorRules.ExecutableRevisions(s), c.StrahlAmplified, s).Value!;
                energy = paid.OwnCost; vital = paid.VitalCost; life = StrahlRules.LifeAfter(sheet, vital);
                benefits = StrahlTalentRules.Benefits(s, CombatEngine.Find(s, s.Arena.Instance.EncounterId)!,
                    new("preview", participant.Profile.CharacterId, planned.Value.TargetId, attackId, StrahlAmplified: c.StrahlAmplified), actorPosition: planned.Value.Path[^1]);
            }
            else energy = sheet.CurrentEnergy!.Value - CombatValidation.Payment(sheet, attack.EnergyPolicyIds, participant.CrimsonRounds > 0, s).Value!.CurrentEnergy!.Value;
        }
        return Result<ArenaPreview>.Success(new(ArenaProjection.Project(s, actor.Id), planned.Value, [], "Prévia do mapa percebido. Confirme o trajeto, custo e riscos conhecidos. A execução pode interromper; nenhuma rota diferente será tomada sem nova confirmação.", energy, actionCost, vital, life, benefits));
    }
    public async Task<Result<Position3[]>> ReachableArena(Guid campaign, UserIdentity actor, Guid character, NavigationMode mode, CancellationToken ct = default)
    {
        await using var tx = await store.Begin(campaign, ct); var s = tx.State;
        if (!AccessPolicy.IsMember(s, actor.Id) || !s.Characters.Any(c => c.Id == character && AccessPolicy.CanView(s, actor.Id, c))) return Result<Position3[]>.Fail("not_found");
        if (!AccessPolicy.CanControl(s, actor.Id, character)) return Result<Position3[]>.Fail("forbidden");
        var map = s.Arena?.Instance; var e = CombatEngine.Find(s, map?.EncounterId);
        if (map is null || e is null || e.Turn?.CharacterId != character || !Enum.IsDefined(mode)) return Result<Position3[]>.Fail("spatial_map_unavailable");
        var profile = ReviewedMobility.Profile(s, CombatValidation.Sheet(s, character), RacialCapabilityRules.FlightProfile(s, e, map.Profiles.Single(p => p.CharacterId == character)));
        if (profile.RacialFlight is { } flightPin && mode == NavigationMode.Fly && !AccessPolicy.IsGameMaster(s, actor.Id) && !RacialArsenalProjection.Known(s, actor.Id, e.Participants.Single(p => p.Profile.CharacterId == character).Profile).Contains(flightPin)) return Result<Position3[]>.Fail("spatial_action_unavailable");
        if (!profile.Modes.Contains(mode)) return Result<Position3[]>.Fail("spatial_invalid_plan");
        var scene = ArenaProjection.Scene(s, actor.Id);
        if (RacialCapabilityRules.FlightLossNeedsArbitration(e, profile, scene)) return Result<Position3[]>.Fail("racial_flight_loss_requires_arbitration");
        var participant = CombatValidation.Participant(e, character);
        var available = CombatValidation.Living(CombatValidation.Sheet(s, character)) && !CombatValidation.Restricted(participant, ActionRestriction.Body | ActionRestriction.Movement) ? CombatMovement.Remaining(s, e) : 0;
        return NavigationService.Reachable(scene, profile, mode, available, NavigationService.ActorFactor(e, character), SpatialMovement.Dragged(s, e, character, scene, ArenaProjection.NavigationKnowledge(s, actor.Id)));
    }
    private static Result<CampaignState> ApplyArena(CampaignState state, Guid actor, CampaignCommand command)
    {
        var c = command.ArenaChange!;
        if (c.Action is ArenaAction.SaveMap or ArenaAction.OpenMap or ArenaAction.UpsertEntity or ArenaAction.RemoveEntity or ArenaAction.PlaceToken) return ArenaRules.Admin(state, c);
        if (state.Arena?.Instance is null) return Result<CampaignState>.Fail("spatial_map_unavailable");
        if (c.Action == ArenaAction.Cancel)
        {
            try { return Result<CampaignState>.Success(SpatialExecution.Cancel(state, command.CommandId, c.ActorId!.Value)); }
            catch (InvalidOperationException) { return Result<CampaignState>.Fail("spatial_trajectory_pending"); }
        }
        var scene = ArenaProjection.Scene(state, actor); var plan = ArenaRules.Plan(state, c, scene, ArenaProjection.NavigationKnowledge(state, actor));
        if (!plan.IsSuccess) return Result<CampaignState>.Fail(plan.Error!);
        var profile = state.Arena.Instance.Profiles.Single(p => p.CharacterId == c.ActorId);
        return SpatialExecution.Apply(state, command.CommandId, c, plan.Value!, NavigationService.SceneFingerprint(scene, profile));
    }
}
