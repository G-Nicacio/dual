using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules;

// Diagnóstico reservado do mesmo importador; não é evidência de aprovação nem recibo.
public sealed record CatalogImportRow(string Kind, string Id, string Version, string Source,
    string Change, string Visibility, string Executor, IReadOnlyDictionary<CatalogGate, CatalogGateState> Gates, string[] Diagnostics);
public sealed record CatalogImportReport(long Revision, bool CanImport, string? Error,
    CatalogImportRow[] Records, string[] Consequences);

public static class CatalogImportReports
{
    public static CatalogImportReport InspectTalents(CampaignState state, TalentDefinition[] incoming)
    {
        var prepared = SheetCatalog.PrepareImport(state, incoming);
        var old = state.TalentCatalog ?? [];
        var proposed = state with
        {
            TalentCatalog = incoming,
            TalentRevisionHistory = prepared.IsSuccess ? SheetCatalog.HistoryAfterImport(state, incoming) : state.TalentRevisionHistory,
            TalentExecutorAuthorizations = TalentExecutorRules.PreserveLegacy(state)
        };
        var evidence = prepared.IsSuccess ? CatalogEvidenceRules.Inspect(proposed, []) : null;
        IReadOnlyDictionary<CatalogGate, CatalogGateState> Gates(TalentDefinition talent) => evidence?.Value?.FirstOrDefault(e => e.Entry.Key.Kind == CatalogDefinitionKind.Talent && e.Entry.Key.Id == talent.Id && e.Entry.Key.Version == talent.Version)?.Gates
            ?? Enum.GetValues<CatalogGate>().ToDictionary(g => g, g => g is CatalogGate.AutomaticUse or CatalogGate.AutomaticGeneration ? CatalogGateState.Blocked : CatalogGateState.Unknown);
        var rows = new List<CatalogImportRow>();
        foreach (var talent in incoming.Where(t => t is not null))
        {
            var prior = old.FirstOrDefault(t => t.Id == talent.Id && t.Version == talent.Version);
            var change = incoming.Count(t => t is not null && t.Id == talent.Id) > 1 ? "duplicate"
                : prior is not null ? JsonSerializer.Serialize(prior) == JsonSerializer.Serialize(talent) ? "identical"
                    : prior.Verified ? "revision_conflict" : "draft_update"
                : old.Any(t => t.Id == talent.Id) ? "new_revision" : "new_record";
            var diagnostics = new List<string>();
            if (prepared.Error is { } error) diagnostics.Add(error);
            if (talent.Prerequisites is null) diagnostics.Add("prerequisites: obrigatório");
            else
                foreach (var dependency in talent.Prerequisites.Where(id => !incoming.Any(t => t is not null && t.Id == id)))
                    diagnostics.Add($"prerequisites: referência ausente {dependency}");
            rows.Add(new("talent", talent.Id, talent.Version, talent.Source, change,
                prepared.IsSuccess && SheetCatalog.IsPublishedTalent(talent) ? "Campaign" : "MasterOnly", TalentExecutorRules.Status(proposed, talent), Gates(talent), diagnostics.ToArray()));
        }
        rows.AddRange(old.Where(t => !incoming.Any(n => n is not null && n.Id == t.Id && n.Version == t.Version)).Select(t =>
            new CatalogImportRow("talent", t.Id, t.Version, t.Source, t.Verified ? "archived" : "removed", SheetCatalog.IsPublishedTalent(t) ? "Campaign" : "MasterOnly",
                "definition_evidence_required", Gates(t), prepared.Error is { } error ? [error] : [])));
        return new(state.Revision, prepared.IsSuccess, prepared.Error, rows.ToArray(),
            ["O lote seleciona explicitamente uma revisão vigente por ID; revisões publicadas anteriores e aquisições permanecem fixadas.",
             "Revisões verificadas são imutáveis; rascunhos reservados seguem o contrato legado de edição.",
             "Não aprende talentos, não altera fichas, custos adquiridos ou recursos. Publicação segue Public/Verified, sem comprovar os oito gates.",
             "Histórico não é seleção para nova aquisição. Public/Verified não autorizam executor novo; autorização operacional GM é separada e auditada. Geração indisponível."]);
    }

    public static CatalogImportReport Inspect(CampaignState state, AssetCatalog incoming)
    {
        var previous = state.Assets?.Catalog ?? new();
        var imported = AssetCatalogRules.Import(previous, incoming);
        var applied = imported.IsSuccess ? AssetEngine.Apply(state, Guid.Empty,
            new(AssetAction.ImportCatalog, Catalog: incoming, Reason: "Dry-run reservado"), DateTimeOffset.UnixEpoch) : null;
        var evidence = applied?.IsSuccess == true ? CatalogEvidenceRules.Inspect(applied.Value!, []) : null;
        var rows = new List<CatalogImportRow>();
        void Add<T>(string kind, T[] candidates, T[] old, T[] normalized, Func<T, string> id,
            Func<T, string> version, Func<T, string> source, Func<T, AssetVisibility> visibility)
        {
            foreach (var candidate in candidates.Where(x => x is not null))
            {
                var key = (id(candidate), version(candidate));
                var existing = old.FirstOrDefault(x => (id(x), version(x)) == key);
                var effective = normalized.FirstOrDefault(x => (id(x), version(x)) == key);
                // Um irmão inválido não transforma uma revisão idêntica normalizada em conflito.
                string? isolatedError = null;
                if (effective is null)
                {
                    var single = candidate switch
                    {
                        ItemModel item => new AssetCatalog(Items: [item], Perks: incoming.Perks),
                        ManifestationDefinition definition => new AssetCatalog(Manifestations: [definition]),
                        PropertyDefinition property => new AssetCatalog(Properties: [property]),
                        _ => new AssetCatalog()
                    };
                    var isolated = AssetCatalogRules.Import(previous, single);
                    isolatedError = isolated.Error;
                    if (isolated.IsSuccess)
                        effective = kind == "item" ? (T)(object)isolated.Value!.Items!.Single(i => i.Id == key.Item1 && i.Version == key.Item2)
                            : kind == "manifestation" ? (T)(object)isolated.Value!.Manifestations!.Single(m => m.Id == key.Item1 && m.Version == key.Item2)
                            : (T)(object)isolated.Value!.Properties!.Single(p => p.Key == key.Item1 && p.Version == key.Item2);
                }
                var change = candidates.Count(x => x is not null && (id(x), version(x)) == key) > 1 ? "duplicate"
                    : existing is not null ? JsonSerializer.Serialize(existing) == JsonSerializer.Serialize(effective is null ? candidate : effective)
                        ? "identical" : effective is null && isolatedError != "catalog_revision_conflict" ? "not_evaluated" : "revision_conflict"
                    : old.Any(x => id(x) == key.Item1) ? "new_revision" : "new_record";
                var definitionKind = kind == "item" ? CatalogDefinitionKind.Item
                    : kind == "manifestation" ? CatalogDefinitionKind.Manifestation : CatalogDefinitionKind.Property;
                var gates = evidence?.Value?.FirstOrDefault(e => e.Entry.Key.Kind == definitionKind && e.Entry.Key.Id == key.Item1
                    && e.Entry.Key.Version == key.Item2)?.Gates ?? Enum.GetValues<CatalogGate>().ToDictionary(g => g, g =>
                        g is CatalogGate.AutomaticUse or CatalogGate.AutomaticGeneration ? CatalogGateState.Blocked : CatalogGateState.Unknown);
                var diagnostics = new List<string>();
                if (string.IsNullOrWhiteSpace(key.Item1)) diagnostics.Add("id: obrigatório");
                if (string.IsNullOrWhiteSpace(key.Item2)) diagnostics.Add("version: obrigatória");
                if (string.IsNullOrWhiteSpace(source(candidate))) diagnostics.Add("source: obrigatória");
                if (!Enum.IsDefined(visibility(candidate))) diagnostics.Add("visibility: tipo inválido");
                if (candidate is ManifestationDefinition draft)
                {
                    if (draft.Origin is null) diagnostics.Add("origin: obrigatório");
                    if (draft.Access?.Requirements is null) diagnostics.Add("access.requirements: obrigatório");
                    if (draft.Activation is null) diagnostics.Add("activation: obrigatório");
                    if (draft.Targeting is null) diagnostics.Add("targeting: obrigatório");
                    if (draft.Duration is null) diagnostics.Add("duration: obrigatória");
                    if (draft.Effects is null) diagnostics.Add("effects: obrigatório");
                    if (draft.InheritsId is { } parent && !(incoming.Manifestations ?? []).Concat(previous.Manifestations ?? [])
                        .Any(d => d is not null && d.Id == parent && d.Version == draft.InheritsVersion))
                        diagnostics.Add($"inherits: referência ausente {parent}/{draft.InheritsVersion}");
                }
                if (imported.Error is { } importError) diagnostics.Add(importError);
                rows.Add(new(kind, key.Item1, key.Item2, source(candidate), change, visibility(candidate).ToString(),
                    candidate is ManifestationDefinition ? effective is not ManifestationDefinition m ? "invalid_batch_requires_correction"
                        : VoxInstantRules.Supported(m) ? "typed_vox_compatible_requires_evidence"
                        : m.ManualOnly ? "arbitration_required" : "executor_not_confirmed" : "definition_evidence_required", gates, diagnostics.ToArray()));
            }
        }
        Add("item", incoming.Items ?? [], previous.Items ?? [], imported.Value?.Items ?? [], x => x.Id, x => x.Version, x => x.Source, x => x.Visibility);
        Add("manifestation", incoming.Manifestations ?? [], previous.Manifestations ?? [], imported.Value?.Manifestations ?? [], x => x.Id, x => x.Version, x => x.Source, x => x.Visibility);
        Add("property", incoming.Properties ?? [], previous.Properties ?? [], imported.Value?.Properties ?? [], x => x.Key, x => x.Version, x => x.Source, x => x.Visibility);
        var error = imported.Error ?? applied?.Error;
        return new(state.Revision, error is null, error, rows.ToArray(),
            ["Somente revisões do catálogo serão acrescentadas; revisões existentes são imutáveis.",
             "Não aprende capacidades, não cobra recursos, não altera instâncias, fichas, acesso ou RNG.",
             "Visibilidade e Verified do lote afetam a publicação pelos contratos existentes; não comprovam os oito gates.",
             "Geração indisponível na Fase 08; autorização individual continua exigida para uso."]);
    }
}
