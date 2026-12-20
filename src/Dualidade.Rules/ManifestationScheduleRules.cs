using Dualidade.Domain;

namespace Dualidade.Rules;

// Recorte de agenda em segundos, explícito e interno. O comando administrativo
// passa por autorização no serviço; não inferir o ciclo de texto de catálogo.
public static class ManifestationScheduleRules
{
    public static Result<CampaignState> Prepare(CampaignState original, long expectedRevision, Guid commandId,
        AssetChange activation, decimal? firstMaintenanceAt, decimal? intervalSeconds)
    {
        if (original.Table?.Paused == true || original.Timeline?.Decision is not null)
            return Result<CampaignState>.Fail("manifestation_schedule_unavailable");
        var prepared = ManifestationLifecycleRules.Prepare(original, expectedRevision, commandId, activation);
        if (!prepared.IsSuccess) return Result<CampaignState>.Fail(prepared.Error!);
        return Attach(prepared.Value!, firstMaintenanceAt, intervalSeconds, false);
    }

    internal static Result<CampaignState> AttachRelease(ManifestationLifecycleCandidate candidate, decimal? firstMaintenanceAt, decimal? intervalSeconds) =>
        Attach(candidate, firstMaintenanceAt, intervalSeconds, true);

    internal static Result<CampaignState> AttachImposition(ManifestationLifecycleCandidate candidate) =>
        Attach(candidate, null, null, false, true);

    private static Result<CampaignState> Attach(ManifestationLifecycleCandidate candidate, decimal? firstMaintenanceAt, decimal? intervalSeconds, bool release, bool imposition = false)
    {
        var plan = candidate.Plan;
        var state = candidate.State;
        var assets = state.Assets!;
        var instance = assets.Instances!.Single(i => i.Id == plan.InstanceId);
        // Duração explícita, sem efeitos estruturados na raiz agendada. A Liberação
        // admite um grupo simultâneo de manutenção na mesma cadência e origem/vínculo,
        // cujo encerramento já é reconciliado pelo AssetEngine. Outros relógios exigem adaptador.
        var end = plan.NominalEndAt;
        var indefinite = release && plan.Duration.Unit == "sustained" && plan.Duration.Seconds is null
            && end is null && plan.MaintenancePolicies.Length >= 1;
        if ((!indefinite && (end is null || end <= plan.Start)) || instance.Effects.Length != 0
            || (!release && !imposition && instance.Dependencies.Length != 0) || release && !RelicReleaseRules.IsRoot(assets, instance)
            || !release && plan.MaintenancePolicies.Length > 1)
            return Result<CampaignState>.Fail("manifestation_schedule_requires_adapter");
        var policy = plan.MaintenancePolicies.FirstOrDefault();
        var group = plan.MaintenancePolicies.Length > 1 ? plan.MaintenancePolicies : null;
        if (policy is null ? firstMaintenanceAt is not null || intervalSeconds is not null
            : firstMaintenanceAt is null || firstMaintenanceAt <= plan.Start || (end is not null && firstMaintenanceAt >= end) || intervalSeconds is null or <= 0)
            return Result<CampaignState>.Fail("invalid_manifestation_schedule");
        // Verificar que a próxima cobrança calculada pelo relógio não transborda.
        if (intervalSeconds is { } interval)
        {
            var frontier = end ?? firstMaintenanceAt!.Value;
            if (interval > decimal.MaxValue - frontier) return Result<CampaignState>.Fail("numeric_overflow");
            if (frontier + interval <= frontier) return Result<CampaignState>.Fail("invalid_manifestation_schedule");
        }
        var timeline = state.Timeline ?? new();
        var id = "manifestation:" + instance.Id;
        if ((timeline.Effects ?? []).Any(e => e.Id == id || e.ManifestationInstanceId == instance.Id))
            return Result<CampaignState>.Fail("invalid_manifestation_schedule");
        var schedule = new ManifestationSchedule(id, end, firstMaintenanceAt, intervalSeconds, policy, group);
        var effect = new TimedResourceEffect(id, instance.CasterId,
            policy is null ? TimedEffectKind.ManifestationExpiry : TimedEffectKind.Maintenance,
            end, firstMaintenanceAt, intervalSeconds ?? 10, policy?.Id, Source: instance.DefinitionSource,
            PinnedPolicy: policy, ManifestationInstanceId: instance.Id, MaintenanceGroup: group);
        var attached = state with
        {
            Assets = assets with { Instances = assets.Instances!.Select(i => i.Id == instance.Id ? i with { Schedule = schedule } : i).ToArray() },
            Timeline = timeline with { Effects = [.. timeline.Effects ?? [], effect] }
        };
        return Result<CampaignState>.Success(RacialDeclarationRules.Open(attached, instance.CasterId, plan.ActivationCommandId, instance.Id));
    }

    internal static bool Matches(CampaignState state, TimedResourceEffect effect)
    {
        var matches = (state.Assets?.Instances ?? []).Where(i => i.Id == effect.ManifestationInstanceId).ToArray();
        if (matches.Length != 1 || matches[0].Status != InstanceStatus.Active || matches[0].End is not null
            || matches[0].Schedule is not { } schedule || matches[0].CasterId != effect.CharacterId
            || schedule.EffectId != effect.Id || schedule.ExpiresAt != effect.ExpiresAt
            || schedule.MaintenancePolicy != effect.PinnedPolicy || schedule.MaintenancePolicy?.Id != effect.PolicyId
            || !(schedule.MaintenanceGroup ?? []).SequenceEqual(effect.MaintenanceGroup ?? [])
            || effect.MaintenanceGroup is { } group && (group.Length < 2 || group[0] != effect.PinnedPolicy
                || group.Any(p => !EnergyRules.ValidatePolicy(p).IsSuccess || !p.Maintenance || p.Category != EnergyCategory.Relic || p.Origin != EnergyOrigin.Own || p.VitalPayment || p.EcoEligible)
                || group.Select(p => p.Id).Distinct().Count() != group.Length || !RelicReleaseRules.IsRoot(state.Assets!, matches[0])))
            return false;
        if (schedule.MaintenancePolicy is null)
            return schedule.ExpiresAt is not null && effect.Kind == TimedEffectKind.ManifestationExpiry && effect.NextMaintenanceAt is null;
        return (schedule.ExpiresAt is not null || RelicReleaseRules.IsRoot(state.Assets!, matches[0])
            && (state.Assets?.Catalog?.Manifestations ?? []).Any(d => d.Id == matches[0].DefinitionId && d.Version == matches[0].DefinitionVersion
                && d.Duration.Unit == "sustained" && d.Duration.Seconds is null))
            && effect.Kind == TimedEffectKind.Maintenance && schedule.IntervalSeconds == effect.IntervalSeconds
            && schedule.IntervalSeconds is > 0 && effect.NextMaintenanceAt is { } next
            && schedule.FirstMaintenanceAt is { } first && next >= first;
    }

    internal static CampaignState RemoveEndedSchedules(CampaignState state)
    {
        if (state.Timeline is not { } timeline) return state;
        var ended = (state.Assets?.Instances ?? []).Where(i => i.Status == InstanceStatus.Ended && i.Schedule is not null)
            .Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
        var removed = (timeline.Effects ?? []).Where(e => e.ManifestationInstanceId is { } id && ended.Contains(id)).ToArray();
        if (removed.Length == 0) return state;
        return state with
        {
            Timeline = timeline with
            {
                Effects = (timeline.Effects ?? []).Except(removed).ToArray(),
                Decision = removed.Any(e => e.Id == timeline.Decision?.EffectId) ? null : timeline.Decision
            }
        };
    }
}
