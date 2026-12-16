using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class ManifestationLifecycleTests
{
    private static readonly Guid Caster = Guid.NewGuid();
    private static EnergyPolicy Policy(string id, decimal cost, bool maintenance = false) => new(id, id, "test-1",
        EnergyCategory.Conventional, cost, SurchargeApplies: false, Maintenance: maintenance, Source: "Fixture", ManifestationId: "fixture");
    private static ManifestationDefinition Definition(ManifestationDuration duration, string[]? maintenance) => new("fixture", "test-1",
        "Fixture", "Fixture", "Fixture", ManifestationCategory.Special, new(EntityKind.Character), new([], Eligible: true, Known: true),
        new(ActivationKind.Active), new(), duration, [], "Fixture", true, EnergyPolicyIds: ["activate"], MaintenancePolicyIds: maintenance);
    private static CampaignState Apply(CampaignState state, AssetChange change)
    {
        var result = AssetEngine.Apply(state, Guid.NewGuid(), change with { Reason = "Fixture" });
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }
    private static CampaignState Fixture(ManifestationDuration duration, string[]? maintenance, decimal time = 7)
    {
        var sheet = SheetRules.Create() with { Secrets = new(EnergyStock: 10000), CurrentHp = 23, CurrentEnergy = 100 };
        sheet = sheet with { Resources = new(ControlOverride: 1, Health: HealthRules.Initialize(sheet), Policies: [Policy("activate", 20), Policy("upkeep", 10, true)]) };
        var state = new CampaignState(Guid.NewGuid(), "Fixture", 7, [], [new(Caster, "Caster", "", "", "", false, null, Sheet: sheet)],
            [], [], [], [], [], [], [], Timeline: new(time), Assets: new());
        state = Apply(state, new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [Definition(duration, maintenance)])));
        return Apply(state, new(AssetAction.StartScope, Id: "scope"));
    }
    private static AssetChange Activate() => new(AssetAction.RecordManifestation, Id: "instance", Reason: "Fixture", CharacterId: Caster,
        DefinitionId: "fixture", ScopeId: "scope");
    private static string Snapshot(CampaignState state) => JsonSerializer.Serialize(state);
    private static Result<ManifestationLifecycleCandidate> Prepare(CampaignState state, Guid command) =>
        ManifestationLifecycleRules.Prepare(state, state.Revision, command, Activate());

    [Fact]
    public void PlanUsesPinnedDefinitionAndSeparatesActivationFromMaintenanceWithoutScheduling()
    {
        var command = Guid.NewGuid();
        var state = Fixture(new(Seconds: 20), ["upkeep"]);
        var before = Snapshot(state);
        var result = Prepare(state, command);
        Assert.True(result.IsSuccess, result.Error);
        var candidate = result.Value!;
        var plan = candidate.Plan;
        var instance = Assert.Single(candidate.State.Assets!.Instances!);
        Assert.Equal(state.Id, plan.CampaignId);
        Assert.Equal(state.Revision, plan.BaseRevision);
        Assert.Equal(command, plan.ActivationCommandId);
        Assert.Equal(Caster, plan.CasterId);
        Assert.Equal(instance.Id, plan.InstanceId);
        Assert.Equal(instance.ActivationTrace!.DefinitionFingerprint, plan.DefinitionFingerprint);
        Assert.Equal(7m, plan.Start);
        Assert.Equal(27m, plan.NominalEndAt);
        Assert.Equal(Policy("upkeep", 10, true), Assert.Single(plan.MaintenancePolicies));
        Assert.Equal(Policy("activate", 20), Assert.Single(instance.ActivationTrace!.PaymentPolicies));
        Assert.Equal(80m, candidate.State.Characters.Single().Sheet!.CurrentEnergy);
        Assert.Empty(candidate.State.Timeline!.Effects ?? []);
        Assert.Equal(before, Snapshot(state));
        Assert.Equal(JsonSerializer.Serialize(candidate), JsonSerializer.Serialize(Prepare(state, command).Value));
    }

    [Theory]
    [InlineData("globalRound")]
    [InlineData("targetTurn")]
    [InlineData("event")]
    [InlineData("sustained")]
    [InlineData("manual")]
    public void NonSecondUnitsDoNotInventClockBoundaries(string unit)
    {
        var state = Fixture(new(Seconds: 2, Unit: unit), null);
        var result = Prepare(state, Guid.NewGuid());
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(unit, result.Value!.Plan.Duration.Unit);
        Assert.Null(result.Value.Plan.NominalEndAt);
        Assert.Empty(result.Value.Plan.MaintenancePolicies);
    }

    [Theory]
    [InlineData("absent")]
    [InlineData("activate")]
    public void MissingOrNonMaintenancePolicyDiscardsTheEntireActivationCandidate(string id)
    {
        var state = Fixture(new(), [id]);
        var before = Snapshot(state);
        var result = Prepare(state, Guid.NewGuid());
        Assert.Equal("invalid_manifestation_maintenance", result.Error);
        Assert.Null(result.Value);
        Assert.Equal(before, Snapshot(state));
        Assert.Equal(100m, state.Characters.Single().Sheet!.CurrentEnergy);
        Assert.Empty(state.Assets!.Instances ?? []);
    }

    [Fact]
    public void DuplicateMaintenanceReferencesCannotBecomeDoubleCharges()
    {
        var state = Fixture(new(), ["upkeep", "upkeep"]);
        Assert.Equal("invalid_manifestation_maintenance", Prepare(state, Guid.NewGuid()).Error);
    }

    [Fact]
    public void StaleRevisionWrongActionAndReusedInstanceAreRefused()
    {
        var command = Guid.NewGuid();
        var state = Fixture(new(), ["upkeep"]);
        Assert.Equal("stale_revision", ManifestationLifecycleRules.Prepare(state, state.Revision - 1, command, Activate()).Error);
        Assert.Equal("invalid_manifestation_commit", ManifestationLifecycleRules.Prepare(state, state.Revision, command,
            new(AssetAction.EndManifestation, Id: "instance", Reason: "Fixture")).Error);
        var result = Prepare(state, command);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal("manifestation_unavailable", Prepare(result.Value!.State, command).Error);
    }

    [Fact]
    public void NewDefinitionDoesNotReplacePin()
    {
        var state = Fixture(new(Seconds: 20), ["upkeep"]);
        state = Apply(state, new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [Definition(new(Seconds: 99), []) with { Version = "test-2" }])));
        var result = Prepare(state, Guid.NewGuid());
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal("test-1", result.Value!.Plan.DefinitionVersion);
        Assert.Equal(27m, result.Value.Plan.NominalEndAt);
        Assert.Equal("upkeep", Assert.Single(result.Value.Plan.MaintenancePolicies).Id);
    }

    [Fact]
    public void MissingDurationRemainsUnknownAndPolicyPinDoesNotChangeAfterPlanCreation()
    {
        var state = Fixture(new(), ["upkeep"]);
        var result = Prepare(state, Guid.NewGuid());
        Assert.True(result.IsSuccess, result.Error);
        var plan = result.Value!.Plan;
        Assert.Null(plan.NominalEndAt);
        var character = state.Characters.Single();
        var sheet = character.Sheet!;
        var changed = state with { Characters = [character with { Sheet = sheet with { Resources = sheet.Resources! with { Policies = [Policy("activate", 20), Policy("upkeep", 90, true) with { Version = "test-2" }] } } }] };
        var current = Prepare(changed, Guid.NewGuid());
        Assert.True(current.IsSuccess, current.Error);
        Assert.Equal(90m, Assert.Single(current.Value!.Plan.MaintenancePolicies).ReferenceCost);
        Assert.Equal(10m, Assert.Single(plan.MaintenancePolicies).ReferenceCost);
    }

    [Fact]
    public void NominalEndOverflowFailsClosed()
    {
        var state = Fixture(new(Seconds: decimal.MaxValue), null);
        var before = Snapshot(state);
        var result = Prepare(state, Guid.NewGuid());
        Assert.Equal("numeric_overflow", result.Error);
        Assert.Null(result.Value);
        Assert.Equal(before, Snapshot(state));
    }
}
