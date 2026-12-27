using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.ArenaExecutionTests;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

public sealed partial class CombatTalentsTests
{
    private static string? NoRoute(CampaignState s, ArenaChange c) => ArenaRules.Plan(s, c, Application.ArenaProjection.Scene(s, A), Application.ArenaProjection.NavigationKnowledge(s, A)).Error;
    private static CampaignState Hold(CampaignState s, Guid id, TurnState? turn = null) => s with { Encounters = [Encounter(s) with { Turn = (turn ?? Encounter(s).Turn!) with { CharacterId = id } }] };
    private static readonly CombatAttack Shot = new("shot", "Tiro", "fixture", V, AttributeKind.Precision, [], [new(DamageType.Physical, 40)], ReachMetres: 30, Melee: false, KnownToController: true);

    [Fact]
    public void AJumpCrossesWhatTheGroundDoesNot()
    {
        // Poço de dano e terreno pesado no caminho, sem tocar em nada até a chegada.
        var pit = new SpatialEntity("pit", "Fosso", new(2, 5), new(.4m, 12, 1), false, false, false, TerrainMultiplier: 4, Source: "fixture", Public: true, Trigger: new("burn", "fixture", Damage: [new(DamageType.Physical, 10)]));
        var s = SetupArena([pit]); var jump = new ArenaChange(ArenaAction.Jump, ActorId: A, Destination: new(3, 5)); var reach = MovementTalents.JumpReach(s, Encounter(s), A);
        Assert.Equal((3 + CombatMath.Mod(s.Characters[0].Sheet!, AttributeKind.Strength)) / 2, reach); Assert.Equal("jump_too_far", NoRoute(s, jump with { Destination = new(1 + reach + .5m, 5) }));
        var over = Execute(s, jump with { Destination = new(1 + reach, 5) }); Assert.Equal(1 + reach, P(over, A).Profile.Position.X); Assert.Equal(reach, Encounter(over).Turn!.MovementSpent); Assert.Equal(Hp(s, A), Hp(over, A));
        // Quem já correu 3 m salta o dobro; o talento soma metade.
        var ran = s with { Encounters = [Encounter(s) with { Turn = Encounter(s).Turn! with { MovementSpent = 3 } }] }; Assert.Equal(reach * 2, MovementTalents.JumpReach(ran, Encounter(ran), A));
        Assert.Equal(reach * 3, MovementTalents.JumpReach(Learn(ran, A, Talent(TalentEffectKind.JumpReach, .5m)), Encounter(ran), A));
        // Parede continua sendo parede, e cair no perigo conta.
        Assert.Equal("spatial_no_route", NoRoute(SetupArena([pit with { BlocksMovement = true, Trigger = null }]), jump with { Destination = new(1 + reach, 5) }));
        Assert.True(Hp(Execute(s, jump with { Destination = new(2, 5) }), A) < Hp(s, A)); Assert.Equal("spatial_action_unavailable", NoRoute(Feel(s, A, "prone"), jump with { Destination = new(2, 5) }));
    }

    [Fact]
    public void ANarrowPassageIsRolledOnceAndMayLeaveNoOpening()
    {
        var talent = Talent(TalentEffectKind.NarrowPassage); var fresh = SetupArena(b: Profile(B, x: 2) with { Position = new(2, 5) }); var pass = new ArenaChange(ArenaAction.Pass, ActorId: A, TargetId: B, Destination: new(5, 5));
        Assert.Equal("talent_use_unavailable", NoRoute(fresh, pass)); var s = Learn(fresh, A, talent); Assert.Equal("spatial_action_unavailable", NoRoute(s, pass with { Destination = new(1, 8) }));
        CampaignState Skilled(CampaignState x, Guid id, string skill) => x with { Characters = [.. x.Characters.Select(c => c.Id == id ? c with { Sheet = c.Sheet! with { Skills = [.. c.Sheet.Skills.Where(k => k.Id != skill), new(skill, 0, 50)] } } : c)] };
        var held = Execute(Skilled(s, B, "athletics"), pass); Assert.Equal(1.5m, P(held, A).Profile.Position.X, 3); Assert.Null(held.Arena!.Instance!.Trajectory); Assert.Equal("spatial_action_unavailable", NoRoute(held, pass));
        // Sem o segundo talento, sair do outro lado ainda abre oportunidade.
        var through = Execute(Skilled(s, A, "acrobatics"), pass); Assert.Equal(B, Encounter(through).Pending?.ReactorId);
        var clean = Execute(Skilled(Learn(fresh, A, talent, Talent(TalentEffectKind.SafePassage)), A, "acrobatics"), pass); Assert.Null(Encounter(clean).Pending); Assert.Equal(5, P(clean, A).Profile.Position.X);
    }

    [Fact]
    public void APursuitAddsMetresOnlyWhenItCloses()
    {
        var s = Learn(Scene(distance: 60, reach: 2), A, Talent(TalentEffectKind.PursuitMovement, 3)); var walk = CombatMovement.Remaining(s, Encounter(s)); var plain = new CombatChange(CombatAction.Move, EncounterId: Encounter(s).Id, ActorId: A, Destination: new(walk + 1));
        Assert.Equal("insufficient_movement", CombatEngine.Validate(s, plain).Error); s = Do(s, new(CombatAction.Dash, ActorId: A)); var dash = CombatMovement.Remaining(s, Encounter(s));
        Assert.Equal("insufficient_movement", CombatEngine.Validate(s, plain with { Destination = new(-dash - 1) }).Error); Assert.Equal("insufficient_movement", CombatEngine.Validate(s, plain with { Destination = new(dash + 3.5m) }).Error);
        var close = Do(s, plain with { Destination = new(dash + 2) }); Assert.Equal((2, 0), (Encounter(close).Turn!.TalentMovement, CombatMovement.Remaining(close, Encounter(close)))); Assert.Equal("insufficient_movement", CombatEngine.Validate(close, plain with { Destination = new(dash + 2.5m) }).Error);
    }

    [Fact]
    public void DancingToAnotherTargetLeavesTheFirstWithoutAnOpening()
    {
        var third = Guid.Parse("00000000-0000-4000-8000-0000000000d1"); var s = SetupArena(b: Profile(B, x: 3) with { Position = new(3, 5) });
        s = s with
        {
            Characters = [.. s.Characters, new(third, "C", "", "", "", true, null, Sheet: Sheet())],
            Encounters = [Encounter(s) with { Order = [.. Encounter(s).Order, third], Participants = [.. Encounter(s).Participants, new(Profile(third) with { Position = new(1, 8.5m) })] }],
            Arena = s.Arena! with { Instance = s.Arena.Instance! with { Profiles = [.. s.Arena.Instance.Profiles, new(third, SpatialTests.Body, [NavigationMode.Walk], "fixture", PublicPosition: true)] } }
        };
        s = Learn(s, A, Talent(TalentEffectKind.TargetDance, 2)); CampaignState After(CampaignState x) => x with { Encounters = [Encounter(x) with { Turn = Encounter(x).Turn! with { LastStrike = new("hit", null, B, true, "") } }] };
        var next = new ArenaChange(ArenaAction.MoveAndAttack, ActorId: A, TargetId: third, AttackId: "hit"); s = With(s, A, p => p with { Profile = p.Profile with { Attacks = [.. p.Profile.Attacks.Select(a => a with { ReachMetres = 2 })] } });
        Assert.Equal([B], MovementTalentsProbe(After(s), next)!); Assert.Null(MovementTalentsProbe(s, next)); Assert.Null(MovementTalentsProbe(After(Learn(s, A)), next));
    }
    private static Guid[]? MovementTalentsProbe(CampaignState s, ArenaChange c) => MovementTalents.Unthreatened(s, Encounter(s), Plan(s, c), null);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AWatchedRegionShootsWhoeverEntersAndMayStopThem(bool stops)
    {
        foreach (var arena in new[] { false, true })
        {
            var s = arena ? SetupArena() : Scene(distance: 9, reach: 2); s = With(s, A, p => p with { Profile = p.Profile with { Attacks = [Shot] } });
            s = Learn(s, A, stops ? [Talent(TalentEffectKind.Vigil), Talent(TalentEffectKind.VigilStops), Talent(TalentEffectKind.VigilBonus, uses: 1)] : [Talent(TalentEffectKind.Vigil)]); var y = arena ? 5 : 0; var watch = new CombatChange(CombatAction.Watch, EncounterId: Encounter(s).Id, ActorId: A, AttackId: "shot", Destination: new(4, y));
            Assert.Equal("combat_target_out_of_range", CombatEngine.Validate(s, watch with { Destination = new(40, y) }).Error); if (!stops) Assert.Equal("talent_bonus_action_unavailable", CombatEngine.Validate(s, watch with { AsBonus = true }).Error);
            s = Do(s, watch with { AsBonus = stops }); Assert.Equal(stops, Encounter(s).Turn!.MainAvailable); s = Hold(s, B, new(B));
            // Desengajar não protege de quem vigia.
            s = s with { Encounters = [Encounter(s) with { Turn = Encounter(s).Turn! with { Disengaging = true } }] };
            s = arena ? Execute(s, new(ArenaAction.Move, ActorId: B, Destination: new(5, 5))) : Do(s, new(CombatAction.Move, ActorId: B, Destination: new(5)));
            Assert.Equal((A, "shot"), (Encounter(s).Pending!.ReactorId, Assert.Single(Encounter(s).Pending!.EligibleAttackIds!)));
            var shot = Do(s, new(CombatAction.React, ActorId: A, AttackId: "shot", Defense: DefenseChoice.Opportunity, PhysicalRolls: [new(20, 19)])); Assert.Null(P(shot, A).Talents?.Vigil); Assert.True(Hp(shot, B) < Hp(s, B));
            if (stops) { Assert.Equal(0, CombatMovement.Remaining(shot, Encounter(shot))); Assert.InRange(P(shot, B).Profile.Position.X, 6.5m, 7.6m); Assert.Null(shot.Arena?.Instance?.Trajectory); }
            else if (!arena) Assert.Equal(5, P(shot, B).Profile.Position.X); else shot = Execute(shot, new(ArenaAction.Continue, ActorId: B));
            Assert.Equal(1, P(shot, A).ReactionsUsed);
        }
    }
}
