using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class ReviewedExpansionTests
{
    private static readonly Guid Master = Guid.NewGuid();
    private static CampaignState Empty() => CandidateTalentEligibilityTests.Campaign() with
    {
        Members = [new(Master, CampaignRole.GameMaster)],
        TalentExecutorAuthorizations = []
    };
    private static CampaignState Installed()
    {
        var result = ReviewedStarterTalents.Install(Empty(), Master, "expansion fixture");
        Assert.True(result.IsSuccess, result.Error);
        var installed = result.Value!;
        return installed with
        {
            TalentCatalog = installed.TalentCatalog!.Where(d => d.Version != ReviewedStarterTalents.ContextVersion && d.Version != ReviewedStarterTalents.ExtendedContextVersion).ToArray(),
            TalentExecutorAuthorizations = installed.TalentExecutorAuthorizations!.Where(a => a.Definition.Version != ReviewedStarterTalents.ContextVersion && a.Definition.Version != ReviewedStarterTalents.ExtendedContextVersion).ToArray()
        };
    }
    private static SheetState Owned(CampaignState state, params string[] ids) => SheetRules.Create() with
    {
        Talents = state.TalentCatalog!.Where(d => ids.Contains(d.Id)).Select(d => new TalentAcquisition(d.Id, d.Version, d.Cost)).ToArray()
    };

    [Fact]
    public void ExpansionPreservesOriginalFingerprintsAndDoesNotRestoreRevokedAuthorization()
    {
        var state = Installed();
        var roots = state.TalentCatalog!.Where(d => d.Version == ReviewedStarterTalents.Version).ToArray();
        var legacy = state with
        {
            TalentCatalog = roots,
            TalentExecutorAuthorizations = state.TalentExecutorAuthorizations!.Where(a => a.Definition.Version == ReviewedStarterTalents.Version).ToArray()
        };
        var updated = ReviewedStarterTalents.Install(legacy, Master, "expand fixture");
        Assert.True(updated.IsSuccess, updated.Error);
        Assert.Equal(24, updated.Value!.TalentCatalog!.Length);
        foreach (var original in roots)
            Assert.Equal(TalentExecutorRules.Fingerprint(original), TalentExecutorRules.Fingerprint(updated.Value!.TalentCatalog!.Single(d => d.Id == original.Id)));
        var revoked = TalentExecutorRules.SetAuthorization(state, new("MB02", ReviewedStarterTalents.ExpansionVersion), Master, "revoke", false).Value!;
        Assert.Equal("starter_catalog_existing_authorization_required", ReviewedStarterTalents.Install(revoked, Master, "expand").Error);
        Assert.Equal(1m, ReviewedStarterTalents.DashGrant(revoked, Owned(state, "MB01", "MB02")));
        var noAuthorization = state with { TalentExecutorAuthorizations = null };
        Assert.Empty(ReviewedStarterTalents.Policies(noAuthorization));
        Assert.Empty(TalentExecutorRules.PreserveLegacy(noAuthorization));
    }

    [Fact]
    public void DependentFingerprintValidationNeverAcceptsStrippedOrChangedDefinition()
    {
        var state = Installed();
        var node = state.TalentCatalog!.Single(d => d.Id == "MB02");
        Assert.True(SheetCatalog.ValidateStandaloneTalent(node).IsSuccess);
        Assert.False(SheetCatalog.ValidateStandaloneTalent(node with { Prerequisites = [] }).IsSuccess);
        Assert.False(SheetCatalog.ValidateStandaloneTalent(node with { Description = "modified" }).IsSuccess);
        Assert.False(SheetCatalog.ValidateTalents([node]).IsSuccess);
        Assert.True(SheetCatalog.ValidHistory(state with { TalentRevisionHistory = [node] }));
        Assert.Equal(1m, ReviewedStarterTalents.DashGrant(state, Owned(state, "MB02")));
        Assert.Equal(1.5m, ReviewedStarterTalents.DashGrant(state, Owned(state, "MB01", "MB02")));
    }

    [Fact]
    public void FirstTurnMovementAndDashApplyInActualAllowanceAndRespectRestrictions()
    {
        var state = Installed();
        var id = Guid.NewGuid();
        var sheet = Owned(state, "MB01", "MB02", "MB03");
        var actor = new Participant(new(id, new Position3(0), "fixture", [], ApprovedLoadMultiplier: 1));
        var encounter = new Encounter("fixture", "fixture", "fixture", "1", 0, [actor], [id], Turn: new(id), Started: true);
        state = state with { Characters = [new(id, "npc", "", "", "", false, null, Sheet: sheet)] };
        var normal = state with { Characters = [state.Characters[0] with { Sheet = sheet with { Talents = [] } }] };
        var baseline = CombatMovement.Maximum(normal, encounter, id);
        Assert.True(baseline > 0);
        Assert.Equal(baseline + 4, CombatMovement.Maximum(state, encounter, id));
        var dash = encounter with { Turn = encounter.Turn! with { MovementGrants = 1, MovementSpent = 1 } };
        Assert.Equal((baseline + 4) * 2.5m - 1, CombatMovement.Remaining(state, dash));
        var slowed = dash with { Participants = [actor with { Conditions = [new("slow", "slow", "fixture", MovementMultiplier: .5m)] }] };
        Assert.Equal((baseline + 4) * .5m * 2.5m - 1, CombatMovement.Remaining(state, slowed));
        // FOR 10 -> 20 kg comfortable, 50 kg transport. 30 kg means half movement.
        var loaded = state with { Assets = new(Items: [new("load", "fixture", "1", "load", id, "carried", null, 1, WeightKg: 30)]) };
        Assert.Equal((baseline + 4) * .5m * 2.5m - 1, CombatMovement.Remaining(loaded, dash));
        Assert.Equal(Math.Max(0, (baseline + 4) * .5m * .5m * 2.5m - 1), CombatMovement.Remaining(loaded, slowed));
        var later = encounter with { Events = [new(1, Guid.NewGuid(), 0, "turn_ended", id)] };
        Assert.Equal(baseline + 2, CombatMovement.Maximum(state, later, id));
        var stopped = dash with { Participants = [actor with { Conditions = [new("stop", "stop", "fixture", Restrictions: ActionRestriction.Movement)] }] };
        Assert.Equal(0, CombatMovement.Remaining(state, stopped));
        Assert.Equal(0, actor.ReactionsUsed);
    }

    [Fact]
    public void SkillEffectsAreDerivedAndDoNotSpendOrOverwritePurchasedPoints()
    {
        var state = Installed();
        var sheet = Owned(state, "MT11", "MT16");
        sheet = sheet with { Skills = sheet.Skills.Select(s => s.Id == "perception" ? s with { Points = 3, ExternalBonus = 1 } : s).ToArray() };
        Assert.Equal(6m, CombatMath.Skill(sheet, "perception", state));
        Assert.Equal(4m, CombatMath.Skill(sheet, "perception"));
        Assert.Equal(2m, CombatMath.Skill(sheet, "investigation", state));
        Assert.Equal(2m, CombatMath.Skill(sheet, "persuasion", state));
        Assert.Equal(2m, CombatMath.Skill(sheet, "performance", state));
        Assert.Equal(0m, CombatMath.Skill(sheet, "reflexes", state));
        var projected = SheetRules.Project(sheet, false, campaign: state);
        Assert.Equal(4, projected.TalentSkillBonuses!.Count);
        Assert.Equal(3, projected.Spent.Skills);
        Assert.Equal(1, projected.Skills.Single(s => s.Id == "perception").ExternalBonus);
        var revoked = TalentExecutorRules.SetAuthorization(state, new("MT11", ReviewedStarterTalents.ExpansionVersion), Master, "revoke", false).Value!;
        Assert.Equal(4m, CombatMath.Skill(sheet, "perception", revoked));
        Assert.Equal(2m, CombatMath.Skill(sheet, "performance", revoked));
        Assert.Null(SheetRules.Project(sheet, false).TalentSkillBonuses);
    }

    [Fact]
    public void ExactLegalLevelOnePackagesAreDiverseAndReproducibleWithoutExtraPoints()
    {
        var state = Installed();
        var masteries = CandidateTalentEligibilityTests.Masteries();
        var resolved = CandidateTalentAuthority.Resolve(state, masteries, ReviewedStarterTalents.Policies(state));
        Assert.True(resolved.IsSuccess, resolved.Error);
        var context = resolved.Value!;
        var seed = new GenerationSeed(42, GenerationSeed.CurrentAlgorithmVersion, SheetRules.GenerationSeedVersion, ReviewedStarterTalents.ExpansionVersion, "fixture");
        var fingerprints = new HashSet<string>(StringComparer.Ordinal);
        for (ulong slot = 0; slot < 32; slot++)
        {
            var recipe = ReviewedStarterTalents.ChooseRecipe(masteries, context, seed, slot);
            Assert.True(recipe.IsSuccess, recipe.Error);
            var replay = ReviewedStarterTalents.ChooseRecipe(masteries, context, seed, slot);
            var keys = recipe.Value!.Preferences!.Keys.Order(StringComparer.Ordinal).ToArray();
            Assert.Equal(keys, replay.Value!.Preferences!.Keys.Order(StringComparer.Ordinal).ToArray());
            Assert.Equal(4, keys.Length);
            if (keys.Contains("MB02") || keys.Contains("MB03")) Assert.Contains("MB01", keys);
            var actual = CandidateTalentGeneration.Build(masteries, recipe.Value!, context);
            Assert.Equal(FiniteSearchStatus.ValidDomain, actual.Status);
            Assert.Equal(4, actual.Build!.Talents.Sum(t => t.Acquisition.Cost));
            fingerprints.Add(string.Join("/", keys));
        }
        Assert.True(fingerprints.Count > 1);
    }
}
