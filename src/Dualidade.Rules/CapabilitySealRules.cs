using Dualidade.Domain;

namespace Dualidade.Rules;

// Selo individual por identidade de manifestação. Não muda conhecimento, autoria,
// maestria, vínculo ou a Técnica inteira; revisões da mesma identidade não o contornam.
public static class CapabilitySealRules
{
    private static bool Active(CapabilitySeal seal, decimal now) => seal.Start <= now
        && (seal.ExpiresAt is null || now < seal.ExpiresAt.Value)
        && (seal.ReleasedAt is null || now < seal.ReleasedAt.Value);

    public static bool Blocked(CampaignState state, Guid characterId, string definitionId) =>
        (state.Assets?.CapabilitySeals ?? []).Any(s => s.CharacterId == characterId && s.DefinitionId == definitionId
            && Active(s, state.Timeline?.Seconds ?? 0));

    internal static bool ValidEffect(StructuredEffect effect) => effect.CapabilitySeal is { } spec
        && spec.CharacterId != Guid.Empty && AssetCatalogRules.Text(spec.DefinitionId, 100)
        && spec.DurationSeconds is not <= 0 && effect.ReferenceId is null && effect.Amount is null
        && (spec.DestructionAnchorItemId is null || spec.DurationSeconds is null && AssetCatalogRules.Text(spec.DestructionAnchorItemId, 100))
        && effect.PropertyAction is null && effect.PropertyValue is null && effect.PropertyDurationSeconds is null
        && effect.OnResult is "always" or "manual";

    internal static Result<Guid> ValidateReference(CampaignState state, Guid caster, Guid[] targets, StructuredEffect effect)
    {
        if (!ValidEffect(effect)) return Result<Guid>.Fail("invalid_capability_seal");
        var spec = effect.CapabilitySeal!;
        if (!state.Characters.Any(c => c.Id == spec.CharacterId && c.Sheet is not null)
            || !(state.Assets?.Catalog?.Manifestations ?? []).Any(d => d.Id == spec.DefinitionId && d.Verified))
            return Result<Guid>.Fail("capability_seal_reference_unavailable");
        if (spec.CharacterId != caster && !targets.Contains(spec.CharacterId)) return Result<Guid>.Fail("invalid_manifestation_target");
        if (spec.DestructionAnchorItemId is { } anchorId)
        {
            var anchor = (state.Assets?.Items ?? []).SingleOrDefault(i => i.Id == anchorId);
            var model = (state.Assets?.Catalog?.Items ?? []).SingleOrDefault(m => anchor != null && m.Id == anchor.ModelId && m.Version == anchor.ModelVersion);
            if (anchor is null || model is null || InventoryRules.CanStack(model.Kind) || anchor.Quantity != 1 || InventoryRules.IsDestroyed(anchor)
                || anchor.OwnerCharacterId != caster && !targets.Contains(anchor.OwnerCharacterId))
                return Result<Guid>.Fail("capability_seal_anchor_unavailable");
        }
        if (Blocked(state, spec.CharacterId, spec.DefinitionId)) return Result<Guid>.Fail("capability_already_sealed");
        if (spec.DurationSeconds is { } duration)
        {
            var now = state.Timeline?.Seconds ?? 0;
            if (duration > decimal.MaxValue - now || now + duration <= now)
                return Result<Guid>.Fail("invalid_capability_seal");
        }
        return Result<Guid>.Success(spec.CharacterId);
    }

    internal static Result<CampaignState> Apply(CampaignState state, ManifestationInstance instance, StructuredEffect effect, AssetChange change)
    {
        if (change != new AssetChange(AssetAction.ApplyManifestationEffect, Id: instance.Id, Reason: change.Reason,
            EffectOrder: effect.Order, CharacterId: change.CharacterId, ManualAcknowledgement: change.ManualAcknowledgement))
            return Result<CampaignState>.Fail("invalid_capability_seal_command");
        var reference = ValidateReference(state, instance.CasterId, instance.Targets, effect);
        if (!reference.IsSuccess) return Result<CampaignState>.Fail(reference.Error!);
        if (change.CharacterId is { } target && target != reference.Value) return Result<CampaignState>.Fail("invalid_manifestation_target");
        var spec = effect.CapabilitySeal!;
        var assets = state.Assets!;
        var now = state.Timeline?.Seconds ?? 0;
        var id = instance.Id + ":seal:" + effect.Order;
        if ((assets.CapabilitySeals ?? []).Any(s => s.Id == id)) return Result<CampaignState>.Fail("capability_seal_conflict");
        var seal = new CapabilitySeal(id, spec.CharacterId, spec.DefinitionId, instance.Id, effect.Order, now,
            spec.DurationSeconds is { } duration ? now + duration : null, DestructionAnchorItemId: spec.DestructionAnchorItemId);
        return Result<CampaignState>.Success(state with { Assets = assets with { CapabilitySeals = [.. assets.CapabilitySeals ?? [], seal] } });
    }

    internal static Result<CampaignState> Release(CampaignState state, AssetChange change)
    {
        if (change.Id is null || change != new AssetChange(AssetAction.ReleaseCapabilitySeal, Id: change.Id, Reason: change.Reason))
            return Result<CampaignState>.Fail("invalid_capability_seal_command");
        var now = state.Timeline?.Seconds ?? 0;
        var assets = state.Assets!;
        var seal = (assets.CapabilitySeals ?? []).SingleOrDefault(s => s.Id == change.Id && Active(s, now));
        if (seal is null) return Result<CampaignState>.Fail("capability_seal_unavailable");
        if (seal.DestructionAnchorItemId is { } anchorId
            && !(assets.Items ?? []).Any(i => i.Id == anchorId && InventoryRules.IsDestroyed(i)))
            return Result<CampaignState>.Fail("capability_seal_anchor_intact");
        return Result<CampaignState>.Success(state with
        {
            Assets = assets with { CapabilitySeals = assets.CapabilitySeals!.Select(s => s.Id == seal.Id ? s with { ReleasedAt = now } : s).ToArray() }
        });
    }
}
