using System.Text.Json;
using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

// O que o mestre declarou ao criar o NPC (D09-117). É histórico: não é HP ou Energy atual, lesão, causa nem recuperação.
public sealed record InitialDeficitRecord(DateTimeOffset RecordedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InitialResourceDeficit? Hp,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InitialResourceDeficit? Energy);

// Record nulo: a ficha existe, mas nenhum déficit inicial foi registrado para ela.
public sealed record InitialDeficitView(InitialDeficitRecord? Record);

public static class GenerationInitialDeficits
{
    public const string AuditAction = "ConfirmGeneration";
    private sealed record Entry(Guid CharacterId, InitialResourceDeficit? Hp, InitialResourceDeficit? Energy);

    // Lê só o déficit desta ficha. O resto do detalhe da confirmação, como Primeiro Eco ou Imortalidade, não sai daqui.
    // Registro ilegível é erro, nunca "sem registro".
    public static Result<InitialDeficitView> Find(IEnumerable<AuditEntry> events, Guid character)
    {
        InitialDeficitRecord? found = null;
        foreach (var audit in events.Where(item => item is { Action: AuditAction, Detail: not null }))
        {
            try
            {
                using var detail = JsonDocument.Parse(audit.Detail!);
                if (detail.RootElement.ValueKind != JsonValueKind.Object
                    || !detail.RootElement.TryGetProperty("InitialDeficits", out var deficits)) continue;
                foreach (var entry in deficits.Deserialize<Entry?[]>() ?? throw new JsonException())
                {
                    // Entrada nula ou sem dono pode ser a desta ficha: não dá para dizer que não há registro.
                    if (entry is null || entry.CharacterId == Guid.Empty) return Unreadable();
                    if (entry.CharacterId != character) continue;
                    if (found is not null || !GenerationQuickInitialState.Valid(new(entry.Hp, entry.Energy))) return Unreadable();
                    found = new(audit.At, entry.Hp, entry.Energy);
                }
            }
            catch (JsonException) { return Unreadable(); }
        }
        return Result<InitialDeficitView>.Success(new(found));
    }

    private static Result<InitialDeficitView> Unreadable() => Result<InitialDeficitView>.Fail("generation_initial_deficit_unreadable");
}
