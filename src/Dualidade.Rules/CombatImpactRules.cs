using Dualidade.Domain;

namespace Dualidade.Rules;

public sealed record AppliedImpactComponent(DamageComponent Resolved, decimal Applied, DamageComponentSource? Source, bool Deferred = false)
{
    public decimal Overkill => Deferred ? 0 : Resolved.Amount - Applied;
}
public sealed record CombatImpactCandidate(SheetState Sheet, string ImpactId, decimal At, decimal Applied, decimal Overkill,
    AppliedImpactComponent[] Components, bool Deferred = false);

public static class CombatImpactRules
{
    // Somente resolução já mitigada pelo motor. Não rola dados, não autoriza,
    // não cobra vitalidade e não aplica novamente imunidade/bloqueio/mitigação.
    // Parcelas aplicadas conservam metadados reservados; não são parâmetros de rede.
    // receiver identifica o dano que a própria pessoa causou a si; structure é a parte do mesmo golpe que atingiu a
    // Máscara ou a Auréola, também já resolvida.
    public static Result<CombatImpactCandidate> ApplyResolved(SheetState sheet, DamageResolution damage, string id,
        decimal time, bool critical = false, DamageComponentSource?[]? sources = null, DeferredAnatomy[]? anatomy = null, CampaignState? campaign = null,
        Guid? receiver = null, decimal structure = 0)
    {
        var applied = ApplyBody(sheet, damage, id, time, critical, sources, anatomy, campaign);
        if (!applied.IsSuccess || sheet.Resurgence is not { RemainingIntegrity: > 0 }) return applied;
        var impact = applied.Value!;
        var body = impact.Components.Where(c => receiver is null || c.Source is not { ReflectorId: null } source || source.CharacterId != receiver)
            .Sum(c => impact.Deferred ? c.Resolved.Amount : c.Applied);
        var settled = ResurgenceIntegrityRules.Settle(sheet, impact.Sheet, body, time, structure);
        return settled.IsSuccess ? Result<CombatImpactCandidate>.Success(impact with { Sheet = settled.Value! }) : Result<CombatImpactCandidate>.Fail(settled.Error!);
    }
    internal static Result<CombatImpactCandidate> ApplyBody(SheetState sheet, DamageResolution damage, string id,
        decimal time, bool critical, DamageComponentSource?[]? sources, DeferredAnatomy[]? anatomy = null, CampaignState? campaign = null)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(id) || time < 0 || damage.Final < 0 || damage.Components is not { Length: > 0 }
                || damage.Components.Any(c => c is null || c.Amount < 0 || !Enum.IsDefined(c.Type) || ((int)c.Restrictions & ~7) != 0)
                || damage.Components.Sum(c => c.Amount) != damage.Final
                || sources is not null && (sources.Length != damage.Components.Length || sources.Any(s => s is not null && !ValidSource(s))))
                return Result<CombatImpactCandidate>.Fail("invalid_combat_damage");
            if (damage.Final == 0)
                return Result<CombatImpactCandidate>.Success(new(VitalJournal.Prevented(sheet, id, damage, sources), id, time, 0, 0,
                    damage.Components.Select((c, i) => new AppliedImpactComponent(c, 0, sources?[i])).ToArray()));
            if (sheet.Resources?.Health is not { } health || sheet.CurrentHp is not { } before || before < 0)
                return Result<CombatImpactCandidate>.Fail("health_not_recorded");
            sheet = CorrosionRules.Capture(sheet, damage, id, time, sources);
            if (health.Frozen)
            {
                var deferred = damage.Components.Select((c, i) => new DeferredHealthComponent(id + ":" + i,
                    c.Type == DamageType.Solar ? HealthParcelKind.Solar : c.Type == DamageType.Cursed ? HealthParcelKind.Cursed : HealthParcelKind.Conventional,
                    "Combate " + id + ":" + c.Type, c.Amount, c.Restrictions, c.Type, c.Direct, sources?[i])).ToArray();
                var queued = TrwanieRules.Queue(sheet, new(id, time, deferred, critical, anatomy));
                return queued.IsSuccess ? Result<CombatImpactCandidate>.Success(new(VitalJournal.Prevented(queued.Value!, id, damage, sources), id, time, 0, 0,
                    damage.Components.Select((c, i) => new AppliedImpactComponent(c, 0, sources?[i], true)).ToArray(), true))
                    : Result<CombatImpactCandidate>.Fail(queued.Error!);
            }
            var originalParcels = health.Parcels ?? [];
            // Um impacto misto continua sendo um único dano para HP e sobrevivência.
            var result = HealthRules.Damage(sheet, new(HealthAction.Damage, damage.Final, Origin: "Combate " + id, Critical: critical), id, time);
            if (!result.IsSuccess) return Result<CombatImpactCandidate>.Fail(result.Error!);
            var applied = Math.Min(before, damage.Final);
            var allocated = AllocateEffective(damage.Components, applied, damage.Final);
            if (allocated.Sum(c => c.Amount) != applied || allocated.Where((c, i) => c.Amount < 0 || c.Amount > damage.Components[i].Amount).Any())
                return Result<CombatImpactCandidate>.Fail("invalid_combat_damage");
            var parcels = allocated.Select((c, i) => new HealthParcel(id + ":" + i, c.Type switch { DamageType.Solar => HealthParcelKind.Solar, DamageType.Cursed => HealthParcelKind.Cursed, _ => HealthParcelKind.Conventional },
                "Combate " + id + ":" + c.Type, c.Amount, c.Amount, c.Restrictions | (c.Type == DamageType.Solar ? HealingRestriction.NoRegeneration : HealingRestriction.None), time,
                new(id, c.Type, c.Direct, sources?[i]))).Where(p => p.Applied > 0).ToArray();
            var next = result.Value!;
            next = next with { Resources = next.Resources! with { Health = next.Resources!.Health! with { Parcels = [.. originalParcels, .. parcels] } } };
            if (next.Resources!.Health!.Life == LifeState.Dying && next.Resources.Health.DeathFailures >= CombatTurns.DeathFailureLimit(next, campaign))
                next = next with { Resources = next.Resources with { Health = next.Resources.Health with { Life = LifeState.Dead } } };
            next = VitalJournal.Amend(next, id, VitalCause.Damage, f => f with
            {
                Life = next.Resources!.Health!.Life,
                Prevention = damage.Stages,
                Shares = damage.Components.Select((c, i) => VitalJournal.Share(sources?[i], allocated[i].Amount, c.Amount - allocated[i].Amount)).ToArray()
            });
            var components = damage.Components.Select((c, i) => new AppliedImpactComponent(c, allocated[i].Amount, sources?[i])).ToArray();
            return Result<CombatImpactCandidate>.Success(new(next, id, time, applied, damage.Final - applied, components));
        }
        catch (OverflowException) { return Result<CombatImpactCandidate>.Fail("numeric_overflow"); }
        catch (InvalidOperationException error) { return Result<CombatImpactCandidate>.Fail(error.Message); }
    }

    // Conservar o rateio convencional existente quando válido. No clamp por HP,
    // nenhuma parcela efetiva pode ultrapassar a própria parcela pós-mitigação.
    // O resíduo fracionário não é uma segunda aplicação de dano.
    internal static DamageComponent[] AllocateEffective(DamageComponent[] components, decimal applied, decimal final)
    {
        var allocated = CombatMath.Allocate(components, applied);
        if (allocated.Where((c, i) => c.Amount > components[i].Amount).Any())
        {
            var values = allocated.Select((c, i) => Math.Min(c.Amount, components[i].Amount)).ToArray();
            var remaining = applied - values.Sum();
            foreach (var i in Enumerable.Range(0, values.Length)
                .OrderByDescending(i => applied * (components[i].Amount / final) - values[i]).ThenBy(i => i).ToArray())
            {
                if (remaining <= 0) break;
                var extra = Math.Min(remaining, components[i].Amount - values[i]);
                values[i] += extra;
                remaining -= extra;
            }
            allocated = components.Select((c, i) => c with { Amount = values[i] }).ToArray();
        }
        return allocated;
    }

    private static bool ValidSource(DamageComponentSource source) => Enum.IsDefined(source.Nature) && (source.Recovery is null || Enum.IsDefined(source.Recovery.Value))
        && source.CharacterId != Guid.Empty
        && (source.InstanceId is null || !string.IsNullOrWhiteSpace(source.InstanceId))
        && (source.DefinitionId is null && source.DefinitionVersion is null
            || !string.IsNullOrWhiteSpace(source.DefinitionId) && !string.IsNullOrWhiteSpace(source.DefinitionVersion));
}
