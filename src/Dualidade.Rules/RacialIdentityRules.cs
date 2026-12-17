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
}
