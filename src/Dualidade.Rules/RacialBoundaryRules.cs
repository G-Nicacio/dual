using Dualidade.Domain;

namespace Dualidade.Rules;

public static class RacialBoundaryRules
{
    public static bool Valid(RacialEffectsState? s) => s is null || s.CorrosionBlockedUntil >= 0
        && (s.Exposure is null || Enum.IsDefined(s.Exposure.Incidence) && AssetCatalogRules.Text(s.Exposure.Source))
        && (s.LastSolarTick is null || s.LastSolarTick.At >= 0 && s.LastSolarTick.At % 10 == 0 && Enum.IsDefined(s.LastSolarTick.Incidence)
            && Enum.IsDefined(s.LastSolarTick.LifeBefore) && s.LastSolarTick.BeforeEnergy >= s.LastSolarTick.AfterEnergy && s.LastSolarTick.AfterEnergy >= 0 && s.LastSolarTick.Damage >= 0)
        && (s.Corrosions ?? []).All(i => i is not null && AssetCatalogRules.Text(i.Id, 200) && AssetCatalogRules.Text(i.ImpactId, 160)
            && i.CreatedAt >= 0 && i.ExpiresAt > i.CreatedAt && i.Base > 0 && i.TickDamage >= 0 && i.Remaining is >= 0 and <= 3
            && i.Components is { Length: > 0 } && i.Components.All(c => c is not null && c.Base > 0) && i.Components.Sum(c => c.Base) == i.Base
            && (i.Purged || i.NextTickAt == i.ExpiresAt + 10 - i.Remaining * 10))
        && (s.Corrosions ?? []).Select(i => i.Id).Distinct().Count() == (s.Corrosions ?? []).Length
        && (s.Pending ?? []).All(i => i is not null && AssetCatalogRules.Text(i.ImpactId, 160) && i.At >= 0 && i.Components is { Length: > 0 });
    public static bool NeedsRounds(SheetState s) => CorrosionRules.Active(s)
        || SolarExposureRules.Enabled(s) && RacialAccessRules.Inspect(s).SolarWeakness != RacialEligibility.Ineligible;
    private static decimal HpTick(SheetState s, decimal at) => (s.Resources?.RacialEffects?.Corrosions ?? [])
        .Where(i => i.Remaining > 0 && !i.Purged && i.NextTickAt == at).Sum(i => i.TickDamage);

    public static Result<bool> Guard(CampaignState state, decimal now, decimal next)
    {
        if (next % 10 != 0 || next <= now) return Result<bool>.Success(true);
        foreach (var c in state.Characters.Where(c => c.Sheet is { } s && NeedsRounds(s)))
        {
            var s = c.Sheet!; var solar = SolarExposureRules.Enabled(s) && RacialAccessRules.Inspect(s).SolarWeakness != RacialEligibility.Ineligible;
            var corrosion = HpTick(s, next);
            var due = (state.Timeline?.Effects ?? []).Where(e => e.CharacterId == c.Id && (e.ExpiresAt == next || e.NextMaintenanceAt == next)).ToArray();
            // A única prioridade nova é sol -> manutenção. Não ordenar expiração, recuperação ou HP/queda implicitamente.
            if ((solar || corrosion > 0) && due.Any(e => e.ExpiresAt == next)) return Result<bool>.Fail("racial_boundary_requires_arbitration");
            var rest = (state.Timeline?.Rests ?? []).SingleOrDefault(r => r.Id == state.Timeline!.ActiveRestId);
            var plan = rest?.Plans.SingleOrDefault(p => p.CharacterId == c.Id);
            if (solar && plan is not null && plan.Activities.Any(a => RatePositive(a) && rest!.Start + a.StartOffset < next && rest.Start + a.EndOffset > now))
                return Result<bool>.Fail("racial_boundary_requires_arbitration");
            var encounter = (state.Encounters ?? []).SingleOrDefault(e => e.Started && !e.Ended && e.Participants.Any(p => p.Profile.CharacterId == c.Id));
            var p = encounter?.Participants.Single(p => p.Profile.CharacterId == c.Id);
            if (encounter is not null && encounter.RoundTargetTime != next) return Result<bool>.Fail("racial_clock_alignment_requires_arbitration");
            var hpSolar = solar && s.CurrentEnergy == 0;
            if ((solar || corrosion > 0) && s.ConventionalAscensionActive == true && encounter is not null
                && AscensionBudgetRules.Describe(s).RemainingRounds <= 1) return Result<bool>.Fail("racial_boundary_requires_arbitration");
            if (p?.Trwanie is { } && (corrosion > 0 || hpSolar) && MayEndTrwanie(state, s, p, encounter!, next))
                return Result<bool>.Fail("racial_boundary_requires_arbitration");
            if ((corrosion > 0 || hpSolar) && s.Resources!.Health!.Frozen != true
                && (p?.Conditions ?? []).Any(condition => condition.Unit == TickUnit.GlobalRound && (condition.PeriodicHpFraction > 0 || condition.VoxPeriodicMagnitude > 0)))
                return Result<bool>.Fail("racial_boundary_requires_arbitration");
            // HP e Energy comutam enquanto o alvo permanece vivo e não há encerramento de Trwanie.
            if (corrosion > 0 && s.Resources!.Health is { Frozen: false, Life: LifeState.Alive } && s.CurrentHp <= corrosion
                && (due.Any(e => e.NextMaintenanceAt == next && (e.ExpiresAt is null || e.ExpiresAt > next)) || p?.Hartowanie is { } hart && hart.NextDueRound == encounter!.Round))
                return Result<bool>.Fail("racial_boundary_requires_arbitration");
        }
        return Result<bool>.Success(true);
    }
    private static bool RatePositive(ActivityInterval a) => ResourceTime.Rate(a) is { IsSuccess: true, Value: > 0 };
    private static bool MayEndTrwanie(CampaignState state, SheetState s, Participant p, Encounter e, decimal at)
    {
        var t = p.Trwanie!;
        if (t.ExpiryRound == e.Round) return true;
        if (t.NextDueRound != e.Round) return false;
        var policy = TrwanieCombatRules.ContextPolicy(s, p, t.Binding.Maintenance);
        if (p.Hartowanie is { } h && h.NextDueRound == e.Round)
        {
            var offer = DivineMaintenanceRules.Preview(state, s, h.Binding.Maintenance, policy, at);
            return !offer.IsSuccess || !offer.Value!.CanKeepBoth;
        }
        return !EnergyRules.Pay(state, s, [policy], false, at).IsSuccess;
    }

    public static Result<CampaignState> Tick(CampaignState state, decimal at)
    {
        state = state with { Characters = state.Characters.ToList() };
        foreach (var c in state.Characters.ToArray())
        {
            if (c.Sheet?.Resources is null || !NeedsRounds(c.Sheet)) continue;
            var sun = SolarExposureRules.Tick(c.Sheet, at, state); if (!sun.IsSuccess) return Result<CampaignState>.Fail(sun.Error!);
            var corrosion = CorrosionRules.Tick(sun.Value!, at, state); if (!corrosion.IsSuccess) return Result<CampaignState>.Fail(corrosion.Error!);
            var valid = EnergyRules.Validate(corrosion.Value!); if (!valid.IsSuccess) return Result<CampaignState>.Fail(valid.Error!);
            state.Characters[state.Characters.FindIndex(x => x.Id == c.Id)] = c with { Sheet = corrosion.Value! };
        }
        return Result<CampaignState>.Success(state);
    }

    internal static void GuardCombat(CombatSession s, decimal target)
    {
        if (target % 10 != 0 && s.Encounter.Participants.Any(p => NeedsRounds(s.Sheet(p.Profile.CharacterId))))
            throw new InvalidOperationException("racial_clock_alignment_requires_arbitration");
    }
}
