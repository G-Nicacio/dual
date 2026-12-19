using Dualidade.Domain;

namespace Dualidade.Rules;

// Composição interna de consequências manuais já resolvidas. Não é um comando HTTP,
// autorização de acesso, ataque automático ou substituto da transação da campanha.
public static class ManifestationCommitRules
{
    public static Result<CampaignState> ResolveImmediate(CampaignState original, long expectedRevision, Guid commandId,
        AssetChange activation, ImmediateEffectTarget[] targets)
    {
        if (original.Revision != expectedRevision) return Result<CampaignState>.Fail("stale_revision");
        if (activation.Action != AssetAction.RecordManifestation || targets is null || targets.Length > 100
            || targets.Any(t => t is null) || targets.Select(t => t.Order).Distinct().Count() != targets.Length)
            return Result<CampaignState>.Fail("invalid_manifestation_commit");

        // A mesma validação e cobrança da ativação existente; nenhum candidato é persistido aqui.
        var activated = AssetEngine.Apply(original, commandId, activation);
        if (!activated.IsSuccess) return activated;
        return ResolveActivatedImmediate(activated.Value!, commandId, activation, targets);
    }

    internal static Result<CampaignState> ResolveActivatedImmediate(CampaignState candidate, Guid commandId,
        AssetChange activation, ImmediateEffectTarget[] targets)
    {
        if (targets.Length > 100 || targets.Any(t => t is null) || targets.Select(t => t.Order).Distinct().Count() != targets.Length)
            return Result<CampaignState>.Fail("invalid_manifestation_commit");
        var id = activation.Id ?? commandId.ToString("N");
        var instance = candidate.Assets!.Instances!.Single(i => i.Id == id);
        if (instance.Status != InstanceStatus.Active) return Result<CampaignState>.Fail("manifestation_unavailable");
        var effects = instance.Effects.Where(e => ManifestationEffects.Matches(e, instance.ResolutionOutcome)).OrderBy(e => e.Order).ToArray();
        // Somente os efeitos imediatos fixos já suportados, sem decisão adicional ou duração inventada.
        if (effects.Any(e => e.Operation is not (EffectOperation.Damage or EffectOperation.Energy)))
            return Result<CampaignState>.Fail("manifestation_commit_requires_arbitration");
        if (!effects.Select(e => e.Order).SequenceEqual(targets.Select(t => t.Order)))
            return Result<CampaignState>.Fail("invalid_manifestation_commit");
        foreach (var target in targets)
        {
            var applied = AssetEngine.Apply(candidate, commandId, new(AssetAction.ApplyManifestationEffect,
                Id: id, Reason: activation.Reason, CharacterId: target.CharacterId, EffectOrder: target.Order));
            if (!applied.IsSuccess) return applied;
            candidate = applied.Value!;
        }
        // A transação grava o snapshot e o recibo, não o payload do comando. Conservar
        // os alvos efetivamente resolvidos no próprio registro reservado da instância.
        var assets = candidate.Assets!;
        return Result<CampaignState>.Success(candidate with
        {
            Assets = assets with { Instances = assets.Instances!.Select(i => i.Id == id ? i with { ImmediateTargets = targets.ToArray() } : i).ToArray() }
        });
    }
}
