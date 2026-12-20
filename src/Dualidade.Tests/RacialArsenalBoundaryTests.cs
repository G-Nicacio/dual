using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    [Fact]
    public void CompetingRacialMaintenanceNeverChoosesPriorityByEffectIdOrPartPays()
    {
        foreach (var id in new[] { "aaa", "zzz" })
        {
            var state = KlatkaDefinition(Ready(map: true));
            state = Do(state, Use(RacialCapabilityKind.Klatka, new(Pin(RacialCapabilityKind.Klatka), Destination: new(0))));
            state = state with
            {
                Characters = state.Characters.Select(c => c.Id == A ? c with
                {
                    Sheet = c.Sheet! with
                    {
                        Resources = c.Sheet.Resources! with
                        { Policies = [.. c.Sheet.Resources!.Policies!, new(id, "Outra manutenção", "1", EnergyCategory.Conventional, 10, Maintenance: true, Source: "Fixture")] }
                    }
                } : c).ToList()
            };
            var registered = ResourceEngine.Apply(state, Guid.NewGuid(), A, new(ResourceAction.RegisterTimedEffect,
                Effect: new(id, A, TimedEffectKind.Maintenance, 100, 20, PolicyId: id, Source: "Fixture"), Reason: "Fixture"));
            Assert.True(registered.IsSuccess, registered.Error); state = registered.Value!;
            var before = System.Text.Json.JsonSerializer.Serialize(state);
            var result = ResourceTime.Advance(state, 20, Guid.NewGuid());
            Assert.True(result.IsSuccess, result.Error);
            Assert.Equal("racial_maintenance_order_requires_arbitration", result.Value!.Timeline!.Decision!.Reason);
            Assert.Equal(Character(state, A).CurrentEnergy, Character(result.Value, A).CurrentEnergy);
            Assert.All(result.Value.Timeline.Effects!, effect => Assert.Equal(20, effect.NextMaintenanceAt));
            Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(state));
            var paused = result.Value;
            if (paused.Timeline.Decision.EffectId == id)
                paused = ResourceEngine.Apply(paused, Guid.NewGuid(), null, new(ResourceAction.ResolveDecision, Approve: false, Reason: "Mestre encerra a outra fonte")).Value!;
            else
            {
                paused = ResourceEngine.Apply(paused, Guid.NewGuid(), A, new(ResourceAction.CancelTimedEffect, EffectId: id, Reason: "Mestre encerra a outra fonte")).Value!;
                paused = ResourceEngine.Apply(paused, Guid.NewGuid(), null, new(ResourceAction.ResolveDecision, Approve: true, Reason: "Fonte concorrente encerrada")).Value!;
            }
            var resumed = ResourceTime.Advance(paused, 20, Guid.NewGuid()); Assert.True(resumed.IsSuccess, resumed.Error);
            Assert.Equal(Character(state, A).CurrentEnergy - 375, Character(resumed.Value!, A).CurrentEnergy);
            Assert.Null(resumed.Value!.Timeline!.Decision); Assert.Equal(30, Assert.Single(resumed.Value.Timeline.Effects!).NextMaintenanceAt);
        }
    }
    [Fact]
    public void ExpertKlatkaRejectsUnprovenExternalAmbientEnergyButPermitsRecordedInternalSource()
    {
        var state = KlatkaDefinition(Ready(map: true));
        state = Do(state, Use(RacialCapabilityKind.Klatka, new(Pin(RacialCapabilityKind.Klatka), Destination: new(0))));
        var sheet = Character(state, A); Assert.Single(sheet.Resources!.AmbientIsolation!);
        var ambient = new EnergyPolicy("ambient", "Fonte sintética", "1", EnergyCategory.Conventional, 100, Origin: EnergyOrigin.Ambient,
            AmbientApproved: true, Source: "Fixture", SurchargeApplies: false);
        Assert.Equal("ambient_isolation_requires_resolution", EnergyRules.Pay(sheet, [ambient], false, 0).Error);
        Assert.Equal("ambient_isolation_requires_resolution", EnergyRules.Pay(sheet, [ambient with { AmbientPosition = new(8) }], false, 0).Error);
        var inside = EnergyRules.Pay(sheet, [ambient with { AmbientPosition = new(1) }], false, 0); Assert.True(inside.IsSuccess, inside.Error);
        Assert.Equal(sheet.CurrentEnergy, inside.Value!.Sheet.CurrentEnergy); Assert.Equal(100, inside.Value.AmbientCost); // R004/L10: Controle ambiental 100%, não o Controle pessoal 80%.
        var entry = sheet.Resources.Arsenal!.Active.Single(); state = Do(state, Use(RacialCapabilityKind.Klatka, new(Pin(RacialCapabilityKind.Klatka), End: true, ActiveId: entry.Id)));
        Assert.Null(Character(state, A).Resources!.AmbientIsolation); Assert.True(EnergyRules.Pay(Character(state, A), [ambient], false, 0).IsSuccess);
        Assert.False(ResourceEngine.Apply(state, Guid.NewGuid(), A, new(ResourceAction.Configure,
            Configuration: new(AmbientIsolation: []), Reason: "Fixture")).IsSuccess);
    }
    [Fact]
    public void UnmappedRacialDurationAndInvalidAmplificationNeverBecomeExecutableDefinitions()
    {
        var d = Definition(RacialCapabilityKind.Doskonalosc);
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Targeting = d.Targeting with { Racial = d.Targeting.Racial! with { ApprovedHartowanieReduction = .5m } } }));
        Assert.False(AssetCatalogRules.ValidManifestation(d with { Duration = new(Seconds: 20, Unit: "seconds") }));
        Assert.False(RacialCapabilityRules.ValidState(new([new("bad", Pin(RacialCapabilityKind.Cisza), RacialCapabilityKind.Cisza, 10, 5, 5, "Fixture")])));
    }
}
public sealed partial class HartowanieLifecycleTests
{
    [Fact]
    public void DoskonaloscAddsTenPercentagePointsAndIgnoresLegacyAbsoluteReduction()
    {
        var state = Ready(); var e = Encounter(state); var d = RacialArsenalTests.Definition(RacialCapabilityKind.Doskonalosc);
        d = d with { Targeting = d.Targeting with { Racial = d.Targeting.Racial! with { ApprovedHartowanieReduction = .5m, AmplificationSource = "Arbitragem sintética explícita, não cânone" } } };
        state = state with { Assets = state.Assets! with { Catalog = state.Assets!.Catalog! with { Manifestations = [.. state.Assets.Catalog!.Manifestations!, d] } } };
        var started = Started(state); state = started.State;
        var before = started.Active!;
        var baseProtection = HartowanieLifecycleRules.Protection(state, before).Value![0];
        state = RacialCapabilityRules.Store(state, A, [new("synthetic-dosk", new(d.Id, d.Version), RacialCapabilityKind.Doskonalosc, 0, null, 5, "Fixture")]);
        var amplified = HartowanieLifecycleRules.Protection(state, before); Assert.True(amplified.IsSuccess, amplified.Error);
        Assert.Equal(baseProtection.Reduction + .10m, amplified.Value![0].Reduction); Assert.Equal(baseProtection.NullBelowHpFraction, amplified.Value[0].NullBelowHpFraction);
        Assert.Equal(.05m, amplified.Value[0].NullBelowHpFraction);
        var ended = RacialArsenalCommands.End(state, A, "synthetic-dosk");
        Assert.Equal(baseProtection, HartowanieLifecycleRules.Protection(ended, before).Value![0]);
    }
}
