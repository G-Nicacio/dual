using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class RacialResurgenceTests
{
    private static SheetState Dead(int level = 1, RacialEnergyNature nature = RacialEnergyNature.Demonic) => SheetRules.Create() with
    {
        Level = level,
        RacialIdentity = new(RacialOrigin.Hybrid, nature, HybridStage.Acceptance, "RESURGENCE_FIXTURE"),
        Secrets = new(EnergyStock: 10000),
        CurrentHp = 0,
        CurrentEnergy = 17,
        Resources = new(Health: new(Life: LifeState.Dead))
    };

    [Fact]
    public void PreparationUsesLevelAndCurrentMaximaWithoutRestoringAnything()
    {
        foreach (var level in new[] { 1, 3, 6, 10 })
        {
            var sheet = Dead(level);
            var snapshot = JsonSerializer.Serialize(sheet);
            var result = RacialResurgenceRules.Prepare(sheet, false);
            Assert.True(result.IsSuccess, result.Error);
            Assert.Equal(100m * level, result.Value!.Integrity);
            Assert.Equal(SheetRules.HpMaximum(sheet), result.Value.HpTarget);
            Assert.Equal(EnergyRules.Derive(sheet).Value!.Reserve, result.Value.EnergyTarget);
            Assert.Equal(snapshot, JsonSerializer.Serialize(sheet));
            Assert.Equal(LifeState.Dead, sheet.Resources!.Health!.Life);
        }
        Assert.Equal(30, RacialResurgenceRules.AwakeningDifficulty);
    }

    [Fact]
    public void PreparationRequiresConfirmedUnusedCampaignAllowance()
    {
        var sheet = Dead();
        Assert.Equal("resurgence_usage_not_confirmed", RacialResurgenceRules.Prepare(sheet, null).Error);
        Assert.Equal("resurgence_already_used_in_campaign", RacialResurgenceRules.Prepare(sheet, true).Error);
        Assert.Equal("resurgence_already_used_in_campaign", RacialResurgenceRules.Prepare(Dead(10), true).Error);
        Assert.True(RacialResurgenceRules.Prepare(sheet, false).IsSuccess);
    }

    [Fact]
    public void PreparationRequiresTrueDeathAndKnownDemonicOrDivineNature()
    {
        var sheet = Dead();
        foreach (var stage in new[] { HybridStage.Unawareness, HybridStage.Assimilation })
            Assert.Equal("resurgence_death_or_stage_not_confirmed", RacialResurgenceRules.Prepare(sheet with
            { RacialIdentity = sheet.RacialIdentity! with { Stage = stage } }, false).Error);
        Assert.Equal("resurgence_death_or_stage_not_confirmed", RacialResurgenceRules.Prepare(sheet with
        { Resources = new(Health: new(Life: LifeState.Dying)) }, false).Error);
        Assert.Equal("resurgence_nature_not_confirmed", RacialResurgenceRules.Prepare(sheet with
        { RacialIdentity = sheet.RacialIdentity! with { Nature = null } }, false).Error);
        Assert.Equal("resurgence_nature_not_confirmed", RacialResurgenceRules.Prepare(Dead(nature: RacialEnergyNature.Human), false).Error);
        var divine = RacialResurgenceRules.Prepare(Dead(nature: RacialEnergyNature.Divine), false);
        Assert.True(divine.IsSuccess, divine.Error);
        Assert.Equal(RacialEnergyNature.Divine, divine.Value!.Nature);
    }

    [Fact]
    public void ConfirmedIntegrityOverrideDoesNotInventMissingResources()
    {
        var sheet = Dead();
        var overridden = RacialResurgenceRules.Prepare(sheet, false, 350);
        Assert.True(overridden.IsSuccess, overridden.Error);
        Assert.Equal(350m, overridden.Value!.Integrity);
        Assert.Equal("invalid_resurgence_integrity", RacialResurgenceRules.Prepare(sheet, false, 0).Error);
        Assert.Equal("invalid_resurgence_integrity", RacialResurgenceRules.Prepare(sheet, false, -1).Error);
        Assert.Equal("energy_stock_not_recorded", RacialResurgenceRules.Prepare(sheet with { Secrets = new() }, false).Error);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(0)]
    public void VoluntaryTriggerDoesNotRequireTrueDeathButNeverActivatesTheOrdinarySheet(int hp)
    {
        var sheet = Dead() with { CurrentHp = hp, Resources = Dead().Resources! with { Health = new(Life: hp == 0 ? LifeState.Dying : LifeState.Alive) } };
        var before = JsonSerializer.Serialize(sheet);
        var voluntary = RacialResurgenceRules.AssessTrigger(sheet, ResurgenceTrigger.Voluntary, false, true, true);
        Assert.Equal(RacialEligibility.Eligible, voluntary.Eligibility); Assert.False(voluntary.ActivationAvailable);
        Assert.NotEqual(RacialEligibility.Eligible, RacialResurgenceRules.AssessTrigger(sheet, ResurgenceTrigger.Instinctive, false).Eligibility);
        Assert.Equal(before, JsonSerializer.Serialize(sheet));
        Assert.False(RacialResurgenceRules.Prepare(sheet, false).IsSuccess);
    }
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void VoluntaryTriggerRequiresBothDeliberationAndGameMasterApproval(bool request, bool approval)
    {
        var assessment = RacialResurgenceRules.AssessTrigger(Dead(), ResurgenceTrigger.Voluntary, false, request, approval);
        Assert.Equal(RacialEligibility.Ineligible, assessment.Eligibility); Assert.False(assessment.ActivationAvailable);
    }
    [Fact]
    public void BothResurgenceTriggersShareTheSameSingleCampaignOpportunity()
    {
        var used = Dead() with { Resurgence = new(Guid.NewGuid(), "fixture", 100, 0) };
        foreach (var mode in Enum.GetValues<ResurgenceTrigger>())
        {
            Assert.Equal("resurgence_already_used_in_campaign", RacialResurgenceRules.AssessTrigger(used, mode, false, true, true).Reason);
            Assert.Equal("resurgence_already_used_in_campaign", RacialResurgenceRules.AssessTrigger(Dead(), mode, true, true, true).Reason);
            Assert.Equal(RacialEligibility.Unknown, RacialResurgenceRules.AssessTrigger(Dead(), mode, null, true, true).Eligibility);
        }
        Assert.Equal(RacialEligibility.Eligible, RacialResurgenceRules.AssessTrigger(Dead(), ResurgenceTrigger.Instinctive, false).Eligibility);
    }
    [Fact]
    public void DivineVoluntaryPolicyRemainsPendingAndPeakControlContractsAreUnchanged()
    {
        var result = RacialResurgenceRules.AssessTrigger(Dead(nature: RacialEnergyNature.Divine), ResurgenceTrigger.Voluntary, false, true, true);
        Assert.Equal(RacialEligibility.Unknown, result.Eligibility); Assert.Equal("resurgence_voluntary_divine_policy_pending", result.Reason);
        Assert.False(result.ActivationAvailable); Assert.Equal(30, RacialResurgenceRules.AwakeningDifficulty);
    }
}
