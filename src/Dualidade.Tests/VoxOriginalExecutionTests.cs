using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class VoxOriginalExecutionTests
{
    private static readonly Guid A = CombatEngineTests.A, B = CombatEngineTests.B;
    private const string Group = "fixture-original-mastery";
    private const string Id = "fixture-original";
    private static ManifestationDefinition Definition() => new(Id, "v1", "Fixture original", "Fixture", "Fixture",
        ManifestationCategory.VoxZero, new(EntityKind.Character), new([], MasteryId: Group, Eligible: true),
        new(ActivationKind.Active, ActionCost: "main"), new(), new(Unit: "manual"),
        [new(0, EffectOperation.Manual, "always", "Fixture consequence")], "Fixture", true,
        EnergyPolicyIds: ["original-cost"], VoxOriginalCreatorId: A);

    private static SheetState Sheet(bool registered = true, decimal balance = 1000) => CombatEngineTests.Sheet(level: 10) with
    {
        CurrentEnergy = balance,
        RacialIdentity = new(RacialOrigin.Human, RacialEnergyNature.Human, null, "fixture"),
        Masteries = [new("vox", 5, 0)],
        VoxKnowledge = new([], registered ? new(A, new(Id, "v1"), Group, "Fixture research") : null),
        Resources = CombatEngineTests.Sheet(level: 10).Resources! with
        {
            Policies = [new("original-cost", "Fixture", "v1", EnergyCategory.Vox, 100, Source: "Fixture", ManifestationId: Id)]
        }
    };

    private static CampaignState Fixture(ManifestationDefinition d, SheetState? sheet = null, bool combat = false)
    {
        var state = new CampaignState(Guid.NewGuid(), "Fixture", 7, [],
            [new(A, "A", "", "", "", true, null, Sheet: sheet ?? Sheet()), new(B, "B", "", "", "", true, null, Sheet: Sheet(false))],
            [], [], [], [], [], [], [], Timeline: new());
        state = Apply(state, new(AssetAction.ImportCatalog, Reason: "Fixture", Catalog: new(Manifestations: [d])));
        if (!combat) return Apply(state, new(AssetAction.StartScope, Id: "scope", Reason: "Fixture"));
        var created = CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.Create, Name: "Fixture", Reason: "Fixture",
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

    private static AssetChange Cast(CampaignState state, string id = "cast") => new(AssetAction.CastOriginalVox,
        Id: id, Reason: "Fixture", CharacterId: A, DefinitionId: Id, DefinitionVersion: "v1", Targets: [B],
        ScopeId: state.Assets!.Scopes!.Single(s => s.End is null).Id);

    private static void Reject(CampaignState state, AssetChange change, string error)
    {
        var before = JsonSerializer.Serialize(state);
        var result = AssetEngine.Apply(state, Guid.NewGuid(), change);
        Assert.Equal(error, result.Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void OriginalMasteryUsesSameBudgetButRemainsIndividualAndReserved()
    {
        var sheet = Sheet();
        var costs = new[] { 0, 1, 2, 3, 4, 5 };
        var buy = new SheetChange(SheetAction.BuyMastery, MasteryId: Group, Rank: 2);
        var result = SheetRules.Change(sheet, buy, true, [], costs);
        Assert.True(result.IsSuccess, result.Error);
        var next = result.Value!;
        Assert.Equal(3, SheetRules.Spent(next).Masteries);
        Assert.Equal(5, next.Masteries.Single(m => m.GroupId == "vox").Rank);
        Assert.Equal(2, next.Masteries.Single(m => m.GroupId == Group).Rank);
        Assert.True(SheetRules.Validate(next).IsSuccess);
        Assert.DoesNotContain(Group, JsonSerializer.Serialize(SheetRules.Project(next, false)));
        Assert.Contains(Group, JsonSerializer.Serialize(SheetRules.Project(next, true)));
        Assert.Equal("invalid_mastery", SheetRules.Change(sheet, buy, false, [], costs).Error);
        Assert.Equal("invalid_mastery", SheetRules.Change(Sheet(false), buy, true, [], costs).Error);
        var xp = SheetRules.Change(next, new(SheetAction.GrantExperience, MasteryExperience: 17, RelevantMasteries: [Group], Reason: "Fixture"), true, [], costs);
        Assert.True(xp.IsSuccess, xp.Error);
        Assert.Equal(17L, xp.Value!.Masteries.Single(m => m.GroupId == Group).Experience);
    }

    [Fact]
    public void AuthorCastUsesPrivatePolicyAndPersistsRankAndArbitration()
    {
        var sheet = Sheet() with { Masteries = [new("vox", 5, 0), new(Group, 2, 0)] };
        var state = Fixture(Definition(), sheet);
        var before = JsonSerializer.Serialize(state);
        var next = Apply(state, Cast(state));
        Assert.Equal(before, JsonSerializer.Serialize(state));
        var instance = Assert.Single(next.Assets!.Instances!);
        Assert.Equal(100m, instance.OwnCostPaid);
        Assert.Equal(2, instance.VoxOriginalMasteryRank);
        Assert.Equal(900m, CombatEngineTests.Character(next, A).CurrentEnergy);
        Assert.Equal(Id, Assert.Single(CombatEngineTests.Character(next, A).Resources!.ManifestationOverloads!).ManifestationId);
        Assert.Empty(AssetProjection.Project(next, Guid.NewGuid(), false).Instances);
        var applied = Apply(next, new(AssetAction.ApplyManifestationEffect, Id: instance.Id, Reason: "Fixture", EffectOrder: 0, ManualAcknowledgement: true));
        Assert.Equal(new[] { 0 }, Assert.Single(applied.Assets!.Instances!).AppliedEffectOrders);
        Reject(applied, Cast(applied), "manifestation_unavailable");
    }

    [Fact]
    public void RegistrationAndPinAreRequiredAndGenericCastRemainsBlocked()
    {
        var d = Definition(); var state = Fixture(d);
        Reject(state, Cast(state) with { CharacterId = B, Targets = [A] }, "vox_original_access_denied");
        var unregistered = Fixture(d, Sheet(false));
        Reject(unregistered, Cast(unregistered), "vox_original_access_denied");
        Reject(state, Cast(state) with { Action = AssetAction.RecordManifestation }, "vox_executor_pending");
        Reject(state, Cast(state) with { Amount = 1 }, "invalid_vox_original_cast_command");
        Reject(state, Cast(state) with { DefinitionVersion = "v2" }, "manifestation_revision_pinned");
        var withoutPolicy = Fixture(d with { EnergyPolicyIds = [] });
        Reject(withoutPolicy, Cast(withoutPolicy), "vox_original_requires_adapter");
    }

    [Fact]
    public void CombatSpendsMainOnlyAfterSuccessfulPayment()
    {
        var poor = Fixture(Definition(), Sheet(balance: 20), combat: true);
        Reject(poor, Cast(poor), "insufficient_energy");
        Assert.True(CombatEngineTests.Encounter(poor).Turn!.MainAvailable);
        var state = Fixture(Definition(), combat: true);
        var next = Apply(state, Cast(state));
        Assert.False(CombatEngineTests.Encounter(next).Turn!.MainAvailable);
        Assert.True(CombatEngineTests.Encounter(next).Turn!.BonusAvailable);
        Assert.Equal(900m, CombatEngineTests.Character(next, A).CurrentEnergy);
    }

    [Fact]
    public void RevisionPreservesOriginalIdentityResearchAndMastery()
    {
        var d = Definition(); var v2 = d with { Version = "v2" };
        var sheet = Sheet() with { Masteries = [new("vox", 5, 0), new(Group, 3, 12)] };
        var state = Fixture(d, sheet);
        state = Apply(state, new(AssetAction.EndScope, Id: "scope", Reason: "Fixture"));
        state = Apply(state, new(AssetAction.ImportCatalog, Reason: "Fixture", Catalog: new(Manifestations: [v2])));
        var change = new SheetChange(SheetAction.ReviseVoxOriginal, Reason: "Fixture revision", VoxDefinition: new(Id, "v2"));
        var result = VoxLearningRules.Prepare(state, A, change, true);
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(sheet.VoxKnowledge!.Original! with { Definition = new(Id, "v2") }, result.Value!.VoxKnowledge!.Original);
        Assert.Equal(sheet.Masteries, result.Value!.Masteries);
        Assert.Equal("forbidden", VoxLearningRules.Prepare(state, A, change, false).Error);
        Assert.Equal("vox_original_revision_unavailable", VoxLearningRules.Prepare(state, B, change, true).Error);
    }
}
