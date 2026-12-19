using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class RegenerationTests
{
    public const string Id = "test-regeneration", Mastery = "test-regeneration-mastery";
    public static readonly DefinitionPin Pin = new(Id, "test-1");
    public static ManifestationDefinition Definition => new(Id, Pin.Version, "Regeneração sintética", "", "",
        ManifestationCategory.Racial, new(EntityKind.Character), new([], MasteryId: Mastery, Eligible: true, Known: true),
        new(ActivationKind.Active, "bonus"), new("self", Resolution: ResolutionKind.Automatic, Regeneration: true),
        new(Unit: "event"), [], "Fixture L07-REG", true, EnergyPolicyIds: [], MaintenancePolicyIds: [], Visibility: AssetVisibility.Controller);
    public static SheetState Wounded(int rank = 0, decimal hp = 500, decimal energy = 5000, bool hybrid = false)
    {
        var s = SolarExposureTests.Sheet(energy: energy, hp: 1000) with { Masteries = [new(Mastery, rank, 0)] };
        s = s with { Resources = s.Resources! with { ControlLevel = 4, RacialEffects = null } };
        if (hybrid) s = s with { RacialIdentity = new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, HybridStage.Assimilation, "Fixture") };
        if (hp < 1000) s = HealthRules.Apply(s, new(HealthAction.Damage, 1000 - hp, Origin: "Fixture", Recovery: RecoveryOrigin.Conventional), "wound", 0).Value!;
        return s;
    }
    public static CampaignState Ready(int rank = 0, decimal hp = 500, decimal energy = 5000, bool hybrid = false)
    {
        var state = Setup(a: Wounded(rank, hp, energy, hybrid)); var e = Encounter(state);
        return state with
        {
            Assets = state.Assets! with { Catalog = new(Manifestations: [Definition]), Scopes = [new(e.ScopeId!, 0, null, [Pin])] },
            Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Profile = p.Profile with { Regeneration = Pin } } : p).ToArray() }]
        };
    }
    public static RegenerationQuote Q(SheetState s, int rank = 0, RegenerationMode mode = RegenerationMode.Deliberate, decimal hp = 1000, string[]? parcels = null, string[]? injuries = null)
    {
        var r = RegenerationRules.Quote(s, rank, Id, mode, new(hp, parcels ?? ["wound"], injuries ?? [])); Assert.True(r.IsSuccess, r.Error); return r.Value!;
    }
    [Theory]
    [InlineData(0, 50, 100)]
    [InlineData(1, 60, 120)]
    [InlineData(2, 70, 140)]
    [InlineData(3, 80, 160)]
    [InlineData(4, 90, 180)]
    [InlineData(5, 100, 200)]
    public void EveryRankAndModalityUseDefinitiveCaps(int rank, decimal automatic, decimal deliberate)
    {
        Assert.Equal(automatic, Q(Wounded(rank), rank, RegenerationMode.Automatic).HealedHp);
        Assert.Equal(deliberate, Q(Wounded(rank), rank).HealedHp);
        Assert.Equal(automatic, Q(Wounded(rank, hybrid: true), rank).HealedHp);
    }
    [Theory]
    [InlineData(1, 1000)]
    [InlineData(3, 2400)]
    [InlineData(6, 4500)]
    [InlineData(10, 7300)]
    public void ReferenceDependsOnlyOnLevel(int level, decimal expected) => Assert.Equal(expected, RegenerationRules.Reference(level));
    [Theory]
    [InlineData(1, 300)]
    [InlineData(2, 188)]
    [InlineData(3, 158)]
    [InlineData(4, 150)]
    public void EffectiveCostUsesConventionalControl(int control, decimal cost)
    {
        var s = Wounded(); s = s with { Resources = s.Resources! with { ControlLevel = control } }; Assert.Equal(cost, Q(s).EnergyCost);
    }
    [Fact]
    public void PartialHealingUsesActualBudgetAndFixedAnatomyCannotBePartPaid()
    {
        var s = Wounded(energy: 40); var q = Q(s); Assert.Equal(26, q.HealedHp); Assert.Equal(39, q.EnergyCost);
        s = s with { Resources = s.Resources! with { Health = s.Resources!.Health! with { Injuries = [new("arm", "right-arm", "lost", Regeneration: new(ReconstructionKind.Limb, RecoveryOrigin.Conventional))] } } };
        Assert.Equal("regeneration_fixed_cost_unaffordable", RegenerationRules.Quote(s, 0, Id, RegenerationMode.Deliberate, new(100, ["wound"], ["arm"])).Error);
    }
    [Fact]
    public void MixedCostsSolarAndUnknownNeverBecomeConventionalByType()
    {
        var s = Wounded(5); var health = s.Resources!.Health!;
        s = s with
        {
            Resources = s.Resources with
            {
                Health = health with
                {
                    Parcels = [
            new("divine", HealthParcelKind.Conventional, "secret", 100, 100, 0, 0, Recovery: RecoveryOrigin.Divine),
            new("normal", HealthParcelKind.Conventional, "known", 100, 100, 0, 1, Recovery: RecoveryOrigin.Conventional),
            new("sun", HealthParcelKind.Solar, "secret", 100, 100, 0, 0, Recovery: RecoveryOrigin.Conventional),
            new("unknown", HealthParcelKind.Conventional, "secret", 200, 200, 0, 0)]
                }
            }
        };
        var automatic = Q(s, 5, RegenerationMode.Automatic); Assert.Equal("normal", Assert.Single(automatic.Allocations).ParcelId);
        var mixed = Q(s, 5, parcels: ["normal", "divine"]); Assert.Equal(600, mixed.EnergyCost);
        Assert.Equal("regeneration_allocation_unavailable", RegenerationRules.Quote(s, 5, Id, RegenerationMode.Deliberate, new(100, ["sun"], [])).Error);
        Assert.Equal("regeneration_allocation_unavailable", RegenerationRules.Quote(s, 5, Id, RegenerationMode.Deliberate, new(100, ["unknown"], [])).Error);
    }
    [Fact]
    public void AnatomyAloneFullHpMasterDiscountAndNoNeurologicalEffects()
    {
        var s = Wounded(5, 1000); s = s with
        {
            Resources = s.Resources! with
            {
                Health = s.Resources!.Health! with
                {
                    Injuries = [
            new("organ", "torso", "lesão", Regeneration: new(ReconstructionKind.VitalOrgan, RecoveryOrigin.Divine)),
            new("brain", "head", "lesão", true, new(ReconstructionKind.VitalOrgan, RecoveryOrigin.Conventional))]
                }
            }
        };
        var q = Q(s, 5, hp: 0, parcels: [], injuries: ["organ"]); Assert.Equal(600, q.EnergyCost); Assert.Equal(0, q.HealedHp);
        var applied = RegenerationRules.Apply(s, 5, Id, RegenerationMode.Deliberate, new(0, [], ["organ"]), "repair", 0); Assert.True(applied.IsSuccess, applied.Error);
        Assert.True(applied.Value!.Resources!.Health!.Injuries![0].Regeneration!.Reconstructed); Assert.Equal(1000, applied.Value.CurrentHp);
        Assert.Equal("regeneration_injury_requires_arbitration", RegenerationRules.Quote(s, 5, Id, RegenerationMode.Deliberate, new(0, [], ["brain"])).Error);
        Assert.EndsWith("permitindo a recuperação cerebral especializada.", RegenerationRules.MasterDescription);
    }
    [Fact]
    public void VitalRecoveryHasFixedFeeWithoutInventingAnInjuryAndNoAutomaticDying()
    {
        var s = Wounded(5, 0); Assert.Equal("regeneration_vital_window_required", RegenerationRules.Quote(s, 5, Id, RegenerationMode.Automatic, new(100, [], [])).Error);
        var quote = Q(s, 5, RegenerationMode.Vital, hp: 100); Assert.Equal(350, quote.EnergyCost);
        var paid = RegenerationRules.Apply(s, 5, Id, RegenerationMode.Vital, new(100, ["wound"], []), "vital", 0); Assert.True(paid.IsSuccess, paid.Error);
        Assert.Equal(100, paid.Value!.CurrentHp); Assert.Empty(paid.Value.Resources!.Health!.Injuries!); Assert.Equal(LifeState.Alive, paid.Value.Resources.Health.Life);
        Assert.Equal("regeneration_already_resolved", RegenerationRules.Apply(paid.Value, 5, Id, RegenerationMode.Vital, new(100, ["wound"], []), "vital", 0).Error);
    }
    [Fact]
    public void AutomaticNeverOverloadsDeliberateDoesAndFrozenNeverPays()
    {
        var s = Wounded(); var req = new RegenerationRequest(100, ["wound"], []);
        var auto = RegenerationRules.Apply(s, 0, Id, RegenerationMode.Automatic, req, "auto", 0).Value!; Assert.Empty(auto.Resources!.ManifestationOverloads ?? []);
        var deliberate = RegenerationRules.Apply(s, 0, Id, RegenerationMode.Deliberate, req, "active", 0).Value!; Assert.Equal(1, Assert.Single(deliberate.Resources!.ManifestationOverloads!).Accumulations);
        var frozen = TrwanieTests.Begin(s); Assert.Equal("regeneration_frozen_requires_arbitration", RegenerationRules.Quote(frozen, 0, Id, RegenerationMode.Deliberate, req).Error);
        var unknown = s with { RacialIdentity = null }; Assert.Equal("regeneration_racial_access_required", RegenerationRules.Quote(unknown, 0, Id, RegenerationMode.Deliberate, req).Error);
    }
    [Theory]
    [InlineData(ReconstructionKind.Superficial, 20)]
    [InlineData(ReconstructionKind.Fracture, 50)]
    [InlineData(ReconstructionKind.Muscle, 100)]
    [InlineData(ReconstructionKind.HandFoot, 150)]
    [InlineData(ReconstructionKind.Limb, 250)]
    [InlineData(ReconstructionKind.VitalOrgan, 400)]
    public void EveryAnatomicalFeeIsIndependentOfHpAndTriplesOnlyItsDivineOrigin(ReconstructionKind kind, decimal cost)
    {
        var s = Wounded(hp: 1000); s = s with { Resources = s.Resources! with { Health = s.Resources!.Health! with { Injuries = [new("injury", "body", "lesão", Regeneration: new(kind, RecoveryOrigin.Conventional))] } } };
        Assert.Equal(cost, Q(s, hp: 0, parcels: [], injuries: ["injury"]).EnergyCost);
        s = s with { Resources = s.Resources with { Health = s.Resources.Health with { Injuries = [new("injury", "body", "lesão", Regeneration: new(kind, RecoveryOrigin.Divine))] } } };
        Assert.Equal(cost * 3, Q(s, hp: 0, parcels: [], injuries: ["injury"]).EnergyCost);
        Assert.Equal(cost * 1.5m, Q(s, 5, hp: 0, parcels: [], injuries: ["injury"]).EnergyCost);
    }
    [Fact]
    public void StockDoesNotAlterReferenceAndLimitStillConstrainsPartialPayment()
    {
        var s = Wounded(); var bigger = s with { Secrets = s.Secrets with { EnergyStock = 2000000 } };
        Assert.Equal(Q(s).ReferenceCost, Q(bigger).ReferenceCost);
        var derived = EnergyRules.Derive(s).Value!; var restricted = s with { Resources = s.Resources! with { LimitAdjustment = -.99m } };
        Assert.Equal(100, EnergyRules.Derive(restricted).Value!.Limit);
        Assert.Equal(66, Q(restricted).HealedHp); Assert.Equal(99, Q(restricted).EnergyCost); Assert.True(derived.Limit > 100);
        Assert.Equal("regeneration_nothing_recoverable", RegenerationRules.Quote(Wounded(hp: 1000), 0, Id, RegenerationMode.Deliberate, new(100, [], [])).Error);
    }
    [Fact]
    public void RadiantTypeDoesNotProveDivineAndSolarClassificationCannotBeLaundered()
    {
        var p = new HealthParcel("test", HealthParcelKind.Conventional, "origem desconhecida", 100, 100, 0, 0, new("impact", DamageType.Radiant, true));
        Assert.Equal(RecoveryOrigin.Unknown, RegenerationRules.Origin(p)); Assert.False(RegenerationRules.Eligible(p));
        var s = Wounded(); var damaged = CombatImpactRules.ApplyResolved(s, new(100, 100, 100, 100, 0, 100, [new(DamageType.Solar, 100)]), "sun", 0).Value!.Sheet;
        var classified = HealthRules.Apply(damaged, new(HealthAction.ClassifyRegeneration, ParcelIds: ["sun:0"], Origin: "Arbitragem", Recovery: RecoveryOrigin.Conventional), "classify", 0).Value!;
        Assert.False(RegenerationRules.Eligible(classified.Resources!.Health!.Parcels!.Single(p => p.Id == "sun:0")));
    }
    [Fact]
    public void VitalCannotUseSpecialWindowToReconstructOtherAnatomyOrPayFractionOfFee()
    {
        var s = Wounded(hp: 0, energy: 399); Assert.Equal("regeneration_fixed_cost_unaffordable", RegenerationRules.Quote(s, 0, Id, RegenerationMode.Vital, new(1, ["wound"], [])).Error);
        s = Wounded(hp: 0); s = s with { Resources = s.Resources! with { Health = s.Resources!.Health! with { Injuries = [new("arm", "arm", "lost", Regeneration: new(ReconstructionKind.Limb, RecoveryOrigin.Conventional))] } } };
        Assert.Equal("regeneration_injury_requires_arbitration", RegenerationRules.Quote(s, 0, Id, RegenerationMode.Vital, new(100, ["wound"], ["arm"])).Error);
    }
    [Fact]
    public void FractionalFinalLedgerRemainderUsesActualHealingCostWithoutOverheal()
    {
        var s = HealthRules.Apply(Wounded(hp: 1000), new(HealthAction.Damage, .5m, Origin: "Fixture", Recovery: RecoveryOrigin.Conventional), "tiny", 0).Value!;
        var quote = Q(s, hp: 1, parcels: ["tiny"]); Assert.Equal(.5m, quote.HealedHp); Assert.Equal(1, quote.EnergyCost);
        var healed = RegenerationRules.Apply(s, 0, Id, RegenerationMode.Deliberate, new(1, ["tiny"], []), "heal-tiny", 0);
        Assert.True(healed.IsSuccess, healed.Error); Assert.Equal(1000, healed.Value!.CurrentHp); Assert.Equal(4999, healed.Value.CurrentEnergy);
        Assert.Equal(0, Assert.Single(healed.Value.Resources!.Health!.Parcels!).Remaining);
    }
}
