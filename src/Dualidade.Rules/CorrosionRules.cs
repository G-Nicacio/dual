using Dualidade.Domain;

namespace Dualidade.Rules;

public static class CorrosionRules
{
    public static bool Active(SheetState s) => (s.Resources?.RacialEffects?.Corrosions ?? []).Any(i => i.Remaining > 0 && !i.Purged);
    public static SheetState Capture(SheetState sheet, DamageResolution damage, string impact, decimal at, DamageComponentSource?[]? sources)
    {
        var components = damage.Components.Select((c, i) => (c, Source: sources?[i])).Where(x => x.c.Type == DamageType.Cursed && x.c.Direct && x.c.Amount > 0)
            .Select(x => new CorrosionComponent(x.c.Amount, x.Source)).ToArray();
        if (components.Length == 0) return sheet;
        var access = RacialAccessRules.Inspect(sheet).CursedCorrosionWeakness;
        if (access == RacialEligibility.Ineligible) return sheet;
        var state = sheet.Resources!.RacialEffects ?? new();
        if ((state.Corrosions ?? []).Any(i => i.ImpactId == impact) || (state.Pending ?? []).Any(i => i.ImpactId == impact))
            throw new InvalidOperationException("duplicate_corrosion_impact");
        if (access == RacialEligibility.Unknown)
            state = state with { Pending = [.. state.Pending ?? [], new(impact, at, components, "racial_identity_requires_arbitration")] };
        else if (at >= state.CorrosionBlockedUntil)
        {
            var basis = components.Sum(c => c.Base); var first = (Numbers.Floor(at / 10) + 1) * 10;
            var tick = Numbers.Floor(basis * (sheet.RacialIdentity!.Origin == RacialOrigin.Hybrid ? .075m : .15m));
            state = state with { Corrosions = [.. state.Corrosions ?? [], new("cor:" + impact, impact, at, first, first + 20, basis, tick, components)] };
        }
        return sheet with { Resources = sheet.Resources with { RacialEffects = state } };
    }

    public static SheetState Reconcile(SheetState before, SheetState after)
    {
        if (after.Resources?.RacialEffects is not { } state || !Active(after)) return after;
        var ended = before.ConventionalAscensionActive == true && after.ConventionalAscensionActive != true
            && before.RacialIdentity is { Origin: RacialOrigin.Hybrid, Nature: RacialEnergyNature.Divine };
        if (!ended && RacialAccessRules.Inspect(after).CursedCorrosionWeakness != RacialEligibility.Ineligible) return after;
        var active = state.Corrosions!.Where(i => i.Remaining > 0 && !i.Purged).ToArray();
        return after with
        {
            Resources = after.Resources with
            {
                RacialEffects = state with
                {
                    CorrosionBlockedUntil = Math.Max(state.CorrosionBlockedUntil, active.Max(i => i.ExpiresAt)),
                    Corrosions = state.Corrosions!.Select(i => i.Remaining > 0 && !i.Purged ? i with { Remaining = 0, Purged = true } : i).ToArray()
                }
            }
        };
    }

    public static Result<SheetState> Tick(SheetState sheet, decimal at, CampaignState? campaign = null)
    {
        var state = sheet.Resources?.RacialEffects;
        if (state is null) return Result<SheetState>.Success(sheet);
        var access = RacialAccessRules.Inspect(sheet).CursedCorrosionWeakness;
        if (Active(sheet) && access == RacialEligibility.Unknown) return Result<SheetState>.Fail("corrosion_identity_requires_arbitration");
        if (Active(sheet) && access == RacialEligibility.Ineligible) return Result<SheetState>.Success(Reconcile(sheet, sheet));
        var instances = (state.Corrosions ?? []).ToArray();
        var simultaneous = instances.Where(i => i.Remaining > 0 && !i.Purged && i.NextTickAt == at && i.TickDamage > 0).ToArray();
        if (simultaneous.Length > 1 && sheet.Resources!.Health is { Life: LifeState.Alive, Frozen: false }
            && sheet.CurrentHp <= simultaneous.Sum(i => i.TickDamage)) return Result<SheetState>.Fail("corrosion_simultaneous_requires_arbitration");
        for (var n = 0; n < instances.Length; n++)
        {
            var i = instances[n];
            if (i.Remaining == 0 || i.Purged || i.NextTickAt > at) continue;
            if (i.NextTickAt != at) return Result<SheetState>.Fail("corrosion_boundary_requires_arbitration");
            if (sheet.Resources!.Health!.Life == LifeState.Alive && i.TickDamage > 0)
            {
                // Um tick por instância; conservar o grupo e as origens sem inventar rateio de analytics.
                var component = new DamageComponent(DamageType.Cursed, i.TickDamage, false, false);
                var applied = CombatImpactRules.ApplyResolved(sheet, new(i.TickDamage, i.TickDamage, i.TickDamage, i.TickDamage, 0, i.TickDamage, [component]),
                    i.Id + ":" + i.Remaining, at, sources: [new(InstanceId: i.Id)], campaign: campaign);
                if (!applied.IsSuccess) return Result<SheetState>.Fail(applied.Error!); sheet = applied.Value!.Sheet;
            }
            instances[n] = i with { Remaining = i.Remaining - 1, NextTickAt = i.NextTickAt + 10 };
        }
        return Result<SheetState>.Success(sheet with { Resources = sheet.Resources! with { RacialEffects = state with { Corrosions = instances } } });
    }
}
