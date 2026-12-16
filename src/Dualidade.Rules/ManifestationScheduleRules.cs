using Dualidade.Domain;

namespace Dualidade.Rules;

// Recorte de agenda em segundos, explícito e interno. Não é um comando de cliente,
// nem autorização para inferir o ciclo de um poder a partir de texto de catálogo.
public static class ManifestationScheduleRules
{
    public static Result<CampaignState> Prepare(CampaignState original, long expectedRevision, Guid commandId,
        AssetChange activation, decimal? firstMaintenanceAt, decimal? intervalSeconds)
    {
        if (original.Table?.Paused == true || original.Timeline?.Decision is not null)
            return Result<CampaignState>.Fail("manifestation_schedule_unavailable");
        var prepared = ManifestationLifecycleRules.Prepare(original, expectedRevision, commandId, activation);
        if (!prepared.IsSuccess) return Result<CampaignState>.Fail(prepared.Error!);
        var candidate = prepared.Value!;
        var plan = candidate.Plan;
        var state = candidate.State;
        var assets = state.Assets!;
        var instance = assets.Instances!.Single(i => i.Id == plan.InstanceId);
        // Neste recorte: apenas duração explícita, sem consequências/dependências a encerrar,
        // no máximo uma política. Combinações e outros relógios exigem adaptador posterior.
        if (plan.NominalEndAt is not { } end || end <= plan.Start || instance.Effects.Length != 0
            || instance.Dependencies.Length != 0 || plan.MaintenancePolicies.Length > 1)
            return Result<CampaignState>.Fail("manifestation_schedule_requires_adapter");
        var policy = plan.MaintenancePolicies.SingleOrDefault();
        if (policy is null ? firstMaintenanceAt is not null || intervalSeconds is not null
            : firstMaintenanceAt is null || firstMaintenanceAt <= plan.Start || firstMaintenanceAt >= end || intervalSeconds is null or <= 0)
            return Result<CampaignState>.Fail("invalid_manifestation_schedule");
        // Verificar que a próxima cobrança calculada pelo relógio não transborda.
        if (intervalSeconds is { } interval)
        {
            if (interval > decimal.MaxValue - end) return Result<CampaignState>.Fail("numeric_overflow");
            if (end + interval <= end) return Result<CampaignState>.Fail("invalid_manifestation_schedule");
        }
        var timeline = state.Timeline ?? new();
        var id = "manifestation:" + instance.Id;
        if ((timeline.Effects ?? []).Any(e => e.Id == id || e.ManifestationInstanceId == instance.Id))
            return Result<CampaignState>.Fail("invalid_manifestation_schedule");
        var schedule = new ManifestationSchedule(id, end, firstMaintenanceAt, intervalSeconds, policy);
        var effect = new TimedResourceEffect(id, instance.CasterId,
            policy is null ? TimedEffectKind.ManifestationExpiry : TimedEffectKind.Maintenance,
            end, firstMaintenanceAt, intervalSeconds ?? 10, policy?.Id, Source: instance.DefinitionSource,
            PinnedPolicy: policy, ManifestationInstanceId: instance.Id);
        return Result<CampaignState>.Success(state with
        {
            Assets = assets with { Instances = assets.Instances!.Select(i => i.Id == instance.Id ? i with { Schedule = schedule } : i).ToArray() },
            Timeline = timeline with { Effects = [.. timeline.Effects ?? [], effect] }
        });
    }

    internal static bool Matches(CampaignState state, TimedResourceEffect effect)
    {
        var matches = (state.Assets?.Instances ?? []).Where(i => i.Id == effect.ManifestationInstanceId).ToArray();
        if (matches.Length != 1 || matches[0].Status != InstanceStatus.Active || matches[0].End is not null
            || matches[0].Schedule is not { } schedule || matches[0].CasterId != effect.CharacterId
            || schedule.EffectId != effect.Id || schedule.ExpiresAt != effect.ExpiresAt
            || schedule.MaintenancePolicy != effect.PinnedPolicy || schedule.MaintenancePolicy?.Id != effect.PolicyId)
            return false;
        if (schedule.MaintenancePolicy is null)
            return effect.Kind == TimedEffectKind.ManifestationExpiry && effect.NextMaintenanceAt is null;
        return effect.Kind == TimedEffectKind.Maintenance && schedule.IntervalSeconds == effect.IntervalSeconds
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
