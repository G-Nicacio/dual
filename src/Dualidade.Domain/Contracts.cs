namespace Dualidade.Domain;

public readonly record struct EntityId(Guid Value);
public readonly record struct CampaignId(Guid Value);
public readonly record struct CommandId(Guid Value);
public readonly record struct EventId(Guid Value);
public readonly record struct RuleVersion(string Value);
public readonly record struct GameTime(decimal Seconds);
public sealed record DiceRoll(int Sides, int Value);
public sealed record Result<T>(T? Value, string? Error)
{
    public bool IsSuccess => Error is null;
    public static Result<T> Success(T value) => new(value, null);
    public static Result<T> Fail(string error) => new(default, error);
}

// null representa indisponibilidade; zero continua sendo um valor distinto.
public readonly record struct AttributeValue(decimal? Value);
public sealed record DiagnosticState(long Revision, GameTime Time, DiceRoll? LastRoll);
public sealed record DiagnosticEvent(EventId Id, CampaignId CampaignId, long Sequence,
    CommandId CausalId, EntityId Origin, RuleVersion RuleVersion, GameTime Time, DiceRoll Roll);
