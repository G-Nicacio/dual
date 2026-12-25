using Dualidade.Domain;

namespace Dualidade.Rules;

public static class SolarExposureRules
{
    public static bool Enabled(SheetState s) => s.Resources?.RacialEffects?.Exposure is { Incidence: not SolarIncidence.None };
    public static Result<SheetState> Tick(SheetState sheet, decimal at, CampaignState? campaign = null)
    {
        var effects = sheet.Resources?.RacialEffects;
        if (effects?.Exposure is not { } exposure || effects.LastSolarTick?.At >= at) return Result<SheetState>.Success(sheet);
        if (at < 0 || at % 10 != 0 || !Enum.IsDefined(exposure.Incidence)) return Result<SheetState>.Fail("invalid_solar_exposure");
        var multiplier = exposure.Incidence == SolarIncidence.Direct ? 1m : exposure.Incidence == SolarIncidence.Clouded ? .5m : 0;
        var health = sheet.Resources!.Health!; var before = sheet.CurrentEnergy;
        if (multiplier == 0 || health.Life == LifeState.Dead) return Result<SheetState>.Success(sheet);
        var access = RacialAccessRules.Inspect(sheet).SolarWeakness;
        if (access == RacialEligibility.Unknown) return Result<SheetState>.Fail("solar_exposure_requires_arbitration");
        if (access == RacialEligibility.Ineligible) return Result<SheetState>.Success(sheet);
        var derived = EnergyRules.Derive(sheet);
        if (!derived.IsSuccess || before is null) return Result<SheetState>.Fail(derived.Error ?? "resources_not_initialized");
        var hybrid = sheet.RacialIdentity!.Origin == RacialOrigin.Hybrid;
        decimal damage = 0;
        if (before > 0)
            sheet = sheet with { CurrentEnergy = Math.Max(0, before.Value - derived.Value!.Reserve * (hybrid ? .05m : .1m) * multiplier) };
        else
        {
            damage = SheetRules.HpMaximum(sheet) * (hybrid ? .1m : .2m) * multiplier;
            if (damage > 0)
            {
                var component = new DamageComponent(DamageType.Solar, damage, false, false, HealingRestriction.NoRegeneration);
                var applied = CombatImpactRules.ApplyResolved(sheet, new(damage, damage, damage, damage, 0, damage, [component]), "solar:" + at, at,
                    sources: [new(InstanceId: "environment-solar")], campaign: campaign);
                if (!applied.IsSuccess) return Result<SheetState>.Fail(applied.Error!); sheet = applied.Value!.Sheet;
            }
        }
        return Result<SheetState>.Success(sheet with
        {
            Resources = sheet.Resources! with
            {
                RacialEffects = effects with
                { LastSolarTick = new(at, exposure.Incidence, before.Value, sheet.CurrentEnergy!.Value, damage, health.Life) }
            }
        });
    }
}
