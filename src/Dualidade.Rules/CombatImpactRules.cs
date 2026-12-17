using Dualidade.Domain;

namespace Dualidade.Rules;

// Metadados internos explícitos: tipo de dano não determina natureza da fonte.
// Unspecified não equivale a uma origem convencional comprovada.
public enum DamageSourceNature { Unspecified, Divine, Demonic }
public sealed record DamageComponentSource(Guid? CharacterId = null, string? InstanceId = null,
    string? DefinitionId = null, string? DefinitionVersion = null, DamageSourceNature Nature = DamageSourceNature.Unspecified);
public sealed record AppliedImpactComponent(DamageComponent Resolved, decimal Applied, DamageComponentSource? Source)
{
    public decimal Overkill => Resolved.Amount - Applied;
}
public sealed record CombatImpactCandidate(SheetState Sheet, string ImpactId, decimal At, decimal Applied, decimal Overkill,
    AppliedImpactComponent[] Components);

public static class CombatImpactRules
{
    // Somente resolução já mitigada pelo motor. Não rola dados, não autoriza,
    // não cobra vitalidade e não aplica novamente imunidade/bloqueio/mitigação.
    // Metadados adicionais ficam no candidato reservado, não em contratos de rede.
    public static Result<CombatImpactCandidate> ApplyResolved(SheetState sheet, DamageResolution damage, string id,
        decimal time, bool critical = false, DamageComponentSource?[]? sources = null)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(id) || time < 0 || damage.Final < 0 || damage.Components is not { Length: > 0 }
                || damage.Components.Any(c => c is null || c.Amount < 0 || !Enum.IsDefined(c.Type) || ((int)c.Restrictions & ~7) != 0)
                || damage.Components.Sum(c => c.Amount) != damage.Final
                || sources is not null && (sources.Length != damage.Components.Length || sources.Any(s => s is not null && !ValidSource(s))))
                return Result<CombatImpactCandidate>.Fail("invalid_combat_damage");
            if (damage.Final == 0)
                return Result<CombatImpactCandidate>.Success(new(sheet, id, time, 0, 0,
                    damage.Components.Select((c, i) => new AppliedImpactComponent(c, 0, sources?[i])).ToArray()));
            if (sheet.Resources?.Health is not { } health || sheet.CurrentHp is not { } before || before < 0)
                return Result<CombatImpactCandidate>.Fail("health_not_recorded");
            var originalParcels = health.Parcels ?? [];
            // Um impacto misto continua sendo um único dano para HP e sobrevivência.
            var result = HealthRules.Damage(sheet, new(HealthAction.Damage, damage.Final, Origin: "Combate " + id, Critical: critical), id, time);
            if (!result.IsSuccess) return Result<CombatImpactCandidate>.Fail(result.Error!);
            var applied = Math.Min(before, damage.Final);
            var allocated = CombatMath.Allocate(damage.Components, applied);
            var parcels = allocated.Select((c, i) => new HealthParcel(id + ":" + i, c.Type switch { DamageType.Solar => HealthParcelKind.Solar, DamageType.Cursed => HealthParcelKind.Cursed, _ => HealthParcelKind.Conventional },
                "Combate " + id + ":" + c.Type, c.Amount, c.Amount, c.Restrictions | (c.Type == DamageType.Solar ? HealingRestriction.NoRegeneration : HealingRestriction.None), time)).Where(p => p.Applied > 0).ToArray();
            var next = result.Value!;
            next = next with { Resources = next.Resources! with { Health = next.Resources!.Health! with { Parcels = [.. originalParcels, .. parcels] } } };
            if (next.Resources!.Health!.Life == LifeState.Dying && next.Resources.Health.DeathFailures >= 3 + Math.Max(0, Numbers.Floor(CombatMath.Mod(next, AttributeKind.Will) / 3)))
                next = next with { Resources = next.Resources with { Health = next.Resources.Health with { Life = LifeState.Dead } } };
            var components = damage.Components.Select((c, i) => new AppliedImpactComponent(c, allocated[i].Amount, sources?[i])).ToArray();
            return Result<CombatImpactCandidate>.Success(new(next, id, time, applied, damage.Final - applied, components));
        }
        catch (OverflowException) { return Result<CombatImpactCandidate>.Fail("numeric_overflow"); }
    }

    private static bool ValidSource(DamageComponentSource source) => Enum.IsDefined(source.Nature)
        && source.CharacterId != Guid.Empty
        && (source.InstanceId is null || !string.IsNullOrWhiteSpace(source.InstanceId))
        && (source.DefinitionId is null && source.DefinitionVersion is null
            || !string.IsNullOrWhiteSpace(source.DefinitionId) && !string.IsNullOrWhiteSpace(source.DefinitionVersion));
}
