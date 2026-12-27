using Dualidade.Domain;

namespace Dualidade.Rules;

// Candidato de engenharia L04-C2a: não é comando, perfil de ataque, catálogo ou autorização.
// O executor de combate futuro deve vincular a revisão aprovada, validar alvos/ação/geometria
// e publicar pagamento, reações e impactos somente pelo fluxo transacional existente.
public sealed record StrahlSalvoCandidate(StrahlSalvoKind Kind, Guid[] Targets, decimal ReferenceCost,
    decimal DamagePerBeam, int AccuracyBonus, bool Proximity, bool Amplified, EnergyUseOutcome Payment)
{
    // Distância fornecida pelo motor espacial, nunca pelo cliente. DM02 não afeta salvas.
    public decimal DamageAt(decimal distance) => DamagePerBeam * (Proximity ? StrahlTalentRules.Proximity(distance) : 1);
}

public static class StrahlSalvoRules
{
    // Valores homologados pelo diretor em 18/12; publicação canônica continua no L11.
    public const decimal SalvenReference = 5000, SalvenDamage = 800, SalvenGrowth = 1.5m;
    public const decimal SplitterReference = 4500, SplitterDamage = 400, SplitterGrowth = 1.5m;

    public static Result<decimal> Reference(StrahlSalvoKind kind, int count, bool amplified = false)
    {
        if (!Enum.IsDefined(kind) || count <= 0) return Result<decimal>.Fail("invalid_strahl_salvo");
        try
        {
            var marginal = kind == StrahlSalvoKind.Salvenstrahl ? SalvenReference : SplitterReference;
            var growth = kind == StrahlSalvoKind.Salvenstrahl ? SalvenGrowth : SplitterGrowth;
            var total = marginal;
            // Sem teto ficcional. Mesmo int.MaxValue termina cedo por overflow decimal;
            // não alocar vetores de feixes para calcular uma quantidade solicitada.
            for (var i = 1; i < count; i++)
            {
                marginal = checked(marginal * growth);
                total = checked(total + marginal);
            }
            return Result<decimal>.Success(checked(total * (amplified ? 1.5m : 1)));
        }
        catch (OverflowException) { return Result<decimal>.Fail("numeric_overflow"); }
    }

    // O candidato não consome ação/RNG e não dispara. Nenhum chamador de produção nesta etapa.
    public static Result<StrahlSalvoCandidate> Prepare(SheetState sheet, StrahlSalvoKind kind, Guid actor,
        Guid[]? targets, string policyId, string manifestationId, decimal time, TalentDefinition[]? catalog = null,
        bool amplified = false, bool crimson = false, CampaignState? campaign = null)
    {
        if (!Enum.IsDefined(kind) || actor == Guid.Empty || targets is not { Length: > 0 }
            || targets.Any(t => t == Guid.Empty || t == actor)
            || kind == StrahlSalvoKind.Salvenstrahl && targets.Any(t => t != targets[0]))
            return Result<StrahlSalvoCandidate>.Fail("invalid_strahl_salvo_targets");
        var reference = Reference(kind, targets.Length, amplified);
        if (!reference.IsSuccess) return Result<StrahlSalvoCandidate>.Fail(reference.Error!);
        var access = RacialAccessRules.Inspect(sheet);
        if (access.DemonicEnergy != RacialEligibility.Eligible || access.Form == RacialForm.ResurgenceDemonic)
            return Result<StrahlSalvoCandidate>.Fail("strahl_racial_access_required");
        if (sheet.Resources is not { Health: not null } resources || sheet.CurrentEnergy is null)
            return Result<StrahlSalvoCandidate>.Fail("resources_not_initialized");
        var valid = EnergyRules.Validate(sheet);
        if (!valid.IsSuccess) return Result<StrahlSalvoCandidate>.Fail(valid.Error!);
        var policy = (resources.Policies ?? []).SingleOrDefault(p => p.Id == policyId);
        var baseReference = kind == StrahlSalvoKind.Salvenstrahl ? SalvenReference : SplitterReference;
        if (policy is not
            {
                Category: EnergyCategory.Strahl, Origin: EnergyOrigin.Own, IgnoreLimit: true,
                VitalPayment: false, EcoEligible: false, Maintenance: false, SurchargeApplies: true
            }
            || policy.ReferenceCost != baseReference || string.IsNullOrWhiteSpace(manifestationId)
            || EnergyRules.Manifestation(policy) != manifestationId)
            return Result<StrahlSalvoCandidate>.Fail("strahl_policy_unavailable");
        var control = policy.ControlOverride is { } legacy ? EnergyRules.LegacyControl(legacy) : EnergyRules.ControlLevel(sheet);
        if (control is null or 0) return Result<StrahlSalvoCandidate>.Fail("control_resolution_required");
        TalentAcquisition? use = null;
        if (amplified)
        {
            use = StrahlTalentRules.Acquisition(sheet, catalog, TalentEffectKind.StrahlDevastation);
            if (use?.RemainingUses is not > 0) return Result<StrahlSalvoCandidate>.Fail("strahl_amplification_unavailable");
        }
        // Uma política temporária, mesma identidade estável, um ceil e uma sobrecarga pelo motor de Energy.
        // A política armazenada não é alterada e nunca se habilita pagamento vital para variantes.
        policy = policy with { ReferenceCost = reference.Value };
        if (crimson) policy = policy with { ControlOverride = Math.Max(EnergyRules.ControlMultiplier(control), RacialCapabilityRules.Doskonalosc(sheet) ? 1 : .95m) };
        var payment = EnergyRules.Pay(campaign, sheet, [policy], false, time);
        if (!payment.IsSuccess) return Result<StrahlSalvoCandidate>.Fail(payment.Error!);
        var paid = payment.Value!;
        if (use is not null)
            paid = paid with { Sheet = paid.Sheet with { Talents = paid.Sheet.Talents.Select(t => t == use ? t with { RemainingUses = t.RemainingUses - 1 } : t).ToArray() } };
        var damage = (kind == StrahlSalvoKind.Salvenstrahl ? SalvenDamage : SplitterDamage) * (amplified ? 1.5m : 1);
        return Result<StrahlSalvoCandidate>.Success(new(kind, targets.ToArray(), reference.Value, damage,
            StrahlTalentRules.Has(sheet, catalog, TalentEffectKind.StrahlProjection) ? 2 : 0,
            StrahlTalentRules.Has(sheet, catalog, TalentEffectKind.StrahlProximity), amplified, paid));
    }
}
