using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

// Optional staging in an existing, unstarted encounter. Profiles are explicit GM-approved
// inputs from the server-side adapter; no combat powers or geometry are inferred by generation.
public sealed record GenerationPlacementEntry(string EntryId, CombatProfile Combat, NavigationProfile Navigation);
public sealed record GenerationPlacementPlan(string EncounterId, string MapId, string MapVersion, long GeometryRevision,
    string Reason, GenerationPlacementEntry[] Entries)
{
    public override string ToString() => "GenerationPlacementPlan (private)";
}

public static class GenerationPlacement
{
    public static Result<CampaignState> Apply(CampaignState state, GenerationPlacementPlan plan,
        IReadOnlyList<GenerationConfirmedCharacter> confirmed)
    {
        if (!AssetCatalogRules.Text(plan.Reason) || plan.Entries is not { Length: > 0 and <= 100 }
            || plan.Entries.Any(e => e is null || !GenerationReplayCodec.Identifier(e.EntryId) || e.Combat is null || e.Navigation is null
                || e.Combat.CharacterId != Guid.Empty || e.Navigation.CharacterId != Guid.Empty)
            || plan.Entries.Select(e => e.EntryId).Distinct(StringComparer.Ordinal).Count() != plan.Entries.Length
            || plan.Entries.Any(e => confirmed.Count(c => c.EntryId == e.EntryId) != 1))
            return Fail("invalid_generation_placement");
        if (state.Arena is not { Instance: { } map } arena || !TableRules.SafeBoundary(state)
            || map.EncounterId != plan.EncounterId || map.Definition.Id != plan.MapId || map.Definition.Version != plan.MapVersion
            || map.GeometryRevision != plan.GeometryRevision || CombatEngine.Find(state, plan.EncounterId) is not { } encounter
            || encounter.Started || encounter.Ended || encounter.RuleVersion != CombatEngine.Version)
            return Fail("generation_placement_context_changed");
        try
        {
            var additions = plan.Entries.Select(e =>
            {
                var id = confirmed.Single(c => c.EntryId == e.EntryId).CharacterId;
                return (Combat: e.Combat with { CharacterId = id }, Navigation: e.Navigation with { CharacterId = id });
            }).ToArray();
            if (additions.Select(a => a.Combat.CharacterId).Distinct().Count() != additions.Length
                || additions.Any(a => (state.Encounters ?? []).Any(e => !e.Ended && e.Participants.Any(p => p.Profile.CharacterId == a.Combat.CharacterId))))
                return Fail("invalid_generation_placement");
            var profiles = encounter.Participants.Select(p => p.Profile).Concat(additions.Select(a => a.Combat)).ToArray();
            var validated = CombatValidation.Profiles(state, profiles);
            if (!validated.IsSuccess)
                return Fail(validated.Error!);
            var participants = additions.Select(a =>
            {
                var profile = validated.Value!.Single(p => p.CharacterId == a.Combat.CharacterId);
                var carried = CombatAwakeningRules.CarryToEncounter(state, profile.CharacterId);
                return new Participant(profile, Conditions: carried.Length == 0 ? null : carried, Anatomy: profile.Anatomy ?? []);
            }).ToArray();
            var updatedEncounter = encounter with { Participants = [.. encounter.Participants, .. participants] };
            var navigation = map.Profiles.Concat(additions.Select(a => a.Navigation)).ToArray();
            var staged = state with { Encounters = (state.Encounters ?? []).Select(e => e.Id == encounter.Id ? updatedEncounter : e).ToArray() };
            // Reuse OpenMap validation on effective geometry, including dynamic overrides. The scratch
            // map is never persisted: retain all original definitions, entities and revision history.
            var effective = map.Definition with { Entities = PerceptionService.Entities(map) };
            var scratch = staged with { Arena = arena with { Definitions = [effective] } };
            var checkedMap = ArenaRules.Admin(scratch, new(ArenaAction.OpenMap, Reason: plan.Reason,
                MapId: plan.MapId, MapVersion: plan.MapVersion, EncounterId: plan.EncounterId, Profiles: navigation));
            if (!checkedMap.IsSuccess)
                return Fail(checkedMap.Error!);
            return Result<CampaignState>.Success(staged with
            {
                Arena = arena with { Instance = map with { Profiles = navigation, GeometryRevision = checked(map.GeometryRevision + 1) } }
            });
        }
        catch (OverflowException) { return Fail("numeric_overflow"); }
        catch (InvalidOperationException) { return Fail("invalid_generation_placement"); }
    }

    private static Result<CampaignState> Fail(string error) => Result<CampaignState>.Fail(error);
}
