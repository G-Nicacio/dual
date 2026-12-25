using Dualidade.Domain;

namespace Dualidade.Rules;

// Isolated experimental executor: explicit GM import/authorization, no starter generation gate.
public static class ReviewedDefensiveWear
{
    public const string Version = "g09-defense-wear-1";
    private const string Text = "Reduz em 25% o desgaste dos equipamentos defensivos.";

    public static TalentDefinition Definition() => new("DF08", "Equipamento Resiliente", "Defesa", 1, 1, ["DF06"], Text,
        $"C47904 SHA256:{ReviewedStarterTalents.SourceHash}", Version, true, true,
        Effects: [new(TalentEffectKind.ReviewedDefensiveWear, Text, .25m)]);

    private static readonly string Fingerprint = TalentExecutorRules.Fingerprint(Definition());

    public static bool IsExact(TalentDefinition definition) => definition.Id == "DF08" && TalentExecutorRules.Fingerprint(definition) == Fingerprint;

    // Only the conventional defensive wear caller uses this factor. No effect on weapons,
    // arbitrary asset commands, property overlays themselves, or direct destruction.
    internal static decimal Factor(CampaignState state, SheetState sheet, Guid owner, string? itemId, ItemKind kind) =>
        itemId is not null && (kind is ItemKind.Shield or ItemKind.Armor)
        && CombatValidation.Equipment(state, owner, itemId, kind).IsSuccess
        && ReviewedStarterTalents.HasAcquired(state, sheet, "DF06")
        && ReviewedStarterTalents.HasAcquired(state, sheet, "DF08") ? .75m : 1m;
}
