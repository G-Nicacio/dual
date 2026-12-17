using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class RacialResurgenceLifecycleTests
{
    private static SheetState Dead() => SheetRules.Create() with
    {
        RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Acceptance, "fixture"),
        Secrets = new(EnergyStock: 10000),
        CurrentHp = 0,
        CurrentEnergy = 17,
        AscensionUsage = new(2),
        ConventionalAscensionActive = false,
        Resources = new(Health: new(Life: LifeState.Dead, DeathFailures: 3, UnattributedDeficit: 10,
            RequiresArbitration: true, Parcels: [new("wound", HealthParcelKind.Solar, "fixture", 30, 30, HealingRestriction.NoRegeneration, 0)],
            Injuries: [new("injury", "arm", "fixture")]))
    };

    private static SheetState Grant(SheetState sheet) => RacialResurgenceRules.Grant(sheet, Guid.NewGuid(), "encounter", false).Value!;

    [Fact]
    public void GrantRestoresHpAndUsableEnergyExactlyOnceAndPreservesHistory()
    {
        var dead = Dead();
        var original = JsonSerializer.Serialize(dead);
        var result = RacialResurgenceRules.Grant(dead, Guid.NewGuid(), "encounter", false);
        Assert.True(result.IsSuccess, result.Error);
        var revived = result.Value!;
        Assert.Equal(SheetRules.HpMaximum(dead), revived.CurrentHp);
        Assert.Equal(EnergyRules.Derive(dead).Value!.Reserve, revived.CurrentEnergy);
        Assert.Equal(dead.Secrets, revived.Secrets);
        Assert.Equal(dead.AscensionUsage, revived.AscensionUsage);
        var health = revived.Resources!.Health!;
        Assert.Equal(LifeState.Alive, health.Life);
        Assert.Equal(0, health.DeathFailures);
        Assert.Equal(0m, health.UnattributedDeficit);
        Assert.False(health.RequiresArbitration);
        Assert.Equal(30m, Assert.Single(health.Parcels!).Applied);
        Assert.Equal(0m, Assert.Single(health.Parcels!).Remaining);
        Assert.Equal(Assert.Single(dead.Resources!.Health!.Injuries!), Assert.Single(health.Injuries!));
        Assert.Equal(original, JsonSerializer.Serialize(dead));
        var deadAgain = revived with { CurrentHp = 0, Resources = revived.Resources with { Health = health with { Life = LifeState.Dead } } };
        Assert.Equal("resurgence_already_used_in_campaign", RacialResurgenceRules.Grant(deadAgain, Guid.NewGuid(), "another", false).Error);
    }

    [Fact]
    public void IntegrityBreakDoesNotHealAndDoesNotRefundAllowance()
    {
        var revived = Grant(Dead()) with { CurrentHp = 20, CurrentEnergy = 13 };
        var damaged = RacialResurgenceRules.DamageIntegrity(revived, "encounter", 40);
        Assert.True(damaged.IsSuccess, damaged.Error);
        Assert.Equal(60m, damaged.Value!.Resurgence!.RemainingIntegrity);
        Assert.False(damaged.Value.Resurgence.AwaitingAwakening);
        var broken = RacialResurgenceRules.DamageIntegrity(damaged.Value, "encounter", 1000);
        Assert.True(broken.IsSuccess, broken.Error);
        Assert.Equal(0m, broken.Value!.Resurgence!.RemainingIntegrity);
        Assert.True(broken.Value.Resurgence.AwaitingAwakening);
        Assert.Equal(20m, broken.Value.CurrentHp);
        Assert.Equal(13m, broken.Value.CurrentEnergy);
        Assert.Equal(revived.Resources, broken.Value.Resources);
        Assert.Equal("resurgence_not_active", RacialResurgenceRules.DamageIntegrity(broken.Value, "encounter", 1).Error);
        Assert.Equal("resurgence_already_used_in_campaign", RacialResurgenceRules.Prepare(broken.Value, false).Error);
    }

    [Fact]
    public void AwakeningRequiresDifficultyThirtyWithoutAutomaticNaturalTwentyOrSecondRestore()
    {
        var broken = RacialResurgenceRules.DamageIntegrity(Grant(Dead()), "encounter", 100).Value! with { CurrentHp = 15, CurrentEnergy = 12 };
        var failed = RacialResurgenceRules.AttemptAwakening(broken, 20);
        Assert.True(failed.IsSuccess, failed.Error);
        Assert.True(failed.Value!.Resurgence!.AwaitingAwakening);
        var strongWill = broken with { Modifiers = [new("will", AttributeKind.Will, ModifierLayer.Temporary, ModifierOperation.Override, 100)] };
        Assert.True(20 + CombatMath.Mod(strongWill, AttributeKind.Will) >= 30);
        var awakened = RacialResurgenceRules.AttemptAwakening(strongWill, 20);
        Assert.True(awakened.IsSuccess, awakened.Error);
        Assert.False(awakened.Value!.Resurgence!.AwaitingAwakening);
        Assert.Equal(15m, awakened.Value.CurrentHp);
        Assert.Equal(12m, awakened.Value.CurrentEnergy);
        Assert.Equal(strongWill.Resurgence!.CommandId, awakened.Value.Resurgence.CommandId);
    }

    [Fact]
    public void RecordIsReservedSerializableAndRejectsUnknownHistoryFrozenOrInvalidIntegrity()
    {
        var dead = Dead();
        Assert.Equal("resurgence_usage_not_confirmed", RacialResurgenceRules.Grant(dead, Guid.NewGuid(), "encounter", null).Error);
        var frozen = dead with { Resources = dead.Resources! with { Health = dead.Resources.Health! with { Frozen = true } } };
        Assert.Equal(RacialEligibility.Unknown, RacialEligibilityRules.InstinctiveResurgence(frozen));
        Assert.Equal("resurgence_death_or_stage_not_confirmed", RacialResurgenceRules.Grant(frozen, Guid.NewGuid(), "encounter", false).Error);
        var sheet = Grant(dead);
        Assert.Equal(sheet.Resurgence, SheetRules.Project(sheet, true).Private!.Resurgence);
        Assert.Null(SheetRules.Project(sheet, false).Private);
        Assert.DoesNotContain("resurgence", JsonSerializer.Serialize(SheetRules.Project(sheet, false)), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(sheet.Resurgence, JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(sheet))!.Resurgence);
        Assert.Equal("invalid_resurgence_record", SheetRules.Validate(sheet with { Resurgence = sheet.Resurgence! with { RemainingIntegrity = 101 } }).Error);
        Assert.Equal("resurgence_not_active", RacialResurgenceRules.DamageIntegrity(sheet, "different", 10).Error);
        Assert.Equal("invalid_resurgence_integrity_damage", RacialResurgenceRules.DamageIntegrity(sheet, "encounter", 0).Error);
        Assert.Equal("hybrid_stage_transition_pending_resurgence", RacialIdentityRules.PrepareStageAdvance(sheet, HybridStage.Assimilation).Error);
    }
}
