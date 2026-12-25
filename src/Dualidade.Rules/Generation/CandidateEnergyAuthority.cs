using System.Security.Cryptography;
using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// An experimental reproducibility receipt, not an authorization, signature, resource or persistent sheet field.
public static class CandidateEnergyAuthority
{
    public static Result<string> Capture(CampaignState state, SheetState sheet)
    {
        var staged = sheet.Talents.Where(t => t.Version == ReviewedEnergyFlow.Version).OrderBy(t => t.DefinitionId, StringComparer.Ordinal).ToArray();
        var pins = new List<string>();
        foreach (var acquisition in staged)
        {
            var matching = (state.TalentCatalog ?? []).Where(d => d.Id == acquisition.DefinitionId).ToArray();
            if (matching.Length != 1 || !ReviewedEnergyFlow.IsExact(matching[0])
                || (state.TalentRevisionHistory ?? []).Any(d => d.Id == acquisition.DefinitionId && d.Version == acquisition.Version)
                || acquisition != new TalentAcquisition(matching[0].Id, matching[0].Version, matching[0].Cost)
                || state.TalentExecutorAuthorizations?.Count(a => a.Definition == new DefinitionPin(acquisition.DefinitionId, acquisition.Version)) != 1
                || !ReviewedEnergyFlow.Acquired(state, sheet, acquisition.DefinitionId))
                return Result<string>.Fail("candidate_energy_authority_changed");
            pins.Add(TalentExecutorRules.Fingerprint(matching[0]));
        }
        return Result<string>.Success(Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            Format = 1,
            Campaign = state.Id,
            state.Revision,
            Pins = pins
        }))));
    }

    internal static bool Matches(CandidateFoundation foundation, CampaignState? state)
    {
        if (!foundation.Talents.ProspectiveEnergy)
            return !foundation.Talents.Talents.Any(t => t.Acquisition.Version == ReviewedEnergyFlow.Version);
        if (state is null || state.Id != foundation.Talents.SourceCampaignId || state.Revision != foundation.Talents.SourceCampaignRevision)
            return false;
        var current = Capture(state, foundation.Project());
        return current.IsSuccess && current.Value == foundation.Talents.EnergyAuthority;
    }

    internal static bool MatchesResources(CandidateFoundation foundation, CandidateResourcePreview resources, CampaignState? state)
    {
        if (!Matches(foundation, state))
            return false;
        if (!foundation.Talents.ProspectiveEnergy)
            return true;
        var sheet = foundation.Project() with { Resources = resources.InitialState, CurrentHp = resources.CurrentHp, CurrentEnergy = resources.CurrentEnergy };
        var derived = sheet.Secrets.EnergyStock is null ? null : EnergyRules.Derive(state, sheet);
        return ReferenceEquals(resources.Source, foundation) && resources.EnergyAuthority == foundation.Talents.EnergyAuthority
            && (derived is null ? resources.Energy is null : derived.IsSuccess && derived.Value == resources.Energy);
    }
}
