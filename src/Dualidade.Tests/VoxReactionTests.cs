using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class VoxReactionTests
{
    private static readonly Guid A = CombatEngineTests.A, B = CombatEngineTests.B;
    private static ManifestationDefinition Definition() => new("fixture-reactive", "v1", "Vox reativo fictício", "Fixture", "Fixture",
        ManifestationCategory.Vox, new(EntityKind.Character), new([], MasteryId: "vox", Eligible: true),
        new(ActivationKind.Active, ActionCost: "reaction", Trigger: "incoming-attack", Recitation: "Fixture"), new(), new(), [], "Fixture", true,
        Visibility: AssetVisibility.Campaign, VoxGrade: 1);

    private static CampaignState Fixture(bool known = true, decimal energy = 1000, ManifestationDefinition? definition = null)
    {
        var d = definition ?? Definition();
        var sheet = CombatEngineTests.Sheet() with
        {
            CurrentEnergy = energy,
            RacialIdentity = new(RacialOrigin.Human, RacialEnergyNature.Human, null, "fixture"),
            VoxKnowledge = new(known ? [new(d.Id, d.Version)] : [])
        };
        var state = new CampaignState(Guid.NewGuid(), "Fixture", 7, [],
            [new(A, "A", "", "", "", true, null, Sheet: CombatEngineTests.Sheet()), new(B, "B", "", "", "", true, null, Sheet: sheet)],
            [], [], [], [], [], [], [], Timeline: new());
        state = Apply(state, new(AssetAction.ImportCatalog, Reason: "Fixture", Catalog: new(Manifestations: [d])));
        var created = CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.Create, Name: "Duelo", Reason: "Fixture",
            Profiles: [CombatEngineTests.Profile(A), CombatEngineTests.Profile(B, x: 1) with { ReactionCapacity = 2 }]), "fixture-seed");
        Assert.True(created.IsSuccess, created.Error);
        state = CombatEngineTests.Do(created.Value!, new(CombatAction.Start, PhysicalRolls: [new(20, 20), new(20, 1)]));
        return CombatEngineTests.Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
    }

    private static CampaignState Apply(CampaignState state, AssetChange change)
    {
        var result = AssetEngine.Apply(state, Guid.NewGuid(), change);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    private static AssetChange Cast(CampaignState state, decimal? elapsed = null, decimal? window = null, bool? correct = null) => new(AssetAction.CastReactiveVox,
        Id: "reaction", Reason: "Fixture", CharacterId: B, DefinitionId: Definition().Id, DefinitionVersion: "v1", Targets: [B],
        ScopeId: CombatEngineTests.Encounter(state).ScopeId, VoxReaction: new(CombatEngineTests.Encounter(state).Pending!.Plan.Id, elapsed, window, correct));

    private static void Reject(CampaignState state, AssetChange change, string error)
    {
        var before = JsonSerializer.Serialize(state);
        var result = AssetEngine.Apply(state, Guid.NewGuid(), change);
        Assert.Equal(error, result.Error);
        Assert.Null(result.Value);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    private static int Used(CampaignState s) => CombatEngineTests.Encounter(s).Participants.Single(p => p.Profile.CharacterId == B).ReactionsUsed;

    [Fact]
    public void DeclaredEventReactsWithoutAnAttackAndNeverInsideOne()
    {
        var falling = Definition() with { Activation = Definition().Activation with { Trigger = VoxInstantRules.DeclaredEvent } };
        var pending = Fixture(definition: falling);
        var cast = Cast(pending) with { VoxReaction = new("Queda da torre") };
        Reject(pending, cast, "reaction_window_unavailable");
        var free = CombatEngineTests.Do(pending, new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 2)]));
        var next = Apply(free, cast);
        Assert.Equal((1, 900m), (Used(next), CombatEngineTests.Character(next, B).CurrentEnergy!.Value));
        Assert.Null(CombatEngineTests.Encounter(next).Pending);
        Assert.Single(next.Assets!.Instances!, i => i.VoxReaction?.WindowId == "Queda da torre");
        var tired = free with { Encounters = [CombatEngineTests.Encounter(free) with { Participants = [.. CombatEngineTests.Encounter(free).Participants.Select(p => p with { ReactionsUsed = 2 })] }] };
        Reject(tired, cast, "combat_reaction_unavailable");
        // O gatilho de ataque continua exigindo o ataque.
        var attackOnly = CombatEngineTests.Do(Fixture(), new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 2)]));
        Reject(attackOnly, cast with { ScopeId = CombatEngineTests.Encounter(attackOnly).ScopeId }, "reaction_window_unavailable");
    }

    [Fact]
    public void R011_EightSecondRecitationCannotCompleteInThreeSecondWindow()
    {
        var state = Fixture(known: false);
        var next = Apply(state, Cast(state, 8m, 3m, true));
        Assert.Empty(next.Assets!.Instances ?? []);
        Assert.Equal(CombatEngineTests.Character(state, B).CurrentEnergy, CombatEngineTests.Character(next, B).CurrentEnergy);
        Assert.Equal(1, Used(next));
        Assert.Contains(next.Assets.History!, h => h.Action == "VoxReactionFailed" && h.Reason.Contains("vox_reaction_window_exceeded"));
    }

    [Fact]
    public void KnownReactionPaysOnceAndLeavesTheAttackPendingWithoutSpendingTheAttackersAction()
    {
        var s = Fixture(); var before = JsonSerializer.Serialize(s); var change = Cast(s);
        var next = Apply(s, change);
        var e = CombatEngineTests.Encounter(next);
        Assert.Equal(before, JsonSerializer.Serialize(s));
        Assert.Equal(900m, CombatEngineTests.Character(next, B).CurrentEnergy);
        Assert.Equal(1, Used(next));
        Assert.True(e.Pending!.VoxReactionUsed);
        Assert.Equal(CombatEngineTests.Encounter(s).Pending!.Plan, e.Pending.Plan);
        Assert.Equal(CombatEngineTests.Encounter(s).Turn, e.Turn);
        Assert.Equal(CombatEngineTests.Encounter(s).RandomCursor, e.RandomCursor);
        Assert.Equal(change.VoxReaction, Assert.Single(next.Assets!.Instances!).VoxReaction);
        Reject(next, change with { Id = "second" }, "reaction_window_unavailable");
        Assert.Equal("combat_reaction_unavailable", CombatEngine.Validate(next, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Dodge)).Error);
        next = CombatEngineTests.Do(next, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.None, PhysicalRolls: [new(20, 1)]));
        Assert.Null(CombatEngineTests.Encounter(next).Pending);
        Assert.Equal(1, Used(next));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RecitationThatFitsUsesKnownAmplificationOnlyWhenLearned(bool known)
    {
        var s = Fixture(known);
        if (!known) Reject(s, Cast(s), "vox_recitation_required");
        var next = Apply(s, Cast(s, 2m, 2m, true));
        var trace = Assert.Single(next.Assets!.Instances!).Recitation!;
        Assert.Equal(known, trace.Known);
        Assert.Equal(known, trace.Amplified);
        Assert.Equal(known ? 1.5m : 1m, trace.MagnitudeMultiplier);
        Assert.Equal(2m, trace.ElapsedSeconds);
        Assert.Equal(1, Used(next));
        Assert.Equal(900m, CombatEngineTests.Character(next, B).CurrentEnergy);
    }

    [Theory]
    [InlineData(true, 1000, "vox_reaction_window_exceeded")]
    [InlineData(false, 1000, "vox_reaction_incorrect")]
    [InlineData(true, 1, "insufficient_energy")]
    public void FailedRecitationConsumesOnlyReaction(bool correct, int energy, string reason)
    {
        var s = Fixture(energy: energy);
        var next = Apply(s, Cast(s, energy == 1 || !correct ? 1m : 3m, 2m, correct));
        Assert.Empty(next.Assets!.Instances ?? []);
        Assert.Equal((decimal)energy, CombatEngineTests.Character(next, B).CurrentEnergy);
        Assert.Equal(1, Used(next));
        Assert.True(CombatEngineTests.Encounter(next).Pending!.VoxReactionUsed);
        Assert.Contains(next.Assets.History!, h => h.Action == "VoxReactionFailed" && h.Reason.Contains(reason));
    }

    [Fact]
    public void StaleWindowWrongActorAndInvalidTimingCannotSpendReaction()
    {
        var s = Fixture(); var change = Cast(s);
        Reject(s, change with { VoxReaction = new("stale") }, "reaction_window_unavailable");
        Reject(s, change with { CharacterId = A }, "reaction_window_unavailable");
        Reject(s, Cast(s, 1m, 11m, true), "invalid_vox_reaction_timing");
        Reject(s, Cast(s, 1m), "invalid_vox_reaction_timing");
        Reject(s, change with { VoxUseMasterBonus = true }, "invalid_asset_command");
        Reject(s, change with { Action = AssetAction.CastKnownVox }, "invalid_vox_reaction_command");
        Reject(s with { Table = new(Paused: true) }, change, "session_paused");
        Assert.Equal(0, Used(s));
    }

    [Fact]
    public void InstantInsufficientEnergyAndRestrictedSpeechOrWrongTriggerRejectAtomically()
    {
        var s = Fixture(energy: 1);
        Reject(s, Cast(s), "insufficient_energy");
        s = Fixture();
        s = CombatEngineTests.Do(s, new(CombatAction.AddCondition, TargetId: B,
            Condition: new("fixture-silence", "fixture-silence", "Fixture", Restrictions: ActionRestriction.Speech)));
        Reject(s, Cast(s, 1m, 2m, true), "combat_reaction_unavailable");
        var d = Definition(); s = Fixture(definition: d with { Activation = d.Activation with { Trigger = "other" } });
        Reject(s, Cast(s), "vox_reaction_requires_adapter");
    }

    [Fact]
    public void ManualEffectsMustBeAcknowledgedBeforeAttackResolution()
    {
        var d = Definition() with { Effects = [new(0, EffectOperation.Manual, "always", "Fixture")] };
        var s = Fixture(definition: d); var next = Apply(s, Cast(s));
        Assert.Equal("vox_reaction_effects_pending", CombatEngine.Validate(next, new(CombatAction.React, ActorId: B)).Error);
        next = Apply(next, new(AssetAction.ApplyManifestationEffect, Id: "reaction", Reason: "Fixture", EffectOrder: 0, ManualAcknowledgement: true));
        Assert.True(CombatEngine.Validate(next, new(CombatAction.React, ActorId: B)).IsSuccess);
    }

    private static ManifestationDefinition HealingDefinition() => Definition() with
    {
        Effects = [new(0, EffectOperation.Heal, "always", "Fixture cura reativa", VoxDice: new(2, 10))]
    };

    private static CampaignState WoundedReaction(bool known = true, HealingRestriction restriction = HealingRestriction.None)
    {
        var state = Fixture(known, definition: HealingDefinition());
        var wound = HealthRules.Damage(CombatEngineTests.Character(state, B),
            new(HealthAction.Damage, 20, Origin: "Fixture", Restrictions: restriction), "reactive-wound", 0);
        Assert.True(wound.IsSuccess, wound.Error);
        return state with { Characters = state.Characters.Select(c => c.Id == B ? c with { Sheet = wound.Value! } : c).ToList() };
    }

    private static AssetChange Heal(params int[] rolls) => new(AssetAction.ApplyManifestationEffect,
        Id: "reaction", Reason: "Fixture", CharacterId: B, EffectOrder: 0, HealingParcelIds: ["reactive-wound"],
        ManualAcknowledgement: true, VoxRolls: rolls);

    [Theory]
    [InlineData(true, false, 2)]
    [InlineData(true, true, 3)]
    [InlineData(false, true, 2)]
    public void NumericSelfHealingResolvesBeforeAttackWithOnePaymentAndReaction(bool known, bool recite, int expected)
    {
        var state = WoundedReaction(known);
        var hp = CombatEngineTests.Character(state, B).CurrentHp;
        var e = CombatEngineTests.Encounter(state);
        var next = Apply(state, recite ? Cast(state, 2m, 2m, true) : Cast(state));
        Assert.Equal("vox_reaction_effects_pending", CombatEngine.Validate(next, new(CombatAction.React, ActorId: B)).Error);
        next = Apply(next, Heal(10, 10));
        var receipt = Assert.Single(next.Assets!.Instances!).VoxHealingResult!;
        Assert.Equal((decimal)expected, receipt.Magnitude);
        Assert.Equal((decimal)expected, receipt.HpRestored);
        Assert.Equal(hp + expected, CombatEngineTests.Character(next, B).CurrentHp);
        Assert.Equal(900m, CombatEngineTests.Character(next, B).CurrentEnergy);
        Assert.Equal(1, Used(next));
        Assert.Equal(e.Turn, CombatEngineTests.Encounter(next).Turn);
        Assert.Equal(e.Pending!.Plan, CombatEngineTests.Encounter(next).Pending!.Plan);
        Assert.Equal(e.RandomCursor, CombatEngineTests.Encounter(next).RandomCursor);
        Reject(next, Heal(10, 10), "manifestation_effect_order");
        Assert.True(CombatEngine.Validate(next, new(CombatAction.React, ActorId: B)).IsSuccess);
        Assert.Equal("combat_reaction_unavailable", CombatEngine.Validate(next, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.Dodge)).Error);
        next = CombatEngineTests.Do(next, new(CombatAction.React, ActorId: B, Defense: DefenseChoice.None, PhysicalRolls: [new(20, 1)]));
        Assert.Null(CombatEngineTests.Encounter(next).Pending);
        Assert.Equal(1, Used(next));
        Assert.Equal(hp + expected, CombatEngineTests.Character(next, B).CurrentHp);
    }

    [Fact]
    public void NumericReactionRejectsOtherTargetsInvalidFacesAndPausedOrStaleWindow()
    {
        var state = WoundedReaction();
        Reject(state, Cast(state) with { Targets = [A] }, "vox_reaction_self_healing_required");
        Reject(state, Cast(state) with { Targets = [A, B] }, "vox_reaction_self_healing_required");
        var next = Apply(state, Cast(state));
        Reject(next, Heal(11, 10), "invalid_vox_healing_resolution");
        Reject(next, Heal(10, 10) with { CharacterId = A }, "invalid_vox_healing_resolution");
        Reject(next with { Table = new(Paused: true) }, Heal(10, 10), "vox_healing_window_closed");
        var encounter = CombatEngineTests.Encounter(next);
        Reject(next with { Encounters = [encounter with { Pending = null }] }, Heal(10, 10), "vox_healing_window_closed");
        var assets = next.Assets!;
        var instance = Assert.Single(assets.Instances!);
        Reject(next with { Assets = assets with { Instances = [instance, instance with { Id = "other" }] } },
            Heal(10, 10), "vox_healing_window_closed");
        Assert.Equal(900m, CombatEngineTests.Character(next, B).CurrentEnergy);
    }

    [Fact]
    public void CancellingIncomingAttackClosesUnresolvedHealingWithoutRefund()
    {
        var state = WoundedReaction();
        var hp = CombatEngineTests.Character(state, B).CurrentHp;
        var cast = Apply(state, Cast(state));
        var next = CombatEngineTests.Do(cast, new(CombatAction.CancelPending));
        Assert.Null(CombatEngineTests.Encounter(next).Pending);
        Assert.Equal(InstanceStatus.Ended, Assert.Single(next.Assets!.Instances!).Status);
        Assert.Equal(hp, CombatEngineTests.Character(next, B).CurrentHp);
        Assert.Equal(900m, CombatEngineTests.Character(next, B).CurrentEnergy);
        Assert.Equal(1, Used(next));
        Assert.True(TableRules.SafeBoundary(next));
        Reject(next, Heal(10, 10), "manifestation_unavailable");
    }

    [Fact]
    public void NumericReactionPreservesHealingRestrictionsAndRejectsUnsupportedArea()
    {
        var state = WoundedReaction(restriction: HealingRestriction.NoCure);
        var cast = Apply(state, Cast(state));
        Reject(cast, Heal(10, 10), "healing_restricted");
        var d = HealingDefinition();
        Assert.True(VoxInstantRules.SupportedReaction(d));
        Assert.False(VoxInstantRules.Supported(d));
        Assert.False(VoxInstantRules.SupportedReaction(d with { Targeting = d.Targeting with { Area = "gm-selected" } }));
        Assert.False(VoxInstantRules.SupportedReaction(d with { Effects = [.. d.Effects, new(1, EffectOperation.Manual, "always", "Fixture")] }));
    }
}
