using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed partial class VoxInstantTests
{
    private static readonly Guid A = CombatEngineTests.A, B = CombatEngineTests.B;
    private static readonly Guid C = Guid.Parse("00000000-0000-4000-8000-000000000014");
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
    private static CampaignState Fixture(ManifestationDefinition d, SheetState? sheet = null, bool combat = false, ManifestationDefinition? other = null, bool third = false)
    {
        var state = new CampaignState(Guid.NewGuid(), "Fixture", 7, [],
            [new(A, "A", "", "", "", true, null, Sheet: sheet ?? Sheet(d)), new(B, "B", "", "", "", true, null, Sheet: CombatEngineTests.Sheet())],
            [], [], [], [], [], [], [], Timeline: new());
        if (third) state = state with { Characters = [.. state.Characters, new(C, "C", "", "", "", true, null, Sheet: CombatEngineTests.Sheet())] };
        state = Apply(state, new(AssetAction.ImportCatalog, Reason: "Fixture", Catalog: new(Manifestations: other is null ? [d] : [d, other])));
        if (!combat) return Apply(state, new(AssetAction.StartScope, Id: "scope", Reason: "Fixture"));
        var created = CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.Create, Name: "Duelo", Reason: "Fixture",
            Profiles: third ? [CombatEngineTests.Profile(A), CombatEngineTests.Profile(B, x: 1), CombatEngineTests.Profile(C, x: 2)] : [CombatEngineTests.Profile(A), CombatEngineTests.Profile(B, x: 1)]), "fixture-seed");
        Assert.True(created.IsSuccess, created.Error);
        return CombatEngineTests.Do(created.Value!, new(CombatAction.Start, PhysicalRolls: third ? [new(20, 20), new(20, 2), new(20, 1)] : [new(20, 20), new(20, 1)]));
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
    public void BonusActionVoxSpendsTheBonusActionAndNeverTheMasterUse()
    {
        var d = Definition() with { Activation = Definition().Activation with { ActionCost = "bonus" } };
        var state = Fixture(d, combat: true); var next = Apply(state, Cast(state, d));
        var turn = CombatEngineTests.Encounter(next).Turn!;
        Assert.Equal((true, false), (turn.MainAvailable, turn.BonusAvailable));
        Reject(next, Cast(next, d, "again"), "combat_action_unavailable");
        Reject(state, Cast(state, d) with { VoxUseMasterBonus = true }, "vox_master_bonus_unavailable");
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

    private static ManifestationDefinition DamageDefinition(ResolutionKind resolution = ResolutionKind.Attack, int grade = 1) => Definition(grade) with
    {
        Targeting = new(Resolution: resolution, Attribute: resolution == ResolutionKind.Save ? AttributeKind.Will : AttributeKind.Intelligence),
        Effects = [new(0, EffectOperation.Damage, "always", "Fixture dano", VoxDice: new(2, 10), VoxDamageType: DamageType.Physical)]
    };

    private static AssetChange DamageVox(int natural, string id = "cast") => new(AssetAction.ApplyManifestationEffect,
        Id: id, Reason: "Fixture", CharacterId: B, EffectOrder: 0, ManualAcknowledgement: true, VoxRolls: [10, 10], VoxResolutionRoll: natural);

    // Só o que rola acerto é ataque: gasta a marca da finta ao ser pago, contra quem for. Resistência e recusa não gastam.
    [Theory]
    [InlineData(ResolutionKind.Attack, 0)]
    [InlineData(ResolutionKind.Save, 1)]
    public void AnAttackVoxIsTheNextAttack(ResolutionKind resolution, int left)
    {
        var d = DamageDefinition(resolution); var state = Fixture(d, combat: true); var e = state.Encounters!.Single();
        state = state with { Encounters = [e with { Participants = [.. e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Talents = new(Openings: [new(TalentOpeningKind.Unanswered, C, 0, 2)]) } : p)] }] };
        int Marks(CampaignState at) => at.Encounters!.Single().Participants.Single(p => p.Profile.CharacterId == A).Talents?.Openings?.Length ?? 0;
        Assert.Equal(1, Marks(state)); Assert.Equal(left, Marks(Apply(state, Cast(state, d))));
    }

    private static ManifestationDefinition AreaDamageDefinition()
    {
        var d = DamageDefinition(ResolutionKind.Save);
        return d with { Targeting = d.Targeting with { Area = "gm-selected", RangeMetres = 5 } };
    }

    private static AssetChange AreaDamageVox(int b = 10, int c = 11, string id = "cast") => new(AssetAction.ApplyManifestationEffect,
        Id: id, Reason: "Fixture área", EffectOrder: 0, ManualAcknowledgement: true, VoxRolls: [10, 10],
        VoxAreaSaves: [new(B, b), new(C, c)]);

    [Fact]
    public void AreaDamageUsesOnePaymentSharedDiceAndIndividualSaves()
    {
        var d = AreaDamageDefinition();
        var state = Fixture(d, combat: true, third: true);
        var hpB = CombatEngineTests.Character(state, B).CurrentHp;
        var hpC = CombatEngineTests.Character(state, C).CurrentHp;
        state = Apply(state, Cast(state, d) with { Targets = [B, C] });
        Assert.True(Assert.Single(state.Assets!.Instances!).VoxDamage!.Area);
        state = Apply(state, AreaDamageVox());
        var instance = Assert.Single(state.Assets!.Instances!);
        var receipts = instance.VoxAreaDamageResults!;
        Assert.Equal(new[] { B, C }, receipts.Select(r => r.TargetId));
        Assert.True(receipts[0].Hit);
        Assert.False(receipts[1].Hit);
        Assert.Equal(2m, receipts[0].HpLost);
        Assert.Equal(0m, receipts[1].HpLost);
        Assert.Equal(hpB - 2, CombatEngineTests.Character(state, B).CurrentHp);
        Assert.Equal(hpC, CombatEngineTests.Character(state, C).CurrentHp);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Assert.Equal(new[] { 0 }, instance.AppliedEffectOrders);
        Reject(state, AreaDamageVox(), "manifestation_effect_order");
    }

    [Fact]
    public void AreaDamageRejectsDuplicateOutsideOrOutOfRangeTargetsBeforeCost()
    {
        var d = AreaDamageDefinition();
        var state = Fixture(d, combat: true, third: true);
        var cast = Cast(state, d) with { Targets = [B, C] };
        Reject(state, cast with { Targets = [B, B] }, "invalid_vox_cast_command");
        Reject(state, cast with { Targets = [B, A] }, "vox_area_targets_invalid");
        Reject(At(state, C, new(6)), cast, "vox_target_out_of_range");
        Assert.True(CombatEngineTests.Encounter(state).Turn!.MainAvailable);
        Assert.Equal(1000m, CombatEngineTests.Character(state, A).CurrentEnergy);
    }

    [Fact]
    public void AreaDamageRejectsMissingDuplicateForgedAndSingleTargetResolutionAtomically()
    {
        var d = AreaDamageDefinition();
        var state = Fixture(d, combat: true, third: true);
        state = Apply(state, Cast(state, d) with { Targets = [B, C] });
        var resolution = AreaDamageVox();
        Reject(state, resolution with { VoxAreaSaves = [new(B, 10)] }, "invalid_vox_area_resolution");
        Reject(state, resolution with { VoxAreaSaves = [new(B, 10), new(B, 10)] }, "invalid_vox_area_resolution");
        Reject(state, resolution with { VoxAreaSaves = [new(B, 10), new(A, 10)] }, "invalid_vox_area_resolution");
        Reject(state, AreaDamageVox(c: 21), "invalid_vox_area_resolution");
        Reject(state, DamageVox(10), "invalid_vox_area_resolution");
        Reject(state, resolution with { VoxRolls = [10, 11] }, "invalid_vox_damage_resolution");
        Assert.Null(Assert.Single(state.Assets!.Instances!).VoxAreaDamageResults);
        Assert.Empty(CombatEngineTests.Character(state, B).Resources!.Health!.Parcels!);
    }

    [Fact]
    public void AreaDamageRollsBackEarlierImpactWhenLaterTargetCannotReceiveDamage()
    {
        var d = AreaDamageDefinition();
        var state = Fixture(d, combat: true, third: true);
        state = Apply(state, Cast(state, d) with { Targets = [B, C] });
        var sheet = CombatEngineTests.Character(state, C);
        state = state with
        {
            Characters = state.Characters.Select(c => c.Id == C ? c with
            {
                Sheet = sheet with { CurrentHp = 0, Resources = sheet.Resources! with { Health = sheet.Resources!.Health! with { Life = LifeState.Dead } } }
            } : c).ToList()
        };
        Reject(state, AreaDamageVox(10, 10), "dead_no_revival");
        Assert.Empty(CombatEngineTests.Character(state, B).Resources!.Health!.Parcels!);
        Assert.Null(Assert.Single(state.Assets!.Instances!).VoxAreaDamageResults);
    }

    [Fact]
    public void AreaDamageRecitedPinsAmplificationForEveryTarget()
    {
        var d = AreaDamageDefinition();
        var state = Fixture(d, combat: true, third: true);
        state = Apply(state, Begin(state, d) with { Targets = [B, C] });
        state = Apply(state, Resolve(5));
        state = Apply(state, AreaDamageVox(10, 10, "recitation"));
        var receipts = Assert.Single(state.Assets!.Instances!).VoxAreaDamageResults!;
        Assert.Equal(2, receipts.Length);
        Assert.All(receipts, r => { Assert.Equal(14m, r.Difficulty); Assert.Equal(3m, r.HpLost); });
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
    }

    [Fact]
    public void AreaDamageDoesNotEnableArbitraryAreaTextOrAttackArea()
    {
        var d = AreaDamageDefinition();
        Assert.True(VoxInstantRules.Supported(d));
        Assert.False(VoxInstantRules.Supported(d with { Targeting = d.Targeting with { Area = "cone de 10 metros" } }));
        Assert.False(VoxInstantRules.Supported(d with { Targeting = d.Targeting with { Resolution = ResolutionKind.Attack } }));
        var single = DamageDefinition();
        var state = Fixture(single, combat: true);
        state = Apply(state, Cast(state, single));
        Reject(state, DamageVox(20) with { VoxAreaSaves = [new(B, 1)] }, "invalid_vox_area_resolution");
    }

    [Theory]
    [InlineData(1, false, false, 0)]
    [InlineData(10, false, false, 0)]
    [InlineData(11, true, false, 2)]
    [InlineData(20, true, true, 3)]
    public void DiceDamageUsesPassiveDefenseNaturalRulesAndNoSecondPayment(int natural, bool hit, bool critical, int expected)
    {
        var d = DamageDefinition();
        var state = Fixture(d, combat: true);
        var hp = CombatEngineTests.Character(state, B).CurrentHp;
        state = Apply(state, Cast(state, d));
        state = Apply(state, DamageVox(natural));
        var receipt = Assert.Single(state.Assets!.Instances!).VoxDamageResult!;
        Assert.Equal(hit, receipt.Hit);
        Assert.Equal(critical, receipt.Critical);
        Assert.Equal((decimal)expected, receipt.HpLost);
        Assert.Equal(hp - expected, CombatEngineTests.Character(state, B).CurrentHp);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Assert.False(CombatEngineTests.Encounter(state).Turn!.MainAvailable);
        Reject(state, DamageVox(natural), "manifestation_effect_order");
    }

    [Theory]
    [InlineData(10, true, 2)]
    [InlineData(11, false, 0)]
    public void DiceDamageSaveUsesCasterDifficultyAndTargetAttribute(int natural, bool hit, int expected)
    {
        var d = DamageDefinition(ResolutionKind.Save);
        var state = Fixture(d, combat: true);
        state = Apply(state, Cast(state, d));
        state = Apply(state, DamageVox(natural));
        var receipt = Assert.Single(state.Assets!.Instances!).VoxDamageResult!;
        Assert.Equal(11m, receipt.Difficulty);
        Assert.Equal(hit, receipt.Hit);
        Assert.Equal((decimal)expected, receipt.HpLost);
        Assert.False(receipt.Critical);
    }

    [Theory]
    [InlineData(10, false, 2)]
    [InlineData(11, true, 1)]
    public void DiceDamageOptionalHalfOnSavePreservesFullMagnitudeAndReceipt(int natural, bool partial, int expected)
    {
        var d = DamageDefinition(ResolutionKind.Save);
        d = d with { Targeting = d.Targeting with { VoxHalfDamageOnSave = true } };
        var state = Fixture(d, combat: true);
        var hp = CombatEngineTests.Character(state, B).CurrentHp;
        state = Apply(state, Cast(state, d));
        Assert.True(Assert.Single(state.Assets!.Instances!).VoxDamage!.HalfDamageOnSave);
        state = Apply(state, DamageVox(natural));
        var receipt = Assert.Single(state.Assets!.Instances!).VoxDamageResult!;
        Assert.Equal(!partial, receipt.Hit);
        Assert.Equal(partial, receipt.Partial);
        Assert.False(receipt.Critical);
        Assert.Equal(2m, receipt.Magnitude);
        Assert.Equal((decimal)expected, receipt.HpLost);
        Assert.Equal(hp - expected, CombatEngineTests.Character(state, B).CurrentHp);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Reject(state, DamageVox(natural), "manifestation_effect_order");
    }

    [Fact]
    public void AreaDamageOptionalHalfOnSaveUsesIndependentOutcomesAndOnePayment()
    {
        var d = AreaDamageDefinition();
        d = d with { Targeting = d.Targeting with { VoxHalfDamageOnSave = true } };
        var state = Fixture(d, combat: true, third: true);
        var hpB = CombatEngineTests.Character(state, B).CurrentHp;
        var hpC = CombatEngineTests.Character(state, C).CurrentHp;
        state = Apply(state, Cast(state, d) with { Targets = [B, C] });
        state = Apply(state, AreaDamageVox());
        var receipts = Assert.Single(state.Assets!.Instances!).VoxAreaDamageResults!;
        Assert.False(receipts[0].Partial);
        Assert.True(receipts[1].Partial);
        Assert.Equal(2m, receipts[0].HpLost);
        Assert.Equal(1m, receipts[1].HpLost);
        Assert.Equal(hpB - 2, CombatEngineTests.Character(state, B).CurrentHp);
        Assert.Equal(hpC - 1, CombatEngineTests.Character(state, C).CurrentHp);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
    }

    [Fact]
    public void OptionalHalfOnSaveAppliesAfterRecitationAndBeforeTypedImmunity()
    {
        var d = AreaDamageDefinition();
        d = d with { Targeting = d.Targeting with { VoxHalfDamageOnSave = true } };
        var state = Fixture(d, combat: true, third: true);
        var encounter = CombatEngineTests.Encounter(state);
        state = state with
        {
            Encounters = [encounter with { Participants = encounter.Participants.Select(p => p.Profile.CharacterId == C
                ? p with { Profile = p.Profile with { Traits = [new(DamageType.Physical, Immune: true)] } } : p).ToArray() }]
        };
        state = Apply(state, Begin(state, d) with { Targets = [B, C] });
        state = Apply(state, Resolve(5));
        state = Apply(state, AreaDamageVox(14, 14, "recitation"));
        var receipts = Assert.Single(state.Assets!.Instances!).VoxAreaDamageResults!;
        Assert.True(receipts[0].Partial);
        Assert.True(receipts[1].Partial);
        Assert.Equal(3m, receipts[0].Magnitude);
        Assert.Equal(1m, receipts[0].HpLost);
        Assert.Equal(0m, receipts[1].HpLost);
        Assert.Equal(0m, receipts[1].Damage!.Final);
    }

    [Fact]
    public void OptionalHalfOnSaveRejectsAttackConditionManualAndForeignDefinitions()
    {
        var attack = DamageDefinition();
        attack = attack with { Targeting = attack.Targeting with { VoxHalfDamageOnSave = true } };
        var condition = ConditionDefinition();
        condition = condition with { Targeting = condition.Targeting with { VoxHalfDamageOnSave = true } };
        var manual = Definition() with { Targeting = new(VoxHalfDamageOnSave: true) };
        var save = DamageDefinition(ResolutionKind.Save);
        save = save with { Targeting = save.Targeting with { VoxHalfDamageOnSave = true } };
        Assert.True(AssetCatalogRules.ValidManifestation(save));
        Assert.True(VoxInstantRules.Supported(save));
        foreach (var invalid in new[] { attack, condition, manual, save with { Category = ManifestationCategory.Relic, VoxGrade = null } })
        {
            Assert.False(AssetCatalogRules.ValidManifestation(invalid));
            Assert.False(VoxInstantRules.Supported(invalid));
        }
    }

    [Fact]
    public void KnownRecitedDamagePinsAmplificationAndUsesImpactLedger()
    {
        var d = DamageDefinition();
        var state = Fixture(d, combat: true);
        state = Apply(state, Begin(state, d));
        state = Apply(state, Resolve(5));
        state = Apply(state, DamageVox(8, "recitation"));
        var receipt = Assert.Single(state.Assets!.Instances!).VoxDamageResult!;
        Assert.Equal(11m, receipt.Total);
        Assert.Equal(3m, receipt.Magnitude);
        Assert.Equal(3m, receipt.HpLost);
        var parcel = Assert.Single(CombatEngineTests.Character(state, B).Resources!.Health!.Parcels!);
        Assert.Equal(d.Id, parcel.Impact!.Source!.DefinitionId);
    }

    [Fact]
    public void DiceDamageRejectsWrongTargetAndForgedRollsBeforeApplying()
    {
        var d = DamageDefinition();
        var outside = Fixture(d);
        Reject(outside, Cast(outside, d), "vox_damage_requires_encounter");
        var state = Fixture(d, combat: true);
        Reject(state, Cast(state, d) with { Targets = [A] }, "vox_damage_single_target_required");
        state = Apply(state, Cast(state, d));
        Reject(state, DamageVox(21), "invalid_vox_damage_resolution");
        Reject(state, DamageVox(20) with { VoxRolls = [11, 10] }, "invalid_vox_damage_resolution");
        Reject(state, DamageVox(20) with { CharacterId = A }, "invalid_vox_damage_resolution");
        Reject(state, DamageVox(20) with { Amount = 99 }, "invalid_vox_damage_resolution");
    }

    [Fact]
    public void DiceDamageHonorsTypedImmunityAndRecordsZeroImpact()
    {
        var d = DamageDefinition();
        var state = Fixture(d, combat: true);
        var encounter = CombatEngineTests.Encounter(state);
        state = state with
        {
            Encounters = [encounter with { Participants = encounter.Participants.Select(p => p.Profile.CharacterId == B
                ? p with { Profile = p.Profile with { Traits = [new(DamageType.Physical, Immune: true)] } } : p).ToArray() }]
        };
        state = Apply(state, Cast(state, d));
        state = Apply(state, DamageVox(20));
        var receipt = Assert.Single(state.Assets!.Instances!).VoxDamageResult!;
        Assert.True(receipt.Hit);
        Assert.Equal(0m, receipt.HpLost);
        Assert.Equal(0m, receipt.Damage!.Final);
        Assert.Empty(CombatEngineTests.Character(state, B).Resources!.Health!.Parcels!);
    }

    [Fact]
    public void DiceDamageCannotBeResolvedInAnotherTurn()
    {
        var d = DamageDefinition();
        var state = Fixture(d, combat: true);
        state = Apply(state, Cast(state, d));
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: A));
        Reject(state, DamageVox(20), "vox_damage_window_closed");
    }

    [Fact]
    public void DiceDamageCatalogRejectsUntypedAndForeignOrigins()
    {
        var d = DamageDefinition();
        Assert.True(AssetCatalogRules.ValidManifestation(d));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Effects = [d.Effects[0] with { VoxDamageType = null }] }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Effects = [d.Effects[0] with { VoxDamageType = DamageType.Primordial }] }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Category = ManifestationCategory.Relic, VoxGrade = null }));
    }

    private static ManifestationDefinition ConditionDefinition() => Definition() with
    {
        Targeting = new(Resolution: ResolutionKind.Save, Attribute: AttributeKind.Will),
        Effects = [new(0, EffectOperation.Condition, "always", "Fixture de silêncio", VoxCondition: new("silenced", 2))]
    };
    private static ManifestationDefinition CompositeDefinition()
    {
        var d = ConditionDefinition();
        return d with
        {
            Targeting = d.Targeting with { VoxSharedSave = true },
            Effects = [d.Effects[0], DamageDefinition(ResolutionKind.Save).Effects[0] with { Order = 1 }]
        };
    }

    [Theory]
    [InlineData(10, true, 2)]
    [InlineData(11, false, 0)]
    public void CompositeVoxSharesSaveAndCommitsBothEffectsOnce(int natural, bool affected, int hpLost)
    {
        var d = CompositeDefinition();
        Assert.True(VoxInstantRules.Supported(d));
        var state = Fixture(d, combat: true);
        var hp = CombatEngineTests.Character(state, B).CurrentHp;
        state = Apply(state, Cast(state, d));
        state = Apply(state, DamageVox(natural));
        var instance = Assert.Single(state.Assets!.Instances!);
        Assert.Equal(new[] { 0, 1 }, instance.AppliedEffectOrders);
        var condition = instance.VoxConditionResult!;
        var damage = instance.VoxDamageResult!;
        Assert.Equal(condition.Total, damage.Total);
        Assert.Equal(condition.Difficulty, damage.Difficulty);
        Assert.Equal(affected, condition.Applied);
        Assert.Equal(affected, damage.Hit);
        Assert.Equal((decimal)hpLost, damage.HpLost);
        Assert.Equal(hp - hpLost, CombatEngineTests.Character(state, B).CurrentHp);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Assert.True(TableRules.SafeBoundary(state));
        Reject(state, DamageVox(natural), "manifestation_effect_order");
    }

    [Fact]
    public void CompositeVoxKnownRecitationSharesAmplifiedDifficultyAndDamage()
    {
        var d = CompositeDefinition();
        var state = Fixture(d, combat: true);
        state = Apply(state, Begin(state, d));
        state = Apply(state, Resolve(5));
        state = Apply(state, DamageVox(13, "recitation"));
        var instance = Assert.Single(state.Assets!.Instances!);
        Assert.Equal(14m, instance.VoxConditionResult!.Difficulty);
        Assert.Equal(14m, instance.VoxDamageResult!.Difficulty);
        Assert.True(instance.VoxConditionResult!.Applied);
        Assert.Equal(3m, instance.VoxDamageResult!.HpLost);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
    }

    [Fact]
    public void CompositeVoxRejectsLateInvalidDamageWithoutPublishingCondition()
    {
        var d = CompositeDefinition();
        var state = Fixture(d, combat: true);
        state = Apply(state, Cast(state, d));
        Reject(state, DamageVox(10) with { VoxRolls = [10, 11] }, "invalid_vox_damage_resolution");
        Assert.Empty(CombatEngineTests.Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).Conditions ?? []);
        Assert.Empty(Assert.Single(state.Assets!.Instances!).AppliedEffectOrders ?? []);
        Reject(state, DamageVox(10) with { EffectOrder = 1 }, "manifestation_effect_order");
        Reject(state with { Table = new(Paused: true) }, DamageVox(10), "vox_composite_window_closed");
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
    }

    [Fact]
    public void CompositeVoxRequiresExplicitSharedSaveAndRejectsUnsupportedCombinations()
    {
        var d = CompositeDefinition();
        Assert.False(VoxInstantRules.Supported(d with { Targeting = d.Targeting with { VoxSharedSave = false } }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Targeting = d.Targeting with { Area = "gm-selected" } }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Targeting = d.Targeting with { VoxHalfDamageOnSave = true } }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Effects = [d.Effects[1], d.Effects[0]] }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Category = ManifestationCategory.VoxZero }));
    }

    private static AssetChange ConditionRoll(int natural, string id = "cast") => new(AssetAction.ApplyManifestationEffect,
        Id: id, Reason: "Fixture", CharacterId: B, EffectOrder: 0, ManualAcknowledgement: true, VoxResolutionRoll: natural);

    [Theory]
    [InlineData(10, false)]
    [InlineData(11, true)]
    public void ConditionVoxResolvesSaveAndConsumesNoSecondPayment(int natural, bool resisted)
    {
        var d = ConditionDefinition();
        var state = Fixture(d, combat: true);
        state = Apply(state, Cast(state, d));
        state = Apply(state, ConditionRoll(natural));
        var receipt = Assert.Single(state.Assets!.Instances!).VoxConditionResult!;
        Assert.Equal(11m, receipt.Difficulty);
        Assert.Equal(resisted, receipt.Resisted);
        Assert.Equal(!resisted, receipt.Applied);
        var conditions = CombatEngineTests.Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).Conditions ?? [];
        if (resisted) Assert.Empty(conditions);
        else
        {
            var condition = Assert.Single(conditions);
            Assert.Equal(receipt.ConditionId, condition.Id);
            Assert.Equal(ActionRestriction.Speech, condition.Restrictions);
            Assert.Equal(2, condition.Remaining);
            Assert.Equal(A, condition.SourceCharacter);
        }
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Assert.True(TableRules.SafeBoundary(state));
        Reject(state, ConditionRoll(natural), "manifestation_effect_order");
    }

    [Fact]
    public void ConditionVoxRecitationRaisesDifficultyAndExpiresThroughCombatTicks()
    {
        var d = ConditionDefinition();
        var state = Fixture(d, combat: true);
        state = Apply(state, Begin(state, d));
        state = Apply(state, Resolve(5));
        state = Apply(state, ConditionRoll(13, "recitation"));
        Assert.Equal(14m, Assert.Single(state.Assets!.Instances!).VoxConditionResult!.Difficulty);
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: A));
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: B));
        Assert.Equal(1, Assert.Single(CombatEngineTests.Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).Conditions!).Remaining);
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: A));
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: B));
        Assert.Empty(CombatEngineTests.Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).Conditions ?? []);
    }

    [Fact]
    public void ConditionVoxPreservesExistingConditionAndRejectsForgedResolution()
    {
        var d = ConditionDefinition();
        var outside = Fixture(d);
        Reject(outside, Cast(outside, d), "vox_condition_requires_encounter");
        var state = Fixture(d, combat: true);
        state = CombatEngineTests.Do(state, new(CombatAction.AddCondition, TargetId: B, Condition: new("prior", "silenced", "Fixture", Remaining: 4)));
        state = Apply(state, Cast(state, d));
        Reject(state, ConditionRoll(0), "invalid_vox_condition_resolution");
        Reject(state, ConditionRoll(1) with { CharacterId = A }, "invalid_vox_condition_resolution");
        Reject(state, ConditionRoll(1) with { Amount = 99 }, "invalid_vox_condition_resolution");
        Reject(state with { Table = new(Paused: true) }, ConditionRoll(1), "vox_condition_window_closed");
        var resolved = Apply(state, ConditionRoll(1));
        var receipt = Assert.Single(resolved.Assets!.Instances!).VoxConditionResult!;
        Assert.False(receipt.Resisted);
        Assert.False(receipt.Applied);
        var prior = Assert.Single(CombatEngineTests.Encounter(resolved).Participants.Single(p => p.Profile.CharacterId == B).Conditions!);
        Assert.Equal("prior", prior.Id);
        Assert.Equal(4, prior.Remaining);
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: A));
        Reject(state, ConditionRoll(1), "vox_condition_window_closed");
    }

    [Fact]
    public void ConditionVoxCatalogRejectsUnsupportedPeriodicAndForeignEffects()
    {
        var d = ConditionDefinition();
        Assert.True(AssetCatalogRules.ValidManifestation(d));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Effects = [d.Effects[0] with { VoxCondition = new("bleeding", 2) }] }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Effects = [d.Effects[0] with { VoxCondition = new("silenced", 0) }] }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Effects = [d.Effects[0] with { Amount = 1 }] }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Category = ManifestationCategory.Relic, VoxGrade = null }));
    }

    private static ManifestationDefinition RemovalDefinition() => Definition() with
    {
        Effects = [new(0, EffectOperation.Condition, "always", "Fixture de remoção", VoxCondition: new("pain", 0, Remove: true))]
    };

    private static AssetChange RemovalRequest(Guid target, string id = "cast") => new(AssetAction.ApplyManifestationEffect,
        Id: id, Reason: "Fixture", CharacterId: target, EffectOrder: 0, ManualAcknowledgement: true);

    [Fact]
    public void RemovalVoxRemovesOnlyAuthorizedOrdinaryConditionWithoutSecondPayment()
    {
        var d = RemovalDefinition();
        var state = Fixture(d, combat: true);
        state = CombatEngineTests.Do(state, new(CombatAction.AddCondition, TargetId: B, Condition: new("ordinary", "pain", "Fixture", Remaining: 3)));
        state = CombatEngineTests.Do(state, new(CombatAction.AddCondition, TargetId: B, Condition: new("independent", "pain", "Fixture", Remaining: 3, Independent: true)));
        state = CombatEngineTests.Do(state, new(CombatAction.AddCondition, TargetId: B, Condition: new("other", "slowed", "Fixture", Remaining: 3)));
        state = Apply(state, Cast(state, d));
        var request = RemovalRequest(B);
        Reject(state, request with { VoxResolutionRoll = 20 }, "invalid_vox_condition_resolution");
        Reject(state, request with { CharacterId = A }, "invalid_vox_condition_resolution");
        Reject(state, request with { ManualAcknowledgement = false }, "invalid_vox_condition_resolution");
        Reject(state with { Table = new(Paused: true) }, request, "vox_condition_window_closed");
        state = Apply(state, request);
        var receipt = Assert.Single(state.Assets!.Instances!).VoxConditionResult!;
        Assert.True(receipt.Removal);
        Assert.True(receipt.Applied);
        Assert.Equal("ordinary", receipt.ConditionId);
        var conditions = CombatEngineTests.Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).Conditions!;
        Assert.Equal(2, conditions.Length);
        Assert.Contains(conditions, c => c.Id == "independent");
        Assert.Contains(conditions, c => c.Id == "other");
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Reject(state, request, "manifestation_effect_order");
    }

    [Theory]
    [InlineData(int.MaxValue, 0)]
    [InlineData(3, 1)]
    public void RemovalVoxPreservesPermanentAndPeriodicConditions(int remaining, int periodic)
    {
        var d = RemovalDefinition();
        var state = Fixture(d, combat: true);
        state = CombatEngineTests.Do(state, new(CombatAction.AddCondition, TargetId: B,
            Condition: new("protected", "pain", "Fixture", Remaining: remaining, PeriodicHpFraction: periodic)));
        state = Apply(state, Cast(state, d));
        state = Apply(state, RemovalRequest(B));
        var receipt = Assert.Single(state.Assets!.Instances!).VoxConditionResult!;
        Assert.True(receipt.Removal);
        Assert.False(receipt.Applied);
        Assert.Null(receipt.ConditionId);
        Assert.Equal("protected", Assert.Single(CombatEngineTests.Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).Conditions!).Id);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
    }

    [Fact]
    public void RemovalVoxAllowsSelfWithoutResistance()
    {
        var d = RemovalDefinition();
        var state = Fixture(d, combat: true);
        state = CombatEngineTests.Do(state, new(CombatAction.AddCondition, TargetId: A, Condition: new("own", "pain", "Fixture", Remaining: 3)));
        state = Apply(state, Cast(state, d) with { Targets = [A] });
        state = Apply(state, RemovalRequest(A));
        Assert.True(Assert.Single(state.Assets!.Instances!).VoxConditionResult!.Applied);
        Assert.Empty(CombatEngineTests.Encounter(state).Participants.Single(p => p.Profile.CharacterId == A).Conditions ?? []);
    }

    [Fact]
    public void RemovalVoxCatalogRequiresExplicitSupportedTypeAndManualResolution()
    {
        var d = RemovalDefinition();
        Assert.True(AssetCatalogRules.ValidManifestation(d));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Effects = [d.Effects[0] with { VoxCondition = new("unconscious", 0, Remove: true) }] }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Effects = [d.Effects[0] with { VoxCondition = new("bleeding", 0, Remove: true) }] }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Effects = [d.Effects[0] with { VoxCondition = new("pain", 2, Remove: true) }] }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Targeting = new(Resolution: ResolutionKind.Save, Attribute: AttributeKind.Will) }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Targeting = new(Area: "gm-selected") }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Origin = new(EntityKind.Relic, RelicId: "fixture") }));
    }

    private static ManifestationDefinition IntegrityDefinition(bool repair = false) => Definition() with
    {
        Effects = [new(0, EffectOperation.Integrity, "always", "Fixture integridade", VoxDice: new(2, 10), VoxIntegrityRepair: repair)]
    };

    private static CampaignState IntegrityItems(CampaignState state)
    {
        var model = new ItemModel("fixture-item", "v1", "Fixture", ItemKind.Tool, "Fixture", true, WeightKg: 1);
        state = Apply(state, new(AssetAction.ImportCatalog, Reason: "Fixture", Catalog: new(Items: [model])));
        foreach (var id in new[] { "copy-b", "other" })
            state = Apply(state, new(AssetAction.CreateItem, Id: id, Reason: "Fixture", CharacterId: B, ModelId: model.Id, ModelVersion: model.Version));
        return state;
    }

    private static AssetChange IntegrityRoll(string id = "cast") => new(AssetAction.ApplyManifestationEffect,
        Id: id, Reason: "Fixture", EffectOrder: 0, ManualAcknowledgement: true, VoxRolls: [10, 10]);

    [Theory]
    [InlineData(false, 98)]
    [InlineData(true, 100)]
    public void DiceIntegrityUsesPinnedCopyAndCapsRepair(bool repair, int expected)
    {
        var d = IntegrityDefinition(repair);
        var state = IntegrityItems(Fixture(d));
        if (repair) state = Apply(state, new(AssetAction.WearItem, Id: "copy-b", Amount: 1, Reason: "Fixture"));
        state = Apply(state, Cast(state, d) with { Parameters = "copy-b" });
        state = Apply(state, IntegrityRoll());
        var receipt = Assert.Single(state.Assets!.Instances!).VoxIntegrityResult!;
        Assert.Equal("copy-b", receipt.ItemId);
        Assert.Equal(2m, receipt.Magnitude);
        Assert.Equal((decimal)expected, receipt.After);
        Assert.Equal(100m, state.Assets!.Items!.Single(i => i.Id == "other").Integrity);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Reject(state, IntegrityRoll(), "manifestation_effect_order");
    }

    [Fact]
    public void DiceIntegrityRecitedKnownAmplifiesAndDestroysWithoutRepairBypass()
    {
        var d = IntegrityDefinition();
        var state = IntegrityItems(Fixture(d, combat: true));
        state = Apply(state, new(AssetAction.WearItem, Id: "copy-b", Amount: 98, Reason: "Fixture"));
        state = Apply(state, Begin(state, d) with { Parameters = "copy-b" });
        state = Apply(state, Resolve(5));
        state = Apply(state, IntegrityRoll("recitation"));
        var receipt = Assert.Single(state.Assets!.Instances!).VoxIntegrityResult!;
        Assert.Equal(3m, receipt.Magnitude);
        Assert.Equal(0m, receipt.After);
        Assert.True(InventoryRules.IsDestroyed(state.Assets!.Items!.Single(i => i.Id == "copy-b")));
        Reject(state, new(AssetAction.RepairItem, Id: "copy-b", Amount: 1, Reason: "Fixture"), "destroyed_item_no_repair");
    }

    [Fact]
    public void DiceIntegrityRejectsWrongOwnerForgedRollAndTransferredCopy()
    {
        var d = IntegrityDefinition();
        var state = IntegrityItems(Fixture(d));
        Reject(state, Cast(state, d) with { Parameters = "missing" }, "vox_integrity_item_unavailable");
        Reject(state, Cast(state, d) with { Parameters = "copy-b", Targets = [A] }, "vox_integrity_item_unavailable");
        state = Apply(state, Cast(state, d) with { Parameters = "copy-b" });
        Reject(state, IntegrityRoll() with { VoxRolls = [11, 10] }, "invalid_vox_integrity_resolution");
        Reject(state, IntegrityRoll() with { Parameters = "other" }, "invalid_vox_integrity_resolution");
        state = Apply(state, new(AssetAction.MoveItem, Id: "copy-b", CharacterId: A, Position: "mochila", Reason: "Fixture"));
        Reject(state, IntegrityRoll(), "vox_integrity_item_unavailable");
        var destroyed = Apply(state, new(AssetAction.WearItem, Id: "other", Amount: 100, Reason: "Fixture"));
        Reject(destroyed, Cast(destroyed, d, "second") with { Parameters = "other" }, "vox_integrity_item_unavailable");
    }

    [Fact]
    public void DiceIntegrityResolvesOwnPendingStepButPreservesOtherBoundaryGuards()
    {
        var d = IntegrityDefinition();
        var state = IntegrityItems(Fixture(d));
        state = Apply(state, Cast(state, d) with { Parameters = "copy-b" });
        Assert.False(TableRules.SafeBoundary(state));
        Reject(state with { Table = new(Paused: true) }, IntegrityRoll(), "vox_integrity_window_closed");
        var assets = state.Assets!;
        var pending = Assert.Single(assets.Instances!);
        var conflicting = state with { Assets = assets with { Instances = [pending, pending with { Id = "other-cast" }] } };
        Reject(conflicting, IntegrityRoll(), "vox_integrity_window_closed");
        var closed = state with { Assets = assets with { Scopes = assets.Scopes!.Select(s => s with { End = 0 }).ToArray() } };
        Reject(closed, IntegrityRoll(), "vox_integrity_window_closed");
        var resolved = Apply(state, IntegrityRoll());
        Assert.True(TableRules.SafeBoundary(resolved));
        Assert.Equal(98m, Assert.Single(resolved.Assets!.Instances!).VoxIntegrityResult!.After);
    }

    [Fact]
    public void DiceIntegrityCatalogRejectsAmbiguousDirectionAndFixedOrForeignReferences()
    {
        var d = IntegrityDefinition();
        Assert.True(AssetCatalogRules.ValidManifestation(d));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Effects = [d.Effects[0] with { VoxIntegrityRepair = null }] }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Effects = [d.Effects[0] with { ReferenceId = "copy-b" }] }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Category = ManifestationCategory.Relic, VoxGrade = null }));
    }

    private static ManifestationDefinition HealingDefinition(int grade = 1) => Definition(grade) with
    {
        Effects = [new(0, EffectOperation.Heal, "always", "Fixture cura", VoxDice: new(2, 10))]
    };

    private static CampaignState Wound(CampaignState state, HealingRestriction restriction = HealingRestriction.None)
    {
        var sheet = CombatEngineTests.Character(state, B);
        var wound = HealthRules.Damage(sheet, new(HealthAction.Damage, 20, Origin: "Fixture", Restrictions: restriction), "wound", 0);
        Assert.True(wound.IsSuccess, wound.Error);
        return state with { Characters = state.Characters.Select(c => c.Id == B ? c with { Sheet = wound.Value! } : c).ToList() };
    }

    private static AssetChange Heal(string id = "cast", params int[] rolls) => new(AssetAction.ApplyManifestationEffect,
        Id: id, Reason: "Fixture", CharacterId: B, EffectOrder: 0, HealingParcelIds: ["wound"], ManualAcknowledgement: true, VoxRolls: rolls);

    // Curar por Vox na luta conta como uso de Vox, uma vez, com a conjuração e a cura em comandos separados.
    [Fact]
    public void HealingByVoxInAFightTrainsVoxOnce()
    {
        var d = HealingDefinition(); var state = Wound(Fixture(d, combat: true)); var fight = CombatEngineTests.Encounter(state); state = state with { Encounters = [fight with { Reward = new(MasteryLearningUnit.PercentagePoints, 10) }] };
        string[] Used(CampaignState s, Guid id) => CombatEngineTests.Encounter(s).Participants.Single(p => p.Profile.CharacterId == id).Practised ?? [];
        var cast = Apply(state, Cast(state, d)); cast = MasteryLearningAwards.Observe(state, cast); Assert.Equal(["vox"], Used(cast, A));
        var healed = Apply(cast, Heal("cast", 10, 10)); healed = MasteryLearningAwards.Observe(cast, healed); Assert.Equal(["vox"], Used(healed, A)); Assert.Empty(Used(healed, B));
    }

    [Fact]
    public void DiceHealingFreezesIntelligenceAndMasteryAndDoesNotDebitTwice()
    {
        var d = HealingDefinition();
        var sheet = Sheet(d) with { Masteries = [new("vox", 2, 0)] };
        var state = Wound(Fixture(d, sheet));
        var hp = CombatEngineTests.Character(state, B).CurrentHp;
        var cast = Apply(state, Cast(state, d));
        var snapshot = Assert.Single(cast.Assets!.Instances!).VoxHealing!;
        Assert.Equal(10m, snapshot.Intelligence);
        Assert.Equal(2, snapshot.ExtraDice);
        Assert.Equal(1m, snapshot.MagnitudeMultiplier);
        cast = cast with
        {
            Characters = cast.Characters.Select(c => c.Id == A ? c with
            {
                Sheet = c.Sheet! with
                {
                    Attributes = c.Sheet!.Attributes.Select(a => a.Kind == AttributeKind.Intelligence ? a with { NaturalValue = 100 } : a).ToArray()
                }
            } : c).ToList()
        };
        var next = Apply(cast, Heal("cast", 10, 10, 10, 10));
        Assert.Equal(hp + 4m, CombatEngineTests.Character(next, B).CurrentHp);
        Assert.Equal(900m, CombatEngineTests.Character(next, A).CurrentEnergy);
        var receipt = Assert.Single(next.Assets!.Instances!).VoxHealingResult!;
        Assert.Equal(4m, receipt.Magnitude);
        Assert.Equal(4m, receipt.HpRestored);
        Assert.Equal(B, receipt.TargetId);
        Assert.Equal(new[] { 10, 10, 10, 10 }, receipt.Rolls);
        Reject(next, Heal("cast", 10, 10, 10, 10), "manifestation_effect_order");
    }

    [Theory]
    [InlineData(true, 1, 3)]
    [InlineData(false, 1, 2)]
    [InlineData(true, 0, 2)]
    public void DiceHealingRecitationAmplifiesOnlyKnownNonTricks(bool known, int grade, int expected)
    {
        var d = HealingDefinition(grade);
        var state = Wound(Fixture(d, Sheet(d, known: known), combat: true));
        var hp = CombatEngineTests.Character(state, B).CurrentHp;
        state = Apply(state, Begin(state, d));
        state = Apply(state, Resolve(5));
        var next = Apply(state, Heal("recitation", 10, 10));
        Assert.Equal(hp + expected, CombatEngineTests.Character(next, B).CurrentHp);
        Assert.Equal((decimal)expected, Assert.Single(next.Assets!.Instances!).VoxHealingResult!.Magnitude);
        Assert.False(CombatEngineTests.Encounter(next).Turn!.MainAvailable);
    }

    [Fact]
    public void DiceHealingRejectsForgedFacesTargetAmountAndRestrictedParcels()
    {
        var d = HealingDefinition();
        var state = Wound(Fixture(d), HealingRestriction.NoCure);
        Reject(state, Cast(state, d) with { Targets = [A, B] }, "vox_healing_single_target_required");
        var cast = Apply(state, Cast(state, d));
        Reject(cast, Heal("cast", 11, 10), "invalid_vox_healing_resolution");
        Reject(cast, Heal("cast", 10), "invalid_vox_healing_resolution");
        Reject(cast, Heal("cast", 10, 10) with { CharacterId = A }, "invalid_vox_healing_resolution");
        Reject(cast, Heal("cast", 10, 10) with { Amount = 200 }, "invalid_vox_healing_resolution");
        Reject(cast, Heal("cast", 10, 10) with { ManualAcknowledgement = false }, "invalid_vox_healing_resolution");
        Reject(cast, Heal("cast", 10, 10), "healing_restricted");
    }

    [Fact]
    public void DiceHealingCatalogRejectsOtherOriginsAndFixedAmount()
    {
        var d = HealingDefinition();
        Assert.True(AssetCatalogRules.ValidManifestation(d));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Category = ManifestationCategory.Relic, VoxGrade = null }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Effects = [d.Effects[0] with { Amount = 2 }] }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Effects = [d.Effects[0] with { VoxDice = new(2, 1) }] }));
    }

    private static CampaignState At(CampaignState state, Guid character, Position3 position)
    {
        var encounter = CombatEngineTests.Encounter(state);
        return state with
        {
            Encounters = [encounter with { Participants = encounter.Participants.Select(p => p.Profile.CharacterId == character
            ? p with { Profile = p.Profile with { Position = position } } : p).ToArray() }]
        };
    }

    [Theory]
    [InlineData("damage")]
    [InlineData("heal")]
    [InlineData("condition")]
    [InlineData("integrity")]
    public void TypedVoxRangeIsValidatedBeforeActionOrPayment(string kind)
    {
        var d = kind switch { "damage" => DamageDefinition(), "heal" => HealingDefinition(), "condition" => ConditionDefinition(), _ => IntegrityDefinition() };
        d = d with { Targeting = d.Targeting with { RangeMetres = 1 } };
        var state = Fixture(d, combat: true);
        if (kind == "integrity") state = IntegrityItems(state);
        var cast = Cast(state, d) with { Parameters = kind == "integrity" ? "copy-b" : null };
        var far = At(state, B, new(0, 0, 2));
        Reject(far, cast, "vox_target_out_of_range");
        Assert.True(CombatEngineTests.Encounter(far).Turn!.MainAvailable);
        Assert.Equal(1000m, CombatEngineTests.Character(far, A).CurrentEnergy);
        var next = Apply(state, cast);
        Assert.Equal(900m, CombatEngineTests.Character(next, A).CurrentEnergy);
        Assert.False(CombatEngineTests.Encounter(next).Turn!.MainAvailable);
    }

    [Fact]
    public void TypedVoxRechecksRangeAtRecitationCompletionAndEffectResolution()
    {
        var d = DamageDefinition();
        d = d with { Targeting = d.Targeting with { RangeMetres = 1 } };
        var state = Fixture(d, combat: true);
        state = Apply(state, Begin(state, d));
        Reject(At(state, B, new(2)), Resolve(5), "vox_target_out_of_range");
        Assert.Equal(1000m, CombatEngineTests.Character(state, A).CurrentEnergy);
        state = Apply(state, Resolve(5));
        Reject(At(state, B, new(2)), DamageVox(20, "recitation"), "vox_target_out_of_range");
        state = Apply(state, DamageVox(20, "recitation"));
        Assert.True(Assert.Single(state.Assets!.Instances!).VoxDamageResult!.Hit);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
    }

    [Fact]
    public void TypedVoxWithGeometryRequiresEncounterAndDeclaredLineNeedsArena()
    {
        var d = HealingDefinition();
        d = d with { Targeting = d.Targeting with { RangeMetres = 5 } };
        var outside = Fixture(d);
        Reject(outside, Cast(outside, d), "vox_geometry_requires_encounter");
        d = d with { Targeting = d.Targeting with { LineOfEffect = true } };
        var combat = Fixture(d, combat: true);
        Reject(combat, Cast(combat, d), "vox_geometry_requires_arena");
    }

    private static CampaignState VoxArena(CampaignState state, SpatialEntity[] entities, decimal? vision = 10)
    {
        state = At(At(state, A, new(1, 5)), B, new(9, 5));
        var definition = new MapDefinition("vox-arena", "v1", "Fixture", "Fixture", new(new(0), new(12, 12, 8)), new(.5m), entities);
        var profiles = new[] { new NavigationProfile(A, SpatialTests.Body, [NavigationMode.Walk], "Fixture", VisionRange: vision),
            new NavigationProfile(B, SpatialTests.Body, [NavigationMode.Walk], "Fixture") };
        return state with { Arena = new([definition], new(definition, CombatEngineTests.Encounter(state).Id, profiles, [])) };
    }

    [Fact]
    public void TypedVoxArenaUsesBodyDistanceAndSeparateVisionAndEffectBarriers()
    {
        var d = DamageDefinition();
        d = d with { Targeting = d.Targeting with { RangeMetres = 7.5m, LineOfSight = true, LineOfEffect = true } };
        var baseState = Fixture(d, combat: true);
        var glass = SpatialTests.Wall() with { BlocksVision = false };
        var mist = SpatialTests.Wall() with { BlocksMovement = false, BlocksEffect = false };
        var clear = VoxArena(baseState, []);
        var throughGlass = VoxArena(baseState, [glass]);
        Reject(throughGlass, Cast(throughGlass, d), "vox_line_of_effect_unavailable");
        var throughMist = VoxArena(baseState, [mist]);
        Reject(throughMist, Cast(throughMist, d), "vox_line_of_sight_unavailable");
        var shortVision = VoxArena(baseState, [], 7);
        Reject(shortVision, Cast(shortVision, d), "vox_line_of_sight_unavailable");
        var cast = Apply(clear, Cast(clear, d));
        var map = cast.Arena!.Instance!;
        Reject(cast with { Arena = cast.Arena! with { Instance = map with { DynamicEntities = [glass] } } }, DamageVox(20), "vox_line_of_effect_unavailable");
        var result = Apply(cast, DamageVox(20));
        Assert.True(Assert.Single(result.Assets!.Instances!).VoxDamageResult!.Hit);
    }

    [Fact]
    public void ConventionalVoxProjectionDistinguishesAdaptersFromCatalogApproval()
    {
        var d = HealingDefinition();
        var unsupported = d with { Id = "area-heal", Targeting = d.Targeting with { Area = "fixture-area" } };
        var state = Fixture(d, other: unsupported);
        var view = Dualidade.Application.AssetProjection.Project(state, Guid.NewGuid(), true);
        Assert.Equal(new DefinitionPin(d.Id, d.Version), Assert.Single(view.ExecutableVoxDefinitions!));
        Assert.Contains(view.Definitions, x => x.Id == unsupported.Id);
        Assert.Empty(view.ReactiveVoxDefinitions!);
        var player = Dualidade.Application.AssetProjection.Project(state, Guid.NewGuid(), false);
        Assert.Null(player.ExecutableVoxDefinitions);
        Assert.Null(player.ReactiveVoxDefinitions);
        Reject(state, Cast(state, unsupported), "vox_cast_requires_adapter");
        var reaction = Definition() with { Activation = new(ActivationKind.Active, ActionCost: "reaction", Trigger: "incoming-attack") };
        var reactiveView = Dualidade.Application.AssetProjection.Project(Fixture(reaction), Guid.NewGuid(), true);
        Assert.Equal(new DefinitionPin(reaction.Id, reaction.Version), Assert.Single(reactiveView.ReactiveVoxDefinitions!));
        Assert.Empty(reactiveView.ExecutableVoxDefinitions!);
    }

    [Fact]
    public void HealingResolvesOwnPendingStepButRejectsPausedClosedOrConflictingWindow()
    {
        var d = HealingDefinition();
        var state = Wound(Fixture(d));
        state = Apply(state, Cast(state, d));
        Assert.False(TableRules.SafeBoundary(state));
        Reject(state with { Table = new(Paused: true) }, Heal("cast", 10, 10), "vox_healing_window_closed");
        var assets = state.Assets!;
        var pending = Assert.Single(assets.Instances!);
        var conflicting = state with { Assets = assets with { Instances = [pending, pending with { Id = "other-cast" }] } };
        Reject(conflicting, Heal("cast", 10, 10), "vox_healing_window_closed");
        var closed = state with { Assets = assets with { Scopes = assets.Scopes!.Select(s => s with { End = 0 }).ToArray() } };
        Reject(closed, Heal("cast", 10, 10), "vox_healing_window_closed");
        var resolved = Apply(state, Heal("cast", 10, 10));
        Assert.True(TableRules.SafeBoundary(resolved));
        Assert.Equal(2m, Assert.Single(resolved.Assets!.Instances!).VoxHealingResult!.HpRestored);
    }

    [Fact]
    public void TypedVoxRejectsForeignOriginAndUnimplementedMainTrigger()
    {
        var d = HealingDefinition();
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Origin = new(EntityKind.Character, RelicId: "fixture-relic") }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Origin = new(EntityKind.Character, TechniqueId: "fixture-technique") }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Origin = new(EntityKind.Character, SourceId: "fixture-source") }));
        var triggered = Definition() with { Activation = new(ActivationKind.Active, ActionCost: "main", Trigger: "fixture-trigger") };
        var state = Fixture(triggered);
        Reject(state, Cast(state, triggered), "vox_cast_requires_adapter");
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

    private static CampaignState Itinerant(ManifestationDefinition d, bool acquired = true, bool published = true)
    {
        var talent = new TalentDefinition("CJ05", "Conjurador Itinerante", "Conjuração", 1, 1, [],
            "Permite recitar encantamentos utilizando a ação de movimento em vez da principal.", "fixture", "v1", true, published);
        var sheet = Sheet(d);
        if (acquired) sheet = sheet with { Talents = [new("CJ05", "v1", 1)] };
        return Fixture(d, sheet, combat: true) with { TalentCatalog = [talent] };
    }

    private static CampaignState Polyphonic(ManifestationDefinition first, ManifestationDefinition second,
        bool acquired = true, bool published = true, bool prerequisite = true, bool known = true, decimal energy = 1000)
    {
        var cj05 = new TalentDefinition("CJ05", "Conjurador Itinerante", "Conjuração", 1, 1, [], "Fixture", "fixture", "v1", true, true);
        var poly = new TalentDefinition(VoxRecitationRules.PolyphonicTalentId, "Conjurador Polifônico", "Conjuração", 1, 1,
            prerequisite ? ["CJ05"] : [], "Fixture", "fixture", "v1", true, published);
        var sheet = Sheet(first, energy) with
        {
            VoxKnowledge = new(known ? [new(first.Id, first.Version), new(second.Id, second.Version)] : [new(first.Id, first.Version)]),
            Talents = acquired ? [new("CJ05", "v1", 1), new(poly.Id, poly.Version, poly.Cost)] : [new("CJ05", "v1", 1)]
        };
        return Fixture(first, sheet, combat: true, other: second) with { TalentCatalog = [cj05, poly] };
    }

    [Fact]
    public void PolyphonicRequiresAcquiredPublishedTalentAndDeclaredPrerequisite()
    {
        var first = Definition(); var second = Definition(id: "second-vox");
        foreach (var state in new[] { Polyphonic(first, second, acquired: false), Polyphonic(first, second, published: false),
            Polyphonic(first, second, prerequisite: false) })
        {
            var pending = Apply(state, Begin(state, first) with { VoxUseMovement = true });
            Reject(pending, Cast(pending, second), "vox_recitation_in_progress");
        }
        var missing = Polyphonic(first, second);
        var begun = Apply(missing, Begin(missing, first));
        var character = begun.Characters.Single(c => c.Id == A);
        begun = begun with
        {
            Characters = begun.Characters.Select(c => c.Id == A ? c with
            {
                Sheet = character.Sheet! with { Talents = [new(VoxRecitationRules.PolyphonicTalentId, "v1", 1)] }
            } : c).ToList()
        };
        Reject(begun, Cast(begun, second), "vox_recitation_in_progress");
    }

    [Fact]
    public void PolyphonicPaysSeparateInstantCastAndPreservesPendingClockAndProgress()
    {
        var first = Definition(); var second = Definition(id: "second-vox");
        var state = Polyphonic(first, second);
        state = Apply(state, Begin(state, first) with { VoxUseMovement = true });
        state = ClockCommand(state, AssetAction.StartVoxRecitationClock, 0);
        state = ClockCommand(state, AssetAction.PauseVoxRecitationClock, 5);
        var pending = Assert.Single(state.Assets!.Recitations!);
        var next = Apply(state, Cast(state, second));
        Assert.Equal(pending, Assert.Single(next.Assets!.Recitations!));
        Assert.False(CombatEngineTests.Encounter(next).Turn!.MainAvailable);
        Assert.Equal(0m, CombatEngineTests.Encounter(next).Turn!.MovementRemaining);
        Assert.Equal(900m, CombatEngineTests.Character(next, A).CurrentEnergy);
        var instant = Assert.Single(next.Assets!.Instances!);
        Assert.Equal(second.Id, instant.DefinitionId);
        Assert.Null(instant.Recitation);
        next = Apply(next, Resolve(0));
        Assert.Empty(next.Assets!.Recitations!);
        Assert.Equal(800m, CombatEngineTests.Character(next, A).CurrentEnergy);
        Assert.Equal(2, next.Assets!.Instances!.Length);
        Assert.Equal(2, CombatEngineTests.Character(next, A).Resources!.ManifestationOverloads!.Length);
        Assert.All(CombatEngineTests.Character(next, A).Resources!.ManifestationOverloads!, o => Assert.Equal(1, o.Accumulations));
        Assert.True(next.Assets!.Instances!.Single(i => i.DefinitionId == first.Id).Recitation!.Amplified);
    }

    [Fact]
    public void PolyphonicDoesNotGrantActionOrKnowledgeOrSecondRecitation()
    {
        var first = Definition(); var second = Definition(id: "second-vox");
        var state = Polyphonic(first, second);
        var standard = Apply(state, Begin(state, first));
        Reject(standard, Cast(standard, second), "combat_action_unavailable");
        var movement = Apply(state, Begin(state, first) with { VoxUseMovement = true });
        Reject(movement, Begin(movement, second, "second-recitation") with { VoxUseMovement = true }, "vox_recitation_in_progress");
        Reject(movement, Cast(movement, first), "vox_recitation_in_progress");
        Reject(movement, Cast(movement, second, "recitation"), "manifestation_unavailable");
        var next = Apply(movement, Cast(movement, second));
        Reject(next, Cast(next, second, "extra"), "combat_action_unavailable");
        var unknown = Polyphonic(first, second, known: false);
        unknown = Apply(unknown, Begin(unknown, first) with { VoxUseMovement = true });
        Reject(unknown, Cast(unknown, second), "vox_recitation_required");
    }

    [Fact]
    public void PolyphonicFailedPaymentLeavesActionAndRecitationUntouched()
    {
        var first = Definition(); var second = Definition(id: "second-vox");
        var state = Polyphonic(first, second, energy: 1);
        state = Apply(state, Begin(state, first) with { VoxUseMovement = true });
        Reject(state, Cast(state, second), "insufficient_energy");
        Assert.True(CombatEngineTests.Encounter(state).Turn!.MainAvailable);
        Assert.Single(state.Assets!.Recitations!);
        Assert.Equal(1m, CombatEngineTests.Character(state, A).CurrentEnergy);
    }

    [Fact]
    public void ItinerantRequiresAcquiredPublishedTalentAndCannotModifyInstantCast()
    {
        var d = Definition();
        foreach (var state in new[] { Fixture(d, combat: true), Itinerant(d, acquired: false), Itinerant(d, published: false) })
            Reject(state, Begin(state, d) with { VoxUseMovement = true }, "vox_itinerant_talent_required");
        var allowed = Itinerant(d);
        Reject(allowed, Cast(allowed, d) with { VoxUseMovement = true }, "invalid_vox_cast_command");
    }

    [Fact]
    public void ItinerantCommitsMovementAcrossRoundsAndPreservesMainAndClock()
    {
        var d = Definition(); var state = Itinerant(d);
        var maximum = CombatEngineTests.Encounter(state).Turn!.MovementRemaining;
        Assert.True(maximum > 0);
        state = Apply(state, Begin(state, d) with { VoxUseMovement = true });
        Assert.True(CombatEngineTests.Encounter(state).Turn!.MainAvailable);
        Assert.Equal(maximum, CombatEngineTests.Encounter(state).Turn!.MovementSpent);
        Assert.Equal(0m, CombatEngineTests.Encounter(state).Turn!.MovementRemaining);
        Assert.True(Assert.Single(state.Assets!.Recitations!).UseMovement);
        state = ClockCommand(state, AssetAction.StartVoxRecitationClock, 0);
        state = ClockCommand(state, AssetAction.PauseVoxRecitationClock, 10);
        Reject(state, Cast(state, d, "other"), "vox_recitation_in_progress");
        state = NextRound(state);
        Assert.True(CombatEngineTests.Encounter(state).Turn!.MainAvailable);
        Assert.Equal(0m, CombatEngineTests.Encounter(state).Turn!.MovementRemaining);
        Assert.Equal(2, Assert.Single(state.Assets!.Recitations!).CommittedActions);
        state = ClockCommand(state, AssetAction.StartVoxRecitationClock, 20);
        state = ClockCommand(state, AssetAction.PauseVoxRecitationClock, 23);
        var before = CombatEngineTests.Character(state, A).CurrentEnergy;
        var next = Apply(state, Resolve(0));
        Assert.True(CombatEngineTests.Encounter(next).Turn!.MainAvailable);
        Assert.Equal(0m, CombatEngineTests.Encounter(next).Turn!.MovementRemaining);
        Assert.Equal(before - 100m, CombatEngineTests.Character(next, A).CurrentEnergy);
        Assert.True(Assert.Single(next.Assets!.Instances!).Recitation!.UseMovement);
        Assert.Equal(13m, Assert.Single(next.Assets.Instances!).Recitation!.ElapsedSeconds);
    }

    [Fact]
    public void ItinerantCannotSpendPartialMovementOrRefundOnCancellation()
    {
        var d = Definition(); var state = Itinerant(d);
        var e = CombatEngineTests.Encounter(state);
        var partial = state with { Encounters = [e with { Turn = e.Turn! with { MovementSpent = 1 } }] };
        Reject(partial, Begin(partial, d) with { VoxUseMovement = true }, "insufficient_movement");
        state = Apply(state, Begin(state, d) with { VoxUseMovement = true });
        var next = Apply(state, new(AssetAction.CancelVoxRecitation, Id: "recitation", Reason: "Fixture", CharacterId: A));
        Assert.True(CombatEngineTests.Encounter(next).Turn!.MainAvailable);
        Assert.Equal(0m, CombatEngineTests.Encounter(next).Turn!.MovementRemaining);
        Assert.Empty(next.Assets!.Recitations!);
        Assert.Equal(1000m, CombatEngineTests.Character(next, A).CurrentEnergy);
    }

    [Fact]
    public void ItinerantCanChooseNormalRecitationAndMovementRestrictionEndsOnlyMovementMode()
    {
        var d = Definition(); var original = Itinerant(d);
        var standard = Apply(original, Begin(original, d));
        Assert.False(CombatEngineTests.Encounter(standard).Turn!.MainAvailable);
        Assert.False(Assert.Single(standard.Assets!.Recitations!).UseMovement);
        var movement = Apply(original, Begin(original, d) with { VoxUseMovement = true });
        var immobilize = new CombatChange(CombatAction.AddCondition, TargetId: A,
            Condition: new("immobilized-fixture", "immobilized", "Fixture", Remaining: 3, Restrictions: ActionRestriction.Movement));
        Assert.Single(CombatEngineTests.Do(standard, immobilize).Assets!.Recitations!);
        Assert.Empty(CombatEngineTests.Do(movement, immobilize).Assets!.Recitations!);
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
    private static readonly DateTimeOffset ClockStart = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
    private static AssetChange ClockAction(AssetAction action) => new(action, Id: "recitation", Reason: "Fixture", CharacterId: A);
    private static CampaignState ClockCommand(CampaignState state, AssetAction action, int seconds)
    {
        var result = AssetEngine.Apply(state, Guid.NewGuid(), ClockAction(action), ClockStart.AddSeconds(seconds));
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }

    [Fact]
    public void ClockUsesServerSegmentsAndDoesNotCountPausedTime()
    {
        var d = Definition(); var state = Fixture(d, combat: true);
        state = Apply(state, Begin(state, d));
        state = ClockCommand(state, AssetAction.StartVoxRecitationClock, 0);
        Assert.Equal(ClockStart, Assert.Single(state.Assets!.Recitations!).Clock!.RunningSince);
        state = ClockCommand(state, AssetAction.PauseVoxRecitationClock, 4);
        state = ClockCommand(state, AssetAction.StartVoxRecitationClock, 100);
        state = ClockCommand(state, AssetAction.PauseVoxRecitationClock, 103);
        Assert.Equal(7m, Assert.Single(state.Assets!.Recitations!).Clock!.ElapsedSeconds);
        Reject(state, Resolve(1), "vox_clock_manual_override_forbidden");
        var next = Apply(state, Resolve(0));
        Assert.Equal(7m, Assert.Single(next.Assets!.Instances!).Recitation!.ElapsedSeconds);
        Assert.Equal(900m, CombatEngineTests.Character(next, A).CurrentEnergy);
    }

    [Fact]
    public void ClockFreezesOnTablePauseAndNeverRestartsImplicitly()
    {
        var d = Definition(); var state = Fixture(d, combat: true);
        state = Apply(state, Begin(state, d));
        state = ClockCommand(state, AssetAction.StartVoxRecitationClock, 0);
        var paused = VoxRecitationRules.FreezeClocksOutsideWindow(state with { Table = new(true) }, ClockStart.AddSeconds(6));
        var clock = Assert.Single(paused.Assets!.Recitations!).Clock!;
        Assert.Null(clock.RunningSince);
        Assert.Equal(6m, clock.ElapsedSeconds);
        var resumed = VoxRecitationRules.FreezeClocksOutsideWindow(paused with { Table = new(false) }, ClockStart.AddHours(1));
        Assert.Equal(clock, Assert.Single(resumed.Assets!.Recitations!).Clock);
        Assert.Equal(6m, Assert.Single(Apply(resumed, Resolve(0)).Assets!.Instances!).Recitation!.ElapsedSeconds);
    }

    [Fact]
    public void ClockFreezesWhenLeavingCasterTurnAndRequiresNewExplicitStart()
    {
        var d = Definition(); var state = Fixture(d, combat: true);
        state = Apply(state, Begin(state, d));
        state = ClockCommand(state, AssetAction.StartVoxRecitationClock, 0);
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: A));
        state = VoxRecitationRules.FreezeClocksOutsideWindow(state, ClockStart.AddSeconds(9));
        var clock = Assert.Single(state.Assets!.Recitations!).Clock!;
        Assert.Equal(9m, clock.ElapsedSeconds);
        Assert.Null(clock.RunningSince);
        Assert.Equal("vox_clock_window_unavailable", AssetEngine.Apply(state, Guid.NewGuid(), ClockAction(AssetAction.StartVoxRecitationClock), ClockStart.AddSeconds(20)).Error);
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: B));
        state = ClockCommand(state, AssetAction.StartVoxRecitationClock, 30);
        state = ClockCommand(state, AssetAction.PauseVoxRecitationClock, 34);
        var next = Apply(state, Resolve(0));
        Assert.Equal(13m, Assert.Single(next.Assets!.Instances!).Recitation!.ElapsedSeconds);
        Assert.Equal(2, Assert.Single(next.Assets.Instances!).Recitation!.CommittedActions);
    }

    [Fact]
    public void ClockRejectsDuplicateStartAndCannotResolveWhileRunning()
    {
        var d = Definition(); var state = Fixture(d, combat: true);
        state = Apply(state, Begin(state, d));
        var initial = state;
        state = ClockCommand(state, AssetAction.StartVoxRecitationClock, 0);
        Assert.Null(Assert.Single(initial.Assets!.Recitations!).Clock);
        Assert.Equal("vox_clock_already_running", AssetEngine.Apply(state, Guid.NewGuid(), ClockAction(AssetAction.StartVoxRecitationClock), ClockStart.AddSeconds(2)).Error);
        Reject(state, Resolve(0), "vox_clock_pause_required");
        state = ClockCommand(state, AssetAction.PauseVoxRecitationClock, 23);
        Assert.Equal("vox_clock_not_running", AssetEngine.Apply(state, Guid.NewGuid(), ClockAction(AssetAction.PauseVoxRecitationClock), ClockStart.AddSeconds(30)).Error);
        Reject(state, Resolve(0), "vox_recitation_rounds_insufficient");
        Assert.Equal(1000m, CombatEngineTests.Character(state, A).CurrentEnergy);
    }

    [Fact]
    public void ClockCommandsRequireServerTimeAndRejectClientSuppliedDuration()
    {
        var d = Definition(); var state = Fixture(d, combat: true);
        state = Apply(state, Begin(state, d));
        Reject(state, ClockAction(AssetAction.StartVoxRecitationClock), "invalid_vox_clock_command");
        Assert.Equal("invalid_vox_clock_command", AssetEngine.Apply(state, Guid.NewGuid(), ClockAction(AssetAction.StartVoxRecitationClock) with { Amount = 42 }, ClockStart).Error);
    }
    [Fact]
    public void ClockSurvivesSerializationAndRemainsReservedInProjection()
    {
        var d = Definition(); var state = Fixture(d, combat: true);
        state = Apply(state, Begin(state, d));
        state = ClockCommand(state, AssetAction.StartVoxRecitationClock, 0);
        var restored = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
        Assert.Equal(ClockStart, Assert.Single(restored.Assets!.Recitations!).Clock!.RunningSince);
        Assert.Null(Dualidade.Application.AssetProjection.Project(restored, Guid.NewGuid(), false).Private);
        Assert.Equal(ClockStart, Assert.Single(Dualidade.Application.AssetProjection.Project(restored, Guid.NewGuid(), true).Private!.Recitations!).Clock!.RunningSince);
        var next = ClockCommand(restored, AssetAction.PauseVoxRecitationClock, 5);
        Assert.Equal(5m, Assert.Single(next.Assets!.Recitations!).Clock!.ElapsedSeconds);
    }
    private static CampaignState WoundAreaTarget(CampaignState state, Guid target, HealingRestriction restriction = HealingRestriction.None)
    {
        var wound = HealthRules.Damage(CombatEngineTests.Character(state, target),
            new(HealthAction.Damage, 20, Origin: "Fixture", Restrictions: restriction), "wound", 0);
        Assert.True(wound.IsSuccess, wound.Error);
        return state with { Characters = state.Characters.Select(c => c.Id == target ? c with { Sheet = wound.Value! } : c).ToList() };
    }

    private static AssetChange AreaHealVox(string id = "cast") => new(AssetAction.ApplyManifestationEffect,
        Id: id, Reason: "Fixture", EffectOrder: 0, ManualAcknowledgement: true, VoxRolls: [10, 10],
        VoxAreaHealingTargets: [new(B, ["wound"]), new(C, ["wound"])]);

    [Fact]
    public void AreaHealingRecitedSharesDiceAndPaysOnlyOnce()
    {
        var d = HealingDefinition() with { Targeting = new(Area: "gm-selected", RangeMetres: 5) };
        var state = WoundAreaTarget(WoundAreaTarget(Fixture(d, combat: true, third: true), B), C);
        var hpB = CombatEngineTests.Character(state, B).CurrentHp;
        var hpC = CombatEngineTests.Character(state, C).CurrentHp;
        state = Apply(state, Begin(state, d) with { Targets = [B, C] });
        state = Apply(state, Resolve(5));
        state = Apply(state, AreaHealVox("recitation"));
        var receipts = Assert.Single(state.Assets!.Instances!).VoxAreaHealingResults!;
        Assert.Equal(new[] { B, C }, receipts.Select(r => r.TargetId));
        Assert.All(receipts, r => { Assert.Equal(3m, r.Magnitude); Assert.Equal(3m, r.HpRestored); });
        Assert.Equal(hpB + 3, CombatEngineTests.Character(state, B).CurrentHp);
        Assert.Equal(hpC + 3, CombatEngineTests.Character(state, C).CurrentHp);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Reject(state, AreaHealVox("recitation"), "manifestation_effect_order");
    }

    [Fact]
    public void AreaHealingRejectsInvalidTargetsAndRollsBackRestrictedParcel()
    {
        var d = HealingDefinition() with { Targeting = new(Area: "gm-selected", RangeMetres: 5) };
        var state = WoundAreaTarget(WoundAreaTarget(Fixture(d, combat: true, third: true), B), C, HealingRestriction.NoCure);
        var cast = Cast(state, d) with { Targets = [B, C] };
        Reject(At(state, C, new(6)), cast, "vox_target_out_of_range");
        state = Apply(state, cast);
        var resolve = AreaHealVox();
        Reject(state, resolve with { VoxAreaHealingTargets = [new(B, ["wound"])] }, "invalid_vox_area_healing_resolution");
        Reject(state, resolve with { VoxAreaHealingTargets = [new(B, ["wound"]), new(A, ["wound"])] }, "invalid_vox_area_healing_resolution");
        Reject(state, resolve with { VoxRolls = [11, 10] }, "invalid_vox_healing_resolution");
        Reject(state with { Table = new(Paused: true) }, resolve, "vox_healing_window_closed");
        Reject(state, resolve, "healing_restricted");
        Assert.Null(Assert.Single(state.Assets!.Instances!).VoxAreaHealingResults);
        Assert.Equal(20m, Assert.Single(CombatEngineTests.Character(state, B).Resources!.Health!.Parcels!).Remaining);
    }

    private static ManifestationDefinition AreaConditionDefinition()
    {
        var d = ConditionDefinition();
        return d with { Targeting = d.Targeting with { Area = "gm-selected", RangeMetres = 5 } };
    }

    private static AssetChange AreaConditionVox(int b = 10, int c = 11) => new(AssetAction.ApplyManifestationEffect,
        Id: "cast", Reason: "Fixture", EffectOrder: 0, ManualAcknowledgement: true, VoxAreaSaves: [new(B, b), new(C, c)]);

    [Fact]
    public void AreaConditionUsesIndividualSavesAndSinglePayment()
    {
        var d = AreaConditionDefinition();
        var state = Fixture(d, combat: true, third: true);
        state = Apply(state, Cast(state, d) with { Targets = [B, C] });
        state = Apply(state, AreaConditionVox());
        var receipts = Assert.Single(state.Assets!.Instances!).VoxAreaConditionResults!;
        Assert.Equal(new[] { B, C }, receipts.Select(r => r.TargetId));
        Assert.True(receipts[0].Applied);
        Assert.True(receipts[1].Resisted);
        Assert.Equal("silenced", Assert.Single(CombatEngineTests.Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).Conditions!).DefinitionId);
        Assert.Empty(CombatEngineTests.Encounter(state).Participants.Single(p => p.Profile.CharacterId == C).Conditions ?? []);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Reject(state, AreaConditionVox(), "manifestation_effect_order");
    }

    [Fact]
    public void AreaConditionRejectsLateInvalidTargetAtomically()
    {
        var d = AreaConditionDefinition();
        var state = Fixture(d, combat: true, third: true);
        state = Apply(state, Cast(state, d) with { Targets = [B, C] });
        Reject(state, AreaConditionVox() with { VoxAreaSaves = [new(B, 1), new(B, 1)] }, "invalid_vox_area_condition_resolution");
        Reject(state, AreaConditionVox(c: 21), "invalid_vox_area_condition_resolution");
        Reject(state, ConditionRoll(1), "invalid_vox_area_condition_resolution");
        var sheet = CombatEngineTests.Character(state, C);
        state = state with
        {
            Characters = state.Characters.Select(c => c.Id == C ? c with
            {
                Sheet = sheet with { CurrentHp = 0, Resources = sheet.Resources! with { Health = sheet.Resources!.Health! with { Life = LifeState.Dead } } }
            } : c).ToList()
        };
        Reject(state, AreaConditionVox(1, 1), "vox_condition_target_unavailable");
        Assert.Empty(CombatEngineTests.Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).Conditions ?? []);
        Assert.Null(Assert.Single(state.Assets!.Instances!).VoxAreaConditionResults);
    }

    [Fact]
    public void AreaSupportDoesNotInferGeometryFromArbitraryText()
    {
        var heal = HealingDefinition() with { Targeting = new(Area: "gm-selected") };
        var condition = AreaConditionDefinition();
        Assert.True(VoxInstantRules.Supported(heal));
        Assert.True(VoxInstantRules.Supported(condition));
        Assert.False(VoxInstantRules.Supported(heal with { Targeting = heal.Targeting with { Area = "sphere" } }));
        Assert.False(VoxInstantRules.Supported(condition with { Targeting = condition.Targeting with { Area = "cone" } }));
    }

    private static ManifestationDefinition BleedingDefinition(int grade = 3, bool area = false)
    {
        var d = ConditionDefinition();
        return d with
        {
            Targeting = d.Targeting with { Area = area ? "gm-selected" : "" },
            Effects = [d.Effects[0] with { VoxCondition = new("bleeding", 2, BleedingGrade: grade) }]
        };
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 3)]
    [InlineData(3, 5)]
    public void PeriodicVoxBleedingTicksOnlyOnNormalTargetTurnsAndExpires(int grade, int percent)
    {
        var d = BleedingDefinition(grade);
        var state = Fixture(d, combat: true);
        var initial = CombatEngineTests.Character(state, B).CurrentHp;
        var amount = Numbers.Floor(SheetRules.HpMaximum(CombatEngineTests.Character(state, B)) * percent / 100m);
        state = Apply(state, Cast(state, d));
        state = Apply(state, ConditionRoll(1));
        var condition = Assert.Single(CombatEngineTests.Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).Conditions!);
        Assert.Equal(grade, condition.Grade);
        Assert.Equal(percent / 100m, condition.PeriodicHpFraction);
        Assert.Equal(A, condition.SourceCharacter);
        Assert.Equal(DamageType.Physical, condition.PeriodicType);
        Assert.False(condition.TickOnExtraTurn);
        Assert.Equal(initial, CombatEngineTests.Character(state, B).CurrentHp);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: A));
        Assert.Equal(initial, CombatEngineTests.Character(state, B).CurrentHp);
        state = CombatEngineTests.Do(state, new(CombatAction.ExtraTurn, TargetId: B));
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: B));
        Assert.Equal(initial - amount, CombatEngineTests.Character(state, B).CurrentHp);
        Assert.True(CombatEngineTests.Encounter(state).Turn!.Extra);
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: B));
        Assert.Equal(initial - amount, CombatEngineTests.Character(state, B).CurrentHp);
        Assert.Equal(1, Assert.Single(CombatEngineTests.Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).Conditions!).Remaining);
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: A));
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: B));
        Assert.Equal(initial - 2 * amount, CombatEngineTests.Character(state, B).CurrentHp);
        Assert.Empty(CombatEngineTests.Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).Conditions ?? []);
        var ticks = CombatEngineTests.Encounter(state).Events!.Where(e => e.Kind == "condition_tick").ToArray();
        Assert.Equal(2, ticks.Length);
        Assert.All(ticks, e => { Assert.Equal(A, e.ActorId); Assert.Equal(B, e.TargetId); Assert.Equal(amount, e.Effective); });
    }

    [Fact]
    public void PeriodicVoxBleedingResistsIndividuallyInArea()
    {
        var d = BleedingDefinition(area: true);
        var state = Fixture(d, combat: true, third: true);
        state = Apply(state, Cast(state, d) with { Targets = [B, C] });
        state = Apply(state, AreaConditionVox(1, 20));
        var results = Assert.Single(state.Assets!.Instances!).VoxAreaConditionResults!;
        Assert.True(results[0].Applied);
        Assert.True(results[1].Resisted);
        Assert.Equal(.05m, Assert.Single(CombatEngineTests.Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).Conditions!).PeriodicHpFraction);
        Assert.Empty(CombatEngineTests.Encounter(state).Participants.Single(p => p.Profile.CharacterId == C).Conditions ?? []);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Reject(state, AreaConditionVox(1, 20), "manifestation_effect_order");
    }

    [Fact]
    public void PeriodicVoxBleedingPreservesExistingConditionWithoutRefresh()
    {
        var d = BleedingDefinition();
        var state = Fixture(d, combat: true);
        state = CombatEngineTests.Do(state, new(CombatAction.AddCondition, TargetId: B,
            Condition: new("prior-bleed", "bleeding", "Fixture", Grade: 1, Remaining: 1)));
        state = Apply(state, Cast(state, d));
        state = Apply(state, ConditionRoll(1));
        Assert.False(Assert.Single(state.Assets!.Instances!).VoxConditionResult!.Applied);
        var prior = Assert.Single(CombatEngineTests.Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).Conditions!);
        Assert.Equal("prior-bleed", prior.Id);
        Assert.Equal(.01m, prior.PeriodicHpFraction);
        Assert.Equal(1, prior.Remaining);
    }

    [Fact]
    public void PeriodicVoxBleedingDownedTicksExpireWithoutDamageOrDebt()
    {
        var d = BleedingDefinition();
        var state = Fixture(d, combat: true);
        state = Apply(state, Cast(state, d));
        state = Apply(state, ConditionRoll(1));
        var sheet = CombatEngineTests.Character(state, B);
        sheet = HealthRules.Damage(sheet, new(HealthAction.Damage, sheet.CurrentHp!.Value, Origin: "Fixture"), "fall", 0).Value!;
        var session = new CombatSession(state, CombatEngineTests.Encounter(state), Guid.NewGuid(), null);
        session.SetSheet(B, sheet);
        var ledger = JsonSerializer.Serialize(sheet.Resources!.Health);
        CombatTurns.Tick(session, TickUnit.TargetTurn, B);
        Assert.Equal(1, Assert.Single(session.Participant(B).Conditions!).Remaining);
        CombatTurns.Tick(session, TickUnit.TargetTurn, B);
        Assert.Empty(session.Participant(B).Conditions!);
        Assert.Equal(ledger, JsonSerializer.Serialize(session.Sheet(B).Resources!.Health));
        Assert.Equal(0m, session.Sheet(B).CurrentHp);
        var recovered = sheet with { CurrentHp = 20, Resources = sheet.Resources! with { Health = sheet.Resources!.Health! with { Life = LifeState.Alive } } };
        session.SetSheet(B, recovered);
        CombatTurns.Tick(session, TickUnit.TargetTurn, B);
        Assert.Equal(20m, session.Sheet(B).CurrentHp);
    }

    [Fact]
    public void PeriodicVoxBleedingCatalogRequiresExplicitGradeAndNormalTargetTurn()
    {
        var d = BleedingDefinition();
        Assert.True(AssetCatalogRules.ValidManifestation(d));
        Assert.True(AssetCatalogRules.ValidManifestation(BleedingDefinition(area: true)));
        Assert.False(AssetCatalogRules.ValidManifestation(BleedingDefinition(0)));
        Assert.False(AssetCatalogRules.ValidManifestation(BleedingDefinition(4)));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Effects = [d.Effects[0] with { VoxCondition = new("bleeding", 2) }] }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Effects = [d.Effects[0] with { VoxCondition = new("bleeding", 2, TickUnit.GlobalRound, BleedingGrade: 3) }] }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Effects = [d.Effects[0] with { VoxCondition = new("bleeding", 0, Remove: true, BleedingGrade: 3) }] }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Effects = [d.Effects[0] with { VoxCondition = new("pain", 2, BleedingGrade: 3) }] }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Activation = d.Activation with { ActionCost = "reaction" } }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Category = ManifestationCategory.Relic, VoxGrade = null }));
    }

    private static ManifestationDefinition PeriodicDefinition(bool area = false)
    {
        var d = ConditionDefinition();
        return d with
        {
            Targeting = d.Targeting with { Area = area ? "gm-selected" : "" },
            Effects = [d.Effects[0] with { VoxCondition = new("vox-periodic-damage", 2,
                PeriodicDamage: new(new(2, 10), DamageType.Other)) }]
        };
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 3)]
    public void PeriodicDiceVoxPinsMagnitudeAndTicksWithoutExtraTurnOrPayment(bool recite, int amount)
    {
        var d = PeriodicDefinition();
        var state = Fixture(d, combat: true);
        var initial = CombatEngineTests.Character(state, B).CurrentHp;
        if (recite)
        {
            state = Apply(state, Begin(state, d));
            state = Apply(state, Resolve(5));
        }
        else state = Apply(state, Cast(state, d));
        state = state with
        {
            Characters = state.Characters.Select(c => c.Id == A ? c with
            {
                Sheet = c.Sheet! with
                {
                    Attributes = c.Sheet!.Attributes.Select(a => a.Kind == AttributeKind.Intelligence ? a with { NaturalValue = 100 } : a).ToArray()
                }
            } : c).ToList()
        };
        var request = ConditionRoll(1, recite ? "recitation" : "cast") with { VoxRolls = [10, 10] };
        Reject(state, request with { VoxRolls = [11, 10] }, "invalid_vox_periodic_rolls");
        state = Apply(state, request);
        var receipt = Assert.Single(state.Assets!.Instances!).VoxConditionResult!;
        Assert.Equal((decimal)amount, receipt.PeriodicMagnitude);
        Assert.Equal(new[] { 10, 10 }, receipt.PeriodicRolls);
        Assert.Equal(initial, CombatEngineTests.Character(state, B).CurrentHp);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Reject(state, request, "manifestation_effect_order");
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: A));
        state = CombatEngineTests.Do(state, new(CombatAction.ExtraTurn, TargetId: B));
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: B));
        Assert.Equal(initial - amount, CombatEngineTests.Character(state, B).CurrentHp);
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: B));
        Assert.Equal(initial - amount, CombatEngineTests.Character(state, B).CurrentHp);
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: A));
        state = CombatEngineTests.Do(state, new(CombatAction.EndTurn, ActorId: B));
        Assert.Equal(initial - 2 * amount, CombatEngineTests.Character(state, B).CurrentHp);
        Assert.Empty(CombatEngineTests.Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).Conditions ?? []);
        var ticks = CombatEngineTests.Encounter(state).Events!.Where(e => e.Kind == "condition_tick").ToArray();
        Assert.Equal(2, ticks.Length);
        Assert.All(ticks, e => { Assert.Equal(A, e.ActorId); Assert.Equal(B, e.TargetId); });
    }

    [Fact]
    public void PeriodicDiceVoxAreaSharesRollsAndRespectsIndividualSaves()
    {
        var d = PeriodicDefinition(area: true);
        var state = Fixture(d, Sheet(d) with { Masteries = [new("vox", 2, 0)] }, combat: true, third: true);
        state = Apply(state, Cast(state, d) with { Targets = [B, C] });
        Reject(state, AreaConditionVox(1, 20), "invalid_vox_periodic_rolls");
        state = Apply(state, AreaConditionVox(1, 20) with { VoxRolls = [10, 10, 10, 10] });
        var receipts = Assert.Single(state.Assets!.Instances!).VoxAreaConditionResults!;
        Assert.True(receipts[0].Applied);
        Assert.True(receipts[1].Resisted);
        Assert.All(receipts, r => Assert.Equal(4m, r.PeriodicMagnitude));
        Assert.Equal(4m, Assert.Single(CombatEngineTests.Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).Conditions!).VoxPeriodicMagnitude);
        Assert.Empty(CombatEngineTests.Encounter(state).Participants.Single(p => p.Profile.CharacterId == C).Conditions ?? []);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
    }

    [Fact]
    public void PeriodicDiceVoxCatalogAndManualConditionDoNotAllowBypass()
    {
        var d = PeriodicDefinition();
        Assert.True(AssetCatalogRules.ValidManifestation(d));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Effects = [d.Effects[0] with { VoxCondition = new("vox-periodic-damage", 2) }] }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with
        {
            Effects = [d.Effects[0] with { VoxCondition = new("bleeding", 2,
            BleedingGrade: 1, PeriodicDamage: new(new(2, 10), DamageType.Other)) }]
        }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with
        {
            Effects = [d.Effects[0] with { VoxCondition = new("vox-periodic-damage", 2,
            PeriodicDamage: new(new(2, 10), DamageType.Cursed)) }]
        }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Category = ManifestationCategory.Relic, VoxGrade = null }));
        Assert.False(CombatValidation.Condition(new("fake", "vox-periodic-damage", "Fixture", Remaining: 2, VoxPeriodicMagnitude: 100)));
        Assert.False(CombatValidation.Condition(new("fake", "pain", "Fixture", Remaining: 2, VoxPeriodicMagnitude: 100)));
        var state = Fixture(d, combat: true);
        var forged = new CombatChange(CombatAction.AddCondition, TargetId: B,
            Condition: new("fake", "vox-periodic-damage", "Fixture", Remaining: 2, VoxPeriodicMagnitude: 100), Reason: "Fixture");
        Assert.Equal("invalid_combat_condition", CombatEngine.Apply(state, Guid.NewGuid(), forged).Error);
    }

    [Fact]
    public void PeriodicDiceVoxDownedTicksExpireWithoutDebt()
    {
        var d = PeriodicDefinition();
        var state = Fixture(d, combat: true);
        state = Apply(state, Cast(state, d));
        state = Apply(state, ConditionRoll(1) with { VoxRolls = [10, 10] });
        var sheet = CombatEngineTests.Character(state, B);
        sheet = HealthRules.Damage(sheet, new(HealthAction.Damage, sheet.CurrentHp!.Value, Origin: "Fixture"), "fall", 0).Value!;
        var session = new CombatSession(state, CombatEngineTests.Encounter(state), Guid.NewGuid(), null);
        session.SetSheet(B, sheet);
        var ledger = JsonSerializer.Serialize(sheet.Resources!.Health);
        CombatTurns.Tick(session, TickUnit.TargetTurn, B);
        Assert.Equal(1, Assert.Single(session.Participant(B).Conditions!).Remaining);
        CombatTurns.Tick(session, TickUnit.TargetTurn, B);
        Assert.Empty(session.Participant(B).Conditions!);
        Assert.Equal(ledger, JsonSerializer.Serialize(session.Sheet(B).Resources!.Health));
    }

    [Fact]
    public void PeriodicDiceVoxUsesCurrentMitigationPerTick()
    {
        var d = PeriodicDefinition();
        var state = Fixture(d, combat: true);
        state = Apply(state, Cast(state, d));
        state = Apply(state, ConditionRoll(1) with { VoxRolls = [10, 10] });
        var session = new CombatSession(state, CombatEngineTests.Encounter(state), Guid.NewGuid(), null);
        var initial = session.Sheet(B).CurrentHp;
        session.SetParticipant(B, p => p with { Profile = p.Profile with { Traits = [new(DamageType.Other, Immune: true)] } });
        CombatTurns.Tick(session, TickUnit.TargetTurn, B);
        Assert.Equal(initial, session.Sheet(B).CurrentHp);
        session.SetParticipant(B, p => p with { Profile = p.Profile with { Traits = [new(DamageType.Other, Resistant: true)] } });
        CombatTurns.Tick(session, TickUnit.TargetTurn, B);
        Assert.Equal(initial - 1, session.Sheet(B).CurrentHp);
        Assert.Empty(session.Participant(B).Conditions!);
    }

    [Fact]
    public void AreaDamageExcludesOnlyTargetThatMovedOutOfRangeAfterPayment()
    {
        var d = AreaDamageDefinition();
        var state = Fixture(d, combat: true, third: true);
        var hpB = CombatEngineTests.Character(state, B).CurrentHp;
        var hpC = CombatEngineTests.Character(state, C).CurrentHp;
        state = Apply(state, Cast(state, d) with { Targets = [B, C] });
        state = Apply(At(state, C, new(6)), AreaDamageVox(1, 1));
        var instance = Assert.Single(state.Assets!.Instances!);
        Assert.Equal(new[] { B, C }, instance.Targets);
        Assert.Equal(B, Assert.Single(instance.VoxAreaDamageResults!).TargetId);
        Assert.Equal(new VoxAreaExclusion(C, "vox_target_out_of_range"), Assert.Single(instance.VoxAreaExclusions!));
        Assert.Equal(hpB - 2, CombatEngineTests.Character(state, B).CurrentHp);
        Assert.Equal(hpC, CombatEngineTests.Character(state, C).CurrentHp);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Reject(state, AreaDamageVox(1, 1), "manifestation_effect_order");
    }

    [Fact]
    public void AreaDamageWallExcludesOnlyOccludedTarget()
    {
        var d = AreaDamageDefinition();
        d = d with { Targeting = d.Targeting with { RangeMetres = 10, LineOfEffect = true } };
        var state = At(VoxArena(Fixture(d, combat: true, third: true), []), C, new(2, 5));
        var map = state.Arena!.Instance!;
        state = state with
        {
            Arena = state.Arena! with
            {
                Instance = map with
                {
                    Profiles = [.. map.Profiles, new NavigationProfile(C, SpatialTests.Body, [NavigationMode.Walk], "Fixture")]
                }
            }
        };
        state = Apply(state, Cast(state, d) with { Targets = [B, C] });
        map = state.Arena!.Instance!;
        state = state with { Arena = state.Arena! with { Instance = map with { DynamicEntities = [SpatialTests.Wall()] } } };
        var hpB = CombatEngineTests.Character(state, B).CurrentHp;
        var hpC = CombatEngineTests.Character(state, C).CurrentHp;
        state = Apply(state, AreaDamageVox(1, 1));
        var instance = Assert.Single(state.Assets!.Instances!);
        Assert.Equal(C, Assert.Single(instance.VoxAreaDamageResults!).TargetId);
        Assert.Equal(new VoxAreaExclusion(B, "vox_line_of_effect_unavailable"), Assert.Single(instance.VoxAreaExclusions!));
        Assert.Equal(hpB, CombatEngineTests.Character(state, B).CurrentHp);
        Assert.Equal(hpC - 2, CombatEngineTests.Character(state, C).CurrentHp);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
    }

    [Fact]
    public void AreaDamageAllExcludedStillValidatesCommandAndConsumesEffectOnce()
    {
        var d = AreaDamageDefinition();
        var state = Fixture(d, combat: true, third: true);
        state = Apply(state, Cast(state, d) with { Targets = [B, C] });
        state = At(At(state, B, new(6)), C, new(7));
        var request = AreaDamageVox(1, 1);
        Reject(state, request with { VoxRolls = [11, 10] }, "invalid_vox_damage_resolution");
        Reject(state, request with { VoxAreaSaves = [new(B, 1), new(A, 1)] }, "invalid_vox_area_resolution");
        Reject(state with { Table = new(Paused: true) }, request, "vox_damage_window_closed");
        state = Apply(state, request);
        var instance = Assert.Single(state.Assets!.Instances!);
        Assert.Empty(instance.VoxAreaDamageResults!);
        Assert.Equal(new[] { B, C }, instance.VoxAreaExclusions!.Select(e => e.TargetId));
        Assert.Equal(new[] { 0 }, instance.AppliedEffectOrders);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
        Assert.Empty(CombatEngineTests.Character(state, B).Resources!.Health!.Parcels!);
        Assert.Empty(CombatEngineTests.Character(state, C).Resources!.Health!.Parcels!);
        Reject(state, request, "manifestation_effect_order");
    }

    [Fact]
    public void AreaHealingExcludesBlockedTargetWithoutTouchingItsLedger()
    {
        var d = HealingDefinition() with { Targeting = new(Area: "gm-selected", RangeMetres: 5) };
        var state = WoundAreaTarget(WoundAreaTarget(Fixture(d, combat: true, third: true), B), C, HealingRestriction.NoCure);
        state = Apply(state, Cast(state, d) with { Targets = [B, C] });
        state = At(state, C, new(6));
        state = Apply(state, AreaHealVox());
        var instance = Assert.Single(state.Assets!.Instances!);
        Assert.Equal(B, Assert.Single(instance.VoxAreaHealingResults!).TargetId);
        Assert.Equal(C, Assert.Single(instance.VoxAreaExclusions!).TargetId);
        Assert.Equal(18m, Assert.Single(CombatEngineTests.Character(state, B).Resources!.Health!.Parcels!).Remaining);
        Assert.Equal(20m, Assert.Single(CombatEngineTests.Character(state, C).Resources!.Health!.Parcels!).Remaining);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AreaConditionAndPeriodicDamageExcludeOnlyUnreachableTargets(bool periodic)
    {
        var d = periodic ? PeriodicDefinition(area: true) : AreaConditionDefinition();
        d = d with { Targeting = d.Targeting with { RangeMetres = 5 } };
        var state = Fixture(d, combat: true, third: true);
        state = Apply(state, Cast(state, d) with { Targets = [B, C] });
        state = At(state, C, new(6));
        var request = AreaConditionVox(1, 1) with { VoxRolls = periodic ? [10, 10] : null };
        if (periodic)
            Reject(At(state, B, new(7)), request with { VoxRolls = [11, 10] }, "invalid_vox_periodic_rolls");
        state = Apply(state, request);
        var instance = Assert.Single(state.Assets!.Instances!);
        Assert.True(Assert.Single(instance.VoxAreaConditionResults!).Applied);
        Assert.Equal(C, Assert.Single(instance.VoxAreaExclusions!).TargetId);
        Assert.Single(CombatEngineTests.Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).Conditions!);
        Assert.Empty(CombatEngineTests.Encounter(state).Participants.Single(p => p.Profile.CharacterId == C).Conditions ?? []);
        Assert.Equal(900m, CombatEngineTests.Character(state, A).CurrentEnergy);
    }

}
