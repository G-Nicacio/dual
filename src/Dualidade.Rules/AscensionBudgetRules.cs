using Dualidade.Domain;

namespace Dualidade.Rules;

public enum AscensionBudgetKind { Unknown, Manual, Finite, Unlimited }
public sealed record AscensionBudget(AscensionBudgetKind Kind, int? MaximumRounds = null, int? RemainingRounds = null);
public enum AscensionActivationCost { Movement, Bonus }
public sealed record AscensionActivation(SheetState Sheet, AscensionActivationCost Cost);

// D03/ADR 0014: contabilidade reservada. Não autoriza ativação nem integra agendas.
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
        if (sheet.AssimilationHistory is { } history
            && (sheet.RacialIdentity is not { Origin: RacialOrigin.Hybrid, Stage: HybridStage.Assimilation }
                || history.PreviousUsage is { SpentRounds: < 0 or > 10 }
                || history.LastDebitedRound is { } last
                    && (!last.Debited || !ValidRound(last.EncounterId, last.Round) || history.PreviousUsage is null)))
            return Result<bool>.Fail("invalid_assimilation_history");
        if (sheet.ConventionalAscensionActive is not null
            && (!RacialIdentityRules.Validate(sheet.RacialIdentity).IsSuccess
                || sheet.RacialIdentity is not { Origin: RacialOrigin.Hybrid } identityWithForm
                || Limit(identityWithForm.Stage) is not { } formMaximum
                || sheet.ConventionalAscensionActive == true
                    && (sheet.AscensionUsage is not { } activeUsage || activeUsage.SpentRounds >= formMaximum)))
            return Result<bool>.Fail("invalid_conventional_ascension");
        if (sheet.AscensionRound is { } round
            && (!ValidRound(round.EncounterId, round.Round) || sheet.ConventionalAscensionActive is null
                || sheet.AscensionUsage is not { } roundUsage || Limit(sheet.RacialIdentity?.Stage) is not { } roundMaximum
                || !round.Debited && roundUsage.SpentRounds >= roundMaximum))
            return Result<bool>.Fail("invalid_ascension_round");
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

    // Caminho histórico de contabilidade isolada, sem marcador de rodada.
    // Não chamar por turno extra, pausa, desconexão ou mera passagem de segundos.
    public static Result<SheetState> SpendCompletedGlobalRound(SheetState sheet)
    {
        if (sheet.ConventionalAscensionActive == false)
            return Result<SheetState>.Fail("conventional_ascension_not_active");
        if (sheet.AscensionRound is not null)
            return Result<SheetState>.Fail("ascension_round_requires_boundary");
        return SpendKnownRound(sheet);
    }

    private static Result<SheetState> SpendKnownRound(SheetState sheet)
    {
        var budget = Describe(sheet);
        if (budget.Kind != AscensionBudgetKind.Finite || budget.RemainingRounds is not { } remaining)
            return Result<SheetState>.Fail("ascension_budget_not_confirmed");
        if (remaining == 0) return Result<SheetState>.Fail("ascension_budget_exhausted");
        return Result<SheetState>.Success(sheet with
        {
            AscensionUsage = new(sheet.AscensionUsage!.SpentRounds + 1),
            ConventionalAscensionActive = sheet.ConventionalAscensionActive == true && remaining == 1
                ? false : sheet.ConventionalAscensionActive
        });
    }

    // Caminho histórico de fixture com forma ativa, sem marcador. Não é o adaptador de relógio.
    public static Result<SheetState> SpendActiveCompletedGlobalRound(SheetState sheet) =>
        sheet.ConventionalAscensionActive == true
            ? SpendCompletedGlobalRound(sheet) : Result<SheetState>.Fail("conventional_ascension_not_active");

    private static bool ValidRound(string encounterId, int round) =>
        !string.IsNullOrWhiteSpace(encounterId) && encounterId.Length <= 200 && round > 0;

    // ADR 0014: marcar ao ativar ou entrar numa rodada com forma ativa; não debita ainda.
    // IDs e rodada devem vir do encontro autoritativo, nunca de parâmetros livres do jogador.
    public static Result<SheetState> RecordActiveRound(SheetState sheet, string encounterId, int round)
    {
        if (!ValidRound(encounterId, round) || !Validate(sheet).IsSuccess)
            return Result<SheetState>.Fail("invalid_ascension_round");
        if (sheet.ConventionalAscensionActive != true)
            return Result<SheetState>.Fail("conventional_ascension_not_active");
        if (sheet.AscensionRound is { } previous)
        {
            if (previous.EncounterId == encounterId && previous.Round == round)
                return previous.Debited ? Result<SheetState>.Fail("ascension_round_already_debited") : Result<SheetState>.Success(sheet);
            if (!previous.Debited || previous.EncounterId == encounterId && previous.Round > round)
                return Result<SheetState>.Fail("ascension_round_out_of_order");
        }
        return Result<SheetState>.Success(sheet with { AscensionRound = new(encounterId, round) });
    }

    // Candidato para a virada global: usa a marca mesmo se a forma já tiver sido encerrada.
    // Não chama relógio, não interpreta segundos e não cobra turno extra por conta própria.
    public static Result<SheetState> DebitRecordedRound(SheetState sheet, string encounterId, int round)
    {
        if (!ValidRound(encounterId, round) || !Validate(sheet).IsSuccess)
            return Result<SheetState>.Fail("invalid_ascension_round");
        if (sheet.AscensionRound is not { } use || use.EncounterId != encounterId || use.Round != round)
            return Result<SheetState>.Fail("ascension_round_not_recorded");
        if (use.Debited) return Result<SheetState>.Success(sheet);
        var spent = SpendKnownRound(sheet);
        return spent.IsSuccess
            ? Result<SheetState>.Success(spent.Value! with { AscensionRound = use with { Debited = true } })
            : spent;
    }

    // ADR 0014: candidato puro, após confirmar encontro, rodada e forma inativa.
    // O adaptador deve validar autoridade, vida, condições, ação disponível e dependências;
    // esta função não paga a ação, não altera a Energy e não habilita capacidades.
    public static Result<AscensionActivation> PrepareActivation(SheetState sheet, string encounterId, int round)
    {
        if (!Validate(sheet).IsSuccess || !ValidRound(encounterId, round))
            return Result<AscensionActivation>.Fail("invalid_ascension_round");
        var budget = Describe(sheet);
        if (budget.Kind != AscensionBudgetKind.Finite || budget.RemainingRounds is not { } remaining)
            return Result<AscensionActivation>.Fail("ascension_budget_not_confirmed");
        if (sheet.ConventionalAscensionActive != false)
            return Result<AscensionActivation>.Fail("conventional_ascension_not_confirmed_inactive");
        if (remaining == 0) return Result<AscensionActivation>.Fail("ascension_budget_exhausted");
        var marked = RecordActiveRound(sheet with { ConventionalAscensionActive = true }, encounterId, round);
        if (!marked.IsSuccess) return Result<AscensionActivation>.Fail(marked.Error!);
        var cost = sheet.RacialIdentity!.Stage == HybridStage.Acceptance
            ? AscensionActivationCost.Bonus : AscensionActivationCost.Movement;
        return Result<AscensionActivation>.Success(new(marked.Value!, cost));
    }

    // Candidato de encerramento após inconsciência comprovada (D03), sem recarga.
    // O chamador deve resolver dependências e a transação; não inferir inconsciência de HP.
    public static Result<SheetState> EndConventionalAscension(SheetState sheet)
    {
        if (!Validate(sheet).IsSuccess || sheet.ConventionalAscensionActive is null)
            return Result<SheetState>.Fail("conventional_ascension_not_confirmed");
        return Result<SheetState>.Success(sheet with { ConventionalAscensionActive = false });
    }

    // O chamador futuro deve usar a elegibilidade já aprovada pelo fluxo de descanso existente.
    public static Result<SheetState> RestoreApprovedRest(SheetState sheet, RestEligibility eligibility)
    {
        if (!Enum.IsDefined(eligibility) || !Validate(sheet).IsSuccess)
            return Result<SheetState>.Fail("invalid_ascension_rest");
        if (eligibility is not (RestEligibility.Short or RestEligibility.Long) || sheet.AscensionUsage is null)
            return Result<SheetState>.Success(sheet);
        // ADR 0014: aprovação tardia recupera todo o uso atual, sem encerrar uma forma posterior ao descanso.
        return Result<SheetState>.Success(sheet with { AscensionUsage = new(0) });
    }
}
