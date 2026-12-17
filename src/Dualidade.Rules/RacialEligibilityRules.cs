using Dualidade.Domain;

namespace Dualidade.Rules;

// Diagnóstico racial reservado. Eligible satisfaz apenas este requisito, nunca autoriza uma execução.
public enum RacialEligibility { Unknown, Eligible, Ineligible }

public static class RacialEligibilityRules
{
    public static RacialEligibility Avatar(RacialIdentity? identity)
    {
        if (!RacialIdentityRules.Validate(identity).IsSuccess) return RacialEligibility.Unknown;
        return identity?.Origin switch
        {
            RacialOrigin.Human or RacialOrigin.Hybrid => RacialEligibility.Eligible,
            RacialOrigin.PureDemon or RacialOrigin.PureGoddess or RacialOrigin.Profane => RacialEligibility.Ineligible,
            _ => RacialEligibility.Unknown
        };
    }

    // D03/R16: apenas os requisitos de origem, estágio e morte verdadeira.
    // Elegível não concede Ressurgimento, não restaura recursos e não consome uma concessão.
    public static RacialEligibility InstinctiveResurgence(SheetState sheet)
    {
        var identity = sheet.RacialIdentity;
        if (identity is null || identity.Origin is null || !RacialIdentityRules.Validate(identity).IsSuccess)
            return RacialEligibility.Unknown;
        if (identity.Origin != RacialOrigin.Hybrid) return RacialEligibility.Ineligible;
        if (identity.Stage is null) return RacialEligibility.Unknown;
        if (identity.Stage is HybridStage.Unawareness or HybridStage.Assimilation)
            return RacialEligibility.Ineligible;
        // Nunca deduzir morte verdadeira de HP zero ou de um estado congelado não arbitrado.
        if (sheet.Resources?.Health is not { } health || health.Frozen || !HealthRules.Validate(sheet).IsSuccess)
            return RacialEligibility.Unknown;
        return health.Life switch
        {
            LifeState.Dead => RacialEligibility.Eligible,
            LifeState.Alive or LifeState.Dying => RacialEligibility.Ineligible,
            _ => RacialEligibility.Unknown
        };
    }

    // D03/D06: suscetibilidade racial, não resistência ao tipo de dano nem autorização de um tick.
    // A natureza efetiva do híbrido parcial exige evidência externa autoritativa da forma atual.
    public static RacialEligibility SolarWeakness(RacialIdentity? identity, RacialEnergyNature? confirmedEffectiveNature = null) =>
        PartialFormWeakness(identity, confirmedEffectiveNature, RacialEnergyNature.Demonic, RacialOrigin.PureDemon);

    public static RacialEligibility CursedCorrosionWeakness(RacialIdentity? identity, RacialEnergyNature? confirmedEffectiveNature = null) =>
        PartialFormWeakness(identity, confirmedEffectiveNature, RacialEnergyNature.Divine, RacialOrigin.PureGoddess);

    private static RacialEligibility PartialFormWeakness(RacialIdentity? identity, RacialEnergyNature? effectiveNature,
        RacialEnergyNature susceptibleNature, RacialOrigin susceptibleOrigin)
    {
        if (!RacialIdentityRules.Validate(identity).IsSuccess || identity?.Origin is null)
            return RacialEligibility.Unknown;
        if (identity.Origin == RacialOrigin.Profane) return RacialEligibility.Unknown;
        if (identity.Origin != RacialOrigin.Hybrid)
            return identity.Origin == susceptibleOrigin ? RacialEligibility.Eligible : RacialEligibility.Ineligible;
        if (identity.Stage == HybridStage.Assimilation) return RacialEligibility.Ineligible;
        if (identity.Stage is null || effectiveNature is null || !Enum.IsDefined(effectiveNature.Value))
            return RacialEligibility.Unknown;
        return effectiveNature == susceptibleNature ? RacialEligibility.Eligible : RacialEligibility.Ineligible;
    }

    // A evidência de Máscara deve vir do estado autoritativo, não do cliente, aparência ou natureza registrada.
    // Sem integração ao estado ativo neste lote; null significa que essa evidência não existe.
    public static RacialEligibility ConventionalVox(RacialIdentity? identity, bool? demonicMaskActive = null)
    {
        if (!RacialIdentityRules.Validate(identity).IsSuccess) return RacialEligibility.Unknown;
        if (identity?.Origin == RacialOrigin.PureDemon) return RacialEligibility.Ineligible;
        if (identity?.Origin is RacialOrigin.Human or RacialOrigin.PureGoddess)
            return demonicMaskActive == true ? RacialEligibility.Unknown : RacialEligibility.Eligible;
        if (identity is not { Origin: RacialOrigin.Hybrid }) return RacialEligibility.Unknown;
        // Decisões do diretor em 17/12: ambas as Assimilações mantêm compatibilidade racial com Vox.
        if (identity is { Stage: HybridStage.Assimilation, Nature: RacialEnergyNature.Demonic })
            return RacialEligibility.Eligible;
        if (identity is { Stage: HybridStage.Assimilation, Nature: RacialEnergyNature.Divine })
            return demonicMaskActive == true ? RacialEligibility.Unknown : RacialEligibility.Eligible;
        if (demonicMaskActive == true) return RacialEligibility.Ineligible;
        // Ausência de Máscara não prova forma humana em Assimilação ou estágio desconhecido.
        if (demonicMaskActive == false && identity.Stage is (HybridStage.Unawareness or HybridStage.Conflict
            or HybridStage.Coexistence or HybridStage.Acceptance))
            return RacialEligibility.Eligible;
        return RacialEligibility.Unknown;
    }
}
