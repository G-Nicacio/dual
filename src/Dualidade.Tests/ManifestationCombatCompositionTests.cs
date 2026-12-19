using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class ManifestationCombatCompositionTests
{
    private static readonly Guid A = CombatEngineTests.A, B = CombatEngineTests.B;
    private static CampaignState Fixture(decimal energy = 1000, bool frozen = false, StructuredEffect[]? effects = null)
    {
        var caster = CombatEngineTests.Sheet();
        caster = caster with { CurrentEnergy = energy, Resources = caster.Resources! with { Policies = [new("pay", "Fixture", "v1", EnergyCategory.Conventional, 20, SurchargeApplies: false, Source: "Fixture")] } };
        var target = CombatEngineTests.Sheet();
        var state = new CampaignState(Guid.NewGuid(), "Duelo sintético", 0, [],
            [new(A, "A", "", "", "", true, null, Sheet: caster), new(B, "B", "", "", "", true, null, Sheet: target)],
            [], [], [], [], [], [], [], Timeline: new());
        var definition = new ManifestationDefinition("fixture", "v1", "Fixture", "Fixture", "Fixture", ManifestationCategory.Special,
            new(EntityKind.Character), new([], Eligible: true, Known: true), new(ActivationKind.Active), new(), new(),
            effects ?? [new(0, EffectOperation.Damage, "always", "Fixture", 30)], "Fixture", true, EnergyPolicyIds: ["pay"]);
        var imported = AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.ImportCatalog, Reason: "Fixture", Catalog: new(Manifestations: [definition])));
        Assert.True(imported.IsSuccess, imported.Error);
        var created = CombatEngine.Apply(imported.Value!, Guid.NewGuid(), new(CombatAction.Create, Name: "Duelo", Reason: "Fixture",
            Profiles: [CombatEngineTests.Profile(A), CombatEngineTests.Profile(B, x: 1)]), "fixture-seed");
        Assert.True(created.IsSuccess, created.Error);
        var started = CombatEngineTests.Do(created.Value!, new(CombatAction.Start, PhysicalRolls: [new(20, 20), new(20, 1)]));
        if (!frozen) return started;
        // Simular congelamento posterior à entrada, sem antecipar o executor de Trwanie.
        var sheet = CombatEngineTests.Character(started, B);
        return started with
        {
            Characters = started.Characters.Select(c => c.Id == B ? c with
            {
                Sheet = sheet with { Resources = sheet.Resources! with { Health = sheet.Resources!.Health! with { Frozen = true } } }
            } : c).ToList()
        };
    }
    private static AssetChange Activation(CampaignState state) => new(AssetAction.RecordManifestation, Id: "instance", Reason: "Fixture", CharacterId: A,
        DefinitionId: "fixture", ScopeId: CombatEngineTests.Encounter(state).ScopeId, Targets: [B], ResolutionOutcome: "success");
    private static DamageResolution Damage(decimal gross = 30, decimal mitigation = .5m) =>
        CombatMath.Damage([new(DamageType.Radiant, gross)], [], [new("fixture", "fixture", mitigation)], 70).Value!;
    private static Result<CampaignState> Prepare(CampaignState state, Guid command, DamageResolution? damage = null, long? revision = null, AssetChange? activation = null) =>
        ManifestationCombatRules.PrepareResolvedImpact(state, revision ?? state.Revision, command, CombatEngineTests.Encounter(state).Id,
            activation ?? Activation(state), CombatCost.Bonus, B, damage ?? Damage(), DamageSourceNature.Divine);
    private static string Snapshot(CampaignState state) => JsonSerializer.Serialize(state);
    private static void Rejected(CampaignState state, string expected, DamageResolution? damage = null, long? revision = null, AssetChange? activation = null)
    {
        var snapshot = Snapshot(state);
        var rejected = Prepare(state, Guid.NewGuid(), damage, revision, activation);
        Assert.Equal(expected, rejected.Error);
        Assert.Null(rejected.Value);
        Assert.Equal(snapshot, Snapshot(state));
    }

    [Fact]
    public void ActionPaymentAndImpactUseOneDeterministicCandidateWithSource()
    {
        var original = Fixture();
        var before = Snapshot(original);
        var command = Guid.NewGuid();
        var result = Prepare(original, command);
        Assert.True(result.IsSuccess, result.Error);
        var next = result.Value!;
        Assert.Equal(before, Snapshot(original));
        Assert.Equal(Snapshot(next), Snapshot(Prepare(original, command).Value!));
        Assert.Equal(original.Revision, next.Revision);
        Assert.False(CombatEngineTests.Encounter(next).Turn!.BonusAvailable);
        Assert.True(CombatEngineTests.Encounter(next).Turn!.MainAvailable);
        Assert.Equal(CombatEngineTests.Encounter(original).RandomCursor, CombatEngineTests.Encounter(next).RandomCursor);
        Assert.Equal(980, CombatEngineTests.Character(next, A).CurrentEnergy);
        Assert.Equal(55, CombatEngineTests.Character(next, B).CurrentHp);
        var instance = Assert.Single(next.Assets!.Instances!);
        Assert.Equal(new[] { 0 }, instance.AppliedEffectOrders);
        Assert.Equal(new ImmediateEffectTarget(0, B), Assert.Single(instance.ImmediateTargets!));
        Assert.Equal(command, instance.ActivationTrace!.CommandId);
        var wound = Assert.Single(CombatEngineTests.Character(next, B).Resources!.Health!.Parcels!);
        Assert.Equal(15, wound.Applied);
        Assert.Equal(new DamageComponentSource(A, "instance", "fixture", "v1", DamageSourceNature.Divine), wound.Impact!.Source);
        Assert.Equal(DamageType.Radiant, wound.Impact!.Type);
        Assert.Equal(2, next.Assets.History!.Count(h => h.CommandId == command));
    }

    [Fact]
    public void InvalidRevisionOrUnavailableActionCannotPayOrApplyImpact()
    {
        var state = Fixture();
        Rejected(state, "stale_revision", revision: state.Revision - 1);
        var spent = CombatActionRules.PrepareTurnAction(state, state.Revision, CombatEngineTests.Encounter(state).Id, A, CombatCost.Bonus).Value!;
        var snapshot = Snapshot(spent);
        var failure = Prepare(spent, Guid.NewGuid());
        Assert.False(failure.IsSuccess);
        Assert.Null(failure.Value);
        Assert.Equal(snapshot, Snapshot(spent));
    }

    [Fact]
    public void InsufficientEnergyDiscardsActionCandidate()
    {
        Rejected(Fixture(energy: 1), "insufficient_energy");
    }

    [Fact]
    public void FailedImpactDiscardsActionAndPaymentCandidates()
    {
        var frozen = Fixture(frozen: true); var queued = Prepare(frozen, Guid.NewGuid()); Assert.True(queued.IsSuccess, queued.Error);
        Assert.Equal(CombatEngineTests.Character(frozen, B).CurrentHp, CombatEngineTests.Character(queued.Value!, B).CurrentHp);
        Assert.Single(CombatEngineTests.Character(queued.Value!, B).Resources!.Health!.Trwanie!.Impacts);
        Rejected(Fixture(), "invalid_combat_damage", Damage() with { Final = 16 });
    }

    [Fact]
    public void UnsupportedEffectOrMismatchedAmountOrTargetFailClosed()
    {
        Rejected(Fixture(), "manifestation_commit_requires_arbitration", Damage(gross: 31));
        Rejected(Fixture(effects: [new(0, EffectOperation.Manual, "always", "Fixture")]), "manifestation_commit_requires_arbitration");
        var state = Fixture();
        Rejected(state, "invalid_manifestation_commit", activation: Activation(state) with { Targets = [A] });
        Rejected(state, "catalog_scope_unavailable", activation: Activation(state) with { ScopeId = "other" });
    }

    [Fact]
    public void ZeroResolvedDamageStillPaysOnceAndDoesNotInventWound()
    {
        var state = Fixture();
        var result = Prepare(state, Guid.NewGuid(), Damage(mitigation: 1));
        Assert.True(result.IsSuccess, result.Error);
        var next = result.Value!;
        Assert.Equal(980, CombatEngineTests.Character(next, A).CurrentEnergy);
        Assert.Equal(70, CombatEngineTests.Character(next, B).CurrentHp);
        Assert.Empty(CombatEngineTests.Character(next, B).Resources!.Health!.Parcels!);
        Assert.False(CombatEngineTests.Encounter(next).Turn!.BonusAvailable);
        Assert.Equal(new[] { 0 }, Assert.Single(next.Assets!.Instances!).AppliedEffectOrders);
    }
}
