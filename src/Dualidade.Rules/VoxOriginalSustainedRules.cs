using Dualidade.Domain;

namespace Dualidade.Rules;

// Sustentação finita, com manutenção própria por dez segundos de campanha.
// O efeito é derivado da instância ativa; nunca sobrescreve a propriedade-base.
public static class VoxOriginalSustainedRules
{
    public static bool Supported(ManifestationDefinition d) => d.Duration.Unit == "sustained"
        && d.Duration.Seconds is > 10 && d.Duration.Tick == "10s" && !d.Duration.SurvivesAccessLoss
        && d.Targeting.Targets == "self" && (d.MaintenancePolicyIds ?? []).Length == 1
        && (d.EnergyPolicyIds ?? []).Length == 1 && d.MaintenancePolicyIds![0] != d.EnergyPolicyIds![0]
        && d.Effects.Length == 1 && d.Effects[0] is
        {
            Operation: EffectOperation.Property, OnResult: "always",
            PropertyAction: PropertyAction.Write, PropertyValue: not null, ReferenceId: not null,
            PropertyDurationSeconds: null, TargetProperty: null
        }
        && VoxOriginalExecutionRules.InstantSupported(d with { Duration = new(Unit: "manual"), MaintenancePolicyIds = [] });

    internal static bool IsSustained(ManifestationInstance i) => i.VoxOriginalMasteryRank is not null && i.Schedule is not null;

    private static EnergyPolicy? Maintenance(SheetState sheet, ManifestationDefinition d)
    {
        var p = (sheet.Resources?.Policies ?? []).SingleOrDefault(p => p.Id == d.MaintenancePolicyIds![0]);
        return p is not null && p.Maintenance && p.Category == EnergyCategory.Vox && p.Origin == EnergyOrigin.Own
            && p.ControlOverride is null && !p.IgnoreLimit && !p.VitalPayment && !p.EcoEligible && !p.KnownToController
            && EnergyRules.Manifestation(p) == d.Id && EnergyRules.ValidatePolicy(p).IsSuccess
            && EnergyRules.IdentityMatches(sheet.Resources!, p) ? p : null;
    }

    internal static Result<bool> Validate(CampaignState state, Guid author, ManifestationDefinition d, Guid[] targets)
    {
        if (targets.Length != 1 || targets[0] != author) return Result<bool>.Fail("invalid_manifestation_target");
        var assets = state.Assets!;
        if ((assets.Instances ?? []).Any(i => IsSustained(i) && i.CasterId == author && i.Status == InstanceStatus.Active))
            return Result<bool>.Fail("vox_sustained_already_active");
        if (!VoxOriginalPassiveRules.ReferenceAvailable(assets, author, d.Effects[0]))
            return Result<bool>.Fail("vox_sustained_reference_unavailable");
        var sheet = state.Characters.Single(c => c.Id == author).Sheet!;
        if (Maintenance(sheet, d) is null) return Result<bool>.Fail("invalid_vox_maintenance_policy");
        var now = state.Timeline?.Seconds ?? 0;
        var duration = d.Duration.Seconds!.Value;
        if (state.Timeline?.Decision is not null) return Result<bool>.Fail("time_decision_pending");
        if (duration > decimal.MaxValue - now || now + 10 <= now || now + duration <= now + 10
            || now + duration > decimal.MaxValue - 10) return Result<bool>.Fail("invalid_manifestation_schedule");
        return Result<bool>.Success(true);
    }

    internal static Result<CampaignState> Attach(CampaignState state, string id)
    {
        var assets = state.Assets!;
        var instance = assets.Instances!.Single(i => i.Id == id);
        var d = assets.Catalog!.Manifestations!.Single(d => d.Id == instance.DefinitionId && d.Version == instance.DefinitionVersion);
        if (!Supported(d)) return Result<CampaignState>.Success(state);
        var valid = Validate(state, instance.CasterId, d, instance.Targets);
        if (!valid.IsSuccess) return Result<CampaignState>.Fail(valid.Error!);
        var policy = Maintenance(state.Characters.Single(c => c.Id == instance.CasterId).Sheet!, d)!;
        var timeline = state.Timeline ?? new();
        var end = instance.Start + d.Duration.Seconds!.Value;
        var first = instance.Start + 10;
        var effectId = "manifestation:" + id;
        if ((timeline.Effects ?? []).Any(e => e.Id == effectId || e.ManifestationInstanceId == id))
            return Result<CampaignState>.Fail("invalid_manifestation_schedule");
        var schedule = new ManifestationSchedule(effectId, end, first, 10, policy);
        var effect = new TimedResourceEffect(effectId, instance.CasterId, TimedEffectKind.Maintenance, end, first, 10,
            policy.Id, Source: instance.DefinitionSource, PinnedPolicy: policy, ManifestationInstanceId: id);
        return Result<CampaignState>.Success(state with
        {
            Assets = assets with
            {
                Instances = assets.Instances!.Select(i => i.Id == id
                ? i with { Schedule = schedule, AppliedEffectOrders = [d.Effects[0].Order] } : i).ToArray()
            },
            Timeline = timeline with { Effects = [.. timeline.Effects ?? [], effect] }
        });
    }

    private static bool Accessible(CampaignState state, ManifestationInstance i)
    {
        var sheet = state.Characters.SingleOrDefault(c => c.Id == i.CasterId)?.Sheet;
        if (sheet is null || !VoxRules.ValidKnowledge(sheet.VoxKnowledge) || sheet.VoxKnowledge?.Original is not { } original
            || original.CreatorId != i.CasterId || original.Definition != new DefinitionPin(i.DefinitionId, i.DefinitionVersion)
            || !CombatValidation.Living(sheet) || sheet.Resources?.Health?.Frozen != false
            || sheet.Resurgence is { AwaitingAwakening: true } or { RemainingIntegrity: > 0 }
            || RacialAccessRules.Inspect(sheet).Vox != RacialEligibility.Eligible
            || CapabilitySealRules.Blocked(state, i.CasterId, i.DefinitionId)) return false;
        return i.Effects.Length == 1 && VoxOriginalPassiveRules.ReferenceAvailable(state.Assets!, i.CasterId, i.Effects[0]);
    }

    internal static CampaignState Reconcile(CampaignState state, Guid commandId)
    {
        if (state.Assets is not { } assets || commandId == Guid.Empty) return state;
        var ended = (assets.Instances ?? []).Where(i => IsSustained(i) && i.Status == InstanceStatus.Active && !Accessible(state, i)).ToArray();
        if (ended.Length == 0) return state;
        var now = state.Timeline?.Seconds ?? 0;
        var ids = ended.Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
        return ManifestationScheduleRules.RemoveEndedSchedules(state with
        {
            Assets = assets with
            {
                Instances = assets.Instances!.Select(i => ids.Contains(i.Id) ? i with { Status = InstanceStatus.Ended, End = now } : i).ToArray(),
                History = [.. assets.History ?? [], .. ended.Select(i => new AssetHistory(commandId, "EndOriginalSustained", i.Id, now,
                "Perda de acesso ou referência sustentada indisponível."))]
            }
        });
    }

    internal static PropertyValue? Read(CampaignState state, EntityProperty property)
    {
        var instance = (state.Assets?.Instances ?? []).FirstOrDefault(i => IsSustained(i) && i.Status == InstanceStatus.Active
            && i.Schedule!.ExpiresAt > (state.Timeline?.Seconds ?? 0) && i.Effects.Any(e => e.ReferenceId == property.Id));
        return instance is not null && Accessible(state, instance) ? instance.Effects[0].PropertyValue : null;
    }
}
