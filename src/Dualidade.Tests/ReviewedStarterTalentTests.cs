using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class ReviewedStarterTalentTests
{
    private static readonly Guid Master = Guid.NewGuid();
    private static CampaignState State() => CandidateTalentEligibilityTests.Campaign() with
    {
        Members = [new(Master, CampaignRole.GameMaster)],
        TalentCatalog = [],
        TalentRevisionHistory = [],
        TalentExecutorAuthorizations = []
    };
    private static CampaignState Installed()
    {
        var all = ReviewedStarterTalents.Install(State(), Master, "experimental test").Value!;
        return all with
        {
            TalentCatalog = all.TalentCatalog!.Where(d => d.Version == ReviewedStarterTalents.Version).ToArray(),
            TalentExecutorAuthorizations = all.TalentExecutorAuthorizations!.Where(a => a.Definition.Version == ReviewedStarterTalents.Version).ToArray()
        };
    }

    [Fact]
    public void ExactRootsInstallWithoutReplacingOtherContentAndRequireAuthority()
    {
        var other = CandidateTalentEligibilityTests.Node("other", 1);
        var state = State() with { TalentCatalog = [other] };
        var installed = ReviewedStarterTalents.Install(state, Master, "fixture");
        Assert.True(installed.IsSuccess, installed.Error);
        var value = installed.Value!;
        Assert.Equal(25, value.TalentCatalog!.Length);
        Assert.Equal(other, value.TalentCatalog!.Single(d => d.Id == "other"));
        Assert.Equal(24, ReviewedStarterTalents.Policies(value).Length);
        Assert.Empty(ReviewedStarterTalents.Policies(state));
        Assert.Equal("not_found", ReviewedStarterTalents.Install(state, Guid.NewGuid(), "fixture").Error);
        Assert.Single(state.TalentCatalog!);
        var altered = ReviewedStarterTalents.Definitions()[0] with { Description = "altered" };
        Assert.False(SheetCatalog.ValidateTalents([altered]).IsSuccess);
        Assert.Equal("starter_catalog_conflict", ReviewedStarterTalents.Install(state with { TalentCatalog = [altered] }, Master, "fixture").Error);
    }

    [Fact]
    public void AcquiredExactRevisionsApplyOnlyTheirOwnBonusesAndRevocationIsRespected()
    {
        var state = Installed();
        var sheet = SheetRules.Create() with { Talents = state.TalentCatalog!.Select(d => new TalentAcquisition(d.Id, d.Version, d.Cost)).ToArray() };
        Assert.Equal(new PassiveCombatBonuses(2, 2, 2, 2), ReviewedStarterTalents.Bonuses(state, sheet));
        Assert.Equal(default(PassiveCombatBonuses), ReviewedStarterTalents.Bonuses(state with { TalentExecutorAuthorizations = null }, sheet));
        var revoked = TalentExecutorRules.SetAuthorization(state, new("DF06", ReviewedStarterTalents.Version), Master, "fixture", false).Value!;
        Assert.Equal(new PassiveCombatBonuses(2, 0, 2, 2), ReviewedStarterTalents.Bonuses(revoked, sheet));
        Assert.Equal(3, ReviewedStarterTalents.Policies(revoked).Length);
        Assert.Equal("starter_catalog_existing_authorization_required", ReviewedStarterTalents.Install(revoked, Master, "fixture").Error);
        Assert.Equal(default(PassiveCombatBonuses), ReviewedStarterTalents.Bonuses(state, sheet with { Talents = [] }));
        var wrong = sheet.Talents.Select(t => t with { Version = "different" }).ToArray();
        Assert.Equal(default(PassiveCombatBonuses), ReviewedStarterTalents.Bonuses(state, sheet with { Talents = wrong }));
    }

    [Fact]
    public void ActualDefenseAndMovementCallersUseAcquiredTalentsWithoutGrantingReactions()
    {
        var state = Installed();
        var id = Guid.NewGuid();
        var sheet = SheetRules.Create() with { Talents = state.TalentCatalog!.Select(d => new TalentAcquisition(d.Id, d.Version, d.Cost)).ToArray() };
        var participant = new Participant(new(id, new Position3(0), "fixture", [], ApprovedLoadMultiplier: 1));
        var encounter = new Encounter("fixture", "fixture", "fixture", "1", 0, [participant], [id]);
        var baseline = state with { Characters = [new(id, "npc", "", "", "", false, null, Sheet: sheet with { Talents = [] })] };
        var improved = baseline with { Characters = [baseline.Characters[0] with { Sheet = sheet }] };
        var before = CombatAttackResolution.Defenses(new CombatSession(baseline, encounter, Guid.Empty, null), id);
        var after = CombatAttackResolution.Defenses(new CombatSession(improved, encounter, Guid.Empty, null), id);
        Assert.Equal(before with { Dodge = before.Dodge + 2, Block = before.Block + 2, Parry = before.Parry + 2 }, after);
        var moveBefore = CombatMovement.Maximum(baseline, encounter, id);
        Assert.True(moveBefore > 0);
        Assert.Equal(moveBefore + 2, CombatMovement.Maximum(improved, encounter, id));
        var restricted = encounter with { Participants = [participant with { Conditions = [new("stop", "stop", "fixture", Restrictions: ActionRestriction.Movement)] }] };
        Assert.Equal(0, CombatMovement.Maximum(improved, restricted, id));
        Assert.Equal(0, participant.ReactionsUsed);
    }
}
