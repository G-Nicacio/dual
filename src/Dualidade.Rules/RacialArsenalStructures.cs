using Dualidade.Domain;

namespace Dualidade.Rules;

public static class RacialArsenalStructures
{
    public static (Guid Actor, RacialActiveCapability Active)? Find(CampaignState state, string? id)
    {
        foreach (var c in state.Characters)
            if ((c.Sheet?.Resources?.Arsenal?.Active ?? []).SingleOrDefault(a => a.EntityId == id) is { } a)
            {
                var root = state.Arena?.Instance?.DynamicEntities.SingleOrDefault(en => en.Id == id);
                return (c.Id, a with { Integrity = root?.Integrity ?? a.Integrity });
            }
        return null;
    }

    public static Result<RacialCapabilityQuote> PrepareKlatka(CampaignState state, Encounter e, CombatChange c,
        ManifestationDefinition d, RacialActiveCapability active, decimal cost, SpatialScene? perceived = null)
    {
        Result<RacialCapabilityQuote> Fail(string s) => Result<RacialCapabilityQuote>.Fail(s);
        var r = c.Racial!; var actor = c.ActorId!.Value;
        if (r != new RacialCapabilityRequest(r.Definition, Destination: r.Destination)
            || c.TargetId is not null || r.Destination is not { } centre || !ArenaRules.Attached(state, e)
            || d.Targeting.Racial!.Barrier is not { } spec) return Fail("racial_geometry_requires_definition");
        if (!ArenaRules.Dimensions(spec.Body) || spec.Body.Width != 6 || spec.Body.Depth != 6 || spec.Body.Height != 6 || spec.Thickness <= 0
            || spec.Thickness >= Math.Min(spec.Body.Width, Math.Min(spec.Body.Depth, spec.Body.Height)) / 2
            || !AssetCatalogRules.Text(spec.Source) || !spec.BlocksMovement || !spec.BlocksEffect) return Fail("racial_geometry_requires_definition");
        var sheet = CombatValidation.Sheet(state, actor); var participant = e.Participants.Single(p => p.Profile.CharacterId == actor);
        if (CombatMath.Distance(participant.Profile.Position, centre) > 20) return Fail("racial_destination_unavailable");
        var scene = perceived ?? PerceptionService.Scene(state, e); var box = SpatialService.Box(centre, spec.Body);

        var now = state.Timeline?.Seconds ?? 0;
        // Fim da próxima rodada global completa; a fração de ativação não cobra.
        var first = checked(now + 20);
        var ids = d.MaintenancePolicyIds ?? []; var policies = sheet.Resources!.Policies ?? [];
        if (ids.Length != 1 || policies.SingleOrDefault(p => p.Id == ids[0]) is not { } upkeep
            || !upkeep.Maintenance || upkeep.Category != EnergyCategory.Conventional || upkeep.Origin != EnergyOrigin.Own
            || EnergyRules.Manifestation(upkeep) != d.Id || upkeep.VitalPayment || upkeep.EcoEligible)
            return Fail("racial_maintenance_requires_definition");
        var maximum = (500 + 10 * CombatMath.Attribute(sheet, AttributeKind.Will)) * (1 + .2m * active.MasteryRank)
            * RacialCapabilityRules.Amplification(sheet, RacialCapabilityKind.Klatka) * RacialTalents.Factor(state, sheet, TalentEffectKind.CageIntegrity);
        var root = "racial:" + active.Id; var thickness = spec.Thickness; var w = spec.Body.Width; var depth = spec.Body.Depth; var height = spec.Body.Height;
        SpatialEntity Panel(int i, Position3 at, BodyDimensions body) => new(root + ":" + i, "Barreira manifesta", at, body,
            spec.BlocksMovement, spec.BlocksVision, spec.BlocksEffect, Integrity: maximum, Public: false, KnownToCharacters: [actor], Source: spec.Source,
            Properties: ["racial-root:" + root]);
        var walls = new[] {
            Panel(0, centre with { X = centre.X - w / 2 - thickness / 2, Z = centre.Z - thickness }, new(thickness, depth + 2 * thickness, height + 2 * thickness)),
            Panel(1, centre with { X = centre.X + w / 2 + thickness / 2, Z = centre.Z - thickness }, new(thickness, depth + 2 * thickness, height + 2 * thickness)),
            Panel(2, centre with { Y = centre.Y - depth / 2 - thickness / 2, Z = centre.Z - thickness }, new(w, thickness, height + 2 * thickness)),
            Panel(3, centre with { Y = centre.Y + depth / 2 + thickness / 2, Z = centre.Z - thickness }, new(w, thickness, height + 2 * thickness)),
            Panel(4, centre with { Z = centre.Z - thickness }, new(w, depth, thickness)),
            Panel(5, centre with { Z = centre.Z + height }, new(w, depth, thickness))
        };
        if (walls.Any(wall => scene.Entities.Any(en => SpatialService.Enabled(en) && en.BlocksMovement && SpatialService.Overlap(SpatialService.Box(en.Position, en.Body), SpatialService.Box(wall.Position, wall.Body))))) return Fail("racial_geometry_requires_arbitration");
        if (!SpatialService.Within(scene.Bounds, SpatialService.Box(centre, spec.Body), scene.Settings.Tolerance)) return Fail("racial_destination_unavailable");
        var entity = new SpatialEntity(root, "Barreira manifesta", centre with { Z = centre.Z - thickness }, new(w + 2 * thickness, depth + 2 * thickness, height + 2 * thickness), false, false, false, Integrity: maximum,
            KnownToCharacters: [actor], Source: spec.Source, Properties: active.MasteryRank >= 5 ? ["racial-structure", "blocks-teleport"] : ["racial-structure"]);
        active = active with
        {
            EntityId = root,
            Integrity = maximum,
            MaximumIntegrity = maximum,
            CreatorWill = CombatMath.Attribute(sheet, AttributeKind.Will),
            ReferenceCost = RacialArsenalCommands.Payment(state, actor, d).Value!.Sum(p => p.ReferenceCost)
        };
        state = RacialCapabilityRules.Store(state, actor, [.. sheet.Resources.Arsenal?.Active ?? [], active]);
        var map = state.Arena!.Instance!;
        state = state with
        {
            Arena = state.Arena with
            {
                Instance = map with
                { DynamicEntities = [.. map.DynamicEntities, entity, .. walls], GeometryRevision = checked(map.GeometryRevision + 1) }
            },
            Timeline = (state.Timeline ?? new()) with
            {
                Effects = [.. state.Timeline?.Effects ?? [], new("racial:" + active.Id, actor,
                TimedEffectKind.Maintenance, null, first, 10, upkeep.Id, Source: d.Source, PinnedPolicy: upkeep, RacialInstanceId: active.Id)]
            }
        };
        var contacts = e.Participants.Where(p => p.Profile.CharacterId != actor && CombatValidation.Living(CombatValidation.Sheet(state, p.Profile.CharacterId))
            && p.ReactionsUsed < p.ReactionLimit && (p.Profile.RacialCapabilities ?? []).Any(pin => RacialCapabilityRules.Bind(state, e, p.Profile.CharacterId, pin) is { IsSuccess: true, Value: { Targeting.Racial.Kind: RacialCapabilityKind.Rozbicie } } bound
                && CombatMath.Mastery(CombatValidation.Sheet(state, p.Profile.CharacterId), bound.Value!.Access.MasteryId) >= 4)
            && walls.Any(wall => SpatialService.Distance(p.Profile.Position, scene.Tokens.Single(t => t.CharacterId == p.Profile.CharacterId).Body, wall.Position, wall.Body) <= scene.Settings.Tolerance)).OrderBy(p => Array.IndexOf(e.Order, p.Profile.CharacterId)).ToArray();
        if (contacts.Length > 0)
        {
            var visibleMap = state.Arena!.Instance!;
            state = state with
            {
                Arena = state.Arena with
                {
                    Instance = visibleMap with
                    {
                        DynamicEntities = visibleMap.DynamicEntities.Select(part => part.Id == root || (part.Properties ?? []).Contains("racial-root:" + root)
                        ? part with { KnownToCharacters = [actor, contacts[0].Profile.CharacterId] } : part).ToArray()
                    }
                }
            };
        }
        if (contacts.Length > 0) state = state with
        {
            Encounters = state.Encounters!.Select(n => n.Id == e.Id ? n with
            { Pending = new(new(active.Id, actor, contacts[0].Profile.CharacterId, RegionId: root), contacts[0].Profile.CharacterId, "racial-construction", ContactQueue: contacts.Skip(1).Select(p => p.Profile.CharacterId).ToArray()) } : n).ToArray()
        };
        return Result<RacialCapabilityQuote>.Success(new(state, d, CombatCost.Main, cost, 0));
    }

    public static Result<RacialCapabilityQuote> PrepareContact(CampaignState state, Encounter e, CombatChange c, ManifestationDefinition d)
    {
        Result<RacialCapabilityQuote> Fail(string error) => Result<RacialCapabilityQuote>.Fail(error);
        var actor = c.ActorId!.Value; var sheet = CombatValidation.Sheet(state, actor); var p = e.Participants.Single(p => p.Profile.CharacterId == actor);
        if (e.Pending is not { Kind: "racial-construction" } pending || pending.ReactorId != actor || c.Racial!.EntityId != pending.Plan.RegionId
            || CombatMath.Mastery(sheet, d.Access.MasteryId) < 4 || p.ReactionsUsed >= p.ReactionLimit || !CombatValidation.Living(sheet)
            || CombatValidation.Restricted(TrwanieRules.Effective(sheet, p), ActionRestriction.Body | ActionRestriction.Reaction)) return Fail("racial_reaction_unavailable");
        var payment = RacialArsenalCommands.Payment(state, actor, d, c.Racial); if (!payment.IsSuccess) return Fail(payment.Error!);
        var paid = EnergyRules.Pay(state, sheet, payment.Value!.Select(policy => RacialCapabilityRules.ContextPolicy(sheet, p, policy)).ToArray(), true, state.Timeline?.Seconds ?? 0);
        if (!paid.IsSuccess) return Fail(paid.Error!);
        var touch = PrepareRozbicie(state, e, c, d, paid.Value!.OwnCost); if (!touch.IsSuccess) return touch;
        var candidate = state with
        {
            Characters = state.Characters.Select(c => c.Id == actor ? c with { Sheet = paid.Value!.Sheet } : c).ToList(),
            Encounters = state.Encounters!.Select(n => n.Id == e.Id ? n with
            {
                Pending = null,
                Participants = n.Participants.Select(p => p.Profile.CharacterId == actor ? p with { ReactionsUsed = p.ReactionsUsed + 1 } : p).ToArray()
            } : n).ToArray()
        };
        return Result<RacialCapabilityQuote>.Success(new(candidate, d, null, paid.Value!.OwnCost, 0, true));
    }

    public static Result<RacialCapabilityQuote> PrepareRozbicie(CampaignState state, Encounter e, CombatChange c, ManifestationDefinition d, decimal cost)
    {
        var r = c.Racial!;
        if (r.EntityId is { } mundaneId && RacialMundaneRules.Find(state, mundaneId) is not null)
            return RacialMundaneRules.Prepare(state, e, c, d, cost);
        if (r != new RacialCapabilityRequest(r.Definition, EntityId: r.EntityId) || c.TargetId is not null
            || Find(state, r.EntityId) is not { } found || !ArenaRules.Attached(state, e)) return Result<RacialCapabilityQuote>.Fail("racial_structure_unavailable");
        var scene = PerceptionService.Scene(state, e); var actor = scene.Tokens.Single(t => t.CharacterId == c.ActorId);
        var entity = scene.Entities.SingleOrDefault(en => en.Id == r.EntityId && SpatialService.Enabled(en));
        var touching = scene.Entities.Any(panel => SpatialService.Enabled(panel) && (panel.Properties ?? []).Contains("racial-root:" + r.EntityId)
            && SpatialService.Distance(actor.Position, actor.Body, panel.Position, panel.Body) <= scene.Settings.Tolerance);
        if (entity is null || !touching
            || found.Active.CreatorWill is null || found.Active.ReferenceCost is null) return Result<RacialCapabilityQuote>.Fail("racial_structure_unavailable");
        return Result<RacialCapabilityQuote>.Success(new(state, d, CombatCost.Main, cost, 0));
    }

    public static void ResolveRozbicie(CombatSession s, CombatChange c, ManifestationDefinition d)
    {
        if (c.Racial!.EntityId is { } mundaneId && RacialMundaneRules.Find(s.State, mundaneId) is not null)
        { RacialMundaneRules.Resolve(s, c, d); return; }
        var target = Find(s.State, c.Racial!.EntityId)!.Value; var actor = c.ActorId!.Value;
        var rank = CombatMath.Mastery(s.Sheet(actor), d.Access.MasteryId);
        var natural = s.Dice.Draw(20); var total = natural + CombatMath.Mod(s.Sheet(actor), AttributeKind.Will) + rank
            + RacialCapabilityRules.TestBonus(s.Sheet(actor), RacialCapabilityKind.Rozbicie) + RacialTalents.Value(s.State, s.Sheet(actor), TalentEffectKind.RuptureBonus);
        var difficulty = 11 + Numbers.AttributeModifier(new(target.Active.CreatorWill)) + target.Active.MasteryRank;
        var success = total >= difficulty;
        var integrity = success ? 0 : Math.Max(0, target.Active.Integrity!.Value - target.Active.MaximumIntegrity!.Value * .25m);
        if (integrity == 0) s.State = RacialArsenalCommands.End(s.State, target.Actor, target.Active.Id);
        else
        {
            var active = s.Sheet(target.Actor).Resources!.Arsenal!.Active;
            s.State = RacialCapabilityRules.Store(s.State, target.Actor, active.Select(a => a.Id == target.Active.Id ? a with { Integrity = integrity } : a).ToArray());
            var map = s.State.Arena!.Instance!;
            s.State = s.State with
            {
                Arena = s.State.Arena with
                {
                    Instance = map with
                    {
                        DynamicEntities = map.DynamicEntities.Select(en => en.Id == target.Active.EntityId
                || (en.Properties ?? []).Contains("racial-root:" + target.Active.EntityId) ? en with { Integrity = integrity } : en).ToArray(),
                        GeometryRevision = checked(map.GeometryRevision + 1)
                    }
                }
            };
        }
        s.Event("racial_structure_resolved", actor, message: "Construção atingida pela ruptura.", details: new(0, s.CommandId, s.Time,
            "racial_structure_resolved", Rolls: [new(20, natural)], Natural: natural, AttackTotal: total, Hit: success));
    }
}
