using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Infrastructure;
using Dualidade.Rules;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Dualidade.Tests;

[Collection("PostgreSQL")]
public sealed partial class TechniqueOriginTests
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid();
    private sealed class Codec : IInviteCodec { public string Protect(string code) => code; public string Unprotect(string code) => code; }

    private static ManifestationDefinition Definition(string id, ManifestationCategory category, ManifestationOrigin origin) =>
        new(id, "1", id, "Fixture", "Fixture", category, origin, new([], Eligible: true, Known: true),
            new(ActivationKind.Active), new(), new(), [], "synthetic", Verified: true);

    private static ManifestationDefinition Innate(string id = "innate") =>
        Definition(id, ManifestationCategory.Innate, new(EntityKind.Character, TechniqueId: "own"));
    private static ManifestationDefinition RelicDefinition(string id = "relic-use") =>
        Definition(id, ManifestationCategory.Relic, new(EntityKind.Relic, TechniqueId: "tech-one", RelicId: "one"));
    private static AssetChange Import(params ManifestationDefinition[] definitions) =>
        new(AssetAction.ImportCatalog, Catalog: new(Manifestations: definitions), Reason: "Fixture");
    private static AssetChange Use(string id, string definition, Guid actor, string? bond = null) =>
        new(AssetAction.RecordManifestation, Id: id, DefinitionId: definition, CharacterId: actor,
            BondId: bond, ScopeId: "scope", Reason: "Fixture");

    private static IEnumerable<AssetChange> Setup(Guid bearer)
    {
        yield return new(AssetAction.SaveSoul, Soul: new("own-soul", "Own", bearer));
        yield return new(AssetAction.SaveTechnique, Technique: new("own", "Own", "Fixture", "", ""));
        yield return new(AssetAction.AssignTechnique, TechniqueId: "own", SoulId: "own-soul");
        foreach (var id in new[] { "one", "two" })
        {
            yield return new(AssetAction.SaveSoul, Soul: new("soul-" + id, id));
            yield return new(AssetAction.SaveTechnique, Technique: new("tech-" + id, id, "Fixture", "", ""));
            yield return new(AssetAction.AssignTechnique, TechniqueId: "tech-" + id, SoulId: "soul-" + id);
            yield return new(AssetAction.SaveRelic, Relic: new(id, id, "soul-" + id, "", "", "", "Forma", 100, 100));
        }
        yield return new(AssetAction.BindRelic, Id: "bond", RelicId: "one", CharacterId: bearer, Consent: true);
    }

    private static CampaignState Apply(CampaignState state, AssetChange change)
    {
        var result = AssetEngine.Apply(state, Guid.NewGuid(), change with { Reason = "Fixture" });
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    private static CampaignState Fixture()
    {
        var state = new CampaignState(Guid.NewGuid(), "Fixture", 0, [],
            [new(A, "A", "", "", "", false, null, Sheet: SheetRules.Create()), new(B, "B", "", "", "", false, null, Sheet: SheetRules.Create())],
            [], [], [], [], [], [], [], Timeline: new(), Assets: new());
        foreach (var command in Setup(A)) state = Apply(state, command);
        return state;
    }

    private static CampaignState ReleaseFixture(string action = "movement", decimal energy = 1000,
        bool known = true, bool payment = true, string[]? maintenance = null, ManifestationDuration? duration = null,
        EnergyPolicy? upkeep = null, ManifestationDefinition[]? extra = null, StructuredEffect[]? effects = null)
    {
        var state = Fixture();
        var caster = CombatEngineTests.Sheet();
        caster = caster with
        {
            CurrentEnergy = energy,
            Resources = caster.Resources! with
            {
                Policies = [new("release-pay", "Fixture", "1", EnergyCategory.Relic, 20, SurchargeApplies: false, IgnoreLimit: true, Source: "Fixture"), .. (upkeep is null ? Array.Empty<EnergyPolicy>() : new[] { upkeep! })]
            }
        };
        state = state with
        {
            Characters = state.Characters.Select(c => c with { Sheet = c.Id == A ? caster : CombatEngineTests.Sheet() }).ToList()
        };
        var release = RelicDefinition("release") with
        {
            Category = ManifestationCategory.Release,
            Access = new([], Eligible: true, Known: known),
            Activation = new(ActivationKind.Active, ActionCost: action),
            Duration = duration ?? new(Unit: "manual"),
            EnergyPolicyIds = payment ? ["release-pay"] : [],
            MaintenancePolicyIds = maintenance,
            Effects = effects ?? []
        };
        state = Apply(state, Import([release, .. extra ?? []]));
        var created = CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.Create, Name: "Fixture", Reason: "Fixture",
            Profiles: [CombatEngineTests.Profile(A), CombatEngineTests.Profile(B, x: 1)]), "fixture-seed");
        Assert.True(created.IsSuccess, created.Error);
        return CombatEngineTests.Do(created.Value!, new(CombatAction.Start, PhysicalRolls: A.CompareTo(B) < 0 ? [new(20, 20), new(20, 1)] : [new(20, 1), new(20, 20)]));
    }

    private static AssetChange ReleaseUse(CampaignState state) => Use("release-instance", "release", A, "bond") with
    {
        ScopeId = CombatEngineTests.Encounter(state).ScopeId
    };

    private static Result<ManifestationLifecycleCandidate> PrepareRelease(CampaignState state, AssetChange? change = null, long? revision = null) =>
        RelicReleaseRules.Prepare(state, revision ?? state.Revision, Guid.NewGuid(), CombatEngineTests.Encounter(state).Id, change ?? ReleaseUse(state));

    private static void RejectedRelease(CampaignState state, string error, AssetChange? change = null, long? revision = null)
    {
        var before = JsonSerializer.Serialize(state);
        var result = PrepareRelease(state, change, revision);
        Assert.Equal(error, result.Error);
        Assert.Null(result.Value);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void ReleaseCandidateSpendsPinnedActionAndOwnEnergyWithoutMutatingOriginal()
    {
        var state = ReleaseFixture();
        var originalEncounter = CombatEngineTests.Encounter(state);
        var before = JsonSerializer.Serialize(state);
        var result = PrepareRelease(state);
        Assert.True(result.IsSuccess, result.Error);
        var next = result.Value!.State;
        var turn = CombatEngineTests.Encounter(next).Turn!;
        Assert.True(turn.MainAvailable);
        Assert.True(turn.BonusAvailable);
        Assert.Equal(CombatMovement.Maximum(state, originalEncounter, A), turn.MovementSpent);
        Assert.Equal(980m, CombatEngineTests.Character(next, A).CurrentEnergy);
        Assert.True(Assert.Single(next.Assets!.Bonds!).Release);
        var instance = Assert.Single(next.Assets.Instances!);
        Assert.Equal(20m, instance.OwnCostPaid);
        Assert.Equal(0m, instance.AmbientCostPaid);
        Assert.Equal("bond", instance.BondId);
        Assert.Equal("release-instance", result.Value!.Plan.InstanceId);
        Assert.Equal(originalEncounter.RandomCursor, CombatEngineTests.Encounter(next).RandomCursor);
        Assert.Equal(before, JsonSerializer.Serialize(state));
        RejectedRelease(next, "relic_release_already_active", ReleaseUse(next) with { Id = "second" });
    }

    private static AssetChange OpenRelease(CampaignState state) => ReleaseUse(state) with { Action = AssetAction.ActivateRelicRelease };
    private static AssetChange StopRelease(Guid? actor = null) => new(AssetAction.EndRelicRelease, Id: "release-instance", CharacterId: actor ?? A, Reason: "Fixture");
    private static EnergyPolicy Upkeep(decimal cost = 10) => new("release-upkeep", "Fixture", "1", EnergyCategory.Relic, cost,
        SurchargeApplies: false, Maintenance: true, IgnoreLimit: true, Source: "Fixture", ManifestationId: "release");

    [Fact]
    public void ReleaseExecutorEndsForFreeAndOnlyEndsDependentInstances()
    {
        var dependent = RelicDefinition("dependent") with { Access = new([], Eligible: true, Known: true, RequiresRelease: true) };
        var independent = dependent with { Id = "independent", Duration = new(Unit: "manual", SurvivesAccessLoss: true) };
        var state = ReleaseFixture(extra: [dependent, independent]);
        state = Apply(state, OpenRelease(state));
        state = Apply(state, new(AssetAction.SetConsent, Id: "bond", Consent: false));
        foreach (var d in new[] { dependent, independent })
            state = Apply(state, Use(d.Id, d.Id, A, "bond") with { ScopeId = CombatEngineTests.Encounter(state).ScopeId });
        var stable = JsonSerializer.Serialize(state);
        Assert.Equal("release_executor_required", AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.SetRelease, Id: "bond", Reason: "Fixture")).Error);
        Assert.Equal("release_executor_required", AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.EndManifestation, Id: "release-instance", Reason: "Fixture")).Error);
        Assert.Equal("relic_release_unavailable", AssetEngine.Apply(state, Guid.NewGuid(), StopRelease(B)).Error);
        Assert.Equal(stable, JsonSerializer.Serialize(state));
        var ended = Apply(state, StopRelease());
        Assert.False(Assert.Single(ended.Assets!.Bonds!).Release);
        Assert.False(Assert.Single(ended.Assets.Bonds!).Consent);
        Assert.Equal(InstanceStatus.Ended, ended.Assets.Instances!.Single(i => i.Id == "release-instance").Status);
        Assert.Equal(InstanceStatus.Ended, ended.Assets.Instances!.Single(i => i.Id == "dependent").Status);
        Assert.Equal(InstanceStatus.Active, ended.Assets.Instances!.Single(i => i.Id == "independent").Status);
        Assert.Equal(980m, CombatEngineTests.Character(ended, A).CurrentEnergy);
        Assert.Equal(CombatEngineTests.Encounter(state).Turn, CombatEngineTests.Encounter(ended).Turn);
        Assert.Equal(stable, JsonSerializer.Serialize(state));
        var wrongTurn = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: A));
        Assert.Equal("not_your_turn", AssetEngine.Apply(wrongTurn, Guid.NewGuid(), StopRelease()).Error);
    }

    [Fact]
    public void ReleaseExecutorExpiresBeforeCoincidentMaintenanceAndDoesNotRefund()
    {
        var state = ReleaseFixture(maintenance: ["release-upkeep"], duration: new(Seconds: 15), upkeep: Upkeep());
        var start = state.Timeline!.Seconds;
        var active = Apply(state, OpenRelease(state) with { ScheduleRequest = new(start + 5, 5) });
        var effect = Assert.Single(active.Timeline!.Effects!);
        Assert.Equal(start + 15, effect.ExpiresAt);
        var advanced = ResourceTime.Advance(active, start + 15, Guid.NewGuid());
        Assert.True(advanced.IsSuccess, advanced.Error);
        var ended = advanced.Value!;
        Assert.Equal(960m, CombatEngineTests.Character(ended, A).CurrentEnergy);
        Assert.False(Assert.Single(ended.Assets!.Bonds!).Release);
        Assert.Equal(InstanceStatus.Ended, Assert.Single(ended.Assets.Instances!).Status);
        Assert.Equal(start + 15, Assert.Single(ended.Assets.Instances!).End);
        Assert.Empty(ended.Timeline!.Effects!);
    }

    [Fact]
    public void ReleaseExecutorEndsOnUnaffordableMaintenanceOrDestroyedRelic()
    {
        var state = ReleaseFixture(energy: 25, maintenance: ["release-upkeep"], duration: new(Seconds: 20), upkeep: Upkeep());
        var start = state.Timeline!.Seconds;
        var active = Apply(state, OpenRelease(state) with { ScheduleRequest = new(start + 5, 5) });
        var advanced = ResourceTime.Advance(active, start + 5, Guid.NewGuid());
        Assert.True(advanced.IsSuccess, advanced.Error);
        Assert.Equal(5m, CombatEngineTests.Character(advanced.Value!, A).CurrentEnergy);
        Assert.False(Assert.Single(advanced.Value!.Assets!.Bonds!).Release);
        Assert.Null(advanced.Value!.Timeline!.Decision);
        Assert.Empty(advanced.Value!.Timeline!.Effects!);
        var relic = active.Assets!.Relics!.Single(r => r.Id == "one");
        var destroyed = Apply(active, new(AssetAction.SaveRelic, Relic: relic with { Integrity = 0 }));
        Assert.False(Assert.Single(destroyed.Assets!.Bonds!).Release);
        Assert.Equal(InstanceStatus.Ended, Assert.Single(destroyed.Assets.Instances!).Status);
        Assert.Empty(destroyed.Timeline!.Effects!);
        Assert.True(Assert.Single(active.Assets.Bonds!).Release);
    }

    [Fact]
    public void ReleaseExecutorRejectsUnsupportedOrForgedLifecycleWithoutDebit()
    {
        var state = ReleaseFixture(maintenance: ["release-upkeep"], duration: new(Unit: "sustained"), upkeep: Upkeep());
        var snapshot = JsonSerializer.Serialize(state);
        Assert.Equal("invalid_manifestation_schedule", AssetEngine.Apply(state, Guid.NewGuid(), OpenRelease(state)).Error);
        Assert.Equal("invalid_asset_command", AssetEngine.Apply(state, Guid.NewGuid(), OpenRelease(state) with { Amount = 1 }).Error);
        Assert.Equal(snapshot, JsonSerializer.Serialize(state));
        var timed = ReleaseFixture(maintenance: ["release-upkeep"], duration: new(Seconds: 20), upkeep: Upkeep());
        snapshot = JsonSerializer.Serialize(timed);
        Assert.Equal("invalid_manifestation_schedule", AssetEngine.Apply(timed, Guid.NewGuid(), OpenRelease(timed)).Error);
        Assert.Equal(snapshot, JsonSerializer.Serialize(timed));
    }

    [Fact]
    public void IndefiniteReleaseKeepsPinnedMaintenanceAndEndsWhenEnergyRunsOut()
    {
        var state = ReleaseFixture(energy: 45, maintenance: ["release-upkeep"], duration: new(Unit: "sustained"), upkeep: Upkeep());
        var start = state.Timeline!.Seconds;
        var active = Apply(state, OpenRelease(state) with { ScheduleRequest = new(start + 5, 5) });
        Assert.Null(Assert.Single(active.Timeline!.Effects!).ExpiresAt);
        Assert.Null(Assert.Single(active.Assets!.Instances!).Schedule!.ExpiresAt);
        active = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(active))!;
        var advanced = ResourceTime.Advance(active, start + 10, Guid.NewGuid());
        Assert.True(advanced.IsSuccess, advanced.Error);
        var maintained = advanced.Value!;
        Assert.Equal(5m, CombatEngineTests.Character(maintained, A).CurrentEnergy);
        Assert.True(Assert.Single(maintained.Assets!.Bonds!).Release);
        Assert.Equal(start + 15, Assert.Single(maintained.Timeline!.Effects!).NextMaintenanceAt);
        var failed = ResourceTime.Advance(maintained, start + 15, Guid.NewGuid());
        Assert.True(failed.IsSuccess, failed.Error);
        Assert.Equal(5m, CombatEngineTests.Character(failed.Value!, A).CurrentEnergy);
        Assert.False(Assert.Single(failed.Value!.Assets!.Bonds!).Release);
        Assert.Empty(failed.Value!.Timeline!.Effects!);
        Assert.Null(failed.Value!.Timeline!.Decision);
        Assert.True(Assert.Single(maintained.Assets!.Bonds!).Release);
    }

    [Fact]
    public void ReleaseCanEndOutsideCombatWithoutCostOrReopeningScope()
    {
        var state = ReleaseFixture(maintenance: ["release-upkeep"], duration: new(Unit: "sustained"), upkeep: Upkeep());
        var start = state.Timeline!.Seconds;
        var active = Apply(state, OpenRelease(state) with { ScheduleRequest = new(start + 5, 5) });
        var outside = CombatEngineTests.Do(active, new(CombatAction.End));
        Assert.True(Assert.Single(outside.Assets!.Bonds!).Release);
        var stable = JsonSerializer.Serialize(outside);
        var ended = Apply(outside, StopRelease());
        Assert.Equal(980m, CombatEngineTests.Character(ended, A).CurrentEnergy);
        Assert.False(Assert.Single(ended.Assets!.Bonds!).Release);
        Assert.Empty(ended.Timeline!.Effects!);
        Assert.Equal(InstanceStatus.Ended, Assert.Single(ended.Assets.Instances!).Status);
        Assert.Equal(stable, JsonSerializer.Serialize(outside));
        var advanced = ResourceTime.Advance(ended, start + 30, Guid.NewGuid());
        Assert.True(advanced.IsSuccess, advanced.Error);
        Assert.Equal(980m, CombatEngineTests.Character(advanced.Value!, A).CurrentEnergy);
    }

    [Fact]
    public void InstantReleaseResolvesFixedEffectsOnceAndLeavesNoReleaseWindow()
    {
        var state = ReleaseFixture(duration: new(Seconds: 0), effects: [new(0, EffectOperation.Damage, "manual", "Fixture", 5)]);
        var hp = CombatEngineTests.Character(state, B).CurrentHp;
        var before = JsonSerializer.Serialize(state);
        var activation = OpenRelease(state) with { Targets = [B], ImmediateTargets = [new(0, B)] };
        var ended = Apply(state, activation);
        Assert.Equal(980m, CombatEngineTests.Character(ended, A).CurrentEnergy);
        Assert.Equal(hp - 5, CombatEngineTests.Character(ended, B).CurrentHp);
        Assert.False(Assert.Single(ended.Assets!.Bonds!).Release);
        var instance = Assert.Single(ended.Assets.Instances!);
        Assert.Equal(InstanceStatus.Ended, instance.Status);
        Assert.Equal(instance.Start, instance.End);
        Assert.Equal(B, Assert.Single(instance.ImmediateTargets!).CharacterId);
        Assert.Empty(ended.Timeline!.Effects ?? []);
        Assert.Equal("relic_release_unavailable", AssetEngine.Apply(ended, Guid.NewGuid(), StopRelease()).Error);
        Assert.Equal("invalid_manifestation_commit", AssetEngine.Apply(state, Guid.NewGuid(), activation with { ImmediateTargets = [] }).Error);
        Assert.Equal("invalid_manifestation_target", AssetEngine.Apply(state, Guid.NewGuid(), activation with { ImmediateTargets = [new(0, Guid.NewGuid())] }).Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void InstantReleaseLateEffectFailureDiscardsDamagePaymentAndMovement()
    {
        var state = ReleaseFixture(duration: new(Seconds: 0), effects: [new(0, EffectOperation.Damage, "manual", "Fixture", 5),
            new(1, EffectOperation.Energy, "manual", "Fixture", -2000)]);
        var stable = JsonSerializer.Serialize(state);
        var result = AssetEngine.Apply(state, Guid.NewGuid(), OpenRelease(state) with { Targets = [B], ImmediateTargets = [new(0, B), new(1, B)] });
        Assert.Equal("insufficient_energy", result.Error);
        Assert.Null(result.Value);
        Assert.Equal(stable, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void IndefiniteExpiryCannotBeForgedThroughPublicResourceRegistration()
    {
        var state = ReleaseFixture(maintenance: ["release-upkeep"], duration: new(Unit: "sustained"), upkeep: Upkeep());
        var start = state.Timeline!.Seconds;
        var before = JsonSerializer.Serialize(state);
        var fake = new TimedResourceEffect("forged", A, TimedEffectKind.Maintenance, null, start + 5, 5, "release-upkeep", Source: "Fixture");
        var result = ResourceEngine.Apply(state, Guid.NewGuid(), A, new(ResourceAction.RegisterTimedEffect, Effect: fake, Reason: "Fixture"));
        Assert.Equal("invalid_timed_effect", result.Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
        var active = Apply(state, OpenRelease(state) with { ScheduleRequest = new(start + 5, 5) });
        var cancellation = ResourceEngine.Apply(active, Guid.NewGuid(), A, new(ResourceAction.CancelTimedEffect,
            EffectId: Assert.Single(active.Timeline!.Effects!).Id, Reason: "Fixture"));
        Assert.Equal("invalid_timed_effect", cancellation.Error);
    }

    [Fact]
    public void ReleaseCandidateRejectsBonusEvenWhenAvailable()
    {
        RejectedRelease(ReleaseFixture("bonus"), "release_action_requires_arbitration");
    }

    [Fact]
    public void TypedReleaseCannotBypassCandidateThroughManualOrGenericLifecycle()
    {
        var state = ReleaseFixture();
        var before = JsonSerializer.Serialize(state);
        var open = new AssetChange(AssetAction.SetRelease, Id: "bond", Release: true, Reason: "Fixture");
        Assert.Equal("release_executor_required", AssetEngine.Apply(state, Guid.NewGuid(), open).Error);
        var activation = ReleaseUse(state);
        Assert.Equal("release_executor_required", AssetEngine.Apply(state, Guid.NewGuid(), activation).Error);
        Assert.Equal("release_executor_required", ManifestationLifecycleRules.Prepare(state, state.Revision, Guid.NewGuid(), activation).Error);
        Assert.Equal("release_executor_required", ManifestationCommitRules.ResolveImmediate(state, state.Revision, Guid.NewGuid(), activation, []).Error);
        var candidate = PrepareRelease(state);
        Assert.True(candidate.IsSuccess, candidate.Error);
        Assert.Equal("release_executor_required", AssetEngine.Apply(candidate.Value!.State, Guid.NewGuid(), activation with { Id = "duplicate" }).Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void ReleaseCandidateRejectsRefusalUnknownAndWrongBondWithoutCharging()
    {
        var state = ReleaseFixture();
        RejectedRelease(Apply(state, new(AssetAction.SetConsent, Id: "bond", Consent: false)), "relic_consent_required");
        RejectedRelease(ReleaseFixture(known: false), "manifestation_access_denied");
        RejectedRelease(state, "relic_bond_unavailable", ReleaseUse(state) with { BondId = "other" });
        RejectedRelease(state, "manifestation_access_denied", ReleaseUse(state) with { CharacterId = B });
    }

    [Fact]
    public void ReleaseCandidateRejectsUnpinnedActionMissingPaymentAndStaleRevision()
    {
        RejectedRelease(ReleaseFixture("manual"), "release_action_requires_arbitration");
        RejectedRelease(ReleaseFixture(payment: false), "release_payment_requires_arbitration");
        var state = ReleaseFixture();
        RejectedRelease(state, "stale_revision", revision: state.Revision + 1);
        RejectedRelease(state, "manifestation_revision_pinned", ReleaseUse(state) with { DefinitionVersion = "other" });
    }

    [Fact]
    public void ReleaseCandidateDiscardsSpentActionAndInsufficientEnergyAndInvalidMaintenance()
    {
        var state = ReleaseFixture();
        var encounter = CombatEngineTests.Encounter(state);
        var spent = CombatActionRules.PrepareTurnAction(state, state.Revision, encounter.Id, A, CombatCost.Bonus);
        Assert.True(spent.IsSuccess, spent.Error);
        var afterBonus = PrepareRelease(spent.Value!);
        Assert.True(afterBonus.IsSuccess, afterBonus.Error);
        Assert.False(CombatEngineTests.Encounter(afterBonus.Value!.State).Turn!.BonusAvailable);
        var movement = ReleaseFixture("movement");
        var movementEncounter = CombatEngineTests.Encounter(movement);
        movement = movement with { Encounters = [movementEncounter with { Turn = movementEncounter.Turn! with { MovementSpent = 1 } }] };
        RejectedRelease(movement, "insufficient_movement");
        RejectedRelease(ReleaseFixture(energy: 1), "insufficient_energy");
        RejectedRelease(ReleaseFixture(maintenance: ["absent"]), "invalid_manifestation_maintenance");
    }

    [Fact]
    public void ReleaseCandidateDoesNotRequireInnateTechniqueOrSpokenCommand()
    {
        var state = ReleaseFixture();
        var own = state.Assets!.Techniques!.Single(t => t.Id == "own");
        state = Apply(state, new(AssetAction.SaveTechnique, Technique: own with { Sealed = true }));
        var encounter = CombatEngineTests.Encounter(state);
        state = state with
        {
            Encounters = [encounter with
            {
                Participants = encounter.Participants.Select(p => p.Profile.CharacterId == A ? p with
                {
                    Conditions = [new("silence", "silence", "fixture", Restrictions: ActionRestriction.Speech)]
                } : p).ToArray()
            }]
        };
        var result = PrepareRelease(state);
        Assert.True(result.IsSuccess, result.Error);
        Assert.True(Assert.Single(result.Value!.State.Assets!.Bonds!).Release);
    }

    [Fact]
    public void OriginShapeCannotConfuseImpositionAndReleaseOrInheritWrongSource()
    {
        var innate = Innate();
        var relic = RelicDefinition();
        foreach (var invalid in new[] { innate with { Origin = relic.Origin }, relic with { Origin = innate.Origin },
            innate with { Category = ManifestationCategory.Expansion, Origin = relic.Origin },
            innate with { Access = innate.Access with { RequiresRelease = true } },
            relic with { Category = ManifestationCategory.Release, Origin = new(EntityKind.Character, RelicId: "one") } })
            Assert.Equal("invalid_asset_catalog", AssetCatalogRules.Import(new(), new(Manifestations: [invalid])).Error);
        var child = innate with { Id = "child", Category = ManifestationCategory.Expansion, InheritsId = relic.Id, InheritsVersion = relic.Version };
        Assert.Equal("invalid_asset_catalog", AssetCatalogRules.Import(new(), new(Manifestations: [relic, child])).Error);
    }

    [Fact]
    public void ImportRequiresActualSoulAndMatchingRelicEvenWithGenericCategory()
    {
        var state = Fixture();
        var before = JsonSerializer.Serialize(state);
        var falseInnate = Innate() with { Origin = new(EntityKind.Character, TechniqueId: "tech-one") };
        var falseRelic = RelicDefinition() with { Origin = new(EntityKind.Relic, TechniqueId: "own", RelicId: "one") };
        var mismatched = RelicDefinition() with { Origin = new(EntityKind.Relic, TechniqueId: "tech-one", RelicId: "two") };
        foreach (var invalid in new[] { falseInnate, falseInnate with { Category = ManifestationCategory.Expansion },
            falseInnate with { Category = ManifestationCategory.Special }, falseRelic, falseRelic with { Category = ManifestationCategory.Release }, mismatched })
            Assert.Equal("manifestation_origin_mismatch", AssetEngine.Apply(state, Guid.NewGuid(), Import(invalid)).Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void BearerCanUseOwnInnateAndBoundRelicButCannotLendOriginOrInjectBond()
    {
        var state = Apply(Fixture(), Import(Innate(), RelicDefinition()));
        state = Apply(state, new(AssetAction.StartScope, Id: "scope"));
        var before = JsonSerializer.Serialize(state);
        Assert.Equal("manifestation_access_denied", AssetEngine.Apply(state, Guid.NewGuid(), Use("wrong", "innate", B)).Error);
        Assert.Equal("manifestation_access_denied", AssetEngine.Apply(state, Guid.NewGuid(), Use("injected", "innate", A, "bond")).Error);
        Assert.Equal("manifestation_access_denied", AssetEngine.Apply(state, Guid.NewGuid(), Use("wrong-relic", "relic-use", B, "bond")).Error);
        Assert.Equal("relic_consent_required", AssetEngine.Apply(state, Guid.NewGuid(), Use("missing-bond", "relic-use", A)).Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
        state = Apply(state, Use("own", "innate", A));
        state = Apply(state, Use("via-relic", "relic-use", A, "bond"));
        Assert.Equal(2, state.Assets!.Instances!.Length);
        Assert.Equal("own-soul", state.Assets.Ownership!.Single(o => o.TechniqueId == "own").SoulId);
        Assert.Equal("soul-one", state.Assets.Ownership!.Single(o => o.TechniqueId == "tech-one").SoulId);
    }

    [Fact]
    public void LegacyWrongOriginIsRejectedAtExecutionWithoutRewritingCatalog()
    {
        var state = Apply(Fixture(), Import(Innate(), RelicDefinition()));
        var assets = state.Assets!;
        var invalid = Innate() with { Origin = new(EntityKind.Character, TechniqueId: "tech-one") };
        state = state with { Assets = assets with { Catalog = assets.Catalog! with { Manifestations = [invalid, RelicDefinition()] } } };
        state = Apply(state, new(AssetAction.StartScope, Id: "scope"));
        var before = JsonSerializer.Serialize(state);
        Assert.True(AssetEngine.TechniqueAccess(state.Assets!, "tech-one", A));
        Assert.Equal("manifestation_access_denied", AssetEngine.Apply(state, Guid.NewGuid(), Use("bad", "innate", A)).Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
        state = Apply(state, Use("good", "relic-use", A, "bond"));
        Assert.Equal(invalid, state.Assets!.Catalog!.Manifestations!.Single(d => d.Id == "innate"));
    }

    [Fact]
    public void OwnImpositionCanBeCataloguedButNotOpenedThroughGenericExecutor()
    {
        var imposition = Innate("imposition") with { Category = ManifestationCategory.Expansion };
        var release = RelicDefinition("release") with { Category = ManifestationCategory.Release };
        var state = Apply(Fixture(), Import(imposition, release));
        state = Apply(state, new(AssetAction.StartScope, Id: "scope"));
        var before = JsonSerializer.Serialize(state);
        Assert.True(TechniqueOriginRules.CanUse(state.Assets!, imposition, A));
        Assert.Equal("imposition_executor_required", AssetEngine.Apply(state, Guid.NewGuid(), Use("attempt", "imposition", A)).Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
        state = Apply(state, new(AssetAction.SetRelease, Id: "bond", Release: true));
        state = Apply(state, Use("release-instance", "release", A, "bond"));
        Assert.Equal("release", Assert.Single(state.Assets!.Instances!).DefinitionId);
    }

    [Fact]
    public void SealingOwnTechniqueDoesNotSealRelicAndEndingBondDoesNotSealOwnTechnique()
    {
        var innate = Innate();
        var relic = RelicDefinition();
        var state = Apply(Fixture(), Import(innate, relic));
        state = Apply(state, new(AssetAction.StartScope, Id: "scope"));
        var own = state.Assets!.Techniques!.Single(t => t.Id == "own");
        state = Apply(state, new(AssetAction.SaveTechnique, Technique: own with { Sealed = true }));
        Assert.Equal("manifestation_access_denied", AssetEngine.Apply(state, Guid.NewGuid(), Use("sealed", "innate", A)).Error);
        state = Apply(state, Use("via-relic", "relic-use", A, "bond"));
        state = Apply(state, new(AssetAction.SaveTechnique, Technique: own));
        state = Apply(state, new(AssetAction.EndBond, Id: "bond"));
        state = Apply(state, Use("unsealed", "innate", A));
        Assert.Equal(InstanceStatus.Ended, state.Assets!.Instances!.Single(i => i.Id == "via-relic").Status);
        Assert.Equal(InstanceStatus.Active, state.Assets.Instances!.Single(i => i.Id == "unsealed").Status);
    }

    private static AssetChange Reveal(string definition = "hidden", string version = "1", string bond = "bond") =>
        new(AssetAction.RevealRelicManifestation, Id: bond, DefinitionId: definition, DefinitionVersion: version, Reason: "Fixture");

    [Fact]
    public void RevelationDoesNotRetroactivelyLearnOrGrantConsentAndSurvivesSerialization()
    {
        var hidden = RelicDefinition("hidden") with { Access = new([], Eligible: true, Known: false) };
        var state = Apply(Fixture(), Import(hidden));
        state = Apply(state, new(AssetAction.StartScope, Id: "scope"));
        state = Apply(state, Use("before-revelation", hidden.Id, A, "bond"));
        state = Apply(state, new(AssetAction.SetConsent, Id: "bond", Consent: false));
        var old = JsonSerializer.Serialize(state);
        Assert.False(AssetEngine.RelicManifestationKnown(state.Assets!, state.Assets!.Bonds!.Single(), hidden));
        state = Apply(state, Reveal());
        Assert.NotEqual(old, JsonSerializer.Serialize(state));
        state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
        var bond = state.Assets!.Bonds!.Single();
        Assert.True(AssetEngine.RelicManifestationKnown(state.Assets!, bond, hidden));
        Assert.False(bond.Consent);
        Assert.False(bond.Release);
        Assert.Empty(bond.ManifestationIds);
        Assert.Null(bond.LearnedManifestations);
        Assert.Equal("relic_consent_required", AssetEngine.Apply(state, Guid.NewGuid(), Use("still-vetoed", hidden.Id, A, "bond")).Error);
        state = Apply(state, new(AssetAction.SetConsent, Id: "bond", Consent: true));
        state = Apply(state, Use("after-revelation", hidden.Id, A, "bond"));
        Assert.Equal("after-revelation", Assert.Single(state.Assets!.Bonds!.Single().LearnedManifestations!).InstanceId);
        state = Apply(state, new(AssetAction.SetConsent, Id: "bond", Consent: false));
        state = Apply(state, Use("learned", hidden.Id, A, "bond"));
        Assert.Equal(3, state.Assets!.Instances!.Length);
    }

    [Fact]
    public void RevelationPinsSourceAndRevisionAndDoesNotMigrateToNewBond()
    {
        var hidden = RelicDefinition("hidden") with { Access = new([], Eligible: true, Known: false) };
        var foreign = Definition("foreign", ManifestationCategory.Relic, new(EntityKind.Relic, TechniqueId: "tech-two", RelicId: "two"));
        var draft = hidden with { Id = "draft", Verified = false };
        var state = Apply(Fixture(), Import(hidden, foreign, draft, Innate()));
        var before = JsonSerializer.Serialize(state);
        foreach (var invalid in new[] { Reveal("foreign"), Reveal("innate"), Reveal("draft"), Reveal(version: "missing") })
            Assert.Equal("relic_revelation_unavailable", AssetEngine.Apply(state, Guid.NewGuid(), invalid).Error);
        Assert.Equal("invalid_asset_command", AssetEngine.Apply(state, Guid.NewGuid(), Reveal() with { Consent = true }).Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
        state = Apply(state, Reveal());
        var revision = hidden with { Version = "2" };
        state = Apply(state, Import(revision));
        Assert.True(AssetEngine.RelicManifestationKnown(state.Assets!, state.Assets!.Bonds!.Single(), revision));
        Assert.Equal("relic_manifestation_already_known", AssetEngine.Apply(state, Guid.NewGuid(), Reveal(version: "2")).Error);
        state = Apply(state, new(AssetAction.EndBond, Id: "bond"));
        Assert.Equal("relic_bond_unavailable", AssetEngine.Apply(state, Guid.NewGuid(), Reveal()).Error);
        state = Apply(state, new(AssetAction.BindRelic, Id: "new-bond", RelicId: "one", CharacterId: B));
        Assert.False(AssetEngine.RelicManifestationKnown(state.Assets!, state.Assets!.Bonds!.Single(b => b.Id == "new-bond"), hidden));
        Assert.Single(state.Assets!.Bonds!.Single(b => b.Id == "bond").Revelations!);
        var relic = state.Assets!.Relics!.Single(r => r.Id == "one");
        state = Apply(state, new(AssetAction.SaveRelic, Relic: relic with { Integrity = 0 }));
        Assert.Equal("relic_bond_unavailable", AssetEngine.Apply(state, Guid.NewGuid(), Reveal(bond: "new-bond")).Error);
    }

    [PostgresFact]
    public async Task RevelationPersistsPrivatelyWithPurePreviewAndIdempotentConfirmation()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"release-{Guid.NewGuid():N}@dualidade.test", "Mestre sintético", "fixture_password_only_42!");
        var player = await accounts.Provision($"release-player-{Guid.NewGuid():N}@dualidade.test", "Controlador sintético", "fixture_password_only_42!");
        var store = new CampaignStore(db);
        var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Fixture de consentimento", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<CampaignAck> Execute(CampaignAction action, AssetChange? change = null, Guid? target = null, SheetChange? sheet = null, Guid? user = null, string? email = null)
        {
            var result = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, action,
                Name: "Fixture", TargetId: target, UserId: user, Email: email, SheetChange: sheet, AssetChange: change is null ? null : change with { Reason = "Fixture" }));
            Assert.True(result.IsSuccess, result.Error);
            return result.Value!;
        }
        var invite = await Execute(CampaignAction.CreateInvite, email: player.Email);
        Assert.True((await service.Execute(campaign, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.ProtectedInviteCode))).IsSuccess);
        var bearer = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        await Execute(CampaignAction.AssignCharacter, target: bearer, user: player.Id);
        await Execute(CampaignAction.ChangeSheet, target: bearer, sheet: new(SheetAction.Initialize));
        foreach (var change in Setup(bearer)) await Execute(CampaignAction.Assets, change);
        var assets = (await Read()).Assets!;
        await Execute(CampaignAction.Assets, new(AssetAction.SaveTechnique, Technique: assets.Techniques!.Single(t => t.Id == "tech-one") with { Visibility = AssetVisibility.Controller }));
        await Execute(CampaignAction.Assets, new(AssetAction.SaveRelic, Relic: assets.Relics!.Single(r => r.Id == "one") with { Visibility = AssetVisibility.Controller }));
        var hidden = RelicDefinition("hidden") with { Visibility = AssetVisibility.Controller, Access = new([], Eligible: true, Known: false) };
        await Execute(CampaignAction.Assets, Import(hidden));
        var initial = await Read();
        var stable = JsonSerializer.Serialize(initial);
        Assert.DoesNotContain(AccessPolicy.Project(initial, player.Id)!.Assets!.Definitions, d => d.Id == hidden.Id);
        var input = new CampaignCommand(Guid.NewGuid(), initial.Revision, CampaignAction.Assets, AssetChange: Reveal());
        Assert.Equal("forbidden", (await service.PreviewAssets(campaign, player, input)).Error);
        Assert.Equal("forbidden", (await service.Execute(campaign, player, input)).Error);
        var preview = await service.PreviewAssets(campaign, gm, input);
        Assert.True(preview.IsSuccess, preview.Error);
        Assert.Single(preview.Value!.Assets!.Private!.Bonds!.Single().Revelations!);
        Assert.Equal(stable, JsonSerializer.Serialize(await Read()));
        var results = await Task.WhenAll(service.Execute(campaign, gm, input), new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System).Execute(campaign, gm, input));
        Assert.All(results, r => Assert.True(r.IsSuccess, r.Error));
        Assert.Equal(results[0].Value, results[1].Value);
        var saved = await Read();
        Assert.Equal(initial.Revision + 1, saved.Revision);
        var bond = saved.Assets!.Bonds!.Single();
        Assert.Equal(input.CommandId, Assert.Single(bond.Revelations!).CommandId);
        Assert.Null(bond.LearnedManifestations);
        Assert.Empty(saved.Assets!.Instances ?? []);
        var projection = AccessPolicy.Project(saved, player.Id)!.Assets!;
        Assert.Contains(projection.Definitions, d => d.Id == hidden.Id);
        Assert.Null(projection.Private);
        var duplicate = input with { CommandId = Guid.NewGuid(), ExpectedRevision = saved.Revision };
        Assert.Equal("relic_manifestation_already_known", (await service.Execute(campaign, gm, duplicate)).Error);
        await Execute(CampaignAction.RevokeCharacter, target: bearer, user: player.Id);
        Assert.DoesNotContain(AccessPolicy.Project(await Read(), player.Id)!.Assets!.Definitions, d => d.Id == hidden.Id);
    }

    [PostgresFact]
    public async Task ActiveReleaseConsentAndKnownProjectionPersistThroughRealService()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"release-{Guid.NewGuid():N}@dualidade.test", "Mestre sintético", "fixture_password_only_42!");
        var player = await accounts.Provision($"release-player-{Guid.NewGuid():N}@dualidade.test", "Controlador sintético", "fixture_password_only_42!");
        var store = new CampaignStore(db);
        var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Fixture de consentimento", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<CampaignAck> Execute(CampaignAction action, AssetChange? change = null, Guid? target = null, SheetChange? sheet = null, Guid? user = null, string? email = null)
        {
            var result = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, action,
                Name: "Fixture", TargetId: target, UserId: user, Email: email, SheetChange: sheet, AssetChange: change is null ? null : change with { Reason = "Fixture" }));
            Assert.True(result.IsSuccess, result.Error);
            return result.Value!;
        }
        var invite = await Execute(CampaignAction.CreateInvite, email: player.Email);
        Assert.True((await service.Execute(campaign, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.ProtectedInviteCode))).IsSuccess);
        var bearer = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        await Execute(CampaignAction.AssignCharacter, target: bearer, user: player.Id);
        await Execute(CampaignAction.ChangeSheet, target: bearer, sheet: new(SheetAction.Initialize));
        foreach (var change in Setup(bearer)) await Execute(CampaignAction.Assets, change);
        var assets = (await Read()).Assets!;
        await Execute(CampaignAction.Assets, new(AssetAction.SaveTechnique, Technique: assets.Techniques!.Single(t => t.Id == "tech-one") with { Visibility = AssetVisibility.Controller }));
        await Execute(CampaignAction.Assets, new(AssetAction.SaveRelic, Relic: assets.Relics!.Single(r => r.Id == "one") with { Visibility = AssetVisibility.Controller }));
        var release = RelicDefinition("release") with { Category = ManifestationCategory.Release };
        var known = RelicDefinition("dependent-known") with { Visibility = AssetVisibility.Controller, Access = new([], Eligible: true, Known: true, RequiresRelease: true) };
        var unknown = RelicDefinition("dependent-hidden") with { Visibility = AssetVisibility.Campaign, Access = new([], Eligible: true, RequiresRelease: true) };
        await Execute(CampaignAction.Assets, Import(release, known, unknown));
        await Execute(CampaignAction.Assets, new(AssetAction.StartScope, Id: "scope"));
        await Execute(CampaignAction.Assets, new(AssetAction.SetRelease, Id: "bond", Release: true));
        await Execute(CampaignAction.Assets, new(AssetAction.SetConsent, Id: "bond", Consent: false));
        var initial = await Read();
        var stable = JsonSerializer.Serialize(initial);
        var projection = AccessPolicy.Project(initial, player.Id)!.Assets!;
        Assert.Contains(projection.Definitions, d => d.Id == known.Id);
        Assert.DoesNotContain(projection.Definitions, d => d.Id == unknown.Id);
        foreach (var definition in new[] { release, unknown })
        {
            var rejected = new CampaignCommand(Guid.NewGuid(), initial.Revision, CampaignAction.Assets, AssetChange: Use("rejected", definition.Id, bearer, "bond"));
            Assert.Equal("relic_consent_required", (await service.PreviewAssets(campaign, gm, rejected)).Error);
            Assert.Equal("relic_consent_required", (await service.Execute(campaign, gm, rejected)).Error);
        }
        var input = new CampaignCommand(Guid.NewGuid(), initial.Revision, CampaignAction.Assets, AssetChange: Use("allowed", known.Id, bearer, "bond"));
        Assert.True((await service.PreviewAssets(campaign, gm, input)).IsSuccess);
        Assert.Equal(stable, JsonSerializer.Serialize(await Read()));
        var results = await Task.WhenAll(service.Execute(campaign, gm, input), new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System).Execute(campaign, gm, input));
        Assert.All(results, r => Assert.True(r.IsSuccess, r.Error));
        Assert.Equal(results[0].Value, results[1].Value);
        var saved = await Read();
        Assert.Equal(initial.Revision + 1, saved.Revision);
        Assert.True(saved.Assets!.Bonds!.Single().Release);
        Assert.False(saved.Assets!.Bonds!.Single().Consent);
        Assert.Equal("allowed", Assert.Single(saved.Assets!.Instances!).Id);
        await Execute(CampaignAction.RevokeCharacter, target: bearer, user: player.Id);
        Assert.Empty(AccessPolicy.Project(await Read(), player.Id)!.Assets!.Definitions);
        Assert.Empty(AccessPolicy.Project(await Read(), player.Id)!.Assets!.Instances);
    }

    [PostgresFact]
    public async Task ReleaseExecutorPersistsActionPaymentScheduleAndFreeEndThroughRealService() => await ReleaseExecutorRealService(false);

    [PostgresFact]
    public async Task IndefiniteReleaseAndControllerCommandsPersistWithRealDatabase() => await ReleaseExecutorRealService(true);

    private static async Task ReleaseExecutorRealService(bool indefinite)
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var accounts = new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System);
        var gm = await accounts.Provision($"release-gm-{Guid.NewGuid():N}@dualidade.test", "GM", "fixture_password_only_42!");
        var player = await accounts.Provision($"release-player-{Guid.NewGuid():N}@dualidade.test", "Jogador", "fixture_password_only_42!");
        var store = new CampaignStore(db);
        var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Fixture de Liberação paga", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<CampaignAck> Execute(CampaignAction action, Guid? target = null, SheetChange? sheet = null,
            ResourceChange? resource = null, AssetChange? asset = null, CombatChange? combat = null, Guid? user = null, string? email = null)
        {
            var result = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, action,
                Name: "Fixture", TargetId: target, SheetChange: sheet, ResourceChange: resource, AssetChange: asset,
                CombatChange: combat, UserId: user, Email: email));
            Assert.True(result.IsSuccess, result.Error);
            return result.Value!;
        }
        var a = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        var b = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        foreach (var actor in new[] { a, b })
        {
            await Execute(CampaignAction.ChangeSheet, actor, sheet: new(SheetAction.Initialize));
            await Execute(CampaignAction.ChangeSheet, actor, sheet: new(SheetAction.Configure, Secrets: new(EnergyStock: 100000),
                Attributes: CombatEngineTests.Sheet().Attributes, Reason: "Fixture"));
            await Execute(CampaignAction.ChangeSheet, actor, sheet: new(SheetAction.SetResourceSnapshot,
                CurrentHp: CombatEngineTests.Sheet().CurrentHp, CurrentEnergy: 1000, Reason: "Fixture"));
            EnergyPolicy[] policies = actor == a ? [new("release-pay", "Fixture", "1", EnergyCategory.Relic, 20,
                KnownToController: true, SurchargeApplies: false, IgnoreLimit: true, Source: "Fixture"), Upkeep(),
                new("simple-release-pay", "Fixture", "1", EnergyCategory.Relic, 20, KnownToController: true, SurchargeApplies: false, IgnoreLimit: true, Source: "Fixture", ManifestationId: "simple-release"),
                new("instant-release-pay", "Fixture", "1", EnergyCategory.Relic, 20, SurchargeApplies: false, IgnoreLimit: true, Source: "Fixture", ManifestationId: "instant-release")] : [];
            await Execute(CampaignAction.Resources, actor, resource: new(ResourceAction.Initialize, Configuration: new(ControlLevel: 4, Policies: policies), Reason: "Fixture"));
        }
        foreach (var change in Setup(a))
        {
            var visible = change with { Reason = "Fixture" };
            if (indefinite && change.Technique is { Id: "tech-one" } technique)
                visible = visible with { Technique = technique with { Visibility = AssetVisibility.Controller } };
            if (indefinite && change.Relic is { Id: "one" } relic)
                visible = visible with { Relic = relic with { Visibility = AssetVisibility.Controller } };
            await Execute(CampaignAction.Assets, asset: visible);
        }
        var release = RelicDefinition("release") with
        {
            Category = ManifestationCategory.Release,
            Activation = new(ActivationKind.Active, ActionCost: "movement"),
            Duration = indefinite ? new(Unit: "sustained") : new(Seconds: 20),
            EnergyPolicyIds = ["release-pay"],
            MaintenancePolicyIds = ["release-upkeep"],
            Visibility = indefinite ? AssetVisibility.Controller : AssetVisibility.MasterOnly
        };
        var simple = release with { Id = "simple-release", Targeting = new(Targets: "self"), Duration = new(Unit: "manual"), EnergyPolicyIds = ["simple-release-pay"], MaintenancePolicyIds = [] };
        var instant = simple with
        {
            Id = "instant-release",
            Targeting = new(),
            EnergyPolicyIds = ["instant-release-pay"],
            Duration = new(Seconds: 0),
            Visibility = AssetVisibility.MasterOnly,
            Effects = [new(0, EffectOperation.Damage, "manual", "Fixture", 5)]
        };
        await Execute(CampaignAction.Assets, asset: indefinite ? Import(release, simple, instant) : Import(release));
        var invite = await Execute(CampaignAction.CreateInvite, email: player.Email);
        Assert.True((await service.Execute(campaign, player, new(Guid.NewGuid(), 0, CampaignAction.AcceptInvite, InviteCode: invite.ProtectedInviteCode))).IsSuccess);
        await Execute(CampaignAction.AssignCharacter, a, user: player.Id);
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Create, Name: "Fixture", Reason: "Fixture",
            Profiles: [CombatEngineTests.Profile(a), CombatEngineTests.Profile(b, x: 1)]));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.Start, Reason: "Fixture",
            PhysicalRolls: new[] { a, b }.Order().Select(actor => new DiceRoll(20, actor == a ? 20 : 1)).ToArray()));
        var before = await Read();
        var stable = JsonSerializer.Serialize(before);
        var encounter = CombatEngineTests.Encounter(before);
        var activation = Use("release-instance", release.Id, a, "bond") with
        {
            Action = AssetAction.ActivateRelicRelease,
            ScopeId = encounter.ScopeId,
            ScheduleRequest = new(before.Timeline!.Seconds + 5, 5)
        };
        var command = new CampaignCommand(Guid.NewGuid(), before.Revision, CampaignAction.Assets, TargetId: a, AssetChange: activation);
        Assert.Equal("forbidden", (await service.PreviewAssets(campaign, player, command)).Error);
        Assert.Equal("forbidden", (await service.Execute(campaign, player, command)).Error);
        Assert.Equal("invalid_asset_command", (await service.Execute(campaign, gm, command with { TargetId = b })).Error);
        Assert.True((await service.PreviewAssets(campaign, gm, command)).IsSuccess);
        Assert.Equal(stable, JsonSerializer.Serialize(await Read()));
        await using (var reject = db.CreateCommand("ALTER TABLE campaign_outbox ADD CONSTRAINT fixture_release_reject CHECK(false) NOT VALID"))
            await reject.ExecuteNonQueryAsync();
        try
        {
            await Assert.ThrowsAsync<PostgresException>(() => service.Execute(campaign, gm, command));
            Assert.Equal(stable, JsonSerializer.Serialize(await Read()));
            await using var tx = await store.Begin(campaign, default);
            Assert.Null(await tx.FindReceipt(gm.Id, command.CommandId, default));
        }
        finally
        {
            await using var remove = db.CreateCommand("ALTER TABLE campaign_outbox DROP CONSTRAINT fixture_release_reject");
            await remove.ExecuteNonQueryAsync();
        }
        var replays = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(campaign, gm, command)));
        Assert.All(replays, r => Assert.True(r.IsSuccess, r.Error));
        var active = await Read();
        Assert.Equal(before.Revision + 1, active.Revision);
        Assert.Equal(980m, CombatEngineTests.Character(active, a).CurrentEnergy);
        Assert.True(Assert.Single(active.Assets!.Bonds!).Release);
        Assert.Equal(command.CommandId, Assert.Single(active.Assets.Instances!).ActivationTrace!.CommandId);
        Assert.Single(active.Timeline!.Effects!);
        Assert.Equal(CombatMovement.Maximum(before, encounter, a), CombatEngineTests.Encounter(active).Turn!.MovementSpent);
        var duplicate = command with { CommandId = Guid.NewGuid(), ExpectedRevision = active.Revision, AssetChange = activation with { Id = "another" } };
        Assert.Equal("relic_release_already_active", (await service.Execute(campaign, gm, duplicate)).Error);
        Assert.Equal(JsonSerializer.Serialize(active), JsonSerializer.Serialize(await Read()));
        foreach (var actor in new[] { a, b })
            await Execute(CampaignAction.Combat, combat: new(CombatAction.EndTurn, ActorId: actor, Reason: "Fixture"));
        var maintained = await Read();
        Assert.Equal(before.Timeline!.Seconds + 10, maintained.Timeline!.Seconds);
        Assert.Equal(960m, CombatEngineTests.Character(maintained, a).CurrentEnergy);
        Assert.True(Assert.Single(maintained.Assets!.Bonds!).Release);
        Assert.Equal(before.Timeline!.Seconds + 15, Assert.Single(maintained.Timeline!.Effects!).NextMaintenanceAt);
        var stop = new CampaignCommand(Guid.NewGuid(), maintained.Revision, CampaignAction.Assets, TargetId: a,
            AssetChange: StopRelease(a));
        Assert.True((await service.PreviewAssets(campaign, gm, stop)).IsSuccess);
        Assert.Equal(JsonSerializer.Serialize(maintained), JsonSerializer.Serialize(await Read()));
        var stops = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(campaign, gm, stop)));
        Assert.All(stops, r => Assert.True(r.IsSuccess, r.Error));
        var ended = await Read();
        Assert.Equal(maintained.Revision + 1, ended.Revision);
        Assert.Equal(960m, CombatEngineTests.Character(ended, a).CurrentEnergy);
        Assert.Equal(CombatEngineTests.Encounter(maintained).Turn, CombatEngineTests.Encounter(ended).Turn);
        Assert.False(Assert.Single(ended.Assets!.Bonds!).Release);
        Assert.Equal(InstanceStatus.Ended, Assert.Single(ended.Assets.Instances!).Status);
        Assert.Empty(ended.Timeline!.Effects!);
        Assert.True((await service.Execute(campaign, gm, command)).IsSuccess);
        Assert.Equal(JsonSerializer.Serialize(ended), JsonSerializer.Serialize(await Read()));
        if (!indefinite) return;
        var hp = CombatEngineTests.Character(ended, b).CurrentHp;
        var instantCommand = new CampaignCommand(Guid.NewGuid(), ended.Revision, CampaignAction.Assets, TargetId: a,
            AssetChange: activation with
            {
                Id = "instant-root",
                DefinitionId = instant.Id,
                ScheduleRequest = null,
                Targets = [b],
                ImmediateTargets = [new(0, b)]
            });
        Assert.True((await service.PreviewAssets(campaign, gm, instantCommand)).IsSuccess);
        Assert.Equal(JsonSerializer.Serialize(ended), JsonSerializer.Serialize(await Read()));
        var instantReplays = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(campaign, gm, instantCommand)));
        Assert.All(instantReplays, r => Assert.True(r.IsSuccess, r.Error));
        var instantEnded = await Read();
        Assert.Equal(ended.Revision + 1, instantEnded.Revision);
        Assert.Equal(940m, CombatEngineTests.Character(instantEnded, a).CurrentEnergy);
        Assert.Equal(hp - 5, CombatEngineTests.Character(instantEnded, b).CurrentHp);
        Assert.False(Assert.Single(instantEnded.Assets!.Bonds!).Release);
        Assert.Equal(InstanceStatus.Ended, instantEnded.Assets.Instances!.Single(i => i.Id == "instant-root").Status);
        foreach (var turnActor in new[] { a, b })
            await Execute(CampaignAction.Combat, combat: new(CombatAction.EndTurn, ActorId: turnActor, Reason: "Fixture"));
        ended = await Read();
        // Jogador não escolhe custos, agenda, alvos nem escopo. O servidor usa a revisão
        // de combate, os dados visíveis e o próprio portador como alvo.
        var controller = new CampaignCommand(Guid.NewGuid(), CombatProjection.Revision(ended, player.Id, encounter.Id), CampaignAction.Assets,
            TargetId: a, AssetChange: new(AssetAction.ActivateRelicRelease, Id: "controller-root", CharacterId: a, Reason: "Fixture",
                DefinitionId: simple.Id, DefinitionVersion: simple.Version, BondId: "bond"));
        Assert.Equal("forbidden", (await service.Execute(campaign, player, controller with { AssetChange = controller.AssetChange! with { Targets = [b] } })).Error);
        Assert.Equal("forbidden", (await service.PreviewAssets(campaign, player, controller with { AssetChange = controller.AssetChange! with { ScheduleRequest = new(20, 5) } })).Error);
        Assert.Equal("forbidden", (await service.Execute(campaign, player, controller with { TargetId = b, AssetChange = controller.AssetChange! with { CharacterId = b } })).Error);
        Assert.True((await service.PreviewAssets(campaign, player, controller)).IsSuccess);
        Assert.Equal(JsonSerializer.Serialize(ended), JsonSerializer.Serialize(await Read()));
        var controllerReplays = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(campaign, player, controller)));
        Assert.All(controllerReplays, r => Assert.True(r.IsSuccess, r.Error));
        var controlled = await Read();
        Assert.Equal(920m, CombatEngineTests.Character(controlled, a).CurrentEnergy);
        Assert.Equal(ended.Revision + 1, controlled.Revision);
        Assert.True(Assert.Single(controlled.Assets!.Bonds!).Release);
        Assert.Equal(a, Assert.Single(controlled.Assets.Instances!.Single(i => i.Id == "controller-root").Targets));
        await Execute(CampaignAction.Combat, combat: new(CombatAction.End, Reason: "Fixture"));
        var outside = await Read();
        var controllerStop = new CampaignCommand(Guid.NewGuid(), outside.Characters.Single(c => c.Id == a).Revision, CampaignAction.Assets,
            TargetId: a, AssetChange: StopRelease(a) with { Id = "controller-root" });
        Assert.True((await service.PreviewAssets(campaign, player, controllerStop)).IsSuccess);
        Assert.Equal(JsonSerializer.Serialize(outside), JsonSerializer.Serialize(await Read()));
        var controllerStops = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => service.Execute(campaign, player, controllerStop)));
        Assert.All(controllerStops, r => Assert.True(r.IsSuccess, r.Error));
        var finished = await Read();
        Assert.Equal(outside.Revision + 1, finished.Revision);
        Assert.Equal(920m, CombatEngineTests.Character(finished, a).CurrentEnergy);
        Assert.False(Assert.Single(finished.Assets!.Bonds!).Release);
        Assert.Equal(InstanceStatus.Ended, finished.Assets.Instances!.Single(i => i.Id == "controller-root").Status);
        Assert.Empty(finished.Timeline!.Effects!);
    }

    [PostgresFact]
    public async Task TypedReleaseManualBypassRejectsWithoutStateOrReceiptInRealService()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System).Provision(
            $"release-guard-{Guid.NewGuid():N}@dualidade.test", "Mestre sintético", "fixture_password_only_42!");
        var store = new CampaignStore(db);
        var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Fixture de Liberação", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<CampaignAck> Execute(CampaignAction action, AssetChange? change = null, Guid? target = null, SheetChange? sheet = null)
        {
            var result = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, action,
                Name: "Fixture", TargetId: target, SheetChange: sheet, AssetChange: change is null ? null : change with { Reason = "Fixture" }));
            Assert.True(result.IsSuccess, result.Error);
            return result.Value!;
        }
        var bearer = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        await Execute(CampaignAction.ChangeSheet, target: bearer, sheet: new(SheetAction.Initialize));
        foreach (var change in Setup(bearer)) await Execute(CampaignAction.Assets, change);
        var release = RelicDefinition("release") with
        {
            Category = ManifestationCategory.Release,
            Activation = new(ActivationKind.Active, ActionCost: "movement"),
            Duration = new(Unit: "manual"),
            EnergyPolicyIds = ["release-pay"]
        };
        await Execute(CampaignAction.Assets, Import(release));
        await Execute(CampaignAction.Assets, new(AssetAction.StartScope, Id: "scope"));
        var initial = await Read();
        var stable = JsonSerializer.Serialize(initial);
        foreach (var change in new[] { new AssetChange(AssetAction.SetRelease, Id: "bond", Release: true, Reason: "Fixture"),
            Use("bypass", release.Id, bearer, "bond") })
        {
            var input = new CampaignCommand(Guid.NewGuid(), initial.Revision, CampaignAction.Assets, AssetChange: change);
            Assert.Equal("release_executor_required", (await service.PreviewAssets(campaign, gm, input)).Error);
            Assert.Equal("release_executor_required", (await service.Execute(campaign, gm, input)).Error);
            await using var tx = await store.Begin(campaign, default);
            Assert.Null(await tx.FindReceipt(gm.Id, input.CommandId, default));
        }
        var saved = await Read();
        Assert.Equal(stable, JsonSerializer.Serialize(saved));
        Assert.False(Assert.Single(saved.Assets!.Bonds!).Release);
        Assert.Empty(saved.Assets.Instances ?? []);
    }

    [PostgresFact]
    public async Task OriginGuardsPersistThroughPreviewConfirmationAndReplay()
    {
        await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("DUALIDADE_TEST_DB")!);
        await new PostgresStore(db).Migrate();
        var gm = await new AccountStore(db, new PasswordHasher<UserIdentity>(), TimeProvider.System).Provision(
            $"origin-{Guid.NewGuid():N}@dualidade.test", "Mestre sintético", "fixture_password_only_42!");
        var store = new CampaignStore(db);
        var service = new CampaignService(store, new Codec(), TimeProvider.System);
        var campaign = await store.Create(gm.Id, Guid.NewGuid(), "Fixture de origem", default);
        async Task<CampaignState> Read() { await using var tx = await store.Begin(campaign, default); return tx.State; }
        async Task<CampaignAck> Execute(CampaignAction action, AssetChange? change = null, Guid? target = null, SheetChange? sheet = null)
        {
            var result = await service.Execute(campaign, gm, new(Guid.NewGuid(), (await Read()).Revision, action,
                Name: "Fixture", TargetId: target, SheetChange: sheet, AssetChange: change is null ? null : change with { Reason = "Fixture" }));
            Assert.True(result.IsSuccess, result.Error);
            return result.Value!;
        }
        var bearer = (await Execute(CampaignAction.CreateCharacter)).CreatedId!.Value;
        await Execute(CampaignAction.ChangeSheet, target: bearer, sheet: new(SheetAction.Initialize));
        foreach (var change in Setup(bearer)) await Execute(CampaignAction.Assets, change);
        await Execute(CampaignAction.Assets, Import(Innate(), RelicDefinition(), Innate("imposition") with { Category = ManifestationCategory.Expansion }));
        await Execute(CampaignAction.Assets, new(AssetAction.StartScope, Id: "scope"));
        var initial = await Read();
        var stable = JsonSerializer.Serialize(initial);
        var rejected = new[] {
            (Import(Innate("fake") with { Origin = new(EntityKind.Character, TechniqueId: "tech-one") }), "manifestation_origin_mismatch"),
            (Use("fake-bond", "innate", bearer, "bond"), "manifestation_access_denied"),
            (Use("fake-imposition", "imposition", bearer), "imposition_executor_required") };
        foreach (var (change, error) in rejected)
        {
            var input = new CampaignCommand(Guid.NewGuid(), initial.Revision, CampaignAction.Assets, AssetChange: change);
            Assert.Equal(error, (await service.PreviewAssets(campaign, gm, input)).Error);
            Assert.Equal(error, (await service.Execute(campaign, gm, input)).Error);
            await using var tx = await store.Begin(campaign, default);
            Assert.Null(await tx.FindReceipt(gm.Id, input.CommandId, default));
        }
        Assert.Equal(stable, JsonSerializer.Serialize(await Read()));
        var valid = new CampaignCommand(Guid.NewGuid(), initial.Revision, CampaignAction.Assets, AssetChange: Use("valid", "relic-use", bearer, "bond"));
        Assert.True((await service.PreviewAssets(campaign, gm, valid)).IsSuccess);
        Assert.Equal(stable, JsonSerializer.Serialize(await Read()));
        var ack = await service.Execute(campaign, gm, valid);
        Assert.True(ack.IsSuccess, ack.Error);
        var saved = await Read();
        var replay = await new CampaignService(new CampaignStore(db), new Codec(), TimeProvider.System).Execute(campaign, gm, valid);
        Assert.True(replay.IsSuccess, replay.Error);
        Assert.Equal(ack.Value, replay.Value);
        Assert.Equal(initial.Revision + 1, saved.Revision);
        Assert.Equal("bond", Assert.Single(saved.Assets!.Instances!).BondId);
        Assert.Equal("soul-one", saved.Assets.Ownership!.Single(o => o.TechniqueId == "tech-one").SoulId);
        Assert.Equal(JsonSerializer.Serialize(saved), JsonSerializer.Serialize(await Read()));
    }
}
