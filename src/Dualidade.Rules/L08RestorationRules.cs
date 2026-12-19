using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules;

public static class L08RestorationRules
{
    public static string? Barrier(CampaignState current, CampaignState saved)
    {
        if (current.Characters.Any(c => c.Sheet?.Resources?.Imposition != saved.Characters.Single(s => s.Id == c.Id).Sheet?.Resources?.Imposition))
            return "imposition_correction_barrier";
        static string Access(CampaignState s) => JsonSerializer.Serialize(new
        {
            Bonds = (s.Assets?.Bonds ?? []).OrderBy(b => b.Id).Select(b => new { b.Id, b.RelicId, b.BearerId, b.End, b.Consent, b.ManifestationIds, b.LearnedManifestations, b.Revelations }),
            Owners = (s.Assets?.Ownership ?? []).OrderBy(o => o.TechniqueId),
            Souls = (s.Assets?.Souls ?? []).OrderBy(o => o.Id).Select(o => new { o.Id, o.CharacterId, o.FrederickException }),
            Seals = (s.Assets?.Techniques ?? []).OrderBy(t => t.Id).Select(t => new { t.Id, t.Sealed }),
            Relics = (s.Assets?.Relics ?? []).OrderBy(r => r.Id).Select(r => new { r.Id, Available = r.Integrity > 0, r.ReleaseConstraint })
        });
        return Access(current) != Access(saved) ? "relic_access_correction_barrier" : null;
    }
}
