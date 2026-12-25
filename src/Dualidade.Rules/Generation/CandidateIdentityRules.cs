using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

[Flags]
public enum CandidateIdentityException { None = 0, FirstEcho = 1, Avatar = 2, Immortal = 4 }

public enum IdentitySelection { Ordinary, AuthorAssigned }

public sealed record CandidateIdentityRequest(string CandidateId, RacialOrigin Origin, CharacterClass Class, int Level,
    string ApparentRace = "", RacialEnergyNature? Nature = null, HybridStage? Stage = null,
    CandidateIdentityException Exceptions = CandidateIdentityException.None);

public sealed record CandidateTechniqueFacts(string Source, bool ExistsNarratively, bool Known = false,
    bool LegitimateAccess = false, bool CompleteDefinition = false, bool ImplementedExecutor = false,
    bool AutomaticUseAuthorized = false);

public sealed record VerifiedCandidateStage(RacialIdentity Identity, IReadOnlyList<AcceptanceCapacity>? AcceptanceCapacities = null);

// Server-side evidence after provenance and entitlement checks. Never populate this from recipe declarations.
public sealed record VerifiedCandidateIdentity(string CandidateId, RacialOrigin Origin, string Source,
    CandidateTechniqueFacts? Innate = null, CandidateTechniqueFacts? Relic = null, string? VerifiedRelicLoss = null,
    AvatarAcquisition? Avatar = null, string? FirstEcho = null, string? Immortal = null,
    string? Profane = null, string? NarrativeThreat = null, VerifiedCandidateStage? HybridStage = null);

public sealed record ResolvedCandidateIdentity(RacialIdentity RealIdentity, string ApparentRace,
    CharacterClass Class, int Level, int Cap, string? NarrativeThreat, CandidateIdentityException Exceptions,
    CandidateTechniqueFacts? Innate, CandidateTechniqueFacts? Relic, string? VerifiedRelicLoss,
    RacialAccessAssessment RacialAccess, AscensionBudget AscensionBudget,
    IReadOnlyList<AcceptanceCapacity>? AcceptanceCapacities, bool PermanentAssimilation,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AvatarAcquisition? AvatarEvidence = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? FirstEchoEvidence = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? ImmortalEvidence = null);

public static class CandidateIdentityRules
{
    public static bool OrdinaryMartialWithoutPowers(ResolvedCandidateIdentity identity, bool allowHybrid = false,
        bool allowAdvancedHybrid = false, bool allowNarrativeUnawareness = false)
    {
        if (identity.Class != CharacterClass.Martial || identity.Exceptions != CandidateIdentityException.None
            || identity.Innate is not null || identity.Relic is not null || identity.VerifiedRelicLoss is not null)
            return false;
        if (identity.RealIdentity.Origin == RacialOrigin.Human)
            return !identity.PermanentAssimilation;
        if (!allowHybrid || identity.RealIdentity is not
            { Origin: RacialOrigin.Hybrid, Nature: RacialEnergyNature.Demonic or RacialEnergyNature.Divine })
            return false;
        return identity.RealIdentity.Stage switch
        {
            HybridStage.Unawareness => allowNarrativeUnawareness && !identity.PermanentAssimilation
                && identity.RacialAccess.Form == RacialForm.Unknown && identity.AscensionBudget.Kind == AscensionBudgetKind.Manual
                && identity.AcceptanceCapacities is null,
            HybridStage.Conflict or HybridStage.Coexistence => !identity.PermanentAssimilation
                && identity.RacialAccess.Form == RacialForm.Human && identity.AcceptanceCapacities is null,
            HybridStage.Acceptance => allowAdvancedHybrid && !identity.PermanentAssimilation
                && identity.RacialAccess.Form == RacialForm.Human && identity.AcceptanceCapacities is { Count: 0 },
            HybridStage.Assimilation => allowAdvancedHybrid && identity.PermanentAssimilation
                && identity.AcceptanceCapacities is { Count: 0 }
                && identity.RacialAccess.Form is RacialForm.AssimilatedDemonic or RacialForm.AssimilatedDivine,
            _ => false
        };
    }

    // The pure origin proves existence, not a particular technique, knowledge or executor.
    public static bool OrdinaryPureWithUndefinedInnate(ResolvedCandidateIdentity identity) =>
        identity.Class == CharacterClass.Supernatural && identity.Exceptions == CandidateIdentityException.None
        && identity.RealIdentity.Origin is RacialOrigin.PureDemon or RacialOrigin.PureGoddess
        && identity.RealIdentity.Stage is null && !identity.PermanentAssimilation
        && identity.RacialAccess.Form is RacialForm.Demonic or RacialForm.Divine
        && identity.Relic is null && identity.VerifiedRelicLoss is null && identity.AcceptanceCapacities is null
        && identity.Innate is
        {
            ExistsNarratively: true, Known: false, LegitimateAccess: false,
            CompleteDefinition: false, ImplementedExecutor: false, AutomaticUseAuthorized: false
        };

    private const CandidateIdentityException KnownExceptions =
        CandidateIdentityException.FirstEcho | CandidateIdentityException.Avatar | CandidateIdentityException.Immortal;

    public static Result<ResolvedCandidateIdentity> Resolve(CandidateIdentityRequest request,
        IdentitySelection selection = IdentitySelection.Ordinary, VerifiedCandidateIdentity? evidence = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Enum.IsDefined(selection) || !Enum.IsDefined(request.Class) || request.Level < 1
            || string.IsNullOrWhiteSpace(request.CandidateId) || request.ApparentRace is null
            || (request.Exceptions & ~KnownExceptions) != 0)
            return Fail("invalid_candidate_identity_request");

        if (evidence is not null && (evidence.CandidateId != request.CandidateId || evidence.Origin != request.Origin
            || !HasSource(evidence.Source) || !ValidTechniqueFacts(evidence.Innate) || !ValidTechniqueFacts(evidence.Relic)
            || evidence.VerifiedRelicLoss is not null && !HasSource(evidence.VerifiedRelicLoss)
            || evidence.NarrativeThreat is not null && string.IsNullOrWhiteSpace(evidence.NarrativeThreat)))
            return Fail("invalid_candidate_identity_evidence");

        var exceptionError = ValidateExceptions(request, selection, evidence);
        if (exceptionError is not null)
            return Fail(exceptionError);

        var identity = new RacialIdentity(request.Origin, request.Nature, request.Stage, evidence?.Source ?? "D09-02a");
        var identityValidation = RacialIdentityRules.Validate(identity);
        if (!identityValidation.IsSuccess)
            return Fail(identityValidation.Error!);
        var stage = evidence?.HybridStage;
        if (request.Origin == RacialOrigin.Hybrid)
        {
            if (request.Stage is null || stage?.Identity is null || !RacialIdentityRules.Validate(stage.Identity).IsSuccess
                || stage.Identity.Origin != request.Origin || stage.Identity.Stage != request.Stage
                || stage.Identity.Nature != request.Nature)
                return Fail("candidate_hybrid_stage_unverified");
            identity = stage.Identity;
        }
        else if (stage is not null)
        {
            return Fail("candidate_hybrid_stage_unexpected");
        }

        var immortal = request.Exceptions.HasFlag(CandidateIdentityException.Immortal);
        // The ordinary generator still has no human Innate route. The verified historical
        // condition proves narrative existence and class, not a definition or a registered asset.
        if (immortal && request.Origin is not (RacialOrigin.Human or RacialOrigin.Hybrid))
            return Fail("generation_immortal_origin_unsupported");
        var innate = evidence?.Innate;
        if (immortal)
        {
            if (innate is { ExistsNarratively: false })
                return Fail("candidate_innate_contradicts_immortality");
            innate ??= new(evidence!.Immortal!, ExistsNarratively: true);
        }
        var relic = evidence?.Relic;
        var lostRelic = evidence?.VerifiedRelicLoss;
        var innateAccess = innate?.LegitimateAccess == true;
        var relicAccess = relic?.LegitimateAccess == true;
        var pure = request.Origin is RacialOrigin.PureDemon or RacialOrigin.PureGoddess;
        if (pure)
        {
            if (innate is { ExistsNarratively: false })
                return Fail("candidate_innate_contradicts_pure_origin");
            innate ??= new("D09-012", ExistsNarratively: true);
        }

        if (request.Origin == RacialOrigin.Human && innateAccess && !immortal)
            return Fail("candidate_human_requires_relic_basis");
        if (request.Origin == RacialOrigin.Profane && (!innateAccess || !relicAccess))
            return Fail("candidate_profane_requires_innate_and_relic");

        // Project only the fields consumed by the authoritative rules. This value never leaves preview resolution.
        var historical = pure || immortal || lostRelic is not null ? CharacterClass.Supernatural : CharacterClass.Martial;
        var sheet = new SheetState(new(), new(Access: new(FirstEcho: request.Exceptions.HasFlag(CandidateIdentityException.FirstEcho))),
            request.Level, 0, [], [], [], [], [], null, null, false, false,
            ManagedAccess: new(innateAccess, relicAccess), HistoricalClass: historical, RacialIdentity: identity,
            AvatarAcquisition: request.Exceptions.HasFlag(CandidateIdentityException.Avatar) ? evidence?.Avatar : null);

        var avatar = AvatarAcquisitionRules.Validate(sheet);
        if (!avatar.IsSuccess)
            return Fail(avatar.Error!);

        var actualClass = SheetRules.Class(sheet);
        if (actualClass != request.Class)
            return Fail("candidate_class_incompatible");
        if (SheetRules.Cap(sheet) is not { } cap || request.Level > cap)
            return Fail("candidate_level_above_cap");

        return ResolveStage(request, evidence, sheet, cap, innate, relic);
    }

    private static Result<ResolvedCandidateIdentity> ResolveStage(CandidateIdentityRequest request,
        VerifiedCandidateIdentity? evidence, SheetState sheet, int cap,
        CandidateTechniqueFacts? innate, CandidateTechniqueFacts? relic)
    {
        var capacities = evidence?.HybridStage?.AcceptanceCapacities?.ToArray();
        if (request.Stage == HybridStage.Acceptance && capacities is null)
            return Fail("candidate_acceptance_selection_unverified");

        sheet = sheet with
        {
            AcceptanceCapacities = capacities,
            ConventionalAscensionActive = request.Stage is HybridStage.Conflict or HybridStage.Coexistence or HybridStage.Acceptance
                ? false : null
        };
        var acceptance = AcceptanceCapacityRules.Validate(sheet);
        if (!acceptance.IsSuccess)
            return Fail(acceptance.Error!);
        var ascension = AscensionBudgetRules.Validate(sheet);
        if (!ascension.IsSuccess)
            return Fail(ascension.Error!);

        var access = RacialAccessRules.Inspect(sheet);
        if (request.Stage == HybridStage.Assimilation && access.Form == RacialForm.Unknown)
            return Fail("candidate_assimilation_form_unverified");
        if (request.Origin is (RacialOrigin.Human or RacialOrigin.PureDemon or RacialOrigin.PureGoddess)
            && access.Form == RacialForm.Unknown)
            return Fail("candidate_racial_nature_incompatible");

        return Result<ResolvedCandidateIdentity>.Success(new(sheet.RacialIdentity!, request.ApparentRace, request.Class,
            request.Level, cap, evidence?.NarrativeThreat, request.Exceptions, innate, relic, evidence?.VerifiedRelicLoss,
            access, AscensionBudgetRules.Describe(sheet), capacities is null ? null : Array.AsReadOnly(capacities),
            request.Stage == HybridStage.Assimilation, sheet.AvatarAcquisition,
            request.Exceptions.HasFlag(CandidateIdentityException.FirstEcho) ? evidence?.FirstEcho : null,
            request.Exceptions.HasFlag(CandidateIdentityException.Immortal) ? evidence?.Immortal : null));
    }

    private static string? ValidateExceptions(CandidateIdentityRequest request, IdentitySelection selection,
        VerifiedCandidateIdentity? evidence)
    {
        var profane = request.Origin == RacialOrigin.Profane;
        if (selection == IdentitySelection.Ordinary && (profane || request.Exceptions != CandidateIdentityException.None))
            return "candidate_exception_outside_ordinary_selection";
        if (profane && !HasSource(evidence?.Profane)
            || request.Exceptions.HasFlag(CandidateIdentityException.FirstEcho) && !HasSource(evidence?.FirstEcho)
            || request.Exceptions.HasFlag(CandidateIdentityException.Avatar) && evidence?.Avatar is null
            || request.Exceptions.HasFlag(CandidateIdentityException.Immortal) && !HasSource(evidence?.Immortal))
            return "candidate_exception_unverified";
        return null;
    }

    private static bool ValidTechniqueFacts(CandidateTechniqueFacts? facts) => facts is null
        || HasSource(facts.Source)
            && (facts.ExistsNarratively || !(facts.Known || facts.LegitimateAccess || facts.CompleteDefinition))
            && (!facts.ImplementedExecutor || facts.CompleteDefinition)
            && (!facts.AutomaticUseAuthorized || facts.Known && facts.LegitimateAccess && facts.ImplementedExecutor);

    private static bool HasSource(string? source) => !string.IsNullOrWhiteSpace(source);
    private static Result<ResolvedCandidateIdentity> Fail(string error) => Result<ResolvedCandidateIdentity>.Fail(error);
}
