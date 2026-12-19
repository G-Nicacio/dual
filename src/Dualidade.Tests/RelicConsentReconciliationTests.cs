using System.Text.Json;
using Dualidade.Application;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Tests;

public sealed class RelicConsentReconciliationTests
{
    private static readonly Guid Bearer = Guid.NewGuid(), Other = Guid.NewGuid(), Gm = Guid.NewGuid(), Player = Guid.NewGuid();
    private static ManifestationDefinition Definition(string id = "common", string version = "1") => new(id, version, "Fixture", "Conhecido", "Fixture",
        ManifestationCategory.Relic, new(EntityKind.Relic, TechniqueId: "tech", RelicId: "relic"), new([], Eligible: true, Known: true),
        new(ActivationKind.Active), new(), new(), [], "synthetic", Verified: true, Visibility: AssetVisibility.MasterOnly);
    private static CampaignState Apply(CampaignState state, AssetChange change)
    {
        var result = AssetEngine.Apply(state, Guid.NewGuid(), change with { Reason = "Fixture de reconciliação" });
        Assert.True(result.IsSuccess, result.Error); return result.Value!;
    }
    private static CampaignState Fixture()
    {
        var sheet = SheetRules.Create();
        var state = new CampaignState(Guid.NewGuid(), "Fixture", 0, [new(Gm, CampaignRole.GameMaster), new(Player, CampaignRole.Player)],
            [new(Bearer, "Bearer", "", "", "", false, null, Sheet: sheet), new(Other, "Other", "", "", "", false, null, Sheet: sheet)],
            [new(Bearer, Player, true)], [], [], [], [], [], [], Timeline: new(), Assets: new());
        state = Apply(state, new(AssetAction.SaveSoul, Soul: new("soul", "Alma")));
        state = Apply(state, new(AssetAction.SaveTechnique, Technique: new("tech", "Técnica", "Fixture", "", "")));
        state = Apply(state, new(AssetAction.AssignTechnique, TechniqueId: "tech", SoulId: "soul"));
        state = Apply(state, new(AssetAction.SaveRelic, Relic: new("relic", "Relíquia", "soul", "", "", "", "Forma", 100, 100)));
        state = Apply(state, new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [Definition(), Definition("release") with { Category = ManifestationCategory.Release },
            Definition("release-dependent") with { Access = new([], Eligible: true, Known: true, RequiresRelease: true) }])));
        state = Apply(state, new(AssetAction.BindRelic, Id: "bond", RelicId: "relic", CharacterId: Bearer, Consent: true));
        return Apply(state, new(AssetAction.StartScope, Id: "scope"));
    }
    private static AssetChange Use(string id, string definition = "common", string bond = "bond", Guid? bearer = null) =>
        new(AssetAction.RecordManifestation, Id: id, DefinitionId: definition, BondId: bond, ScopeId: "scope", CharacterId: bearer ?? Bearer, Reason: "Fixture");
    [Fact]
    public void PreviouslyUsedCommonManifestationSurvivesWithdrawalAndReleaseStillRequiresConsent()
    {
        var state = Apply(Fixture(), Use("first"));
        state = Apply(state, new(AssetAction.SetConsent, Id: "bond", Consent: false));
        Assert.Equal(InstanceStatus.Active, state.Assets!.Instances!.Single().Status);
        Assert.Single(state.Assets.Bonds!.Single().LearnedManifestations!);
        state = Apply(state, Use("second"));
        Assert.Equal(2, state.Assets!.Instances!.Length);
        Assert.Equal("relic_consent_required", AssetEngine.Apply(state, Guid.NewGuid(), Use("release", "release")).Error);
        Assert.Equal("relic_consent_required", AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.SetRelease, Id: "bond", Release: true, Reason: "Fixture")).Error);
    }
    [Fact]
    public void WithdrawalPreservesActiveReleaseButEveryNewActivationRequiresConsent()
    {
        var state = Apply(Fixture(), new(AssetAction.SetRelease, Id: "bond", Release: true));
        state = Apply(state, Use("first-release", "release"));
        state = Apply(state, new(AssetAction.SetConsent, Id: "bond", Consent: false));
        Assert.True(state.Assets!.Bonds!.Single().Release);
        Assert.Equal(InstanceStatus.Active, state.Assets.Instances!.Single().Status);
        Assert.Equal("relic_consent_required", AssetEngine.Apply(state, Guid.NewGuid(), Use("new-release", "release")).Error);
        state = Apply(state, new(AssetAction.SetConsent, Id: "bond", Consent: true));
        state = Apply(state, new(AssetAction.EndManifestation, Id: "first-release"));
        state = Apply(state, Use("dependent", "release-dependent"));
        state = Apply(state, new(AssetAction.EndManifestation, Id: "dependent"));
        state = Apply(state, new(AssetAction.SetRelease, Id: "bond", Release: false));
        state = Apply(state, new(AssetAction.SetConsent, Id: "bond", Consent: false));
        Assert.Null(state.Assets!.Bonds!.Single().LearnedManifestations);
        Assert.Equal("relic_consent_required", AssetEngine.Apply(state, Guid.NewGuid(), Use("next", "release-dependent")).Error);
        // Mesmo um flag Release legado não concede consentimento para nova ativação.
        state = state with { Assets = state.Assets with { Bonds = [state.Assets.Bonds!.Single() with { Release = true }] } };
        Assert.Equal("relic_consent_required", AssetEngine.Apply(state, Guid.NewGuid(), Use("next-release", "release")).Error);
    }
    [Fact]
    public void ActiveReleaseKeepsKnownDependentUseButNotAnotherReleaseAfterWithdrawal()
    {
        var state = Apply(Fixture(), new(AssetAction.SetRelease, Id: "bond", Release: true));
        state = Apply(state, new(AssetAction.SetConsent, Id: "bond", Consent: false));
        state = Apply(state, Use("known-dependent", "release-dependent"));
        Assert.True(state.Assets!.Bonds!.Single().Release);
        Assert.Null(state.Assets!.Bonds!.Single().LearnedManifestations);
        Assert.Equal("relic_consent_required", AssetEngine.Apply(state, Guid.NewGuid(), Use("new-release", "release")).Error);
        state = Apply(state, new(AssetAction.SetRelease, Id: "bond", Release: false));
        Assert.Equal(InstanceStatus.Ended, state.Assets!.Instances!.Single().Status);
        Assert.Equal("relic_consent_required", AssetEngine.Apply(state, Guid.NewGuid(), Use("closed", "release-dependent")).Error);
    }

    [Fact]
    public void UnknownDependentIsNotAuthorizedByActiveReleaseAlone()
    {
        var state = Fixture();
        var unknown = Definition("unknown-dependent") with { Access = new([], Eligible: true, RequiresRelease: true) };
        state = Apply(state, new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [unknown])));
        state = Apply(state, new(AssetAction.EndScope, Id: "scope"));
        state = Apply(state, new(AssetAction.StartScope, Id: "scope2"));
        state = Apply(state, new(AssetAction.SetRelease, Id: "bond", Release: true));
        state = Apply(state, new(AssetAction.SetConsent, Id: "bond", Consent: false));
        var before = JsonSerializer.Serialize(state);
        Assert.Equal("relic_consent_required", AssetEngine.Apply(state, Guid.NewGuid(), Use("unknown", unknown.Id) with { ScopeId = "scope2" }).Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
    }

    [Fact]
    public void ProjectionRequiresRevelationAndCorrectBondEvenForCampaignVisibleDefinitions()
    {
        var state = Fixture();
        state = Apply(state, new(AssetAction.SaveTechnique, Technique: state.Assets!.Techniques!.Single() with { Visibility = AssetVisibility.Campaign }));
        state = Apply(state, new(AssetAction.SaveRelic, Relic: state.Assets!.Relics!.Single() with { Visibility = AssetVisibility.Campaign }));
        var revealed = Definition("revealed") with { Visibility = AssetVisibility.Controller, Access = new([], Eligible: true) };
        var hidden = Definition("private-unknown") with { Visibility = AssetVisibility.Campaign, Access = new([], Eligible: true), Duration = new(SurvivesAccessLoss: true) };
        var shared = Definition("shared-known") with { Visibility = AssetVisibility.Campaign };
        state = Apply(state, new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [revealed, hidden, shared])));
        state = Apply(state, new(AssetAction.EndBond, Id: "bond"));
        state = Apply(state, new(AssetAction.BindRelic, Id: "revealed-bond", RelicId: "relic", CharacterId: Bearer, Consent: true, ManifestationIds: [revealed.Id]));
        state = Apply(state, new(AssetAction.EndScope, Id: "scope"));
        state = Apply(state, new(AssetAction.StartScope, Id: "scope2"));
        state = Apply(state, Use("hidden-instance", hidden.Id, "revealed-bond") with { ScopeId = "scope2" });
        var view = AccessPolicy.Project(state, Player)!.Assets!;
        Assert.Contains(view.Definitions, d => d.Id == revealed.Id);
        Assert.Contains(view.Definitions, d => d.Id == shared.Id);
        Assert.DoesNotContain(view.Definitions, d => d.Id == hidden.Id);
        Assert.DoesNotContain(view.Instances, i => i.Id == "hidden-instance");
        Assert.Contains(AccessPolicy.Project(state, Gm)!.Assets!.Definitions, d => d.Id == hidden.Id);
        state = Apply(state, new(AssetAction.EndBond, Id: "revealed-bond"));
        state = Apply(state, new(AssetAction.BindRelic, Id: "other-bond", RelicId: "relic", CharacterId: Other, Consent: true));
        Assert.Empty(AccessPolicy.Project(state, Player)!.Assets!.Definitions);
        Assert.Equal(InstanceStatus.Active, state.Assets!.Instances!.Single().Status);
        Assert.Empty(AccessPolicy.Project(state, Player)!.Assets!.Instances);
    }

    [Fact]
    public void LearningDoesNotGrantAnotherBondBearerTechniqueOrDestroyedRelicAccess()
    {
        var state = Apply(Fixture(), Use("first"));
        state = Apply(state, new(AssetAction.EndBond, Id: "bond"));
        state = Apply(state, new(AssetAction.BindRelic, Id: "new-bond", RelicId: "relic", CharacterId: Other));
        Assert.Equal("manifestation_access_denied", AssetEngine.Apply(state, Guid.NewGuid(), Use("old-bearer")).Error);
        Assert.Equal("relic_consent_required", AssetEngine.Apply(state, Guid.NewGuid(), Use("other", bond: "new-bond", bearer: Other)).Error);
        state = Apply(state, new(AssetAction.EndBond, Id: "new-bond"));
        state = Apply(state, new(AssetAction.BindRelic, Id: "again", RelicId: "relic", CharacterId: Bearer));
        Assert.Equal("relic_consent_required", AssetEngine.Apply(state, Guid.NewGuid(), Use("same-bearer", bond: "again")).Error);
        var relic = state.Assets!.Relics!.Single();
        state = Apply(state, new(AssetAction.SaveRelic, Relic: relic with { Integrity = 0 }));
        Assert.Equal("manifestation_access_denied", AssetEngine.Apply(state, Guid.NewGuid(), Use("broken", bond: "again")).Error);
    }
    [Fact]
    public void ProvenLegacyUseSurvivesSerializationAndRevisionButMissingOrUnrevealedHistoryDoesNotGrant()
    {
        var state = Apply(Fixture(), Use("first"));
        state = state with { Assets = state.Assets! with { Bonds = [state.Assets!.Bonds!.Single() with { LearnedManifestations = null }] } };
        state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
        state = Apply(state, new(AssetAction.SetConsent, Id: "bond", Consent: false));
        state = Apply(state, new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [Definition(version: "2") with { Access = new([], Eligible: true, Known: false) }])));
        state = Apply(state, new(AssetAction.EndScope, Id: "scope"));
        state = Apply(state, new(AssetAction.StartScope, Id: "scope2"));
        state = Apply(state, Use("revision") with { ScopeId = "scope2" });
        Assert.Equal("2", state.Assets!.Instances!.Last().DefinitionVersion);
        var incomplete = Fixture(); incomplete = incomplete with { Assets = incomplete.Assets! with { Bonds = [incomplete.Assets!.Bonds!.Single() with { Consent = false }] } };
        var before = JsonSerializer.Serialize(incomplete);
        Assert.Equal("relic_consent_required", AssetEngine.Apply(incomplete, Guid.NewGuid(), Use("unproven")).Error);
        Assert.Equal(before, JsonSerializer.Serialize(incomplete));
        Assert.DoesNotContain("LearnedManifestations", JsonSerializer.Serialize(AccessPolicy.Project(state, Player)));
    }
    [Fact]
    public void LegacyRecordWithoutEvidenceOfRevelationRequiresExplicitConsent()
    {
        var state = Fixture();
        state = state with
        {
            Assets = state.Assets! with
            {
                Catalog = state.Assets!.Catalog! with
                {
                    Manifestations = state.Assets.Catalog!.Manifestations!.Select(d => d.Id == "common" ? d with { Access = d.Access with { Known = false } } : d).ToArray()
                }
            }
        };
        state = Apply(state, Use("legacy"));
        Assert.Null(state.Assets!.Bonds!.Single().LearnedManifestations);
        state = Apply(state, new(AssetAction.EndManifestation, Id: "legacy"));
        state = Apply(state, new(AssetAction.SetConsent, Id: "bond", Consent: false));
        Assert.Equal("relic_consent_required", AssetEngine.Apply(state, Guid.NewGuid(), Use("unproven")).Error);
    }
    [Fact]
    public void DestroyedRelicEndsDependentWithoutTechniqueIdButPreservesExplicitIndependentEffect()
    {
        var state = Fixture();
        var dependent = Definition("untied-dependent") with { Origin = new(EntityKind.Relic, RelicId: "relic") };
        var independent = Definition("untied-independent") with { Origin = new(EntityKind.Relic, RelicId: "relic"), Duration = new(SurvivesAccessLoss: true) };
        state = Apply(state, new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [dependent, independent])));
        state = Apply(state, new(AssetAction.EndScope, Id: "scope"));
        state = Apply(state, new(AssetAction.StartScope, Id: "scope2"));
        state = Apply(state, Use("dependent", "untied-dependent") with { ScopeId = "scope2" });
        state = Apply(state, Use("independent", "untied-independent") with { ScopeId = "scope2" });
        state = Apply(state, new(AssetAction.SaveRelic, Relic: state.Assets!.Relics!.Single() with { Integrity = 0 }));
        Assert.Equal(InstanceStatus.Ended, state.Assets!.Instances!.Single(i => i.Id == "dependent").Status);
        Assert.Equal(InstanceStatus.Active, state.Assets.Instances!.Single(i => i.Id == "independent").Status);
        Assert.Equal("relic_consent_required", AssetEngine.Apply(state, Guid.NewGuid(), Use("invalid", "untied-independent") with { ScopeId = "scope2" }).Error);
    }
    [Fact]
    public void IndependentReleaseAllowsWithdrawalWhileItsInstanceRemainsActive()
    {
        var state = Fixture();
        var independent = Definition("independent-release") with { Category = ManifestationCategory.Release, Duration = new(SurvivesAccessLoss: true) };
        state = Apply(state, new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [independent])));
        state = Apply(state, new(AssetAction.EndScope, Id: "scope"));
        state = Apply(state, new(AssetAction.StartScope, Id: "scope2"));
        state = Apply(state, new(AssetAction.SetRelease, Id: "bond", Release: true));
        state = Apply(state, Use("active", "independent-release") with { ScopeId = "scope2" });
        state = Apply(state, new(AssetAction.SetRelease, Id: "bond", Release: false));
        Assert.Equal(InstanceStatus.Active, state.Assets!.Instances!.Single().Status);
        state = Apply(state, new(AssetAction.SetConsent, Id: "bond", Consent: false));
        Assert.Equal(InstanceStatus.Active, state.Assets!.Instances!.Single().Status);
        Assert.False(state.Assets.Bonds!.Single().Consent);
        state = Apply(state, new(AssetAction.EndManifestation, Id: "active"));
        state = Apply(state, new(AssetAction.SetConsent, Id: "bond", Consent: false));
        Assert.False(state.Assets!.Bonds!.Single().Consent);
    }
    [Fact]
    public void RebindingKeepsOnlyTheBearersOwnMasteryWithoutCopyingProofOrOtherTechniques()
    {
        var state = Fixture();
        var progress = new MasteryProgress("synthetic-tech", 3, 123, 2);
        state = state with { Characters = state.Characters.Select(c => c.Id == Bearer ? c with { Sheet = c.Sheet! with { Masteries = [progress] } } : c).ToList() };
        state = Apply(state, Use("first")); state = Apply(state, new(AssetAction.EndBond, Id: "bond"));
        state = Apply(state, new(AssetAction.BindRelic, Id: "other", RelicId: "relic", CharacterId: Other, Consent: true));
        Assert.Empty(state.Characters.Single(c => c.Id == Other).Sheet!.Masteries);
        state = Apply(state, new(AssetAction.EndBond, Id: "other"));
        state = Apply(state, new(AssetAction.BindRelic, Id: "back", RelicId: "relic", CharacterId: Bearer));
        state = JsonSerializer.Deserialize<CampaignState>(JsonSerializer.Serialize(state))!;
        Assert.Equal(progress, Assert.Single(state.Characters.Single(c => c.Id == Bearer).Sheet!.Masteries));
        Assert.DoesNotContain(state.Characters.Single(c => c.Id == Bearer).Sheet!.Masteries, m => m.GroupId == "different-tech");
        Assert.Null(state.Assets!.Bonds!.Single(b => b.Id == "back").LearnedManifestations);
        Assert.Equal("relic_consent_required", AssetEngine.Apply(state, Guid.NewGuid(), Use("unproven-back", bond: "back")).Error);
    }
    [Fact]
    public void DestroyedRelicCannotOpenReleaseEvenWithConsent()
    {
        var state = Fixture();
        state = Apply(state, new(AssetAction.SaveRelic, Relic: state.Assets!.Relics!.Single() with { Integrity = 0 }));
        var before = JsonSerializer.Serialize(state);
        var rejected = AssetEngine.Apply(state, Guid.NewGuid(), new(AssetAction.SetRelease, Id: "bond", Release: true, Reason: "Fixture"));
        Assert.Equal("relic_bond_unavailable", rejected.Error);
        Assert.Equal(before, JsonSerializer.Serialize(state));
        Assert.False(state.Assets!.Bonds!.Single().Release);
    }
    [Fact]
    public void DestructionClearsReleaseButNotConsentOrBondHistory()
    {
        var state = Apply(Fixture(), new(AssetAction.SetRelease, Id: "bond", Release: true));
        state = Apply(state, Use("active", "release"));
        state = Apply(state, new(AssetAction.SaveRelic, Relic: state.Assets!.Relics!.Single() with { Integrity = 0 }));
        var bond = state.Assets!.Bonds!.Single();
        Assert.False(bond.Release);
        Assert.True(bond.Consent);
        Assert.Null(bond.End);
        Assert.Equal(InstanceStatus.Ended, state.Assets.Instances!.Single().Status);
    }
    [Fact]
    public void DestructionPreservesExplicitlyIndependentReleaseEffect()
    {
        var state = Fixture();
        var independent = Definition("independent") with { Category = ManifestationCategory.Release, Duration = new(SurvivesAccessLoss: true) };
        state = Apply(state, new(AssetAction.ImportCatalog, Catalog: new(Manifestations: [independent])));
        state = Apply(state, new(AssetAction.EndScope, Id: "scope"));
        state = Apply(state, new(AssetAction.StartScope, Id: "scope2"));
        state = Apply(state, new(AssetAction.SetRelease, Id: "bond", Release: true));
        state = Apply(state, Use("independent-use", "independent") with { ScopeId = "scope2" });
        state = Apply(state, new(AssetAction.SaveRelic, Relic: state.Assets!.Relics!.Single() with { Integrity = 0 }));
        Assert.False(state.Assets!.Bonds!.Single().Release);
        Assert.Equal(InstanceStatus.Active, state.Assets.Instances!.Single().Status);
    }
    [Fact]
    public void RebindingWithConsentDoesNotRestorePriorReleaseOrLearning()
    {
        var state = Apply(Fixture(), Use("common-first"));
        state = Apply(state, new(AssetAction.SetRelease, Id: "bond", Release: true));
        state = Apply(state, Use("release-first", "release"));
        state = Apply(state, new(AssetAction.EndBond, Id: "bond"));
        state = Apply(state, new(AssetAction.BindRelic, Id: "back", RelicId: "relic", CharacterId: Bearer, Consent: true));
        var bond = state.Assets!.Bonds!.Single(b => b.Id == "back");
        Assert.False(bond.Release);
        Assert.Null(bond.LearnedManifestations);
        Assert.Equal("relic_consent_required", AssetEngine.Apply(state, Guid.NewGuid(), Use("unopened", "release", "back")).Error);
        state = Apply(state, new(AssetAction.SetRelease, Id: "back", Release: true));
        state = Apply(state, Use("new-release", "release", "back"));
        Assert.Equal(InstanceStatus.Active, state.Assets!.Instances!.Single(x => x.Id == "new-release").Status);
    }

}
