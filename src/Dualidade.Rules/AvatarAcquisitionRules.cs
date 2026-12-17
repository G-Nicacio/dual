using Dualidade.Domain;

namespace Dualidade.Rules;

// Candidato puro para futura concessão reservada. Não é um comando nem uma verificação de autoridade.
public static class AvatarAcquisitionRules
{
    public static Result<bool> Validate(SheetState sheet)
    {
        if (sheet.AvatarAcquisition is not { } acquisition) return Result<bool>.Success(true);
        if (acquisition.CommandId == Guid.Empty || string.IsNullOrWhiteSpace(acquisition.Moment) || acquisition.Moment.Length > 1000
            || string.IsNullOrWhiteSpace(acquisition.Source) || acquisition.Source.Length > 1000)
            return Result<bool>.Fail("invalid_avatar_acquisition");
        return RacialEligibilityRules.Avatar(sheet.RacialIdentity) == RacialEligibility.Eligible
            ? Result<bool>.Success(true) : Result<bool>.Fail("avatar_origin_not_confirmed");
    }

    public static Result<SheetState> Prepare(SheetState sheet, AvatarAcquisition acquisition, MasteryDefinition[]? definitions = null)
    {
        if (acquisition is null) return Result<SheetState>.Fail("invalid_avatar_acquisition");
        // O flag anterior não prova quando/como ocorreu a aquisição. Não converter nem reatribuir por suposição.
        if (sheet.AvatarAcquisition is not null || sheet.Secrets.Access?.Avatar == true)
            return Result<SheetState>.Fail("avatar_already_recorded_or_legacy");
        var before = SheetRules.Validate(sheet, definitions);
        if (!before.IsSuccess) return Result<SheetState>.Fail(before.Error!);
        var candidate = sheet with { AvatarAcquisition = acquisition };
        var valid = SheetRules.Validate(candidate, definitions);
        return valid.IsSuccess ? Result<SheetState>.Success(candidate) : Result<SheetState>.Fail(valid.Error!);
    }
}
