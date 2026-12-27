using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

public static class RacialArsenalProjection
{
    public static DefinitionPin[] Known(CampaignState state, Guid user, CombatProfile profile)
    {
        var gm = AccessPolicy.IsGameMaster(state, user);
        if (!gm && !AccessPolicy.CanControl(state, user, profile.CharacterId)) return [];
        var visible = AssetProjection.Project(state, user, gm).Definitions.Select(d => new DefinitionPin(d.Id, d.Version)).ToHashSet();
        return (profile.RacialCapabilities ?? []).Where(visible.Contains).ToArray();
    }

    public static RacialArsenalView Project(CampaignState state, Encounter e, Guid user)
    {
        var gm = AccessPolicy.IsGameMaster(state, user);
        bool Control(Guid id) => gm || AccessPolicy.CanControl(state, user, id);
        var entries = new List<RacialCapabilityView>(); var samples = new List<BloodSampleView>(); var tracks = new List<BloodTrackingView>();
        foreach (var p in e.Participants.Where(p => Control(p.Profile.CharacterId)))
        {
            var actor = p.Profile.CharacterId; var sheet = CombatValidation.Sheet(state, actor);
            foreach (var pin in Known(state, user, p.Profile))
            {
                var d = state.Assets!.Catalog!.Manifestations!.Single(d => d.Id == pin.Id && d.Version == pin.Version);
                if (d.Targeting.Racial is not { } spec) continue;
                var active = (sheet.Resources?.Arsenal?.Active ?? []).FirstOrDefault(a => a.Definition == pin);
                var bound = RacialCapabilityRules.Bind(state, e, actor, pin);
                if (spec.Kind == RacialCapabilityKind.Kotwica && (e.Pending?.PrimaryRacial is { Kind: RacialCapabilityKind.Kotwica } || e.Pending?.RacialResponse is { Kind: RacialCapabilityKind.Kotwica }))
                    bound = Result<ManifestationDefinition>.Fail("racial_kotwica_already_committed");
                var policy = RacialArsenalCommands.Payment(state, actor, d);
                decimal? cost = policy.IsSuccess && (gm || policy.Value!.All(p => p.KnownToController))
                    ? policy.Value!.Select(p => EnergyRules.KnownCost(state, sheet, p)).All(v => v is not null) ? policy.Value!.Sum(p => EnergyRules.KnownCost(state, sheet, p)!.Value) : null : null;
                entries.Add(new(actor, pin, spec.Kind, d.Name, CombatMath.Mastery(sheet, d.Access.MasteryId), bound.IsSuccess,
                    spec.Kind is RacialCapabilityKind.Flight or RacialCapabilityKind.Instinct ? "passive" : d.Activation.ActionCost,
                    cost, bound.IsSuccess ? "Conhecida; confirmação revalida ação, pagamento, alvo e modalidade." : "Indisponível no estado atual.",
                    active?.Id, active?.ExpiresAt, active is { Kind: RacialCapabilityKind.Cisza, MasteryRank: 5, RerollUsed: false }, (sheet.Resources?.Arsenal?.Materializations ?? []).Where(m => m.Definition == pin && m.CreatorId == actor && (state.Assets?.Items ?? []).Any(i => i.Id == m.ItemId && !InventoryRules.IsDestroyed(i))).Select(m => m.ItemId).ToArray(), active is { Kind: RacialCapabilityKind.Bastion } ? active.Integrity : null));
            }
            foreach (var sample in (state.Assets?.BloodSamples ?? []).Where(s => s.HolderId == actor))
            {
                var target = state.Characters.Single(c => c.Id == sample.TargetId);
                samples.Add(new(sample.Id, actor, AccessPolicy.CanView(state, user, target) ? "Amostra: " + target.Name : "Amostra autorizada"));
            }
            foreach (var active in (sheet.Resources?.Arsenal?.Active ?? []).Where(a => a.Kind == RacialCapabilityKind.Blutspur && a.ExpiresAt > (state.Timeline?.Seconds ?? 0)))
            {
                var target = e.Ended ? null : e.Participants.SingleOrDefault(t => t.Profile.CharacterId == active.TrackedTargetId);
                var range = RacialTalents.TrackingRange(state, sheet, active.MasteryRank);
                if (target is null || CombatMath.Distance(p.Profile.Position, target.Profile.Position) > range)
                { tracks.Add(new(active.Id, range, null, null, false)); continue; }
                var direction = new Position3(target.Profile.Position.X - p.Profile.Position.X, target.Profile.Position.Y - p.Profile.Position.Y, target.Profile.Position.Z - p.Profile.Position.Z);
                var length = CombatMath.Distance(new(0), direction);
                tracks.Add(new(active.Id, range, active.MasteryRank == 5 ? target.Profile.Position : null,
                    active.MasteryRank < 5 && length > 0 ? new(Math.Sign(direction.X), Math.Sign(direction.Y), Math.Sign(direction.Z)) : null, true));
            }
        }
        var visibleEntities = state.Arena?.Instance?.EncounterId == e.Id ? ArenaProjection.Scene(state, user).Entities.Select(entity => entity.Id).ToHashSet() : [];
        var structures = state.Characters.SelectMany(c => c.Sheet?.Resources?.Arsenal?.Active ?? []).Where(a => a.Kind == RacialCapabilityKind.Klatka && a.EntityId is { } id && visibleEntities.Contains(id))
            .Select(a => new RacialStructureView(a.EntityId!, "Barreira manifesta")).ToArray();
        structures = [.. structures, .. (state.Arena?.Instance?.DynamicEntities ?? []).Where(en => visibleEntities.Contains(en.Id) && SpatialService.Enabled(en) && en.Rupture is { Consumed: false }).Select(en => new RacialStructureView(en.Id, en.Name))];
        RacialFormationView? formation = null;
        if (e.Pending is { Kind: "racial-enclosure", Formation: { } f } pending && Control(pending.ReactorId))
        { var v = f.Victims[f.Index]; var destination = RacialFormationRules.Suggest(state, e, f, v); formation = new(v.CharacterId, v.Natural, v.Total, f.Difficulty, v.Passed, destination is null, destination); }
        return new(entries.ToArray(), samples.ToArray(), tracks.ToArray(), structures, formation);
    }
    public static RacialInterruptionView? Interruption(CampaignState state, Encounter e, Guid user)
    {
        if (e.RacialInterruption is not { } pending || pending.Index >= pending.Victims.Length) return null;
        var victim = pending.Victims[pending.Index];
        if (!AccessPolicy.IsGameMaster(state, user) && !AccessPolicy.CanControl(state, user, victim.CharacterId)) return null;
        return new(victim.CharacterId, "Escolha de proteção da concentração", victim.Natural, victim.Total, pending.Difficulty);
    }
}
