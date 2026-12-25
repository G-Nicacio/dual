using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class TrwanieTests
{
    public static SheetState Wounded(decimal hp = 600)
    {
        var s = Sheet(320) with { CurrentHp = hp }; return s with { Resources = s.Resources! with { Health = HealthRules.Initialize(s) } };
    }
    public static SheetState Begin(SheetState s) { var r = TrwanieRules.Begin(s, "Trwanie arbitrado, fixture", 0); Assert.True(r.IsSuccess, r.Error); return r.Value!; }
    public static SheetState End(SheetState s, string id = "finish") { var r = TrwanieRules.End(s, id, 30); Assert.True(r.IsSuccess, r.Error); return r.Value!; }
    public static SheetState Curse(SheetState s, string id = "curse", decimal reduction = -200, ModifierLayer layer = ModifierLayer.Permanent)
    {
        var r = SheetRules.Change(s, new(SheetAction.AddModifier, Modifier: new(id, AttributeKind.Constitution, layer, ModifierOperation.Add, reduction), Reason: "Fixture"), true, [], null);
        Assert.True(r.IsSuccess, r.Error); return r.Value!;
    }
    public static SheetState Hit(SheetState s, decimal amount, string id = "impact", DamageType type = DamageType.Physical, DeferredAnatomy[]? anatomy = null)
    {
        var damage = CombatMath.Damage([new(type, amount)], [], [], SheetRules.HpMaximum(s)).Value!;
        var r = CombatImpactRules.ApplyResolved(s, damage, id, 10, sources: [new(CharacterId: A, Nature: DamageSourceNature.Demonic)], anatomy: anatomy);
        Assert.True(r.IsSuccess, r.Error); Assert.True(r.Value!.Deferred); Assert.Equal(0, r.Value.Applied); Assert.Equal(0, r.Value.Overkill);
        return r.Value.Sheet;
    }
    private static SheetState Expire(SheetState s, string id)
    {
        var r = SheetRules.Change(s, new(SheetAction.ExpireModifier, ModifierId: id, Reason: "Remoção completa da redução"), true, [], null);
        Assert.True(r.IsSuccess, r.Error); return r.Value!;
    }

    [Fact]
    public void R005_AbsoluteFreezeTemporaryMaximumSolarImpactAndDiscardedHealing()
    {
        var s = Begin(Wounded()); s = Curse(s, "temporary", 500m / 3, ModifierLayer.Temporary);
        Assert.Equal(1500, SheetRules.HpMaximum(s)); Assert.Equal(600, s.CurrentHp);
        s = Hit(s, 200, type: DamageType.Solar);
        var healed = HealthRules.Apply(s, new(HealthAction.Heal, 100), "heal", 11); Assert.True(healed.IsSuccess, healed.Error); s = healed.Value!;
        Assert.Equal(600, s.CurrentHp); s = Expire(s, "temporary"); Assert.Equal(1000, SheetRules.HpMaximum(s)); Assert.Equal(600, s.CurrentHp);
        s = End(s); Assert.Equal(400, s.CurrentHp); Assert.Equal(1000, SheetRules.HpMaximum(s));
        Assert.Equal(200, Assert.Single(s.Resources!.Health!.Parcels!).Remaining);
        Assert.True((s.Resources.Health.Parcels![0].Restrictions & HealingRestriction.NoRegeneration) != 0);
        Assert.Equal(DamageSourceNature.Demonic, s.Resources.Health.Parcels[0].Impact!.Source!.Nature);
    }

    [Fact]
    public void LimbChosenAfterTheHitJoinsTheFrozenImpactAndSettlesOnce()
    {
        var s = Hit(Begin(Wounded()), 200); var frozen = s.CurrentHp;
        Assert.Equal("invalid_deferred_impact", TrwanieRules.AttachAnatomy(s, "outro", new("arm", 2, false, 1000)).Error);
        s = TrwanieRules.AttachAnatomy(s, "impact", new("arm", 2, false, 1000)).Value!;
        Assert.Equal(frozen, s.CurrentHp); Assert.Equal("arm", Assert.Single(Assert.Single(s.Resources!.Health!.Trwanie!.Impacts).Anatomy!).RegionId);
        Assert.Equal(400, End(s).CurrentHp); // o membro não muda o HP
        Assert.Equal("invalid_deferred_impact", TrwanieRules.AttachAnatomy(End(s), "impact", new("arm", 2, false, 1000)).Error);
    }

    [Fact]
    public void P07_PersistentNeutralizationHealsTo600AndFullCurseRemovalRestores1000Not1200()
    {
        var s = Curse(Begin(Wounded())); Assert.Equal(600, s.CurrentHp); Assert.Equal(400, SheetRules.HpMaximum(s));
        s = End(Hit(s, 200)); Assert.Equal(400, s.CurrentHp); Assert.Equal(600, SheetRules.HpMaximum(s));
        var neutralized = Assert.Single(s.Resources!.Health!.MaximumNeutralizations!); Assert.Equal(200, neutralized.Amount); Assert.Equal("modifier:curse", neutralized.Source.Id);
        s = JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(s))!;
        var healed = HealthRules.Apply(s, new(HealthAction.Heal, 500, ParcelIds: ["impact:0"]), "heal", 31); Assert.True(healed.IsSuccess, healed.Error); s = healed.Value!;
        Assert.Equal(600, s.CurrentHp); Assert.Equal(600, SheetRules.HpMaximum(s));
        s = HealthRules.Damage(s, new(HealthAction.Damage, 50, Origin: "Depois"), "after", 40).Value!;
        Assert.Equal(550, s.CurrentHp); Assert.Equal(600, SheetRules.HpMaximum(s));
        s = Expire(s, "curse"); Assert.Equal(1000, SheetRules.HpMaximum(s)); Assert.Equal(550, s.CurrentHp);
        Assert.Equal(400, s.Resources!.Health!.UnattributedDeficit);
        s = Expire(s, "curse"); Assert.Equal(1000, SheetRules.HpMaximum(s)); Assert.Single(Assert.IsType<HealthState>(s.Resources?.Health).MaximumNeutralizations!);
        Assert.Equal(400, s.Resources!.Health!.UnattributedDeficit);
        var duplicate = SheetRules.Change(s, new(SheetAction.AddModifier, Modifier: neutralized.Source.Modifier, Reason: "Reaplicar ID"), true, [], null);
        Assert.False(duplicate.IsSuccess);
        s = Curse(s, "reapplied"); Assert.Equal(400, SheetRules.HpMaximum(s)); Assert.Equal(400, s.CurrentHp);
    }

    [Fact]
    public void P07_PropertyRestoreAndReapplyCannotReactivateReleasedNeutralization()
    {
        var s = Begin(Wounded());
        var overlaid = s with { PropertyOverlays = [new("curse-property", PropertyBinding.Constitution, WrittenValue: 120)] };
        s = HealthRules.ReconcileMaximum(s, overlaid, true).Value!;
        s = End(Hit(s, 200)); Assert.Equal(400, s.CurrentHp); Assert.Equal(600, SheetRules.HpMaximum(s));
        var cleared = HealthRules.ReconcileMaximum(s, s with { PropertyOverlays = [] }, true);
        Assert.True(cleared.IsSuccess, cleared.Error); s = cleared.Value!;
        Assert.Equal(1000, SheetRules.HpMaximum(s));
        Assert.True(Assert.Single(s.Resources!.Health!.MaximumNeutralizations!).Released);
        s = JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(s))!;
        var reapplied = HealthRules.ReconcileMaximum(s, s with { PropertyOverlays = overlaid.PropertyOverlays }, true);
        Assert.True(reapplied.IsSuccess, reapplied.Error); Assert.Equal(400, SheetRules.HpMaximum(reapplied.Value!));
        var removedAgain = HealthRules.ReconcileMaximum(reapplied.Value!, reapplied.Value! with { PropertyOverlays = [] }, true);
        Assert.True(removedAgain.IsSuccess, removedAgain.Error); Assert.Equal(1000, SheetRules.HpMaximum(removedAgain.Value!));
    }

    [Fact]
    public void P07_RemovingSourceKeepsOtherLegitimateModifiersAndCannotAccumulateAcrossCycles()
    {
        var s = Curse(Wounded(), "legitimate", 100); Assert.Equal(1300, SheetRules.HpMaximum(s));
        s = Curse(Begin(s), "curse-one", -300); s = End(Hit(s, 200)); Assert.Equal(600, SheetRules.HpMaximum(s));
        s = Expire(s, "curse-one"); Assert.Equal(1300, SheetRules.HpMaximum(s));
        s = Curse(Begin(s), "curse-two", -300); s = End(s, "second-cycle");
        s = Expire(s, "curse-two"); Assert.Equal(1300, SheetRules.HpMaximum(s));
        Assert.All(s.Resources!.Health!.MaximumNeutralizations!, n => Assert.True(n.Released));
        Assert.Equal(100, s.Modifiers.Single(m => m.Id == "legitimate").Value);
    }

    [Fact]
    public void NewCumulativeReductionIsIsolatedWithoutLosingNeutralization()
    {
        var s = End(Hit(Curse(Begin(Wounded())), 200)); var before = JsonSerializer.Serialize(s);
        var r = SheetRules.Change(s, new(SheetAction.AddModifier, Modifier: new("second", AttributeKind.Constitution, ModifierLayer.Permanent, ModifierOperation.Add, -10), Reason: "Fixture"), true, [], null);
        Assert.Equal("trwanie_new_maximum_interaction_requires_arbitration", r.Error); Assert.Equal(before, JsonSerializer.Serialize(s));
        s = Begin(s); s = End(s, "second-freeze"); Assert.Single(s.Resources!.Health!.MaximumNeutralizations!); Assert.Equal(600, SheetRules.HpMaximum(s));
    }

    [Fact]
    public void D07_Aggregate750OncePreservesIndividualImpactAndAnatomyWithoutAttributingOverkill()
    {
        var s = Begin(Wounded()); s = Hit(s, 400, "one", anatomy: [new("arm", 1, false, 1000)]); s = Hit(s, 200, "two", DamageType.Cursed); s = Hit(s, 150, "three", DamageType.Solar);
        Assert.Equal(600, s.CurrentHp); Assert.Equal(3, s.Resources!.Health!.Trwanie!.Impacts.Length);
        s = JsonSerializer.Deserialize<SheetState>(JsonSerializer.Serialize(s))!; s = End(s);
        var h = s.Resources!.Health!; var receipt = Assert.Single(h.TrwanieSettlements!);
        Assert.Equal(750, receipt.Total); Assert.Equal(600, receipt.Applied); Assert.Equal(150, receipt.Overkill); Assert.True(receipt.AttributionPending);
        Assert.Equal(0, s.CurrentHp); Assert.Equal(LifeState.Dying, h.Life); Assert.Equal(0, h.DeathFailures);
        Assert.Equal(new decimal[] { 400, 200, 150 }, receipt.Impacts.Select(i => i.Components.Sum(c => c.Amount)));
        Assert.Equal("arm", Assert.Single(receipt.Impacts[0].Anatomy!).RegionId); Assert.Single(h.Injuries!);
        Assert.Equal("trwanie_not_active", TrwanieRules.End(s, "again", 40).Error);
    }

    [Fact]
    public void DuplicateImpactAndTamperedTransitionCannotLoseOrDuplicateQueue()
    {
        var s = Hit(Begin(Wounded()), 200); var before = JsonSerializer.Serialize(s);
        var duplicate = CombatImpactRules.ApplyResolved(s, CombatMath.Damage([new(DamageType.Physical, 200)], [], [], 1000).Value!, "impact", 11);
        Assert.Equal("duplicate_deferred_impact", duplicate.Error); Assert.Equal(before, JsonSerializer.Serialize(s));
        var state = Setup(a: Wounded());
        Assert.Equal("invalid_health_command", TrwanieRules.Transition(state, A, new(HealthAction.BeginTrwanie, 999, Origin: "Fixture"), "invalid").Error);
        var legacy = Wounded() with { Resources = Wounded().Resources! with { Health = Wounded().Resources!.Health! with { Frozen = true } } };
        legacy = Hit(legacy, 200); Assert.Null(legacy.Resources!.Health!.Trwanie!.StartedAt); Assert.Equal(400, End(legacy).CurrentHp);
    }

    [Fact]
    public void BodilySuppressionPreservesRawConditionsAndNeurologicalBlocks()
    {
        var sheet = Begin(Wounded()); var p = new Participant(Profile(A)) with
        {
            Conditions = [
            new("physical", "paralyzed", "Fixture", Restrictions: ActionRestriction.Body, Nature: ConditionNature.BodilyConsequence),
            new("brain", "neural-lock", "Fixture", Restrictions: ActionRestriction.Speech, Nature: ConditionNature.Neurological)],
            Anatomy = [new("arm", "Braço", false, 2), new("head", "Cabeça", false, 2, true), new("lost", "Ausente", false, 3)]
        };
        var effective = TrwanieRules.Effective(sheet, p); Assert.Single(effective.Conditions!); Assert.Equal("brain", effective.Conditions![0].Id);
        Assert.True(effective.Anatomy![0].Functional); Assert.False(effective.Anatomy[1].Functional); Assert.False(effective.Anatomy[2].Functional);
        Assert.Equal(2, p.Conditions!.Length); Assert.False(p.Anatomy![0].Functional);
        Assert.Equal(2, TrwanieRules.Effective(End(sheet), p).Conditions!.Length);
    }
}
