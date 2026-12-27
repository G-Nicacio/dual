using System.Security.Cryptography;
using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// A reproducibility fingerprint, not a signature or a replacement for fresh server evidence.
public static class CandidateReplaySeal
{
    public static Result<string> Capture(CandidateBuildPreview preview, Guid campaign, long revision, string candidateId, CampaignState? authority = null)
    {
        if (!CandidateRefinement.Legal(preview) || preview.Foundation.CandidateId != candidateId
            || preview.Foundation.Talents.SourceCampaignId != campaign || preview.Foundation.Talents.SourceCampaignRevision != revision)
            return Result<string>.Fail("generation_replay_candidate_invalid");
        var f = preview.Foundation;
        if (!CandidateEnergyAuthority.MatchesResources(f, preview.Resources, authority))
            return Result<string>.Fail("candidate_energy_authority_changed");
        var projection = JsonSerializer.SerializeToElement(new
        {
            Format = 1,
            Campaign = campaign,
            Revision = revision,
            Candidate = candidateId,
            f.Attributes.Identity,
            f.Attributes.Potential,
            f.Attributes.EnergyStock,
            f.Attributes.EffectivePotential,
            f.Attributes.Budget,
            f.Attributes.Attributes,
            f.Attributes.ResolvedPreferences,
            SkillBudget = f.Skills.Budget,
            f.Skills.Skills,
            MasteryBudget = f.Masteries.Budget,
            f.Masteries.Masteries,
            f.Masteries.Definitions,
            f.Masteries.HistoricalEvidence,
            TalentBudget = f.Talents.Budget,
            f.Talents.Talents,
            f.Spent,
            preview.Equipment.Selected,
            preview.Resources,
            preview.Capabilities,
            preview.Diagnostics,
            preview.Pending
        });
        // Preserve the exact legacy projection for all non-experimental candidates.
        if (f.Talents.ProspectiveEnergy)
            projection = JsonSerializer.SerializeToElement(new { Format = 2, EnergyAuthority = f.Talents.EnergyAuthority, Preview = projection });
        if (f.Masteries.RacialKnowledge is { } racial)
            projection = JsonSerializer.SerializeToElement(new { Format = 3, RacialKnowledge = racial, Preview = projection });
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
            WriteOrdered(writer, projection);
        return Result<string>.Success(Convert.ToHexString(SHA256.HashData(stream.ToArray())));
    }

    // Object keys are ordinal; array order is preserved deliberately. This is a versioned local
    // projection, not a promise of cross-version JSON numeric or serializer compatibility.
    private static void WriteOrdered(Utf8JsonWriter writer, JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            writer.WriteStartObject();
            foreach (var property in value.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
            {
                writer.WritePropertyName(property.Name);
                WriteOrdered(writer, property.Value);
            }
            writer.WriteEndObject();
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            writer.WriteStartArray();
            foreach (var item in value.EnumerateArray())
                WriteOrdered(writer, item);
            writer.WriteEndArray();
        }
        else
            value.WriteTo(writer);
    }
}
