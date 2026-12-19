using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed partial class HartowanieLifecycleTests
{
    [Fact]
    public void HartowanieCanEndWhileTrwanieSuppressesBodilyParalysis()
    {
        var s = ActivateStored(Ready());
        s = ResourceEngine.Apply(s, Guid.NewGuid(), A, new(ResourceAction.Health, Health: new(HealthAction.BeginTrwanie, Origin: "Fixture"), Reason: "Fixture")).Value!;
        s = Do(s, new(CombatAction.AddCondition, TargetId: A, Condition: new("body", "paralyzed", "Fixture", Remaining: 3, Nature: ConditionNature.BodilyConsequence)));
        s = Do(s, new(CombatAction.DeactivateHartowanie, ActorId: A));
        Assert.Null(Encounter(s).Participants[0].Hartowanie); Assert.True(Character(s, A).Resources!.Health!.Frozen);
        Assert.Contains(Encounter(s).Participants[0].Conditions!, c => c.Id == "body");
    }

    [Fact]
    public void R024_HartowanieBeforeQueueAndStrictThresholdPerImpactWithoutRemitigation()
    {
        var state = WithActor(Ready(5), _ => TrwanieTests.Wounded() with
        {
            RacialIdentity = new(RacialOrigin.PureGoddess, RacialEnergyNature.Divine, null, "Fixture"),
            Masteries = [new(MasteryId, 5, 0)],
            Resources = Character(Ready(5), A).Resources! with { Health = HealthRules.Initialize(TrwanieTests.Wounded()), LimitAdjustment = 0 }
        });
        state = ActivateStored(state);
        var frozen = ResourceEngine.Apply(state, Guid.NewGuid(), A, new(ResourceAction.Health, Health: new(HealthAction.BeginTrwanie, Origin: "Arbitragem fixture"), Reason: "Fixture"));
        Assert.True(frozen.IsSuccess, frozen.Error); state = frozen.Value!;
        var mitigations = HartowanieCombatRules.Mitigations(state, Encounter(state), A, true); Assert.True(mitigations.IsSuccess, mitigations.Error);
        var damage = CombatMath.Damage([new(DamageType.Physical, 500)], [], mitigations.Value!, 1000).Value!; Assert.Equal(300, damage.Final);
        var sheet = Character(state, A); sheet = CombatImpactRules.ApplyResolved(sheet, damage, "one", 1).Value!.Sheet;
        // Dois impactos independentes abaixo do limiar são anulados antes da fila.
        for (var i = 0; i < 2; i++)
        {
            var small = CombatMath.Damage([new(DamageType.Cursed, 50)], [], mitigations.Value!, 1000).Value!; Assert.Equal(0, small.Final);
            sheet = CombatImpactRules.ApplyResolved(sheet, small, "small" + i, 2).Value!.Sheet;
        }
        Assert.Single(sheet.Resources!.Health!.Trwanie!.Impacts); Assert.Equal(600, sheet.CurrentHp);
        sheet = TrwanieTests.End(sheet); Assert.Equal(300, sheet.CurrentHp); Assert.Equal(300, Assert.Single(Assert.IsType<HealthState>(sheet.Resources?.Health).TrwanieSettlements!).Total);
        // Congelamento não suspende a manutenção nem o relógio global de Hartowanie.
        state = EndRound(state); state = EndRound(state); Assert.Equal(20, state.Timeline!.Seconds);
        Assert.Single(Encounter(state).Events!, e => e.Kind == "hartowanie_upkeep"); Assert.True(Character(state, A).Resources!.Health!.Frozen);
    }

    [Fact]
    public void DeferredAttackAnatomyUsesEachImpactAndRestoresRawPhysicalRestrictions()
    {
        var s = Setup(a: TrwanieTests.Wounded(), pa: Profile(A) with { Anatomy = [new("arm", "Braço")] }, pb: Profile(B, Attack(damage: 400, bonus: 50) with { AnatomyCompatible = true }, x: 1));
        s = ResourceEngine.Apply(s, Guid.NewGuid(), A, new(ResourceAction.Health, Health: new(HealthAction.BeginTrwanie, Origin: "Fixture"), Reason: "Fixture")).Value!;
        s = Do(s, new(CombatAction.EndTurn, ActorId: A));
        s = Do(s, new(CombatAction.Attack, ActorId: B, TargetId: A, AttackId: "hit", RegionId: "arm"));
        s = Do(s, new(CombatAction.React, ActorId: A, PhysicalRolls: [new(20, 15)]));
        Assert.Equal(600, Character(s, A).CurrentHp); Assert.Equal(0, CombatValidation.Participant(Encounter(s), A).Anatomy![0].Severity);
        var queued = Assert.Single(Character(s, A).Resources!.Health!.Trwanie!.Impacts); Assert.Equal(1, Assert.Single(queued.Anatomy!).Severity);
        var end = ResourceEngine.Apply(s, Guid.NewGuid(), A, new(ResourceAction.Health, Health: new(HealthAction.EndTrwanie, Origin: "Fixture"), Reason: "Fixture"));
        Assert.True(end.IsSuccess, end.Error); s = end.Value!;
        Assert.Equal(200, Character(s, A).CurrentHp); Assert.Equal(1, CombatValidation.Participant(Encounter(s), A).Anatomy![0].Severity);
    }

    [Fact]
    public void PhysicalSuppressionDoesNotStopPeriodicClockAndNeurologicalRestrictionSurvives()
    {
        var s = Setup(a: TrwanieTests.Wounded());
        s = Do(s, new(CombatAction.AddCondition, TargetId: A, Condition: new("bleed", "bleeding", "Fixture", Grade: 3, Remaining: 2, Nature: ConditionNature.BodilyConsequence)));
        s = Do(s, new(CombatAction.AddCondition, TargetId: A, Condition: new("body", "paralyzed", "Fixture", Remaining: 3, Nature: ConditionNature.BodilyConsequence)));
        s = Do(s, new(CombatAction.AddCondition, TargetId: A, Condition: new("brain", "neural-lock", "Fixture", Remaining: 4, Restrictions: ActionRestriction.Speech, Nature: ConditionNature.Neurological)));
        s = ResourceEngine.Apply(s, Guid.NewGuid(), A, new(ResourceAction.Health, Health: new(HealthAction.BeginTrwanie, Origin: "Fixture"), Reason: "Fixture")).Value!;
        Assert.True(CombatEngine.Validate(s, new(CombatAction.Stance, ActorId: A)).IsSuccess);
        var action = CombatActionRules.PrepareTurnAction(s, s.Revision, Encounter(s).Id, A, CombatCost.Main, requiresSpeech: true);
        Assert.Equal("combat_action_impossible", action.Error);
        s = EndRound(s); s = EndRound(s);
        Assert.Equal(20, s.Timeline!.Seconds); Assert.Equal(600, Character(s, A).CurrentHp);
        Assert.Equal(100, Character(s, A).Resources!.Health!.Trwanie!.Impacts.Sum(i => i.Components.Sum(c => c.Amount)));
        Assert.DoesNotContain(CombatValidation.Participant(Encounter(s), A).Conditions!, c => c.Id == "bleed");
        s = ResourceEngine.Apply(s, Guid.NewGuid(), A, new(ResourceAction.Health, Health: new(HealthAction.EndTrwanie, Origin: "Fixture"), Reason: "Fixture")).Value!;
        Assert.Equal(500, Character(s, A).CurrentHp); Assert.Contains(CombatValidation.Participant(Encounter(s), A).Conditions!, c => c.Id == "brain");
        Assert.False(CombatEngine.Validate(s, new(CombatAction.Stance, ActorId: A)).IsSuccess);
    }

    [Fact]
    public void FrozenEchoDiscardsRecoveryButKeepsCriticalControlAndCrimsonState()
    {
        var sheet = TrwanieTests.Wounded(); sheet = sheet with { Resources = sheet.Resources! with { Policies = [new("echo", "Fixture", "test", EnergyCategory.Conventional, 10, EcoEligible: true, Source: "Fixture")] } };
        var s = Setup(a: sheet, pa: Profile(A, Attack(damage: 10) with { EchoEligible = true, EnergyPolicyIds = ["echo"] }));
        s = ResourceEngine.Apply(s, Guid.NewGuid(), A, new(ResourceAction.Health, Health: new(HealthAction.BeginTrwanie, Origin: "Fixture"), Reason: "Fixture")).Value!;
        s = Do(s, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
        s = Do(s, new(CombatAction.React, ActorId: B, AuthorizeFirstEcho: true, PhysicalRolls: [new(20, 20)]));
        var evt = Assert.Single(Encounter(s).Events!, e => e.Kind == "attack"); Assert.True(evt.Echo); Assert.True(evt.Critical);
        Assert.Equal(600, Character(s, A).CurrentHp); Assert.Empty(Encounter(s).Recoveries ?? []);
        Assert.Equal(3, CombatValidation.Participant(Encounter(s), A).CrimsonRounds); Assert.True(Character(s, A).Secrets.Access!.FirstEcho);
    }
}
