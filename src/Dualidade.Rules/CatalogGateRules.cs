using System.Security.Cryptography;
using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules;

public enum CatalogDefinitionKind { Talent, Mastery, Item, Manifestation, Property }
public enum CatalogGate { RecoveredSource, AuthorRule, PlaytestBaseline, CompleteParameters, TestedExecutor, EligibilityAndKnowledge, AutomaticUse, AutomaticGeneration }
public enum CatalogGateState { Unknown, Confirmed, Blocked }

public sealed record CatalogDefinitionKey(CatalogDefinitionKind Kind, string Id, string? Version, Guid CampaignId, string Fingerprint)
{
    public bool HasRevisionIdentity => Enum.IsDefined(Kind) && !string.IsNullOrWhiteSpace(Id)
        && !string.IsNullOrWhiteSpace(Version) && CampaignId != Guid.Empty
        && Fingerprint is { Length: 64 } && Fingerprint.All(Uri.IsHexDigit);
}
// Diagnóstico interno, não DTO de cliente e não autorização de execução.
public sealed record CatalogInventoryEntry(CatalogDefinitionKey Key, string Source, CatalogGateState Structure,
    bool? LegacyVerified = null, bool ManualOnly = false);
public sealed record CatalogGateEvidence(CatalogDefinitionKey Key, CatalogGate Gate, CatalogGateState State,
    string Reference, string? Context = null);
public sealed record CatalogGateAssessment(CatalogInventoryEntry Entry, IReadOnlyDictionary<CatalogGate, CatalogGateState> Gates)
{
    public bool HasAutomationEvidence => Entry.Structure == CatalogGateState.Confirmed
        && Entry.Key.HasRevisionIdentity && !Entry.ManualOnly && Entry.LegacyVerified != false
        && Enum.GetValues<CatalogGate>().Where(g => g != CatalogGate.AutomaticGeneration)
            .All(g => Gates.TryGetValue(g, out var state) && state == CatalogGateState.Confirmed);
    public bool HasGenerationEvidence => HasAutomationEvidence
        && Gates.TryGetValue(CatalogGate.AutomaticGeneration, out var state) && state == CatalogGateState.Confirmed;
}

public static class CatalogGateRules
{
    // Evidências futuras devem ser obtidas pelo servidor, nunca de um payload do jogador.
    // Contexto opaco delimita a avaliação atual de elegibilidade/conhecimento; não é um token de acesso.
    public static CatalogGateAssessment Assess(CatalogInventoryEntry entry, IEnumerable<CatalogGateEvidence> evidence, string? context = null)
    {
        var matching = evidence.Where(e => e.Key == entry.Key).ToArray();
        var states = new Dictionary<CatalogGate, CatalogGateState>();
        foreach (var gate in Enum.GetValues<CatalogGate>())
        {
            var relevant = matching.Where(e => e.Gate == gate && (gate == CatalogGate.EligibilityAndKnowledge
                ? !string.IsNullOrWhiteSpace(context) && e.Context == context
                : e.Context is null)).ToArray();
            states[gate] = !entry.Key.HasRevisionIdentity || relevant.Length == 0
                ? CatalogGateState.Unknown
                : relevant.Length != 1 || string.IsNullOrWhiteSpace(relevant[0].Reference) || !Enum.IsDefined(relevant[0].State)
                    ? CatalogGateState.Blocked
                    : relevant[0].State;
        }
        return new(entry, new System.Collections.ObjectModel.ReadOnlyDictionary<CatalogGate, CatalogGateState>(states));
    }

    // Reutiliza os validadores do catálogo atual. Não importa, não concede acesso, não altera o snapshot.
    // Maestrias existentes não têm revisão própria nem validador compartilhado: não inferir nenhum dos dois.
    public static Result<CatalogGateAssessment[]> Inspect(CampaignState state) => Inspect(state, false);

    // The isolated candidate path keeps its narrower energy inventory checks. Inspection never grants authorization.
    internal static Result<CatalogGateAssessment[]> Inspect(CampaignState state, bool prospectiveEnergy)
    {
        var current = state.TalentCatalog ?? [];
        var staged = prospectiveEnergy ? current.Where(d => d is not null && ReviewedEnergyFlow.ReservedRevision(d)).ToArray() : [];
        if (prospectiveEnergy && (current.Length > 1000 || staged.Any(d => !ReviewedEnergyFlow.IsExact(d)
            || d.Prerequisites.Any(id => staged.All(parent => parent.Id != id)))
            || current.Where(d => d is not null).Select(d => d.Id).Distinct(StringComparer.Ordinal).Count() != current.Length))
            return Result<CatalogGateAssessment[]>.Fail("invalid_catalog");
        var validTalents = SheetCatalog.ValidateTalents(prospectiveEnergy ? current.Except(staged).ToArray() : current);
        if (!SheetCatalog.ValidHistory(state)) return Result<CatalogGateAssessment[]>.Fail("invalid_catalog_history");
        if (!validTalents.IsSuccess) return Result<CatalogGateAssessment[]>.Fail(validTalents.Error!);
        var talents = SheetCatalog.Revisions(state);
        var catalog = state.Assets?.Catalog ?? new AssetCatalog();
        var validAssets = AssetCatalogRules.Import(new AssetCatalog(), catalog);
        if (!validAssets.IsSuccess) return Result<CatalogGateAssessment[]>.Fail(validAssets.Error!);
        // A importação pode normalizar valores; o inventário não deve considerar essa normalização aplicada ao snapshot.
        if ((catalog.Items ?? []).Any(i => !AssetCatalogRules.ValidItem(i))
            || (catalog.Manifestations ?? []).Any(m => !AssetCatalogRules.ValidManifestation(m))
            || JsonSerializer.Serialize(catalog.Manifestations ?? []) != JsonSerializer.Serialize(validAssets.Value!.Manifestations ?? []))
            return Result<CatalogGateAssessment[]>.Fail("invalid_asset_catalog");
        CatalogDefinitionKey KeyFor<T>(CatalogDefinitionKind kind, string id, string? version, T definition) =>
            new(kind, id, version, state.Id, Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(definition))));
        var entries = new List<CatalogInventoryEntry>();
        entries.AddRange(talents.Select(t => new CatalogInventoryEntry(KeyFor(CatalogDefinitionKind.Talent, t.Id, t.Version, t),
            t.Source, CatalogGateState.Confirmed, t.Verified)));
        entries.AddRange((catalog.Items ?? []).Select(i => new CatalogInventoryEntry(KeyFor(CatalogDefinitionKind.Item, i.Id, i.Version, i),
            i.Source, CatalogGateState.Confirmed, i.Verified)));
        entries.AddRange((catalog.Manifestations ?? []).Select(m => new CatalogInventoryEntry(KeyFor(CatalogDefinitionKind.Manifestation, m.Id, m.Version, m),
            m.Source, CatalogGateState.Confirmed, m.Verified, m.ManualOnly)));
        entries.AddRange((catalog.Properties ?? []).Select(p => new CatalogInventoryEntry(KeyFor(CatalogDefinitionKind.Property, p.Key, p.Version, p),
            p.Source, CatalogGateState.Confirmed)));
        var masteries = SheetCatalog.Masteries.Concat(state.MasteryCatalog ?? []).ToArray();
        if (masteries.Any(m => m is null || string.IsNullOrWhiteSpace(m.Id)) || masteries.Select(m => m.Id).Distinct().Count() != masteries.Length)
            return Result<CatalogGateAssessment[]>.Fail("invalid_catalog");
        entries.AddRange(masteries.Select(m => new CatalogInventoryEntry(KeyFor(CatalogDefinitionKind.Mastery, m.Id, null, m),
            m.Source, CatalogGateState.Unknown)));
        return Result<CatalogGateAssessment[]>.Success(entries.Select(e => Assess(e, [])).ToArray());
    }
}
