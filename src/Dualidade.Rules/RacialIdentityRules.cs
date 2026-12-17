using Dualidade.Domain;

namespace Dualidade.Rules;

public static class RacialIdentityRules
{
    public static Result<bool> Validate(RacialIdentity? identity)
    {
        if (identity is null) return Result<bool>.Success(true);
        if (string.IsNullOrWhiteSpace(identity.Source) || identity.Source.Length > 1000
            || identity.Origin is { } origin && !Enum.IsDefined(origin)
            || identity.Nature is { } nature && !Enum.IsDefined(nature)
            || identity.Stage is { } stage && !Enum.IsDefined(stage)
            || identity.Stage is not null && identity.Origin != RacialOrigin.Hybrid
            || identity.Origin is null && identity.Nature is null && identity.Stage is null)
            return Result<bool>.Fail("invalid_racial_identity");
        return Result<bool>.Success(true);
    }

    // D03/ADR 0014: transições iniciais, sem seleção de capacidades nem Assimilação.
    // Não resolve agendas ativas ou débito pendente; a aplicação exige fronteira segura.
    public static Result<SheetState> PrepareStageAdvance(SheetState sheet, HybridStage target, MasteryDefinition[]? definitions = null)
    {
        var before = SheetRules.Validate(sheet, definitions);
        if (!before.IsSuccess) return Result<SheetState>.Fail(before.Error!);
        if (sheet.RacialIdentity is not { Origin: RacialOrigin.Hybrid } identity
            || (identity.Stage, target) is not ((HybridStage.Unawareness, HybridStage.Conflict)
                or (HybridStage.Conflict, HybridStage.Coexistence)))
            return Result<SheetState>.Fail("hybrid_stage_transition_unavailable");
        if (sheet.ConventionalAscensionActive == true || sheet.AscensionRound is { Debited: false })
            return Result<SheetState>.Fail("hybrid_stage_transition_pending_ascension");
        var candidate = sheet with { RacialIdentity = identity with { Stage = target } };
        var valid = SheetRules.Validate(candidate, definitions);
        return valid.IsSuccess ? Result<SheetState>.Success(candidate) : Result<SheetState>.Fail(valid.Error!);
    }
}
