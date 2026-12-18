using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed partial class HartowanieLifecycleTests
{
    private static CampaignState ApprovedHartowanie(bool known = true)
    {
        var state = Ready();
        state = state with
        {
            Assets = state.Assets! with { Catalog = new(Manifestations: [Definition with { Visibility = known ? AssetVisibility.Controller : AssetVisibility.MasterOnly }]) },
            Encounters = [Encounter(state) with { Participants = Encounter(state).Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with { Hartowanie = Pin } } : p).ToArray() }],
            Members = [new(A, CampaignRole.Player), new(B, CampaignRole.Player)],
            Access = [new(A, A, true), new(B, B, true)]
        };
        return WithActor(state, s => s with { Resources = s.Resources! with { Policies = s.Resources!.Policies!.Select(p => p with { KnownToController = known }).ToArray() } });
    }

    [Fact]
    public void HartowanieCommandActivatesOnceAndPreviewDoesNotMutate()
    {
        var state = ApprovedHartowanie(); var before = JsonSerializer.Serialize(state);
        var change = new CombatChange(CombatAction.ActivateHartowanie, ActorId: A);
        Assert.True(CombatEngine.Validate(state, change).IsSuccess);
        Assert.Equal(before, JsonSerializer.Serialize(state));
        var result = CombatEngine.Apply(state, Guid.NewGuid(), change);
        Assert.True(result.IsSuccess, result.Error);
        var active = result.Value!;
        Assert.Equal(750m, Character(active, A).CurrentEnergy);
        Assert.False(Encounter(active).Turn!.BonusAvailable);
        Assert.NotNull(Stored(active));
        Assert.False(CombatEngine.Apply(active, Guid.NewGuid(), change).IsSuccess);
        Assert.False(CombatEngine.Apply(state, Guid.NewGuid(), change with { TargetId = B }).IsSuccess);
        Assert.False(CombatEngine.Apply(state, Guid.NewGuid(), change with { PhysicalRolls = [new(20, 20)] }).IsSuccess);
        Assert.False(CombatEngine.Apply(Ready(), Guid.NewGuid(), change).IsSuccess);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void HartowanieProjectionExposesOnlyControllerKnownStatusAndRevokesIt()
    {
        var state = ApprovedHartowanie();
        var profile = Encounter(state).Participants.Single(p => p.Profile.CharacterId == A).Profile;
        Assert.True(HartowanieAccess.CanActivate(state, A, profile));
        Assert.False(HartowanieAccess.CanActivate(state, B, profile));
        Assert.Equal(Pin, CombatProjection.Project(state, A).Single().Profiles.Single().Hartowanie);
        var active = CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.ActivateHartowanie, ActorId: A)).Value!;
        Assert.True(CombatProjection.Project(active, A).Single().Participants.Single(p => p.CharacterId == A).HartowanieActive == true);
        Assert.DoesNotContain(Pin.Id, JsonSerializer.Serialize(CombatProjection.Project(active, B)));
        Assert.DoesNotContain("hartowanie_activated", JsonSerializer.Serialize(CombatProjection.Project(active, B)));
        var secret = ApprovedHartowanie(false);
        Assert.Null(HartowanieAccess.KnownPin(secret, profile));
        Assert.DoesNotContain(Pin.Id, JsonSerializer.Serialize(CombatProjection.Project(secret, A)));
        Assert.DoesNotContain(AssetProjection.Project(secret, A, false).Definitions, d => d.Id == Pin.Id);
    }

    [Fact]
    public void HartowanieTypedDefinitionCannotBeExecutedByGenericManifestationPayment()
    {
        var state = ApprovedHartowanie(); var definition = Definition;
        Assert.True(AssetCatalogRules.ValidManifestation(definition));
        Assert.False(AssetCatalogRules.ValidManifestation(definition with { Targeting = definition.Targeting with { Targets = "one" } }));
        Assert.Equal("hartowanie_executor_required", ManifestationPaymentRules.Prepare(Character(state, A), definition, 0).Error);
        var generic = new AssetChange(AssetAction.RecordManifestation, Reason: "fixture", CharacterId: A,
            DefinitionId: Pin.Id, DefinitionVersion: Pin.Version, ScopeId: Encounter(state).ScopeId);
        Assert.Equal("hartowanie_executor_required", AssetEngine.Apply(state, Guid.NewGuid(), generic).Error);
    }
}
