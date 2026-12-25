using Dualidade.Domain;

namespace Dualidade.Rules;

// Arquivo de proveniência das origens referenciadas por revisões publicadas.
// Não contém fontes ativas, ownership, vínculos ou permissões; portanto não concede acesso.
public static class AssetCatalogOriginRules
{
    public static Result<AssetCatalogOrigins?> Capture(AssetState assets, AssetCatalog catalog) =>
        Build([assets], [assets.CatalogOrigins], catalog);

    public static Result<AssetCatalogOrigins?> Preserve(AssetState current, AssetState saved, AssetCatalog? catalog) =>
        Build([current, saved], [current.CatalogOrigins, saved.CatalogOrigins], catalog);

    private static Result<AssetCatalogOrigins?> Build(
        AssetState[] sources, AssetCatalogOrigins?[] archives, AssetCatalog? catalog)
    {
        var techniques = new HashSet<string>(StringComparer.Ordinal);
        var souls = new Dictionary<string, CatalogSoulOrigin>(StringComparer.Ordinal);
        var relics = new Dictionary<string, CatalogRelicOrigin>(StringComparer.Ordinal);

        bool AddSoul(CatalogSoulOrigin value)
        {
            if (!AssetCatalogRules.Text(value.Id, 100)) return false;
            if (!souls.TryGetValue(value.Id, out var old))
            {
                souls.Add(value.Id, value);
                return true;
            }
            if (old.FrederickException is { } oldException
                && value.FrederickException is { } newException
                && oldException != newException) return false;
            if (old.FrederickException is null && value.FrederickException is not null)
                souls[value.Id] = value;
            return true;
        }

        bool AddRelic(CatalogRelicOrigin value)
        {
            if (!AssetCatalogRules.Text(value.Id, 100)
                || (value.OriginalSoulId is null) != (value.MaximumIntegrity is null)
                || (value.OriginalSoulId is { } soulId && !AssetCatalogRules.Text(soulId, 100))
                || value.MaximumIntegrity is <= 0) return false;
            if (!relics.TryGetValue(value.Id, out var old))
            {
                relics.Add(value.Id, value);
                return true;
            }
            if ((old.OriginalSoulId is { } oldSoul && value.OriginalSoulId is { } newSoul && oldSoul != newSoul)
                || (old.MaximumIntegrity is { } oldMaximum && value.MaximumIntegrity is { } newMaximum && oldMaximum != newMaximum))
                return false;
            relics[value.Id] = new(value.Id, old.OriginalSoulId ?? value.OriginalSoulId,
                old.MaximumIntegrity ?? value.MaximumIntegrity);
            return true;
        }

        foreach (var archive in archives)
        {
            if (archive is null) continue;
            foreach (var technique in archive.Techniques ?? [])
                if (technique is null || !AssetCatalogRules.Text(technique.Id, 100)) return Result<AssetCatalogOrigins?>.Fail("catalog_origin_invalid");
                else techniques.Add(technique.Id);
            foreach (var soul in archive.Souls ?? [])
                if (soul is null || !AddSoul(soul)) return Result<AssetCatalogOrigins?>.Fail("catalog_origin_conflict");
            foreach (var relic in archive.Relics ?? [])
                if (relic is null || !AddRelic(relic)) return Result<AssetCatalogOrigins?>.Fail("catalog_origin_conflict");
        }

        // As fontes atuais e do snapshot servem apenas para completar proveniência
        // ainda não arquivada. Nunca substituem um registro histórico já existente.
        var sourceRelics = sources.SelectMany(s => s.Relics ?? []).ToArray();
        var sourceSouls = sources.SelectMany(s => s.Souls ?? []).ToArray();

        foreach (var definition in catalog?.Manifestations ?? [])
        {
            if (definition.Origin.TechniqueId is { } techniqueId)
            {
                if (!AssetCatalogRules.Text(techniqueId, 100)) return Result<AssetCatalogOrigins?>.Fail("catalog_origin_invalid");
                techniques.Add(techniqueId);
            }

            if (definition.Origin.RelicId is not { } relicId) continue;
            if (!AssetCatalogRules.Text(relicId, 100)) return Result<AssetCatalogOrigins?>.Fail("catalog_origin_invalid");

            if (!relics.ContainsKey(relicId))
            {
                var matchingRelics = sourceRelics.Where(r => r.Id == relicId).ToArray();
                if (matchingRelics.Select(r => (r.OriginalSoulId, r.MaximumIntegrity)).Distinct().Count() > 1)
                    return Result<AssetCatalogOrigins?>.Fail("catalog_origin_conflict");

                var sourceRelic = matchingRelics.FirstOrDefault();
                relics.Add(relicId, sourceRelic is null
                    ? new(relicId, null, null)
                    : new(relicId, sourceRelic.OriginalSoulId, sourceRelic.MaximumIntegrity));
            }

            var archivedRelic = relics[relicId];
            if (archivedRelic.OriginalSoulId is not { } originalSoulId) continue;

            var matchingSouls = sourceSouls.Where(s => s.Id == originalSoulId).ToArray();
            if (matchingSouls.Select(s => s.FrederickException).Distinct().Count() > 1)
                return Result<AssetCatalogOrigins?>.Fail("catalog_origin_conflict");

            var sourceSoul = matchingSouls.FirstOrDefault();
            if (!souls.ContainsKey(originalSoulId)
                && !AddSoul(new(originalSoulId, sourceSoul?.FrederickException)))
                return Result<AssetCatalogOrigins?>.Fail("catalog_origin_conflict");
        }

        // Completar apenas registros legados incompletos quando a fonte ainda está
        // ativa no próprio estado/snapshot. Uma fonte ausente nunca é recriada a partir
        // do arquivo e um registro histórico completo nunca é substituído.
        foreach (var relic in relics.Values.ToArray())
        {
            var activeRelics = sourceRelics.Where(r => r.Id == relic.Id).ToArray();
            if (activeRelics.Select(r => (r.OriginalSoulId, r.MaximumIntegrity)).Distinct().Count() > 1)
                return Result<AssetCatalogOrigins?>.Fail("catalog_origin_conflict");
            var activeRelic = activeRelics.FirstOrDefault();
            if (activeRelic is not null)
            {
                if ((relic.OriginalSoulId is { } oldSoul && oldSoul != activeRelic.OriginalSoulId)
                    || (relic.MaximumIntegrity is { } oldMaximum && oldMaximum != activeRelic.MaximumIntegrity))
                    return Result<AssetCatalogOrigins?>.Fail("catalog_origin_conflict");
                if (relic.OriginalSoulId is null || relic.MaximumIntegrity is null)
                    relics[relic.Id] = new(relic.Id, activeRelic.OriginalSoulId, activeRelic.MaximumIntegrity);
            }
        }

        foreach (var relic in relics.Values)
        {
            if (relic.OriginalSoulId is not { } soulId) continue;
            var activeSouls = sourceSouls.Where(s => s.Id == soulId).ToArray();
            if (activeSouls.Select(s => s.FrederickException).Distinct().Count() > 1
                || activeSouls.Any(s => s.CharacterId is not null))
                return Result<AssetCatalogOrigins?>.Fail("catalog_origin_conflict");
            var activeSoul = activeSouls.FirstOrDefault();
            if (!souls.TryGetValue(soulId, out var archivedSoul))
            {
                if (!AddSoul(new(soulId, activeSoul?.FrederickException)))
                    return Result<AssetCatalogOrigins?>.Fail("catalog_origin_conflict");
            }
            else if (activeSoul is not null)
            {
                if (archivedSoul.FrederickException is { } expected && expected != activeSoul.FrederickException)
                    return Result<AssetCatalogOrigins?>.Fail("catalog_origin_conflict");
                if (archivedSoul.FrederickException is null)
                    souls[soulId] = new(soulId, activeSoul.FrederickException);
            }
        }

        // Um registro incompleto representa uma referência histórica legada cuja
        // fonte já não existe; ele nunca é suficiente para reativar a fonte.
        foreach (var relic in relics.Values)
            if (relic.OriginalSoulId is { } soulId && !souls.ContainsKey(soulId))
                if (!AddSoul(new(soulId, null))) return Result<AssetCatalogOrigins?>.Fail("catalog_origin_conflict");

        if (techniques.Count == 0 && souls.Count == 0 && relics.Count == 0)
            return Result<AssetCatalogOrigins?>.Success(null);

        return Result<AssetCatalogOrigins?>.Success(new(
            techniques.Count == 0 ? null : techniques.OrderBy(id => id, StringComparer.Ordinal).Select(id => new CatalogTechniqueOrigin(id)).ToArray(),
            souls.Count == 0 ? null : souls.Values.OrderBy(s => s.Id, StringComparer.Ordinal).ToArray(),
            relics.Count == 0 ? null : relics.Values.OrderBy(r => r.Id, StringComparer.Ordinal).ToArray()));
    }

    public static bool SoulIdentityMatches(AssetCatalogOrigins? archive, SoulRecord soul, bool existingSource)
    {
        var references = (archive?.Relics ?? []).Where(r => r.OriginalSoulId == soul.Id).ToArray();
        if (references.Length == 0) return true;
        if (soul.CharacterId is not null) return false;
        var expected = (archive?.Souls ?? []).SingleOrDefault(s => s.Id == soul.Id)?.FrederickException;
        return expected is { } value ? value == soul.FrederickException : existingSource;
    }

    public static bool RelicIdentityMatches(AssetCatalogOrigins? archive, Relic relic, bool existingSource)
    {
        var reference = (archive?.Relics ?? []).SingleOrDefault(r => r.Id == relic.Id);
        if (reference is null) return true;
        if (reference.OriginalSoulId is not { } soulId || reference.MaximumIntegrity is not { } maximum)
            return existingSource;
        return soulId == relic.OriginalSoulId && maximum == relic.MaximumIntegrity;
    }
}
