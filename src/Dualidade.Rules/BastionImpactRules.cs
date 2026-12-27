using Dualidade.Domain;
namespace Dualidade.Rules;

// Somente impactos diretos tipados passam por esta fronteira. Liquidação/residual/vital não a invocam.
public static class BastionImpactRules
{
    public static bool Eligible(DamageComponent c) => c.Direct && !c.BypassesBarriers;
    public static DamageComponent[] Reduce(DamageComponent[] source, decimal capacity)
    {
        var total = source.Where(Eligible).Sum(c => c.Amount);
        if (capacity <= 0 || total <= 0) return source;
        var remaining = Math.Max(0, total - capacity);
        var result = source.Select(c => Eligible(c) ? c with { Amount = c.Amount * (remaining / total) } : c).ToArray();
        // Corrige somente o quantum decimal de representação; nenhum rateio inteiro na absorção.
        var residual = remaining - result.Where(Eligible).Sum(c => c.Amount);
        if (residual != 0)
        {
            var index = Enumerable.Range(0, source.Length).Where(i => Eligible(source[i])).OrderByDescending(i => source[i].Amount).First();
            result[index] = result[index] with { Amount = result[index].Amount + residual };
        }
        return result;
    }
    public static Result<DamageResolution> Resolve(CombatSession s, Guid target, DamageComponent[] source,
        DamageTrait[] traits, MitigationPolicy[] mitigation, decimal hpMaximum, decimal? attackTotal = null,
        decimal? blockDefense = null, bool halfBlock = false, decimal offensiveMultiplier = 1, string? impactId = null, decimal blockPierce = 0)
    {
        // Validar antes de consumir capacidade persistente. Sem segundo pipeline de dano.
        var valid = CombatMath.Damage(source, traits, mitigation, hpMaximum, attackTotal, blockDefense, halfBlock, offensiveMultiplier, blockPierce: blockPierce);
        if (!valid.IsSuccess) return valid;
        var layers = RacialBastionRules.AbsorbLayers(s, target, source, offensiveMultiplier, impactId);
        var result = CombatMath.Damage(source, traits, mitigation, hpMaximum, attackTotal, blockDefense, halfBlock, offensiveMultiplier, layers.Conventional, layers.Fortress, blockPierce);
        // A barreira é de quem a ergueu, não necessariamente do alvo protegido.
        return !result.IsSuccess || result.Value!.Stages is not { } stages ? result : Result<DamageResolution>.Success(result.Value with
        {
            Stages = stages.Select(p => p.Kind != PreventionKind.Barrier ? p : p with { AuthorId = p.Detail == "fortress" ? layers.FortressOwner : layers.Guard }).ToArray()
        });
    }
}
