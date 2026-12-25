using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;
using static Dualidade.Tests.CandidateTalentEligibilityTests;

namespace Dualidade.Tests;

public sealed class CandidateTalentAuthorityTests
{
    private static ReviewedTalentGenerationPolicy Policy(CampaignState campaign, string id)
    {
        var key = CatalogGateRules.Inspect(campaign).Value!.Single(r => r.Entry.Key.Kind == CatalogDefinitionKind.Talent
            && r.Entry.Key.Id == id && r.Entry.Key.Version == campaign.TalentCatalog!.Single(t => t.Id == id).Version).Entry.Key;
        return new(key, Enum.GetValues<CatalogGate>().Where(g => g != CatalogGate.EligibilityAndKnowledge)
            .Select(g => new CatalogGateEvidence(key, g, CatalogGateState.Confirmed, "synthetic review:" + g)).ToArray(),
            1, 4, "synthetic eligibility review");
    }

    private static VerifiedTalentContext Resolve(CampaignState campaign, CandidateMasteries candidate,
        params ReviewedTalentGenerationPolicy[] policies)
    {
        var result = CandidateTalentAuthority.Resolve(campaign, candidate, policies);
        Assert.True(result.IsSuccess, result.Error);
        return Assert.IsType<VerifiedTalentContext>(result.Value);
    }

    [Fact]
    public void PublishedDefinitionWithoutTrustedPolicyCannotFillBudget()
    {
        var campaign = Campaign(Node("a", 4));
        var candidate = Masteries();
        var context = Resolve(campaign, candidate);
        Assert.Empty(context.Evidence);
        var result = CandidateTalentGeneration.Build(candidate, new(), context);
        Assert.Equal(FiniteSearchStatus.ProvenInfeasible, result.Status);
        Assert.Null(result.Build);
    }

    [Fact]
    public void IndependentlyReviewedSyntheticPolicyCanFillExactBudget()
    {
        var campaign = Campaign(Node("a", 1), Node("b", 3, "a"));
        var candidate = Masteries();
        var context = Resolve(campaign, candidate, Policy(campaign, "a"), Policy(campaign, "b"));
        Assert.Equal(16, context.Evidence.Count);
        var result = CandidateTalentGeneration.Build(candidate, new(), context);
        Assert.Equal(FiniteSearchStatus.ValidDomain, result.Status);
        var build = Assert.IsType<CandidateTalentBuild>(result.Build);
        Assert.Equal(4, build.Talents.Sum(t => t.Acquisition.Cost));
    }

    [Fact]
    public void AlteredDefinitionCannotBorrowEvidenceEvenWithSameIdAndVersion()
    {
        var campaign = Campaign(Node("a", 4));
        var policy = Policy(campaign, "a");
        var candidate = Masteries();
        var changed = campaign with { TalentCatalog = [campaign.TalentCatalog![0] with { Description = "changed" }] };
        Assert.Empty(Resolve(changed, candidate, policy).Evidence);
        var next = campaign with { TalentCatalog = [campaign.TalentCatalog![0] with { Version = "v2" }] };
        Assert.Empty(Resolve(next, candidate, policy).Evidence);
    }

    [Fact]
    public void PartialOrContradictoryStaticGatesCannotCreateContextualApproval()
    {
        var campaign = Campaign(Node("a", 4));
        var policy = Policy(campaign, "a");
        var candidate = Masteries();
        var partial = policy with { StaticEvidence = policy.StaticEvidence.Where(e => e.Gate != CatalogGate.TestedExecutor).ToArray() };
        var conflict = policy with
        {
            StaticEvidence = [.. policy.StaticEvidence, policy.StaticEvidence[0] with { State = CatalogGateState.Blocked }]
        };
        foreach (var entry in new[] { partial, conflict })
        {
            var context = Resolve(campaign, candidate, entry);
            Assert.DoesNotContain(context.Evidence, e => e.Gate == CatalogGate.EligibilityAndKnowledge);
            Assert.Null(CandidateTalentGeneration.Build(candidate, new(), context).Build);
        }
    }

    [Fact]
    public void InvalidScopeAndDuplicatePolicyFailClosed()
    {
        var campaign = Campaign(Node("a", 4));
        var candidate = Masteries();
        var policy = Policy(campaign, "a");
        Assert.Equal("invalid_talent_generation_policy", CandidateTalentAuthority.Resolve(campaign, candidate, [policy, policy]).Error);
        var injected = policy with
        {
            StaticEvidence = [.. policy.StaticEvidence, new(policy.Definition, CatalogGate.EligibilityAndKnowledge,
                CatalogGateState.Confirmed, "injected", "other-context")]
        };
        Assert.Equal("invalid_talent_generation_policy", CandidateTalentAuthority.Resolve(campaign, candidate, [injected]).Error);
        Assert.DoesNotContain(Resolve(campaign, candidate, policy with { MinimumLevel = 2 }).Evidence,
            e => e.Gate == CatalogGate.EligibilityAndKnowledge);
    }

    [Fact]
    public void ContextCannotBeReusedForDifferentBuildOfSameCandidate()
    {
        var campaign = Campaign(Node("a", 4));
        var candidate = Masteries();
        var context = Resolve(campaign, candidate, Policy(campaign, "a"));
        var changed = CandidateMasteryGenerationTests.Value(CandidateMasteryGenerationTests.Build(new(
            new Dictionary<string, MasteryRankPreference> { ["a"] = new(Fixed: 2), ["b"] = new(Fixed: 0) })));
        Assert.False(candidate.Masteries.Select(m => m.Progress).OrderBy(m => m.GroupId, StringComparer.Ordinal)
            .SequenceEqual(changed.Masteries.Select(m => m.Progress).OrderBy(m => m.GroupId, StringComparer.Ordinal)));
        Assert.Equal("candidate_talent_context_sheet_changed", CandidateTalentEligibility.Inspect(changed, new(), context).Error);
        var newContext = Resolve(campaign, changed, Policy(campaign, "a"));
        Assert.NotEqual(context.EligibilityContext, newContext.EligibilityContext);
    }
}
