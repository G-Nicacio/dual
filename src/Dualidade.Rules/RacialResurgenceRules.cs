using Dualidade.Domain;

namespace Dualidade.Rules;

public sealed record ResurgencePreparation(RacialEnergyNature Nature, decimal Integrity, decimal HpTarget, decimal EnergyTarget);
public enum ResurgenceTrigger { Instinctive, Voluntary }
public sealed record ResurgenceTriggerAssessment(ResurgenceTrigger Trigger, RacialEligibility Eligibility, string Reason,
    bool ActivationAvailable = false);

public sealed record ResurgenceVoluntaryWindowAssessment(RacialEligibility Eligibility, string Reason,
    bool ConsumesFullMovementActionOnFutureActivation = false, bool BotMayProposeRemainingMainAction = false)
{
    public bool ActivationAvailable => false;
}

// ADR 0014: transições reservadas de ficha; o adaptador transacional de combate ainda não as expõe.
public static class RacialResurgenceRules
{
    public const int AwakeningDifficulty = 30;
    public const int OrdinaryAwakeningDifficulty = 15;

    // Diagnóstico puro; não concede a forma nem calcula restauração voluntária ainda não decidida.
    public static ResurgenceTriggerAssessment AssessTrigger(SheetState sheet, ResurgenceTrigger trigger,
        bool? alreadyUsedInCampaign, bool deliberateRequest = false, bool gameMasterApproval = false)
    {
        if (!Enum.IsDefined(trigger)) return new(trigger, RacialEligibility.Ineligible, "invalid_resurgence_trigger");
        if (sheet.Resurgence is not null || alreadyUsedInCampaign == true)
            return new(trigger, RacialEligibility.Ineligible, "resurgence_already_used_in_campaign");
        if (alreadyUsedInCampaign is null) return new(trigger, RacialEligibility.Unknown, "resurgence_usage_not_confirmed");
        if (trigger == ResurgenceTrigger.Instinctive)
            return new(trigger, RacialEligibilityRules.InstinctiveResurgence(sheet), "resurgence_instinctive_requires_true_death");
        var identity = sheet.RacialIdentity;
        if (identity is null || !RacialIdentityRules.Validate(identity).IsSuccess || identity.Origin is null || identity.Stage is null)
            return new(trigger, RacialEligibility.Unknown, "resurgence_identity_not_confirmed");
        if (identity.Origin != RacialOrigin.Hybrid || identity.Stage is HybridStage.Unawareness or HybridStage.Assimilation)
            return new(trigger, RacialEligibility.Ineligible, "resurgence_stage_ineligible");
        if (identity.Nature is not (RacialEnergyNature.Demonic or RacialEnergyNature.Divine))
            return new(trigger, RacialEligibility.Unknown, "resurgence_nature_not_confirmed");
        if (!deliberateRequest || !gameMasterApproval)
            return new(trigger, RacialEligibility.Ineligible, "resurgence_deliberation_and_gm_approval_required");
        return new(trigger, RacialEligibility.Eligible, "resurgence_peak_and_bot_required");
    }

    // D09-183/184: a prospective window only. The caller must obtain these facts from the
    // authoritative encounter and GM; do not use this diagnostic to consume a turn or activate.
    public static ResurgenceVoluntaryWindowAssessment AssessVoluntaryWindow(SheetState sheet, bool? alreadyUsedInCampaign,
        bool deliberateRequest, bool gameMasterApproval, bool exceptionalCircumstanceConfirmed,
        bool ownTurn, bool fullMovementActionAvailable, bool remainingMainActionAvailable)
    {
        var trigger = AssessTrigger(sheet, ResurgenceTrigger.Voluntary, alreadyUsedInCampaign, deliberateRequest, gameMasterApproval);
        if (trigger.Eligibility != RacialEligibility.Eligible)
            return new(trigger.Eligibility, trigger.Reason);
        if (!exceptionalCircumstanceConfirmed)
            return new(RacialEligibility.Ineligible, "resurgence_exceptional_circumstance_required");
        if (!ownTurn)
            return new(RacialEligibility.Ineligible, "resurgence_own_turn_required");
        if (!fullMovementActionAvailable)
            return new(RacialEligibility.Ineligible, "resurgence_movement_action_required");
        return new(RacialEligibility.Eligible, "resurgence_peak_and_bot_required", true, remainingMainActionAvailable);
    }

    public static Result<bool> Validate(SheetState sheet)
    {
        if (sheet.Resurgence is not { } use) return Result<bool>.Success(true);
        if (use.CommandId == Guid.Empty || string.IsNullOrWhiteSpace(use.EncounterId) || use.EncounterId.Length > 200
            || use.InitialIntegrity <= 0 || use.RemainingIntegrity < 0 || use.RemainingIntegrity > use.InitialIntegrity
            || use.AwaitingAwakening && use.RemainingIntegrity != 0
            || use.HpReference <= 0
            || use.Wear is { } wear && !ResurgenceIntegrityRules.Valid(wear)
            || sheet.RacialIdentity is not
            {
                Origin: RacialOrigin.Hybrid, Nature: RacialEnergyNature.Demonic or RacialEnergyNature.Divine,
                Stage: HybridStage.Conflict or HybridStage.Coexistence or HybridStage.Acceptance or HybridStage.Assimilation
            }
            || (use.RemainingIntegrity > 0 || use.AwaitingAwakening) && sheet.RacialIdentity?.Stage == HybridStage.Assimilation)
            return Result<bool>.Fail("invalid_resurgence_record");
        return Result<bool>.Success(true);
    }

    // O chamador deverá comprovar autorização GM e histórico, e persistir sob o lock da campanha.
    // Não é cura convencional: preserva proveniência e lesões, zera apenas o déficit de HP restaurado.
    public static Result<SheetState> Grant(SheetState sheet, Guid commandId, string encounterId,
        bool? alreadyUsedInCampaign, decimal? confirmedIntegrity = null, MasteryDefinition[]? definitions = null,
        ResurgenceWear? wear = null)
    {
        if (commandId == Guid.Empty || string.IsNullOrWhiteSpace(encounterId) || encounterId.Length > 200)
            return Result<SheetState>.Fail("invalid_resurgence_record");
        var prepared = Prepare(sheet, alreadyUsedInCampaign, confirmedIntegrity, definitions);
        if (!prepared.IsSuccess) return Result<SheetState>.Fail(prepared.Error!);
        if (sheet.Resources?.Health is not { Frozen: false } health)
            return Result<SheetState>.Fail("resurgence_health_frozen");
        var p = prepared.Value!;
        var candidate = sheet with
        {
            CurrentHp = p.HpTarget,
            CurrentEnergy = p.EnergyTarget,
            ConventionalAscensionActive = sheet.ConventionalAscensionActive == true ? false : sheet.ConventionalAscensionActive,
            Resurgence = new(commandId, encounterId, p.Integrity, p.Integrity, Wear: wear, HpReference: p.HpTarget),
            Resources = sheet.Resources! with
            {
                Health = health with
                {
                    Life = LifeState.Alive,
                    LastMaximum = p.HpTarget,
                    DeathFailures = 0,
                    UnattributedDeficit = 0,
                    RequiresArbitration = false,
                    Parcels = (health.Parcels ?? []).Select(parcel => parcel with { Remaining = 0 }).ToArray()
                }
            }
        };
        candidate = VitalJournal.Add(candidate, new("resurgence", VitalCause.Resurgence, (sheet.CurrentHp ?? 0) - p.HpTarget, LifeState.Alive));
        return ValidCandidate(candidate, definitions);
    }

    // Dano de integridade já resolvido/arbitrado; não calcula acerto nem aplica dano corporal.
    public static Result<SheetState> DamageIntegrity(SheetState sheet, string encounterId, decimal amount,
        MasteryDefinition[]? definitions = null, decimal time = 0)
    {
        var valid = SheetRules.Validate(sheet, definitions);
        if (!valid.IsSuccess) return Result<SheetState>.Fail(valid.Error!);
        if (sheet.Resurgence is not { RemainingIntegrity: > 0 } use || use.EncounterId != encounterId)
            return Result<SheetState>.Fail("resurgence_not_active");
        if (amount <= 0) return Result<SheetState>.Fail("invalid_resurgence_integrity_damage");
        var remaining = use.RemainingIntegrity - Math.Min(amount, use.RemainingIntegrity);
        // Destruir a forma devolve controle e exige despertar, com a mesma regra de retorno de um golpe. Nenhum recurso é restaurado de novo.
        var worn = sheet with { Resurgence = use with { RemainingIntegrity = remaining, AwaitingAwakening = remaining == 0 } };
        return ValidCandidate(remaining == 0 && sheet.Resources?.Health is { Life: LifeState.Alive or LifeState.Dying } health ? ResurgenceIntegrityRules.Return(worn, time, health.Journal?.Length ?? 0) : worn, definitions);
    }

    // Resultado de dado produzido pelo motor no fim do turno; não gera RNG aqui.
    public static Result<SheetState> AttemptAwakening(SheetState sheet, int natural, MasteryDefinition[]? definitions = null, int? assistance = null)
    {
        var valid = SheetRules.Validate(sheet, definitions);
        if (!valid.IsSuccess) return Result<SheetState>.Fail(valid.Error!);
        if (sheet.Resurgence is not { AwaitingAwakening: true } use || sheet.Resources?.Health?.Life != LifeState.Alive
            || natural is < 1 or > 20 || assistance is < 1 or > 20 || !CombatMath.Available(sheet, AttributeKind.Will))
            return Result<SheetState>.Fail("resurgence_awakening_unavailable");
        return ValidCandidate(natural + CombatMath.Mod(sheet, AttributeKind.Will) + (assistance ?? 0) >= AwakeningDifficulty
            ? sheet with { Resurgence = use with { AwaitingAwakening = false } } : sheet, definitions);
    }

    private static Result<SheetState> ValidCandidate(SheetState sheet, MasteryDefinition[]? definitions)
    {
        var valid = SheetRules.Validate(sheet, definitions);
        return valid.IsSuccess ? Result<SheetState>.Success(sheet) : Result<SheetState>.Fail(valid.Error!);
    }

    // O futuro executor deve obter a evidência de uso anterior do personagem na campanha sob lock.
    // null é desconhecido, não significa que ainda existe uma concessão disponível.
    public static Result<ResurgencePreparation> Prepare(SheetState sheet, bool? alreadyUsedInCampaign,
        decimal? confirmedIntegrity = null, MasteryDefinition[]? definitions = null)
    {
        if (sheet.Resurgence is not null) return Result<ResurgencePreparation>.Fail("resurgence_already_used_in_campaign");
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
        var integrity = confirmedIntegrity ?? ResurgenceIntegrityRules.Maximum(sheet.Level);
        if (integrity <= 0) return Result<ResurgencePreparation>.Fail("invalid_resurgence_integrity");
        var energy = EnergyRules.Derive(sheet);
        if (!energy.IsSuccess) return Result<ResurgencePreparation>.Fail(energy.Error!);
        // Usar a reserva utilizável, não o estoque verdadeiro/protegido.
        return Result<ResurgencePreparation>.Success(new(nature, integrity,
            SheetRules.HpMaximum(sheet), energy.Value!.Reserve));
    }
}
