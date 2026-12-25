using Dualidade.Domain;

namespace Dualidade.Rules;

public static class ImmortalityRules
{
    public static Result<bool> Validate(SheetState sheet)
    {
        if (sheet.Immortality is not { } state) return Result<bool>.Success(true);
        if (state.Acquisition is not { } acquisition || acquisition.CommandId == Guid.Empty
            || string.IsNullOrWhiteSpace(acquisition.Moment) || acquisition.Moment.Length > 1000
            || string.IsNullOrWhiteSpace(acquisition.Source) || acquisition.Source.Length > 1000
            || acquisition.AgeAtAcquisition < 0 || !Enum.IsDefined(state.Heart)
            || !Enum.IsDefined(state.Survival) || !Enum.IsDefined(state.Regeneration))
            return Result<bool>.Fail("invalid_immortality_record");
        // A classe histórica continua sobrenatural mesmo se a Inata estiver temporariamente inacessível.
        return SheetRules.Class(sheet) == CharacterClass.Supernatural
            ? Result<bool>.Success(true) : Result<bool>.Fail("immortality_requires_supernatural_class");
    }

    // Apenas interpreta os componentes registrados. Destruição do coração não executa morte;
    // retorno absoluto não é imunidade a morte transitória. Nenhuma alteração de HP, Energy ou LifeState.
    public static ImmortalityProperties Properties(ImmortalityState state) => new(
        state.Survival == ImmortalSurvival.HeartDependent && state.Heart != ImmortalHeartState.Destroyed,
        state.Survival == ImmortalSurvival.UnconditionalReturn,
        state.Regeneration == ImmortalRegeneration.Unconditional
            || state.Regeneration == ImmortalRegeneration.HeartDependent && state.Heart != ImmortalHeartState.Destroyed,
        state.Survival == ImmortalSurvival.HeartDependent && state.Heart == ImmortalHeartState.IntactRemoved,
        state.AgeFrozen ? state.Acquisition.AgeAtAcquisition : null);

    // Adaptador puro e isolado: pressupõe autorização do mestre e uma Inata legítima já resolvida
    // pela futura transação. Não é comando, não concede ativos, nem autentica a fonte textual.
    public static Result<SheetState> PrepareConventional(SheetState sheet, ImmortalAcquisition acquisition,
        MasteryDefinition[]? definitions = null)
    {
        if (acquisition is null || !acquisition.MemoriesSacrificed)
            return Result<SheetState>.Fail("invalid_immortality_acquisition");
        if (sheet.Immortality is not null) return Result<SheetState>.Fail("immortality_already_recorded");
        if (sheet.Level is < 1 or > 6) return Result<SheetState>.Fail("immortality_level_not_supported");
        if (sheet.RacialIdentity?.Origin is not (RacialOrigin.Human or RacialOrigin.Hybrid))
            return Result<SheetState>.Fail("immortality_origin_not_supported");
        if (sheet.AvatarAcquisition is not null || sheet.Secrets.Access is { Avatar: true } or { FirstEcho: true })
            return Result<SheetState>.Fail("immortality_combination_pending");
        if (sheet.ManagedAccess?.Innate != true)
            return Result<SheetState>.Fail("immortality_innate_registration_required");
        var before = SheetRules.Validate(sheet, definitions);
        if (!before.IsSuccess) return Result<SheetState>.Fail(before.Error!);
        var candidate = SheetRules.PreserveClass(sheet) with
        {
            Immortality = new(acquisition, ImmortalHeartState.IntactInBody, ImmortalSurvival.HeartDependent,
                ImmortalRegeneration.HeartDependent, true)
        };
        var valid = SheetRules.Validate(candidate, definitions);
        return valid.IsSuccess ? Result<SheetState>.Success(candidate) : Result<SheetState>.Fail(valid.Error!);
    }
}
