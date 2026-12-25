using Dualidade.Domain;

namespace Dualidade.Application;

// Id é o da lesão na ficha, para a tela dizer se ela ainda está lá.
public sealed record InitialInjury(string Id, string Region, string Condition, bool Neurological, string Source);
public sealed record InitialInjuryRecord(DateTimeOffset RecordedAt, InitialInjury[] Injuries);

// Record nulo: a ficha existe, mas nenhuma lesão foi declarada na criação dela.
public sealed record InitialInjuryView(InitialInjuryRecord? Record);

// D09-117. Não é o estado atual, tratamento nem causa além da fonte que o mestre digitou.
public static class GenerationInitialInjuries
{
    // Campos anuláveis: região, condição ou fonte ausente é registro ilegível, não texto vazio.
    private sealed record Entry(Guid CharacterId, Stored?[]? Injuries);
    private sealed record Stored(string? Region, string? Condition, string? Source, bool Neurological = false);

    public static Result<InitialInjuryView> Find(IEnumerable<AuditEntry> events, Guid character)
    {
        if (!GenerationCreationRecords.TryFind<Entry>(events, "InitialInjuries", character, entry => entry.CharacterId, out var found))
            return Unreadable();
        if (found is not { } record)
            return Result<InitialInjuryView>.Success(new((InitialInjuryRecord?)null));
        var injuries = record.Entry.Injuries?.Select(item => item is null ? null! : new GenerationQuickInitialInjury(item.Region!, item.Condition!, item.Source!, item.Neurological)).ToArray();
        return injuries is null || !GenerationQuickInitialState.ValidInjuries(injuries) ? Unreadable()
            : Result<InitialInjuryView>.Success(new(new InitialInjuryRecord(record.At, [.. injuries.Select((injury, index) =>
                new InitialInjury(GenerationQuickInitialState.InjuryId(index), injury.Region, injury.Condition, injury.Neurological, injury.Source))])));
    }

    private static Result<InitialInjuryView> Unreadable() => Result<InitialInjuryView>.Fail("generation_initial_injury_unreadable");
}
