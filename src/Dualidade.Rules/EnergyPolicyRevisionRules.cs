using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules;

// Registro de identidade/revisão é privado e append-only. Nunca é consultado para conceder acesso.
internal static class EnergyPolicyRevisionRules
{
    private static EnergyPolicy Canonical(EnergyPolicy policy) => policy with { KnownToController = false };

    private static bool SameDefinition(EnergyPolicy left, EnergyPolicy right) =>
        JsonSerializer.Serialize(Canonical(left)) == JsonSerializer.Serialize(Canonical(right));

    public static bool ValidHistory(CampaignState state)
    {
        var history = state.EnergyPolicyRevisionHistory ?? [];
        var identities = state.EnergyPolicyIdentityBindings ?? [];
        if (history.Any(item => item is null || item.CharacterId == Guid.Empty || item.EarliestKnownAtRevision < 0
            || item.Policy is null || item.Policy.KnownToController || !EnergyRules.ValidatePolicy(item.Policy).IsSuccess)
            || history.Select(item => (item.CharacterId, item.Policy.Id, item.Policy.Version)).Distinct().Count() != history.Length)
            return false;
        if (identities.Any(item => item is null || item.CharacterId == Guid.Empty
            || string.IsNullOrWhiteSpace(item.PolicyId) || item.PolicyId.Length > 100
            || string.IsNullOrWhiteSpace(item.ManifestationId) || item.ManifestationId.Length > 100)
            || identities.Select(item => (item.CharacterId, item.PolicyId)).Distinct().Count() != identities.Length)
            return false;
        return !history.Any(item => identities.Any(identity => identity.CharacterId == item.CharacterId
            && identity.PolicyId == item.Policy.Id && identity.ManifestationId != EnergyRules.Manifestation(item.Policy)));
    }

    private static bool HasPolicyEvidence(ResourceState? resources) =>
        (resources?.PolicyBindings?.Length ?? 0) != 0 || (resources?.Policies?.Length ?? 0) != 0;

    private static bool ValidResourceBindings(ResourceState? resources)
    {
        var bindings = resources?.PolicyBindings ?? [];
        return bindings.All(binding => binding is not null
            && !string.IsNullOrWhiteSpace(binding.PolicyId) && binding.PolicyId.Length <= 100
            && !string.IsNullOrWhiteSpace(binding.ManifestationId) && binding.ManifestationId.Length <= 100)
            && bindings.Select(binding => binding.PolicyId).Distinct().Count() == bindings.Length;
    }

    private static string? AddIdentity(List<EnergyPolicyIdentityBinding> identities, Guid characterId,
        string policyId, string manifestationId)
    {
        var existing = identities.FirstOrDefault(item => item.CharacterId == characterId && item.PolicyId == policyId);
        if (existing is not null)
            return existing.ManifestationId == manifestationId ? null : "manifestation_identity_immutable";
        identities.Add(new(characterId, policyId, manifestationId));
        return null;
    }

    private static string? AddRevision(List<EnergyPolicyRevision> history, Guid characterId, EnergyPolicy policy,
        long earliestKnownAtRevision, bool exactCheckpointEvidence = false)
    {
        var existing = history.FirstOrDefault(item => item.CharacterId == characterId
            && item.Policy.Id == policy.Id && item.Policy.Version == policy.Version);
        if (existing is not null)
        {
            if (!SameDefinition(existing.Policy, policy)) return "catalog_revision_conflict";
            // Ordinary observations cannot move a known publication backwards merely because
            // a pure rules test/legacy snapshot has not advanced CampaignState.Revision.
            // Only an exact saved checkpoint is admissible earlier evidence.
            if (exactCheckpointEvidence && earliestKnownAtRevision < existing.EarliestKnownAtRevision)
            {
                var index = history.IndexOf(existing);
                history[index] = existing with { EarliestKnownAtRevision = earliestKnownAtRevision };
            }
            return null;
        }
        if (history.Any(item => item.CharacterId == characterId && item.Policy.Id == policy.Id
            && EnergyRules.Manifestation(item.Policy) != EnergyRules.Manifestation(policy)))
            return "manifestation_identity_immutable";
        history.Add(new(characterId, Canonical(policy), earliestKnownAtRevision));
        return null;
    }

    public static Result<CampaignState> Observe(CampaignState state, Guid characterId, ResourceState? resources,
        long? observedAtRevision = null, bool exactCheckpointEvidence = false)
    {
        if (!ValidHistory(state)) return Result<CampaignState>.Fail("invalid_energy_policy_history");
        // A legacy character without policy evidence has no revision identity to register.
        // Invalid identities carrying actual evidence must still be rejected.
        if (characterId == Guid.Empty)
            return HasPolicyEvidence(resources)
                ? Result<CampaignState>.Fail("invalid_energy_policy_history")
                : Result<CampaignState>.Success(state);
        if (!ValidResourceBindings(resources)) return Result<CampaignState>.Fail("invalid_resource_state");
        var history = (state.EnergyPolicyRevisionHistory ?? []).ToList();
        var identities = (state.EnergyPolicyIdentityBindings ?? []).ToList();
        foreach (var revision in history.ToArray())
        {
            var error = AddIdentity(identities, revision.CharacterId, revision.Policy.Id, EnergyRules.Manifestation(revision.Policy));
            if (error is not null) return Result<CampaignState>.Fail(error);
        }
        foreach (var binding in resources?.PolicyBindings ?? [])
        {
            if (binding is null || string.IsNullOrWhiteSpace(binding.PolicyId) || binding.PolicyId.Length > 100
                || string.IsNullOrWhiteSpace(binding.ManifestationId) || binding.ManifestationId.Length > 100)
                return Result<CampaignState>.Fail("invalid_resource_state");
            var error = AddIdentity(identities, characterId, binding.PolicyId, binding.ManifestationId);
            if (error is not null) return Result<CampaignState>.Fail(error);
        }
        foreach (var policy in resources?.Policies ?? [])
        {
            if (policy is null || !EnergyRules.ValidatePolicy(policy).IsSuccess)
                return Result<CampaignState>.Fail("invalid_energy_policy");
            var identityError = AddIdentity(identities, characterId, policy.Id, EnergyRules.Manifestation(policy));
            if (identityError is not null) return Result<CampaignState>.Fail(identityError);
            var revisionError = AddRevision(history, characterId, policy, observedAtRevision ?? state.Revision,
                exactCheckpointEvidence);
            if (revisionError is not null) return Result<CampaignState>.Fail(revisionError);
        }
        return Result<CampaignState>.Success(state with
        {
            EnergyPolicyRevisionHistory = history.Count == 0 ? null : history.ToArray(),
            EnergyPolicyIdentityBindings = identities.Count == 0 ? null : identities.ToArray()
        });
    }

    public static Result<CampaignState> Configure(CampaignState state, Guid characterId,
        ResourceState current, EnergyPolicy[] incoming)
    {
        if (characterId == Guid.Empty && incoming.Length != 0)
            return Result<CampaignState>.Fail("invalid_energy_policy_history");
        var observed = Observe(state, characterId, current);
        if (!observed.IsSuccess) return observed;
        var next = observed.Value!;
        var history = (next.EnergyPolicyRevisionHistory ?? []).ToList();
        var identities = (next.EnergyPolicyIdentityBindings ?? []).ToList();
        foreach (var policy in incoming)
        {
            if (policy is null || !EnergyRules.ValidatePolicy(policy).IsSuccess)
                return Result<CampaignState>.Fail("invalid_energy_policy");
            // A binding proves manifestation identity, not publication of any version.
            // An explicit publication records the definition at this command's revision;
            // missing legacy definitions are not inferred or backdated from a binding.
            var identityError = AddIdentity(identities, characterId, policy.Id, EnergyRules.Manifestation(policy));
            if (identityError is not null) return Result<CampaignState>.Fail(identityError);
            var revisionError = AddRevision(history, characterId, policy, checked(state.Revision + 1));
            if (revisionError is not null) return Result<CampaignState>.Fail(revisionError);
        }
        return Result<CampaignState>.Success(next with
        {
            EnergyPolicyRevisionHistory = history.Count == 0 ? null : history.ToArray(),
            EnergyPolicyIdentityBindings = identities.Count == 0 ? null : identities.ToArray()
        });
    }

    public static Result<CampaignState> PreserveForRestore(CampaignState current, CampaignState saved)
    {
        if (!ValidHistory(current) || !ValidHistory(saved))
            return Result<CampaignState>.Fail("invalid_energy_policy_history");
        var next = current;
        var history = (current.EnergyPolicyRevisionHistory ?? []).ToList();
        var identities = (current.EnergyPolicyIdentityBindings ?? []).ToList();
        foreach (var identity in saved.EnergyPolicyIdentityBindings ?? [])
        {
            var error = AddIdentity(identities, identity.CharacterId, identity.PolicyId, identity.ManifestationId);
            if (error is not null) return Result<CampaignState>.Fail(error);
        }
        foreach (var revision in saved.EnergyPolicyRevisionHistory ?? [])
        {
            var identityError = AddIdentity(identities, revision.CharacterId, revision.Policy.Id, EnergyRules.Manifestation(revision.Policy));
            if (identityError is not null) return Result<CampaignState>.Fail(identityError);
            var revisionError = AddRevision(history, revision.CharacterId, revision.Policy,
                revision.EarliestKnownAtRevision, exactCheckpointEvidence: true);
            if (revisionError is not null) return Result<CampaignState>.Fail(revisionError);
        }
        next = next with
        {
            EnergyPolicyRevisionHistory = history.Count == 0 ? null : history.ToArray(),
            EnergyPolicyIdentityBindings = identities.Count == 0 ? null : identities.ToArray()
        };
        foreach (var currentCharacter in current.Characters)
        {
            var observed = Observe(next, currentCharacter.Id, currentCharacter.Sheet?.Resources, current.Revision);
            if (!observed.IsSuccess) return observed;
            next = observed.Value!;
        }
        foreach (var savedCharacter in saved.Characters)
        {
            var observed = Observe(next, savedCharacter.Id, savedCharacter.Sheet?.Resources, saved.Revision,
                exactCheckpointEvidence: true);
            if (!observed.IsSuccess) return observed;
            next = observed.Value!;
        }
        return Result<CampaignState>.Success(next);
    }

    public static Result<EnergyPolicyBinding[]> MergeBindings(Guid characterId, ResourceState? live,
        ResourceState saved, EnergyPolicyIdentityBinding[]? campaignBindings)
    {
        if (characterId == Guid.Empty)
            return HasPolicyEvidence(live) || HasPolicyEvidence(saved)
                || (campaignBindings ?? []).Any(binding => binding.CharacterId == Guid.Empty)
                ? Result<EnergyPolicyBinding[]>.Fail("invalid_energy_policy_history")
                : Result<EnergyPolicyBinding[]>.Success([]);
        if (!ValidResourceBindings(live) || !ValidResourceBindings(saved))
            return Result<EnergyPolicyBinding[]>.Fail("invalid_resource_state");
        var identities = new List<EnergyPolicyIdentityBinding>();
        foreach (var binding in (live?.PolicyBindings ?? []).Concat(saved.PolicyBindings ?? []))
        {
            if (binding is null || string.IsNullOrWhiteSpace(binding.PolicyId) || binding.PolicyId.Length > 100
                || string.IsNullOrWhiteSpace(binding.ManifestationId) || binding.ManifestationId.Length > 100)
                return Result<EnergyPolicyBinding[]>.Fail("invalid_resource_state");
            var error = AddIdentity(identities, characterId, binding.PolicyId, binding.ManifestationId);
            if (error is not null) return Result<EnergyPolicyBinding[]>.Fail(error);
        }
        foreach (var policy in (live?.Policies ?? []).Concat(saved.Policies ?? []))
        {
            if (policy is null || !EnergyRules.ValidatePolicy(policy).IsSuccess)
                return Result<EnergyPolicyBinding[]>.Fail("invalid_energy_policy");
            var error = AddIdentity(identities, characterId, policy.Id, EnergyRules.Manifestation(policy));
            if (error is not null) return Result<EnergyPolicyBinding[]>.Fail(error);
        }
        foreach (var binding in campaignBindings?.Where(item => item.CharacterId == characterId) ?? [])
        {
            var error = AddIdentity(identities, characterId, binding.PolicyId, binding.ManifestationId);
            if (error is not null) return Result<EnergyPolicyBinding[]>.Fail(error);
        }
        return Result<EnergyPolicyBinding[]>.Success(identities.Select(item =>
            new EnergyPolicyBinding(item.PolicyId, item.ManifestationId)).ToArray());
    }

    public static Result<ResourceState> WithKnownBindings(CampaignState state, Guid characterId, ResourceState resources)
    {
        if (!ValidHistory(state)) return Result<ResourceState>.Fail("invalid_energy_policy_history");
        var merged = MergeBindings(characterId, resources, resources, state.EnergyPolicyIdentityBindings);
        return merged.IsSuccess
            ? Result<ResourceState>.Success(resources with { PolicyBindings = merged.Value })
            : Result<ResourceState>.Fail(merged.Error!);
    }
}
