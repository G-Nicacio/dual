using Dualidade.Domain;

namespace Dualidade.Rules;

// Efeito tipado de revisão aprovada e adquirida; nunca inferir por nome ou raça.
public static class StrahlTalentRules
{
    public static bool ValidDefinition(TalentDefinition d) => (d.Effects ?? []).All(e => e.Kind switch
    {
        TalentEffectKind.StrahlProjection => e.Value == 2,
        TalentEffectKind.StrahlConcentratedDamage => e.Value == .15m,
        TalentEffectKind.StrahlProximity => e.Value is null,
        TalentEffectKind.StrahlDevastation => e.Value == .5m && d.MaxUses == 2 && d.RestRecharge == RechargeKind.Short,
        _ => true
    });
    public static TalentAcquisition? Acquisition(SheetState sheet, TalentDefinition[]? catalog, TalentEffectKind kind) => sheet.Talents.FirstOrDefault(a =>
        (catalog ?? []).Any(d => d.Id == a.DefinitionId && d.Version == a.Version && d.Cost == a.Cost && SheetCatalog.IsPublishedTalent(d)
            && d.MinimumLevel <= sheet.Level && d.Prerequisites.All(id => sheet.Talents.Any(t => t.DefinitionId == id))
            && (d.Effects ?? []).Any(e => e.Kind == kind && e.Value == (kind == TalentEffectKind.StrahlProjection ? 2 : kind == TalentEffectKind.StrahlConcentratedDamage ? .15m : kind == TalentEffectKind.StrahlDevastation ? .5m : null))
            && (kind != TalentEffectKind.StrahlDevastation || d.MaxUses == 2 && d.RestRecharge == RechargeKind.Short
                && a.MaxUses == 2 && a.RestRecharge == RechargeKind.Short && a.RemainingUses is >= 0 and <= 2)));
    public static bool Has(SheetState sheet, TalentDefinition[]? catalog, TalentEffectKind kind) => Acquisition(sheet, catalog, kind) is not null;
    public static decimal Proximity(decimal distance) => distance <= 1.5m ? 1.5m : distance <= 3 ? 1.25m : distance <= 6 ? 1.1m : 1;
    public static StrahlBenefits Benefits(CampaignState state, Encounter e, ActionPlan plan, Position3? targetPosition = null, Position3? actorPosition = null)
    {
        var sheet = CombatValidation.Sheet(state, plan.ActorId); var attack = CombatValidation.Participant(e, plan.ActorId).Profile.Attacks.Single(a => a.Id == plan.AttackId);
        var rank = CombatMath.Mastery(sheet, attack.MasteryId);
        var proximity = Has(sheet, TalentExecutorRules.ExecutableRevisions(state), TalentEffectKind.StrahlProximity)
            ? Proximity(Distance(state, e, plan.ActorId, plan.TargetId!.Value, targetPosition ?? plan.OpportunityPosition, actorPosition)) : 1;
        var factor = (Has(sheet, TalentExecutorRules.ExecutableRevisions(state), TalentEffectKind.StrahlConcentratedDamage) ? 1.15m : 1) * proximity * (plan.StrahlAmplified ? 1.5m : 1);
        return new(rank, rank >= 4, rank >= 5, Has(sheet, TalentExecutorRules.ExecutableRevisions(state), TalentEffectKind.StrahlProjection) ? 2 : 0, proximity,
            StrahlRules.Damage * factor, Acquisition(sheet, TalentExecutorRules.ExecutableRevisions(state), TalentEffectKind.StrahlDevastation)?.RemainingUses, plan.StrahlAmplified);
    }
    public static decimal Distance(CampaignState state, Encounter e, Guid actor, Guid target, Position3? at = null, Position3? origin = null)
    {
        if (!ArenaRules.Attached(state, e)) return CombatMath.Distance(origin ?? CombatValidation.Participant(e, actor).Profile.Position, at ?? CombatValidation.Participant(e, target).Profile.Position);
        var scene = PerceptionService.Scene(state, e); var a = scene.Tokens.Single(t => t.CharacterId == actor); var b = scene.Tokens.Single(t => t.CharacterId == target);
        return SpatialService.Distance(origin ?? a.Position, a.Body, at ?? b.Position, b.Body);
    }
}
