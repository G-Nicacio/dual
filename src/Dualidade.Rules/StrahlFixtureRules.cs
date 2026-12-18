using Dualidade.Domain;

namespace Dualidade.Rules;

public enum StrahlFixturePhase { EnergyCommitted, ShotResolved, VitalSettled }
public sealed record StrahlFixtureStep(StrahlFixturePhase Phase, decimal CasterHp, LifeState CasterLife, decimal TargetHp);
public sealed record StrahlFixtureOutcome(SheetState Caster, SheetState Target, decimal EnergyDemand, decimal EnergyCost, decimal VitalCost,
    decimal AttackTotal, bool Hit, bool Critical, DamageResolution? Damage, StrahlFixtureStep[] Steps)
{
    public bool MainAvailable => false;
    public bool EchoEligible => false;
}

// L04-A: autonomous synthetic candidate. Not a campaign command, authorization or canonical catalog entry.
public static class StrahlFixtureRules
{
    private const string Identity = "strahl-fixture";
    private static readonly EnergyPolicy Policy = new(Identity, "Strahl sintético", "fixture-1", EnergyCategory.Strahl, 5000,
        IgnoreLimit: true, VitalPayment: true, Source: "L04-A / R001–R003", ManifestationId: Identity);

    public static Result<StrahlFixtureOutcome> Resolve(SheetState caster, SheetState target, bool mainAvailable,
        Position3 origin, Position3 destination, int natural, decimal defense, DamageTrait[] traits, MitigationPolicy[] mitigation,
        string impactId, decimal time)
    {
        if (!mainAvailable || natural is < 1 or > 20 || time < 0 || string.IsNullOrWhiteSpace(impactId)
            || impactId.Length > 100 || defense < 0 || ReferenceEquals(caster, target))
            return Result<StrahlFixtureOutcome>.Fail("invalid_strahl_fixture");
        if (caster.Resources?.Health is not { Life: LifeState.Alive } casterHealth || target.Resources?.Health is not { Life: LifeState.Alive, Frozen: false } targetHealth
            || caster.CurrentHp is not > 0 || target.CurrentHp is not > 0)
            return Result<StrahlFixtureOutcome>.Fail("invalid_strahl_fixture_health");
        if (casterHealth.Frozen) return Result<StrahlFixtureOutcome>.Fail("strahl_blocked_while_frozen");
        var validCaster = EnergyRules.Validate(caster);
        var validTarget = EnergyRules.Validate(target);
        if (!validCaster.IsSuccess || !validTarget.IsSuccess)
            return Result<StrahlFixtureOutcome>.Fail(validCaster.Error ?? validTarget.Error!);
        if (!CombatMath.Available(caster, AttributeKind.Will)) return Result<StrahlFixtureOutcome>.Fail("strahl_will_unavailable");
        try
        {
            if (CombatMath.Distance(origin, destination) > 60) return Result<StrahlFixtureOutcome>.Fail("strahl_out_of_range");
            var rank = CombatMath.Mastery(caster, Identity);
            if (rank is < 0 or > 5) return Result<StrahlFixtureOutcome>.Fail("invalid_strahl_fixture_mastery");
            if ((casterHealth.Parcels ?? []).Any(p => p.Id == impactId + ":vital")
                || (targetHealth.Parcels ?? []).Any(p => p.Id == impactId + ":0"))
                return Result<StrahlFixtureOutcome>.Fail("strahl_fixture_duplicate_impact");
            var total = natural + CombatMath.Mod(caster, AttributeKind.Will) + rank;
            var hit = CombatMath.Hit(natural, total, defense);
            var critical = hit && natural == 20;
            // Validate the damage inputs even on a miss. No RNG or Eco is invoked here.
            var damage = CombatMath.Damage([new(DamageType.Cursed, 800)], traits, mitigation, SheetRules.HpMaximum(target),
                offensiveMultiplier: critical ? CombatMath.CriticalMultiplier(caster.Level, false) : 1);
            if (!damage.IsSuccess) return Result<StrahlFixtureOutcome>.Fail(damage.Error!);
            var payment = EnergyRules.PrepareStrahlFixture(caster, Policy, time);
            if (!payment.IsSuccess) return Result<StrahlFixtureOutcome>.Fail(payment.Error!);
            var paid = payment.Value!;
            var demand = EnergyRules.Cost(Policy, EnergyRules.Derive(caster).Value!, EnergyRules.OverloadFor(caster.Resources!, Policy));
            var source = paid.Sheet;
            var victim = target;
            var steps = new List<StrahlFixtureStep> { Step(StrahlFixturePhase.EnergyCommitted, source, victim) };
            if (hit)
            {
                var impact = CombatImpactRules.ApplyResolved(victim, damage.Value!, impactId, time, critical,
                    [new DamageComponentSource(Nature: DamageSourceNature.Demonic)]);
                if (!impact.IsSuccess) return Result<StrahlFixtureOutcome>.Fail(impact.Error!);
                victim = impact.Value!.Sheet;
            }
            steps.Add(Step(StrahlFixturePhase.ShotResolved, source, victim));
            if (paid.VitalCost > 0)
            {
                var lethal = paid.VitalCost > source.CurrentHp;
                var settled = HealthRules.Damage(source, new(HealthAction.Damage, paid.VitalCost, HealthParcelKind.VitalCost,
                    "Sacrifício vital de Strahl sintético"), impactId + ":vital", time);
                if (!settled.IsSuccess) return Result<StrahlFixtureOutcome>.Fail(settled.Error!);
                source = settled.Value!;
                if (lethal)
                    source = source with { Resources = source.Resources! with { Health = source.Resources!.Health! with { Life = LifeState.Dead } } };
            }
            steps.Add(Step(StrahlFixturePhase.VitalSettled, source, victim));
            validCaster = EnergyRules.Validate(source);
            validTarget = EnergyRules.Validate(victim);
            if (!validCaster.IsSuccess || !validTarget.IsSuccess)
                return Result<StrahlFixtureOutcome>.Fail(validCaster.Error ?? validTarget.Error!);
            return Result<StrahlFixtureOutcome>.Success(new(source, victim, demand, paid.OwnCost, paid.VitalCost, total, hit, critical,
                hit ? damage.Value : null, steps.ToArray()));
        }
        catch (OverflowException) { return Result<StrahlFixtureOutcome>.Fail("numeric_overflow"); }
    }

    private static StrahlFixtureStep Step(StrahlFixturePhase phase, SheetState caster, SheetState target) =>
        new(phase, caster.CurrentHp!.Value, caster.Resources!.Health!.Life, target.CurrentHp!.Value);
}
