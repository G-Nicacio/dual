using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class VoxInstantTests
{
    private static readonly Guid A = CombatEngineTests.A, B = CombatEngineTests.B;
    private static ManifestationDefinition Definition(int grade = 1, string id = "fixture-vox") => new(id, "v1", "Fixture Vox", "Fixture", "Fixture",
        ManifestationCategory.Vox, new(EntityKind.Character), new([], MasteryId: "vox", Eligible: true),
        new(ActivationKind.Active, ActionCost: "main", Recitation: "Fixture"), new(), new(), [], "Fixture", true,
        Visibility: AssetVisibility.Campaign, VoxGrade: grade);
    private static SheetState Sheet(ManifestationDefinition d, decimal energy = 1000, bool known = true) => CombatEngineTests.Sheet() with
    {
        CurrentEnergy = energy,
        RacialIdentity = new(RacialOrigin.Human, RacialEnergyNature.Human, null, "fixture"),
        VoxKnowledge = new(known ? [new(d.Id, d.Version)] : [])
    };
    private static CampaignState Fixture(ManifestationDefinition d, SheetState? sheet = null, bool combat = false)
    {
        var state = new CampaignState(Guid.NewGuid(), "Fixture", 7, [],
            [new(A, "A", "", "", "", true, null, Sheet: sheet ?? Sheet(d)), new(B, "B", "", "", "", true, null, Sheet: CombatEngineTests.Sheet())],
            [], [], [], [], [], [], [], Timeline: new());
        state = Apply(state, new(AssetAction.ImportCatalog, Reason: "Fixture", Catalog: new(Manifestations: [d])));
        if (!combat) return Apply(state, new(AssetAction.StartScope, Id: "scope", Reason: "Fixture"));
        var created = CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.Create, Name: "Duelo", Reason: "Fixture",
            Profiles: [CombatEngineTests.Profile(A), CombatEngineTests.Profile(B, x: 1)]), "fixture-seed");
        Assert.True(created.IsSuccess, created.Error);
        return CombatEngineTests.Do(created.Value!, new(CombatAction.Start, PhysicalRolls: [new(20, 20), new(20, 1)]));
    }
    private static CampaignState Apply(CampaignState state, AssetChange change)
    {
        var result = AssetEngine.Apply(state, Guid.NewGuid(), change);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }
    private static AssetChange Cast(CampaignState state, ManifestationDefinition d, string id = "cast") => new(AssetAction.CastKnownVox,
        Id: id, Reason: "Fixture", CharacterId: A, DefinitionId: d.Id, DefinitionVersion: d.Version,
        Targets: [B], ScopeId: state.Assets!.Scopes!.Single(s => s.End is null).Id);
    private static void Reject(CampaignState state, AssetChange change, string error)
    {
        var snapshot = JsonSerializer.Serialize(state);
        var result = AssetEngine.Apply(state, Guid.NewGuid(), change);
        Assert.Equal(error, result.Error);
        Assert.Null(result.Value);
        Assert.Equal(snapshot, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void KnownCastUsesOnePaymentAndPerManifestationOverloadWithoutLearningIntelligenceGate()
    {
        var d = Definition(); var state = Fixture(d);
        var snapshot = JsonSerializer.Serialize(state);
        var command = Guid.NewGuid();
        var result = AssetEngine.Apply(state, command, Cast(state, d));
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(snapshot, JsonSerializer.Serialize(state));
        Assert.Equal(JsonSerializer.Serialize(result.Value), JsonSerializer.Serialize(AssetEngine.Apply(state, command, Cast(state, d)).Value));
        var next = result.Value!;
        Assert.Equal(900m, CombatEngineTests.Character(next, A).CurrentEnergy);
        var instance = Assert.Single(next.Assets!.Instances!);
        Assert.Equal(100m, instance.OwnCostPaid);
        Assert.Equal(command, instance.ActivationTrace!.CommandId);
        Assert.Equal(EnergyCategory.Vox, Assert.Single(instance.ActivationTrace.PaymentPolicies).Category);
        Assert.Equal(1, Assert.Single(CombatEngineTests.Character(next, A).Resources!.ManifestationOverloads!).Accumulations);
        Reject(next, Cast(next, d), "manifestation_unavailable");
        next = Apply(next, Cast(next, d, "second"));
        Assert.Equal(775m, CombatEngineTests.Character(next, A).CurrentEnergy);
        Assert.Equal(2, Assert.Single(CombatEngineTests.Character(next, A).Resources!.ManifestationOverloads!).Accumulations);
    }

    [Fact]
    public void TrickDoesNotDebitOrAccumulateOverload()
    {
        var d = Definition(0); var state = Fixture(d, Sheet(d, 0));
        var next = Apply(state, Cast(state, d));
        Assert.Equal(0m, CombatEngineTests.Character(next, A).CurrentEnergy);
        Assert.Empty(CombatEngineTests.Character(next, A).Resources!.ManifestationOverloads ?? []);
        Assert.Equal(0m, Assert.Single(next.Assets!.Instances!).OwnCostPaid);
    }

    [Fact]
    public void CombatCastSpendsMainAndPaymentTogetherWithoutDice()
    {
        var d = Definition(); var state = Fixture(d, combat: true);
        var next = Apply(state, Cast(state, d));
        Assert.False(CombatEngineTests.Encounter(next).Turn!.MainAvailable);
        Assert.True(CombatEngineTests.Encounter(next).Turn!.BonusAvailable);
        Assert.Equal(CombatEngineTests.Encounter(state).RandomCursor, CombatEngineTests.Encounter(next).RandomCursor);
        Assert.Equal(900m, CombatEngineTests.Character(next, A).CurrentEnergy);
        Reject(next, Cast(next, d, "second"), "combat_action_unavailable");
        var poor = Fixture(d, Sheet(d, 1), combat: true);
        Reject(poor, Cast(poor, d), "insufficient_energy");
        Assert.True(CombatEngineTests.Encounter(poor).Turn!.MainAvailable);
    }

    [Fact]
    public void UnknownAndIncompatibleAndGenericRoutesCannotCast()
    {
        var d = Definition(); var unknown = Fixture(d, Sheet(d, known: false));
        Reject(unknown, Cast(unknown, d), "vox_recitation_required");
        var incompatible = Fixture(d, Sheet(d) with { RacialIdentity = new(RacialOrigin.PureDemon, RacialEnergyNature.Demonic, null, "fixture") });
        Reject(incompatible, Cast(incompatible, d), "vox_racial_access_unavailable");
        var state = Fixture(d);
        Reject(state, Cast(state, d) with { Action = AssetAction.RecordManifestation }, "vox_executor_pending");
        Reject(state, Cast(state, d) with { Amount = 0.01m }, "invalid_vox_cast_command");
    }

    [Fact]
    public void NoBypassOfFlowLimitOrExplicitPolicyRestrictions()
    {
        var d = Definition(9); var state = Fixture(d);
        Reject(state, Cast(state, d), "energy_limit_exceeded");
        var custom = Definition() with { EnergyPolicyIds = ["custom"] };
        var sheet = Sheet(custom);
        var policy = new EnergyPolicy("custom", "Fixture", "v1", EnergyCategory.Vox, 50, Source: "Fixture", ManifestationId: custom.Id);
        sheet = sheet with { Resources = sheet.Resources! with { Policies = [policy] } };
        state = Fixture(custom, sheet);
        Assert.Equal(950m, CombatEngineTests.Character(Apply(state, Cast(state, custom)), A).CurrentEnergy);
        state = Fixture(custom, sheet with { Resources = sheet.Resources! with { Policies = [policy with { ControlOverride = 1 }] } });
        Reject(state, Cast(state, custom), "invalid_vox_energy_policy");
    }

    [Fact]
    public void NumericEffectsAndUnspecifiedActionsWaitForTheirAdapter()
    {
        foreach (var d in new[] { Definition() with { Activation = new(ActivationKind.Active) },
            Definition() with { Effects = [new(0, EffectOperation.Damage, "always", "Fixture", 5)] },
            Definition() with { MaintenancePolicyIds = ["upkeep"] } })
        {
            var state = Fixture(d);
            Reject(state, Cast(state, d), "vox_cast_requires_adapter");
        }
    }

    private static AssetChange Begin(CampaignState state, ManifestationDefinition d, string id = "recitation") =>
        Cast(state, d, id) with { Action = AssetAction.BeginVoxRecitation };
    private static AssetChange Resolve(decimal seconds, bool correct = true) => new(AssetAction.ResolveVoxRecitation,
        Id: "recitation", Reason: "Fixture", CharacterId: A, Amount: seconds, ManualAcknowledgement: correct);
    private static CampaignState NextRound(CampaignState state)
    {
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: A));
        return CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: B));
    }

    [Fact]
    public void RecitedKnownVoxReservesThreeActionsForTwentyThreeSecondsAndPaysOnlyOnCompletion()
    {
        var d = Definition(); var original = Fixture(d, combat: true);
        var state = Apply(original, Begin(original, d));
        Assert.True(CombatEngineTests.Encounter(original).Turn!.MainAvailable);
        Assert.False(CombatEngineTests.Encounter(state).Turn!.MainAvailable);
        Assert.True(CombatEngineTests.Encounter(state).Turn!.BonusAvailable);
        Assert.Equal(1000m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Assert.Empty(state.Assets!.Instances ?? []);
        Reject(state, Resolve(23), "vox_recitation_rounds_insufficient");
        state = NextRound(state);
        Assert.Equal(2, Assert.Single(state.Assets!.Recitations!).CommittedActions);
        Assert.False(CombatEngineTests.Encounter(state).Turn!.MainAvailable);
        Reject(state, Resolve(23), "vox_recitation_rounds_insufficient");
        state = NextRound(state);
        Assert.Equal(3, Assert.Single(state.Assets!.Recitations!).CommittedActions);
        Assert.False(CombatEngineTests.Encounter(state).Turn!.MainAvailable);
        var balance = CombatEngineTests.Character(state, A).CurrentEnergy;
        var next = Apply(state, Resolve(23));
        Assert.Empty(next.Assets!.Recitations!);
        Assert.Equal(balance - 100, CombatEngineTests.Character(next, A).CurrentEnergy);
        var trace = Assert.Single(next.Assets.Instances!).Recitation!;
        Assert.Equal(23m, trace.ElapsedSeconds);
        Assert.Equal(3, trace.CommittedActions);
        Assert.True(trace.Known);
        Assert.True(trace.Amplified);
        Assert.Equal(1.5m, trace.MagnitudeMultiplier);
        Assert.Equal(3m, trace.AccuracyBonus);
        Reject(next, Resolve(23), "vox_recitation_unavailable");
    }

    [Fact]
    public void UnknownVoxRecitesWithoutLearningGateOrAmplification()
    {
        var d = Definition(2); var state = Fixture(d, Sheet(d, known: false), combat: true);
        state = Apply(state, Begin(state, d));
        var next = Apply(state, Resolve(8));
        var trace = Assert.Single(next.Assets!.Instances!).Recitation!;
        Assert.False(trace.Known);
        Assert.False(trace.Amplified);
        Assert.Equal(1m, trace.MagnitudeMultiplier);
        Assert.Equal(820m, CombatEngineTests.Character(next, A).CurrentEnergy);
        Assert.Empty(CombatEngineTests.Character(next, A).VoxKnowledge!.Learned);
    }

    [Fact]
    public void RecitedTrickIsFreeAndHasNoAmplification()
    {
        var d = Definition(0); var state = Fixture(d, Sheet(d, 0), combat: true);
        state = Apply(state, Begin(state, d));
        var next = Apply(state, Resolve(1));
        Assert.Equal(0m, CombatEngineTests.Character(next, A).CurrentEnergy);
        Assert.Empty(CombatEngineTests.Character(next, A).Resources!.ManifestationOverloads ?? []);
        Assert.False(Assert.Single(next.Assets!.Instances!).Recitation!.Amplified);
    }

    [Fact]
    public void WrongRecitationAndVoluntaryCancellationLoseActionWithoutPaymentOrRescue()
    {
        var d = Definition(); var state = Fixture(d, combat: true);
        state = Apply(state, Begin(state, d));
        foreach (var change in new[] { Resolve(2, false), new AssetChange(AssetAction.CancelVoxRecitation, Id: "recitation", Reason: "Fixture", CharacterId: A) })
        {
            var next = Apply(state, change);
            Assert.Empty(next.Assets!.Recitations!);
            Assert.Empty(next.Assets.Instances ?? []);
            Assert.Equal(1000m, CombatEngineTests.Character(next, A).CurrentEnergy);
            Assert.False(CombatEngineTests.Encounter(next).Turn!.MainAvailable);
            Reject(next, Cast(next, d, "rescue"), "combat_action_unavailable");
            Reject(next, Resolve(2), "vox_recitation_unavailable");
        }
    }

    [Fact]
    public void LossOfSpeechInterruptsAndCannotResumeTheOldAttempt()
    {
        var d = Definition(); var state = Fixture(d, combat: true);
        state = Apply(state, Begin(state, d));
        state = CombatEngineTests.Do(state, new(CombatAction.AddCondition, TargetId: A,
            Condition: new("silence", "silenced", "Fixture", Remaining: 3)));
        Assert.Empty(state.Assets!.Recitations!);
        Assert.Equal(1000m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Assert.False(CombatEngineTests.Encounter(state).Turn!.MainAvailable);
        state = CombatEngineTests.Do(state, new(CombatAction.RemoveCondition, TargetId: A, ConditionId: "silence"));
        Reject(state, Resolve(1), "vox_recitation_unavailable");
    }

    [Fact]
    public void ExtraTurnDoesNotAdvanceRecitationOrAuthorizeSimultaneousVox()
    {
        var d = Definition(); var state = Fixture(d, combat: true);
        state = Apply(state, Begin(state, d));
        Reject(state, Cast(state, d, "other"), "vox_recitation_in_progress");
        state = CombatEngineTests.Do(state, new(CombatAction.ExtraTurn, TargetId: A));
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: A));
        Assert.True(CombatEngineTests.Encounter(state).Turn!.Extra);
        Assert.Equal(1, Assert.Single(state.Assets!.Recitations!).CommittedActions);
        Reject(state, Resolve(5), "vox_recitation_requires_normal_turn");
        Reject(state, Cast(state, d, "other"), "vox_recitation_in_progress");
    }

    [Fact]
    public void PaymentFailureClosesRecitationAndDoesNotRefundMain()
    {
        var d = Definition(); var state = Fixture(d, Sheet(d, 1), combat: true);
        state = Apply(state, Begin(state, d));
        var next = Apply(state, Resolve(5));
        Assert.Empty(next.Assets!.Recitations!);
        Assert.Empty(next.Assets.Instances ?? []);
        Assert.Equal(1m, CombatEngineTests.Character(next, A).CurrentEnergy);
        Assert.False(CombatEngineTests.Encounter(next).Turn!.MainAvailable);
        Assert.Equal("VoxRecitationPaymentFailed", next.Assets.History!.Last().Action);
    }

    [Fact]
    public void EndOfEncounterAndRacialLossDiscardRecitationWithoutRestoringIt()
    {
        var d = Definition(); var state = Fixture(d, combat: true);
        state = Apply(state, Begin(state, d));
        var incompatible = state with
        {
            Characters = state.Characters.Select(c => c.Id == A ? c with
            {
                Sheet = c.Sheet! with { RacialIdentity = new(RacialOrigin.PureDemon, RacialEnergyNature.Demonic, null, "fixture") }
            } : c).ToList()
        };
        Assert.Empty(VoxRecitationRules.InterruptInvalid(incompatible, Guid.NewGuid()).Assets!.Recitations!);
        var ended = CombatEngineTests.Do(state, new(CombatAction.End));
        Assert.Empty(ended.Assets!.Recitations!);
        Assert.Empty(ended.Assets.Instances ?? []);
    }
}
