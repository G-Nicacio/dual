using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class AssetTests
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid(), Gm = Guid.NewGuid(), Player = Guid.NewGuid();
    private static SheetState Sheet() { var s = SheetRules.Create() with { Secrets = new(EnergyStock: 10000), CurrentHp = 23, CurrentEnergy = 100 }; return s with { Resources = new(ControlOverride: 1, Health: HealthRules.Initialize(s)) }; }
    private static CampaignState Fixture() => new(Guid.NewGuid(), "Fixture", 0, [new(Gm, CampaignRole.GameMaster), new(Player, CampaignRole.Player)],
        [new(A, "A", "", "", "", false, null, Sheet: Sheet()), new(B, "B", "", "", "", false, null, Sheet: Sheet())], [new(A, Player, true)], [], [], [], [], [], [], Timeline: new(), Assets: new());
    private static CampaignState Apply(CampaignState s, AssetChange c) { var r = AssetEngine.Apply(s, Guid.NewGuid(), c with { Reason = c.Reason ?? "Fixture sintética" }); Assert.True(r.IsSuccess, r.Error); return r.Value!; }
    private static ItemModel Model(string id = "weapon", ItemKind kind = ItemKind.Weapon) => new(id, "test-1", "Modelo sintético", kind, "fixture", true, AssetVisibility.Controller, WeightKg: 2);
    private static PropertyDefinition Property(string key = "strength", PropertyType type = PropertyType.Number, EraseBehavior erase = EraseBehavior.Unavailable, PropertyValue? fallback = null) =>
        new(key, "test-1", key, type, "unidade de teste", [EntityKind.Character, EntityKind.Item, EntityKind.Scenery], erase, "fixture", DefaultValue: fallback, Visibility: AssetVisibility.Controller);
    private static ManifestationDefinition Definition(string version = "test-1", string? technique = null, bool independent = false) => new("effect", version, "Manifestação sintética", "Descrição pública", "Mecânica de teste",
        ManifestationCategory.Special, new(EntityKind.Character, technique), new([], Eligible: true, Known: true), new(ActivationKind.Active), new(), new(SurvivesAccessLoss: independent),
        [new(0, EffectOperation.Manual, "manual", "Consequência arbitrada pelo mestre")], "fixture", true, Visibility: AssetVisibility.Controller);
    [Fact]
    public void P001_IndependentCopiesDestructionAndConsumableDecrement()
    {
        var state = Apply(Fixture(), new(AssetAction.ImportCatalog, Catalog: new(Items: [Model(), Model("potion", ItemKind.Consumable)])));
        state = Apply(state, new(AssetAction.CreateItem, Id: "one", CharacterId: A, ModelId: "weapon", ModelVersion: "test-1"));
        state = Apply(state, new(AssetAction.CreateItem, Id: "two", CharacterId: A, ModelId: "weapon", ModelVersion: "test-1"));
        state = Apply(state, new(AssetAction.WearItem, Id: "one", Amount: 100));
        Assert.Equal(0, state.Assets!.Items!.Single(i => i.Id == "one").Integrity); Assert.Equal(100, state.Assets.Items!.Single(i => i.Id == "two").Integrity);
        Assert.Equal(100, state.Assets.Catalog!.Items![0].MaximumIntegrity);
        Assert.Equal("destroyed_item_no_repair", AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.RepairItem, Id: "one", Amount: 10, Reason: "Fixture")).Error);
        state = Apply(state, new(AssetAction.CreateItem, Id: "consumable", CharacterId: A, ModelId: "potion", ModelVersion: "test-1", Quantity: 2));
        state = Apply(state, new(AssetAction.ConsumeItem, Id: "consumable")); Assert.Equal(1, state.Assets!.Items!.Single(i => i.Id == "consumable").Quantity);
        var player = AccessPolicy.Project(state, Player)!; Assert.All(player.Assets!.Items, i => Assert.Null(i.ExactIntegrity)); Assert.Null(player.Assets.Private);
    }
    [Fact]
    public void P002_P005_AttributeErasurePreservesSourceAndRestoresCurrentModifiers()
    {
        var state = Apply(Fixture(), new(AssetAction.ImportCatalog, Catalog: new(Properties: [Property()])));
        state = Apply(state, new(AssetAction.RegisterProperty, Property: new("strength", A.ToString(), EntityKind.Character, "strength", "test-1", PropertyBinding.Strength, Visibility: AssetVisibility.Controller)));
        var before = state.Characters[0].Sheet!;
        state = Apply(state, new(AssetAction.ChangeProperty, Id: "strength", PropertyAction: PropertyAction.Erase, ExpiresAt: 10));
        var erased = state.Characters[0].Sheet!; var strength = SheetRules.Derive(erased).Value![0]; Assert.False(strength.Available); Assert.Equal(0, strength.Modifier);
        Assert.Equal(before.Attributes, erased.Attributes); Assert.True(EnergyRules.Derive(erased).IsSuccess);
        var updated = SheetRules.Change(erased, new(SheetAction.AddModifier, Modifier: new("buff", AttributeKind.Strength, ModifierLayer.Temporary, ModifierOperation.Add, 20), Reason: "Fixture"), true, [], null);
        Assert.True(updated.IsSuccess); state.Characters[0] = state.Characters[0] with { Sheet = updated.Value };
        var advanced = ResourceEngine.Apply(state, Guid.NewGuid(), null, new(ResourceAction.AdvanceTime, Seconds: 10, Reason: "Fixture")); Assert.True(advanced.IsSuccess, advanced.Error);
        state = advanced.Value!; Assert.Equal(30, SheetRules.Derive(state.Characters[0].Sheet!).Value![0].Effective);
        Assert.False(state.Assets!.Properties!.Single().Erased); Assert.Empty(state.Timeline!.Effects!);
        state = Apply(state, new(AssetAction.ChangeProperty, Id: "strength", PropertyAction: PropertyAction.Write, Value: new(Number: 3)));
        Assert.Equal(3, SheetRules.Derive(state.Characters[0].Sheet!).Value![0].Effective); Assert.Equal(before.Attributes, state.Characters[0].Sheet!.Attributes);
    }
    [Fact]
    public void P003_P004_DimensionalDefaultTypedWritingAndAtomicRejection()
    {
        var state = Apply(Fixture(), new(AssetAction.ImportCatalog, Catalog: new(Properties: [Property("dimensionality", erase: EraseBehavior.DefaultValue, fallback: new(Number: 3)), Property("weight")])));
        state = Apply(state, new(AssetAction.SaveEntity, Entity: new("space", "Cenário sintético", EntityKind.Scenery)));
        state = Apply(state, new(AssetAction.RegisterProperty, Property: new("dimension", "space", EntityKind.Scenery, "dimensionality", "test-1", Value: new(Number: 4))));
        state = Apply(state, new(AssetAction.ChangeProperty, Id: "dimension")); Assert.Equal(3, PropertyRules.Read(state, state.Assets!.Properties![0])!.Number);
        state = Apply(state, new(AssetAction.ChangeProperty, Id: "dimension", PropertyAction: PropertyAction.EraseAndWrite, Value: new(Number: 2)));
        Assert.Equal(2, PropertyRules.Read(state, state.Assets!.Properties![0])!.Number);
        state = Apply(state, new(AssetAction.RegisterProperty, Property: new("weight", A.ToString(), EntityKind.Character, "weight", "test-1", PropertyBinding.Weight)));
        state = Apply(state, new(AssetAction.ChangeProperty, Id: "weight", PropertyAction: PropertyAction.Write, Value: new(Number: 75)));
        Assert.Equal(75, SheetRules.Project(state.Characters[0].Sheet!, false).Profile.WeightKg);
        var frozen = JsonSerializer.Serialize(state); var rejected = AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.ChangeProperty, Id: "weight", PropertyAction: PropertyAction.EraseAndWrite, Value: new(Text: "morto"), Reason: "Fixture"));
        Assert.False(rejected.IsSuccess); Assert.Equal(frozen, JsonSerializer.Serialize(state));
        Assert.False(AssetCatalogRules.ValidProperty(Property("permissions"))); Assert.False(AssetCatalogRules.ValidProperty(Property("vivo", PropertyType.Boolean)));
    }
    private static CampaignState Techniques()
    {
        var state = Apply(Fixture(), new(AssetAction.SaveSoul, Soul: new("ordinary", "Alma de teste", A)));
        state = Apply(state, new(AssetAction.SaveSoul, Soul: new("exception", "Exceção de teste autorizada", B, true)));
        state = Apply(state, new(AssetAction.SaveSoul, Soul: new("original", "Alma original de teste")));
        foreach (var t in new[] { "ordinary-tech", "relic-tech" }) state = Apply(state, new(AssetAction.SaveTechnique, Technique: new(t, t, "Conceito sintético", "", "", true, AssetVisibility.Controller)));
        state = Apply(state, new(AssetAction.AssignTechnique, TechniqueId: "ordinary-tech", SoulId: "ordinary"));
        state = Apply(state, new(AssetAction.AssignTechnique, TechniqueId: "relic-tech", SoulId: "original"));
        return Apply(state, new(AssetAction.SaveRelic, Relic: new("relic", "Relíquia sintética", "original", "PRIVATE_PERSONALITY", "PRIVATE_HISTORY", "PRIVATE_WORLD", "Forma", 100, 100, "PRIVATE_NARRATIVE_STOCK", AssetVisibility.Controller)));
    }
    [Fact]
    public void P006_P007_RetakeMovesSameTechniqueRejectsRelicAndEndsDependentInstances()
    {
        var state = Techniques(); state = Apply(state, new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [Definition(technique: "ordinary-tech")])));
        state = Apply(state, new(AssetAction.StartScope, Id: "scope"));
        state = Apply(state, new(AssetAction.RecordManifestation, Id: "instance", ScopeId: "scope", DefinitionId: "effect", CharacterId: A));
        state = Apply(state, new(AssetAction.Retake, TechniqueId: "ordinary-tech", SoulId: "exception"));
        Assert.Equal("exception", state.Assets!.Ownership!.Single(o => o.TechniqueId == "ordinary-tech").SoulId);
        Assert.False(AssetEngine.TechniqueAccess(state.Assets, "ordinary-tech", A)); Assert.True(AssetEngine.TechniqueAccess(state.Assets, "ordinary-tech", B));
        Assert.Equal(2, state.Assets.Techniques!.Length); Assert.Equal(InstanceStatus.Ended, state.Assets.Instances!.Single().Status);
        Assert.Equal(new OwnershipTransfer("ordinary-tech", "ordinary", "exception"), state.Assets.History!.Last().Transfer);
        Assert.Equal("retake_ineligible", AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.Retake, TechniqueId: "relic-tech", SoulId: "exception", Reason: "Fixture")).Error);
        Assert.Equal(CharacterClass.Supernatural, SheetRules.Class(state.Characters[0].Sheet!)); Assert.Equal(CharacterClass.Supernatural, SheetRules.Class(state.Characters[1].Sheet!));
    }
    [Fact]
    public void BondTransferPreservesRelicSoulIdentityAndHistoryWithoutCopyingTechnique()
    {
        var state = Apply(Techniques(), new(AssetAction.BindRelic, Id: "bond-a", RelicId: "relic", CharacterId: A, Consent: true, Form: "Forma A"));
        Assert.True(AssetEngine.TechniqueAccess(state.Assets!, "relic-tech", A));
        Assert.Equal("relic_bond_conflict", AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.BindRelic, RelicId: "relic", CharacterId: B, Reason: "Fixture")).Error);
        var data = JsonSerializer.Serialize(AccessPolicy.Project(state, Player)); Assert.DoesNotContain("PRIVATE_", data); Assert.DoesNotContain("original", data);
        state = Apply(state, new(AssetAction.EndBond, Id: "bond-a"));
        state = Apply(state, new(AssetAction.BindRelic, Id: "bond-b", RelicId: "relic", CharacterId: B, Form: "Forma B"));
        Assert.False(AssetEngine.TechniqueAccess(state.Assets!, "relic-tech", A)); Assert.True(AssetEngine.TechniqueAccess(state.Assets!, "relic-tech", B));
        Assert.Equal(2, state.Assets!.Bonds!.Length); Assert.Single(state.Assets.Relics!); Assert.Equal("original", state.Assets.Ownership!.Single(o => o.TechniqueId == "relic-tech").SoulId);
        Assert.Equal("relic_consent_required", AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.SetRelease, Id: "bond-b", Release: true, Reason: "Fixture")).Error);
    }
    [Fact]
    public void P008_CatalogRevisionsStayPinnedForActiveAndNextInstancesInScope()
    {
        var state = Apply(Fixture(), new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [Definition()])));
        state = Apply(state, new(AssetAction.StartScope, Id: "first"));
        state = Apply(state, new(AssetAction.RecordManifestation, Id: "one", ScopeId: "first", DefinitionId: "effect", CharacterId: A));
        state = Apply(state, new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [Definition("test-2") with { Mechanics = "Revisão nova" }])));
        state = Apply(state, new(AssetAction.RecordManifestation, Id: "two", ScopeId: "first", DefinitionId: "effect", CharacterId: A));
        Assert.All(state.Assets!.Instances!, i => Assert.Equal("test-1", i.DefinitionVersion));
        var changed = AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [Definition() with { Mechanics = "Adulteração" }]), Reason: "Fixture"));
        Assert.Equal("catalog_revision_conflict", changed.Error);
        state = Apply(state, new(AssetAction.EndScope, Id: "first")); state = Apply(state, new(AssetAction.StartScope, Id: "next"));
        state = Apply(state, new(AssetAction.RecordManifestation, Id: "three", ScopeId: "next", DefinitionId: "effect", CharacterId: A));
        Assert.Equal("test-2", state.Assets!.Instances!.Single(i => i.Id == "three").DefinitionVersion);
    }
    [Fact]
    public void CatalogRejectsCyclesAndBadPayloadsAndLoadDoesNotInventMissingWeights()
    {
        var cycle = Definition() with { InheritsId = "effect", InheritsVersion = "test-1" };
        Assert.Equal("catalog_dependency_cycle", AssetCatalogRules.Import(new(), new(Manifestations: [cycle])).Error);
        Assert.False(AssetCatalogRules.Import(new(), new(Items: [Model() with { WeightKg = -1 }])).IsSuccess);
        var state = Apply(Fixture(), new(AssetAction.ImportCatalog, Catalog: new(Items: [Model() with { WeightKg = null }])));
        state = Apply(state, new(AssetAction.CreateItem, CharacterId: A, ModelId: "weapon", ModelVersion: "test-1"));
        var load = AccessPolicy.Project(state, Player)!.Assets!.Loads.Single(); Assert.True(load.Incomplete); Assert.Null(load.WeightKg);
    }
    [Fact]
    public void StructuredConsequencesUsePinnedAmountsExplicitOrderAndCannotBeRepeated()
    {
        var definition = Definition() with
        {
            Effects = [new(0, EffectOperation.Damage, "manual", "Dano sintético", 5),
            new(1, EffectOperation.Heal, "manual", "Cura sintética", 3), new(2, EffectOperation.Energy, "manual", "Reposição explícita sintética", 5000),
            new(3, EffectOperation.Condition, "manual", "Condição futura arbitrada")]
        };
        var state = Apply(Fixture(), new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [definition])));
        state = Apply(state, new(AssetAction.StartScope, Id: "scope"));
        state = Apply(state, new(AssetAction.RecordManifestation, Id: "instance", ScopeId: "scope", DefinitionId: "effect", CharacterId: A, Targets: [B]));
        var frozen = JsonSerializer.Serialize(state);
        Assert.Equal("manifestation_effect_order", AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.ApplyManifestationEffect, Id: "instance", EffectOrder: 1, Reason: "Fixture")).Error);
        Assert.Equal(frozen, JsonSerializer.Serialize(state));
        state = Apply(state, new(AssetAction.ApplyManifestationEffect, Id: "instance", EffectOrder: 0, CharacterId: A, Amount: 999));
        Assert.Equal(18, state.Characters[0].Sheet!.CurrentHp);
        Assert.Equal("manifestation_effect_order", AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.ApplyManifestationEffect, Id: "instance", EffectOrder: 0, Reason: "Fixture")).Error);
        state = Apply(state, new(AssetAction.ApplyManifestationEffect, Id: "instance", EffectOrder: 1, CharacterId: A, HealingParcelIds: ["instance:effect:0"]));
        Assert.Equal(21, state.Characters[0].Sheet!.CurrentHp);
        state = Apply(state, new(AssetAction.ApplyManifestationEffect, Id: "instance", EffectOrder: 2)); Assert.Equal(1000, state.Characters[0].Sheet!.CurrentEnergy);
        Assert.Equal("manual_effect_acknowledgement_required", AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.ApplyManifestationEffect, Id: "instance", EffectOrder: 3, Reason: "Fixture")).Error);
        state = Apply(state, new(AssetAction.ApplyManifestationEffect, Id: "instance", EffectOrder: 3, ManualAcknowledgement: true));
        Assert.Equal(new[] { 0, 1, 2, 3 }, state.Assets!.Instances!.Single().AppliedEffectOrders);
    }
    [Fact]
    public void BoundIntegrityRemainsSingleSourceDuringDamageAndRestorationNeverRepairsDestroyedCopy()
    {
        var state = Apply(Fixture(), new(AssetAction.ImportCatalog, Catalog: new(Items: [Model()], Properties: [Property("integrity")])));
        state = Apply(state, new(AssetAction.CreateItem, Id: "copy", ModelId: "weapon", ModelVersion: "test-1", CharacterId: A));
        state = Apply(state, new(AssetAction.RegisterProperty, Property: new("integrity", "copy", EntityKind.Item, "integrity", "test-1", PropertyBinding.Integrity)));
        state = Apply(state, new(AssetAction.ChangeProperty, Id: "integrity", PropertyAction: PropertyAction.Write, Value: new(Number: 20)));
        state = Apply(state, new(AssetAction.WearItem, Id: "copy", Amount: 5)); Assert.Equal(15, PropertyRules.Read(state, state.Assets!.Properties!.Single())!.Number);
        state = Apply(state, new(AssetAction.RestoreProperty, Id: "integrity")); Assert.Equal(95, state.Assets!.Items!.Single().Integrity);
        state = Apply(state, new(AssetAction.ChangeProperty, Id: "integrity", PropertyAction: PropertyAction.Write, Value: new(Number: 20)));
        state = Apply(state, new(AssetAction.WearItem, Id: "copy", Amount: 100));
        state = Apply(state, new(AssetAction.RestoreProperty, Id: "integrity")); Assert.Equal(0, state.Assets!.Items!.Single().Integrity);
        Assert.Equal("destroyed_item_no_repair", AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.ChangeProperty, Id: "integrity", PropertyAction: PropertyAction.Write, Value: new(Number: 20), Reason: "Fixture")).Error);
    }
    [Fact]
    public void IndependentInstanceSurvivesRetakeWithoutGivingFormerOwnerAccess()
    {
        var state = Apply(Techniques(), new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [Definition(technique: "ordinary-tech", independent: true)])));
        state = Apply(state, new(AssetAction.StartScope, Id: "scope")); state = Apply(state, new(AssetAction.RecordManifestation, Id: "instance", DefinitionId: "effect", ScopeId: "scope", CharacterId: A));
        state = Apply(state, new(AssetAction.Retake, TechniqueId: "ordinary-tech", SoulId: "exception"));
        Assert.Equal(InstanceStatus.Active, state.Assets!.Instances!.Single().Status); Assert.False(AssetEngine.TechniqueAccess(state.Assets, "ordinary-tech", A));
        var projection = AccessPolicy.Project(state, Player)!; Assert.Single(projection.Assets!.Instances); Assert.Empty(projection.Assets.Techniques);
    }
    [Fact]
    public void ErasedConstitutionAndWillAvoidLogZeroAndMaximumReturnDoesNotRevive()
    {
        var state = Apply(Fixture(), new(AssetAction.ImportCatalog, Catalog: new(Properties: [Property("constitution"), Property("will")])));
        foreach (var (key, binding) in new[] { ("constitution", PropertyBinding.Constitution), ("will", PropertyBinding.Will) })
        {
            state = Apply(state, new(AssetAction.RegisterProperty, Property: new(key, A.ToString(), EntityKind.Character, key, "test-1", binding)));
            state = Apply(state, new(AssetAction.ChangeProperty, Id: key));
        }
        Assert.True(EnergyRules.Derive(state.Characters[0].Sheet!).IsSuccess); Assert.Equal(40, SheetRules.HpMaximum(state.Characters[0].Sheet!)); Assert.Equal(0, state.Characters[0].Sheet!.CurrentHp);
        state = Apply(state, new(AssetAction.RestoreProperty, Id: "constitution")); Assert.Equal(70, SheetRules.HpMaximum(state.Characters[0].Sheet!)); Assert.Equal(0, state.Characters[0].Sheet!.CurrentHp);
    }
    [Fact]
    public void ConsentWithdrawalDoesNotEndActiveDependentManifestation()
    {
        var state = Apply(Techniques(), new(AssetAction.BindRelic, Id: "bond", RelicId: "relic", CharacterId: A, Consent: true));
        var definition = Definition() with { Category = ManifestationCategory.Release, Origin = new(EntityKind.Relic, RelicId: "relic") };
        state = Apply(state, new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [definition])));
        state = Apply(state, new(AssetAction.StartScope, Id: "scope"));
        state = Apply(state, new(AssetAction.SetRelease, Id: "bond", Release: true));
        state = Apply(state, new(AssetAction.RecordManifestation, Id: "instance", ScopeId: "scope", DefinitionId: "effect", BondId: "bond", CharacterId: A));
        state = Apply(state, new(AssetAction.SetConsent, Id: "bond", Consent: false));
        Assert.Equal(InstanceStatus.Active, state.Assets!.Instances!.Single().Status);
        Assert.True(state.Assets.Bonds!.Single().Release);
        state = Apply(state, new(AssetAction.EndManifestation, Id: "instance")); state = Apply(state, new(AssetAction.SetRelease, Id: "bond", Release: false));
        state = Apply(state, new(AssetAction.SetConsent, Id: "bond", Consent: false));
        Assert.False(state.Assets!.Bonds!.Single().Consent);
    }
    [Fact]
    public void RarityChangesAccuracyAndDefaultIntegrityButNeverWeaponDice()
    {
        var model = Model() with { Rarity = 4, MaximumIntegrity = 0, Weapon = new("long-blades", [new(2, 6)], [AttributeKind.Strength], 2, 2) };
        var state = Apply(Fixture(), new(AssetAction.ImportCatalog, Catalog: new(Items: [model])));
        state = Apply(state, new(AssetAction.CreateItem, Id: "legendary-fixture", ModelId: "weapon", ModelVersion: "test-1", CharacterId: A));
        Assert.Equal(1600, state.Assets!.Items!.Single().Integrity); Assert.Equal(new[] { new DiceTerm(2, 6) }, state.Assets.Catalog!.Items!.Single().Weapon!.Dice);
        Assert.Equal(4, AccessPolicy.Project(state, Player)!.Assets!.Items.Single().AccuracyBonus);
    }
    [Fact]
    public void RegistryNormalizesCharacterIdsAndInventoryOverflowRejectsWithoutMutation()
    {
        var state = Apply(Fixture(), new(AssetAction.ImportCatalog, Catalog: new(Items: [Model(kind: ItemKind.Ammunition) with { WeightKg = decimal.MaxValue }], Properties: [Property()])));
        state = Apply(state, new(AssetAction.RegisterProperty, Property: new("upper-id", A.ToString().ToUpperInvariant(), EntityKind.Character, "strength", "test-1", PropertyBinding.Strength)));
        Assert.Equal(10, PropertyRules.Read(state, state.Assets!.Properties!.Single())!.Number);
        var frozen = JsonSerializer.Serialize(state);
        var result = AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.CreateItem, ModelId: "weapon", ModelVersion: "test-1", CharacterId: A, Quantity: 2, Reason: "Fixture"));
        Assert.Equal("numeric_overflow", result.Error); Assert.Equal(frozen, JsonSerializer.Serialize(state));
        var huge = Sheet() with { Resources = null }; huge = huge with { Attributes = huge.Attributes.Select(a => a.Kind == AttributeKind.Strength ? a with { NaturalValue = decimal.MaxValue } : a).ToArray() };
        var load = InventoryRules.Load(A, huge, []); Assert.True(load.Incomplete); Assert.Null(load.LiftKg);
    }
    [Fact]
    public void ConsequencesSelectOnlyTheManuallyDeclaredOutcomeBranch()
    {
        var definition = Definition() with { Effects = [new(0, EffectOperation.Damage, "success", "Dano em sucesso", 10), new(1, EffectOperation.Damage, "failure", "Dano em falha", 2)] };
        var state = Apply(Fixture(), new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [definition])));
        state = Apply(state, new(AssetAction.StartScope, Id: "scope"));
        state = Apply(state, new(AssetAction.RecordManifestation, Id: "instance", ScopeId: "scope", DefinitionId: "effect", CharacterId: A, ResolutionOutcome: "failure"));
        Assert.False(TableRules.SafeBoundary(state));
        Assert.Equal("manifestation_effect_order", AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.ApplyManifestationEffect, Id: "instance", EffectOrder: 0, Reason: "Fixture")).Error);
        state = Apply(state, new(AssetAction.ApplyManifestationEffect, Id: "instance", EffectOrder: 1)); Assert.Equal(21, state.Characters[0].Sheet!.CurrentHp);
        Assert.Equal(new[] { 1 }, state.Assets!.Instances!.Single().AppliedEffectOrders);
        Assert.True(TableRules.SafeBoundary(state));
    }

    [Fact]
    public void P1A_MergePublishedPreservesHistoricalPayloadWithoutReNormalization()
    {
        Assert.False(JsonSerializer.Serialize(new AssetState()).Contains("CatalogOrigins", StringComparison.Ordinal));
        Assert.Null(JsonSerializer.Deserialize<AssetState>("{}")!.CatalogOrigins);
        var saved = new AssetCatalog(Items: [Model()]);
        var current = new AssetCatalog(Items: [Model("second")]);
        var merged = AssetCatalogRules.MergePublished(saved, current);
        Assert.True(merged.IsSuccess, merged.Error);
        var mergedItems = Assert.IsAssignableFrom<System.Collections.Generic.IEnumerable<ItemModel>>(merged.Value!.Items);
        Assert.Equal(0, mergedItems.Single(item => item.Id == "weapon").MaximumIntegrity);
        Assert.Contains(mergedItems, item => item.Id == "second");

        var conflict = AssetCatalogRules.MergePublished(saved,
            new AssetCatalog(Items: [Model() with { MaximumIntegrity = 100 }]));
        Assert.False(conflict.IsSuccess);
        Assert.Equal("catalog_revision_conflict", conflict.Error);
    }


    [Fact]
    public void P1A_IncompleteLegacyOriginCannotBeReactivatedByGuessingIdentity()
    {
        var incompleteRelic = new AssetCatalogOrigins(
            Souls: [new CatalogSoulOrigin("p1a-legacy-soul", null)],
            Relics: [new CatalogRelicOrigin("p1a-legacy-relic", null, null)]);
        var relic = new Relic("p1a-legacy-relic", "Relíquia", "p1a-legacy-soul",
            "Personalidade", "História", "Mundo interno", "Forma", 100, 100);
        Assert.False(AssetCatalogOriginRules.RelicIdentityMatches(incompleteRelic, relic, existingSource: false));
        Assert.True(AssetCatalogOriginRules.RelicIdentityMatches(incompleteRelic, relic, existingSource: true));

        var incompleteSoul = new AssetCatalogOrigins(
            Souls: [new CatalogSoulOrigin("p1a-legacy-soul", null)],
            Relics: [new CatalogRelicOrigin("p1a-legacy-relic", "p1a-legacy-soul", 100)]);
        var soul = new SoulRecord("p1a-legacy-soul", "Alma", FrederickException: false);
        Assert.False(AssetCatalogOriginRules.SoulIdentityMatches(incompleteSoul, soul, existingSource: false));
        Assert.True(AssetCatalogOriginRules.SoulIdentityMatches(incompleteSoul, soul, existingSource: true));
    }

}
