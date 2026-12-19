using Dualidade.Domain;

namespace Dualidade.Rules;

public sealed record ImpositionAttemptTerms(int Attempt, int InjuryChancePercent, decimal CooldownRounds);
public sealed record ImpositionAttemptDecision(ImpositionAttemptTerms Terms, bool Injured)
{
    public bool Opens => !Injured;
    public bool ForfeitsTurn => Injured;
    public bool CooldownStartsOnAttempt => Injured;
}

// Fundação pura: não sorteia dados, não paga recursos e não altera o personagem.
public static class ImpositionAttemptRules
{
    public static Result<ImpositionAttemptTerms> Quote(int previousAttempts)
    {
        if (previousAttempts < 0 || previousAttempts >= 95)
            return Result<ImpositionAttemptTerms>.Fail("imposition_counter_out_of_range");
        var attempt = previousAttempts + 1;
        var risk = attempt switch
        {
            1 => 0,
            2 => 5,
            3 => 10,
            4 => 20,
            5 => 40,
            6 => 80,
            _ => 100
        };
        decimal rounds = 1;
        for (var i = 0; i < attempt; i++) rounds *= 2;
        return Result<ImpositionAttemptTerms>.Success(new(attempt, risk, rounds));
    }

    public static Result<ImpositionAttemptDecision> Evaluate(int previousAttempts, int percentile)
    {
        var terms = Quote(previousAttempts);
        if (!terms.IsSuccess) return Result<ImpositionAttemptDecision>.Fail(terms.Error!);
        if (percentile is < 1 or > 100) return Result<ImpositionAttemptDecision>.Fail("invalid_imposition_percentile");
        return Result<ImpositionAttemptDecision>.Success(new(terms.Value!, percentile <= terms.Value!.InjuryChancePercent));
    }
}
