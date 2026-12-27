using Dualidade.Domain;

namespace Dualidade.Rules;

// Leitura do efeito tipado que a ficha realmente tem: talento adquirido, publicado, autorizado pelo mestre e com os pré-requisitos.
// O número vem da definição. Dois talentos com o mesmo efeito não somam: vale o maior.
public static class TalentEffects
{
    internal static IEnumerable<(TalentAcquisition Own, TalentEffect Effect)> All(CampaignState state, SheetState sheet)
    {
        if (sheet.Talents.Length == 0) yield break;
        var definitions = TalentExecutorRules.ExecutableRevisions(state);
        foreach (var own in sheet.Talents)
            if (definitions.FirstOrDefault(d => d.Id == own.DefinitionId && d.Version == own.Version) is { } d && SheetCatalog.IsPublishedTalent(d) && d.MinimumLevel <= sheet.Level
                && d.Prerequisites.All(id => sheet.Talents.Any(t => t.DefinitionId == id)))
                foreach (var effect in d.Effects ?? []) if (effect.Kind != TalentEffectKind.Manual) yield return (own, effect);
    }
    internal static (TalentAcquisition Own, TalentEffect Effect)? Find(CampaignState state, SheetState sheet, TalentEffectKind kind) =>
        All(state, sheet).Where(x => x.Effect.Kind == kind).OrderByDescending(x => x.Effect.Value).Select(x => ((TalentAcquisition, TalentEffect)?)x).FirstOrDefault();
    internal static decimal Value(CampaignState state, SheetState sheet, TalentEffectKind kind) => Find(state, sheet, kind)?.Effect.Value ?? 0;
    internal static bool Has(CampaignState state, SheetState sheet, TalentEffectKind kind) => Find(state, sheet, kind) is not null;
    // Sem limite declarado, o talento está sempre pronto.
    internal static bool Left(TalentAcquisition own) => own.MaxUses is null || own.RemainingUses > 0;
    // Com duas fontes, a esgotada não esconde a que ainda tem uso.
    private static (TalentAcquisition Own, TalentEffect Effect)? Source(CampaignState state, SheetState sheet, TalentEffectKind kind) =>
        All(state, sheet).Where(x => x.Effect.Kind == kind && Left(x.Own)).OrderByDescending(x => x.Effect.Value).Select(x => ((TalentAcquisition, TalentEffect)?)x).FirstOrDefault();
    internal static TalentAcquisition? Usable(CampaignState state, SheetState sheet, TalentEffectKind kind) => Source(state, sheet, kind)?.Own;
    internal static bool Ready(CampaignState state, SheetState sheet, TalentEffectKind kind) => Usable(state, sheet, kind) is not null;
    // Quem gasta o uso é quem dá o número: o efeito devolvido é o da fonte que pagou.
    internal static TalentEffect? Spend(CombatSession s, Guid actor, TalentEffectKind kind)
    {
        var sheet = s.Sheet(actor); if (Source(s.State, sheet, kind) is not { } source) return null;
        if (source.Own.MaxUses is not null) s.SetSheet(actor, sheet with { Talents = sheet.Talents.Select(t => t == source.Own ? t with { RemainingUses = t.RemainingUses - 1 } : t).ToArray() });
        return source.Effect;
    }

    private static bool Whole(decimal? value) => value is > 0 and <= 20 && value == decimal.Truncate(value.Value);
    private static bool Share(decimal? value) => value is > 0 and <= 1;
    public static bool ValidDefinition(TalentDefinition d) => (d.Effects ?? []).All(e => e.Kind switch
    {
        TalentEffectKind.Aim or TalentEffectKind.MovingShot or TalentEffectKind.AimCriticalMargin or TalentEffectKind.ExposedCritical or TalentEffectKind.MissOpening or TalentEffectKind.MissOpeningDie
            or TalentEffectKind.DefendedOpening or TalentEffectKind.RhythmBreak or TalentEffectKind.ExposedCriticalDie or TalentEffectKind.CounterDie or TalentEffectKind.CounterCritical
            or TalentEffectKind.DodgeOpening or TalentEffectKind.DodgeGuard or TalentEffectKind.UnarmedAlternation or TalentEffectKind.UnarmedAlternationDie or TalentEffectKind.GroundStrike
            or TalentEffectKind.FlankAccuracy or TalentEffectKind.ImpulseDie or TalentEffectKind.CoveringFire or TalentEffectKind.HeavyPenalty or TalentEffectKind.HeavySteadyPenalty
            or TalentEffectKind.CommittedPenalty or TalentEffectKind.HeavyWear or TalentEffectKind.HeavyProneDie or TalentEffectKind.HeavyImpulse => Whole(e.Value),
        TalentEffectKind.BlockResidual or TalentEffectKind.StandUpShare or TalentEffectKind.OffhandShare or TalentEffectKind.TechniqueSaving or TalentEffectKind.VoxSaving or TalentEffectKind.UpkeepSaving or TalentEffectKind.VoxUpkeepSaving or TalentEffectKind.MeditationRecovery or TalentEffectKind.SleepRecovery or TalentEffectKind.HeavyDamage or TalentEffectKind.CommittedDamage or TalentEffectKind.HeavyBlockPierce => Share(e.Value),
        TalentEffectKind.AimIgnoresPartialCover or TalentEffectKind.AimIgnoresHighCover or TalentEffectKind.AimByMovement or TalentEffectKind.MissOpeningPersists
            or TalentEffectKind.IgnoresDifficultTerrain => e.Value is null,
        // A sobretaxa comum é 25% por uso: o talento só pode baixá-la.
        TalentEffectKind.SurchargeStep or TalentEffectKind.VoxSurchargeStep => e.Value is >= 0 and < .25m,
        TalentEffectKind.SurchargeRelief or TalentEffectKind.OffhandSameTarget or TalentEffectKind.OffhandOtherTarget or TalentEffectKind.OffhandAfterMiss or TalentEffectKind.OffhandContrast or TalentEffectKind.OffhandCross or TalentEffectKind.DualGuard => Whole(e.Value),
        TalentEffectKind.OffhandFree or TalentEffectKind.SecondAttempt => e.Value is null && d.MaxUses is not null && d.RestRecharge != RechargeKind.None,
        TalentEffectKind.FeintBonus or TalentEffectKind.Challenge or TalentEffectKind.EscapeHardship => Whole(e.Value),
        TalentEffectKind.FeintPierce or TalentEffectKind.Sweep or TalentEffectKind.SplitStrike => Share(e.Value),
        // Metros.
        TalentEffectKind.HeavyPush or TalentEffectKind.ProjectionThrow or TalentEffectKind.RecoilStep => e.Value is > 0 and <= 10,
        // Reservado: o passo entre alvos exige declarar o segundo ataque antes de andar, e isso ainda é do mestre.
        TalentEffectKind.DanceStep => false,
        TalentEffectKind.MovementRecovery => Share(e.Value),
        TalentEffectKind.BlockHalving => Share(e.Value) && d.MaxUses is not null && d.RestRecharge != RechargeKind.None,
        TalentEffectKind.VoxStrike or TalentEffectKind.VoxRecited => Whole(e.Value),
        TalentEffectKind.QuickFeint or TalentEffectKind.FeintSlip or TalentEffectKind.FreeFeint or TalentEffectKind.UnarmedGrapple or TalentEffectKind.UnarmedTrip or TalentEffectKind.HeldTrip or TalentEffectKind.HeavyTrip
            or TalentEffectKind.HeldStaysDown or TalentEffectKind.ProjectionDamage or TalentEffectKind.ImpulseSlip or TalentEffectKind.BlockStands => e.Value is null,
        TalentEffectKind.FeintUnanswered or TalentEffectKind.Supremacy or TalentEffectKind.SweepAll or TalentEffectKind.ParryRecovery => e.Value is null && d.MaxUses is not null && d.RestRecharge != RechargeKind.None,
        TalentEffectKind.ComboStrike => Share(e.Value) && d.MaxUses is not null && d.RestRecharge != RechargeKind.None,
        TalentEffectKind.SurchargeWaiver or TalentEffectKind.VoxSurchargeWaiver or TalentEffectKind.DoubleLimit => e.Value is null && d.MaxUses is not null && d.RestRecharge != RechargeKind.None,
        // Minutos de meditação em dobro.
        TalentEffectKind.MeditationRenewal => e.Value is > 0 and <= 240 && d.MaxUses is not null && d.RestRecharge != RechargeKind.None,
        // Sem limite por descanso, a gratuita anularia o preço de Mirar.
        TalentEffectKind.AimAfterMove => e.Value is null && d.MaxUses is not null && d.RestRecharge != RechargeKind.None,
        TalentEffectKind.InstinctEdge or TalentEffectKind.RoarDifficulty or TalentEffectKind.TrackedAccuracy or TalentEffectKind.RuptureBonus or TalentEffectKind.SilenceBonus or TalentEffectKind.SustainedRounds => Whole(e.Value),
        TalentEffectKind.RegenerationLimit or TalentEffectKind.RegenerationSaving or TalentEffectKind.AnatomySaving or TalentEffectKind.TrackingReach or TalentEffectKind.ForgeIntegrity or TalentEffectKind.FlightMovement
            or TalentEffectKind.LeapReach or TalentEffectKind.BastionResistance or TalentEffectKind.CageIntegrity or TalentEffectKind.ReflectionSaving or TalentEffectKind.PerfectionAmplification => Share(e.Value),
        TalentEffectKind.EvasiveStep or TalentEffectKind.TargetDance or TalentEffectKind.PursuitMovement => e.Value is > 0 and <= 10,
        TalentEffectKind.Vigil or TalentEffectKind.VigilStops or TalentEffectKind.NarrowPassage or TalentEffectKind.SafePassage => e.Value is null,
        TalentEffectKind.VigilBonus => e.Value is null && d.MaxUses is not null && d.RestRecharge != RechargeKind.None,
        TalentEffectKind.LearningNatural or TalentEffectKind.LearningTransfer or TalentEffectKind.LearningFormal or TalentEffectKind.LearningNovice => Share(e.Value),
        TalentEffectKind.MentalRetry or TalentEffectKind.InsightRetry or TalentEffectKind.SocialRetry or TalentEffectKind.IncantationRetry or TalentEffectKind.FreeAnalysis => e.Value is null && d.MaxUses is not null && d.RestRecharge != RechargeKind.None,
        TalentEffectKind.IncantationGuard or TalentEffectKind.SenseBand => Whole(e.Value),
        TalentEffectKind.QuickVox or TalentEffectKind.StrikeVox => e.Value is >= 0 and <= 9 && e.Value == decimal.Truncate(e.Value.Value) && d.MaxUses is not null && d.RestRecharge != RechargeKind.None,
        TalentEffectKind.SignatureMemory or TalentEffectKind.HiddenShot or TalentEffectKind.MotiveReading => e.Value is null,
        TalentEffectKind.MeditationEntry => e.Value is > 0 and < 1,
        TalentEffectKind.StructureDamage => Share(e.Value),
        TalentEffectKind.RitualPreparation or TalentEffectKind.RitualSaving => e.Value is > 0 and < 1,
        TalentEffectKind.RitualFlaws or TalentEffectKind.RitualSubstitution => e.Value is null,
        TalentEffectKind.JumpReach => Share(e.Value),
        TalentEffectKind.GuardingHelp or TalentEffectKind.GiantManeuver => Whole(e.Value),
        TalentEffectKind.AllyBlock or TalentEffectKind.ImpactTrip => e.Value is null,
        TalentEffectKind.ReflexRetry or TalentEffectKind.DeathGrace or TalentEffectKind.Indomitable or TalentEffectKind.SupernaturalRetry => e.Value is null && d.MaxUses is not null && d.RestRecharge != RechargeKind.None,
        TalentEffectKind.TwinOpportunity => Share(e.Value) && d.MaxUses is not null && d.RestRecharge != RechargeKind.None,
        TalentEffectKind.PerfectionSurcharge => e.Value is >= 0 and < .25m,
        TalentEffectKind.QuickForge => e.Value is null,
        TalentEffectKind.FreeRegeneration => e.Value is null && d.MaxUses is not null && d.RestRecharge != RechargeKind.None,
        TalentEffectKind.BonusDash or TalentEffectKind.BonusDisengage or TalentEffectKind.BonusStance => e.Value is null && (d.MaxUses is null || d.RestRecharge != RechargeKind.None),
        _ => true
    });
}
