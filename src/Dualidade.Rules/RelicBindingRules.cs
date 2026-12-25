using Dualidade.Domain;

namespace Dualidade.Rules;

public static class RelicBindingRules
{
    public static Result<RelicBond> Prepare(AssetState assets, string id, string? relicId, Guid? bearer,
        bool bearerExists, decimal at, string? form, string[]? manifestationIds, bool consent, string? notes)
    {
        if (!(assets.Relics ?? []).Any(r => r.Id == relicId && r.Integrity > 0) || !bearerExists || bearer is null
            || (assets.Bonds ?? []).Any(b => b.End is null && (b.RelicId == relicId || b.BearerId == bearer))
            || (assets.Bonds ?? []).Any(b => b.Id == id))
            return Result<RelicBond>.Fail("relic_bond_conflict");
        var linked = manifestationIds ?? [];
        if (linked.Any(m => !(assets.Catalog?.Manifestations ?? []).Any(d => d.Id == m && d.Origin.RelicId == relicId)))
            return Result<RelicBond>.Fail("catalog_reference_missing");
        return Result<RelicBond>.Success(new(id, relicId!, bearer.Value, at, null, form ?? "", linked, consent, Notes: notes ?? ""));
    }
}
