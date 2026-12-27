using Dualidade.Domain;
namespace Dualidade.Rules;

public static class RacialFormationRules
{
    private static SpatialEntity? Root(CampaignState state, RacialFormation f) => state.Arena?.Instance?.DynamicEntities.SingleOrDefault(en => en.Id == f.RootId && SpatialService.Enabled(en));
    private static SpatialBounds Interior(CampaignState state, RacialFormation f)
    {
        var root = Root(state, f)!; var active = RacialArsenalStructures.Find(state, f.RootId)!.Value.Active;
        var spec = state.Assets!.Catalog!.Manifestations!.Single(d => d.Id == active.Definition.Id && d.Version == active.Definition.Version).Targeting.Racial!.Barrier!;
        return SpatialService.Box(root.Position with { Z = root.Position.Z + spec.Thickness }, spec.Body);
    }
    private static SpatialScene WithoutStructure(CampaignState state, Encounter e, string root)
    {
        var scene = PerceptionService.Scene(state, e);
        return scene with { Entities = scene.Entities.Where(en => en.Id != root && !(en.Properties ?? []).Contains("racial-root:" + root)).ToArray() };
    }
    public static void Begin(CombatSession s, CombatChange c)
    {
        var active = s.Sheet(c.ActorId!.Value).Resources!.Arsenal!.Active.Single(a => a.Id == s.CommandId.ToString("N"));
        var root = s.State.Arena!.Instance!.DynamicEntities.Single(en => en.Id == active.EntityId);
        var scene = PerceptionService.Scene(s.State, s.Encounter);
        var difficulty = 11 + CombatMath.Mod(s.Sheet(c.ActorId.Value), AttributeKind.Will) + active.MasteryRank;
        var victims = s.Encounter.Order.Where(id => scene.Tokens.Any(t => t.CharacterId == id && SpatialService.Overlap(SpatialService.Box(t.Position, t.Body), SpatialService.Box(root.Position, root.Body)))
            && (id != c.ActorId || !SpatialService.Within(SpatialService.Box(c.Racial!.Destination!, new(6, 6, 6)), SpatialService.Box(scene.Tokens.Single(t => t.CharacterId == id).Position, scene.Tokens.Single(t => t.CharacterId == id).Body), scene.Settings.Tolerance)))
            .Select(id => { var bonus = CombatMath.Mod(s.Sheet(id), AttributeKind.Speed) + CombatMath.Skill(s.Sheet(id), "reflexes"); var natural = s.Dice.Draw(20); natural = GuardTalents.Retry(s, id, natural, natural + bonus >= difficulty, TalentEffectKind.ReflexRetry, "Corpo fantasma: o teste de Reflexos foi rolado de novo."); var total = natural + bonus; return new RacialFormationVictim(id, natural, total, total >= difficulty, s.Participant(id).Profile.Position); }).ToArray();
        if (victims.Length == 0) return;
        var map = s.State.Arena!.Instance!;
        s.State = s.State with { Arena = s.State.Arena with { Instance = map with { DynamicEntities = map.DynamicEntities.Select(en => en.Id == root.Id || (en.Properties ?? []).Contains("racial-root:" + root.Id) ? en with { KnownToCharacters = [.. (en.KnownToCharacters ?? []).Concat(victims.Select(v => v.CharacterId)).Distinct()] } : en).ToArray() } } };
        var formation = new RacialFormation(root.Id, difficulty, victims, After: s.Encounter.Pending);
        s.Encounter = s.Encounter with { Pending = new(new(active.Id, c.ActorId.Value), victims[0].CharacterId, "racial-enclosure", Formation: formation) };
        s.Event("racial_formation_declared", c.ActorId);
    }
    private static IEnumerable<Position3> Candidates(CampaignState state, Encounter e, RacialFormation f, RacialFormationVictim v)
    {
        var profile = RacialCapabilityRules.FlightProfile(state, e, state.Arena!.Instance!.Profiles.Single(p => p.CharacterId == v.CharacterId));
        var origin = v.Origin ?? e.Participants.Single(p => p.Profile.CharacterId == v.CharacterId).Profile.Position;
        var inner = Interior(state, f); var outer = SpatialService.Box(Root(state, f)!.Position, Root(state, f)!.Body); var body = profile.Body;
        var eps = state.Arena.Instance.Definition.Settings.Tolerance;
        if (v.Passed)
        {
            yield return origin with { X = outer.Minimum.X - body.Width / 2 - eps }; yield return origin with { X = outer.Maximum.X + body.Width / 2 + eps };
            yield return origin with { Y = outer.Minimum.Y - body.Depth / 2 - eps }; yield return origin with { Y = outer.Maximum.Y + body.Depth / 2 + eps };
            if (profile.Modes.Contains(NavigationMode.Fly)) { yield return origin with { Z = outer.Minimum.Z - body.Height - eps }; yield return origin with { Z = outer.Maximum.Z + eps }; }
        }
        else
        {
            if (body.Width > 6 || body.Depth > 6 || body.Height > 6) yield break;
            decimal Clamp(decimal value, decimal min, decimal max) => Math.Clamp(value, min, max);
            yield return new(Clamp(origin.X, inner.Minimum.X + body.Width / 2, inner.Maximum.X - body.Width / 2), Clamp(origin.Y, inner.Minimum.Y + body.Depth / 2, inner.Maximum.Y - body.Depth / 2), Clamp(origin.Z, inner.Minimum.Z, inner.Maximum.Z - body.Height));
        }
        // Posições de contato com obstáculos/ocupantes são fronteiras geométricas, não deslocamento ofensivo adicional.
        var scene = WithoutStructure(state, e, f.RootId);
        var xs = new List<decimal> { origin.X, inner.Minimum.X + body.Width / 2, inner.Maximum.X - body.Width / 2 };
        var ys = new List<decimal> { origin.Y, inner.Minimum.Y + body.Depth / 2, inner.Maximum.Y - body.Depth / 2 };
        var zs = new List<decimal> { origin.Z, inner.Minimum.Z, inner.Maximum.Z - body.Height };
        foreach (var box in scene.Entities.Where(en => SpatialService.Enabled(en) && en.BlocksMovement).Select(en => SpatialService.Box(en.Position, en.Body))
            .Concat(scene.Tokens.Where(t => t.CharacterId != v.CharacterId).Select(t => SpatialService.Box(t.Position, t.Body))))
        { xs.AddRange([box.Minimum.X - body.Width / 2 - eps, box.Maximum.X + body.Width / 2 + eps]); ys.AddRange([box.Minimum.Y - body.Depth / 2 - eps, box.Maximum.Y + body.Depth / 2 + eps]); zs.Add(box.Maximum.Z); }
        var bound = SpatialService.Expanded(Root(state, f)!, body, eps);
        foreach (var x in xs.Distinct().Where(x => x >= bound.Minimum.X - eps && x <= bound.Maximum.X + eps))
            foreach (var y in ys.Distinct().Where(y => y >= bound.Minimum.Y - eps && y <= bound.Maximum.Y + eps))
                foreach (var z in zs.Distinct().Where(z => z >= inner.Minimum.Z && z <= inner.Maximum.Z)) yield return new(x, y, z);
    }
    private static bool Legal(CampaignState state, Encounter e, RacialFormation f, RacialFormationVictim v, Position3 to)
    {
        if (Root(state, f) is null) return false;
        var scene = WithoutStructure(state, e, f.RootId); var profile = RacialCapabilityRules.FlightProfile(state, e, state.Arena!.Instance!.Profiles.Single(n => n.CharacterId == v.CharacterId));
        var origin = v.Origin ?? e.Participants.Single(p => p.Profile.CharacterId == v.CharacterId).Profile.Position;
        var own = SpatialService.Box(to, profile.Body); var inner = Interior(state, f); var root = Root(state, f)!;
        if (v.Passed ? SpatialService.Overlap(own, SpatialService.Box(root.Position, root.Body), scene.Settings.Tolerance) : !SpatialService.Within(inner, own, scene.Settings.Tolerance)) return false;
        if (v.Passed && SpatialService.Distance(to, profile.Body, root.Position, root.Body) > scene.Settings.Tolerance * 2) return false;
        return SpatialService.Destination(scene, profile, to) && SpatialService.Segment(scene, profile, origin, to, true)
            && SpatialService.ModeValid(scene, profile, origin, to, profile.Modes.Contains(NavigationMode.Fly) ? NavigationMode.Fly : NavigationMode.Walk);
    }
    public static Position3? Suggest(CampaignState state, Encounter e, RacialFormation f, RacialFormationVictim v) => Root(state, f) is null ? null :
        Candidates(state, e, f, v).Take(state.Arena!.Instance!.Definition.Settings.MaximumNodes).Distinct().Where(to => Legal(state, e, f, v, to)).OrderBy(to => CombatMath.Distance(v.Origin ?? e.Participants.Single(p => p.Profile.CharacterId == v.CharacterId).Profile.Position, to)).ThenBy(to => to.X).ThenBy(to => to.Y).ThenBy(to => to.Z).FirstOrDefault();
    public static Result<bool> Validate(CampaignState state, Encounter e, CombatChange c)
    {
        if (e.Pending is not { Kind: "racial-enclosure", Formation: { } f } p || p.ReactorId != c.ActorId
            || c != new CombatChange(CombatAction.React, Reason: c.Reason, EncounterId: c.EncounterId, ActorId: c.ActorId, Destination: c.Destination) || state.Table?.Paused == true) return Result<bool>.Fail("racial_formation_unavailable");
        var v = f.Victims[f.Index]; var suggested = Suggest(state, e, f, v);
        if (c.Destination is null) return Result<bool>.Success(true);
        if (suggested is null || !Legal(state, e, f, v, c.Destination)) return Result<bool>.Fail("racial_formation_destination_unavailable");
        var origin = v.Origin ?? e.Participants.Single(n => n.Profile.CharacterId == v.CharacterId).Profile.Position;
        return CombatMath.Distance(origin, c.Destination) <= CombatMath.Distance(origin, suggested) + state.Arena!.Instance!.Definition.Settings.Tolerance
            ? Result<bool>.Success(true) : Result<bool>.Fail("racial_formation_destination_unavailable");
    }
    public static void Resolve(CombatSession s, CombatChange c)
    {
        s.Require(Validate(s.State, s.Encounter, c)); var p = s.Encounter.Pending!; var f = p.Formation!; var v = f.Victims[f.Index];
        var destination = c.Destination ?? Suggest(s.State, s.Encounter, f, v);
        if (destination is null) { s.Event("racial_formation_arbitration", v.CharacterId, message: "Sem posição corporal válida; arbitragem geométrica persistente, sem novo teste ou dano."); return; }
        s.SetParticipant(v.CharacterId, n => n with { Profile = n.Profile with { Position = destination } });
        s.Event("racial_formation_resolved", v.CharacterId, message: v.Passed ? "Corpo inteiramente fora após resistência." : "Corpo inteiramente dentro após formação; sem dano automático.");
        var next = f.Index + 1;
        s.Encounter = s.Encounter with { Pending = next == f.Victims.Length ? null : p with { ReactorId = f.Victims[next].CharacterId, Formation = f with { Index = next } } };
        if (next == f.Victims.Length && f.After is { } after) RacialContactRules.Next(s, after with { ContactQueue = [after.ReactorId, .. after.ContactQueue ?? []] });
    }
}
