using Dualidade.Domain;

namespace Dualidade.Rules;

public static class RacialBastionRules
{
    public static Result<RacialCapabilityQuote> PrepareFortress(CampaignState state, Encounter e, CombatChange c, Guid command, ManifestationDefinition d)
    {
        var actor = c.ActorId!.Value; var sheet = CombatValidation.Sheet(state, actor);
        var rank = CombatMath.Mastery(sheet, d.Access.MasteryId); var target = c.TargetId ?? actor;
        var protectedParticipant = e.Participants.SingleOrDefault(p => p.Profile.CharacterId == target);
        if (rank < 5 || c.Racial != new RacialCapabilityRequest(c.Racial!.Definition, Fortress: true) || protectedParticipant is null
            || target != actor && (protectedParticipant.Profile.Team is null || protectedParticipant.Profile.Team != e.Participants.Single(p => p.Profile.CharacterId == actor).Profile.Team
                || CombatMath.Distance(e.Participants.Single(p => p.Profile.CharacterId == actor).Profile.Position, protectedParticipant.Profile.Position) > 15)
            || state.Characters.Any(ch => (ch.Sheet?.Resources?.Arsenal?.Active ?? []).Any(a => a.Kind == RacialCapabilityKind.Bastion && a.ProtectedId == target)))
            return Result<RacialCapabilityQuote>.Fail("racial_fortress_unavailable");
        var turn = CombatActionRules.PrepareTurnAction(state, state.Revision, e.Id, actor, CombatCost.Main);
        if (!turn.IsSuccess) return Result<RacialCapabilityQuote>.Fail(turn.Error!);
        var policies = RacialArsenalCommands.Payment(state, actor, d);
        if (!policies.IsSuccess || policies.Value!.Length != 1) return Result<RacialCapabilityQuote>.Fail("racial_payment_requires_definition");
        var paid = EnergyRules.Pay(state, sheet, [RacialCapabilityRules.ContextPolicy(sheet, e.Participants.Single(p => p.Profile.CharacterId == actor), policies.Value[0] with { ReferenceCost = 1600 })], true, state.Timeline?.Seconds ?? 0);
        if (!paid.IsSuccess) return Result<RacialCapabilityQuote>.Fail(paid.Error!);
        var candidate = turn.Value! with { Characters = turn.Value!.Characters.Select(ch => ch.Id == actor ? ch with { Sheet = paid.Value!.Sheet } : ch).ToList() };
        var capacity = 2 * (100 + CombatMath.Attribute(sheet, AttributeKind.Will)) * (1 + .2m * rank) * RacialCapabilityRules.Amplification(sheet, RacialCapabilityKind.Bastion) * RacialTalents.Factor(state, sheet, TalentEffectKind.BastionResistance);
        candidate = RacialCapabilityRules.Store(candidate, actor, [.. sheet.Resources?.Arsenal?.Active ?? [],
            new(command.ToString("N"), c.Racial.Definition, RacialCapabilityKind.Bastion, state.Timeline?.Seconds ?? 0, null, rank, d.Source,
                Integrity: capacity, MaximumIntegrity: capacity, ProtectedId: target)]);
        return Result<RacialCapabilityQuote>.Success(new(candidate, d, CombatCost.Main, paid.Value!.OwnCost, 0));
    }

    public static decimal Absorb(CombatSession s, Guid target, DamageComponent[] components, decimal multiplier, string? impactId = null)
    {
        var layers = AbsorbLayers(s, target, components, multiplier, impactId);
        return layers.Conventional + layers.Fortress;
    }
    internal static (decimal Conventional, decimal Fortress, Guid? Guard, Guid? FortressOwner) AbsorbLayers(CombatSession s, Guid target, DamageComponent[] components, decimal multiplier, string? impactId = null)
    {
        var eligible = components.Where(BastionImpactRules.Eligible).Sum(c => checked(c.Amount * multiplier));
        if (eligible <= 0) return (0, 0, null, null);
        var shields = s.State.Characters.SelectMany(c => (c.Sheet?.Resources?.Arsenal?.Active ?? []).Where(a => a.Kind == RacialCapabilityKind.Bastion && a.ProtectedId == target).Select(a => (Owner: c.Id, Active: a))).ToArray();
        if (shields.Length > 1) throw new InvalidOperationException("racial_multiple_fortresses_unavailable");
        var response = s.Encounter.Pending?.Bastion ?? s.Encounter.Pending?.RacialResponse;
        var conventional = impactId is not null && s.Encounter.Pending?.Plan.Id == impactId && response is { Kind: RacialCapabilityKind.Bastion } && s.Encounter.Pending?.Plan.TargetId == target ? Math.Min(response.Absorption, eligible) : 0;
        if (conventional > 0) s.Encounter = s.Encounter with { Pending = s.Encounter.Pending!.Bastion is not null ? s.Encounter.Pending with { Bastion = response! with { Absorption = 0 } } : s.Encounter.Pending with { RacialResponse = response! with { Absorption = 0 } } };
        Guid? guard = conventional > 0 ? response!.ActorId : null;
        if (shields.Length == 0) return (conventional, 0, guard, null);
        var shield = shields[0];
        if (!RacialCapabilityRules.Bind(s.State, s.Encounter, shield.Owner, shield.Active.Definition).IsSuccess) return (conventional, 0, guard, null);
        var absorbed = Math.Min(shield.Active.Integrity ?? 0, eligible - conventional);
        var left = shield.Active.Integrity - absorbed;
        if (left <= 0) s.State = RacialArsenalCommands.End(s.State, shield.Owner, shield.Active.Id);
        else s.State = RacialCapabilityRules.Store(s.State, shield.Owner, s.Sheet(shield.Owner).Resources!.Arsenal!.Active.Select(a => a.Id == shield.Active.Id ? a with { Integrity = left } : a).ToArray());
        return (conventional, absorbed, guard, shield.Owner);
    }
}
