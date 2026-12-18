using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed partial class HartowanieLifecycleTests
{
    private const string Id = "test-hartowanie", MasteryId = "test-hartowanie-mastery", ActivationId = "test-hart-act", UpkeepId = "test-hart-upkeep";
    private static readonly DefinitionPin Pin = new(Id, "test-1");
    private static ManifestationDefinition Definition => new(Id, Pin.Version, "Hartowanie", "", "",
        ManifestationCategory.Racial, new(EntityKind.Character), new([], MasteryId: MasteryId, Eligible: true, Known: true),
        new(ActivationKind.Active, "bonus"), new("self", Resolution: ResolutionKind.Automatic, Hartowanie: true), new(Unit: "sustained"), [], "Fixture L05-B",
        Verified: true, EnergyPolicyIds: [ActivationId], MaintenancePolicyIds: [UpkeepId]);

    private static CampaignState WithActor(CampaignState state, Func<SheetState, SheetState> update) => state with
    {
        Characters = state.Characters.Select(c => c.Id == A ? c with { Sheet = update(c.Sheet!) } : c).ToList()
    };

    private static CampaignState Ready(int rank = 5, bool upkeepSurcharge = false)
    {
        var state = Setup();
        var encounter = Encounter(state);
        state = state with
        {
            Assets = state.Assets! with
            {
                Catalog = new(Manifestations: [Definition]),
                Scopes = [new(encounter.ScopeId!, 0, null, [Pin])]
            }
        };
        return WithActor(state, s => s with
        {
            RacialIdentity = new(RacialOrigin.PureGoddess, RacialEnergyNature.Divine, null, "fixture"),
            Masteries = [new(MasteryId, rank, 0)],
            Resources = s.Resources! with
            {
                ControlLevel = 2,
                ControlOverride = null,
                Policies = [new(ActivationId, "Ativação", Pin.Version, EnergyCategory.Conventional, 200, Source: "Fixture", ManifestationId: Id),
                    new(UpkeepId, "Manutenção", Pin.Version, EnergyCategory.Conventional, 100, SurchargeApplies: upkeepSurcharge, Maintenance: true, Source: "Fixture", ManifestationId: Id)]
            }
        });
    }

    private static Result<HartowanieStep> Activate(CampaignState state, HartowanieActive? existing = null) =>
        HartowanieLifecycleRules.Activate(state, state.Revision, Encounter(state).Id, A, Pin, existing);

    private static HartowanieStep Started(CampaignState state)
    {
        var result = Activate(state);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    private static CampaignState Boundary(CampaignState state, int round) => state with
    {
        Timeline = state.Timeline! with { Seconds = round * 10 },
        Encounters = [Encounter(state) with { Round = round, RoundDue = true, Turn = null, RoundTargetTime = round * 10 }]
    };

    [Fact]
    public void ActivationIsAtomicAndProtectionIsRevalidated()
    {
        var state = Ready();
        var before = JsonSerializer.Serialize(state);
        var result = Started(state);
        Assert.Equal(250m, result.Paid);
        Assert.Equal(750m, Character(result.State, A).CurrentEnergy);
        Assert.True(Encounter(result.State).Turn!.MainAvailable);
        Assert.False(Encounter(result.State).Turn!.BonusAvailable);
        Assert.Equal(2, result.Active!.NextDueRound);
        Assert.Equal(1, Assert.Single(Character(result.State, A).Resources!.ManifestationOverloads!).Accumulations);
        var protection = Assert.Single(HartowanieLifecycleRules.Protection(result.State, result.Active).Value!);
        Assert.Equal(.4m, protection.Reduction);
        Assert.Equal(.05m, protection.NullBelowHpFraction);
        Assert.Empty(HartowanieLifecycleRules.Protection(state, null).Value!);
        Assert.Equal(before, JsonSerializer.Serialize(state));
        Assert.Equal("hartowanie_already_active", Activate(result.State, result.Active).Error);
        var poor = WithActor(state, s => s with { CurrentEnergy = 200 });
        Assert.Equal("insufficient_energy", Activate(poor).Error);
        Assert.True(Encounter(poor).Turn!.BonusAvailable);
        Assert.Equal(200m, Character(poor, A).CurrentEnergy);
    }

    [Theory]
    [InlineData(0, false, 125)]
    [InlineData(4, false, 94)]
    [InlineData(5, true, 118)]
    public void FirstUpkeepOccursAtEndOfNextGlobalRoundAndDoesNotAddOverload(int rank, bool surcharge, int expected)
    {
        var activated = Started(Ready(rank, surcharge));
        var sameRound = HartowanieLifecycleRules.AtGlobalBoundary(Boundary(activated.State, 1), activated.Active!).Value!;
        Assert.Equal(0m, sameRound.Paid);
        Assert.Equal(750m, Character(sameRound.State, A).CurrentEnergy);
        var due = Boundary(sameRound.State, 2);
        var payment = HartowanieLifecycleRules.AtGlobalBoundary(due, sameRound.Active!);
        Assert.True(payment.IsSuccess, payment.Error);
        var paid = payment.Value!;
        Assert.Equal((decimal)expected, paid.Paid);
        Assert.Equal(750m - expected, Character(paid.State, A).CurrentEnergy);
        Assert.Equal(1, Assert.Single(Character(paid.State, A).Resources!.ManifestationOverloads!).Accumulations);
        Assert.Equal(3, paid.Active!.NextDueRound);
        var retry = HartowanieLifecycleRules.AtGlobalBoundary(paid.State, paid.Active!).Value!;
        Assert.Equal(0m, retry.Paid);
        Assert.Equal(Character(paid.State, A).CurrentEnergy, Character(retry.State, A).CurrentEnergy);
    }

    [Fact]
    public void InsufficientMaintenanceTerminatesWithoutDebitOrOrphanedProtection()
    {
        var active = Started(Ready());
        var poor = Boundary(WithActor(active.State, s => s with { CurrentEnergy = 90 }), 2);
        var ended = HartowanieLifecycleRules.AtGlobalBoundary(poor, active.Active!).Value!;
        Assert.Null(ended.Active);
        Assert.Equal("insufficient_energy", ended.EndReason);
        Assert.Equal(0m, ended.Paid);
        Assert.Equal(90m, Character(ended.State, A).CurrentEnergy);
        Assert.Empty(HartowanieLifecycleRules.Protection(ended.State, ended.Active).Value!);
    }

    [Fact]
    public void VoluntaryEndAndLossOfRacialAccessOrSealRemoveProtection()
    {
        var active = Started(Ready());
        Assert.False(HartowanieLifecycleRules.End(active.State, active.Active!, B).IsSuccess);
        var ended = HartowanieLifecycleRules.End(active.State, active.Active!, A).Value!;
        Assert.Null(ended.Active);
        Assert.Equal(750m, Character(ended.State, A).CurrentEnergy);
        Assert.Empty(HartowanieLifecycleRules.Protection(ended.State, ended.Active).Value!);
        var human = WithActor(active.State, s => s with { RacialIdentity = new(RacialOrigin.Human, null, null, "fixture") });
        var sealedState = active.State with { Assets = active.State.Assets! with { CapabilitySeals = [new("seal", A, Id, "fixture", 0, 0, null)] } };
        foreach (var changed in new[] { human, sealedState })
        {
            var access = HartowanieLifecycleRules.Revalidate(changed, active.Active!).Value!;
            Assert.Null(access.Active);
            Assert.Equal("hartowanie_access_lost", access.EndReason);
            Assert.Empty(HartowanieLifecycleRules.Protection(changed, active.Active).Value!);
            Assert.False(Activate(changed).IsSuccess);
        }
    }

    [Fact]
    public void RacialEvidenceAndIndividualPoliciesAreRequiredAndAssimilationIsEligible()
    {
        var state = Ready();
        var inactive = WithActor(state, s => s with
        {
            RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Divine, HybridStage.Conflict, "fixture"),
            ConventionalAscensionActive = false
        });
        Assert.False(Activate(inactive).IsSuccess);
        var unknown = WithActor(state, s => s with { RacialIdentity = null });
        Assert.False(Activate(unknown).IsSuccess);
        var ascended = WithActor(inactive, s => s with { ConventionalAscensionActive = true, AscensionUsage = new(0) });
        Assert.True(Activate(ascended).IsSuccess);
        var assimilated = WithActor(state, s => s with { RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Divine, HybridStage.Assimilation, "fixture") });
        Assert.True(Activate(assimilated).IsSuccess);
        var noPolicy = WithActor(state, s => s with { Resources = s.Resources! with { Policies = [] } });
        Assert.Equal("hartowanie_policy_unavailable", Activate(noPolicy).Error);
        var unpinned = state with { Assets = state.Assets! with { Scopes = [] } };
        Assert.Equal("manifestation_revision_pinned", Activate(unpinned).Error);
        var unverified = state with { Assets = state.Assets! with { Catalog = new(Manifestations: [Definition with { Verified = false }]) } };
        Assert.Equal("hartowanie_definition_unavailable", Activate(unverified).Error);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MissingEnergyPolicyIdsRejectActivationWithoutMutation(bool missingActivation)
    {
        var state = Ready();
        var invalid = missingActivation ? Definition with { EnergyPolicyIds = null }
            : Definition with { MaintenancePolicyIds = null };
        state = state with { Assets = state.Assets! with { Catalog = new(Manifestations: [invalid]) } };
        var before = JsonSerializer.Serialize(state);
        Assert.Equal("hartowanie_definition_unavailable", Activate(state).Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void NoParallelClockOrSilentRepricingAndMissingRoundsRequireArbitration()
    {
        var active = Started(Ready());
        Assert.False(HartowanieLifecycleRules.AtGlobalBoundary(active.State, active.Active!).IsSuccess);
        var due = Boundary(active.State, 2);
        var paused = due with { Timeline = due.Timeline! with { Seconds = 19 } };
        Assert.False(HartowanieLifecycleRules.AtGlobalBoundary(paused, active.Active!).IsSuccess);
        Assert.Equal("hartowanie_boundary_requires_arbitration", HartowanieLifecycleRules.AtGlobalBoundary(Boundary(active.State, 3), active.Active!).Error);
        var changed = WithActor(due, s => s with { Masteries = [new(MasteryId, 4, 0)] });
        Assert.Equal("hartowanie_binding_requires_arbitration", HartowanieLifecycleRules.AtGlobalBoundary(changed, active.Active!).Error);
        var unknown = WithActor(due, s => s with { RacialIdentity = null });
        Assert.Equal("hartowanie_access_requires_arbitration", HartowanieLifecycleRules.Revalidate(unknown, active.Active!).Error);
        Assert.Equal(750m, Character(due, A).CurrentEnergy);
        var extra = active.State with { Encounters = [Encounter(active.State) with { Turn = Encounter(active.State).Turn! with { Extra = true } }] };
        Assert.False(HartowanieLifecycleRules.AtGlobalBoundary(extra, active.Active!).IsSuccess);
    }
}
