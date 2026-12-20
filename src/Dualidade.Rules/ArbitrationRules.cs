using Dualidade.Domain;

namespace Dualidade.Rules;

// Evidência reservada; não interpreta texto nem concede uma operação ou autorização.
public static class ArbitrationRules
{
    public static bool Valid(ArbitrationEvidence evidence) => AssetCatalogRules.Text(evidence.Source, 1000)
        && AssetCatalogRules.Text(evidence.Revision, 100) && AssetCatalogRules.Text(evidence.Consequence, 1000)
        && AssetCatalogRules.Text(evidence.Lifecycle, 1000) && AssetCatalogRules.Text(evidence.Reversal, 1000);
}
