using Dualidade.Domain;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

public sealed record InitialNaturalAttribute(AttributeKind Kind, int Value, int BudgetCost, string Source);
public sealed record InitialNaturalRecord(DateTimeOffset RecordedAt, InitialNaturalAttribute[] Attributes);

// Record nulo: a ficha existe, mas nenhum atributo extraordinário foi registrado na criação dela.
public sealed record InitialNaturalView(InitialNaturalRecord? Record);

// D09-027. Não é o natural atual, cálculo de orçamento nem autorização para conceder de novo.
public static class GenerationInitialNaturals
{
    // Campos anuláveis: atributo, valor ou custo ausente não pode virar FOR ou zero.
    private sealed record Attribute(Guid Id, AttributeKind? Kind, int? Value, int? BudgetCost, string? Source);
    private sealed record Entry(Guid CharacterId, Attribute?[]? Attributes);

    public static Result<InitialNaturalView> Find(IEnumerable<AuditEntry> events, Guid character)
    {
        if (!GenerationCreationRecords.TryFind<Entry>(events, "InitialNaturals", character, entry => entry.CharacterId, out var found))
            return Unreadable();
        if (found is not { } record) return Result<InitialNaturalView>.Success(new((InitialNaturalRecord?)null));
        return Read(record.Entry.Attributes) is { } attributes
            ? Result<InitialNaturalView>.Success(new(new InitialNaturalRecord(record.At, attributes))) : Unreadable();
    }

    // As mesmas regras da concessão na prévia; a identidade dela não sai daqui, porque a consulta não serve para reatribuir.
    private static InitialNaturalAttribute[]? Read(Attribute?[]? stored)
    {
        if (stored is not { Length: > 0 }) return null;
        var grants = new List<GenerationQuickNaturalGrant>();
        foreach (var item in stored)
        {
            if (item is not { Kind: { } kind, Value: { } value, BudgetCost: { } cost, Source: { } source }) return null;
            grants.Add(new(item.Id, 0, kind, value, cost, source));
        }
        return GenerationQuickPreview.ValidNaturals([.. grants], 1)
            ? [.. grants.Select(grant => new InitialNaturalAttribute(grant.Kind, grant.Value, grant.BudgetCost, grant.Source))] : null;
    }

    private static Result<InitialNaturalView> Unreadable() => Result<InitialNaturalView>.Fail("generation_initial_natural_unreadable");
}
