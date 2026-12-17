using Dualidade.Domain;

namespace Dualidade.Rules;

public static class SheetDisclosureRules
{
    public static bool Valid(SheetDisclosure disclosure) => (disclosure & ~SheetDisclosure.All) == 0;

    // A lista positiva permite revelar campos de lore sem entregar o objeto reservado ou seus metadados.
    public static Dictionary<string, object?>? Project(SheetState sheet)
    {
        if (sheet.Disclosure == SheetDisclosure.None || !Valid(sheet.Disclosure)) return null;
        var values = new Dictionary<string, object?>();
        var secrets = sheet.Secrets;
        void Add(SheetDisclosure field, string name, object? value)
        {
            if (sheet.Disclosure.HasFlag(field)) values.Add(name, value);
        }
        Add(SheetDisclosure.RealRace, "realRace", secrets.RealRace);
        Add(SheetDisclosure.Nature, "nature", secrets.Nature);
        Add(SheetDisclosure.Threat, "threat", secrets.Threat);
        Add(SheetDisclosure.Avatar, "avatar", sheet.AvatarAcquisition is not null ? true : secrets.Access?.Avatar);
        Add(SheetDisclosure.AvatarAspect, "avatarAspect", secrets.AvatarAspect);
        Add(SheetDisclosure.Potential, "potential", secrets.Potential);
        Add(SheetDisclosure.EnergyStock, "energyStock", secrets.EnergyStock);
        Add(SheetDisclosure.Innate, "innate", sheet.ManagedAccess?.Innate ?? secrets.Access?.Innate);
        Add(SheetDisclosure.Relic, "relic", sheet.ManagedAccess?.Relic ?? secrets.Access?.Relic);
        Add(SheetDisclosure.OtherSupernatural, "otherSupernatural", secrets.Access?.OtherSupernatural);
        Add(SheetDisclosure.FirstEcho, "firstEcho", secrets.Access?.FirstEcho);
        Add(SheetDisclosure.RacialOrigin, "racialOrigin", sheet.RacialIdentity?.Origin);
        Add(SheetDisclosure.RacialNature, "racialNature", sheet.RacialIdentity?.Nature);
        Add(SheetDisclosure.HybridStage, "hybridStage", sheet.RacialIdentity?.Stage);
        return values;
    }
}
