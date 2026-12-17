using Dualidade.Domain;

namespace Dualidade.Rules;

public enum AscensionBudgetKind { Unknown, Manual, Finite, Unlimited }
public sealed record AscensionBudget(AscensionBudgetKind Kind, int? MaximumRounds = null, int? RemainingRounds = null);

// D03: somente contabilidade. Não autoriza ativação, não decide frações de rodada ou agenda.
public static class AscensionBudgetRules
{
    private static int? Limit(HybridStage? stage) => stage switch
    {
        HybridStage.Conflict => 3,
        HybridStage.Coexistence => 6,
        HybridStage.Acceptance => 10,
        _ => null
    };

    public static Result<bool> Validate(SheetState sheet)
    {
        if (sheet.AscensionUsage is not { } usage) return Result<bool>.Success(true);
        if (!RacialIdentityRules.Validate(sheet.RacialIdentity).IsSuccess
            || sheet.RacialIdentity is not { Origin: RacialOrigin.Hybrid } identity
            || Limit(identity.Stage) is not { } maximum || usage.SpentRounds < 0 || usage.SpentRounds > maximum)
            return Result<bool>.Fail("invalid_ascension_usage");
        return Result<bool>.Success(true);
    }

    public static AscensionBudget Describe(SheetState sheet)
    {
        if (!RacialIdentityRules.Validate(sheet.RacialIdentity).IsSuccess || !Validate(sheet).IsSuccess
            || sheet.RacialIdentity is not { Origin: RacialOrigin.Hybrid } identity)
            return new(AscensionBudgetKind.Unknown);
        if (Limit(identity.Stage) is { } maximum)
            return new(AscensionBudgetKind.Finite, maximum, sheet.AscensionUsage is { } usage ? maximum - usage.SpentRounds : null);
        return new(identity.Stage switch
        {
            HybridStage.Unawareness => AscensionBudgetKind.Manual,
            HybridStage.Assimilation => AscensionBudgetKind.Unlimited,
            _ => AscensionBudgetKind.Unknown
        });
    }

    // O chamador futuro precisa comprovar uma única rodada global inteira consumida.
    // Não chamar por turno extra, pausa, desconexão ou mera passagem de segundos.
    public static Result<SheetState> SpendCompletedGlobalRound(SheetState sheet)
    {
        var budget = Describe(sheet);
        if (budget.Kind != AscensionBudgetKind.Finite || budget.RemainingRounds is not { } remaining)
            return Result<SheetState>.Fail("ascension_budget_not_confirmed");
        if (remaining == 0) return Result<SheetState>.Fail("ascension_budget_exhausted");
        return Result<SheetState>.Success(sheet with { AscensionUsage = new(sheet.AscensionUsage!.SpentRounds + 1) });
    }

    // O chamador futuro deve usar a elegibilidade já aprovada pelo fluxo de descanso existente.
    public static Result<SheetState> RestoreApprovedRest(SheetState sheet, RestEligibility eligibility)
    {
        if (!Enum.IsDefined(eligibility) || !Validate(sheet).IsSuccess)
            return Result<SheetState>.Fail("invalid_ascension_rest");
        if (eligibility is not (RestEligibility.Short or RestEligibility.Long) || sheet.AscensionUsage is null)
            return Result<SheetState>.Success(sheet);
        return Result<SheetState>.Success(sheet with { AscensionUsage = new(0) });
    }
}
