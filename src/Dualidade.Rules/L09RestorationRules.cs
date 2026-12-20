using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules;

public static class L09RestorationRules
{
    public static string? Barrier(CampaignState current, CampaignState saved)
    {
        var different = current.Characters.Any(c => JsonSerializer.Serialize(c.Sheet?.Resources?.Arsenal)
            != JsonSerializer.Serialize(saved.Characters.Single(s => s.Id == c.Id).Sheet?.Resources?.Arsenal));
        if (JsonSerializer.Serialize((current.Arena?.Instance?.DynamicEntities ?? []).Where(e => e.Rupture is not null))
            != JsonSerializer.Serialize((saved.Arena?.Instance?.DynamicEntities ?? []).Where(e => e.Rupture is not null))) return "racial_correction_barrier";
        if (different || JsonSerializer.Serialize(current.Assets?.BloodSamples ?? []) != JsonSerializer.Serialize(saved.Assets?.BloodSamples ?? []))
            return "racial_correction_barrier";
        return null;
    }
}
