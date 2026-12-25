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
        var costs = new[] { 0, 1, 1, 1, 1, 1 };
        var buy = new SheetChange(SheetAction.BuyMastery, MasteryId: Group, Rank: 2);
        var result = SheetRules.Change(sheet, buy, true, [], costs);
        Assert.True(result.IsSuccess, result.Error);
        var next = result.Value!;
        Assert.Equal(2, SheetRules.Spent(next).Masteries);
        Assert.Equal(5, next.Masteries.Single(m => m.GroupId == "vox").Rank);
        Assert.Equal(2, next.Masteries.Single(m => m.GroupId == Group).Rank);
        Assert.True(SheetRules.Validate(next).IsSuccess);
        Assert.DoesNotContain(Group, JsonSerializer.Serialize(SheetRules.Project(next, false)));
        Assert.Contains(Group, JsonSerializer.Serialize(SheetRules.Project(next, true)));
        Assert.Equal("invalid_mastery", SheetRules.Change(sheet, buy, false, [], costs).Error);
        Assert.Equal("invalid_mastery", SheetRules.Change(Sheet(false), buy, true, [], costs).Error);
        var progressed = next with { Masteries = next.Masteries.Select(m => m.GroupId == Group ? m with { Experience = 17, LearningPercent = 17 } : m).ToArray() };
        Assert.True(SheetRules.Validate(progressed).IsSuccess);
        Assert.DoesNotContain(Group, JsonSerializer.Serialize(SheetRules.Project(progressed, false)));
        Assert.Contains(Group, JsonSerializer.Serialize(SheetRules.Project(progressed, true)));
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

    private static CampaignState WithProperty(StructuredEffect effect)
    {
        var state = Fixture(Definition() with { Effects = [effect] });
        var property = new PropertyDefinition("dimensionality", "v1", "Dimensionalidade", PropertyType.Number,
            "", [EntityKind.Character], EraseBehavior.DefaultValue, "Fixture", DefaultValue: new(Number: 3));
        state = Apply(state, new(AssetAction.ImportCatalog, Reason: "Fixture", Catalog: new(Properties: [property])));
        return Apply(state, new(AssetAction.RegisterProperty, Reason: "Fixture", Property: new("dimension-b", B.ToString(),
            EntityKind.Character, property.Key, property.Version, Value: new(Number: 4))));
    }

    private static StructuredEffect EraseDimension(decimal? seconds = null) => new(0, EffectOperation.Property, "always",
        "Fixture", ReferenceId: "dimension-b", PropertyAction: PropertyAction.Erase, PropertyDurationSeconds: seconds);

    private static AssetChange Consequence() => new(AssetAction.ApplyManifestationEffect, Id: "cast", Reason: "Fixture", EffectOrder: 0);

    [Fact]
    public void OriginalPropertyUsesPinnedReferenceAndCampaignTimeThenRestores()
    {
        var state = WithProperty(EraseDimension(10));
        Reject(state, Cast(state) with { Targets = [] }, "invalid_manifestation_target");
        state = Apply(state, Cast(state));
        Assert.Equal(4m, PropertyRules.Read(state, state.Assets!.Properties!.Single())!.Number);
        Reject(state, Consequence() with { ExpiresAt = 999 }, "invalid_vox_original_effect_command");
        Reject(state, Consequence() with { CharacterId = A }, "invalid_manifestation_target");
        state = Apply(state, Consequence());
        Assert.Equal(3m, PropertyRules.Read(state, state.Assets!.Properties!.Single())!.Number);
        Assert.Equal(10m, state.Assets!.Properties!.Single().ExpiresAt);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Reject(state, Consequence(), "manifestation_effect_order");
        var advanced = ResourceEngine.Apply(state, Guid.NewGuid(), null, new(ResourceAction.AdvanceTime, Seconds: 10, Reason: "Fixture"));
        Assert.True(advanced.IsSuccess, advanced.Error);
        var next = advanced.Value!;
        Assert.Equal(4m, PropertyRules.Read(next, next.Assets!.Properties!.Single())!.Number);
        Assert.Null(next.Assets!.Properties!.Single().ExpiresAt);
    }

    [Fact]
    public void OriginalPropertyDoesNotReplaceExistingModificationAndCanBeRestoredManually()
    {
        var state = WithProperty(EraseDimension() with { PropertyAction = PropertyAction.EraseAndWrite, PropertyValue = new(Number: 2) });
        state = Apply(state, Cast(state));
        var altered = Apply(state, new(AssetAction.ChangeProperty, Id: "dimension-b", Reason: "Fixture",
            PropertyAction: PropertyAction.Write, Value: new(Number: 5)));
        Reject(altered, Consequence(), "vox_original_property_already_modified");
        Reject(altered, Cast(altered, "other"), "vox_original_property_already_modified");
        state = Apply(state, Consequence());
        Assert.Equal(2m, PropertyRules.Read(state, state.Assets!.Properties!.Single())!.Number);
        Assert.Null(state.Assets!.Properties!.Single().ExpiresAt);
        state = Apply(state, new(AssetAction.RestoreProperty, Id: "dimension-b", Reason: "Fixture"));
        Assert.Equal(4m, PropertyRules.Read(state, state.Assets!.Properties!.Single())!.Number);
    }

    [Fact]
    public void OriginalPropertyRejectsMalformedDefinitionAndWrongValueType()
    {
        Assert.False(AssetCatalogRules.ValidManifestation(Definition() with { Effects = [EraseDimension(0)] }));
        Assert.False(AssetCatalogRules.ValidManifestation(Definition() with { Effects = [EraseDimension() with { PropertyValue = new(Number: 2) }] }));
        var state = WithProperty(EraseDimension() with { PropertyAction = PropertyAction.Write, PropertyValue = new(Text: "wrong") });
        Reject(state, Cast(state), "invalid_property_value");
    }

    [Fact]
    public void OriginalIntegrityAffectsOnlyPinnedItemAndCannotBeRetargeted()
    {
        var effect = new StructuredEffect(0, EffectOperation.Integrity, "always", "Fixture", Amount: 25, ReferenceId: "copy-b");
        var state = Fixture(Definition() with { Effects = [effect] });
        var model = new ItemModel("fixture-item", "v1", "Fixture", ItemKind.Weapon, "Fixture", true, WeightKg: 1);
        state = Apply(state, new(AssetAction.ImportCatalog, Reason: "Fixture", Catalog: new(Items: [model])));
        state = Apply(state, new(AssetAction.CreateItem, Id: "copy-b", Reason: "Fixture", CharacterId: B, ModelId: model.Id, ModelVersion: model.Version));
        state = Apply(state, new(AssetAction.CreateItem, Id: "other", Reason: "Fixture", CharacterId: B, ModelId: model.Id, ModelVersion: model.Version));
        Reject(state, Cast(state) with { Targets = [] }, "invalid_manifestation_target");
        state = Apply(state, Cast(state));
        Reject(state, Consequence() with { Amount = 100 }, "invalid_vox_original_effect_command");
        state = Apply(state, Consequence());
        Assert.Equal(75m, state.Assets!.Items!.Single(i => i.Id == "copy-b").Integrity);
        Assert.Equal(100m, state.Assets!.Items!.Single(i => i.Id == "other").Integrity);
        Reject(state, Consequence(), "manifestation_effect_order");
    }

    [Theory]
    [InlineData(ActivationKind.Passive)]
    [InlineData(ActivationKind.Automatic)]
    public void NonActiveOriginalIsCatalogOnlyAndNeverSpendsMainOrEnergy(ActivationKind kind)
    {
        var state = Fixture(Definition() with { Activation = new(kind, ActionCost: "main") }, combat: true);
        Assert.True(CombatEngineTests.Encounter(state).Turn!.MainAvailable);
        Assert.Equal(1000m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Assert.Empty(AssetProjection.Project(state, Guid.NewGuid(), true).ExecutableOriginalDefinitions!);
        Assert.Null(AssetProjection.Project(state, Guid.NewGuid(), false).ExecutableOriginalDefinitions);
        Reject(state, Cast(state), "vox_original_requires_adapter");
        Reject(state, Cast(state) with { Action = AssetAction.RecordManifestation }, "vox_executor_pending");
        Assert.True(CombatEngineTests.Encounter(state).Turn!.MainAvailable);
        Assert.Equal(1000m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Assert.Empty(state.Assets!.Instances ?? []);
        Assert.Equal(new DefinitionPin(Id, "v1"), Assert.Single(AssetProjection.Project(Fixture(Definition()), Guid.NewGuid(), true).ExecutableOriginalDefinitions!));
    }

    private static StructuredEffect Seal(decimal? duration = null) => new(0, EffectOperation.SealCapability, "always", "Fixture",
        CapabilitySeal: new(B, "write", duration));

    private static CampaignState SealFixture(StructuredEffect effect)
    {
        var state = Fixture(Definition() with { Effects = [effect] });
        state = Apply(state, new(AssetAction.EndScope, Id: "scope", Reason: "Fixture"));
        var capability = new ManifestationDefinition("write", "v1", "Write", "Fixture", "Fixture", ManifestationCategory.Special,
            new(EntityKind.Character), new([], Eligible: true), new(ActivationKind.Active), new(), new(Unit: "manual"), [], "Fixture", true);
        state = Apply(state, new(AssetAction.ImportCatalog, Reason: "Fixture", Catalog: new(Manifestations: [capability, capability with { Id = "erase", Name = "Erase" }])));
        return Apply(state, new(AssetAction.StartScope, Id: "seal-scope", Reason: "Fixture"));
    }

    private static AssetChange OtherCast(CampaignState state, string definition, string id, Guid? character = null) => new(AssetAction.RecordManifestation,
        Id: id, Reason: "Fixture", CharacterId: character ?? B, DefinitionId: definition,
        ScopeId: state.Assets!.Scopes!.Single(s => s.End is null).Id);

    [Fact]
    public void SealBlocksOnlyPinnedCapabilityAndCharacterUntilExplicitRelease()
    {
        var state = SealFixture(Seal());
        Reject(state, Cast(state) with { Targets = [] }, "invalid_manifestation_target");
        state = Apply(state, Cast(state));
        Reject(state, Consequence() with { CharacterId = A }, "invalid_manifestation_target");
        state = Apply(state, Consequence());
        var seal = Assert.Single(state.Assets!.CapabilitySeals!);
        Assert.True(CapabilitySealRules.Blocked(state, B, "write"));
        Assert.False(CapabilitySealRules.Blocked(state, B, "erase"));
        Reject(state, OtherCast(state, "write", "blocked"), "capability_sealed");
        state = Apply(state, OtherCast(state, "erase", "erase-ok"));
        state = Apply(state, OtherCast(state, "write", "other-character", A));
        Reject(state, Consequence(), "manifestation_effect_order");
        Reject(state, Cast(state, "duplicate"), "capability_already_sealed");
        Assert.Null(AssetProjection.Project(state, Guid.NewGuid(), false).Private);
        Assert.Equal(seal, Assert.Single(AssetProjection.Project(state, Guid.NewGuid(), true).Private!.CapabilitySeals!));
        state = Apply(state, new(AssetAction.ReleaseCapabilitySeal, Id: seal.Id, Reason: "Fixture"));
        Assert.False(CapabilitySealRules.Blocked(state, B, "write"));
        Reject(state, new(AssetAction.ReleaseCapabilitySeal, Id: seal.Id, Reason: "Fixture"), "capability_seal_unavailable");
        state = Apply(state, OtherCast(state, "write", "released"));
        Assert.Contains(state.Assets!.Instances!, i => i.Id == "released");
    }

    [Fact]
    public void SealExpiresInCampaignTimeAndSurvivesDefinitionRevision()
    {
        var state = SealFixture(Seal(10));
        state = Apply(state, OtherCast(state, "write", "before-seal"));
        state = Apply(state, Cast(state));
        state = Apply(state, Consequence());
        Assert.Equal(InstanceStatus.Ended, state.Assets!.Instances!.Single(i => i.Id == "before-seal").Status);
        state = Apply(state, new(AssetAction.EndScope, Id: "seal-scope", Reason: "Fixture"));
        var revision = state.Assets!.Catalog!.Manifestations!.Single(d => d.Id == "write") with { Version = "v2" };
        state = Apply(state, new(AssetAction.ImportCatalog, Reason: "Fixture", Catalog: new(Manifestations: [revision])));
        state = Apply(state, new(AssetAction.StartScope, Id: "next-scope", Reason: "Fixture"));
        Reject(state, OtherCast(state, "write", "blocked-v2"), "capability_sealed");
        var advanced = ResourceEngine.Apply(state, Guid.NewGuid(), null, new(ResourceAction.AdvanceTime, Seconds: 10, Reason: "Fixture"));
        Assert.True(advanced.IsSuccess, advanced.Error);
        state = advanced.Value!;
        Assert.False(CapabilitySealRules.Blocked(state, B, "write"));
        state = Apply(state, OtherCast(state, "write", "v2-ok"));
        Assert.Equal("v2", state.Assets!.Instances!.Single(i => i.Id == "v2-ok").DefinitionVersion);
        Assert.Equal(InstanceStatus.Ended, state.Assets!.Instances!.Single(i => i.Id == "before-seal").Status);
    }

    [Fact]
    public void SealRejectsMalformedDefinitionAndMissingReference()
    {
        Assert.False(AssetCatalogRules.ValidManifestation(Definition() with { Effects = [Seal(0)] }));
        Assert.False(AssetCatalogRules.ValidManifestation(Definition() with { Effects = [Seal() with { Amount = 1 }] }));
        var state = SealFixture(Seal() with { CapabilitySeal = new(B, "unknown") });
        Reject(state, Cast(state), "capability_seal_reference_unavailable");
    }

    [Fact]
    public void RelativePropertyPinsExactlyOneDeclaredCharacterBeforePayment()
    {
        var effect = EraseDimension(10) with { ReferenceId = null, TargetProperty = new("dimensionality", "v1") };
        var state = WithProperty(effect);
        state = Apply(state, new(AssetAction.RegisterProperty, Reason: "Fixture", Property: new("dimension-a", A.ToString(),
            EntityKind.Character, "dimensionality", "v1", Value: new(Number: 5))));
        Reject(state, Cast(state) with { Targets = [] }, "vox_original_single_target_required");
        Reject(state, Cast(state) with { Targets = [A, B] }, "vox_original_single_target_required");
        var cast = Apply(state, Cast(state));
        var pinned = Assert.Single(Assert.Single(cast.Assets!.Instances!).Effects);
        Assert.Equal("dimension-b", pinned.ReferenceId);
        Assert.Null(pinned.TargetProperty);
        Assert.Equal(effect, Assert.Single(cast.Assets!.Catalog!.Manifestations!.Single(d => d.Id == Id).Effects));
        Reject(cast, Consequence() with { CharacterId = A }, "invalid_manifestation_target");
        cast = Apply(cast, Consequence());
        Assert.Equal(3m, PropertyRules.Read(cast, cast.Assets!.Properties!.Single(p => p.Id == "dimension-b"))!.Number);
        Assert.Equal(5m, PropertyRules.Read(cast, cast.Assets!.Properties!.Single(p => p.Id == "dimension-a"))!.Number);
        var alternate = Apply(state, Cast(state) with { Targets = [A] });
        alternate = Apply(alternate, Consequence());
        Assert.Equal(3m, PropertyRules.Read(alternate, alternate.Assets!.Properties!.Single(p => p.Id == "dimension-a"))!.Number);
        Assert.Equal(4m, PropertyRules.Read(alternate, alternate.Assets!.Properties!.Single(p => p.Id == "dimension-b"))!.Number);
    }

    [Fact]
    public void RelativePropertyRejectsMissingOrAmbiguousReferenceWithoutPayment()
    {
        var effect = EraseDimension() with { ReferenceId = null, TargetProperty = new("dimensionality", "v1") };
        Assert.False(AssetCatalogRules.ValidManifestation(Definition() with { Effects = [effect with { ReferenceId = "dimension-b" }] }));
        var state = WithProperty(effect);
        Reject(state, Cast(state) with { Targets = [A] }, "vox_original_target_property_unavailable");
        state = Apply(state, new(AssetAction.RegisterProperty, Reason: "Fixture", Property: new("duplicate-b", B.ToString(),
            EntityKind.Character, "dimensionality", "v1", Value: new(Number: 4))));
        Reject(state, Cast(state), "vox_original_target_property_unavailable");
        Assert.Equal(1000m, CombatEngineTests.Character(state, A).CurrentEnergy);
    }

    private static StructuredEffect AnchoredSeal() => Seal() with { CapabilitySeal = new(B, "write", DestructionAnchorItemId: "key-b") };

    private static CampaignState WithAnchor(CampaignState state)
    {
        var model = new ItemModel("key", "v1", "Key", ItemKind.Accessory, "Fixture", true, WeightKg: 1);
        state = Apply(state, new(AssetAction.ImportCatalog, Reason: "Fixture", Catalog: new(Items: [model])));
        foreach (var id in new[] { "key-b", "other-key" })
            state = Apply(state, new(AssetAction.CreateItem, Id: id, Reason: "Fixture", CharacterId: B, ModelId: model.Id, ModelVersion: model.Version));
        return state;
    }

    [Fact]
    public void AnchoredSealRequiresActualDestructionOfPinnedCopyAndExplicitRelease()
    {
        var state = WithAnchor(SealFixture(AnchoredSeal()));
        state = Apply(state, Cast(state));
        state = Apply(state, Consequence());
        var seal = Assert.Single(state.Assets!.CapabilitySeals!);
        Assert.Equal("key-b", seal.DestructionAnchorItemId);
        var release = new AssetChange(AssetAction.ReleaseCapabilitySeal, Id: seal.Id, Reason: "Fixture");
        Reject(state, release, "capability_seal_anchor_intact");
        state = Apply(state, new(AssetAction.WearItem, Id: "other-key", Amount: 100, Reason: "Fixture"));
        Reject(state, release, "capability_seal_anchor_intact");
        state = Apply(state, new(AssetAction.WearItem, Id: "key-b", Amount: 99, Reason: "Fixture"));
        Reject(state, release, "capability_seal_anchor_intact");
        state = Apply(state, new(AssetAction.WearItem, Id: "key-b", Amount: 1, Reason: "Fixture"));
        Assert.True(CapabilitySealRules.Blocked(state, B, "write"));
        state = Apply(state, release);
        Assert.False(CapabilitySealRules.Blocked(state, B, "write"));
        Assert.Equal("key-b", Assert.Single(state.Assets!.CapabilitySeals!).DestructionAnchorItemId);
        Assert.NotNull(Assert.Single(state.Assets!.CapabilitySeals!).ReleasedAt);
        Reject(state, release, "capability_seal_unavailable");
    }

    [Fact]
    public void AnchorCannotBeAlreadyDestroyedMissingOrCombinedWithTimedExpiry()
    {
        var effect = AnchoredSeal();
        Assert.False(AssetCatalogRules.ValidManifestation(Definition() with
        {
            Effects = [effect with { CapabilitySeal = new(B, "write", 10, "key-b") }]
        }));
        var state = SealFixture(effect);
        Reject(state, Cast(state), "capability_seal_anchor_unavailable");
        state = WithAnchor(state);
        var cast = Apply(state, Cast(state));
        cast = Apply(cast, new(AssetAction.WearItem, Id: "key-b", Amount: 100, Reason: "Fixture"));
        Reject(cast, Consequence(), "capability_seal_anchor_unavailable");
        Reject(cast, Cast(cast, "other"), "capability_seal_anchor_unavailable");
        Assert.Empty(cast.Assets!.CapabilitySeals ?? []);
    }

    private static ManifestationDefinition Passive(StructuredEffect[]? effects = null) => Definition() with
    {
        Activation = new(ActivationKind.Passive, ActionCost: "none"),
        Targeting = new(Targets: "self"),
        EnergyPolicyIds = [],
        Effects = effects ?? Definition().Effects
    };

    [Fact]
    public void RegisteredPassiveIsPresentWithoutScopeActionEnergyOrDuplicateInstance()
    {
        var state = Fixture(Passive(), combat: true);
        var instance = Assert.Single(state.Assets!.Instances!);
        Assert.True(instance.VoxOriginalPassive);
        Assert.Equal(InstanceStatus.Active, instance.Status);
        Assert.Equal(0m, instance.OwnCostPaid);
        Assert.Equal(1000m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Assert.True(CombatEngineTests.Encounter(state).Turn!.MainAvailable);
        Assert.True(CombatEngineTests.Encounter(state).Turn!.BonusAvailable);
        Assert.Empty(CombatEngineTests.Character(state, A).Resources!.ManifestationOverloads ?? []);
        Assert.Empty(AssetProjection.Project(state, Guid.NewGuid(), true).ExecutableOriginalDefinitions!);
        Assert.Equal(new DefinitionPin(Id, "v1"), Assert.Single(AssetProjection.Project(state, Guid.NewGuid(), true).PassiveOriginalDefinitions!));
        Assert.Null(AssetProjection.Project(state, Guid.NewGuid(), false).PassiveOriginalDefinitions);
        Assert.Empty(AssetProjection.Project(state, Guid.NewGuid(), false).Instances);
        Reject(state, Cast(state, "manual-passive"), "vox_original_requires_adapter");
        Reject(state, new(AssetAction.EndManifestation, Id: instance.Id, Reason: "Fixture"), "vox_passive_lifecycle_managed");
        Assert.Same(state, VoxOriginalPassiveRules.Reconcile(state, Guid.NewGuid()));
        var outside = Fixture(Passive());
        outside = Apply(outside, new(AssetAction.EndScope, Id: "scope", Reason: "Fixture"));
        Assert.Equal(InstanceStatus.Active, Assert.Single(outside.Assets!.Instances!).Status);
        Assert.Empty(Fixture(Passive(), Sheet(false)).Assets!.Instances ?? []);
    }

    private static StructuredEffect PassiveWrite(string reference = "own-property") => new(0, EffectOperation.Property,
        "always", "Fixture", ReferenceId: reference, PropertyAction: PropertyAction.Write, PropertyValue: new(Number: 8));

    private static CampaignState PassivePropertyFixture(Guid owner)
    {
        var state = Fixture(Passive([PassiveWrite()]));
        Assert.Empty(state.Assets!.Instances ?? []);
        var property = new PropertyDefinition("fixture-passive-property", "v1", "Fixture", PropertyType.Number,
            "", [EntityKind.Character], EraseBehavior.Unavailable, "Fixture");
        state = Apply(state, new(AssetAction.ImportCatalog, Reason: "Fixture", Catalog: new(Properties: [property])));
        return Apply(state, new(AssetAction.RegisterProperty, Reason: "Fixture", Property: new("own-property", owner.ToString(),
            EntityKind.Character, property.Key, property.Version, Value: new(Number: 4))));
    }

    [Fact]
    public void PassivePropertyIsDerivedAndRestoresOnLossOfAccessWithoutMutatingBase()
    {
        var state = PassivePropertyFixture(A);
        var property = Assert.Single(state.Assets!.Properties!);
        var instance = Assert.Single(state.Assets!.Instances!);
        Assert.Equal(8m, PropertyRules.Read(state, property)!.Number);
        Assert.Equal(4m, property.Value!.Number);
        Assert.Null(property.Written);
        Assert.Equal(new[] { 0 }, instance.AppliedEffectOrders);
        Reject(state, new(AssetAction.ApplyManifestationEffect, Id: instance.Id, Reason: "Fixture", EffectOrder: 0), "manifestation_effect_order");
        var lost = state with
        {
            Characters = state.Characters.Select(c => c.Id == A ? c with
            {
                Sheet = c.Sheet! with { RacialIdentity = new(RacialOrigin.PureDemon, RacialEnergyNature.Demonic, null, "fixture") }
            } : c).ToList()
        };
        lost = VoxOriginalPassiveRules.Reconcile(lost, Guid.NewGuid());
        Assert.Equal(4m, PropertyRules.Read(lost, property)!.Number);
        Assert.Equal(InstanceStatus.Ended, Assert.Single(lost.Assets!.Instances!).Status);
        var restored = VoxOriginalPassiveRules.Reconcile(lost with { Characters = state.Characters }, Guid.NewGuid());
        Assert.Equal(8m, PropertyRules.Read(restored, property)!.Number);
        Assert.Single(restored.Assets!.Instances!, i => i.Status == InstanceStatus.Active);
        Assert.Equal(1000m, CombatEngineTests.Character(restored, A).CurrentEnergy);
        Assert.Empty(PassivePropertyFixture(B).Assets!.Instances ?? []);
    }

    [Fact]
    public void PassiveDoesNotOverwriteExplicitPropertyManipulationAndReturnsAfterRestoration()
    {
        var state = PassivePropertyFixture(A);
        state = Apply(state, new(AssetAction.ChangeProperty, Id: "own-property", Reason: "Fixture", PropertyAction: PropertyAction.Write, Value: new(Number: 6)));
        Assert.Equal(6m, PropertyRules.Read(state, state.Assets!.Properties!.Single())!.Number);
        Assert.Equal(InstanceStatus.Ended, Assert.Single(state.Assets!.Instances!).Status);
        state = Apply(state, new(AssetAction.RestoreProperty, Id: "own-property", Reason: "Fixture"));
        Assert.Equal(8m, PropertyRules.Read(state, state.Assets!.Properties!.Single())!.Number);
        Assert.Single(state.Assets!.Instances!, i => i.Status == InstanceStatus.Active);
    }

    [Fact]
    public void PassiveSealExpiresAtCampaignBoundaryAndNoManualRecastIsNeeded()
    {
        var state = PassivePropertyFixture(A);
        var seal = new CapabilitySeal("fixture-seal", A, Id, "fixture-source", 0, 0, 3);
        var blocked = state with { Assets = state.Assets! with { CapabilitySeals = [seal] } };
        blocked = VoxOriginalPassiveRules.Reconcile(blocked, Guid.NewGuid());
        Assert.Equal(4m, PropertyRules.Read(blocked, blocked.Assets!.Properties!.Single())!.Number);
        var result = ResourceTime.Advance(blocked, 10, Guid.NewGuid());
        Assert.True(result.IsSuccess, result.Error);
        var after = result.Value!;
        Assert.Equal(3m, Assert.Single(after.Assets!.Instances!, i => i.Status == InstanceStatus.Active).Start);
        Assert.Equal(8m, PropertyRules.Read(after, after.Assets!.Properties!.Single())!.Number);
        Assert.Equal(1000m, CombatEngineTests.Character(after, A).CurrentEnergy);
    }

    [Fact]
    public void PassiveWithCostOrIrreversibleEffectRemainsCatalogOnly()
    {
        Assert.False(VoxOriginalPassiveRules.Supported(Passive() with { EnergyPolicyIds = ["original-cost"] }));
        var damage = Passive([new(0, EffectOperation.Damage, "always", "Fixture", Amount: 10)]);
        Assert.False(VoxOriginalPassiveRules.Supported(damage));
        Assert.Empty(Fixture(damage).Assets!.Instances ?? []);
    }

    private static ManifestationDefinition Automatic(bool paid = false) => Definition() with
    {
        Activation = new(ActivationKind.Automatic, ActionCost: "none", Trigger: VoxOriginalAutomaticRules.NormalTurnStart),
        Targeting = new(Targets: "self"),
        Duration = new(Unit: "event", SurvivesAccessLoss: true),
        EnergyPolicyIds = paid ? ["original-cost"] : [],
        Effects = [PassiveWrite() with { PropertyDurationSeconds = 3 }]
    };

    private static CampaignState AutomaticFixture(bool paid = false, decimal balance = 1000, Guid? owner = null, bool sealedCapability = false)
    {
        var state = Fixture(Automatic(paid), Sheet(balance: balance));
        var property = new PropertyDefinition("fixture-auto-property", "v1", "Fixture", PropertyType.Number,
            "", [EntityKind.Character], EraseBehavior.Unavailable, "Fixture");
        state = Apply(state, new(AssetAction.ImportCatalog, Reason: "Fixture", Catalog: new(Properties: [property])));
        state = Apply(state, new(AssetAction.RegisterProperty, Reason: "Fixture", Property: new("own-property", (owner ?? A).ToString(),
            EntityKind.Character, property.Key, property.Version, Value: new(Number: 4))));
        state = Apply(state, new(AssetAction.EndScope, Id: "scope", Reason: "Fixture"));
        if (sealedCapability) state = state with { Assets = state.Assets! with { CapabilitySeals = [new("fixture-seal", A, Id, "fixture-source", 0, 0, 3)] } };
        Assert.Empty(state.Assets!.Instances ?? []);
        var created = CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.Create, Name: "Fixture", Reason: "Fixture",
            Profiles: [CombatEngineTests.Profile(A), CombatEngineTests.Profile(B, x: 1)]), "fixture-seed");
        Assert.True(created.IsSuccess, created.Error);
        return CombatEngineTests.Do(created.Value!, new(CombatAction.Start, PhysicalRolls: [new(20, 20), new(20, 1)]));
    }

    [Fact]
    public void AutomaticOwnTurnAppliesPropertyWithoutActionOrDuplicateExtraTurn()
    {
        var state = AutomaticFixture();
        var instance = Assert.Single(state.Assets!.Instances!);
        Assert.Equal(InstanceStatus.Ended, instance.Status);
        Assert.Equal(new[] { 0 }, instance.AppliedEffectOrders);
        Assert.Equal(8m, PropertyRules.Read(state, Assert.Single(state.Assets!.Properties!))!.Number);
        Assert.Equal(3m, Assert.Single(state.Assets!.Properties!).ExpiresAt);
        Assert.Equal(1000m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Assert.True(CombatEngineTests.Encounter(state).Turn!.MainAvailable);
        Assert.True(CombatEngineTests.Encounter(state).Turn!.BonusAvailable);
        Assert.Equal(new DefinitionPin(Id, "v1"), Assert.Single(AssetProjection.Project(state, Guid.NewGuid(), true).AutomaticOriginalDefinitions!));
        Assert.Empty(AssetProjection.Project(state, Guid.NewGuid(), true).ExecutableOriginalDefinitions!);
        Assert.Null(AssetProjection.Project(state, Guid.NewGuid(), false).AutomaticOriginalDefinitions);
        Assert.Empty(AssetProjection.Project(state, Guid.NewGuid(), false).Instances);
        Reject(state, Cast(state, "manual-automatic"), "vox_original_requires_adapter");
        state = CombatEngineTests.Do(state, new(CombatAction.ExtraTurn, TargetId: A));
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: A));
        Assert.Single(state.Assets!.Instances!);
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: A));
        Assert.Single(state.Assets!.Instances!);
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: B));
        Assert.Collection(state.Assets!.Instances!, first => Assert.Equal(0m, first.Start), second => Assert.Equal(10m, second.Start));
        Assert.Equal(13m, Assert.Single(state.Assets!.Properties!).ExpiresAt);
        Assert.Equal(4m, Assert.Single(state.Assets!.Properties!).Value!.Number);
    }

    [Fact]
    public void AutomaticPaymentIsAtomicAndDoesNotSpendMain()
    {
        var state = AutomaticFixture(paid: true);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Assert.Equal(100m, Assert.Single(state.Assets!.Instances!).OwnCostPaid);
        Assert.True(CombatEngineTests.Encounter(state).Turn!.MainAvailable);
        var poor = AutomaticFixture(paid: true, balance: 20);
        Assert.Empty(poor.Assets!.Instances ?? []);
        Assert.Equal(20m, CombatEngineTests.Character(poor, A).CurrentEnergy);
        Assert.Equal(4m, PropertyRules.Read(poor, Assert.Single(poor.Assets!.Properties!))!.Number);
        Assert.Contains(poor.Assets!.History!, h => h.Action == "SkipOriginalAutomatic");
        Assert.True(CombatEngineTests.Encounter(poor).Turn!.MainAvailable);
    }

    [Fact]
    public void AutomaticCannotChangeOtherCharacterOrTriggerUnderSeal()
    {
        var foreign = AutomaticFixture(paid: true, owner: B);
        Assert.Empty(foreign.Assets!.Instances ?? []);
        Assert.Equal(1000m, CombatEngineTests.Character(foreign, A).CurrentEnergy);
        Assert.Equal(4m, PropertyRules.Read(foreign, Assert.Single(foreign.Assets!.Properties!))!.Number);
        var blocked = AutomaticFixture(sealedCapability: true);
        Assert.Empty(blocked.Assets!.Instances ?? []);
        blocked = CombatEngineTests.Do(blocked, new(CombatAction.EndTurn, ActorId: A));
        blocked = CombatEngineTests.Do(blocked, new(CombatAction.EndTurn, ActorId: B));
        Assert.Equal(10m, Assert.Single(blocked.Assets!.Instances!).Start);
    }

    [Fact]
    public void AutomaticUnsupportedTriggersAndEffectsRemainCatalogOnly()
    {
        var definition = Automatic();
        Assert.False(VoxOriginalAutomaticRules.Supported(definition with { Activation = definition.Activation with { Trigger = "incoming-attack" } }));
        Assert.False(VoxOriginalAutomaticRules.Supported(definition with { Duration = definition.Duration with { SurvivesAccessLoss = false } }));
        Assert.False(VoxOriginalAutomaticRules.Supported(definition with { Effects = [new(0, EffectOperation.Damage, "always", "Fixture", Amount: 10)] }));
        Assert.False(VoxOriginalAutomaticRules.Supported(definition with { Effects = [PassiveWrite()] }));
    }

    private static ManifestationDefinition Sustained() => Definition() with
    {
        Targeting = new(Targets: "self"),
        Duration = new(Seconds: 30, Unit: "sustained", Tick: "10s"),
        MaintenancePolicyIds = ["upkeep"],
        Effects = [PassiveWrite()]
    };

    private static CampaignState SustainedFixture(decimal balance = 1000, bool upkeep = true)
    {
        var sheet = Sheet(balance: balance);
        if (upkeep) sheet = sheet with
        {
            Resources = sheet.Resources! with
            {
                Policies = [.. sheet.Resources!.Policies!, new("upkeep", "Fixture", "v1", EnergyCategory.Vox, 30,
                SurchargeApplies: false, Maintenance: true, Source: "Fixture", ManifestationId: Id)]
            }
        };
        var state = Fixture(Sustained(), sheet);
        var property = new PropertyDefinition("fixture-sustained-property", "v1", "Fixture", PropertyType.Number,
            "", [EntityKind.Character], EraseBehavior.Unavailable, "Fixture");
        state = Apply(state, new(AssetAction.ImportCatalog, Reason: "Fixture", Catalog: new(Properties: [property])));
        return Apply(state, new(AssetAction.RegisterProperty, Reason: "Fixture", Property: new("own-property", A.ToString(),
            EntityKind.Character, property.Key, property.Version, Value: new(Number: 4))));
    }

    private static CampaignState AdvanceSustained(CampaignState state, decimal end)
    {
        var result = ResourceTime.Advance(state, end, Guid.NewGuid());
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    [Fact]
    public void SustainedPaymentAndPropertyExpireWithoutChargingAtExpiry()
    {
        var state = SustainedFixture();
        state = Apply(state, Cast(state) with { Targets = [A] });
        var property = Assert.Single(state.Assets!.Properties!);
        var instance = Assert.Single(state.Assets!.Instances!);
        Assert.Equal(30m, instance.Schedule!.ExpiresAt);
        Assert.Equal(10m, Assert.Single(state.Timeline!.Effects!).NextMaintenanceAt);
        Assert.Equal(8m, PropertyRules.Read(state, property)!.Number);
        Assert.Equal(4m, property.Value!.Number);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Reject(state, Cast(state, "duplicate") with { Targets = [A] }, "vox_sustained_already_active");
        Reject(state, new(AssetAction.ApplyManifestationEffect, Id: instance.Id, Reason: "Fixture", EffectOrder: 0), "manifestation_effect_order");
        state = AdvanceSustained(state, 10);
        Assert.Equal(870m, CombatEngineTests.Character(state, A).CurrentEnergy);
        state = AdvanceSustained(state, 30);
        Assert.Equal(840m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Assert.Equal(4m, PropertyRules.Read(state, property)!.Number);
        Assert.Equal(30m, Assert.Single(state.Assets!.Instances!).End);
        Assert.Empty(state.Timeline!.Effects!);
        Assert.Null(state.Timeline.Decision);
    }

    [Fact]
    public void SustainedInsufficientMaintenanceEndsWithoutDebitingOrPausing()
    {
        var state = SustainedFixture(balance: 120);
        state = Apply(state, Cast(state) with { Targets = [A] });
        state = AdvanceSustained(state, 20);
        Assert.Equal(20m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Assert.Equal(10m, Assert.Single(state.Assets!.Instances!).End);
        Assert.Equal(4m, PropertyRules.Read(state, Assert.Single(state.Assets!.Properties!))!.Number);
        Assert.Empty(state.Timeline!.Effects!);
        Assert.Null(state.Timeline.Decision);
    }

    [Fact]
    public void SustainedLossOfAccessOrVoluntaryEndRemovesScheduleWithoutRestart()
    {
        var state = SustainedFixture();
        state = Apply(state, Cast(state) with { Targets = [A] });
        var blocked = state with { Assets = state.Assets! with { CapabilitySeals = [new("fixture-seal", A, Id, "fixture-source", 0, 0, 3)] } };
        blocked = AdvanceSustained(blocked, 20);
        Assert.Equal(InstanceStatus.Ended, Assert.Single(blocked.Assets!.Instances!).Status);
        Assert.Empty(blocked.Timeline!.Effects!);
        Assert.Equal(900m, CombatEngineTests.Character(blocked, A).CurrentEnergy);
        var ended = Apply(state, new(AssetAction.EndManifestation, Id: "cast", Reason: "Fixture"));
        Assert.Empty(ended.Timeline!.Effects!);
        Assert.Equal(4m, PropertyRules.Read(ended, Assert.Single(ended.Assets!.Properties!))!.Number);
        Assert.Equal(900m, CombatEngineTests.Character(AdvanceSustained(ended, 30), A).CurrentEnergy);
    }

    [Fact]
    public void SustainedRequiresOwnTargetAndExplicitMaintenanceAndRejectsRelicOrigin()
    {
        var state = SustainedFixture(upkeep: false);
        Reject(state, Cast(state) with { Targets = [A] }, "invalid_vox_maintenance_policy");
        state = SustainedFixture();
        Reject(state, Cast(state), "invalid_manifestation_target");
        var relic = Sustained() with { Category = ManifestationCategory.Relic, Origin = new(EntityKind.Relic, RelicId: "fixture-relic"), VoxOriginalCreatorId = null };
        Assert.False(VoxOriginalSustainedRules.Supported(relic));
        Assert.False(AssetCatalogRules.ValidManifestation(relic with { VoxOriginalCreatorId = A }));
        Assert.False(VoxOriginalRules.ValidCatalog([Sustained() with { Origin = relic.Origin }]));
        Assert.False(VoxOriginalSustainedRules.Supported(Sustained() with { Duration = new(Seconds: 10, Unit: "sustained", Tick: "10s") }));
        Assert.Empty(AssetProjection.Project(state, Guid.NewGuid(), false).Instances);
    }

    [Fact]
    public void OriginalModesDoNotSilentlyIgnoreUnsupportedStructuredGeometry()
    {
        var active = Definition();
        var passive = Passive();
        var automatic = Automatic();
        var sustained = Sustained();
        Assert.True(VoxOriginalExecutionRules.Supported(active));
        Assert.True(VoxOriginalPassiveRules.Supported(passive));
        Assert.True(VoxOriginalAutomaticRules.Supported(automatic));
        Assert.True(VoxOriginalExecutionRules.Supported(sustained));
        Assert.False(VoxOriginalPassiveRules.Supported(passive with { Targeting = passive.Targeting with { LineOfSight = true } }));
        Assert.False(VoxOriginalAutomaticRules.Supported(automatic with { Targeting = automatic.Targeting with { Area = "sphere" } }));
        Assert.False(VoxOriginalExecutionRules.Supported(sustained with { Targeting = sustained.Targeting with { LineOfEffect = true } }));
        var incompatible = active with { Targeting = active.Targeting with { RangeMetres = 1 } };
        Assert.False(VoxOriginalExecutionRules.Supported(incompatible));
        var state = Fixture(incompatible, combat: true);
        Assert.Empty(AssetProjection.Project(state, Guid.NewGuid(), true).ExecutableOriginalDefinitions!);
        Reject(state, Cast(state), "vox_original_requires_adapter");
        Assert.True(CombatEngineTests.Encounter(state).Turn!.MainAvailable);
    }

    [Fact]
    public void OriginalDeclaredSelfRejectsOtherTargetBeforePayment()
    {
        var state = Fixture(Definition() with { Targeting = new(Targets: "self") }, combat: true);
        Reject(state, Cast(state), "invalid_manifestation_target");
        Assert.True(CombatEngineTests.Encounter(state).Turn!.MainAvailable);
        var cast = Apply(state, Cast(state) with { Targets = [A] });
        Assert.Equal(A, Assert.Single(Assert.Single(cast.Assets!.Instances!).Targets));
    }

}
