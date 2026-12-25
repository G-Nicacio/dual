using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class ReviewedContextualTests
{
    private static readonly Guid Master = Guid.NewGuid();
    private static CampaignState Installed()
    {
        var state = CandidateTalentEligibilityTests.Campaign() with
        {
            Members = [new(Master, CampaignRole.GameMaster)],
            TalentCatalog = [],
            TalentRevisionHistory = [],
            TalentExecutorAuthorizations = []
        };
        var installed = ReviewedStarterTalents.Install(state, Master, "context fixture");
        Assert.True(installed.IsSuccess, installed.Error);
        return installed.Value!;
    }

    private static SheetState Owned(CampaignState state, params string[] ids) => SheetRules.Create() with
    {
        Talents = state.TalentCatalog!.Where(d => ids.Contains(d.Id)).Select(d => new TalentAcquisition(d.Id, d.Version, d.Cost)).ToArray()
    };

    [Fact]
    public void ContextBonusesAreNotUnconditionalAndNeverBuyPoints()
    {
        var state = Installed();
        var sheet = Owned(state, "MT11", "MT12", "MT14", "MT13", "MT16", "MT17", "MT18", "EN01", "EN03", "CJ15");
        sheet = sheet with { Skills = sheet.Skills.Select(s => s.Id == "perception" ? s with { Points = 3, ExternalBonus = 1 } : s).ToArray() };
        Assert.Equal(6m, CombatMath.Skill(sheet, "perception", state));
        Assert.Equal(9m, CombatMath.Skill(sheet, "perception", state, ReviewedCheckContext.DetectableEnergy));
        Assert.Equal(6m, CombatMath.Skill(sheet, "perception", state, ReviewedCheckContext.EnergyAnalysis));
        Assert.Equal(2m, CombatMath.Skill(sheet, "manipulation", state, ReviewedCheckContext.EnergyAnalysis));
        Assert.Equal(2m, CombatMath.Skill(sheet, "insight", state, ReviewedCheckContext.InsightAgainstDeception));
        Assert.Equal(3m, CombatMath.Skill(sheet, "medicine", state, ReviewedCheckContext.MedicalDiagnosis));
        Assert.Equal(3m, CombatMath.Skill(sheet, "deception", state, ReviewedCheckContext.FalseIdentity));
        Assert.Equal(3m, CombatMath.Skill(sheet, "intimidation", state, ReviewedCheckContext.DirectIntimidation));
        Assert.Equal(3m, CombatMath.Skill(sheet, "knowledge", state, ReviewedCheckContext.DemonicRitualKnowledge));
        Assert.Equal(3, ReviewedStarterTalents.ContextBonus(state, sheet, ReviewedCheckContext.EvidenceConnection, null));
        Assert.Equal(0m, CombatMath.Skill(sheet, "knowledge", state));
        var view = SheetRules.Project(sheet, true, campaign: state);
        Assert.Equal(8, view.ContextualTalentBonuses!.Length);
        Assert.Equal(9m, view.ContextualTalentBonuses!.Single(r => r.TalentId == "EN03").SkillTotal);
        Assert.Null(view.ContextualTalentBonuses!.Single(r => r.TalentId == "MT12").SkillTotal);
        Assert.Equal(3, view.Spent.Skills);
        Assert.Null(SheetRules.Project(sheet, false).ContextualTalentBonuses);
    }

    [Fact]
    public void MissingTransitivePrerequisiteRevocationAndTamperingCannotGrantContextBonus()
    {
        var state = Installed();
        var sheet = Owned(state, "MT12", "MT14");
        Assert.Null(ReviewedStarterTalents.ContextualBonuses(state, sheet));
        var valid = Owned(state, "MT11", "MT12", "MT14");
        Assert.Equal(3, ReviewedStarterTalents.ContextBonus(state, valid, ReviewedCheckContext.MedicalDiagnosis, "medicine"));
        var revoked = TalentExecutorRules.SetAuthorization(state, new("MT14", ReviewedStarterTalents.ContextVersion), Master, "revoke", false).Value!;
        Assert.Equal(0, ReviewedStarterTalents.ContextBonus(revoked, valid, ReviewedCheckContext.MedicalDiagnosis, "medicine"));
        Assert.Equal("starter_catalog_existing_authorization_required", ReviewedStarterTalents.Install(revoked, Master, "install").Error);
        var definition = state.TalentCatalog!.Single(d => d.Id == "MT14");
        Assert.True(SheetCatalog.ValidateStandaloneTalent(definition).IsSuccess);
        Assert.False(SheetCatalog.ValidateStandaloneTalent(definition with { Prerequisites = [] }).IsSuccess);
        Assert.False(SheetCatalog.ValidateStandaloneTalent(definition with { Description = "changed" }).IsSuccess);
        Assert.Null(ReviewedStarterTalents.ContextualBonuses(state with { TalentExecutorAuthorizations = null }, valid));
    }

    [Fact]
    public void InstallationPreservesOldFingerprintsAndTwentyFourReviewedNodes()
    {
        var full = Installed();
        var old = full with
        {
            TalentCatalog = full.TalentCatalog!.Where(d => d.Version != ReviewedStarterTalents.ExtendedContextVersion).ToArray(),
            TalentExecutorAuthorizations = full.TalentExecutorAuthorizations!.Where(a => a.Definition.Version != ReviewedStarterTalents.ExtendedContextVersion).ToArray()
        };
        var upgraded = ReviewedStarterTalents.Install(old, Master, "upgrade");
        Assert.True(upgraded.IsSuccess, upgraded.Error);
        Assert.Equal(24, upgraded.Value!.TalentCatalog!.Length);
        foreach (var previous in old.TalentCatalog!)
            Assert.Equal(TalentExecutorRules.Fingerprint(previous), TalentExecutorRules.Fingerprint(upgraded.Value!.TalentCatalog!.Single(d => d.Id == previous.Id)));
        Assert.Equal(24, ReviewedStarterTalents.Policies(upgraded.Value!).Length);
    }
}
