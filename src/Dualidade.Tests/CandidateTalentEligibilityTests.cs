using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class CandidateTalentEligibilityTests
{
    public static IEnumerable<object[]> GatesAndStates() =>
        from gate in Enum.GetValues<CatalogGate>()
        from blocked in new[] { false, true }
        select new object[] { gate, blocked };

    [Theory]
    [MemberData(nameof(GatesAndStates))]
    public void EveryGateSeparatelyBlocksAutomaticSelection(CatalogGate gate, bool blocked)
    {
        var context = Context(Campaign(Node("a", 1)));
        var evidence = context.Evidence.Where(item => item.Gate != gate).ToList();
        if (blocked)
            evidence.Add(context.Evidence.Single(item => item.Gate == gate) with { State = CatalogGateState.Blocked });
        var available = Assert.Single(Inspect(context with { Evidence = evidence }).Talents);
        Assert.False(available.Eligible);
        Assert.Contains($"talent_gate:{gate}:{(blocked ? "Blocked" : "Unknown")}", available.Diagnostics);
    }

    [Fact]
    public void UnknownAndRevisedEvidenceCannotBeBorrowedFromAFormerContext()
    {
        var campaign = Campaign(Node("a", 1));
        var context = Context(campaign);
        Assert.True(Assert.Single(Inspect(context).Talents).Eligible);

        var otherContext = Assert.Single(Inspect(context with { EligibilityContext = "other" }).Talents);
        Assert.Equal(CatalogGateState.Unknown, otherContext.Gates[CatalogGate.EligibilityAndKnowledge]);

        var newerSnapshot = Assert.Single(Inspect(context with { Campaign = campaign with { Revision = 2 } }).Talents);
        Assert.Equal(CatalogGateState.Unknown, newerSnapshot.Gates[CatalogGate.EligibilityAndKnowledge]);
        Assert.Equal(CatalogGateState.Confirmed, newerSnapshot.Gates[CatalogGate.RecoveredSource]);

        var foreign = Assert.Single(Inspect(context with { Campaign = campaign with { Id = new Guid("10000000-0000-0000-0000-000000000001") } }).Talents);
        Assert.All(foreign.Gates.Values, state => Assert.Equal(CatalogGateState.Unknown, state));

        var revised = Node("a", 1) with { Version = "v2" };
        var stale = Assert.Single(Inspect(context with { Campaign = campaign with { TalentCatalog = [revised], TalentRevisionHistory = [Node("a", 1)] } }).Talents);
        Assert.Equal("v2", stale.Pin.Version);
        Assert.False(stale.Eligible);

        var changed = Node("a", 1) with { Description = "different fingerprint" };
        var fingerprint = Assert.Single(Inspect(context with { Campaign = campaign with { TalentCatalog = [changed] } }).Talents);
        Assert.All(fingerprint.Gates.Values, state => Assert.Equal(CatalogGateState.Unknown, state));
    }

    [Fact]
    public void MissingDependenciesAndCyclesHaveSeparateStableDiagnostics()
    {
        var missing = Inspect(Context(Campaign(Node("a", 1, "missing"))));
        Assert.Equal(["talent_prerequisite_missing:a/missing"], missing.Diagnostics);
        var cycle = Inspect(Context(Campaign(Node("a", 1, "b"), Node("b", 1, "a"))));
        Assert.Equal(["talent_cycle_or_cycle_dependency:a", "talent_cycle_or_cycle_dependency:b"], cycle.Diagnostics);
        Assert.Empty(cycle.Talents);
    }

    [Fact]
    public void TypedUnknownIsNotSatisfiedEvenWhenAllEvidenceIsClaimed()
    {
        var draft = Node("requirement", 1) with
        {
            Public = false,
            Verified = false,
            TypedPrerequisites = [new(TalentRequirementKind.LearnedCapability, "learned", "fixture", CapabilityName: "name only")]
        };
        var report = Assert.Single(Inspect(Context(Campaign(draft))).Talents);
        Assert.Contains("talent_typed_requirement:LearnedCapability:Unknown", report.Diagnostics);
        Assert.Contains("talent_not_published_for_acquisition", report.Diagnostics);
        Assert.False(report.Eligible);
    }

    [Fact]
    public void ClassIsDiagnosedByTheEngineWhileTypedPublicationRemainsReserved()
    {
        var draft = Node("class", 1) with
        {
            Public = false,
            Verified = false,
            TypedPrerequisites = [new(TalentRequirementKind.CharacterClass, "class", "fixture", CharacterClass.Supernatural)]
        };
        var report = Assert.Single(Inspect(Context(Campaign(draft))).Talents);
        Assert.Contains("talent_typed_requirement:CharacterClass:Unsatisfied", report.Diagnostics);
        Assert.False(report.Eligible);
    }

    [Fact]
    public void TrueConflictBlocksATransitivePackageButDisfavorDoesNot()
    {
        var campaign = Campaign(Node("base", 1), Node("other", 1), Node("cap", 2, "other", "base"));
        var context = Context(campaign);
        var recipe = new CandidateTalentRecipe(new Dictionary<string, TalentPreference>
        {
            ["base"] = new(CandidateTalentPreference.Disfavored),
            ["cap"] = new(CandidateTalentPreference.Favored)
        });
        var allowed = Inspect(context, recipe).Talents.Single(item => item.Pin.Id == "cap");
        Assert.True(allowed.Eligible);
        Assert.Equal(["base", "cap", "other"], allowed.PrerequisitePackage);
        var keys = context.Evidence.Select(item => item.Key).Distinct().ToDictionary(key => key.Id);
        var blocked = Inspect(context with { Conflicts = [new(keys["base"], keys["other"], "normative fixture")] }, recipe)
            .Talents.Single(item => item.Pin.Id == "cap");
        Assert.Contains("talent_incompatible:base/other", blocked.Diagnostics);
        Assert.False(blocked.Eligible);
    }

    internal static TalentDefinition Node(string id, int cost, params string[] prerequisites) =>
        new(id, $"Synthetic {id}", "fixture", cost, 1, prerequisites, "isolated fixture", "fixture", "v1", true, true);

    internal static CampaignState Campaign(params TalentDefinition[] talents) =>
        new(new Guid("00000000-0000-0000-0000-000000000001"), "Synthetic campaign", 1, [], [], [], [], [], [], [], [], [],
            TalentCatalog: talents, TalentRevisionHistory: []);

    internal static VerifiedTalentContext Context(CampaignState campaign)
    {
        var inspected = CatalogGateRules.Inspect(campaign);
        var evidence = (inspected.Value ?? []).Where(item => item.Entry.Key.Kind == CatalogDefinitionKind.Talent)
            .SelectMany(item => Enum.GetValues<CatalogGate>().Select(gate =>
                new CatalogGateEvidence(item.Entry.Key, gate, CatalogGateState.Confirmed, "independent synthetic fixture",
                    gate == CatalogGate.EligibilityAndKnowledge ? VerifiedTalentContext.Scope(campaign, "npc", "candidate-context") : null))).ToArray();
        return new(campaign, "npc", "candidate-context", evidence);
    }

    internal static CandidateMasteries Masteries() => CandidateMasteryGenerationTests.Value(CandidateMasteryGenerationTests.Build(new()));

    private static CandidateTalentEligibilityReport Inspect(VerifiedTalentContext context, CandidateTalentRecipe? recipe = null)
    {
        var result = CandidateTalentEligibility.Inspect(Masteries(), recipe ?? new(), context);
        Assert.True(result.IsSuccess, result.Error);
        return Assert.IsType<CandidateTalentEligibilityReport>(result.Value);
    }
}
