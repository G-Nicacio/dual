using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Application;

// Leitura do que o mestre declarou ao criar o NPC, gravado no registro da confirmação. É histórico: nada daqui vira valor atual.
public static class GenerationCreationRecords
{
    public const string AuditAction = "ConfirmGeneration";

    // Lê só a seção pedida e só desta ficha. O resto do detalhe, como Primeiro Eco ou Imortalidade, não sai daqui.
    // Devolve false quando o registro é ilegível ou repetido; isso é erro, nunca "sem registro".
    internal static bool TryFind<T>(IEnumerable<AuditEntry> events, string section, Guid character, Func<T, Guid> owner,
        out (DateTimeOffset At, T Entry)? found) where T : class
    {
        found = null;
        foreach (var audit in events.Where(item => item is { Action: AuditAction, Detail: not null }))
        {
            try
            {
                using var detail = JsonDocument.Parse(audit.Detail!);
                if (detail.RootElement.ValueKind != JsonValueKind.Object
                    || !detail.RootElement.TryGetProperty(section, out var entries)) continue;
                foreach (var entry in entries.Deserialize<T?[]>() ?? throw new JsonException())
                {
                    // Entrada nula ou sem dono pode ser a desta ficha: não dá para dizer que não há registro.
                    if (entry is null || owner(entry) == Guid.Empty) return false;
                    if (owner(entry) != character) continue;
                    if (found is not null) return false;
                    found = (audit.At, entry);
                }
            }
            catch (JsonException) { return false; }
        }
        return true;
    }
}
