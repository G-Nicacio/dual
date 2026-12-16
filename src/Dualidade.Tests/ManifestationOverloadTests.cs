using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class ManifestationOverloadTests
{
    private static SheetState Sheet()
    {
        var sheet = SheetRules.Create() with { Secrets = new(EnergyStock: 100000), CurrentEnergy = 10000, CurrentHp = 50 };
        return sheet with { Resources = new(ControlOverride: 1, LimitAdjustment: 1, Health: HealthRules.Initialize(sheet)) };
    }
    private static EnergyPolicy Policy(string id) => new(id, id, "test-1", EnergyCategory.Conventional, 100, true, Source: "synthetic-reconciliation");
    private static SheetState Pay(SheetState sheet, EnergyPolicy policy)
    {
        var result = EnergyRules.Pay(sheet, [policy], false, 0);
        Assert.True(result.IsSuccess, result.Error); return result.Value!.Sheet;
    }
    [Fact]
    public void AlternatingManifestationsDoNotShareTheirSurcharge()
    {
        var a = Policy("a"); var b = Policy("b"); var original = Sheet();
        var first = Pay(original, a); var second = Pay(first, b); var third = Pay(second, a);
        Assert.Equal(100, first.CurrentEnergy - second.CurrentEnergy);
        Assert.Equal(125, second.CurrentEnergy - third.CurrentEnergy);
    }
    [Fact]
    public void ExemptPaidUseDoesNotGenerateAConventionalSurcharge()
    {
        var original = Sheet(); var afterExempt = Pay(original, Policy("exempt") with { SurchargeApplies = false });
        var afterNormal = Pay(afterExempt, Policy("normal"));
        Assert.Equal(100, afterExempt.CurrentEnergy - afterNormal.CurrentEnergy);
    }
    [Fact]
    public void RevisionAndSerializationKeepIdentityAndSharedMaintenanceSuffersWithoutGenerating()
    {
        var activation = Policy("activation") with { ManifestationId = "power" };
        var paid = Pay(Sheet(), activation);
        paid = JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(paid))!;
        var upkeep = Policy("maintenance") with { ManifestationId = "power", Maintenance = true };
        var after = Pay(paid, upkeep); Assert.Equal(125, paid.CurrentEnergy - after.CurrentEnergy);
        Assert.Equal(1, EnergyRules.OverloadFor(after.Resources!, activation));
        var revision = activation with { Version = "test-2" }; var revised = Pay(after, revision);
        Assert.Equal(125, after.CurrentEnergy - revised.CurrentEnergy);
        Assert.Equal(2, EnergyRules.OverloadFor(revised.Resources!, revision));
        Assert.Equal("manifestation_identity_immutable", EnergyRules.Pay(revised, [revision with { ManifestationId = "reset" }], false, 0).Error);
    }
    [Fact]
    public void GlobalRoundDissipatesEachContextIndependentlyAndMaintenanceDoesNotPreventDecay()
    {
        var a = Policy("a"); var b = Policy("b"); var sheet = Pay(Sheet(), a);
        sheet = sheet with { Resources = EnergyRules.NextRound(sheet.Resources!) };
        sheet = Pay(sheet, b);
        sheet = Pay(sheet, a with { Maintenance = true });
        var next = EnergyRules.NextRound(sheet.Resources!);
        Assert.Equal(0, EnergyRules.OverloadFor(next, a)); Assert.Equal(1, EnergyRules.OverloadFor(next, b));
        Assert.Equal(0, EnergyRules.OverloadFor(EnergyRules.NextRound(next), b));
    }
    [Fact]
    public void SimultaneousUsesShareTheLimitButUseTheirOwnStartingAccumulators()
    {
        var a = Policy("a"); var b = Policy("b"); var first = Pay(Sheet(), a);
        var group = EnergyRules.Pay(first, [a, b], true, 0); Assert.True(group.IsSuccess, group.Error);
        Assert.Equal(225, group.Value!.OwnCost);
        Assert.Equal(2, EnergyRules.OverloadFor(group.Value.Sheet.Resources!, a));
        Assert.Equal(1, EnergyRules.OverloadFor(group.Value.Sheet.Resources!, b));
        var sequential = EnergyRules.Pay(Sheet(), [a, a], false, 0); Assert.Equal(225, sequential.Value!.OwnCost);
    }
    [Fact]
    public void LegacyGlobalStateIsNotGuessedOrErasedByTimeReadingOrConfiguration()
    {
        var a = Policy("a"); var sheet = Sheet(); var id = Guid.NewGuid();
        sheet = sheet with { Resources = sheet.Resources! with { Overload = 3, PaidThisRound = true, Policies = [a] } };
        var serialized = JsonSerializer.Serialize(sheet);
        Assert.Equal("manifestation_overload_resolution_required", EnergyRules.Pay(sheet, [a], false, 0).Error);
        Assert.Null(EnergyRules.Project(sheet, false).Policies.Single().Overload);
        Assert.True(EnergyRules.Project(sheet, true).Private!.OverloadResolutionRequired);
        Assert.Equal(serialized, JsonSerializer.Serialize(sheet));
        var state = new CampaignState(Guid.NewGuid(), "Fixture", 0, [], [new(id, "Fixture", "", "", "", false, null, Sheet: sheet)], [], [], [], [], [], [], [], Timeline: new());
        var configured = ResourceEngine.Apply(state, Guid.NewGuid(), id, new(ResourceAction.Configure, Configuration: new(ControlOverride: 1, Policies: [a]), Reason: "Preserve legacy"));
        Assert.True(configured.IsSuccess, configured.Error);
        var advanced = ResourceEngine.Apply(configured.Value!, Guid.NewGuid(), null, new(ResourceAction.AdvanceTime, Seconds: 20, Reason: "Fixture"));
        Assert.True(advanced.IsSuccess, advanced.Error);
        Assert.Equal(3, advanced.Value!.Characters.Single().Sheet!.Resources!.Overload);
        var resolved = ResourceEngine.Apply(advanced.Value, Guid.NewGuid(), id, new(ResourceAction.ResolveOverloads,
            Overloads: [new("a", 2, false)], Reason: "Explicit source inspected by GM"));
        Assert.True(resolved.IsSuccess, resolved.Error);
        var final = resolved.Value!.Characters.Single().Sheet!;
        Assert.False(EnergyRules.NeedsOverloadResolution(final.Resources!)); Assert.Equal(2, EnergyRules.OverloadFor(final.Resources!, a));
        Assert.Equal(150, EnergyRules.KnownCost(final, a));
    }
    [Fact]
    public void UnknownContextsDoNotLeakAndInvalidConfirmationDoesNotMutate()
    {
        var known = Policy("known"); var hidden = Policy("hidden") with { KnownToController = false, ManifestationId = "secret-context" };
        var sheet = Sheet(); sheet = sheet with { Resources = sheet.Resources! with { Policies = [known, hidden] } };
        sheet = Pay(sheet, hidden);
        var projected = JsonSerializer.Serialize(EnergyRules.Project(sheet, false));
        Assert.DoesNotContain("hidden", projected); Assert.DoesNotContain("secret-context", projected);
        Assert.Equal(0, EnergyRules.Project(sheet, false).Policies.Single().Overload);
        var poor = sheet with { CurrentEnergy = 0 }; var before = JsonSerializer.Serialize(poor);
        Assert.False(EnergyRules.Pay(poor, [known], false, 0).IsSuccess); Assert.Equal(before, JsonSerializer.Serialize(poor));
    }
    [Fact]
    public void RemovingAndReaddingPolicyDoesNotForgetTheBindingOrAccumulations()
    {
        var policy = Policy("same-id") with { ManifestationId = "power" }; var sheet = Pay(Sheet(), policy);
        var id = Guid.NewGuid(); var state = new CampaignState(Guid.NewGuid(), "Fixture", 0, [], [new(id, "Fixture", "", "", "", false, null, Sheet: sheet)], [], [], [], [], [], [], []);
        var removed = ResourceEngine.Apply(state, Guid.NewGuid(), id, new(ResourceAction.Configure, Configuration: new(ControlOverride: 1, Policies: []), Reason: "Fixture"));
        Assert.True(removed.IsSuccess, removed.Error);
        var changed = ResourceEngine.Apply(removed.Value!, Guid.NewGuid(), id, new(ResourceAction.Configure,
            Configuration: new(ControlOverride: 1, Policies: [policy with { Version = "test-2", ManifestationId = "reset" }]), Reason: "Fixture"));
        Assert.Equal("manifestation_identity_immutable", changed.Error);
        var restored = ResourceEngine.Apply(removed.Value!, Guid.NewGuid(), id, new(ResourceAction.Configure,
            Configuration: new(ControlOverride: 1, Policies: [policy with { Version = "test-2" }]), Reason: "Fixture"));
        Assert.True(restored.IsSuccess, restored.Error); Assert.Equal(125, EnergyRules.KnownCost(restored.Value!.Characters.Single().Sheet!, policy));
    }
}
