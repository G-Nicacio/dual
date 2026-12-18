using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
using static Dualidade.Tests.StrahlCombatTests;

namespace Dualidade.Tests;

public sealed class StrahlVariantTests
{
    private const string Area = "fixture-vernichtung", Drain = "fixture-lebensraub";
    private static SheetState Source(decimal energy = 30000, SheetState? source = null)
    {
        var sheet = source ?? Caster(1000);
        return sheet with
        {
            CurrentEnergy = energy,
            Secrets = sheet.Secrets with { EnergyStock = 1000000 },
            Resources = sheet.Resources! with
            {
                Policies = [.. sheet.Resources!.Policies ?? [],
                    new(Area, "Fixture área", "test-1", EnergyCategory.Strahl, 10000, IgnoreLimit: true, Source: "Fixture", ManifestationId: Area),
                    new(Drain, "Fixture drenagem", "test-1", EnergyCategory.Strahl, 6500, IgnoreLimit: true, Source: "Fixture", ManifestationId: Drain)]
            }
        };
    }
    private static Result<StrahlVariantCandidate> Prepare(SheetState sheet, StrahlVariantKind kind, bool amplified = false, TalentDefinition[]? catalog = null)
    {
        var id = kind == StrahlVariantKind.Vernichtungsstrahl ? Area : Drain;
        return StrahlVariantRules.Prepare(sheet, kind, id, id, 0, catalog, amplified);
    }

    [Theory]
    [InlineData(StrahlVariantKind.Vernichtungsstrahl, 10000, 1200, 12500)]
    [InlineData(StrahlVariantKind.Lebensraubstrahl, 6500, 600, 8125)]
    public void FixedReferenceAndDamageUseOnePayment(StrahlVariantKind kind, decimal reference, decimal damage, decimal cost)
    {
        var sheet = Source(); var before = JsonSerializer.Serialize(sheet);
        var result = Prepare(sheet, kind); Assert.True(result.IsSuccess, result.Error);
        var candidate = result.Value!;
        Assert.Equal(reference, candidate.ReferenceCost); Assert.Equal(damage, candidate.DamageAt(1));
        Assert.Equal(cost, candidate.Payment.OwnCost); Assert.Equal(30000 - cost, candidate.Payment.Sheet.CurrentEnergy);
        Assert.Equal(0, candidate.Payment.VitalCost); Assert.Equal(sheet.CurrentHp, candidate.Payment.Sheet.CurrentHp);
        Assert.Equal(1, Assert.Single(candidate.Payment.Sheet.Resources!.ManifestationOverloads!).Accumulations);
        Assert.Equal(before, JsonSerializer.Serialize(sheet));
        Assert.True(EnergyRules.Validate(candidate.Payment.Sheet).IsSuccess);
        Assert.Equal("insufficient_energy", Prepare(sheet with { CurrentEnergy = cost - 1 }, kind).Error);
    }

    [Fact]
    public void TalentCompositionDiffersByVariant()
    {
        var state = StrahlSpecializationTests.Talents(Ready(1000, 4000), 15);
        var sheet = Source(source: Character(state, A));
        var area = Prepare(sheet, StrahlVariantKind.Vernichtungsstrahl, true, state.TalentCatalog).Value!;
        var drain = Prepare(sheet, StrahlVariantKind.Lebensraubstrahl, true, state.TalentCatalog).Value!;
        Assert.Equal(3105, area.DamageAt(1.5m)); Assert.Equal(1350, drain.DamageAt(1.5m));
        Assert.Equal(15000, area.ReferenceCost); Assert.Equal(9750, drain.ReferenceCost);
        Assert.Equal(18750, area.Payment.OwnCost); Assert.Equal(12188, drain.Payment.OwnCost);
        Assert.Equal(2, area.AccuracyBonus); Assert.Equal(2, drain.AccuracyBonus);
        Assert.Equal(1, area.Payment.Sheet.Talents.Single(t => t.DefinitionId == StrahlSpecializationTests.Catalog[3].Id).RemainingUses);
        Assert.Equal(2, sheet.Talents.Single(t => t.DefinitionId == StrahlSpecializationTests.Catalog[3].Id).RemainingUses);
    }

    [Fact]
    public void FrozenWrongPolicyAndMissingAccessAreRejected()
    {
        var sheet = Source();
        var frozen = sheet with { Resources = sheet.Resources! with { Health = sheet.Resources!.Health! with { Frozen = true } } };
        Assert.Equal("strahl_blocked_while_frozen", Prepare(frozen, StrahlVariantKind.Lebensraubstrahl).Error);
        Assert.Equal("strahl_racial_access_required", Prepare(sheet with { RacialIdentity = null }, StrahlVariantKind.Vernichtungsstrahl).Error);
        Assert.Equal("strahl_policy_unavailable", StrahlVariantRules.Prepare(sheet, StrahlVariantKind.Lebensraubstrahl, PolicyId, DefinitionId, 0).Error);
        Assert.Equal("strahl_amplification_unavailable", Prepare(sheet, StrahlVariantKind.Lebensraubstrahl, true).Error);
    }

    private static CombatImpactCandidate Impact(decimal final, bool direct = true)
    {
        var target = Caster(101);
        var result = CombatImpactRules.ApplyResolved(target, new(600, final, 0, 0, 0, final,
            [new(DamageType.Cursed, final, Direct: direct)]), "fixture-impact", 0);
        Assert.True(result.IsSuccess, result.Error); return result.Value!;
    }
    private static SheetState Wounded(HealingRestriction restrictions = HealingRestriction.None)
    {
        var sheet = Caster(1000);
        var result = HealthRules.Damage(sheet, new(HealthAction.Damage, 200, Origin: "Fixture", Restrictions: restrictions), "wound", 0);
        Assert.True(result.IsSuccess, result.Error); return result.Value!;
    }

    [Theory]
    [InlineData(600, true, 50)]
    [InlineData(40, true, 20)]
    [InlineData(0, true, 0)]
    [InlineData(600, false, 0)]
    public void DrainUsesOnlyImmediateAppliedHp(decimal final, bool direct, decimal expected)
    {
        var caster = Wounded(); var before = JsonSerializer.Serialize(caster);
        var result = StrahlVariantRules.Restore(caster, Impact(final, direct), ["wound"]);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(expected, result.Value!.Budget); Assert.Equal(expected, result.Value.Restored);
        Assert.Equal(800 + expected, result.Value.Sheet.CurrentHp);
        Assert.Equal(before, JsonSerializer.Serialize(caster));
    }

    [Fact]
    public void DrainPreservesHealingRestrictionsAndExplicitAllocation()
    {
        var impact = Impact(600);
        var restricted = StrahlVariantRules.Restore(Wounded(HealingRestriction.NoCure), impact, null);
        Assert.True(restricted.IsSuccess, restricted.Error); Assert.Equal(0, restricted.Value!.Restored);
        var frozen = Wounded(); frozen = frozen with { Resources = frozen.Resources! with { Health = frozen.Resources!.Health! with { Frozen = true } } };
        Assert.Equal(0, StrahlVariantRules.Restore(frozen, impact, ["wound"]).Value!.Restored);
        Assert.Equal("healing_allocation_required", StrahlVariantRules.Restore(Wounded(), impact, null).Error);
        Assert.Equal("healing_allocation_required", StrahlVariantRules.Restore(Wounded(), impact, ["forged"]).Error);
        var almostFull = HealthRules.Damage(Caster(1000), new(HealthAction.Damage, 10, Origin: "Fixture"), "small", 0).Value!;
        Assert.Equal(10, StrahlVariantRules.Restore(almostFull, impact, ["small"]).Value!.Restored);
    }
}
