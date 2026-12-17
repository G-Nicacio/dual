using Dualidade.Domain;

namespace Dualidade.Rules;

public enum RacialForm { Unknown, Human, Demonic, Divine, AssimilatedDemonic, AssimilatedDivine, ResurgenceDemonic, ResurgenceDivine }

// Diagnóstico interno, calculado a partir da ficha autoritativa atual. Nenhum campo de cliente,
// conhecimento, aptidão, permissão, custo ou executor é concedido por estes resultados.
// DemonicEnergy/DivineEnergy descrevem a natureza nativa atual, não as exceções da Aceitação.
public sealed record RacialAccessAssessment(RacialForm Form, RacialEligibility Vox,
    RacialEligibility DemonicEnergy, RacialEligibility DivineEnergy,
    RacialEligibility SolarWeakness, RacialEligibility CursedCorrosionWeakness);

public static class RacialAccessRules
{
    public static RacialAccessAssessment Inspect(SheetState sheet)
    {
        if (!RacialIdentityRules.Validate(sheet.RacialIdentity).IsSuccess || !AscensionBudgetRules.Validate(sheet).IsSuccess
            || !RacialResurgenceRules.Validate(sheet).IsSuccess) return Unknown();
        var identity = sheet.RacialIdentity;
        var form = ResolveForm(sheet);
        if (form == RacialForm.Unknown)
        {
            // A exclusão das fraquezas pela Assimilação independe da natureza ainda desconhecida.
            return identity is { Origin: RacialOrigin.Hybrid, Stage: HybridStage.Assimilation }
                ? Unknown() with { SolarWeakness = RacialEligibility.Ineligible, CursedCorrosionWeakness = RacialEligibility.Ineligible }
                : Unknown();
        }
        var demonic = form is RacialForm.Demonic or RacialForm.AssimilatedDemonic or RacialForm.ResurgenceDemonic;
        var divine = form is RacialForm.Divine or RacialForm.AssimilatedDivine or RacialForm.ResurgenceDivine;
        var exceptional = form is RacialForm.ResurgenceDemonic or RacialForm.ResurgenceDivine;
        // O arsenal excepcional e as fraquezas durante Ressurgimento exigem o adaptador futuro;
        // não deduzir que a forma excepcional segue todas as regras da Ascensão convencional.
        var effective = form switch
        {
            RacialForm.Human => RacialEnergyNature.Human,
            RacialForm.Demonic => RacialEnergyNature.Demonic,
            RacialForm.Divine => RacialEnergyNature.Divine,
            _ => (RacialEnergyNature?)null
        };
        return new(form, exceptional ? RacialEligibility.Unknown : RacialEligibilityRules.ConventionalVox(identity, demonic),
            Known(demonic), Known(divine),
            exceptional ? RacialEligibility.Unknown : RacialEligibilityRules.SolarWeakness(identity, effective),
            exceptional ? RacialEligibility.Unknown : RacialEligibilityRules.CursedCorrosionWeakness(identity, effective));
    }

    private static RacialForm ResolveForm(SheetState sheet)
    {
        var identity = sheet.RacialIdentity;
        if (identity is null) return RacialForm.Unknown;
        if (sheet.Resurgence is { RemainingIntegrity: > 0 })
        {
            if (sheet.ConventionalAscensionActive == true) return RacialForm.Unknown;
            return identity.Nature switch
            {
                RacialEnergyNature.Demonic => RacialForm.ResurgenceDemonic,
                RacialEnergyNature.Divine => RacialForm.ResurgenceDivine,
                _ => RacialForm.Unknown
            };
        }
        if (identity.Origin != RacialOrigin.Hybrid) return identity.Origin switch
        {
            RacialOrigin.Human when identity.Nature is null or RacialEnergyNature.Human => RacialForm.Human,
            RacialOrigin.PureDemon when identity.Nature is null or RacialEnergyNature.Demonic => RacialForm.Demonic,
            RacialOrigin.PureGoddess when identity.Nature is null or RacialEnergyNature.Divine => RacialForm.Divine,
            _ => RacialForm.Unknown
        };
        if (identity.Stage == HybridStage.Assimilation) return identity.Nature switch
        {
            RacialEnergyNature.Demonic => RacialForm.AssimilatedDemonic,
            RacialEnergyNature.Divine => RacialForm.AssimilatedDivine,
            _ => RacialForm.Unknown
        };
        // Desconhecimento continua arbitrado. Um registro nulo não prova forma humana.
        if (identity.Stage is not (HybridStage.Conflict or HybridStage.Coexistence or HybridStage.Acceptance)) return RacialForm.Unknown;
        if (sheet.ConventionalAscensionActive == false) return RacialForm.Human;
        if (sheet.ConventionalAscensionActive != true) return RacialForm.Unknown;
        return identity.Nature switch
        {
            RacialEnergyNature.Demonic => RacialForm.Demonic,
            RacialEnergyNature.Divine => RacialForm.Divine,
            _ => RacialForm.Unknown
        };
    }

    private static RacialEligibility Known(bool eligible) => eligible ? RacialEligibility.Eligible : RacialEligibility.Ineligible;
    private static RacialAccessAssessment Unknown() => new(RacialForm.Unknown, RacialEligibility.Unknown,
        RacialEligibility.Unknown, RacialEligibility.Unknown, RacialEligibility.Unknown, RacialEligibility.Unknown);
}
