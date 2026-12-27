using Dualidade.Domain;
namespace Dualidade.Rules;

public static class RacialFallRules
{
    public static CampaignState AfterCause(CampaignState state, Guid command)
    {
        var e = state.Arena?.Instance is { } map ? CombatEngine.Find(state, map.EncounterId) : null;
        if (e is not { Started: true, Ended: false }) return state;
        var session = new CombatSession(state, e, command, null); Settle(session);
        return ReferenceEquals(e, session.Encounter) ? state : session.Finish();
    }
    public static decimal Damage(decimal metres, decimal hpMaximum) => Numbers.Floor(Math.Max(0, metres - 3) * hpMaximum / 100);
    public static void Settle(CombatSession s)
    {
        if (!ArenaRules.Attached(s.State, s.Encounter) || s.Encounter.Pending is not null || s.Encounter.RegenerationWindow is not null || s.Encounter.AnatomyProtections is not null || s.Encounter.DamageReroll is not null) return;
        foreach (var id in s.Encounter.Order)
        {
            var map = s.State.Arena!.Instance!; var profile = map.Profiles.Single(p => p.CharacterId == id);
            if (profile.RacialFlight is null || RacialCapabilityRules.FlightProfile(s.State, s.Encounter, profile).Modes.Contains(NavigationMode.Fly)) continue;
            var origin = s.Participant(id).Profile.Position; var scene = PerceptionService.Scene(s.State, s.Encounter);
            var footprint = SpatialService.Box(origin, profile.Body);
            var heights = scene.Entities.Where(en => SpatialService.Enabled(en) && en.BlocksMovement).Where(en =>
            {
                var box = SpatialService.Box(en.Position, en.Body);
                return box.Minimum.X <= footprint.Minimum.X && box.Maximum.X >= footprint.Maximum.X
                    && box.Minimum.Y <= footprint.Minimum.Y && box.Maximum.Y >= footprint.Maximum.Y && box.Maximum.Z <= origin.Z + scene.Settings.Tolerance;
            }).Select(en => en.Position.Z + en.Body.Height).Append(scene.Bounds.Minimum.Z);
            var support = heights.Max(); var height = origin.Z - support;
            if (height <= scene.Settings.Tolerance) continue;
            var to = origin with { Z = support };
            if (!SpatialService.Destination(scene, profile, to) || !SpatialService.Segment(scene, profile, origin, to, true))
            {
                s.Encounter = s.Encounter with { Pending = new(new("fall:" + s.CommandId.ToString("N"), id), id, "racial-fall-arbitration") };
                s.Event("racial_fall_delimited", id, message: "Geometria da queda exige correção auditada; causa já concluída.");
                return;
            }
            s.SetParticipant(id, p => p with { Profile = p.Profile with { Position = to } });
            if (map.Trajectory?.ActorId == id) s.State = s.State with { Arena = s.State.Arena with { Instance = map with { Trajectory = null } } };
            var damage = CombatMath.Damage([new(DamageType.Physical, ReviewedMobility.FallDamage(s.State, s.Sheet(id), height), Blockable: false)],
                s.Participant(id).Profile.Traits ?? [], HartowanieCombatRules.RequireMitigations(s, id, true), SheetRules.HpMaximum(s.Sheet(id)));
            if (!damage.IsSuccess) throw new InvalidOperationException(damage.Error);
            var impact = CombatAttackResolution.ApplyDamage(s, id, damage.Value!, "fall:" + s.CommandId.ToString("N") + ":" + id.ToString("N"));
            s.Event("racial_fall_settled", id, message: "Queda após conclusão da causa; altura e apoio autoritativos.", details: new(0, s.CommandId, s.Time, "racial_fall_settled", Damage: damage.Value, Effective: impact.Applied, Overkill: impact.Excess));
            if (s.Encounter.RegenerationWindow is not null) return;
        }
    }
}
