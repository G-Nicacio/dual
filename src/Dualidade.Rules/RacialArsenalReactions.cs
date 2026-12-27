using Dualidade.Domain;

namespace Dualidade.Rules;

public static class RacialArsenalReactions
{
    public static decimal ForcedFraction(SheetState sheet, int rank) => Math.Max(0, 1 - (.5m + .1m * rank)) * (RacialCapabilityRules.Doskonalosc(sheet) ? .5m : 1);
    public static Result<RacialCapabilityQuote> PreparePrzeskok(CampaignState state, Encounter e, CombatChange c, ManifestationDefinition d, SpatialScene? perceived)
    {
        Result<RacialCapabilityQuote> Fail(string error) => Result<RacialCapabilityQuote>.Fail(error);
        var actor = c.ActorId!.Value; var r = c.Racial!; var p = e.Participants.Single(p => p.Profile.CharacterId == actor);
        var sheet = CombatValidation.Sheet(state, actor); var rank = CombatMath.Mastery(sheet, d.Access.MasteryId);
        if (e.Pending is not { Kind: "attack", RacialResponse: null } pending || pending.ReactorId != actor || (pending.VoxReactionUsed || pending.TrwanieReactionUsed) && actor == (pending.Priority?.PrimaryReactorId ?? pending.ReactorId)
            || rank < 4 || !CombatValidation.Living(sheet) || p.ReactionsUsed >= p.ReactionLimit
            || CombatValidation.Restricted(TrwanieRules.Effective(sheet, p), ActionRestriction.Reaction | ActionRestriction.Body | ActionRestriction.Movement)
            || r != new RacialCapabilityRequest(r.Definition, Destination: r.Destination) || c.TargetId is not null || c.PhysicalRolls is not null)
            return Fail("racial_reaction_unavailable");
        var policies = RacialArsenalCommands.Payment(state, actor, d); if (!policies.IsSuccess) return Fail(policies.Error!);
        var paid = EnergyRules.Pay(state, sheet, policies.Value!.Select(policy => RacialCapabilityRules.ContextPolicy(sheet, p, policy)).ToArray(), true, state.Timeline?.Seconds ?? 0);
        if (!paid.IsSuccess) return Fail(paid.Error!);
        var paidState = state with { Characters = state.Characters.Select(c => c.Id == actor ? c with { Sheet = paid.Value!.Sheet } : c).ToList() };
        var moved = RacialArsenalEffects.Przeskok(paidState, e.Id, actor, d, r.Destination, rank, perceived, .5m);
        if (!moved.IsSuccess) return Fail(moved.Error!);
        var next = moved.Value!; var changed = CombatEngine.Find(next, e.Id)!;
        var range = CombatValidation.Attack(next, changed, pending.Plan);
        if (!range.IsSuccess && range.Error is not ("combat_target_out_of_range" or "spatial_action_unavailable")) return Fail(range.Error!);
        next = next with
        {
            Encounters = next.Encounters!.Select(n => n.Id == e.Id ? n with
            {
                Pending = pending with { RacialResponse = new(RacialCapabilityKind.Przeskok, actor, r.Definition, Evaded: !range.IsSuccess) },
                Participants = n.Participants.Select(p => p.Profile.CharacterId == actor ? p with { ReactionsUsed = p.ReactionsUsed + 1 } : p).ToArray()
            } : n).ToArray()
        };
        return Result<RacialCapabilityQuote>.Success(new(next, d, null, paid.Value!.OwnCost, 0, true));
    }
    public static Result<RacialCapabilityQuote> Prepare(CampaignState state, Encounter e, CombatChange c, Guid command, ManifestationDefinition d, SpatialScene? perceived = null)
    {
        Result<RacialCapabilityQuote> Fail(string error) => Result<RacialCapabilityQuote>.Fail(error);
        var actor = c.ActorId!.Value; var r = c.Racial!; var kind = d.Targeting.Racial!.Kind;
        if (e.Pending is not { } pending || pending.RacialResponse is not null || (pending.VoxReactionUsed || pending.TrwanieReactionUsed) && actor == (pending.Priority?.PrimaryReactorId ?? pending.ReactorId)
            || !e.Started || e.Ended || state.Table?.Paused == true || e.RoundDue || e.RegenerationWindow is not null || e.AnatomyProtections is not null || e.DamageReroll is not null
            || e.DivineMaintenance is not null || state.Timeline?.Decision is not null) return Fail("racial_reaction_unavailable");
        var sheet = CombatValidation.Sheet(state, actor); var participant = e.Participants.Single(p => p.Profile.CharacterId == actor);
        if (!CombatValidation.Living(sheet) || participant.ReactionsUsed >= participant.ReactionLimit
            || CombatValidation.Restricted(TrwanieRules.Effective(sheet, participant), ActionRestriction.Body | ActionRestriction.Reaction)) return Fail("racial_reaction_unavailable");
        var policies = RacialArsenalCommands.Payment(state, actor, d); if (!policies.IsSuccess) return Fail(policies.Error!);
        var paid = EnergyRules.Pay(state, sheet, policies.Value!.Select(p => RacialCapabilityRules.ContextPolicy(sheet, participant, p)).ToArray(), true, state.Timeline?.Seconds ?? 0);
        if (!paid.IsSuccess) return Fail(paid.Error!);
        var rank = CombatMath.Mastery(sheet, d.Access.MasteryId); var target = pending.Plan.TargetId;
        var response = new RacialResponse(kind, actor, r.Definition);
        switch (kind)
        {
            case RacialCapabilityKind.Bastion:
                if (pending.Bastion is not null) return Fail("racial_conventional_bastion_already_committed");
                if (pending.Kind != "attack" || target is null || r != new RacialCapabilityRequest(r.Definition)
                    || c.TargetId is not null || target != actor && (rank < 4 || participant.Profile.Team is null
                        || participant.Profile.Team != e.Participants.Single(p => p.Profile.CharacterId == target).Profile.Team || CombatMath.Distance(participant.Profile.Position,
                        e.Participants.Single(p => p.Profile.CharacterId == target).Profile.Position) > 15)) return Fail("racial_reaction_unavailable");
                var incoming = e.Participants.Single(p => p.Profile.CharacterId == pending.Plan.ActorId).Profile.Attacks.Single(a => a.Id == pending.Plan.AttackId);
                if (incoming.Strahl is null && (incoming.FixedDamage?.Length ?? 0) + (incoming.Dice.Length > 0 ? 1 : 0) > 1
                    && (e.Participants.Single(p => p.Profile.CharacterId == target).Profile.Mitigations ?? []).Any(m => m.FlatReduction > 0))
                    return Fail("flat_mitigation_distribution_requires_arbitration");
                response = response with
                {
                    Absorption = (100 + CombatMath.Attribute(sheet, AttributeKind.Will)) * (1 + .2m * rank)
                    * RacialCapabilityRules.Amplification(sheet, kind) * RacialTalents.Factor(state, sheet, TalentEffectKind.BastionResistance)
                };
                break;
            case RacialCapabilityKind.Kotwica:
                if (pending.PrimaryRacial is { Kind: RacialCapabilityKind.Kotwica }) return Fail("racial_kotwica_already_committed");
                if (pending.Kind != "maneuver" || target is null || r != new RacialCapabilityRequest(r.Definition) || c.TargetId is not null
                    || pending.Plan.Maneuver is not (ManeuverKind.Push or ManeuverKind.Pull or ManeuverKind.Throw or ManeuverKind.Trip)
                    || pending.Plan.Maneuver == ManeuverKind.Trip && rank < 4) return Fail("racial_reaction_unavailable");
                if (target != actor)
                {
                    if (rank < 5 || !ArenaRules.Attached(state, e)) return Fail("racial_reaction_unavailable");
                    var scene = PerceptionService.Scene(state, e); var own = scene.Tokens.Single(t => t.CharacterId == actor); var ally = scene.Tokens.Single(t => t.CharacterId == target);
                    if (own.Team is null || own.Team != ally.Team || SpatialService.Distance(own.Position, own.Body, ally.Position, ally.Body) > scene.Settings.Tolerance)
                        return Fail("racial_reaction_unavailable");
                }
                response = response with { ForcedFraction = ForcedFraction(sheet, rank), StabilityBonus = rank >= 4 ? 5 : 0 };
                if (pending.Plan.Destination is { } at && ArenaRules.Attached(state, e))
                {
                    var profile = state.Arena!.Instance!.Profiles.Single(p => p.CharacterId == target); var start = protectedPosition(e, target.Value);
                    var end = SpatialService.Lerp(start, at, response.ForcedFraction);
                    if (!SpatialService.Segment(PerceptionService.Scene(state, e), profile, start, end, true)) return Fail("racial_destination_unavailable");
                }
                break;
            case RacialCapabilityKind.Hollenschrei:
                return RacialInterruptionRules.Prepare(state, e, c, command, d, perceived);
            case RacialCapabilityKind.Odbicie:
                return RacialReflectionRules.Prepare(state, e, c, command, d);
            default: return Fail("racial_modality_not_adapted");
        }
        var next = state with
        {
            Characters = state.Characters.Select(ch => ch.Id == actor ? ch with { Sheet = paid.Value!.Sheet } : ch).ToList(),
            Encounters = state.Encounters!.Select(n => n.Id == e.Id ? n with
            {
                Pending = pending with { RacialResponse = response },
                Participants = n.Participants.Select(p => p.Profile.CharacterId == actor ? p with { ReactionsUsed = checked(p.ReactionsUsed + 1) } : p).ToArray()
            } : n).ToArray()
        };
        return Result<RacialCapabilityQuote>.Success(new(next, d, null, paid.Value!.OwnCost, 0, true));
    }
    private static Position3 protectedPosition(Encounter e, Guid actor) => e.Participants.Single(p => p.Profile.CharacterId == actor).Profile.Position;

}
