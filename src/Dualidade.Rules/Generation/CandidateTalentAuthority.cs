using System.Security.Cryptography;
using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Trusted server inputs only. No registry is populated by this module; a reference is
// not verified by its mere presence. A reviewed source must supply each independent gate.
// Narrow ordinary candidates only; hybrid stages, pure narrative Innates and prospective Relics require explicit policy opt-in.
public sealed record ReviewedTalentGenerationPolicy(CatalogDefinitionKey Definition,
    IReadOnlyList<CatalogGateEvidence> StaticEvidence, int MinimumLevel, int MaximumLevel, string EligibilityReference, bool AllowInactiveHybrid = false,
    bool AllowAdvancedHybrid = false, bool AllowPureNarrativeInnate = false, bool AllowNarrativeUnawareness = false,
    bool AllowProspectiveRelic = false, bool AllowProspectiveProfane = false, bool AllowProspectiveAvatar = false,
    bool AllowProspectiveFirstEcho = false, bool AllowProspectiveImmortal = false, bool RequireVoxEligibility = false,
    // O requisito tipado é conferido na ficha do candidato, na elegibilidade e outra vez na compra.
    bool AllowTypedRequirements = false);

public static class CandidateTalentAuthority
{
    internal static string SheetFingerprint(CandidateMasteries candidate)
    {
        var sheet = candidate.Project();
        var identity = candidate.Skills.Attributes.Identity;
        // A projected sheet does not contain the prospective Relic, Avatar, historical Echo or Immortal declaration. Seal their provenance as well,
        // without changing the legacy fingerprint for ordinary candidates without a Relic.
        var bytes = identity.Relic is null && identity.AvatarEvidence is null && identity.FirstEchoEvidence is null && identity.ImmortalEvidence is null ? JsonSerializer.SerializeToUtf8Bytes(sheet)
            : JsonSerializer.SerializeToUtf8Bytes(new { Sheet = sheet, Identity = identity });
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    public static Result<VerifiedTalentContext> Resolve(CampaignState campaign, CandidateMasteries candidate,
        IReadOnlyList<ReviewedTalentGenerationPolicy> policies, InitialCandidateRelicPlan? prospectiveRelic = null,
        InitialProfanePlan? prospectiveProfane = null, InitialAvatarPlan? prospectiveAvatar = null,
        InitialFirstEchoPlan? prospectiveFirstEcho = null, InitialImmortalPlan? prospectiveImmortal = null) =>
        ResolveCore(campaign, candidate, policies, false, prospectiveRelic, prospectiveProfane, prospectiveAvatar, prospectiveFirstEcho, prospectiveImmortal);

    // Catálogo inteiro: os talentos de fluxo de Energy entram pela mesma conferência transitiva que o combate usa.
    internal static Result<VerifiedTalentContext> ResolveCatalog(CampaignState campaign, CandidateMasteries candidate,
        IReadOnlyList<ReviewedTalentGenerationPolicy> policies, InitialCandidateRelicPlan? prospectiveRelic, InitialProfanePlan? prospectiveProfane,
        InitialAvatarPlan? prospectiveAvatar, InitialFirstEchoPlan? prospectiveFirstEcho, InitialImmortalPlan? prospectiveImmortal) =>
        ResolveCore(campaign, candidate, policies, true, prospectiveRelic, prospectiveProfane, prospectiveAvatar, prospectiveFirstEcho, prospectiveImmortal);

    // Server-side experiment only, deliberately not called by any production generation endpoint.
    public static Result<VerifiedTalentContext> ResolveProspectiveEnergy(CampaignState campaign, CandidateMasteries candidate,
        IReadOnlyList<ReviewedTalentGenerationPolicy> policies) =>
        ResolveEnergyPilot(campaign, candidate, policies, null);

    // The reviewed pilot may also use a separately attested human Avatar plan. ResolveCore
    // revalidates the plan against the current assets before emitting any contextual evidence.
    internal static Result<VerifiedTalentContext> ResolveEnergyPilot(CampaignState campaign, CandidateMasteries candidate,
        IReadOnlyList<ReviewedTalentGenerationPolicy> policies, InitialAvatarPlan? prospectiveAvatar)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        var identity = candidate.Skills.Attributes.Identity;
        if (identity.RealIdentity.Origin != RacialOrigin.Human || identity.Level is < 1 or > 6
            || !(prospectiveAvatar is null && CandidateIdentityRules.OrdinaryMartialWithoutPowers(identity)
                || prospectiveAvatar is not null && identity.Exceptions == CandidateIdentityException.Avatar
                    && CandidateIdentityRules.OrdinaryMartialWithoutPowers(InitialAvatarRules.WithoutAvatar(identity))))
            return Result<VerifiedTalentContext>.Fail("energy_prospective_identity_unavailable");
        return ResolveCore(campaign, candidate, policies, true, null, null, prospectiveAvatar, null, null);
    }

    private static Result<VerifiedTalentContext> ResolveCore(CampaignState campaign, CandidateMasteries candidate,
        IReadOnlyList<ReviewedTalentGenerationPolicy> policies, bool prospectiveEnergy, InitialCandidateRelicPlan? prospectiveRelic,
        InitialProfanePlan? prospectiveProfane, InitialAvatarPlan? prospectiveAvatar,
        InitialFirstEchoPlan? prospectiveFirstEcho, InitialImmortalPlan? prospectiveImmortal)
    {
        ArgumentNullException.ThrowIfNull(campaign);
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(policies);
        if (policies.Count > 1000 || policies.Any(p => p is null || p.Definition is null
            || p.Definition.Kind != CatalogDefinitionKind.Talent || !p.Definition.HasRevisionIdentity
            || p.Definition.CampaignId != campaign.Id || p.MinimumLevel < 1 || p.MaximumLevel > 10
            || p.MaximumLevel < p.MinimumLevel || string.IsNullOrWhiteSpace(p.EligibilityReference)
            || p.StaticEvidence is null || p.StaticEvidence.Any(e => e is null || e.Key != p.Definition
                || e.Gate == CatalogGate.EligibilityAndKnowledge || !Enum.IsDefined(e.Gate)
                || e.Context is not null || e.State is not (CatalogGateState.Confirmed or CatalogGateState.Blocked)
                || string.IsNullOrWhiteSpace(e.Reference)))
            || policies.Select(p => p.Definition).Distinct().Count() != policies.Count)
            return Result<VerifiedTalentContext>.Fail("invalid_talent_generation_policy");
        var inventory = CatalogGateRules.Inspect(campaign, prospectiveEnergy);
        if (!inventory.IsSuccess)
            return Result<VerifiedTalentContext>.Fail(inventory.Error!);
        var entries = inventory.Value!.Where(r => r.Entry.Key.Kind == CatalogDefinitionKind.Talent)
            .ToDictionary(r => (r.Entry.Key.Id, r.Entry.Key.Version), r => r.Entry);
        var byKey = policies.ToDictionary(p => p.Definition);
        var attributes = candidate.Skills.Attributes;
        var identity = attributes.Identity;
        if (prospectiveRelic is not null && !InitialCandidateRelicRules.MatchesHighLevelPlan(campaign.Assets, attributes, prospectiveRelic))
            return Result<VerifiedTalentContext>.Fail("candidate_talent_relic_plan_unverified");
        if (prospectiveProfane is not null && (prospectiveRelic is not null
            || !InitialProfaneRules.MatchesPlan(campaign.Assets, attributes, prospectiveProfane)))
            return Result<VerifiedTalentContext>.Fail("candidate_talent_profane_plan_unverified");
        if (prospectiveAvatar is not null && (prospectiveRelic is not null || prospectiveProfane is not null
            || !InitialAvatarRules.MatchesPlan(campaign.Assets, attributes, prospectiveAvatar)))
            return Result<VerifiedTalentContext>.Fail("candidate_talent_avatar_plan_unverified");
        if (prospectiveFirstEcho is not null && (prospectiveRelic is not null || prospectiveProfane is not null || prospectiveAvatar is not null
            || !InitialFirstEchoRules.MatchesPlan(campaign.Assets, attributes, prospectiveFirstEcho)))
            return Result<VerifiedTalentContext>.Fail("candidate_talent_first_echo_plan_unverified");
        if (prospectiveImmortal is not null && (prospectiveRelic is not null || prospectiveProfane is not null
            || prospectiveAvatar is not null || prospectiveFirstEcho is not null
            || !InitialImmortalRules.MatchesPlan(attributes, prospectiveImmortal)))
            return Result<VerifiedTalentContext>.Fail("candidate_talent_immortal_plan_unverified");
        var fingerprint = SheetFingerprint(candidate);
        var scope = VerifiedTalentContext.Scope(campaign, attributes.CandidateId, fingerprint);
        var evidence = new List<CatalogGateEvidence>();
        foreach (var definition in (campaign.TalentCatalog ?? []).OrderBy(d => d.Id, StringComparer.Ordinal))
        {
            var entry = entries[(definition.Id, definition.Version)];
            if (!prospectiveEnergy && ReviewedEnergyFlow.ReservedRevision(definition))
                continue; // manual executor approval is not promotion to automatic generation
            if (!byKey.TryGetValue(entry.Key, out var policy))
                continue; // historical or altered revision cannot inherit evidence
            evidence.AddRange(policy.StaticEvidence);
            var assessed = CatalogGateRules.Assess(entry, policy.StaticEvidence);
            var allStatic = assessed.Gates.Where(g => g.Key != CatalogGate.EligibilityAndKnowledge)
                .All(g => g.Value == CatalogGateState.Confirmed);
            if (!allStatic || !SheetCatalog.IsPublishedTalent(definition)
                || !(CandidateIdentityRules.OrdinaryMartialWithoutPowers(identity, policy.AllowInactiveHybrid, policy.AllowAdvancedHybrid, policy.AllowNarrativeUnawareness)
                    || policy.AllowPureNarrativeInnate && CandidateIdentityRules.OrdinaryPureWithUndefinedInnate(identity)
                    || prospectiveRelic is not null && policy.AllowProspectiveRelic
                        && CandidateIdentityRules.OrdinaryMartialWithoutPowers(InitialCandidateRelicRules.WithoutProspectiveRelic(identity),
                            policy.AllowInactiveHybrid, policy.AllowAdvancedHybrid, policy.AllowNarrativeUnawareness)
                    || prospectiveProfane is not null && policy.AllowProspectiveProfane
                    || prospectiveAvatar is not null && policy.AllowProspectiveAvatar
                        && CandidateIdentityRules.OrdinaryMartialWithoutPowers(InitialAvatarRules.WithoutAvatar(identity),
                            policy.AllowInactiveHybrid, policy.AllowAdvancedHybrid, policy.AllowNarrativeUnawareness)
                    || prospectiveFirstEcho is not null && policy.AllowProspectiveFirstEcho
                        && (CandidateIdentityRules.OrdinaryMartialWithoutPowers(InitialFirstEchoRules.WithoutFirstEcho(identity),
                                policy.AllowInactiveHybrid, policy.AllowAdvancedHybrid, policy.AllowNarrativeUnawareness)
                            || policy.AllowPureNarrativeInnate && CandidateIdentityRules.OrdinaryPureWithUndefinedInnate(
                                InitialFirstEchoRules.WithoutFirstEcho(identity)))
                    || prospectiveImmortal is not null && policy.AllowProspectiveImmortal
                        && CandidateIdentityRules.OrdinaryMartialWithoutPowers(InitialImmortalRules.WithoutImmortal(identity),
                            policy.AllowInactiveHybrid, policy.AllowAdvancedHybrid, policy.AllowNarrativeUnawareness))
                || policy.RequireVoxEligibility && identity.RacialAccess.Vox != RacialEligibility.Eligible
                || identity.Level < policy.MinimumLevel || identity.Level > policy.MaximumLevel
                || identity.Level < definition.MinimumLevel || !policy.AllowTypedRequirements && (definition.TypedPrerequisites ?? []).Length != 0
                || (definition.Effects ?? []).Any(e => e.Kind == TalentEffectKind.AttributeBudgetPotential)
                || TalentExecutorRules.NeedsAuthorization(definition) && (campaign.TalentExecutorAuthorizations is null
                    || !TalentExecutorRules.Authorized(campaign, definition)))
                continue;
            // Graph prerequisites remain the responsibility of CandidateTalentEligibility.
            // This explicit policy does not grant capabilities, history or a repaired context.
            evidence.Add(new(entry.Key, CatalogGate.EligibilityAndKnowledge, CatalogGateState.Confirmed,
                prospectiveImmortal is not null ? $"{policy.EligibilityReference}; Imortalidade histórica revalidada: {fingerprint}"
                    : prospectiveFirstEcho is not null ? $"{policy.EligibilityReference}; Primeiro Eco histórico revalidado: {fingerprint}"
                    : prospectiveAvatar is not null ? $"{policy.EligibilityReference}; aquisição de Avatar prospectiva revalidada: {fingerprint}"
                    : prospectiveProfane is not null ? $"{policy.EligibilityReference}; transformação e dois acessos prospectivos revalidados: {fingerprint}"
                    : prospectiveRelic is null ? policy.EligibilityReference
                    : $"{policy.EligibilityReference}; vínculo prospectivo revalidado: {prospectiveRelic.Fingerprint}", scope));
        }
        return Result<VerifiedTalentContext>.Success(new(campaign, attributes.CandidateId, fingerprint,
            Array.AsReadOnly(evidence.ToArray()))
        { ResolvedSheetFingerprint = fingerprint, ProspectiveEnergy = prospectiveEnergy });
    }
}
