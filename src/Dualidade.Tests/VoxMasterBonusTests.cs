using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class VoxMasterBonusTests
{
    private static readonly Guid A = CombatEngineTests.A, B = CombatEngineTests.B;
    private static ManifestationDefinition Definition(int grade = 3) => new("fixture-master-vox", "v1", "Fixture Vox", "Fixture", "Fixture",
        ManifestationCategory.Vox, new(EntityKind.Character), new([], MasteryId: "vox", Eligible: true),
        new(ActivationKind.Active, ActionCost: "main", Recitation: "Fixture"), new(), new(), [], "Fixture", true,
        Visibility: AssetVisibility.Campaign, VoxGrade: grade);
    private static CampaignState Fixture(ManifestationDefinition d, int rank = 5, decimal energy = 1000, bool known = true,
        bool combat = true, bool used = false)
    {
        var sheet = CombatEngineTests.Sheet() with
        {
            CurrentEnergy = energy,
            Masteries = [new("vox", rank, 0)],
            RacialIdentity = new(RacialOrigin.Human, RacialEnergyNature.Human, null, "fixture"),
            VoxKnowledge = new(known ? [new(d.Id, d.Version)] : []),
            VoxMasterBonusUsed = used
        };
        var state = new CampaignState(Guid.NewGuid(), "Fixture", 7, [],
            [new(A, "A", "", "", "", true, null, Sheet: sheet), new(B, "B", "", "", "", true, null, Sheet: CombatEngineTests.Sheet())],
            [], [], [], [], [], [], [], Timeline: new());
        state = Apply(state, new(AssetAction.ImportCatalog, Reason: "Fixture", Catalog: new(Manifestations: [d])));
        if (!combat) return Apply(state, new(AssetAction.StartScope, Id: "scope", Reason: "Fixture"));
        var created = CombatEngine.Apply(state, Guid.NewGuid(), new(CombatAction.Create, Name: "Duelo", Reason: "Fixture",
            Profiles: [CombatEngineTests.Profile(A), CombatEngineTests.Profile(B, x: 1)]), "fixture-seed");
        Assert.True(created.IsSuccess, created.Error);
        return CombatEngineTests.Do(created.Value!, new(CombatAction.Start, PhysicalRolls: [new(20, 20), new(20, 1)]));
    }
    private static CampaignState Apply(CampaignState state, AssetChange change)
    {
        var result = AssetEngine.Apply(state, Guid.NewGuid(), change);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value!;
    }
    private static SheetState Sheet(CampaignState s) => CombatEngineTests.Character(s, A);
    private static TurnState Turn(CampaignState s) => CombatEngineTests.Encounter(s).Turn!;
    private static AssetChange Cast(CampaignState s, ManifestationDefinition d, string id = "cast") => new(AssetAction.CastKnownVox,
        Id: id, Reason: "Fixture", CharacterId: A, DefinitionId: d.Id, DefinitionVersion: d.Version, Targets: [B],
        ScopeId: s.Assets!.Scopes!.Single(p => p.End is null).Id, VoxUseMasterBonus: true);
    private static void Reject(CampaignState s, AssetChange c, string error)
    {
        var json = JsonSerializer.Serialize(s);
        var r = AssetEngine.Apply(s, Guid.NewGuid(), c);
        Assert.Equal(error, r.Error); Assert.Null(r.Value); Assert.Equal(json, JsonSerializer.Serialize(s));
    }
    private static CampaignState NextRound(CampaignState s) => CombatEngineTests.Do(
        CombatEngineTests.Do(s, new(CombatAction.EndTurn, ActorId: A)), new(CombatAction.EndTurn, ActorId: B));

    [Fact]
    public void MasterKnownCastUsesBonusAndEnergyOnceAcrossRounds()
    {
        var d = Definition(); var state = Fixture(d);
        var next = Apply(state, Cast(state, d));
        Assert.True(Turn(next).MainAvailable); Assert.False(Turn(next).BonusAvailable);
        Assert.True(Sheet(next).VoxMasterBonusUsed); Assert.False(Sheet(state).VoxMasterBonusUsed);
        Assert.Equal(720m, Sheet(next).CurrentEnergy);
        Assert.Equal(false, VoxLearningRules.Project(Sheet(next))!.MasterBonusAvailable);
        next = NextRound(next);
        Assert.True(Turn(next).BonusAvailable);
        Reject(next, Cast(next, d, "second"), "vox_master_bonus_unavailable");
        next = Apply(next, Cast(next, d, "normal") with { VoxUseMasterBonus = false });
        Assert.False(Turn(next).MainAvailable); Assert.True(Turn(next).BonusAvailable);
    }

    [Theory]
    [InlineData(4, 3)]
    [InlineData(5, 4)]
    public void RequiresMasterAndGradeAtMostThree(int rank, int grade)
    {
        var d = Definition(grade); var state = Fixture(d, rank);
        Reject(state, Cast(state, d), "vox_master_bonus_unavailable");
    }

    [Fact]
    public void UnknownPoorAndOutOfCombatCannotSpendMasterBonus()
    {
        var d = Definition(); var state = Fixture(d, known: false);
        Reject(state, Cast(state, d), "vox_recitation_required");
        state = Fixture(d, energy: 1);
        Reject(state, Cast(state, d), "insufficient_energy");
        Assert.True(Turn(state).BonusAvailable); Assert.False(Sheet(state).VoxMasterBonusUsed);
        state = Fixture(d, combat: false);
        Reject(state, Cast(state, d), "vox_master_bonus_requires_encounter");
    }

    [Fact]
    public void UnknownRecitationCommitsBonusEachRoundAndOnlyPaysOnCompletion()
    {
        var d = Definition(); var state = Fixture(d, known: false);
        state = Apply(state, Cast(state, d, "recitation") with { Action = AssetAction.BeginVoxRecitation });
        Assert.True(Turn(state).MainAvailable); Assert.False(Turn(state).BonusAvailable);
        Assert.True(Sheet(state).VoxMasterBonusUsed); Assert.Equal(1000m, Sheet(state).CurrentEnergy);
        state = NextRound(state);
        Assert.True(Turn(state).MainAvailable); Assert.False(Turn(state).BonusAvailable);
        Assert.Equal(2, Assert.Single(state.Assets!.Recitations!).CommittedActions);
        state = Apply(state, new(AssetAction.ResolveVoxRecitation, Id: "recitation", CharacterId: A, Reason: "Fixture", Amount: 15, ManualAcknowledgement: true));
        Assert.Equal(720m, Sheet(state).CurrentEnergy); Assert.Empty(state.Assets!.Recitations!);
        var trace = Assert.Single(state.Assets.Instances!).Recitation!;
        Assert.True(trace.UseMasterBonus); Assert.False(trace.Amplified);
        Assert.True(Turn(state).MainAvailable); Assert.False(Turn(state).BonusAvailable);
    }

    [Fact]
    public void CannotCombineActionModesOrRefundCancelledAttempt()
    {
        var d = Definition(); var state = Fixture(d);
        var begin = Cast(state, d, "recitation") with { Action = AssetAction.BeginVoxRecitation };
        Reject(state, begin with { VoxUseMovement = true }, "invalid_vox_cast_command");
        state = Apply(state, begin);
        state = Apply(state, new(AssetAction.CancelVoxRecitation, Id: "recitation", CharacterId: A, Reason: "Fixture"));
        Assert.True(Sheet(state).VoxMasterBonusUsed); Assert.Equal(1000m, Sheet(state).CurrentEnergy);
        Assert.False(Turn(state).BonusAvailable); Assert.Empty(state.Assets!.Recitations!);
    }

    [Theory]
    [InlineData(RestEligibility.None, 3600, true)]
    [InlineData(RestEligibility.Short, 3600, false)]
    [InlineData(RestEligibility.Long, 28800, false)]
    public void OnlyApprovedRestRechargesMasterBonus(RestEligibility eligibility, int seconds, bool used)
    {
        var state = Fixture(Definition(), combat: false, used: true);
        var result = ResourceEngine.Apply(state, Guid.NewGuid(), A, new(ResourceAction.Rest,
            Rest: new(seconds, [new(A, [new(0, seconds, ActivityKind.Repose)], Eligibility: eligibility, ApprovalReason: "Fixture")]), Reason: "Fixture"));
        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(used, Sheet(result.Value!).VoxMasterBonusUsed);
        Assert.Equal(!used, VoxLearningRules.Project(Sheet(result.Value!))!.MasterBonusAvailable);
    }

    // ---- A mesma ação bônus, paga por um talento

    private static CampaignState Taught(CampaignState s, TalentEffectKind kind, decimal grade) => CombatTalentsTests.Learn(s, A, CombatTalentsTests.Talent(kind, grade, 1) with { RestRecharge = RechargeKind.Short });
    private static int Left(CampaignState s) => Sheet(s).Talents[0].RemainingUses!.Value;

    [Fact]
    public void ATalentPaysTheBonusCastWhenTheMasterUseDoesNot()
    {
        var d = Definition(5); var state = Taught(Fixture(d, rank: 5), TalentEffectKind.QuickVox, 5); var next = Apply(state, Cast(state, d));
        Assert.True(Turn(next).MainAvailable); Assert.False(Turn(next).BonusAvailable); Assert.Equal(0, Left(next)); Assert.False(Sheet(next).VoxMasterBonusUsed);
        next = NextRound(next); Reject(next, Cast(next, d, "second"), "vox_master_bonus_unavailable"); var plain = Fixture(d, rank: 5); Reject(plain, Cast(plain, d), "vox_master_bonus_unavailable");
        // Grau 3 na mão de um Mestre gasta primeiro o uso próprio.
        var low = Definition(); var master = Taught(Fixture(low), TalentEffectKind.QuickVox, 5); next = Apply(master, Cast(master, low)); Assert.Equal(1, Left(next)); Assert.True(Sheet(next).VoxMasterBonusUsed);
        var six = Definition(6); var high = Taught(Fixture(six, rank: 5), TalentEffectKind.QuickVox, 5); Reject(high, Cast(high, six), "vox_master_bonus_unavailable");
    }

    [Fact]
    public void AnArcaneWarriorCastsOnlyAfterLandingABlow()
    {
        var d = Definition(); var state = Taught(Fixture(d, used: true), TalentEffectKind.StrikeVox, 3); Reject(state, Cast(state, d), "vox_master_bonus_unavailable");
        var hit = CombatEngineTests.Do(CombatEngineTests.Do(state, new(CombatAction.Attack, ActorId: A, TargetId: B, AttackId: "hit")), new(CombatAction.React, ActorId: B, PhysicalRolls: [new(20, 19)]));
        Assert.True(Turn(hit).VoxOpening); var cast = Apply(hit, Cast(hit, d)); Assert.Equal(0, Left(cast)); Assert.False(Turn(cast).BonusAvailable);
        Assert.False(Turn(NextRound(hit)).VoxOpening);
    }

    [Fact]
    public void ARecitationBegunWithATalentKeepsGoingAndAFailedCheckEndsIt()
    {
        var d = Definition(5); var state = Taught(Fixture(d, known: false), TalentEffectKind.QuickVox, 5); state = Apply(state, Cast(state, d, "recitation") with { Action = AssetAction.BeginVoxRecitation });
        Assert.True(Assert.Single(state.Assets!.Recitations!).TalentBonus); Assert.Equal(0, Left(state)); state = NextRound(state); Assert.Equal(2, Assert.Single(state.Assets!.Recitations!).CommittedActions);
        CampaignState Test(decimal difficulty) => CheckRules.Apply(state, Guid.NewGuid(), new(CheckKind.Incantation, A, Difficulty: difficulty), true, "aa").Value!;
        Assert.Single(Test(0).Assets!.Recitations!); Assert.Empty(Test(1000).Assets!.Recitations!);
        var firm = CombatTalentsTests.Learn(state, A, CombatTalentsTests.Talent(TalentEffectKind.IncantationGuard, 3)); var plain = CheckRules.Apply(CombatTalentsTests.Learn(state, A), Guid.NewGuid(), new(CheckKind.Incantation, A, Difficulty: 0), true, "aa").Value!.Checks![^1];
        Assert.Equal(plain.Total + 3, CheckRules.Apply(firm, Guid.NewGuid(), new(CheckKind.Incantation, A, Difficulty: 0), true, "aa").Value!.Checks![^1].Total);
    }
}
