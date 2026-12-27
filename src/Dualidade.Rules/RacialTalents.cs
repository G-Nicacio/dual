using Dualidade.Domain;

namespace Dualidade.Rules;

// Talentos raciais que só mudam um número da capacidade de origem. A capacidade continua exigindo o acesso dela:
// quem perde a forma ou a natureza perde também o que o talento somava.
public static class RacialTalents
{
    public static decimal Value(CampaignState? state, SheetState sheet, TalentEffectKind kind) => state is null || sheet.Talents.Length == 0 ? 0 : TalentEffects.Value(state, sheet, kind);
    public static decimal Factor(CampaignState? state, SheetState sheet, TalentEffectKind kind) => 1 + Value(state, sheet, kind);

    // Só existe enquanto o Instinto racial estiver contando.
    public static decimal Instinct(CampaignState state, SheetState sheet) => sheet.Talents.Length > 0 && RacialCapabilityRules.InstinctBonus(sheet) > 0 ? Value(state, sheet, TalentEffectKind.InstinctEdge) : 0;

    // Soma à Cisza ativa; sem ela não há o que somar.
    public static decimal Interruption(CampaignState state, SheetState sheet, decimal at) => RacialArsenalEffects.InterruptionBonus(sheet, at) is > 0 and var silence
        ? silence + Value(state, sheet, TalentEffectKind.SilenceBonus) : 0;

    public static decimal TrackingRange(CampaignState state, SheetState sheet, int rank) => (100 + 20 * rank) * Factor(state, sheet, TalentEffectKind.TrackingReach);
    // Rastreado de verdade: amostra ainda valendo e alvo dentro do alcance da capacidade.
    public static decimal Tracked(CombatSession s, Guid actor, Guid target)
    {
        var sheet = s.Sheet(actor); if (Value(s.State, sheet, TalentEffectKind.TrackedAccuracy) is not (> 0 and var bonus)) return 0;
        var distance = CombatMath.Distance(s.Participant(actor).Profile.Position, s.Participant(target).Profile.Position);
        return (sheet.Resources?.Arsenal?.Active ?? []).Any(a => a.Kind == RacialCapabilityKind.Blutspur && a.TrackedTargetId == target && a.ExpiresAt > s.Time
            && RacialCapabilityRules.HasNature(sheet, a.Kind) && distance <= TrackingRange(s.State, sheet, a.MasteryRank)) ? bonus : 0;
    }
}
