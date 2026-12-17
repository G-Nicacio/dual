using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class ManifestationCommitTests
{
    private static readonly Guid Caster = Guid.NewGuid(), Target = Guid.NewGuid();
    private static EnergyPolicy Policy(string id = "pay", decimal cost = 20) => new(id, id, "test-1", EnergyCategory.Conventional, cost,
        SurchargeApplies: false, Source: "Fixture");
    private static StructuredEffect Damage(int order = 0, string result = "always") => new(order, EffectOperation.Damage, result, "Fixture damage", 3);
    private static StructuredEffect Energy(decimal amount) => new(1, EffectOperation.Energy, "always", "Fixture energy", amount);
    private static ManifestationDefinition Definition(StructuredEffect[] effects, string[]? policies = null) => new("power", "test-1", "Fixture", "Fixture", "Fixture",
        ManifestationCategory.Special, new(EntityKind.Character), new([], Eligible: true, Known: true),
        new(ActivationKind.Active), new(), new(), effects, "Fixture", true, EnergyPolicyIds: policies ?? ["pay"]);
    private static SheetState Sheet()
    {
        var sheet = SheetRules.Create() with { Secrets = new(EnergyStock: 10000), CurrentHp = 23, CurrentEnergy = 100 };
        return sheet with { Resources = new(ControlOverride: 1, Health: HealthRules.Initialize(sheet), Policies: [Policy(), Policy("other", 30)]) };
    }
    private static CampaignState Fixture(ManifestationDefinition definition)
    {
        var state = new CampaignState(Guid.NewGuid(), "Fixture", 7, [],
            [new(Caster, "Caster", "", "", "", false, null, Sheet: Sheet()), new(Target, "Target", "", "", "", false, null, Sheet: Sheet())],
            [], [], [], [], [], [], [], Timeline: new(), Assets: new());
        state = Apply(state, new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [definition])));
        return Apply(state, new(AssetAction.StartScope, Id: "scope"));
    }
    private static CampaignState Apply(CampaignState state, AssetChange change)
    {
        var result = AssetEngine.Apply(state, Guid.NewGuid(), change with { Reason = "Fixture" });
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }
    private static AssetChange Activate() => new(AssetAction.RecordManifestation, Id: "instance", Reason: "Fixture", CharacterId: Caster,
        DefinitionId: "power", ScopeId: "scope", Targets: [Target], ResolutionOutcome: "success");
    private static SheetState At(CampaignState state, Guid id) => state.Characters.Single(c => c.Id == id).Sheet!;
    private static string Snapshot(CampaignState state) => JsonSerializer.Serialize(state);

    [Fact]
    public void TypedVoxCannotBypassTheFutureExecutorViaGenericManualActivation()
    {
        var definition = Definition([Damage()]) with { Category = ManifestationCategory.Vox, VoxGrade = 1 };
        var state = Fixture(definition);
        var before = Snapshot(state);
        var result = AssetEngine.Apply(state, Guid.NewGuid(), Activate());
        Assert.Equal("vox_executor_pending", result.Error);
        Assert.Equal(before, Snapshot(state));
    }

    [Fact]
    public void PurePaymentUsesTheExistingPolicyEngineAndDoesNotChangeInput()
    {
        var definition = Definition([Damage()]);
        var sheet = Sheet();
        var before = JsonSerializer.Serialize(sheet);
        var result = ManifestationPaymentRules.Prepare(sheet, definition, 0);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(20m, result.Value!.Outcome.OwnCost);
        Assert.Equal(80m, result.Value.Outcome.Sheet.CurrentEnergy);
        Assert.Equal(Policy(), Assert.Single(result.Value.Policies));
        Assert.Equal(before, JsonSerializer.Serialize(sheet));
        Assert.Equal("energy_policy_unavailable", ManifestationPaymentRules.Prepare(sheet, definition with { EnergyPolicyIds = ["pay", "absent"] }, 0).Error);
        Assert.Equal("insufficient_energy", ManifestationPaymentRules.Prepare(sheet with { CurrentEnergy = 25 }, definition with { EnergyPolicyIds = ["pay", "other"] }, 0).Error);
        Assert.Equal(before, JsonSerializer.Serialize(sheet));
        var free = ManifestationPaymentRules.Prepare(sheet, definition with { EnergyPolicyIds = [] }, 0);
        Assert.True(free.IsSuccess);
        Assert.Same(sheet, free.Value!.Outcome.Sheet);
        Assert.Empty(free.Value.Policies);
    }

    [Fact]
    public void CandidateReusesActivationAndOrderedEffectsAndCanBeRecomputedWithoutMutatingInput()
    {
        var state = Fixture(Definition([Energy(-5), Damage()]));
        var before = Snapshot(state);
        var command = Guid.NewGuid();
        ImmediateEffectTarget[] targets = [new(0, Target), new(1, Target)];
        var first = ManifestationCommitRules.ResolveImmediate(state, state.Revision, command, Activate(), targets);
        var second = ManifestationCommitRules.ResolveImmediate(state, state.Revision, command, Activate(), targets);
        Assert.True(first.IsSuccess, first.Error);
        Assert.True(second.IsSuccess, second.Error);
        var next = first.Value!;
        Assert.Equal(before, Snapshot(state));
        Assert.Equal(Snapshot(next), Snapshot(second.Value!));
        Assert.Equal(80m, At(next, Caster).CurrentEnergy);
        Assert.Equal(20m, At(next, Target).CurrentHp);
        Assert.Equal(95m, At(next, Target).CurrentEnergy);
        var instance = Assert.Single(next.Assets!.Instances!);
        Assert.Equal(new[] { 0, 1 }, instance.AppliedEffectOrders);
        Assert.Equal(command, instance.ActivationTrace!.CommandId);
        Assert.Equal(3, next.Assets.History!.Count(h => h.CommandId == command));
        Assert.Equal("manifestation_unavailable", ManifestationCommitRules.ResolveImmediate(next, next.Revision, command, Activate(), targets).Error);
    }

    [Fact]
    public void FailureAfterDamageDoesNotReturnAnyPartialCandidate()
    {
        var state = Fixture(Definition([Damage(), Energy(-101)]));
        var before = Snapshot(state);
        var result = ManifestationCommitRules.ResolveImmediate(state, state.Revision, Guid.NewGuid(), Activate(), [new(0, Target), new(1, Target)]);
        Assert.Equal("insufficient_energy", result.Error);
        Assert.Null(result.Value);
        Assert.Equal(before, Snapshot(state));
        Assert.Empty(state.Assets!.Instances ?? []);
    }

    [Fact]
    public void StaleMissingDuplicatedReorderedOrUnauthorizedTargetsDoNotChangeState()
    {
        var state = Fixture(Definition([Damage(), Energy(-5)]));
        var before = Snapshot(state);
        var command = Guid.NewGuid();
        Assert.Equal("stale_revision", ManifestationCommitRules.ResolveImmediate(state, state.Revision - 1, command, Activate(), []).Error);
        foreach (var targets in new ImmediateEffectTarget[][] { [new(0, Target)], [new(0, Target), new(0, Target)], [new(1, Target), new(0, Target)] })
            Assert.Equal("invalid_manifestation_commit", ManifestationCommitRules.ResolveImmediate(state, state.Revision, command, Activate(), targets).Error);
        Assert.Equal("invalid_manifestation_target", ManifestationCommitRules.ResolveImmediate(state, state.Revision, command, Activate(),
            [new(0, Target), new(1, Guid.NewGuid())]).Error);
        Assert.Equal(before, Snapshot(state));
    }

    [Fact]
    public void UnresolvedEffectFailsClosedAndNonMatchingEffectsAreNotExecuted()
    {
        var state = Fixture(Definition([Damage(), new(1, EffectOperation.Manual, "always", "Unresolved fixture")]));
        var before = Snapshot(state);
        Assert.Equal("manifestation_commit_requires_arbitration", ManifestationCommitRules.ResolveImmediate(state, state.Revision, Guid.NewGuid(), Activate(), [new(0, Target)]).Error);
        Assert.Equal(before, Snapshot(state));
        state = Fixture(Definition([Damage(), new(1, EffectOperation.Manual, "failure", "Unresolved fixture")]));
        var result = ManifestationCommitRules.ResolveImmediate(state, state.Revision, Guid.NewGuid(), Activate(), [new(0, Target)]);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(new[] { 0 }, Assert.Single(result.Value!.Assets!.Instances!).AppliedEffectOrders);
    }
}
