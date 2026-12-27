using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules;

public static class ArenaRules
{
    public const string Version = "arena-1";
    public static bool Attached(CampaignState s, Encounter e) => s.Arena?.Instance?.EncounterId == e.Id;
    public static bool Dimensions(BodyDimensions? b) => b is { Width: > 0, Depth: > 0, Height: > 0 };
    public static bool EntityValid(SpatialEntity e) => e is not null && AssetCatalogRules.Text(e.Id, 100) && AssetCatalogRules.Text(e.Name, 100)
        && AssetCatalogRules.Text(e.Source) && e.Position is not null && Dimensions(e.Body) && e.TerrainMultiplier >= 1 && e.CoverBonus is 0 or 2 or 5
        && (e.Rupture is null || e.Integrity is >= 0 && e.Rupture.ReferenceCost >= 0 && e.Rupture.MaximumIntegrity >= e.Integrity && e.Rupture.Difficulty >= 0 && AssetCatalogRules.Text(e.Rupture.Id) && AssetCatalogRules.Text(e.Rupture.Source) && AssetCatalogRules.Text(e.Rupture.Reason))
        && (!e.ConventionalDifficultTerrain || ReviewedMobility.ConventionalTerrain(e))
        && e.Integrity is not < 0 && (e.TerrainMode is null || Enum.IsDefined(e.TerrainMode.Value))
        && (e.Trigger is null || AssetCatalogRules.Text(e.Trigger.Id, 100) && AssetCatalogRules.Text(e.Trigger.Source)
            && (e.Trigger.Condition is null || CombatValidation.Condition(e.Trigger.Condition))
            && (e.Trigger.Damage ?? []).All(d => d is not null && d.Amount >= 0 && Enum.IsDefined(d.Type) && ((int)d.Restrictions & ~7) == 0));
    public static bool DefinitionValid(MapDefinition d) => d is not null && AssetCatalogRules.Text(d.Id, 100) && AssetCatalogRules.Text(d.Version, 100)
        && AssetCatalogRules.Text(d.Name, 100) && AssetCatalogRules.Text(d.Source) && d.Bounds?.Minimum is not null && d.Bounds.Maximum is not null
        && d.Bounds.Maximum.X > d.Bounds.Minimum.X && d.Bounds.Maximum.Y > d.Bounds.Minimum.Y && d.Bounds.Maximum.Z > d.Bounds.Minimum.Z
        && d.Settings is { Resolution: >= .1m and <= 10, Tolerance: > 0 and <= .001m, MaximumNodes: >= 100 and <= 250000 }
        && d.Entities is { Length: <= 2000 } && d.Entities.All(EntityValid) && d.Entities.Select(e => e.Id).Distinct().Count() == d.Entities.Length;
    public static Result<CampaignState> Admin(CampaignState original, ArenaChange c)
    {
        try
        {
            if (!Enum.IsDefined(c.Action) || !AssetCatalogRules.Text(c.Reason)) return Result<CampaignState>.Fail("invalid_arena_command");
            if (c.StrahlAmplified) return Result<CampaignState>.Fail("invalid_strahl_choice");
            if (c.UsePerk || c.CyberId is not null || c.CyberEnergy || c.Heavy != HeavyStrike.None || c.Follow != FollowStrike.None) return Result<CampaignState>.Fail("invalid_arena_command");
            var arena = original.Arena ?? new([]);
            if (c.Action == ArenaAction.SaveMap)
            {
                if (c.Definition is not { } definition || !DefinitionValid(definition)) return Result<CampaignState>.Fail("invalid_spatial_map");
                var prior = arena.Definitions.FirstOrDefault(d => d.Id == definition.Id && d.Version == definition.Version);
                if (prior is not null && JsonSerializer.Serialize(prior) != JsonSerializer.Serialize(definition)) return Result<CampaignState>.Fail("catalog_revision_conflict");
                return Result<CampaignState>.Success(original with { Arena = arena with { Definitions = [.. arena.Definitions.Where(d => d.Id != definition.Id || d.Version != definition.Version), definition] } });
            }
            if (c.Action == ArenaAction.OpenMap)
            {
                if (arena.Instance?.Trajectory is not null) return Result<CampaignState>.Fail("spatial_trajectory_pending");
                var definition = arena.Definitions.FirstOrDefault(d => d.Id == c.MapId && d.Version == c.MapVersion);
                var e = CombatEngine.Find(original, c.EncounterId);
                if (definition is null || e is null || e.Ended || e.Pending is not null || c.Profiles is null || c.Profiles.Any(p => p is null) || c.Profiles.Length != e.Participants.Length
                    || c.Profiles.Select(p => p.CharacterId).Distinct().Count() != c.Profiles.Length) return Result<CampaignState>.Fail("invalid_spatial_map");
                foreach (var profile in c.Profiles)
                    if (!e.Participants.Any(p => p.Profile.CharacterId == profile.CharacterId) || !Dimensions(profile.Body) || !AssetCatalogRules.Text(profile.Source)
                        || profile.RacialFlightMultiplier is not null || profile.ReviewedLightSteps || profile.IgnoresDifficultTerrain || profile.Modes is not { Length: > 0 and <= 4 } || !profile.Modes.All(Enum.IsDefined) || profile.Modes.Distinct().Count() != profile.Modes.Length
                        || profile.TeleportRange is <= 0 || profile.TeleportCost is < 0 || profile.TeleportRange.HasValue != profile.TeleportCost.HasValue || profile.VisionRange is <= 0 || profile.PublicThreatRange is < 0)
                        return Result<CampaignState>.Fail("invalid_navigation_profile");
                if (c.Profiles.Any(p => p.TeleportRange.HasValue && (p.TeleportActionCost is null || !Enum.IsDefined(p.TeleportActionCost.Value)))) return Result<CampaignState>.Fail("invalid_navigation_profile");
                var next = original with { Arena = arena with { Instance = new(definition with { Entities = [.. definition.Entities.Select(ObjectRules.Furnish)] }, e.Id, c.Profiles, []) } };
                var scene = PerceptionService.Scene(next, e);
                if (scene.Tokens.Any(t => !SpatialService.Destination(scene, c.Profiles.Single(p => p.CharacterId == t.CharacterId), t.Position))) return Result<CampaignState>.Fail("spatial_invalid_placement");
                return Result<CampaignState>.Success(next);
            }
            if (arena.Instance is not { } map || CombatEngine.Find(original, map.EncounterId) is not { } encounter) return Result<CampaignState>.Fail("spatial_map_unavailable");
            if (c.Action is ArenaAction.UpsertEntity or ArenaAction.RemoveEntity)
            {
                var entity = c.Action == ArenaAction.RemoveEntity ? PerceptionService.Entities(map).FirstOrDefault(e => e.Id == c.EntityId) : c.Entity;
                if (entity is null || !EntityValid(entity)) return Result<CampaignState>.Fail("invalid_spatial_entity");
                if (c.Action == ArenaAction.UpsertEntity && entity.Rupture?.ItemId is { } itemId)
                {
                    var bound = RacialMundaneRules.BindItemApproval(original, encounter, entity, itemId);
                    if (!bound.IsSuccess) return Result<CampaignState>.Fail(bound.Error!);
                    entity = bound.Value!;
                }
                entity = c.Action == ArenaAction.RemoveEntity ? entity with { Active = false } : ObjectRules.Furnish(entity);
                var updated = map with { DynamicEntities = [.. map.DynamicEntities.Where(e => e.Id != entity.Id), entity], GeometryRevision = checked(map.GeometryRevision + 1) };
                var state = original with { Arena = arena with { Instance = updated } };
                var scene = PerceptionService.Scene(state, encounter);
                if (entity.BlocksMovement && SpatialService.Enabled(entity) && scene.Tokens.Any(t => !(updated.Profiles.Single(p => p.CharacterId == t.CharacterId).IntangibleObstacleIds ?? []).Contains(entity.Id)
                    && SpatialService.Overlap(SpatialService.Box(t.Position, t.Body), SpatialService.Box(entity.Position, entity.Body), scene.Settings.Tolerance))) return Result<CampaignState>.Fail("spatial_invalid_placement");
                return Result<CampaignState>.Success(state);
            }
            if (c.Action == ArenaAction.PlaceToken)
            {
                if (c.ActorId is null || c.Destination is null || !map.Profiles.Any(p => p.CharacterId == c.ActorId)) return Result<CampaignState>.Fail("invalid_spatial_actor");
                var scene = PerceptionService.Scene(original, encounter); var profile = map.Profiles.Single(p => p.CharacterId == c.ActorId);
                if (!SpatialService.Destination(scene, profile, c.Destination)) return Result<CampaignState>.Fail("spatial_invalid_placement");
                var s = new CombatSession(original, encounter, Guid.Empty, null); s.SetParticipant(c.ActorId.Value, p => p with { Profile = p.Profile with { Position = c.Destination } });
                return Result<CampaignState>.Success(s.Finish() with { Arena = arena with { Instance = map with { GeometryRevision = checked(map.GeometryRevision + 1) } } });
            }
            return Result<CampaignState>.Fail("invalid_arena_command");
        }
        catch (OverflowException) { return Result<CampaignState>.Fail("numeric_overflow"); }
        catch (InvalidOperationException) { return Result<CampaignState>.Fail("invalid_arena_command"); }
    }
    public static Result<SpatialPlan> Plan(CampaignState state, ArenaChange c, SpatialScene perceived, Guid[]? knownProfiles = null)
    {
        try
        {
            if (c.StrahlAmplified && c.Action is not (ArenaAction.MoveAndAttack or ArenaAction.Continue)) return Result<SpatialPlan>.Fail("invalid_strahl_choice");
            if ((c.UsePerk || c.CyberId is not null || c.CyberEnergy || c.Heavy != HeavyStrike.None || c.Follow != FollowStrike.None) && c.Action != ArenaAction.MoveAndAttack) return Result<SpatialPlan>.Fail("invalid_arena_command");
            if (state.Table?.Paused == true) return Result<SpatialPlan>.Fail("session_paused");
            var map = state.Arena?.Instance; var e = CombatEngine.Find(state, map?.EncounterId);
            if (map is null || e is null || !e.Started || e.Ended) return Result<SpatialPlan>.Fail("spatial_map_unavailable");
            if (c.ActorId is not { } actor || e.Turn?.CharacterId != actor || !map.Profiles.Any(p => p.CharacterId == actor)) return Result<SpatialPlan>.Fail("not_your_turn");
            var participant = CombatValidation.Participant(state, e, actor); var sheet = CombatValidation.Sheet(state, actor);
            if (e.Pending is not null || e.DamageReroll is not null || map.Trajectory is not null && c.Action != ArenaAction.Continue) return Result<SpatialPlan>.Fail("spatial_trajectory_pending");
            if (!CombatValidation.Living(sheet)) return Result<SpatialPlan>.Fail("combat_action_impossible");
            var profile = ReviewedMobility.Profile(state, sheet, RacialCapabilityRules.FlightProfile(state, e, map.Profiles.Single(p => p.CharacterId == actor))); profile = profile with { Source = "", IntangibleObstacleIds = (profile.IntangibleObstacleIds ?? []).Where(id => perceived.Entities.Any(en => en.Id == id)).ToArray(), PositionKnownToCharacters = null };
            if (c.Action is ArenaAction.Jump or ArenaAction.Pass || c.Action == ArenaAction.Continue && map.Trajectory is { ActorId: var owner } resumed && owner == actor && (resumed.Jumping || resumed.Passing is not null)) return MovementTalents.Direct(state, e, c, perceived, profile);
            var targetId = c.Action == ArenaAction.Continue ? map.Trajectory?.TargetId : c.TargetId;
            var attackId = c.Action == ArenaAction.Continue ? map.Trajectory?.AttackId : c.AttackId;
            var mode = c.Action == ArenaAction.Continue ? map.Trajectory!.Mode : c.Mode;
            if (c.Action == ArenaAction.Continue && map.Trajectory?.ActorId != actor) return Result<SpatialPlan>.Fail("spatial_trajectory_pending");
            CombatAttack? attack = null; SpatialToken? target = null;
            if (targetId is { } id)
            {
                target = perceived.Tokens.FirstOrDefault(t => t.CharacterId == id); if (target is null) return Result<SpatialPlan>.Fail("not_found");
                if (c.Action == ArenaAction.Continue && c.StrahlAmplified != map.Trajectory!.StrahlAmplified) return Result<SpatialPlan>.Fail("invalid_strahl_choice");
                var requirements = CombatValidation.Attack(state, e, new("preview", actor, id, attackId, StrahlAmplified: c.StrahlAmplified, UsePerk: c.UsePerk || c.Action == ArenaAction.Continue && map.Trajectory!.UsePerk,
                    CyberId: c.Action == ArenaAction.Continue ? map.Trajectory!.CyberId : c.CyberId, CyberEnergy: c.Action == ArenaAction.Continue ? map.Trajectory!.CyberEnergy : c.CyberEnergy, Heavy: c.Action == ArenaAction.Continue ? map.Trajectory!.Heavy : c.Heavy, Follow: c.Action == ArenaAction.Continue ? map.Trajectory!.Follow : c.Follow), ignoreRange: true);
                if (!requirements.IsSuccess) return Result<SpatialPlan>.Fail(requirements.Error!); attack = participant.Profile.Attacks.Single(a => a.Id == attackId);
            }
            var destination = c.Action == ArenaAction.Continue ? map.Trajectory!.Path[^1] : c.Destination;
            if (c.Action == ArenaAction.Teleport)
            {
                if (destination is not null && RacialArsenalEffects.TeleportBlocked(perceived, profile, participant.Profile.Position, destination)) return Result<SpatialPlan>.Fail("spatial_action_unavailable");
                if (profile.TeleportActionCost is not { } actionCost || !CombatValidation.Cost(e.Turn, participant, actionCost).IsSuccess
                    || !CombatValidation.Payment(sheet, profile.TeleportEnergyPolicyIds, participant.CrimsonRounds > 0, state).IsSuccess
                    || e.Participants.Any(p => (p.Conditions ?? []).Any(condition => condition.DefinitionId == "grappled" && condition.SourceCharacter == actor))) return Result<SpatialPlan>.Fail("spatial_teleport_unavailable");
                if (destination is null || profile.TeleportRange is not { } range || profile.TeleportCost is not { } cost
                    || CombatMath.Distance(participant.Profile.Position, destination) > range || cost > CombatMovement.Remaining(state, e)
                    || !SpatialService.Destination(perceived, profile, destination)) return Result<SpatialPlan>.Fail("spatial_teleport_unavailable");
                var hash = NavigationService.Fingerprint(new { Scene = NavigationService.SceneFingerprint(perceived, profile), Actor = actor, Destination = destination, Cost = cost, Teleport = true });
                if (profile.TeleportEnergyPolicyIds is { Length: > 0 })
                    hash = NavigationService.Fingerprint(new { Fingerprint = hash, Payment = CombatValidation.PolicyPaymentFingerprint(sheet, profile.TeleportEnergyPolicyIds, participant.CrimsonRounds > 0, actionCost, state) });
                var risks = perceived.Entities.Where(en => SpatialService.Enabled(en) && en.Trigger is not null && SpatialService.Overlap(SpatialService.Box(destination, profile.Body), SpatialService.Box(en.Position, en.Body))).Select(en => en.Name).ToArray();
                return Result<SpatialPlan>.Success(new(actor, mode, [participant.Profile.Position, destination], cost, CombatMovement.Remaining(state, e), true, false, null, null, risks, hash));
            }
            var result = NavigationService.Plan(perceived, profile, mode, destination, CombatMovement.Remaining(state, e), NavigationService.ActorFactor(e, actor), target, attack, c.AllowPartial,
                SpatialMovement.Dragged(state, e, actor, perceived, knownProfiles));
            // A Corrida que só aproxima ganha os metros da perseguição quando eles fazem falta.
            if (result.IsSuccess && result.Value is { CanComplete: false } && MovementTalents.Pursuit(state, e, actor) is > 0 and var pursuit
                && NavigationService.Plan(perceived, profile, mode, destination, CombatMovement.Remaining(state, e) + pursuit, NavigationService.ActorFactor(e, actor), target, attack, false, SpatialMovement.Dragged(state, e, actor, perceived, knownProfiles)) is { IsSuccess: true, Value: { CanComplete: true } chase }
                && MovementTalents.Approaches(e, actor, chase.Path, MovementTalents.Foes(participant, perceived.Tokens.Where(t => t.CharacterId != actor).Select(t => (t.Team, t.Position))))) result = Result<SpatialPlan>.Success(chase);
            if (result.IsSuccess && result.Value!.Path.Any(point => point != participant.Profile.Position)
                && RacialCapabilityRules.FlightLossNeedsArbitration(e, profile, perceived)) return Result<SpatialPlan>.Fail("racial_flight_loss_requires_arbitration");
            if (result.IsSuccess && attack is not null && (attack.Strahl is not null || attack.EnergyPolicyIds is { Length: > 0 }))
                result = Result<SpatialPlan>.Success(result.Value! with
                {
                    Fingerprint = NavigationService.Fingerprint(new
                    {
                        result.Value.Fingerprint,
                        c.StrahlAmplified,
                        Payment = CombatValidation.PaymentFingerprint(sheet, attack, participant.CrimsonRounds > 0, state, c.StrahlAmplified)
                    })
                });
            if (result.IsSuccess && (result.Value!.Cost > 0 || target is null) && (CombatValidation.Restricted(participant, ActionRestriction.Body | ActionRestriction.Movement) || CombatMovement.Maximum(state, e, actor) <= 0)) return Result<SpatialPlan>.Fail("combat_action_impossible");
            return result;
        }
        catch (OverflowException) { return Result<SpatialPlan>.Fail("numeric_overflow"); }
        catch (InvalidOperationException) { return Result<SpatialPlan>.Fail("spatial_invalid_plan"); }
    }
}
