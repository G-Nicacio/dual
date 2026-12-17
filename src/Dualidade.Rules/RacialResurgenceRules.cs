using Dualidade.Domain;

namespace Dualidade.Rules;

public sealed record ResurgencePreparation(RacialEnergyNature Nature, decimal Integrity, decimal HpTarget, decimal EnergyTarget);

// ADR 0014: preparação reservada, sem ressurreição, concessão, pagamento ou alteração da ficha.
public static class RacialResurgenceRules
{
    public const int AwakeningDifficulty = 30;

    // O futuro executor deve obter a evidência de uso anterior do personagem na campanha sob lock.
    // null é desconhecido, não significa que ainda existe uma concessão disponível.
    public static Result<ResurgencePreparation> Prepare(SheetState sheet, bool? alreadyUsedInCampaign,
        decimal? confirmedIntegrity = null, MasteryDefinition[]? definitions = null)
    {
        if (alreadyUsedInCampaign is null)
            return Result<ResurgencePreparation>.Fail("resurgence_usage_not_confirmed");
        if (alreadyUsedInCampaign == true)
            return Result<ResurgencePreparation>.Fail("resurgence_already_used_in_campaign");
        if (RacialEligibilityRules.InstinctiveResurgence(sheet) != RacialEligibility.Eligible)
            return Result<ResurgencePreparation>.Fail("resurgence_death_or_stage_not_confirmed");
        if (sheet.RacialIdentity?.Nature is not { } nature || nature is not (RacialEnergyNature.Demonic or RacialEnergyNature.Divine))
            return Result<ResurgencePreparation>.Fail("resurgence_nature_not_confirmed");
        var valid = SheetRules.Validate(sheet, definitions);
        if (!valid.IsSuccess) return Result<ResurgencePreparation>.Fail(valid.Error!);
        var integrity = confirmedIntegrity ?? 100m * sheet.Level;
        if (integrity <= 0) return Result<ResurgencePreparation>.Fail("invalid_resurgence_integrity");
        var energy = EnergyRules.Derive(sheet);
        if (!energy.IsSuccess) return Result<ResurgencePreparation>.Fail(energy.Error!);
        // Usar a reserva utilizável, não o estoque verdadeiro/protegido.
        return Result<ResurgencePreparation>.Success(new(nature, integrity,
            SheetRules.HpMaximum(sheet), energy.Value!.Reserve));
    }
}
