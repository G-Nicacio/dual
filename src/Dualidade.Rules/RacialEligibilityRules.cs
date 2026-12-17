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

    // A evidência de Máscara deve vir do estado autoritativo, não do cliente, aparência ou natureza registrada.
    // Sem integração ao estado ativo neste lote; null significa que essa evidência não existe.
    public static RacialEligibility ConventionalVox(RacialIdentity? identity, bool? demonicMaskActive = null)
    {
        if (!RacialIdentityRules.Validate(identity).IsSuccess) return RacialEligibility.Unknown;
        if (identity?.Origin == RacialOrigin.PureDemon) return RacialEligibility.Ineligible;
        if (identity?.Origin is RacialOrigin.Human or RacialOrigin.PureGoddess)
            return demonicMaskActive == true ? RacialEligibility.Unknown : RacialEligibility.Eligible;
        if (identity is not { Origin: RacialOrigin.Hybrid }) return RacialEligibility.Unknown;
        if (demonicMaskActive == true) return RacialEligibility.Ineligible;
        // Ausência de Máscara não prova forma humana em Assimilação ou estágio desconhecido.
        if (demonicMaskActive == false && identity.Stage is (HybridStage.Unawareness or HybridStage.Conflict
            or HybridStage.Coexistence or HybridStage.Acceptance))
            return RacialEligibility.Eligible;
        return RacialEligibility.Unknown;
    }
}
