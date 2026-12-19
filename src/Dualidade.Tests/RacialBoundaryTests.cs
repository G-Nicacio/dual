using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed class RacialBoundaryTests
{
    public static CampaignState Single(SheetState s) => new(Guid.NewGuid(), "Ambiente sintético", 0, [], [new(A, "A", "", "", "", true, null, Sheet: s)], [], [], [], [], [], [], [], Timeline: new());
    public static CampaignState Resource(CampaignState state, ResourceChange c)
    { var r = ResourceEngine.Apply(state, Guid.NewGuid(), A, c with { Reason = "Fixture" }); Assert.True(r.IsSuccess, r.Error); return r.Value!; }
    public static CampaignState Advance(CampaignState s, decimal seconds) => Resource(s, new(ResourceAction.AdvanceTime, Seconds: seconds));

    [Theory]
    [InlineData(SolarIncidence.None, SolarIncidence.Direct, 0)]
    [InlineData(SolarIncidence.Direct, SolarIncidence.None, 300)]
    public void EndBoundarySnapshotNeverIntegratesExposureTime(SolarIncidence first, SolarIncidence last, decimal balance)
    {
        var s = Single(SolarExposureTests.Sheet(incidence: first)); s = Advance(s, 5);
        Assert.Equal(300, Character(s, A).CurrentEnergy);
        s = Resource(s, new(ResourceAction.SetSolarExposure, Exposure: new(last, "Alteração no meio da rodada")));
        s = Advance(s, 5); Assert.Equal(balance, Character(s, A).CurrentEnergy); Assert.Equal(1000, Character(s, A).CurrentHp);
        var serialized = JsonSerializer.Serialize(s); _ = EnergyRules.Project(Character(s, A), true, 10); Assert.Equal(serialized, JsonSerializer.Serialize(s));
    }

    [Fact]
    public void SolarDrainsBeforeGenericMaintenanceAndPersistentResumeCannotRepeatIt()
    {
        var sheet = SolarExposureTests.Sheet(energy: 1200); sheet = sheet with
        {
            Resources = sheet.Resources! with
            { Policies = [new("maintenance", "Fixture", "test-1", EnergyCategory.Conventional, 400, Maintenance: true, SurchargeApplies: false, Source: "Fixture")] }
        };
        var s = Resource(Single(sheet), new(ResourceAction.RegisterTimedEffect,
            Effect: new("maintenance", A, TimedEffectKind.Maintenance, 40, 10, 10, "maintenance", Source: "Fixture")));
        s = Advance(s, 10); Assert.Equal(200, Character(s, A).CurrentEnergy);
        Assert.NotNull(s.Timeline!.Decision); Assert.Equal(10, s.Timeline.Seconds);
        Assert.Equal(1200, Character(s, A).Resources!.RacialEffects!.LastSolarTick!.BeforeEnergy);
        s = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(s))!;
        s = Resource(s, new(ResourceAction.SetBalance, Balance: 500));
        s = Resource(s, new(ResourceAction.ResolveDecision, EffectId: "maintenance", Approve: true));
        Assert.Equal(100, Character(s, A).CurrentEnergy); Assert.Equal(1200, Character(s, A).Resources!.RacialEffects!.LastSolarTick!.BeforeEnergy);
        s = Advance(s, 10); Assert.Equal(0, Character(s, A).CurrentEnergy); Assert.Equal(1000, Character(s, A).CurrentHp);
    }

    [Fact]
    public void ExtraTurnPauseAndResumeDoNotTickAgain()
    {
        var s = Setup(a: SolarExposureTests.Sheet()); s = Do(s, new(CombatAction.ExtraTurn, TargetId: A));
        s = Do(s, new(CombatAction.EndTurn, ActorId: A)); Assert.Equal(0, s.Timeline!.Seconds); Assert.Equal(300, Character(s, A).CurrentEnergy);
        s = Do(s, new(CombatAction.EndTurn, ActorId: A)); s = Do(s, new(CombatAction.EndTurn, ActorId: B));
        Assert.Equal(0, Character(s, A).CurrentEnergy); Assert.Equal(1000, Character(s, A).CurrentHp);
        var paused = s with { Table = new(Paused: true) };
        Assert.Equal("session_paused", CombatEngine.Apply(paused, Guid.NewGuid(), new(CombatAction.EndTurn, ActorId: A)).Error);
        s = Do(s, new(CombatAction.EndTurn, ActorId: A)); s = Do(s, new(CombatAction.EndTurn, ActorId: B));
        Assert.Equal(800, Character(s, A).CurrentHp); Assert.Equal(20, s.Timeline!.Seconds);
    }

    [Fact]
    public void UnspecifiedExpirationAndRecoveryOrderAreRefusedWithoutStateChanges()
    {
        var s = Resource(Single(SolarExposureTests.Sheet()), new(ResourceAction.RegisterTimedEffect,
            Effect: new("unknown", A, TimedEffectKind.Decision, 10, Source: "Fixture")));
        var before = JsonSerializer.Serialize(s);
        Assert.Equal("racial_boundary_requires_arbitration", ResourceEngine.Apply(s, Guid.NewGuid(), null, new(ResourceAction.AdvanceTime, Seconds: 10, Reason: "Fixture")).Error);
        Assert.Equal(before, JsonSerializer.Serialize(s));
        var rest = new RestRequest(10, [new(A, [new(0, 10, ActivityKind.Sleep)], Eligibility: RestEligibility.None)]);
        Assert.Equal("racial_boundary_requires_arbitration", ResourceEngine.Apply(Single(SolarExposureTests.Sheet()), Guid.NewGuid(), null,
            new(ResourceAction.Rest, Rest: rest, Reason: "Fixture")).Error);
    }

    [Fact]
    public void PaidTrwanieKeepsThreeCorrosionTicksWithoutRemitigation()
    {
        var s = TrwanieLifecycleTests.Activate(TrwanieLifecycleTests.Ready());
        var sheet = CorrosionTests.Hit(Character(s, A), 100);
        s = s with { Characters = s.Characters.Select(c => c.Id == A ? c with { Sheet = sheet } : c).ToList() };
        for (var i = 0; i < 3; i++) s = TrwanieLifecycleTests.Round(s);
        Assert.Equal(600, Character(s, A).CurrentHp);
        Assert.Equal(145, Character(s, A).Resources!.Health!.Trwanie!.Impacts.Sum(i => i.Components.Sum(c => c.Amount)));
        s = Do(s, new(CombatAction.DeactivateTrwanie, ActorId: A));
        Assert.Equal(455, Character(s, A).CurrentHp);
        Assert.Single(Character(s, A).Resources!.Health!.TrwanieSettlements!);
    }

    [Fact]
    public void HartowanieMitigatesOriginalButNeverCorrosionResidual()
    {
        var s = HartowanieTrwanieFixture();
        var sheet = Character(s, A); var protection = HartowanieCombatRules.Mitigations(s, Encounter(s), A, true).Value!;
        var damage = CombatMath.Damage([new(DamageType.Cursed, 1000)], [], protection, SheetRules.HpMaximum(sheet)).Value!;
        Assert.Equal(600, damage.Final);
        sheet = CombatImpactRules.ApplyResolved(sheet, damage, "mixed", 0).Value!.Sheet;
        Assert.Equal(400, sheet.CurrentHp); sheet = CorrosionTests.Tick(sheet, 10); Assert.Equal(310, sheet.CurrentHp);
        Assert.Equal(90, Assert.Single(sheet.Resources!.RacialEffects!.Corrosions!).TickDamage);
    }
    private static CampaignState HartowanieTrwanieFixture()
    {
        // Vínculo real sintético, reutilizando o contrato aprovado da capacidade.
        var s = TrwanieLifecycleTests.Ready(); var d = TrwanieLifecycleTests.Definition with
        {
            Id = "hart",
            Access = new([], MasteryId: "hart", Eligible: true, Known: true),
            Targeting = new("self", Resolution: ResolutionKind.Automatic, Hartowanie: true),
            Duration = new(Unit: "sustained"),
            EnergyPolicyIds = ["hart-act"],
            MaintenancePolicyIds = ["hart-upkeep"]
        };
        var p = Encounter(s).Participants[0]; var sh = Character(s, A) with { CurrentHp = 1000, Masteries = [new("hart", 5, 0)] };
        sh = sh with { Resources = sh.Resources! with { Health = HealthRules.Initialize(sh), Policies = [new("hart-act", "Fixture", "test-1", EnergyCategory.Conventional, 200, ManifestationId: "hart", Source: "Fixture"), new("hart-upkeep", "Fixture", "test-1", EnergyCategory.Conventional, 100, Maintenance: true, ManifestationId: "hart", Source: "Fixture")] } };
        s = s with
        {
            Characters = s.Characters.Select(c => c.Id == A ? c with { Sheet = sh } : c).ToList(),
            Assets = s.Assets! with { Catalog = new(Manifestations: [d]), Scopes = [new(Encounter(s).ScopeId!, 0, null, [new("hart", "test-1")])] },
            Encounters = [Encounter(s) with { Participants = [p with { Profile = p.Profile with { Trwanie = null, Hartowanie = new("hart", "test-1") } }, Encounter(s).Participants[1]] }]
        };
        return Do(s, new(CombatAction.ActivateHartowanie, ActorId: A));
    }
}
