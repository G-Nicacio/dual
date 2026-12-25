using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class ManifestationImpactTests
{
    private static DamageResolution Resolve(DamageComponent[] source, MitigationPolicy[]? policies = null) =>
        CombatMath.Damage(source, [], policies ?? [], 70).Value!;

    [Fact]
    public void MixedImpactUsesExistingMitigationOnceAndKeepsSourceIndependentOfType()
    {
        var sheet = CombatEngineTests.Sheet();
        var snapshot = JsonSerializer.Serialize(sheet);
        var damage = Resolve([new(DamageType.Physical, 40), new(DamageType.Radiant, 60)], [new("generic", "fixture", .5m)]);
        DamageComponentSource?[] sources = [new(CombatEngineTests.A, "instance", "definition", "v1", DamageSourceNature.Divine), null];
        var result = CombatImpactRules.ApplyResolved(sheet, damage, "impact", 7, sources: sources);
        Assert.True(result.IsSuccess, result.Error);
        var candidate = result.Value!;
        Assert.Equal(50, candidate.Applied);
        Assert.Equal(20, candidate.Sheet.CurrentHp);
        Assert.Equal(0, candidate.Overkill);
        Assert.Equal(DamageType.Physical, candidate.Components[0].Resolved.Type);
        Assert.Equal(DamageSourceNature.Divine, candidate.Components[0].Source!.Nature);
        Assert.Equal("instance", candidate.Components[0].Source!.InstanceId);
        Assert.Equal(DamageType.Radiant, candidate.Components[1].Resolved.Type);
        Assert.Null(candidate.Components[1].Source);
        Assert.Equal(7, candidate.At);
        Assert.Equal("impact", candidate.ImpactId);
        Assert.Equal(snapshot, JsonSerializer.Serialize(sheet));
    }

    [Fact]
    public void EffectiveDamageAndOverkillAreSeparatedWithoutInventingHealingDebt()
    {
        var sheet = CombatEngineTests.Sheet();
        var damage = Resolve([new(DamageType.Physical, 80, Restrictions: HealingRestriction.NoCure), new(DamageType.Solar, 60, Direct: false)]);
        var candidate = CombatImpactRules.ApplyResolved(sheet, damage, "impact", 9).Value!;
        Assert.Equal(70, candidate.Applied);
        Assert.Equal(70, candidate.Overkill);
        Assert.Equal(0, candidate.Sheet.CurrentHp);
        var health = candidate.Sheet.Resources!.Health!;
        Assert.Equal(LifeState.Dying, health.Life);
        Assert.Equal(0, health.DeathFailures);
        Assert.Equal(new decimal[] { 40, 30 }, candidate.Components.Select(c => c.Applied));
        Assert.Equal(new decimal[] { 40, 30 }, candidate.Components.Select(c => c.Overkill));
        Assert.False(candidate.Components[1].Resolved.Direct);
        Assert.Collection(health.Parcels!,
            p => { Assert.Equal(40, p.Remaining); Assert.Equal(HealingRestriction.NoCure, p.Restrictions); Assert.Equal("Combate impact:Physical", p.Origin); },
            p => { Assert.Equal(30, p.Remaining); Assert.Equal(HealthParcelKind.Solar, p.Kind); Assert.Equal(HealingRestriction.NoRegeneration, p.Restrictions); });
    }

    [Theory]
    [InlineData(15, 2)]
    [InlineData(25, 3)]
    public void FractionalHpClampNeverCreatesNegativeOverkillOrDebtInAnotherSource(int tenths, int count)
    {
        var sheet = CombatEngineTests.Sheet() with { CurrentHp = tenths / 10m };
        sheet = sheet with { Resources = sheet.Resources! with { Health = HealthRules.Initialize(sheet) } };
        var components = Enumerable.Range(0, count).Select(i => new DamageComponent(i == 0 ? DamageType.Solar : DamageType.Physical, 1)).ToArray();
        var damage = Resolve(components);
        DamageComponentSource?[] sources = components.Select((_, i) => (DamageComponentSource?)new DamageComponentSource(
            CharacterId: i == 0 ? CombatEngineTests.A : CombatEngineTests.B, Nature: i == 0 ? DamageSourceNature.Divine : DamageSourceNature.Unspecified)).ToArray();
        var snapshot = JsonSerializer.Serialize(sheet);
        var result = CombatImpactRules.ApplyResolved(sheet, damage, "fractional", 0, sources: sources);
        Assert.True(result.IsSuccess, result.Error);
        var candidate = result.Value!;
        Assert.Equal(tenths / 10m, candidate.Applied);
        Assert.Equal(count - tenths / 10m, candidate.Overkill);
        Assert.Equal(candidate.Applied, candidate.Components.Sum(c => c.Applied));
        Assert.Equal(candidate.Overkill, candidate.Components.Sum(c => c.Overkill));
        Assert.All(candidate.Components, c =>
        {
            Assert.InRange(c.Applied, 0m, c.Resolved.Amount);
            Assert.True(c.Overkill >= 0);
        });
        var parcels = candidate.Sheet.Resources!.Health!.Parcels!;
        Assert.Equal(candidate.Applied, parcels.Sum(p => p.Remaining));
        var solar = Assert.Single(parcels, p => p.Kind == HealthParcelKind.Solar);
        Assert.Equal(1m, solar.Applied);
        Assert.Equal(HealingRestriction.NoRegeneration, solar.Restrictions);
        Assert.Equal(sources[0], solar.Impact!.Source);
        Assert.Equal(0m, candidate.Sheet.CurrentHp);
        Assert.Equal(snapshot, JsonSerializer.Serialize(sheet));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void MixedImpactOnDyingCharacterCountsSurvivalOnce(bool critical, int failures)
    {
        var sheet = CombatEngineTests.Sheet();
        var fallen = HealthRules.Damage(sheet, new(HealthAction.Damage, 70, Origin: "fixture"), "fall", 0).Value!;
        var damage = Resolve([new(DamageType.Physical, 10), new(DamageType.Cursed, 20)]);
        var candidate = CombatImpactRules.ApplyResolved(fallen, damage, "impact", 1, critical).Value!;
        Assert.Equal(0, candidate.Applied);
        Assert.Equal(30, candidate.Overkill);
        Assert.Equal(failures, candidate.Sheet.Resources!.Health!.DeathFailures);
        Assert.Single(candidate.Sheet.Resources.Health.Parcels!);
        Assert.Equal(LifeState.Dying, candidate.Sheet.Resources.Health.Life);
    }

    [Fact]
    public void FractionalResolvedComponentsCannotCreateDebtBeyondTheirOwnAmounts()
    {
        var sheet = CombatEngineTests.Sheet() with { CurrentHp = 1m };
        sheet = sheet with { Resources = sheet.Resources! with { Health = HealthRules.Initialize(sheet) } };
        // Contrato interno de impacto já resolvido, não uma mudança do floor ofensivo.
        var damage = new DamageResolution(1m, 1m, 0m, 1m, 0m, 1m,
            [new(DamageType.Solar, .3m), new(DamageType.Physical, .7m)]);
        var result = CombatImpactRules.ApplyResolved(sheet, damage, "fractional-resolved", 0);
        Assert.True(result.IsSuccess, result.Error);
        var candidate = result.Value!;
        Assert.Equal(1m, candidate.Applied);
        Assert.Equal(0m, candidate.Overkill);
        Assert.Equal(0m, candidate.Sheet.CurrentHp);
        Assert.Equal(new decimal[] { .3m, .7m }, candidate.Components.Select(c => c.Applied));
        Assert.Equal(new decimal[] { .3m, .7m }, candidate.Sheet.Resources!.Health!.Parcels!.Select(p => p.Remaining));
    }

    [Fact]
    public void ZeroImpactDoesNotCreateParcelsAndFrozenImpactIsDeferred()
    {
        var sheet = CombatEngineTests.Sheet();
        var frozen = sheet with { Resources = sheet.Resources! with { Health = sheet.Resources!.Health! with { Frozen = true } } };
        var zero = Resolve([new(DamageType.Physical, 10)], [new("generic", "fixture", 1)]);
        // Nada persistido muda; só o comando leva adiante quanto a proteção retirou.
        Assert.Equal(JsonSerializer.Serialize(frozen), JsonSerializer.Serialize(CombatImpactRules.ApplyResolved(frozen, zero, "zero", 0).Value!.Sheet));
        var snapshot = JsonSerializer.Serialize(frozen);
        var failure = CombatImpactRules.ApplyResolved(frozen, Resolve([new(DamageType.Physical, 10)]), "impact", 0);
        Assert.True(failure.IsSuccess, failure.Error); Assert.True(failure.Value!.Deferred);
        Assert.Equal(frozen.CurrentHp, failure.Value.Sheet.CurrentHp); Assert.Single(failure.Value.Sheet.Resources!.Health!.Trwanie!.Impacts);
        Assert.Equal(snapshot, JsonSerializer.Serialize(frozen));
    }

    [Fact]
    public void InvalidResolvedTotalsOrMisalignedProvenanceCannotCreateCandidate()
    {
        var sheet = CombatEngineTests.Sheet();
        var damage = Resolve([new(DamageType.Radiant, 10)]);
        var snapshot = JsonSerializer.Serialize(sheet);
        Assert.Equal("invalid_combat_damage", CombatImpactRules.ApplyResolved(sheet, damage with { Final = 11 }, "impact", 0).Error);
        Assert.Equal("invalid_combat_damage", CombatImpactRules.ApplyResolved(sheet, damage, "impact", 0, sources: []).Error);
        Assert.Equal("invalid_combat_damage", CombatImpactRules.ApplyResolved(sheet, damage, "impact", 0, sources: [new(DefinitionId: "fixture")]).Error);
        Assert.Equal("invalid_combat_damage", CombatImpactRules.ApplyResolved(sheet, damage, "impact", 0, sources: [new(Nature: (DamageSourceNature)999)]).Error);
        Assert.Equal(snapshot, JsonSerializer.Serialize(sheet));
    }

    [Fact]
    public void ExistingCombatSessionUsesSameSheetAndAppliedTotals()
    {
        var state = CombatEngineTests.Setup();
        var session = new CombatSession(state, CombatEngineTests.Encounter(state), Guid.NewGuid(), null);
        var target = CombatEngineTests.B;
        var damage = Resolve([new(DamageType.Physical, 40), new(DamageType.Cursed, 60)]);
        var expected = CombatImpactRules.ApplyResolved(session.Sheet(target), damage, "impact", session.Time).Value!;
        var before = JsonSerializer.Serialize(state);
        var applied = CombatAttackResolution.ApplyDamage(session, target, damage, "impact");
        Assert.Equal(expected.Applied, applied.Applied);
        Assert.Equal(expected.Overkill, applied.Excess);
        Assert.Equal(JsonSerializer.Serialize(expected.Sheet), JsonSerializer.Serialize(session.Sheet(target)));
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }
}
