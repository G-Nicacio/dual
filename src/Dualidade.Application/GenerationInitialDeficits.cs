using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

public sealed record InitialDeficitRecord(DateTimeOffset RecordedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InitialResourceDeficit? Hp,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InitialResourceDeficit? Energy);

// Record nulo: a ficha existe, mas nenhum déficit inicial foi registrado para ela.
public sealed record InitialDeficitView(InitialDeficitRecord? Record);

// D09-117. Não é HP ou Energy atual, lesão, causa nem recuperação.
public static class GenerationInitialDeficits
{
    private sealed record Entry(Guid CharacterId, InitialResourceDeficit? Hp, InitialResourceDeficit? Energy);

    public static Result<InitialDeficitView> Find(IEnumerable<AuditEntry> events, Guid character)
    {
        if (!GenerationCreationRecords.TryFind<Entry>(events, "InitialDeficits", character, entry => entry.CharacterId, out var found)
            || found is { Entry: var entry } && !GenerationQuickInitialState.Valid(new(entry.Hp, entry.Energy)))
            return Result<InitialDeficitView>.Fail("generation_initial_deficit_unreadable");
        return Result<InitialDeficitView>.Success(new(found is { } record ? new(record.At, record.Entry.Hp, record.Entry.Energy) : null));
    }
}
