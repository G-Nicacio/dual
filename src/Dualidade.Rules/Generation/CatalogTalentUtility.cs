using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public enum TalentUtilityBasis
{
    Measured,    // A conta do motor mudou, ou não, um número desta ficha.
    Contextual,  // Aproximação: o efeito depende da cena, e o valor vem do papel, do equipamento e do que a ficha sabe fazer.
    Unusable     // Esta ficha não tem como disparar o efeito: comprovadamente nulo.
}
public sealed record TalentUtility(decimal Value, TalentUtilityBasis Basis);

// O que a escolha precisa saber da ficha e do pedido. Weapons vem do equipamento indicado pelo mestre; vazio, vale a maestria.
public sealed record TalentChoiceContext(SpecializationRole Role, IReadOnlyDictionary<string, decimal> SkillWeights,
    IReadOnlyDictionary<string, decimal> Weapons, bool TwoWeapons, bool Shield, bool Vox);

// Quanto cada talento serve a uma ficha pronta (diretriz de 27/12/2026, §1). É só ordem de preferência na construção: não simula luta,
// não dá nota à ficha e não prova o ótimo. O que não tem medida recebe avaliação contextual, nunca zero.
public static class CatalogTalentUtility
{
    private enum Area { Offense, Defense, Mobility, Control, Support, Energy, Mind, Social, Lore }
    private enum Mode { Any, Melee, Heavy, Ranged, Throwing, TwoWeapons, Unarmed, Block, Parry, Vox, Energy, Technique, Study }

    // Ofensiva, defesa, mobilidade, controle, apoio, Energy, mente, social e saber.
    private static decimal[] Weights(SpecializationRole role) => role switch
    {
        SpecializationRole.Artillery => [3, 1, 1.2m, 1, .5m, 2, .5m, .2m, .6m],
        SpecializationRole.Tank => [1, 3, .8m, 1.2m, 1, .8m, 1, .3m, .2m],
        SpecializationRole.Protector => [1, 2.6m, 1, 1.5m, 2.4m, .8m, .8m, .3m, .3m],
        SpecializationRole.Controller => [1, 1, 1, 3, 1, 1.5m, 1.2m, .4m, .8m],
        SpecializationRole.Duelist => [3, 1.5m, 1.8m, 1, .4m, .5m, .5m, .3m, .2m],
        SpecializationRole.Skirmisher => [2, 1.3m, 3, 1, .5m, .6m, .5m, .3m, .3m],
        SpecializationRole.Support => [.6m, 1.5m, 1, 1.2m, 3, 1.5m, 1, .8m, 1],
        _ => [1.5m, 1.5m, 1.5m, 1.2m, 1, 1, 1, .8m, .8m]
    };

    // Os números das cinco leituras abaixo já entram nas contas de combate e de perícia; para eles vale a medida.
    private static bool Counted(TalentEffectKind kind) => kind is TalentEffectKind.PassiveDodge or TalentEffectKind.PassiveBlock or TalentEffectKind.PassiveMovement
        or TalentEffectKind.StarterObservation or TalentEffectKind.StarterEloquence;

    public static Result<IReadOnlyDictionary<string, TalentUtility>> Read(CandidateMasteries candidate, IReadOnlyCollection<TalentDefinition> definitions,
        TalentChoiceContext context, OptimizationRecipe recipe) => Read(candidate.Project(), definitions, context, recipe);

    public static Result<IReadOnlyDictionary<string, TalentUtility>> Read(SheetState sheet, IReadOnlyCollection<TalentDefinition> definitions,
        TalentChoiceContext context, OptimizationRecipe recipe)
    {
        var counted = definitions.Where(definition => definition.Effects is [{ } effect] && Counted(effect.Kind)).ToArray();
        var gains = CandidateOptimization.TalentGains(sheet, recipe, context.SkillWeights, ReviewedStarterTalents.Measured(counted));
        if (!gains.IsSuccess)
            return Result<IReadOnlyDictionary<string, TalentUtility>>.Fail(gains.Error!);
        var best = gains.Value!.Values.DefaultIfEmpty(0).Max();
        var ranks = sheet.Masteries.Where(mastery => mastery.Rank > 0).ToDictionary(mastery => mastery.GroupId, mastery => mastery.Rank, StringComparer.Ordinal);
        var top = Math.Max(1, ranks.Where(pair => SheetCatalog.Masteries.Any(group => group.Conventional && group.Id == pair.Key)).Select(pair => pair.Value).DefaultIfEmpty(0).Max());
        var mean = SheetCatalog.Skills.Average(id => context.SkillWeights.GetValueOrDefault(id, 1));
        var areas = Weights(context.Role);
        var noEnergy = (sheet.Secrets.EnergyStock ?? 0) <= 0;
        var noVox = RacialAccessRules.Inspect(sheet).Vox == RacialEligibility.Ineligible;

        // Maestria e arma indicada dizem o que a pessoa usa. O piso existe porque ela ainda pode pegar outra arma: improvável não é impossível.
        decimal Uses(params string[] families) => Math.Max(.12m, families.Max(id => Math.Max((decimal)ranks.GetValueOrDefault(id) / top, context.Weapons.GetValueOrDefault(id))));
        decimal Fit(Mode mode) => mode switch
        {
            Mode.Melee => Uses("short-blades", "long-blades", "polearms", "blunt", "flexible", "martial-arts"),
            Mode.Heavy => Uses("blunt", "polearms", "long-blades"),
            Mode.Ranged => Uses("bows", "crossbows", "firearms"),
            Mode.Throwing => Math.Max(.2m, Uses("short-blades", "polearms") * .7m),
            Mode.TwoWeapons => context.TwoWeapons ? 1 : .5m * Uses("short-blades", "long-blades", "martial-arts"),
            Mode.Unarmed => Uses("martial-arts"),
            Mode.Block => context.Shield ? 1 : Math.Max(.4m, Uses("shields")),
            Mode.Parry => .8m * Uses("long-blades", "short-blades", "polearms", "flexible"),
            Mode.Vox => context.Vox ? 1 : ranks.ContainsKey("vox") ? .9m : .15m,
            Mode.Technique => sheet.HistoricalClass == CharacterClass.Supernatural ? 1 : .25m,
            Mode.Study => .35m,
            _ => 1
        };

        return Result<IReadOnlyDictionary<string, TalentUtility>>.Success(definitions.ToDictionary(definition => definition.Id, definition =>
        {
            var effects = definition.Effects ?? [];
            // Efeito que a ficha não tem como disparar não vale nada, por mais que o papel goste da área.
            // Talento racial sem requisito escrito pode ser comprado por qualquer um, mas só serve a quem tem a capacidade.
            if (noVox && definition.Id == "CJ03" || effects.Length > 0 && effects.All(effect => Ability(effect.Kind) is { } ability && !RacialKnowledgeRules.Knows(sheet, ability)) || effects.Length > 0 && effects.All(effect => Describe(effect.Kind).Mode is var mode && (mode == Mode.Vox && noVox || mode is Mode.Vox or Mode.Energy or Mode.Technique && noEnergy)))
                return new TalentUtility(0, TalentUtilityBasis.Unusable);
            if (effects is [{ } only] && Counted(only.Kind))
            {
                var gain = gains.Value[definition.Id];
                return new(gain <= 0 || best <= 0 ? 0 : decimal.Round(Skilled(definition, areas[(int)Describe(only.Kind).Area]) * (.6m + .8m * gain / best), 4), TalentUtilityBasis.Measured);
            }
            // Narrativo ou sem leitura própria: o mestre arbitra, e aqui vale o que a categoria promete.
            var value = effects.Length == 0 || effects.All(effect => effect.Kind == TalentEffectKind.Manual) ? .8m * Skilled(definition, 1)
                : effects.Max(effect => { var (area, mode, strength) = Describe(effect.Kind); return areas[(int)area] * Fit(mode) * strength; }) + .25m * (effects.Length - 1);
            return new(decimal.Round(Math.Max(.02m, effects.Any(effect => effect.Kind == TalentEffectKind.ReviewedContextualCheck) ? Skilled(definition, Scene(definition.Id)) : value), 4), TalentUtilityBasis.Contextual);
        }, StringComparer.Ordinal));

        // Perícia que a receita prefere puxa o talento ligado a ela, com o mesmo teto da escolha antiga.
        decimal Skilled(TalentDefinition definition, decimal weight) => ReviewedStarterTalents.LinkedSkills(definition) is { Length: > 0 } skills && mean > 0
            ? weight * Math.Clamp(skills.Max(id => context.SkillWeights.GetValueOrDefault(id, 1)) / mean, .25m, 4) : weight;
        decimal Scene(string id) => (id[..2] switch { "DF" => areas[(int)Area.Defense], "MB" => areas[(int)Area.Mobility], "EN" => areas[(int)Area.Energy], "CJ" => areas[(int)Area.Lore], _ => areas[(int)Area.Mind] }) * .6m;
    }

    // Área, jeito de lutar que dispara o efeito e força aproximada. Tipo novo sem linha própria vale como utilidade geral.
    private static (Area Area, Mode Mode, decimal Strength) Describe(TalentEffectKind kind) => kind switch
    {
        TalentEffectKind.StrahlProjection or TalentEffectKind.StrahlConcentratedDamage or TalentEffectKind.StrahlProximity or TalentEffectKind.StrahlDevastation => (Area.Offense, Mode.Energy, 1.2m),
        TalentEffectKind.PassiveDodge => (Area.Defense, Mode.Any, 1),
        TalentEffectKind.PassiveBlock or TalentEffectKind.ReviewedDefensiveWear or TalentEffectKind.BlockResidual or TalentEffectKind.BlockHalving or TalentEffectKind.BlockStands => (Area.Defense, Mode.Block, 1),
        TalentEffectKind.PassiveParry or TalentEffectKind.ParryRecovery or TalentEffectKind.DualGuard => (Area.Defense, Mode.Parry, 1),
        TalentEffectKind.ReviewedRiposte or TalentEffectKind.CounterDie or TalentEffectKind.CounterCritical => (Area.Offense, Mode.Parry, 1),
        TalentEffectKind.PassiveMovement or TalentEffectKind.StarterDash or TalentEffectKind.StarterFirstTurnMovement or TalentEffectKind.BonusDash or TalentEffectKind.BonusDisengage
            or TalentEffectKind.RecoilStep or TalentEffectKind.DanceStep or TalentEffectKind.MovementRecovery or TalentEffectKind.TargetDance or TalentEffectKind.PursuitMovement => (Area.Mobility, Mode.Any, 1),
        TalentEffectKind.ReviewedDifficultTerrain or TalentEffectKind.IgnoresDifficultTerrain or TalentEffectKind.ReviewedFallDamage or TalentEffectKind.StandUpShare
            or TalentEffectKind.JumpReach or TalentEffectKind.NarrowPassage or TalentEffectKind.SafePassage => (Area.Mobility, Mode.Any, .7m),
        TalentEffectKind.StarterObservation or TalentEffectKind.SenseBand or TalentEffectKind.FreeAnalysis or TalentEffectKind.InsightRetry or TalentEffectKind.MotiveReading => (Area.Mind, Mode.Any, .8m),
        TalentEffectKind.StarterEloquence or TalentEffectKind.SocialRetry => (Area.Social, Mode.Any, .9m),
        TalentEffectKind.ReviewedObstinacy or TalentEffectKind.DodgeGuard or TalentEffectKind.EvasiveStep or TalentEffectKind.ReflexRetry or TalentEffectKind.DeathGrace
            or TalentEffectKind.Indomitable or TalentEffectKind.BonusStance or TalentEffectKind.EscapeHardship => (Area.Defense, Mode.Any, 1),
        TalentEffectKind.GuardingHelp or TalentEffectKind.AllyBlock => (Area.Support, Mode.Any, 1.1m),
        TalentEffectKind.ReviewedVoxLearningSlots or TalentEffectKind.IncantationRetry or TalentEffectKind.IncantationGuard or TalentEffectKind.SignatureMemory => (Area.Lore, Mode.Vox, 1.1m),
        TalentEffectKind.VoxSaving or TalentEffectKind.VoxSurchargeStep or TalentEffectKind.VoxUpkeepSaving or TalentEffectKind.VoxSurchargeWaiver or TalentEffectKind.ReviewedItinerantRecitation
            or TalentEffectKind.QuickVox => (Area.Energy, Mode.Vox, 1.2m),
        TalentEffectKind.VoxStrike or TalentEffectKind.VoxRecited or TalentEffectKind.StrikeVox => (Area.Offense, Mode.Vox, 1),
        TalentEffectKind.ReviewedReposeRecovery or TalentEffectKind.ReviewedEnergyFlow or TalentEffectKind.DoubleLimit or TalentEffectKind.MeditationRecovery or TalentEffectKind.SleepRecovery
            or TalentEffectKind.MeditationRenewal or TalentEffectKind.MeditationEntry => (Area.Energy, Mode.Energy, .9m),
        TalentEffectKind.TechniqueSaving or TalentEffectKind.SurchargeStep or TalentEffectKind.UpkeepSaving or TalentEffectKind.SurchargeRelief or TalentEffectKind.SurchargeWaiver => (Area.Energy, Mode.Technique, 1.1m),
        TalentEffectKind.ReviewedMasteryLearning or TalentEffectKind.LearningNatural or TalentEffectKind.LearningTransfer or TalentEffectKind.LearningFormal or TalentEffectKind.LearningNovice => (Area.Mind, Mode.Study, .8m),
        TalentEffectKind.Aim or TalentEffectKind.AimIgnoresPartialCover or TalentEffectKind.AimCriticalMargin or TalentEffectKind.AimByMovement or TalentEffectKind.AimIgnoresHighCover
            or TalentEffectKind.AimAfterMove or TalentEffectKind.MovingShot or TalentEffectKind.HiddenShot => (Area.Offense, Mode.Ranged, 1.1m),
        TalentEffectKind.CoveringFire => (Area.Control, Mode.Ranged, 1),
        TalentEffectKind.ExposedCritical or TalentEffectKind.MissOpening or TalentEffectKind.MissOpeningPersists or TalentEffectKind.MissOpeningDie or TalentEffectKind.DefendedOpening
            or TalentEffectKind.RhythmBreak or TalentEffectKind.ExposedCriticalDie or TalentEffectKind.DodgeOpening or TalentEffectKind.FlankAccuracy or TalentEffectKind.QuickFeint
            or TalentEffectKind.FeintBonus or TalentEffectKind.FeintSlip or TalentEffectKind.FeintPierce or TalentEffectKind.FeintUnanswered or TalentEffectKind.FreeFeint or TalentEffectKind.SecondAttempt
            or TalentEffectKind.Sweep or TalentEffectKind.SweepAll or TalentEffectKind.SplitStrike or TalentEffectKind.TwinOpportunity => (Area.Offense, Mode.Melee, 1),
        TalentEffectKind.Challenge or TalentEffectKind.Vigil or TalentEffectKind.VigilStops or TalentEffectKind.VigilBonus or TalentEffectKind.Supremacy => (Area.Control, Mode.Melee, 1.1m),
        TalentEffectKind.UnarmedAlternation or TalentEffectKind.UnarmedAlternationDie or TalentEffectKind.ComboStrike => (Area.Offense, Mode.Unarmed, 1.1m),
        TalentEffectKind.GroundStrike or TalentEffectKind.UnarmedGrapple or TalentEffectKind.UnarmedTrip or TalentEffectKind.HeldTrip or TalentEffectKind.HeldStaysDown
            or TalentEffectKind.ProjectionDamage or TalentEffectKind.ProjectionThrow => (Area.Control, Mode.Unarmed, 1),
        TalentEffectKind.HeavyPenalty or TalentEffectKind.HeavyDamage or TalentEffectKind.HeavySteadyPenalty or TalentEffectKind.CommittedPenalty or TalentEffectKind.CommittedDamage
            or TalentEffectKind.HeavyWear or TalentEffectKind.HeavyProneDie or TalentEffectKind.HeavyBlockPierce or TalentEffectKind.HeavyImpulse or TalentEffectKind.StructureDamage => (Area.Offense, Mode.Heavy, 1.1m),
        TalentEffectKind.HeavyTrip or TalentEffectKind.HeavyPush or TalentEffectKind.GiantManeuver or TalentEffectKind.ImpactTrip => (Area.Control, Mode.Heavy, 1),
        TalentEffectKind.ImpulseDie or TalentEffectKind.ImpulseSlip => (Area.Offense, Mode.Melee, .9m),
        TalentEffectKind.OffhandShare or TalentEffectKind.OffhandSameTarget or TalentEffectKind.OffhandOtherTarget or TalentEffectKind.OffhandAfterMiss or TalentEffectKind.OffhandContrast
            or TalentEffectKind.OffhandCross or TalentEffectKind.OffhandFree => (Area.Offense, Mode.TwoWeapons, 1.1m),
        TalentEffectKind.RegenerationLimit or TalentEffectKind.RegenerationSaving or TalentEffectKind.AnatomySaving or TalentEffectKind.FreeRegeneration => (Area.Defense, Mode.Energy, 1.3m),
        TalentEffectKind.InstinctEdge or TalentEffectKind.TrackedAccuracy or TalentEffectKind.RuptureBonus or TalentEffectKind.PerfectionAmplification or TalentEffectKind.PerfectionSurcharge => (Area.Offense, Mode.Any, 1.2m),
        TalentEffectKind.TrackingReach => (Area.Mind, Mode.Any, 1),
        TalentEffectKind.RoarDifficulty or TalentEffectKind.CageIntegrity or TalentEffectKind.SilenceBonus => (Area.Control, Mode.Energy, 1.3m),
        TalentEffectKind.ForgeIntegrity or TalentEffectKind.QuickForge => (Area.Offense, Mode.Energy, 1),
        TalentEffectKind.FlightMovement or TalentEffectKind.LeapReach => (Area.Mobility, Mode.Any, 1.3m),
        TalentEffectKind.BastionResistance or TalentEffectKind.SustainedRounds => (Area.Support, Mode.Energy, 1.3m),
        TalentEffectKind.ReflectionSaving => (Area.Defense, Mode.Energy, 1.2m),
        TalentEffectKind.MentalRetry => (Area.Mind, Mode.Any, .9m),
        TalentEffectKind.SupernaturalRetry => (Area.Defense, Mode.Any, .9m),
        TalentEffectKind.RitualPreparation or TalentEffectKind.RitualSaving or TalentEffectKind.RitualFlaws or TalentEffectKind.RitualSubstitution => (Area.Lore, Mode.Any, .8m),
        _ => (Area.Mind, Mode.Any, .7m)
    };

    private static RacialAbility? Ability(TalentEffectKind kind) => kind switch
    {
        TalentEffectKind.StrahlProjection or TalentEffectKind.StrahlConcentratedDamage or TalentEffectKind.StrahlProximity or TalentEffectKind.StrahlDevastation => RacialAbility.Strahl,
        TalentEffectKind.RegenerationLimit or TalentEffectKind.RegenerationSaving or TalentEffectKind.AnatomySaving or TalentEffectKind.FreeRegeneration => RacialAbility.Regeneration,
        TalentEffectKind.InstinctEdge => RacialAbility.Instinct,
        TalentEffectKind.TrackingReach or TalentEffectKind.TrackedAccuracy => RacialAbility.Blutspur,
        TalentEffectKind.RoarDifficulty => RacialAbility.Hollenschrei,
        TalentEffectKind.ForgeIntegrity or TalentEffectKind.QuickForge => RacialAbility.Zbrojownia,
        TalentEffectKind.FlightMovement => RacialAbility.Flight,
        TalentEffectKind.LeapReach => RacialAbility.Przeskok,
        TalentEffectKind.BastionResistance => RacialAbility.Bastion,
        TalentEffectKind.CageIntegrity => RacialAbility.Klatka,
        TalentEffectKind.RuptureBonus => RacialAbility.Rozbicie,
        TalentEffectKind.ReflectionSaving => RacialAbility.Odbicie,
        TalentEffectKind.SilenceBonus => RacialAbility.Cisza,
        TalentEffectKind.SustainedRounds => RacialAbility.Trwanie,
        TalentEffectKind.PerfectionSurcharge or TalentEffectKind.PerfectionAmplification => RacialAbility.Doskonalosc,
        _ => null
    };

    // Três reações disputam o mesmo golpe: ficar bom nas três rende menos que a soma. Talentos do mesmo jeito de lutar rendem um pouco mais juntos.
    // Esquiva, Bloqueio e Aparo são as três reações; o resto se agrupa pelo jeito de lutar.
    internal const int Groups = 14;
    private const int DodgeGroup = 13;
    internal static int Group(TalentDefinition definition) => (definition.Effects ?? []) is not [{ } first, ..] ? (int)Mode.Any
        : first.Kind is TalentEffectKind.PassiveDodge or TalentEffectKind.EvasiveStep or TalentEffectKind.ReflexRetry or TalentEffectKind.DodgeGuard or TalentEffectKind.DodgeOpening ? DodgeGroup
        : (int)Describe(first.Kind).Mode;
    internal static decimal Together(ReadOnlySpan<decimal> sums, ReadOnlySpan<int> counts, decimal synergy)
    {
        var (total, reactions, strongest) = (0m, 0m, 0m);
        for (var group = 0; group < Groups; group++)
            if (group is DodgeGroup or (int)Mode.Block or (int)Mode.Parry)
                (reactions, strongest) = (reactions + sums[group], Math.Max(strongest, sums[group]));
            else
                total += counts[group] == 0 || group == (int)Mode.Any ? sums[group] : sums[group] * (1 + .25m * synergy * (counts[group] - 1) / counts[group]);
        return total + strongest + (reactions - strongest) * (1 - .35m * synergy);
    }
}
