using System.Security.Cryptography;
using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules;

// Contrato reservado do candidato de ativação, não uma segunda agenda nem autorização.
public sealed record ManifestationLifecyclePlan(Guid CampaignId, long BaseRevision, Guid ActivationCommandId,
    string InstanceId, Guid CasterId, string DefinitionId, string DefinitionVersion, string DefinitionFingerprint,
    decimal Start, ManifestationDuration Duration, decimal? NominalEndAt, EnergyPolicy[] MaintenancePolicies);

public sealed record ManifestationLifecycleCandidate(CampaignState State, ManifestationLifecyclePlan Plan);

public static class ManifestationLifecycleRules
{
    // Um único candidato puro: se o plano não puder ser preparado, descartar a ativação e o custo.
    // Não aceitar instância histórica para reconstruir manutenção com políticas atuais.
    public static Result<ManifestationLifecycleCandidate> Prepare(CampaignState original, long expectedRevision, Guid commandId, AssetChange activation) =>
        PrepareCore(original, expectedRevision, commandId, activation, false);

    internal static Result<ManifestationLifecycleCandidate> PrepareRelease(CampaignState original, long expectedRevision, Guid commandId, AssetChange activation) =>
        PrepareCore(original, expectedRevision, commandId, activation, true);

    internal static Result<ManifestationLifecycleCandidate> PrepareImposition(CampaignState original, long expectedRevision, Guid commandId, AssetChange activation) =>
        PrepareCore(original, expectedRevision, commandId, activation, false, true);

    private static Result<ManifestationLifecycleCandidate> PrepareCore(CampaignState original, long expectedRevision, Guid commandId, AssetChange activation, bool releaseStep, bool impositionStep = false)
    {
        if (original.Revision != expectedRevision) return Result<ManifestationLifecycleCandidate>.Fail("stale_revision");
        if (activation.Action != AssetAction.RecordManifestation) return Result<ManifestationLifecycleCandidate>.Fail("invalid_manifestation_commit");
        var activated = impositionStep ? AssetEngine.ApplyImpositionStep(original, commandId, activation) : releaseStep ? AssetEngine.ApplyReleaseStep(original, commandId, activation) : AssetEngine.Apply(original, commandId, activation);
        if (!activated.IsSuccess) return Result<ManifestationLifecycleCandidate>.Fail(activated.Error!);
        var candidate = activated.Value!;
        var plan = PreparePlan(candidate, commandId, activation.Id ?? commandId.ToString("N"));
        return plan.IsSuccess
            ? Result<ManifestationLifecycleCandidate>.Success(new(candidate, plan.Value!))
            : Result<ManifestationLifecycleCandidate>.Fail(plan.Error!);
    }

    private static Result<ManifestationLifecyclePlan> PreparePlan(CampaignState candidate, Guid activationCommandId, string instanceId)
    {
        var matches = (candidate.Assets?.Instances ?? []).Where(i => i.Id == instanceId).ToArray();
        if (matches.Length != 1 || matches[0].Status != InstanceStatus.Active || matches[0].End is not null)
            return Result<ManifestationLifecyclePlan>.Fail("manifestation_unavailable");
        var instance = matches[0];
        var trace = instance.ActivationTrace;
        if (trace is null || trace.CampaignId != candidate.Id || trace.BaseRevision != candidate.Revision
            || trace.CommandId != activationCommandId || trace.FingerprintVersion != 1
            || trace.RuleVersion != AssetEngine.Version || instance.Start != (candidate.Timeline?.Seconds ?? 0))
            return Result<ManifestationLifecyclePlan>.Fail("manifestation_activation_context_unavailable");
        var definitions = (candidate.Assets?.Catalog?.Manifestations ?? [])
            .Where(d => d.Id == instance.DefinitionId && d.Version == instance.DefinitionVersion).ToArray();
        if (definitions.Length != 1 || !AssetCatalogRules.ValidManifestation(definitions[0]) || !definitions[0].Verified)
            return Result<ManifestationLifecyclePlan>.Fail("manifestation_revision_unavailable");
        var definition = definitions[0];
        var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(definition)));
        if (fingerprint != trace.DefinitionFingerprint || definition.Origin != trace.Origin)
            return Result<ManifestationLifecyclePlan>.Fail("manifestation_revision_unavailable");
        var scopes = (candidate.Assets?.Scopes ?? []).Where(s => s.Id == trace.ScopeId && s.End is null).ToArray();
        if (scopes.Length != 1 || !scopes[0].Pins.Any(p => p.Id == definition.Id && p.Version == definition.Version))
            return Result<ManifestationLifecyclePlan>.Fail("manifestation_revision_unavailable");
        var casters = candidate.Characters.Where(c => c.Id == instance.CasterId).ToArray();
        if (casters.Length != 1 || casters[0].Sheet is not { } sheet)
            return Result<ManifestationLifecyclePlan>.Fail("manifestation_unavailable");

        var ids = definition.MaintenancePolicyIds ?? [];
        if (ids.Length > 100 || ids.Distinct(StringComparer.Ordinal).Count() != ids.Length)
            return Result<ManifestationLifecyclePlan>.Fail("invalid_manifestation_maintenance");
        var policies = new List<EnergyPolicy>();
        foreach (var id in ids)
        {
            if (sheet.Resources is not { } resources)
                return Result<ManifestationLifecyclePlan>.Fail("resources_not_initialized");
            var resolved = (resources.Policies ?? []).Where(p => p.Id == id).ToArray();
            if (resolved.Length != 1 || !resolved[0].Maintenance || !EnergyRules.ValidatePolicy(resolved[0]).IsSuccess
                || !EnergyRules.IdentityMatches(resources, resolved[0]))
                return Result<ManifestationLifecyclePlan>.Fail("invalid_manifestation_maintenance");
            policies.Add(resolved[0]);
        }
        try
        {
            // Só uma referência numérica para segundos explícitos; não encerrar, converter
            // rodadas/turnos, interpretar Tick/Termination ou inventar primeira cobrança.
            decimal? nominalEnd = definition.Duration.Unit == "seconds" && definition.Duration.Seconds is { } seconds
                ? checked(instance.Start + seconds) : null;
            return Result<ManifestationLifecyclePlan>.Success(new(candidate.Id, candidate.Revision, activationCommandId,
                instance.Id, instance.CasterId, definition.Id, definition.Version, fingerprint, instance.Start,
                definition.Duration, nominalEnd, policies.ToArray()));
        }
        catch (OverflowException) { return Result<ManifestationLifecyclePlan>.Fail("numeric_overflow"); }
    }
}
