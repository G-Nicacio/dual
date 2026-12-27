using Dualidade.Domain;
namespace Dualidade.Rules;

public static class TechniqueAmplificationRules
{
    public static bool Valid(ManifestationDefinition d) => d.AmplifiableParameters is null || d.Category != ManifestationCategory.Vox
        && d.Origin.TechniqueId is not null && d.AmplifiableParameters.Length is > 0 and <= 32
        && d.AmplifiableParameters.All(p => p is not null && AssetCatalogRules.Text(p.Id, 100) && Enum.IsDefined(p.Kind) && p.BaseValue >= 0 && AssetCatalogRules.Text(p.Source))
        && d.AmplifiableParameters.Select(p => p.Id).Distinct().Count() == d.AmplifiableParameters.Length;
    public static Result<decimal> Parameter(SheetState sheet, ManifestationDefinition d, string id, CampaignState? campaign = null)
    {
        if (!d.Verified || !Valid(d) || d.Category == ManifestationCategory.Vox || d.AmplifiableParameters?.SingleOrDefault(p => p.Id == id) is not { } parameter)
            return Result<decimal>.Fail("technique_parameter_requires_definition");
        var active = (sheet.Resources?.Arsenal?.Active ?? []).SingleOrDefault(a => a.Kind == RacialCapabilityKind.Doskonalosc);
        var selected = active is not null && (active.ChosenTechniqueId is { } own && own == d.Origin.TechniqueId && d.Origin.RelicId is null
            || active.ChosenRelicId is { } relic && relic == d.Origin.RelicId);
        try { return Result<decimal>.Success(parameter.BaseValue * (selected && RacialCapabilityRules.Doskonalosc(sheet) ? 1 + (50 + 10m * active!.MasteryRank) / 100 * RacialTalents.Factor(campaign, sheet, TalentEffectKind.PerfectionAmplification) : 1)); }
        catch (OverflowException) { return Result<decimal>.Fail("numeric_overflow"); }
    }
}
