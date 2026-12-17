using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class ManifestationScheduleTests
{
    private static readonly Guid Caster = Guid.NewGuid();
    private static EnergyPolicy Policy(string id, decimal cost, bool maintenance = false) => new(id, id, "test-1",
        EnergyCategory.Conventional, cost, SurchargeApplies: false, Maintenance: maintenance, Source: "Fixture", ManifestationId: "fixture");
    private static CampaignState Fixture(bool upkeep = true, decimal balance = 100, string unit = "seconds")
    {
        var sheet = SheetRules.Create() with { Secrets = new(EnergyStock: 10000), CurrentHp = 23, CurrentEnergy = balance };
        sheet = sheet with { Resources = new(ControlOverride: 1, Health: HealthRules.Initialize(sheet), Policies: [Policy("activate", 20), Policy("upkeep", 10, true)]) };
        var state = new CampaignState(Guid.NewGuid(), "Fixture", 7, [], [new(Caster, "Caster", "", "", "", false, null, Sheet: sheet)],
            [], [], [], [], [], [], [], Timeline: new(7), Assets: new());
        var definition = new ManifestationDefinition("fixture", "test-1", "Fixture", "Fixture", "Fixture", ManifestationCategory.Special,
            new(EntityKind.Character), new([], Eligible: true, Known: true), new(ActivationKind.Active), new(), new(Seconds: 20, Unit: unit),
            [], "Fixture", true, EnergyPolicyIds: ["activate"], MaintenancePolicyIds: upkeep ? ["upkeep"] : []);
        state = Asset(state, new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [definition])));
        return Asset(state, new(AssetAction.StartScope, Id: "scope"));
    }
    private static CampaignState Ok(Result<CampaignState> result)
    {
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }
    private static CampaignState Asset(CampaignState state, AssetChange change) => Ok(AssetEngine.Apply(state, Guid.NewGuid(), change with { Reason = "Fixture" }));
    private static Result<CampaignState> Prepare(CampaignState state, decimal? first = 12, decimal? interval = 5) =>
        ManifestationScheduleRules.Prepare(state, state.Revision, Guid.NewGuid(), new(AssetAction.RecordManifestation,
            Id: "instance", Reason: "Fixture", CharacterId: Caster, DefinitionId: "fixture", ScopeId: "scope"), first, interval);
    private static CampaignState Advance(CampaignState state, decimal seconds) => Ok(ResourceEngine.Apply(state, Guid.NewGuid(), null,
        new(ResourceAction.AdvanceTime, Seconds: seconds, Reason: "Fixture")));
    private static ManifestationInstance Instance(CampaignState state) => Assert.Single(state.Assets!.Instances!);
    private static TimedResourceEffect Effect(CampaignState state) => Assert.Single(state.Timeline!.Effects!);
    private static decimal? Balance(CampaignState state) => state.Characters.Single().Sheet!.CurrentEnergy;
    private static string Snapshot(CampaignState state) => JsonSerializer.Serialize(state);

    [Fact]
    public void ScheduleAndActivationArePureAndExpiryWinsOverCoincidentMaintenance()
    {
        var original = Fixture();
        var before = Snapshot(original);
        var state = Ok(Prepare(original));
        Assert.Equal(80m, Balance(state));
        Assert.Equal("instance", Effect(state).ManifestationInstanceId);
        Assert.Equal(27m, Instance(state).Schedule!.ExpiresAt);
        Assert.Equal(12m, Effect(state).NextMaintenanceAt);
        state = Advance(state, 4);
        Assert.Equal(80m, Balance(state));
        state = Advance(state, 1);
        Assert.Equal(70m, Balance(state));
        Assert.Equal(17m, Effect(state).NextMaintenanceAt);
        state = Advance(state, 15);
        Assert.Equal(50m, Balance(state)); // manutenção 12,17,22; expiração 27 sem cobrança
        Assert.Equal(27m, Instance(state).End);
        Assert.Equal(InstanceStatus.Ended, Instance(state).Status);
        Assert.Empty(state.Timeline!.Effects!);
        Assert.Equal(10m, Instance(state).Schedule!.MaintenancePolicy!.ReferenceCost);
        Assert.Equal(50m, Balance(Advance(state, 10)));
        Assert.Equal(before, Snapshot(original));
    }

    [Fact]
    public void ExpiryWithoutMaintenanceDoesNotInventCharges()
    {
        var state = Ok(Prepare(Fixture(false), null, null));
        Assert.Equal(TimedEffectKind.ManifestationExpiry, Effect(state).Kind);
        state = Advance(state, 20);
        Assert.Equal(80m, Balance(state));
        Assert.Equal(InstanceStatus.Ended, Instance(state).Status);
        Assert.Empty(state.Timeline!.Effects!);
    }

    [Theory]
    [InlineData(null, 5)]
    [InlineData(7, 5)]
    [InlineData(27, 5)]
    [InlineData(12, 0)]
    [InlineData(12, null)]
    public void InvalidScheduleDiscardsActivation(int? first, int? interval)
    {
        var original = Fixture();
        var before = Snapshot(original);
        var result = Prepare(original, first, interval);
        Assert.Equal("invalid_manifestation_schedule", result.Error);
        Assert.Null(result.Value);
        Assert.Equal(before, Snapshot(original));
    }

    [Fact]
    public void GlobalRoundNeedsAnExplicitAdapter()
    {
        var result = Prepare(Fixture(unit: "globalRound"));
        Assert.Equal("manifestation_schedule_requires_adapter", result.Error);
        Assert.Null(result.Value);
    }

    [Fact]
    public void VoluntaryEndRemovesOnlyItsScheduleAndNoFurtherPayment()
    {
        var state = Ok(Prepare(Fixture()));
        state = Ok(ResourceEngine.Apply(state, Guid.NewGuid(), Caster, new(ResourceAction.RegisterTimedEffect,
            Effect: new("other", Caster, TimedEffectKind.Decision, 100, Source: "Fixture"), Reason: "Fixture")));
        state = Asset(state, new(AssetAction.EndManifestation, Id: "instance"));
        Assert.Equal("other", Effect(state).Id);
        Assert.Equal(7m, Instance(state).End);
        Assert.Equal(80m, Balance(Advance(state, 30)));
    }

    [Fact]
    public void UnaffordableMaintenancePausesWithoutOrphaningSchedule()
    {
        var state = Ok(Prepare(Fixture(balance: 25)));
        state = Advance(state, 20);
        Assert.Equal(5m, Balance(state));
        Assert.Equal(12m, state.Timeline!.Seconds);
        Assert.Equal("insufficient_energy", state.Timeline.Decision!.Reason);
        Assert.Equal(InstanceStatus.Active, Instance(state).Status);
        var refused = ResourceEngine.Apply(state, Guid.NewGuid(), null, new(ResourceAction.ResolveDecision, Reason: "Fixture"));
        Assert.Equal("manifestation_end_required", refused.Error);
        state = Asset(state, new(AssetAction.EndManifestation, Id: "instance"));
        Assert.Null(state.Timeline!.Decision);
        Assert.Empty(state.Timeline.Effects!);
        Assert.Equal(5m, Balance(Advance(state, 15)));
    }

    [Fact]
    public void PinSurvivesSerializationAndCurrentPolicyEdit()
    {
        var state = Ok(Prepare(Fixture()));
        state = JsonSerializer.Deserialize<CampaignState>(Snapshot(state))!;
        var character = state.Characters.Single();
        var sheet = character.Sheet!;
        state = state with
        {
            Characters = [character with { Sheet = sheet with { Resources = sheet.Resources! with
            { Policies = [Policy("activate", 20), Policy("upkeep", 90, true) with { Version = "test-2" }] } } }]
        };
        state = Advance(state, 5);
        Assert.Equal(70m, Balance(state));
        Assert.Equal("test-1", Effect(state).PinnedPolicy!.Version);
        Assert.Null(ResourceTime.Project(state, Caster, false).Private);
    }

    [Fact]
    public void PublicResourceRegistrationAndCancellationCannotForgeOrDetachSchedule()
    {
        var state = Ok(Prepare(Fixture()));
        var forged = Effect(state) with { Id = "forged", PinnedPolicy = null };
        Assert.Equal("invalid_timed_effect", ResourceEngine.Apply(state, Guid.NewGuid(), Caster,
            new(ResourceAction.RegisterTimedEffect, Effect: forged, Reason: "Fixture")).Error);
        Assert.Equal("invalid_timed_effect", ResourceEngine.Apply(state, Guid.NewGuid(), Caster,
            new(ResourceAction.RegisterTimedEffect, Effect: forged with { Kind = TimedEffectKind.ManifestationExpiry, ManifestationInstanceId = null }, Reason: "Fixture")).Error);
        Assert.Equal("invalid_timed_effect", ResourceEngine.Apply(state, Guid.NewGuid(), Caster,
            new(ResourceAction.CancelTimedEffect, EffectId: Effect(state).Id, Reason: "Fixture")).Error);
        Assert.Equal(80m, Balance(state));
    }

    [Fact]
    public void MismatchedScheduleDoesNotDebit()
    {
        var state = Ok(Prepare(Fixture()));
        state = state with { Timeline = state.Timeline! with { Effects = [Effect(state) with { PinnedPolicy = Policy("upkeep", 1, true) }] } };
        state = Advance(state, 5);
        Assert.Equal(80m, Balance(state));
        Assert.Equal("invalid_manifestation_schedule", state.Timeline!.Decision!.Reason);
    }

    [Fact]
    public void CoincidentPendingDecisionDiscardsDebitUntilFrontierResumes()
    {
        var state = Ok(Prepare(Fixture()));
        state = Ok(ResourceEngine.Apply(state, Guid.NewGuid(), Caster, new(ResourceAction.RegisterTimedEffect,
            Effect: new("z-choice", Caster, TimedEffectKind.Decision, 12, Source: "Fixture"), Reason: "Fixture")));
        state = Advance(state, 10);
        Assert.Equal(80m, Balance(state));
        Assert.Equal(12m, state.Timeline!.Seconds);
        Assert.Equal("z-choice", state.Timeline.Decision!.EffectId);
        state = Ok(ResourceEngine.Apply(state, Guid.NewGuid(), null, new(ResourceAction.ResolveDecision, Approve: true, Reason: "Fixture")));
        state = Advance(state, 1);
        Assert.Equal(70m, Balance(state));
        Assert.Equal(17m, Effect(state).NextMaintenanceAt);
    }

    [Fact]
    public void PendingDecisionRefusesNewScheduledActivationWithoutCharging()
    {
        var original = Fixture();
        original = original with { Timeline = original.Timeline! with { Decision = new("choice", Caster, 7, "Fixture") } };
        var before = Snapshot(original);
        Assert.Equal("manifestation_schedule_unavailable", Prepare(original).Error);
        Assert.Equal(before, Snapshot(original));
    }
}
