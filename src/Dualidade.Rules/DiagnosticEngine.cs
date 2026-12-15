using Dualidade.Domain;

namespace Dualidade.Rules;

public sealed record DiagnosticInput(CommandId CommandId, CampaignId CampaignId,
    long ExpectedRevision, RuleVersion RuleVersion, int Sides);
public sealed record DiagnosticOutcome(DiagnosticState State, DiceRoll Roll);

// Fixture técnica da fase 00; não representa teste, turno ou recurso de personagem.
public static class DiagnosticEngine
{
    public static readonly RuleVersion Version = new("foundation-1");
    public static Result<DiagnosticOutcome> Execute(DiagnosticState state, DiagnosticInput input, IRandomSource rng)
    {
        if (input.CommandId.Value == Guid.Empty || input.CampaignId.Value == Guid.Empty)
            return Result<DiagnosticOutcome>.Fail("invalid_command");
        if (input.ExpectedRevision != state.Revision) return Result<DiagnosticOutcome>.Fail("stale_revision");
        if (input.RuleVersion != Version) return Result<DiagnosticOutcome>.Fail("rule_version_mismatch");
        if (input.Sides < 1 || state.Revision == long.MaxValue)
            return Result<DiagnosticOutcome>.Fail("invalid_command");
        var roll = new DiceRoll(input.Sides, rng.NextInclusive(input.Sides));
        return Result<DiagnosticOutcome>.Success(new(state with { Revision = checked(state.Revision + 1), LastRoll = roll }, roll));
    }
}
