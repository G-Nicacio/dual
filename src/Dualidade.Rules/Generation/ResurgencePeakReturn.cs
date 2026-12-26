using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Trusted F10 boundary, not a client command. The peak controller must supply the actual settled
// balances, health history and consumed opportunity from the same encounter under its campaign lock.
public sealed record ResurgencePeakExitState(ResurgencePeakScope Scope, string OriginalFingerprint,
    string AllocationFingerprint, ResurgenceUse Use, decimal CurrentHp, decimal CurrentEnergy, HealthState Health);

// A resource reconciliation plan, not a SheetState, awakening command or permission to activate.
// Other runtime consequences (counters, equipment, effects, actions) must still be merged by F10.
public sealed record ResurgencePeakReturnPreview(ResurgencePeakScope Scope, string OriginalFingerprint,
    string AllocationFingerprint, int OriginalLevel, decimal HpMaximum, decimal EnergyMaximum,
    decimal CurrentHp, decimal CurrentEnergy, HealthState Health, ResurgenceUse Use)
{
    public bool ActivationAvailable => false;
}

public static class ResurgencePeakReturn
{
    public static Result<ResurgencePeakReturnPreview> Reconcile(SheetState original, ResurgencePeakPreview peak,
        ResurgencePeakExitState exit, MasteryDefinition[]? definitions = null)
    {
        if (peak.Version != ResurgencePeakGeneration.Version || exit.Scope != peak.Scope
            || exit.OriginalFingerprint != peak.OriginalFingerprint || peak.Attributes.Count != Enum.GetValues<AttributeKind>().Length
            || peak.Attributes.Select(a => a.Allocation.Kind).Distinct().Count() != peak.Attributes.Count)
            return Fail("resurgence_return_scope_mismatch");
        try
        {
            var allocation = ResurgencePeakEvaluation.AllocationFingerprint(peak);
            if (exit.AllocationFingerprint != allocation)
                return Fail("resurgence_return_scope_mismatch");
            var rebuilt = ResurgencePeakGeneration.Build(original, peak.Scope, false,
                peak.Attributes.ToDictionary(a => a.Allocation.Kind, a => a.Weight),
                peak.Attributes.ToDictionary(a => a.Allocation.Kind, a => a.Allocation.InvestedPoints), definitions);
            if (!rebuilt.IsSuccess)
                return Fail(rebuilt.Error!);
            var verified = rebuilt.Value!;
            if (verified.OriginalFingerprint != peak.OriginalFingerprint || verified.OriginalSheetJson != peak.OriginalSheetJson
                || ResurgencePeakEvaluation.AllocationFingerprint(verified) != allocation
                || verified.HpMaximum != peak.HpMaximum || verified.EnergyMaximum != peak.EnergyMaximum
                || verified.OriginalLevel != peak.OriginalLevel || verified.PeakLevel != peak.PeakLevel)
                return Fail("resurgence_return_peak_mismatch");
            if (exit.Use.RemainingIntegrity != 0 || !exit.Use.AwaitingAwakening
                || !RacialResurgenceRules.Validate(original with { Resurgence = exit.Use }).IsSuccess)
                return Fail("resurgence_return_requires_broken_integrity");
            if (exit.CurrentHp < 0 || exit.CurrentHp > verified.HpMaximum
                || exit.CurrentEnergy < 0 || exit.CurrentEnergy > verified.EnergyMaximum)
                return Fail("resurgence_return_invalid_balance");
            var prior = original.Resources!.Health!;
            var health = exit.Health;
            // No implicit release of Trwanie, attribution of deferred damage, or changes to injury history.
            // This recorte only accepts settled, unchanged prior historical records.
            if (health.Frozen || health.Trwanie is not null || health.LastMaximum != verified.HpMaximum
                || health.Life is not (LifeState.Alive or LifeState.Dying or LifeState.Dead)
                || (health.MaximumNeutralizations ?? []).Length != 0 || (prior.MaximumNeutralizations ?? []).Length != 0)
                return Fail("resurgence_return_health_resolution_required");
            var healthProjection = original with
            {
                CurrentHp = exit.CurrentHp,
                Resources = original.Resources! with { Health = health }
            };
            if (!HealthRules.Validate(healthProjection).IsSuccess)
                return Fail("resurgence_return_invalid_health");
            if ((prior.Parcels ?? []).Any(p => !(health.Parcels ?? []).Any(q => q == (p with { Remaining = 0 })))
                || (prior.Injuries ?? []).Any(i => !(health.Injuries ?? []).Contains(i))
                // Trwanie já encerrado antes ou durante a forma é histórico: continua inteiro e na mesma ordem.
                || JsonSerializer.Serialize((health.TrwanieSettlements ?? []).Take((prior.TrwanieSettlements ?? []).Length)) != JsonSerializer.Serialize(prior.TrwanieSettlements ?? []))
                return Fail("resurgence_return_history_resolution_required");
            var maximum = SheetRules.HpMaximum(original);
            var energy = EnergyRules.Derive(original);
            if (!energy.IsSuccess)
                return Fail(energy.Error!);
            var reserve = energy.Value!.Reserve;
            var hp = Math.Min(exit.CurrentHp, maximum);
            var balance = Math.Min(exit.CurrentEnergy, reserve);
            var debt = checked((health.Parcels ?? []).Sum(p => p.Remaining) + health.UnattributedDeficit);
            // Never reduce a wound ledger to fit the smaller maximum, restore prior HP, or invent
            // damage attribution. Preserve the evidence and request explicit arbitration if needed.
            var reconciled = health with
            {
                LastMaximum = maximum,
                RequiresArbitration = health.RequiresArbitration || debt != maximum - hp
            };
            var detached = JsonSerializer.Deserialize<HealthState>(JsonSerializer.Serialize(reconciled))!;
            return Result<ResurgencePeakReturnPreview>.Success(new(peak.Scope, verified.OriginalFingerprint, allocation,
                original.Level, maximum, reserve, hp, balance, detached, exit.Use));
        }
        catch (OverflowException)
        {
            return Fail("numeric_overflow");
        }
        catch (ArgumentException)
        {
            return Fail("resurgence_return_invalid_peak");
        }
    }

    private static Result<ResurgencePeakReturnPreview> Fail(string error) => Result<ResurgencePeakReturnPreview>.Fail(error);
}
