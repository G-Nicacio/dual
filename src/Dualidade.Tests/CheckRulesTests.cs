using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;
using static Dualidade.Tests.ArenaExecutionTests;
using static Dualidade.Tests.CombatEngineTests;

namespace Dualidade.Tests;

// Testes rolados pelo servidor, recarga por cena, percepção de Energy, esconder-se e golpe em objeto.
public sealed partial class CombatTalentsTests
{
    private static TalentDefinition Rested(TalentEffectKind kind, RechargeKind recharge, decimal? value = null) => Talent(kind, value, 1) with { RestRecharge = recharge };
    private static CampaignState Table(params TalentDefinition[] talents) => Learn(Setup(), A, talents);
    private static Result<CampaignState> Roll(CampaignState s, CheckChange c, bool gm = true, string seed = "aa") => CheckRules.Apply(s, Guid.NewGuid(), c, gm, seed);
    private static CheckRecord Last(CampaignState s) => s.Checks![^1];
    private static int Left(CampaignState s, TalentEffectKind kind) => Character(s, A).Talents.Single(t => t.DefinitionId == "fx-" + kind).RemainingUses!.Value;
    private static readonly CheckChange Look = new(CheckKind.Skill, A, "perception", Difficulty: 1000);

    [Theory]
    [InlineData(TalentEffectKind.InsightRetry, CheckKind.Skill, "investigation")]
    [InlineData(TalentEffectKind.InsightRetry, CheckKind.Skill, "insight")]
    [InlineData(TalentEffectKind.SocialRetry, CheckKind.Skill, "deception")]
    [InlineData(TalentEffectKind.MentalRetry, CheckKind.Mental, null)]
    [InlineData(TalentEffectKind.IncantationRetry, CheckKind.Incantation, null)]
    public void AFailedCheckIsRolledAgainOnceAndKeepsTheBest(TalentEffectKind kind, CheckKind check, string? skill)
    {
        var s = Table(Rested(kind, RechargeKind.Short)); var ask = new CheckChange(check, A, skill, Difficulty: 1000);
        var failed = Roll(s, ask).Value!; Assert.NotNull(Last(failed).Again); Assert.False(Last(failed).Passed); Assert.Equal(0, Left(failed, kind));
        var bonus = Last(failed).Total - Math.Max(Last(failed).Natural, Last(failed).Again!.Value); Assert.Equal(bonus, Last(Roll(s, ask with { Difficulty = 0 }).Value!) is var easy ? easy.Total - easy.Natural : 0);
        // Passou, ou já gastou: nada se repete. Sem o talento certo também não.
        Assert.Null(Last(Roll(s, ask with { Difficulty = 0 }).Value!).Again); Assert.Null(Last(Roll(failed, ask).Value!).Again); Assert.Null(Last(Roll(Table(), ask).Value!).Again);
        Assert.Null(Last(Roll(s, new(CheckKind.Skill, A, "athletics", Difficulty: 1000)).Value!).Again);
    }

    [Fact]
    public void ASceneEndsWithTheFightARestOrAnHour()
    {
        var s = Table(Rested(TalentEffectKind.InsightRetry, RechargeKind.Scene)); var spent = Roll(s, Look).Value!; int Uses(CampaignState x) => Left(x, TalentEffectKind.InsightRetry); Assert.Equal(0, Uses(spent));
        Assert.Equal(1, Uses(Do(spent, new(CombatAction.End, Reason: "Fixture"))));
        CampaignState Wait(CampaignState x, decimal seconds) { var r = ResourceTime.Apply(x with { Encounters = [] }, Guid.NewGuid(), new(ResourceAction.AdvanceTime, Seconds: seconds, Reason: "Fixture")); Assert.True(r.IsSuccess, r.Error); return r.Value!; }
        Assert.Equal(0, Uses(Wait(spent, 3599))); Assert.Equal(1, Uses(Wait(Wait(spent, 3599), 1)));
        // Quem recarrega no descanso curto não volta por fim de cena.
        var rest = Roll(Table(Rested(TalentEffectKind.InsightRetry, RechargeKind.Short)), Look).Value!; Assert.Equal(0, Uses(Wait(rest, 7200))); Assert.Equal(0, Uses(Do(rest, new(CombatAction.End, Reason: "Fixture"))));
    }

    [Fact]
    public void TheHourBelongsToTheSceneAndNotToEachUse()
    {
        var s = Table(Rested(TalentEffectKind.InsightRetry, RechargeKind.Scene), Rested(TalentEffectKind.SocialRetry, RechargeKind.Scene)) with { Encounters = [] };
        int[] Uses(CampaignState x) => [Left(x, TalentEffectKind.InsightRetry), Left(x, TalentEffectKind.SocialRetry)];
        CampaignState Wait(CampaignState x, decimal seconds) { var r = ResourceTime.Apply(x, Guid.NewGuid(), new(ResourceAction.AdvanceTime, Seconds: seconds, Reason: "Fixture")); Assert.True(r.IsSuccess, r.Error); return r.Value!; }
        var social = new CheckChange(CheckKind.Skill, A, "deception", Difficulty: 1000);
        // Um sai aos 10 minutos e o outro aos 59: os dois voltam juntos quando a cena faz uma hora.
        s = Roll(Wait(s, 600), Look).Value!; s = Roll(Wait(s, 2940), social).Value!; Assert.Equal([0, 0], Uses(s)); Assert.Equal([0, 0], Uses(Wait(s, 59))); s = Wait(s, 60); Assert.Equal([1, 1], Uses(s));
        // A cena seguinte começou na virada, e um salto longo cai no meio da cena certa.
        s = Roll(Wait(s, 3540), Look).Value!; Assert.Equal(0, Uses(s)[0]); s = Wait(s, 60); Assert.Equal(1, Uses(s)[0]); s = Roll(Wait(s, 3 * 3600 + 3000), Look).Value!; Assert.Equal(0, Uses(Wait(s, 599))[0]); Assert.Equal(1, Uses(Wait(s, 600))[0]);
    }

    [Fact]
    public void TheClockOfAFightEndsTheSceneAndTheEndOfTheFightStartsAnother()
    {
        var late = Table(Rested(TalentEffectKind.InsightRetry, RechargeKind.Scene)); late = late with { Timeline = late.Timeline! with { Seconds = 3590 } }; int Uses(CampaignState x) => Left(x, TalentEffectKind.InsightRetry);
        var spent = Roll(late, Look).Value!; Assert.Equal(0, Uses(spent)); var turned = Round(spent); if (Encounter(turned).RoundDue) turned = Do(turned, new(CombatAction.ContinueRound)); Assert.Equal(3600, turned.Timeline!.Seconds); Assert.Equal(1, Uses(turned));
        // Acabou a luta aos 3600: a nova cena vai até 7200, gaste quando gastar.
        var over = Do(Roll(turned, Look).Value!, new(CombatAction.End, Reason: "Fixture")); Assert.Equal((1, 3600m), (Uses(over), Character(over, A).SceneStartedAt));
        // Quem não tem talento por cena não ganha marca nenhuma na ficha.
        Assert.Null(Character(over, B).SceneStartedAt);
    }

    [Fact]
    public void ThePlayerRollsOpenlyAndTheMasterSetsTheRest()
    {
        var s = Table(); Assert.Equal("forbidden", Roll(s, Look, false).Error); Assert.Equal("forbidden", Roll(s, new(CheckKind.Mental, A, Difficulty: 10), false).Error); Assert.Equal("forbidden", Roll(s, new(CheckKind.Skill, A, "stealth", Secret: true), false).Error);
        // Dizer que a situação é a do implante dá bônus: quem confirma é o mestre.
        Assert.Equal("forbidden", Roll(s, new(CheckKind.Skill, A, "perception", Implants: true), false).Error); Assert.True(Roll(s, new(CheckKind.Skill, A, "perception", Implants: true)).IsSuccess);
        var open = Roll(s, new(CheckKind.Skill, A, "stealth"), false).Value!; Assert.Null(Last(open).Passed); Assert.InRange(Last(open).Natural, 1, 20);
        foreach (var bad in new CheckChange[] { new(CheckKind.Skill, A), new(CheckKind.Skill, A, "nope"), new(CheckKind.Mental, A), Look with { OpponentId = B, OpponentSkill = "stealth" }, Look with { Difficulty = -1 }, new(CheckKind.Skill, A, "stealth", OpponentId: B), new(CheckKind.Skill, A, "stealth", OpponentId: A, OpponentSkill: "perception") })
            Assert.Equal("invalid_check", Roll(s, bad).Error);
        var opposed = Last(Roll(s, new(CheckKind.Skill, A, "stealth", OpponentId: B, OpponentSkill: "perception")).Value!); Assert.Equal(opposed.Total > opposed.Difficulty, opposed.Passed);
        // O histórico não cresce sem limite.
        for (var i = 0; i < CheckRules.Kept + 5; i++) s = Roll(s, new(CheckKind.Skill, A, "stealth")).Value!; Assert.Equal(CheckRules.Kept, s.Checks!.Length);
    }

    [Fact]
    public void ThePlayerSeesOwnChecksWithoutDifficultyOrSecrets()
    {
        var s = SetupArena(); s = Roll(s, Look).Value!; s = Roll(s, Look with { Secret = true }).Value!; s = Roll(s, new(CheckKind.Skill, B, "stealth", Difficulty: 5)).Value!;
        Assert.Equal(3, AccessPolicy.Project(s, A)!.Checks!.Length); var mine = Assert.Single(AccessPolicy.Project(s, B)!.Checks!); Assert.Equal((A, (decimal?)null, false), (mine.CharacterId, mine.Difficulty, mine.Secret)); Assert.False(mine.Passed);
        Assert.Null(AccessPolicy.Project(SetupArena(), B)!.Checks);
    }

    [Fact]
    public void ANegotiatorReadsWhatTheMasterWrote()
    {
        var ask = new CheckChange(CheckKind.Motivations, A, OpponentId: B); Assert.Equal("talent_use_unavailable", Roll(Table(), ask, false).Error); var s = Table(Talent(TalentEffectKind.MotiveReading)); Assert.Equal("motivations_not_written", Roll(s, ask, false).Error);
        s = s with { Characters = [.. s.Characters.Select(c => c.Id == B ? c with { Sheet = c.Sheet! with { Secrets = c.Sheet.Secrets with { Motivations = "Proteger a oficina" } } } : c)] };
        Assert.Equal("Proteger a oficina", Last(Roll(s, ask, false).Value!).Found);
    }

    [Fact]
    public void EnergyIsSensedNearbyAndWithinTwoLevels()
    {
        var wall = new SpatialEntity("wall", "Muro", new(5, 6), new(1, 12, 8), Source: "fixture", Public: true); var s = SetupArena([wall]);
        CampaignState At(CampaignState x, int level) => x with { Characters = [.. x.Characters.Select(c => c.Id == B ? c with { Sheet = Sheet(level: level) } : c)] };
        bool Feels(CampaignState x) => EnergySense.Reaches(x, Encounter(x), A, B); Assert.True(Feels(At(s, 3))); Assert.False(Feels(At(s, 4))); Assert.True(Feels(Learn(At(s, 4), A, Talent(TalentEffectKind.SenseBand, 1))));
        Assert.False(Feels(With(s, B, p => p with { Profile = p.Profile with { Position = new(60, 5) } })));
        // Presença sem nome para quem não a conhece; com a assinatura memorizada, o nome aparece.
        s = s with { Members = [new(Guid.Empty, CampaignRole.GameMaster), new(A, CampaignRole.Player)], Access = [new(A, A, true)], Arena = s.Arena! with { Instance = s.Arena.Instance! with { Profiles = [.. s.Arena.Instance.Profiles.Select(p => p with { PublicPosition = false })] } } };
        var seen = Assert.Single(CombatProjection.Project(s, A)[0].Sensed!); Assert.Null(seen.Name); Assert.DoesNotContain(CombatProjection.Project(s, A)[0].Participants, p => p.CharacterId == B);
        s = Learn(s, A, Talent(TalentEffectKind.SignatureMemory)); s = s with { Characters = [.. s.Characters.Select(c => c.Id == A ? c with { Sheet = c.Sheet! with { Signatures = [B] } } : c)] }; Assert.Equal("B", CombatProjection.Project(s, A)[0].Sensed![0].Name);
    }

    [Fact]
    public void AnalysisCostsTheMainActionUnlessTheTalentPaysForIt()
    {
        var s = Learn(Setup(), A, Rested(TalentEffectKind.FreeAnalysis, RechargeKind.Short), Talent(TalentEffectKind.SignatureMemory)); var read = new CombatChange(CombatAction.Analyze, EncounterId: Encounter(s).Id, ActorId: A, TargetId: B);
        var free = Do(s, read with { UseTalent = true, PhysicalRolls = [new(20, 20)] }); Assert.True(Encounter(free).Turn!.MainAvailable); Assert.Equal([B], Character(free, A).Signatures!); Assert.Contains("mesmo nível", Encounter(free).Events![^1].Message);
        Assert.Equal("talent_use_unavailable", CombatEngine.Validate(free, read with { UseTalent = true }).Error); var paid = Do(free, read); Assert.False(Encounter(paid).Turn!.MainAvailable);
        var poor = Do(s, read with { PhysicalRolls = [new(20, 1)] }); Assert.Null(Character(poor, A).Signatures); Assert.Equal("energy_not_detected", CombatEngine.Validate(s, read with { TargetId = A }).Error);
    }

    [Fact]
    public void HidingTakesCoverAndAShotRevealsUnlessItWasAimedByTheGhost()
    {
        var low = new SpatialEntity("low", "Mureta", new(5, 6), new(1, 12, 1), true, false, false, CoverBonus: 5, Source: "fixture", Public: true); var hide = new CombatChange(CombatAction.Hide, ActorId: A);
        Assert.Equal("hide_requires_cover", CombatEngine.Validate(SetupArena(), hide with { EncounterId = Encounter(SetupArena()).Id }).Error); var s = SetupArena([low]) with { Members = [new(Guid.Empty, CampaignRole.GameMaster), new(B, CampaignRole.Player)], Access = [new(B, B, true)] };
        bool Seen(CampaignState x) => PerceptionService.Scene(x, Encounter(x), false, [A, B], [B]).Tokens.Any(t => t.CharacterId == A); Assert.True(Seen(s));
        Assert.True(Seen(Do(s, hide with { PhysicalRolls = [new(20, 1)] }))); var gone = Do(s, hide with { PhysicalRolls = [new(20, 20)] }); Assert.False(Seen(gone)); Assert.Equal("already_hidden", CombatEngine.Validate(gone, hide with { EncounterId = Encounter(gone).Id }).Error);
        // Saiu do abrigo: quem olha volta a ver.
        Assert.True(Seen(With(gone, A, p => p with { Profile = p.Profile with { Position = new(8, 5) } })));
        Assert.True(EnergySenseProbe(gone, true, true)); Assert.True(EnergySenseProbe(Learn(gone, A, Talent(TalentEffectKind.HiddenShot)), false, true)); Assert.True(EnergySenseProbe(Learn(gone, A, Talent(TalentEffectKind.HiddenShot)), true, false));
        Assert.False(EnergySenseProbe(Learn(gone, A, Talent(TalentEffectKind.HiddenShot)), true, true));
    }
    private static bool EnergySenseProbe(CampaignState s, bool aimed, bool hit) { var session = new CombatSession(s, Encounter(s), Guid.NewGuid(), null); EnergySense.Attacked(session, A, aimed, hit, B); return !EnergySense.Hidden(session.Encounter, A); }

    [Fact]
    public void AnObjectHoldsWhatItsMaterialHoldsAndThenBreaks()
    {
        var door = new SpatialEntity("door", "Porta", new(2.5m, 5), new(.2m, 1, 2), Source: "fixture", Public: true, Properties: ["material:madeira"]); var s = SetupArena([door]);
        SpatialEntity Door(CampaignState x) => PerceptionService.Entities(x.Arena!.Instance!).Single(e => e.Id == "door"); Assert.Equal(60, Door(s).Integrity);
        s = With(s, A, p => p with { Profile = p.Profile with { Attacks = [Attack() with { ReachMetres = 3 }, Attack("paid") with { ReachMetres = 3, EnergyPolicyIds = ["x"] }] } }); var strike = new CombatChange(CombatAction.StrikeObject, EncounterId: Encounter(s).Id, ActorId: A, AttackId: "hit", ObjectId: "door");
        var once = Do(s, strike with { PhysicalRolls = [new(20, 20)] }); Assert.Equal(20, Door(once).Integrity); Assert.False(Encounter(once).Turn!.MainAvailable); Assert.Equal(60, Door(Do(s, strike with { PhysicalRolls = [new(20, 1)] })).Integrity);
        // O talento dobra pela metade a mais: 40 vira 60, e o que não tem integridade deixa de barrar.
        var broken = Do(Learn(s, A, Talent(TalentEffectKind.StructureDamage, .5m)), strike with { PhysicalRolls = [new(20, 20)] }); Assert.False(SpatialService.Enabled(Door(broken))); Assert.True(broken.Arena!.Instance!.GeometryRevision > s.Arena!.Instance!.GeometryRevision);
        Assert.Equal("object_unavailable", CombatEngine.Validate(broken, strike).Error); Assert.Equal("combat_attack_unavailable", CombatEngine.Validate(s, strike with { AttackId = "paid" }).Error); Assert.Equal("object_unavailable", CombatEngine.Validate(s, strike with { ObjectId = "wall" }).Error);
        Assert.Equal("combat_target_out_of_range", CombatEngine.Validate(With(s, A, p => p with { Profile = p.Profile with { Attacks = [Attack() with { ReachMetres = .5m }] } }), strike).Error);
    }

    [Fact]
    public void TheMasterAuthorizesEveryTalentAtOnce()
    {
        var known = new[] { Talent(TalentEffectKind.InsightRetry, null, 1) with { RestRecharge = RechargeKind.Scene }, Talent(TalentEffectKind.SenseBand, 1), Talent(TalentEffectKind.StructureDamage, .5m) with { Verified = false } }; var s = Setup() with { TalentCatalog = known, TalentExecutorAuthorizations = [] };
        var all = TalentExecutorRules.AuthorizeAll(s, A, "Fixture"); Assert.Equal([true, true, false], known.Select(t => TalentExecutorRules.Authorized(all, t))); Assert.Equal(all.TalentExecutorAuthorizations, TalentExecutorRules.AuthorizeAll(all, A, "Fixture").TalentExecutorAuthorizations);
    }
}
