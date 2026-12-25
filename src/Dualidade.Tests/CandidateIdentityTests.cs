using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Tests;

public sealed class CandidateIdentityTests
{
    [Fact]
    public void HumanMartialCanStartAtItsNaturalCap()
    {
        var candidate = Resolve(Request(level: 4, apparentRace: "traveler"));
        Assert.Equal(RacialOrigin.Human, candidate.RealIdentity.Origin);
        Assert.Equal("traveler", candidate.ApparentRace);
        Assert.Equal(CharacterClass.Martial, candidate.Class);
        Assert.Equal(4, candidate.Level);
        Assert.Equal(4, candidate.Cap);
    }

    [Fact]
    public void HumanSupernaturalRequiresLegitimateRelicOrVerifiedLoss()
    {
        var request = Request(characterClass: CharacterClass.Supernatural, level: 6);
        Assert.Equal("candidate_class_incompatible", CandidateIdentityRules.Resolve(request).Error);
        Assert.Equal("candidate_class_incompatible",
            CandidateIdentityRules.Resolve(request, evidence: Evidence(relic: new("narrative", true, Known: true))).Error);
        var lost = Resolve(request, Evidence() with { VerifiedRelicLoss = "verified loss event" });
        Assert.Null(lost.Relic);
        Assert.Equal("verified loss event", lost.VerifiedRelicLoss);
        Assert.Equal(6, lost.Cap);
        var active = Resolve(request, Evidence(relic: Access()));
        Assert.True(active.Relic?.LegitimateAccess);
        Assert.Equal("candidate_class_incompatible",
            CandidateIdentityRules.Resolve(request with { Class = CharacterClass.Martial }, evidence: Evidence(relic: Access())).Error);
    }

    [Theory]
    [InlineData(RacialOrigin.PureDemon)]
    [InlineData(RacialOrigin.PureGoddess)]
    public void PureOriginIsSupernaturalWithoutInventingAMechanicalTechnique(RacialOrigin origin)
    {
        var martial = Request(origin);
        Assert.Equal("candidate_class_incompatible", CandidateIdentityRules.Resolve(martial).Error);
        var candidate = Resolve(martial with { Class = CharacterClass.Supernatural, Level = 6 });
        var innate = Assert.IsType<CandidateTechniqueFacts>(candidate.Innate);
        Assert.True(innate.ExistsNarratively);
        Assert.False(innate.Known);
        Assert.False(innate.LegitimateAccess);
        Assert.False(innate.CompleteDefinition);
        Assert.False(innate.ImplementedExecutor);
        Assert.False(innate.AutomaticUseAuthorized);
        Assert.Equal(6, candidate.Cap);
    }

    [Fact]
    public void ProfileAndNaDoNotCreateAccessOrChangeWithLevel()
    {
        var evidence = Evidence() with { NarrativeThreat = "author-specified NA" };
        var first = Resolve(Request(apparentRace: "pure goddess"), evidence);
        var fourth = Resolve(Request(level: 4), evidence);
        Assert.Equal(RacialOrigin.Human, first.RealIdentity.Origin);
        Assert.Equal("pure goddess", first.ApparentRace);
        Assert.Equal(first.NarrativeThreat, fourth.NarrativeThreat);
        Assert.Equal("author-specified NA", first.NarrativeThreat);
        Assert.NotEqual(first.Level, fourth.Level);
        Assert.Null(Resolve(Request()).NarrativeThreat);
    }

    [Fact]
    public void ProspectiveProfaneRequiresExplicitAuthorAttributionAndBothLegitimateLinks()
    {
        var request = Request(RacialOrigin.Profane, CharacterClass.Supernatural);
        var evidence = Evidence(RacialOrigin.Profane, Access(), Access()) with { Profane = "author grant" };
        Assert.Equal("candidate_exception_outside_ordinary_selection", CandidateIdentityRules.Resolve(request, evidence: evidence).Error);
        Assert.Equal("candidate_exception_unverified",
            CandidateIdentityRules.Resolve(request, IdentitySelection.AuthorAssigned, evidence with { Profane = null }).Error);
        Assert.Equal("candidate_profane_requires_innate_and_relic",
            CandidateIdentityRules.Resolve(request, IdentitySelection.AuthorAssigned, evidence with { Relic = null }).Error);
        var accepted = Resolve(request, evidence, IdentitySelection.AuthorAssigned);
        Assert.Equal(CharacterClass.Supernatural, accepted.Class);
        Assert.Equal(RacialForm.Unknown, accepted.RacialAccess.Form);
    }

    [Theory]
    [InlineData(CandidateIdentityException.FirstEcho)]
    [InlineData(CandidateIdentityException.Avatar)]
    [InlineData(CandidateIdentityException.Immortal)]
    public void ExceptionalStatesAreUnavailableToOrdinarySelectionEvenWithEvidence(CandidateIdentityException exception)
    {
        var request = Request(characterClass: exception == CandidateIdentityException.Immortal
            ? CharacterClass.Supernatural : CharacterClass.Martial) with
        { Exceptions = exception };
        Assert.Equal("candidate_exception_outside_ordinary_selection",
            CandidateIdentityRules.Resolve(request, evidence: Exceptional()).Error);
        Assert.Equal("candidate_exception_unverified",
            CandidateIdentityRules.Resolve(request, IdentitySelection.AuthorAssigned).Error);
        Assert.Equal(exception, Resolve(request, Exceptional(), IdentitySelection.AuthorAssigned).Exceptions);
    }

    [Fact]
    public void ConfirmedEchoAndAvatarUnlockAuthoritativeCapsWhileImmortalAloneDoesNot()
    {
        var martial = Request(level: 6);
        var supernatural = Request(characterClass: CharacterClass.Supernatural, level: 10);
        var evidence = Exceptional() with { Relic = null };
        Assert.Equal("candidate_level_above_cap", CandidateIdentityRules.Resolve(martial).Error);
        Assert.Equal(6, Resolve(martial with { Exceptions = CandidateIdentityException.FirstEcho }, evidence, IdentitySelection.AuthorAssigned).Cap);
        Assert.Equal(10, Resolve(supernatural with { Exceptions = CandidateIdentityException.Avatar },
            Exceptional() with { Relic = Access() }, IdentitySelection.AuthorAssigned).Cap);
        Assert.Equal("candidate_class_incompatible", CandidateIdentityRules.Resolve(
            martial with { Exceptions = CandidateIdentityException.Immortal }, evidence: evidence,
            selection: IdentitySelection.AuthorAssigned).Error);
        var immortal = supernatural with { Level = 6, Exceptions = CandidateIdentityException.Immortal };
        var resolved = Resolve(immortal, evidence, IdentitySelection.AuthorAssigned);
        Assert.Equal(6, resolved.Cap);
        var innate = Assert.IsType<CandidateTechniqueFacts>(resolved.Innate);
        Assert.True(innate.ExistsNarratively);
        Assert.False(innate.LegitimateAccess);
        Assert.Equal("candidate_level_above_cap", CandidateIdentityRules.Resolve(
            immortal with { Level = 7 }, IdentitySelection.AuthorAssigned, evidence).Error);
        var over = supernatural with { Level = 11, Exceptions = CandidateIdentityException.Avatar };
        Assert.Equal("candidate_level_above_cap",
            CandidateIdentityRules.Resolve(over, IdentitySelection.AuthorAssigned, Exceptional() with { Relic = Access() }).Error);
    }

    [Fact]
    public void HumanInnateRequiresExplicitVerifiedImmortalException()
    {
        var request = Request(characterClass: CharacterClass.Supernatural, level: 6);
        var evidence = Evidence(innate: Access());
        var verified = evidence with { Immortal = "author grant" };
        var immortal = request with { Exceptions = CandidateIdentityException.Immortal };

        Assert.Equal("candidate_human_requires_relic_basis",
            CandidateIdentityRules.Resolve(request, evidence: evidence).Error);
        Assert.Equal("candidate_human_requires_relic_basis",
            CandidateIdentityRules.Resolve(request, IdentitySelection.AuthorAssigned, evidence).Error);
        Assert.Equal("candidate_human_requires_relic_basis",
            CandidateIdentityRules.Resolve(request, IdentitySelection.AuthorAssigned, verified).Error);
        Assert.Equal("candidate_exception_unverified",
            CandidateIdentityRules.Resolve(immortal, IdentitySelection.AuthorAssigned, evidence).Error);
        Assert.Equal("candidate_exception_unverified",
            CandidateIdentityRules.Resolve(immortal, IdentitySelection.AuthorAssigned, verified with { Immortal = " " }).Error);
        Assert.Equal("invalid_candidate_identity_evidence",
            CandidateIdentityRules.Resolve(immortal, IdentitySelection.AuthorAssigned, verified with { CandidateId = "other" }).Error);
        Assert.Equal("candidate_exception_outside_ordinary_selection",
            CandidateIdentityRules.Resolve(immortal, evidence: verified).Error);

        var resolved = Resolve(immortal, verified, IdentitySelection.AuthorAssigned);
        Assert.Equal(RacialOrigin.Human, resolved.RealIdentity.Origin);
        Assert.Equal(CharacterClass.Supernatural, resolved.Class);
        Assert.Equal(6, resolved.Cap);
        Assert.Equal(CandidateIdentityException.Immortal, resolved.Exceptions);
        Assert.Equal(verified.Immortal, resolved.ImmortalEvidence);
        Assert.Equal(evidence.Innate, resolved.Innate);
        Assert.Null(resolved.Relic);
    }

    [Fact]
    public void AvatarOriginAndAcquisitionAreValidatedByTheEngine()
    {
        var pure = Request(RacialOrigin.PureGoddess, CharacterClass.Supernatural)
            with
        { Exceptions = CandidateIdentityException.Avatar };
        Assert.Equal("avatar_origin_not_confirmed", CandidateIdentityRules.Resolve(pure, IdentitySelection.AuthorAssigned,
            Exceptional() with { Origin = RacialOrigin.PureGoddess, Relic = null }).Error);
        var human = Request() with { Exceptions = CandidateIdentityException.Avatar };
        var malformed = Exceptional() with { Avatar = new(Guid.Empty, "birth", "author grant") };
        Assert.Equal("invalid_avatar_acquisition",
            CandidateIdentityRules.Resolve(human, IdentitySelection.AuthorAssigned, malformed).Error);
    }

    [Fact]
    public void EvidenceIsBoundToCandidateAndFactsCannotClaimAnExecutorWithoutDefinition()
    {
        Assert.Equal("invalid_candidate_identity_evidence",
            CandidateIdentityRules.Resolve(Request(), evidence: Evidence() with { CandidateId = "other" }).Error);
        Assert.Equal("invalid_candidate_identity_evidence", CandidateIdentityRules.Resolve(Request(),
            evidence: Evidence(relic: new("test", true, ImplementedExecutor: true))).Error);
        Assert.Equal("invalid_candidate_identity_evidence", CandidateIdentityRules.Resolve(Request(),
            evidence: Evidence(relic: new("test", true, AutomaticUseAuthorized: true))).Error);
    }

    [Theory]
    [InlineData(HybridStage.Unawareness, AscensionBudgetKind.Manual, null)]
    [InlineData(HybridStage.Conflict, AscensionBudgetKind.Finite, 3)]
    [InlineData(HybridStage.Coexistence, AscensionBudgetKind.Finite, 6)]
    [InlineData(HybridStage.Acceptance, AscensionBudgetKind.Finite, 10)]
    [InlineData(HybridStage.Assimilation, AscensionBudgetKind.Unlimited, null)]
    public void AuthorizedHybridStagesReuseTheEngineWithoutStartingAForm(
        HybridStage stage, AscensionBudgetKind kind, int? maximum)
    {
        var request = Hybrid(stage);
        var authority = HybridEvidence(stage, stage == HybridStage.Acceptance ? [] : null);
        var candidate = Resolve(request, authority);
        Assert.Equal(stage, candidate.RealIdentity.Stage);
        Assert.Equal(kind, candidate.AscensionBudget.Kind);
        Assert.Equal(maximum, candidate.AscensionBudget.MaximumRounds);
        Assert.Null(candidate.AscensionBudget.RemainingRounds);
        Assert.Equal(stage == HybridStage.Assimilation, candidate.PermanentAssimilation);
        Assert.Equal(stage switch
        {
            HybridStage.Assimilation => RacialForm.AssimilatedDemonic,
            HybridStage.Unawareness => RacialForm.Unknown,
            _ => RacialForm.Human
        }, candidate.RacialAccess.Form);
    }

    [Fact]
    public void HybridStagesAndAcceptanceChoicesRequireLegitimateEvidence()
    {
        var acceptance = Hybrid(HybridStage.Acceptance);
        Assert.Equal("candidate_hybrid_stage_unverified", CandidateIdentityRules.Resolve(acceptance).Error);
        Assert.Equal("candidate_hybrid_stage_unverified", CandidateIdentityRules.Resolve(acceptance,
            evidence: HybridEvidence(HybridStage.Conflict)).Error);
        Assert.Equal("candidate_acceptance_selection_unverified", CandidateIdentityRules.Resolve(acceptance,
            evidence: HybridEvidence(HybridStage.Acceptance)).Error);
        Assert.Equal("invalid_acceptance_capacities", CandidateIdentityRules.Resolve(acceptance,
            evidence: HybridEvidence(HybridStage.Acceptance, [new("capacity", "author", 501)])).Error);
        Assert.Equal("invalid_acceptance_capacities", CandidateIdentityRules.Resolve(Hybrid(HybridStage.Conflict),
            evidence: HybridEvidence(HybridStage.Conflict, [])).Error);
        var unknown = HybridEvidence(HybridStage.Assimilation) with
        {
            HybridStage = new(new(RacialOrigin.Hybrid, null, HybridStage.Assimilation, "author"))
        };
        var assimilation = Hybrid(HybridStage.Assimilation) with { Nature = null };
        Assert.Equal("candidate_assimilation_form_unverified", CandidateIdentityRules.Resolve(assimilation, evidence: unknown).Error);
    }

    [Fact]
    public void NarrativeUnawarenessRequiresExplicitOptInWithoutResolvingRacialAccess()
    {
        var candidate = Resolve(Hybrid(HybridStage.Unawareness), HybridEvidence(HybridStage.Unawareness));
        Assert.False(CandidateIdentityRules.OrdinaryMartialWithoutPowers(candidate, allowHybrid: true, allowAdvancedHybrid: true));
        Assert.True(CandidateIdentityRules.OrdinaryMartialWithoutPowers(candidate, allowHybrid: true, allowNarrativeUnawareness: true));
        Assert.False(CandidateIdentityRules.OrdinaryMartialWithoutPowers(candidate, allowNarrativeUnawareness: true));
        Assert.Equal(RacialForm.Unknown, candidate.RacialAccess.Form);
        Assert.Equal(RacialEligibility.Unknown, candidate.RacialAccess.Vox);
        Assert.Equal(AscensionBudgetKind.Manual, candidate.AscensionBudget.Kind);
    }

    [Fact]
    public void AdvancedHybridMaterializationRequiresExplicitEmptySelectionAndOptIn()
    {
        foreach (var stage in new[] { HybridStage.Acceptance, HybridStage.Assimilation })
        {
            var empty = Resolve(Hybrid(stage), HybridEvidence(stage, []));
            Assert.False(CandidateIdentityRules.OrdinaryMartialWithoutPowers(empty));
            Assert.False(CandidateIdentityRules.OrdinaryMartialWithoutPowers(empty, allowHybrid: true));
            Assert.True(CandidateIdentityRules.OrdinaryMartialWithoutPowers(empty, allowHybrid: true, allowAdvancedHybrid: true));
            var selected = Resolve(Hybrid(stage), HybridEvidence(stage, [new("capacity", "author", 500)]));
            Assert.False(CandidateIdentityRules.OrdinaryMartialWithoutPowers(selected, allowHybrid: true, allowAdvancedHybrid: true));
        }
        var unknown = Resolve(Hybrid(HybridStage.Assimilation), HybridEvidence(HybridStage.Assimilation));
        Assert.False(CandidateIdentityRules.OrdinaryMartialWithoutPowers(unknown, allowHybrid: true, allowAdvancedHybrid: true));
    }

    [Fact]
    public void HybridLegitimateTechniqueAccessCanEstablishSupernaturalClassIndependentlyOfStage()
    {
        var request = Hybrid(HybridStage.Coexistence) with { Class = CharacterClass.Supernatural, Level = 6 };
        var authority = HybridEvidence(HybridStage.Coexistence);
        Assert.Equal("candidate_class_incompatible", CandidateIdentityRules.Resolve(request, evidence: authority).Error);
        var withAccess = authority with { Innate = Access() };
        var candidate = Resolve(request, withAccess);
        Assert.Equal(6, candidate.Cap);
        Assert.True(candidate.Innate?.LegitimateAccess);
    }

    [Fact]
    public void ResolutionCopiesStageSelectionAndDoesNotMutateOrAuthorizeCanonicalState()
    {
        var original = SheetRules.Create();
        var attribute = original.Attributes[0];
        AcceptanceCapacity[] choices = [new("capacity", "author", 500)];
        var authority = HybridEvidence(HybridStage.Acceptance, choices);
        var candidate = Resolve(Hybrid(HybridStage.Acceptance), authority);

        Assert.Equal(attribute, original.Attributes[0]);
        Assert.Null(original.ManagedAccess);
        Assert.Null(original.ConventionalAscensionActive);
        Assert.Equal("capacity", Assert.Single(choices).Name);
        choices[0] = new("mutated after preview", "author", 10);
        Assert.Equal("capacity", Assert.Single(candidate.AcceptanceCapacities!).Name);
        Assert.Null(candidate.Innate);
        Assert.Null(candidate.Relic);
    }

    [Fact]
    public void IdentityConditioningPreservesJointWeightsExclusionsAndExactQuotas()
    {
        var domain = CandidateIdentityConditioning.Build(IdentityAxes(), Decode);
        Assert.Equal(FiniteSearchStatus.ValidDomain, domain.Distribution.Status);
        Assert.Equal(new System.Numerics.BigInteger(7), domain.Distribution.ValidMass!.Numerator);
        Assert.Equal(new System.Numerics.BigInteger(20), domain.Distribution.ValidMass.Denominator);
        var demon = Assert.Single(domain.Distribution.Combinations,
            row => row.Choices["origin"] == "demon" && row.Choices["level"] == "4");
        Assert.Equal(new System.Numerics.BigInteger(3), demon.Requested.Numerator);
        Assert.Equal(new System.Numerics.BigInteger(20), demon.Requested.Denominator);
        Assert.True(demon.Effective!.Numerator.IsZero);
        Assert.Equal(["candidate-identity"], demon.Exclusions);
        Assert.Equal("candidate_class_incompatible", domain.Resolutions[demon].Error);
        var sample = domain.Distribution.Sample(new GenerationSeed(7, 1, "rules", "catalog", "template")
            .CreateStream("synthetic", 0, "identity"));
        Assert.Equal(4, domain.Resolutions[sample].Value!.Level);
        var exact = ExactComposition.Solve(domain.Distribution, 10, [new("origin", "human", 7), new("origin", "demon", 3)]);
        Assert.Equal(FiniteSearchStatus.ProvenInfeasible, exact.Status);
    }

    [Fact]
    public void IdentityConditioningNeverRepairsAnInvalidLockAndPropagatesTheLimit()
    {
        var locked = CandidateIdentityConditioning.Build(IdentityAxes(), Decode,
            locks: new Dictionary<string, string> { ["level"] = "5" });
        Assert.Equal(FiniteSearchStatus.ProvenInfeasible, locked.Distribution.Status);
        Assert.Contains(locked.Distribution.Combinations,
            row => row.Choices["level"] == "4" && row.Exclusions.Contains("lock/level"));
        Assert.Contains(locked.Resolutions, pair => pair.Value.Error == "candidate_level_above_cap");

        var invalidLock = CandidateIdentityConditioning.Build(IdentityAxes(), Decode,
            locks: new Dictionary<string, string> { ["level"] = "9" });
        Assert.Equal(FiniteSearchStatus.InvalidConfiguration, invalidLock.Distribution.Status);
        var budget = CandidateIdentityConditioning.Build(IdentityAxes(),
            _ => throw new InvalidOperationException("outside budget"), combinationLimit: 3);
        Assert.Equal(FiniteSearchStatus.ComputationalLimit, budget.Distribution.Status);
        Assert.Empty(budget.Resolutions);
    }

    [Fact]
    public void ConditionedIdentityDoesNotDrawAnAuthorOnlyException()
    {
        var domain = CandidateIdentityConditioning.Build([new("echo", [new("ordinary", 3), new("exception", 1)])],
            choices => Request() with
            {
                Exceptions = choices["echo"] == "exception" ? CandidateIdentityException.FirstEcho : CandidateIdentityException.None
            }, _ => Exceptional());
        Assert.Equal(FiniteSearchStatus.ValidDomain, domain.Distribution.Status);
        var exception = Assert.Single(domain.Distribution.Combinations, row => row.Choices["echo"] == "exception");
        Assert.True(exception.Effective!.Numerator.IsZero);
        Assert.Equal("candidate_exception_outside_ordinary_selection", domain.Resolutions[exception].Error);
    }

    [Fact]
    public void IdentityConditioningReplaysTheSameSamplesWithTheAxesReordered()
    {
        FiniteChoiceAxis[] axes = [new("origin", [new("human", 7), new("demon", 3)]), new("level", [new("3", 1), new("4", 1)])];
        var first = CandidateIdentityConditioning.Build(axes, DecodeLevel);
        var reordered = axes.Reverse().Select(axis => axis with { Choices = axis.Choices.Reverse().ToArray() });
        var second = CandidateIdentityConditioning.Build(reordered, DecodeLevel);
        Assert.Equal(first.Distribution.Marginals, second.Distribution.Marginals);
        var seed = new GenerationSeed(7, 1, "rules", "catalog", "template");
        var left = seed.CreateStream("synthetic", 0, "identity");
        var right = seed.CreateStream("synthetic", 0, "identity");
        for (var index = 0; index < 64; index++)
        {
            var a = first.Distribution.Sample(left);
            var b = second.Distribution.Sample(right);
            Assert.Equal(a.Choices.ToArray(), b.Choices.ToArray());
            Assert.Equal(first.Resolutions[a].Value!.Level, second.Resolutions[b].Value!.Level);
        }
        Assert.Equal(left.NextUInt64(), right.NextUInt64());

        static CandidateIdentityRequest DecodeLevel(IReadOnlyDictionary<string, string> choices) =>
            Request(choices["origin"] == "human" ? RacialOrigin.Human : RacialOrigin.PureDemon,
                level: choices["level"] == "3" ? 3 : 4);
    }

    private static CandidateIdentityRequest Hybrid(HybridStage stage) =>
        Request(RacialOrigin.Hybrid) with { Nature = RacialEnergyNature.Demonic, Stage = stage };

    private static VerifiedCandidateIdentity HybridEvidence(HybridStage stage, AcceptanceCapacity[]? choices = null) =>
        Evidence(RacialOrigin.Hybrid) with
        {
            HybridStage = new(new(RacialOrigin.Hybrid, RacialEnergyNature.Demonic, stage, "author"), choices)
        };

    private static FiniteChoiceAxis[] IdentityAxes() =>
        [new("origin", [new("human", 7), new("demon", 3)]), new("level", [new("4", 1), new("5", 1)])];

    private static CandidateIdentityRequest Decode(IReadOnlyDictionary<string, string> choices) =>
        Request(choices["origin"] == "human" ? RacialOrigin.Human : RacialOrigin.PureDemon,
            level: choices["level"] == "4" ? 4 : 5);

    private static CandidateIdentityRequest Request(RacialOrigin origin = RacialOrigin.Human,
        CharacterClass characterClass = CharacterClass.Martial, int level = 1, string apparentRace = "") =>
        new("candidate", origin, characterClass, level, apparentRace);

    private static VerifiedCandidateIdentity Evidence(RacialOrigin origin = RacialOrigin.Human,
        CandidateTechniqueFacts? innate = null, CandidateTechniqueFacts? relic = null) =>
        new("candidate", origin, "trusted fixture", innate, relic);

    private static CandidateTechniqueFacts Access() => new("verified access", true, LegitimateAccess: true);

    private static VerifiedCandidateIdentity Exceptional() => Evidence() with
    {
        Avatar = new(new Guid("00000000-0000-0000-0000-000000000001"), "birth", "author grant"),
        FirstEcho = "verified event",
        Immortal = "author grant"
    };

    private static ResolvedCandidateIdentity Resolve(CandidateIdentityRequest request, VerifiedCandidateIdentity? evidence = null,
        IdentitySelection selection = IdentitySelection.Ordinary)
    {
        var resolved = CandidateIdentityRules.Resolve(request, selection, evidence);
        Assert.True(resolved.IsSuccess, resolved.Error);
        return Assert.IsType<ResolvedCandidateIdentity>(resolved.Value);
    }
}
