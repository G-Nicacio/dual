using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Rules.RacialEligibility;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class RacialAccessTests
{
    private static SheetState Hybrid(RacialEnergyNature? nature, HybridStage? stage = HybridStage.Conflict, bool? active = null) =>
        Sheet() with
        {
            RacialIdentity = new(RacialOrigin.Hybrid, nature, stage, "fixture"),
            ConventionalAscensionActive = active,
            AscensionUsage = active == true ? new(0) : null
        };

    [Theory]
    [InlineData(RacialOrigin.Human, RacialForm.Human, Eligible, Ineligible, Ineligible)]
    [InlineData(RacialOrigin.PureDemon, RacialForm.Demonic, Ineligible, Eligible, Ineligible)]
    [InlineData(RacialOrigin.PureGoddess, RacialForm.Divine, Eligible, Ineligible, Eligible)]
    [InlineData(RacialOrigin.Profane, RacialForm.Unknown, Unknown, Unknown, Unknown)]
    public void PureOriginsAndProfaneKeepDistinctRequirements(RacialOrigin origin, RacialForm form,
        RacialEligibility vox, RacialEligibility demonic, RacialEligibility divine)
    {
        var actual = RacialAccessRules.Inspect(Sheet() with { RacialIdentity = new(origin, null, null, "fixture") });
        Assert.Equal(form, actual.Form);
        Assert.Equal(vox, actual.Vox);
        Assert.Equal(demonic, actual.DemonicEnergy);
        Assert.Equal(divine, actual.DivineEnergy);
        Assert.Equal(demonic, actual.SolarWeakness);
        Assert.Equal(divine, actual.CursedCorrosionWeakness);
    }

    [Theory]
    [InlineData(HybridStage.Conflict)]
    [InlineData(HybridStage.Coexistence)]
    [InlineData(HybridStage.Acceptance)]
    public void ActualFormControlsDiagnosticsRatherThanRegisteredNature(HybridStage stage)
    {
        foreach (var nature in new[] { RacialEnergyNature.Demonic, RacialEnergyNature.Divine })
        {
            var inactive = RacialAccessRules.Inspect(Hybrid(nature, stage, false));
            Assert.Equal(new RacialAccessAssessment(RacialForm.Human, Eligible, Ineligible, Ineligible, Ineligible, Ineligible), inactive);
            var active = RacialAccessRules.Inspect(Hybrid(nature, stage, true));
            Assert.Equal(nature == RacialEnergyNature.Demonic
                ? new RacialAccessAssessment(RacialForm.Demonic, Ineligible, Eligible, Ineligible, Eligible, Ineligible)
                : new RacialAccessAssessment(RacialForm.Divine, Eligible, Ineligible, Eligible, Ineligible, Eligible), active);
            Assert.Equal(RacialForm.Unknown, RacialAccessRules.Inspect(Hybrid(nature, stage)).Form);
        }
    }

    [Fact]
    public void AssimilationIsNotInferredFromInactiveFlagAndDoesNotRestoreWeaknesses()
    {
        var demon = RacialAccessRules.Inspect(Hybrid(RacialEnergyNature.Demonic, HybridStage.Assimilation));
        Assert.Equal(new RacialAccessAssessment(RacialForm.AssimilatedDemonic, Eligible, Eligible, Ineligible, Ineligible, Ineligible), demon);
        var divine = RacialAccessRules.Inspect(Hybrid(RacialEnergyNature.Divine, HybridStage.Assimilation));
        // O diagnóstico legado de Vox não decide a Assimilação divina; conservar a lacuna.
        Assert.Equal(new RacialAccessAssessment(RacialForm.AssimilatedDivine, Unknown, Ineligible, Eligible, Ineligible, Ineligible), divine);
        var unspecified = RacialAccessRules.Inspect(Hybrid(null, HybridStage.Assimilation));
        Assert.Equal(new RacialAccessAssessment(RacialForm.Unknown, Unknown, Unknown, Unknown, Ineligible, Ineligible), unspecified);
    }

    [Fact]
    public void UnconfirmedOrContradictoryEvidenceDoesNotGrantAccess()
    {
        var unknown = new RacialAccessAssessment(RacialForm.Unknown, Unknown, Unknown, Unknown, Unknown, Unknown);
        var cases = new[]
        {
            Sheet() with { Secrets = new(RealRace: "Demônio", Nature: "Demoníaca") },
            Hybrid(RacialEnergyNature.Demonic, HybridStage.Unawareness),
            Hybrid(null, active: true),
            Hybrid(RacialEnergyNature.Demonic, active: true) with { AscensionUsage = new(3) },
            Sheet() with { RacialIdentity = new(RacialOrigin.PureDemon, RacialEnergyNature.Divine, null, "fixture") }
        };
        foreach (var sheet in cases) Assert.Equal(unknown, RacialAccessRules.Inspect(sheet));
    }

    [Fact]
    public void ResurgenceIsSeparateAndDoesNotAuthorizeVoxOrDecideWeaknesses()
    {
        var sheet = Hybrid(RacialEnergyNature.Demonic, active: false) with
        {
            Resurgence = new(Guid.NewGuid(), "fixture", 100, 100)
        };
        var actual = RacialAccessRules.Inspect(sheet);
        Assert.Equal(new RacialAccessAssessment(RacialForm.ResurgenceDemonic, Unknown, Eligible, Ineligible, Unknown, Unknown), actual);
        var broken = sheet with { Resurgence = sheet.Resurgence! with { RemainingIntegrity = 0, AwaitingAwakening = true } };
        Assert.Equal(RacialForm.Human, RacialAccessRules.Inspect(broken).Form);
    }

    [Fact]
    public void AssessmentIsPureAndDoesNotConferKnowledgeOrClass()
    {
        var sheet = Hybrid(RacialEnergyNature.Demonic, HybridStage.Assimilation);
        var snapshot = System.Text.Json.JsonSerializer.Serialize(sheet);
        Assert.Equal(Eligible, RacialAccessRules.Inspect(sheet).DemonicEnergy);
        Assert.Equal(snapshot, System.Text.Json.JsonSerializer.Serialize(sheet));
        Assert.False(SheetRules.HasSupernaturalAccess(sheet));
    }

    [Fact]
    public void CombatAscensionImmediatelyChangesAssessmentWithoutChangingIdentity()
    {
        var original = Hybrid(RacialEnergyNature.Demonic, active: false) with { AscensionUsage = new(0) };
        var state = Setup(original);
        Assert.Equal(Eligible, RacialAccessRules.Inspect(Character(state, A)).Vox);
        state = Do(state, new(CombatAction.ActivateAscension, ActorId: A));
        Assert.Equal(Ineligible, RacialAccessRules.Inspect(Character(state, A)).Vox);
        Assert.Equal(Eligible, RacialAccessRules.Inspect(Character(state, A)).SolarWeakness);
        state = Do(state, new(CombatAction.AddCondition, TargetId: A, Condition: new("sleep", "unconscious", "fixture")));
        var after = Character(state, A);
        Assert.Equal(Eligible, RacialAccessRules.Inspect(after).Vox);
        Assert.Equal(Ineligible, RacialAccessRules.Inspect(after).SolarWeakness);
        Assert.Equal(original.RacialIdentity, after.RacialIdentity);
        Assert.Equal(0, after.AscensionUsage!.SpentRounds);
        Assert.False(after.AscensionRound!.Debited);
    }
}
