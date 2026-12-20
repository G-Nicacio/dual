using Dualidade.Domain;
namespace Dualidade.Rules;

public static class RacialContactRules
{
    public static void Next(CombatSession s, PendingResolution pending)
    {
        s.Encounter = s.Encounter with { Pending = null };
        if (RacialArsenalStructures.Find(s.State, pending.Plan.RegionId) is null) return;
        var queue = pending.ContactQueue ?? [];
        for (var i = 0; i < queue.Length; i++)
        {
            var id = queue[i]; var p = s.Participant(id); var sheet = s.Sheet(id);
            if (!CombatAttackResolution.CanReact(s, p) || !(p.Profile.RacialCapabilities ?? []).Any(pin =>
                RacialCapabilityRules.Bind(s.State, s.Encounter, id, pin) is { IsSuccess: true, Value: { Targeting.Racial.Kind: RacialCapabilityKind.Rozbicie } } bound
                && CombatMath.Mastery(sheet, bound.Value!.Access.MasteryId) >= 4
                && RacialArsenalStructures.PrepareRozbicie(s.State, s.Encounter,
                    new(CombatAction.UseRacialCapability, ActorId: id, Racial: new(pin, EntityId: pending.Plan.RegionId)), bound.Value, 0).IsSuccess)) continue;
            var map = s.State.Arena!.Instance!;
            s.State = s.State with
            {
                Arena = s.State.Arena with
                {
                    Instance = map with
                    {
                        DynamicEntities = map.DynamicEntities.Select(en =>
                en.Id == pending.Plan.RegionId || (en.Properties ?? []).Contains("racial-root:" + pending.Plan.RegionId)
                    ? en with { KnownToCharacters = (en.KnownToCharacters ?? []).Append(id).Distinct().ToArray() } : en).ToArray()
                    }
                }
            };
            s.Encounter = s.Encounter with { Pending = pending with { ReactorId = id, Plan = pending.Plan with { TargetId = id }, ContactQueue = queue.Skip(i + 1).ToArray() } };
            return;
        }
    }
}
