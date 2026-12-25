using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.CombatEngineTests;
namespace Dualidade.Tests;

public sealed partial class RacialArsenalTests
{
    public static readonly Guid PriorityFirst = Guid.Parse("00000000-0000-4000-8000-000000000099"), PriorityLast = Guid.Parse("00000000-0000-4000-8000-000000000001");
    public static CampaignState PriorityFixture()
    {
        var state = Both(Ready()); var e = Encounter(state); var b = e.Participants.Single(p => p.Profile.CharacterId == B);
        state = state with
        {
            Characters = [.. state.Characters, state.Characters.Single(c => c.Id == B) with { Id = PriorityFirst, Name = "Primeiro reservado", CampaignVisible = false }, state.Characters.Single(c => c.Id == B) with { Id = PriorityLast, Name = "Último reservado", CampaignVisible = false }],
            Encounters = [e with {Order=[PriorityFirst,B,PriorityLast,A],Participants=[..e.Participants.Select(p=>p with {Profile=p.Profile with {Team=p.Profile.CharacterId==A?"red":"blue",Attacks=[Attack(damage:1000,bonus:100)]},Initiative=p.Profile.CharacterId==A?5:19}),
                b with {Profile=b.Profile with {CharacterId=PriorityFirst,Team="blue",Position=new(1,1)},Initiative=24},b with {Profile=b.Profile with {CharacterId=PriorityLast,Team="blue",Position=new(1,-1)},Initiative=12}]}]
        };
        return Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit"));
    }
    private static CampaignState Fortress(CampaignState state, Guid target, decimal capacity) => RacialCapabilityRules.Store(state, target, [new("fort", Pin(RacialCapabilityKind.Bastion), RacialCapabilityKind.Bastion, 0, null, 5, "Fixture", Integrity: capacity, MaximumIntegrity: capacity, ProtectedId: target)]);
    [Fact]
    public void Hf1ConventionalThenFortressThenPersonalMitigationsMatches180()
    {
        var state = Fortress(Ready(), A, 400); var e = Encounter(state) with { Pending = new(new("impact", B, A), A, "attack", RacialResponse: new(RacialCapabilityKind.Bastion, A, Pin(RacialCapabilityKind.Bastion), Absorption: 200)) };
        var s = new CombatSession(state, e, Guid.NewGuid(), null);
        var damage = BastionImpactRules.Resolve(s, A, [new(DamageType.Physical, 1000)], [], [new("armor", "Fixture", FlatReduction: 100), new("hart", "Fixture", .4m)], 1000, impactId: "impact");
        Assert.True(damage.IsSuccess, damage.Error); Assert.Equal(180, damage.Value!.Final); Assert.Empty(Character(s.State, A).Resources!.Arsenal!.Active);
        Assert.Equal(0, s.Encounter.Pending!.RacialResponse!.Absorption);
    }
    [Fact]
    public void Hf1CommittedConventionalOverFortressResolvesAndPreservesRemainingCapacity()
    {
        var state = Both(Ready()); state = Do(state, Use(RacialCapabilityKind.Bastion, new(Pin(RacialCapabilityKind.Bastion), Fortress: true)));
        state = Do(state, new(CombatAction.EndTurn, ActorId: A)); var e = Encounter(state);
        state = state with { Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == B ? p with { Profile = p.Profile with { Attacks = [Attack(damage: 1000, bonus: 100)] } } : p).ToArray() }] };
        state = Do(state, new(CombatAction.Attack, ActorId: B, TargetId: A, AttackId: "hit")); var hp = Character(state, A).CurrentHp;
        state = Do(state, Use(RacialCapabilityKind.Bastion)); var energy = Character(state, A).CurrentEnergy;
        state = Do(state, new(CombatAction.React, ActorId: A, PhysicalRolls: [new(20, 10)]));
        Assert.Null(Encounter(state).Pending); Assert.Equal(hp, Character(state, A).CurrentHp); Assert.Equal(energy, Character(state, A).CurrentEnergy);
        Assert.Equal(200, Assert.Single(Character(state, A).Resources!.Arsenal!.Active).Integrity);
    }
    [Fact]
    public void Hf1CompositeAbsorptionConservesEachLayerAndExcludesResidualAndBypass()
    {
        DamageComponent[] input = [new(DamageType.Physical, 600), new(DamageType.Cursed, 400), new(DamageType.Other, 100, Direct: false), new(DamageType.Primordial, 50, BypassesBarriers: true)];
        var reduced = BastionImpactRules.Reduce(input, 500);
        Assert.Equal(300, reduced[0].Amount); Assert.Equal(200, reduced[1].Amount); Assert.Equal(100, reduced[2].Amount); Assert.Equal(50, reduced[3].Amount);
        Assert.Equal(input.Sum(c => c.Amount), reduced.Sum(c => c.Amount) + 500);
        var next = BastionImpactRules.Reduce(reduced, 100); Assert.Equal(240, next[0].Amount); Assert.Equal(160, next[1].Amount);
        Assert.Equal(150, next.Where(c => !BastionImpactRules.Eligible(c)).Sum(c => c.Amount));
        Assert.Equal(2, BastionImpactRules.Reduce([new(DamageType.Physical, 1), new(DamageType.Cursed, 1), new(DamageType.Radiant, 1)], 1).Sum(c => c.Amount));
    }
    [Fact]
    public void Hf1HollenschreiConsumesFortressThroughTheSharedImpactBoundary()
    {
        var state = Both(Ready()); var b = Character(state, B); state = state with { Characters = state.Characters.Select(c => c.Id == B ? c with { Sheet = b with { RacialIdentity = new(RacialOrigin.PureDemon, RacialEnergyNature.Demonic, null, "Fixture") } } : c).ToList() };
        state = Fortress(state, A, 100); state = Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit")); var hp = Character(state, A).CurrentHp;
        state = Do(state, Use(RacialCapabilityKind.Hollenschrei, actor: B) with { PhysicalRolls = [new(6, 1), new(6, 1), new(6, 1), new(6, 1), new(6, 1), new(20, 1)] });
        Assert.Equal(hp, Character(state, A).CurrentHp); Assert.Equal(95, Assert.Single(Character(state, A).Resources!.Arsenal!.Active).Integrity);
    }
    [Theory]
    [InlineData(2.8, 1, false)]
    [InlineData(2.8, 20, true)]
    [InlineData(1, 1, false)]
    public void Hf1KlatkaAlwaysLeavesACompleteBodyInsideOrOutside(double x, int face, bool passes)
    {
        var state = KlatkaDefinition(Ready(map: true)); var e = Encounter(state);
        state = state with { Characters = state.Characters.Select(c => c.Id == B ? c with { Sheet = c.Sheet! with { Skills = [new("reflexes", passes ? 50 : 0)] } } : c).ToList(), Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == B ? p with { Profile = p.Profile with { Position = new((decimal)x) } } : p).ToArray() }] };
        state = Do(state, Use(RacialCapabilityKind.Klatka, new(Pin(RacialCapabilityKind.Klatka), Destination: new(0))) with { PhysicalRolls = [new(20, face)] });
        var hp = Character(state, B).CurrentHp; var cursor = Encounter(state).RandomCursor;
        state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
        state = Do(state, new(CombatAction.React, ActorId: B)); Assert.Null(Encounter(state).Pending);
        var body = state.Arena!.Instance!.Profiles.Single(p => p.CharacterId == B).Body; var position = Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).Profile.Position;
        Assert.Equal(!passes, SpatialService.Within(SpatialService.Box(new(0), new(6, 6, 6)), SpatialService.Box(position, body), .00001m));
        Assert.Equal(hp, Character(state, B).CurrentHp); Assert.Equal(cursor, Encounter(state).RandomCursor); Assert.Equal(0, Encounter(state).Participants.Single(p => p.Profile.CharacterId == B).ReactionsUsed);
    }
    [Fact]
    public void Hf1OversizedKlatkaVictimKeepsOneRollAndPersistentArbitration()
    {
        var state = KlatkaDefinition(Ready(map: true)); var e = Encounter(state); var map = state.Arena!.Instance!;
        state = state with { Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == B ? p with { Profile = p.Profile with { Position = new(3) } } : p).ToArray() }], Arena = state.Arena with { Instance = map with { Profiles = map.Profiles.Select(p => p.CharacterId == B ? p with { Body = new(7, 1, 2) } : p).ToArray() } } };
        state = Do(state, Use(RacialCapabilityKind.Klatka, new(Pin(RacialCapabilityKind.Klatka), Destination: new(0))) with { PhysicalRolls = [new(20, 1)] });
        var cursor = Encounter(state).RandomCursor; var hp = Character(state, B).CurrentHp;
        state = Do(state, new(CombatAction.React, ActorId: B)); state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
        Assert.NotNull(Encounter(state).Pending); Assert.Null(RacialFormationRules.Suggest(state, Encounter(state), Encounter(state).Pending!.Formation!, Encounter(state).Pending!.Formation!.Victims[0]));
        state = Do(state, new(CombatAction.React, ActorId: B)); Assert.Equal(cursor, Encounter(state).RandomCursor); Assert.Equal(hp, Character(state, B).CurrentHp);
    }
    [Fact]
    public void Hf1PriorityUsesInitiativeInsteadOfUuidAndDefersPaymentUntilValidCommitment()
    {
        var state = PriorityFixture(); Assert.Equal(PriorityFirst, Encounter(state).Pending!.ReactorId);
        var stable = JsonSerializer.Serialize(state); Assert.False(CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.React, ActorId: PriorityLast)).IsSuccess); Assert.Equal(stable, JsonSerializer.Serialize(state));
        state = Do(state, new(CombatAction.React, ActorId: PriorityFirst)); Assert.Equal(B, Encounter(state).Pending!.ReactorId);
        state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
        state = Do(state, new(CombatAction.React, ActorId: B)); Assert.Equal(PriorityLast, Encounter(state).Pending!.ReactorId);
        var hp = Character(state, B).CurrentHp;
        state = Do(state, new(CombatAction.React, ActorId: PriorityLast, PhysicalRolls: [new(20, 10)])); Assert.Null(Encounter(state).Pending);
        Assert.Equal(hp - 1000, Character(state, B).CurrentHp);
        Assert.All(new[] { PriorityFirst, PriorityLast }, id => { Assert.Equal(9000, Character(state, id).CurrentEnergy); Assert.Equal(0, Encounter(state).Participants.Single(p => p.Profile.CharacterId == id).ReactionsUsed); });
    }
    [Fact]
    public void Hf1FourMetreFallDoesNotAddProneAndPreservesIndependentProne()
    {
        foreach (var already in new[] { false, true })
        {
            var state = Ready(map: true); var e = Encounter(state);
            state = state with { Encounters = [e with { Participants = e.Participants.Select(p => p.Profile.CharacterId == A ? p with { Anatomy = [new("wings", "Asas", false)], Conditions = already ? [CombatSession.BuiltIn("prone")] : [], Profile = p.Profile with { Position = new(0, 0, 4) } } : p).ToArray() }] };
            var hp = Character(state, A).CurrentHp; var amount = Numbers.Floor(SheetRules.HpMaximum(Character(state, A)) * .01m);
            state = Do(state, new(CombatAction.EndTurn, ActorId: A)); Assert.Equal(hp - amount, Character(state, A).CurrentHp);
            Assert.Equal(already, Encounter(state).Participants.Single(p => p.Profile.CharacterId == A).Conditions!.Any(c => c.DefinitionId == "prone"));
        }
        Assert.Equal(10, RacialFallRules.Damage(4, 1000));
    }
    [Fact]
    public void ScoreCreditsTheBarrierToWhoRaisedItAndTheRestToTheTarget()
    {
        // B sustenta a fortaleza que protege A.
        var state = RacialCapabilityRules.Store(CombatScoreTests.Scored(Both(Ready())), B, [new("fort", Pin(RacialCapabilityKind.Bastion), RacialCapabilityKind.Bastion, 0, null, 5, "Fixture", Integrity: 400, MaximumIntegrity: 400, ProtectedId: A)]);
        var s = new CombatSession(state, Encounter(state), Guid.NewGuid(), null);
        var damage = BastionImpactRules.Resolve(s, A, [new(DamageType.Physical, 1000)], [], [new("armor", "Fixture", .25m)], 1000, impactId: "impact").Value!;
        CombatAttackResolution.ApplyDamage(s, A, damage, "impact", source: new(CharacterId: B)); var done = s.Finish();
        var score = Encounter(CombatScoreRules.Commit(state, done)).Score!;
        Assert.Equal([(B, 400m, PreventionKind.Barrier), (A, 150m, PreventionKind.Mitigation)],
            score.Lines.Where(l => l.Category == ScoreCategory.Prevention).Select(l => (l.AuthorId!.Value, l.Amount, l.Stage!.Value)));
        Assert.Equal(450, score.Lines.Where(l => l.Category == ScoreCategory.Damage).Sum(l => l.Amount + l.Overkill));
        CombatScoreTests.Closes(state, done, score, A);
    }
}
