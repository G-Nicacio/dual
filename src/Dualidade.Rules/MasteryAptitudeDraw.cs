using Dualidade.Domain;

namespace Dualidade.Rules;

// Sorteio de aptidões (CCO, 27/12/2026). A distribuição é parâmetro do sorteio, não uma lei da população. O que já foi registrado nunca é sorteado de novo.
public static class MasteryAptitudeDraw
{
    public static readonly decimal[] DefaultWeights = [15, 60, 20, 4, 1];
    public static bool ValidWeights(decimal[]? weights) => weights is null || weights.Length == DefaultWeights.Length && weights.All(w => w is >= 0 and <= 100 && w * 100 == decimal.Truncate(w * 100)) && weights.Sum() == 100;

    // Todas as maestrias que esta pessoa pode vir a treinar. Maestria individual só entra para o dono; a racial, só para quem é daquela natureza.
    public static MasteryDefinition[] Pertinent(CampaignState state, SheetState sheet) => [.. SheetCatalog.AllMasteries(state).GroupBy(m => m.Id).Where(g => g.Count() == 1).Select(g => g.Single())
        .Where(m => SheetCatalog.Masteries.Contains(m) || sheet.Masteries.Any(p => p.GroupId == m.Id && p.Rank > 0) || m.Shared && Fits(state, sheet, m.Id))];
    private static bool Fits(CampaignState state, SheetState sheet, string mastery)
    {
        if (RacialKnowledgeRules.ByMastery(mastery) is { } ability) return RacialKnowledgeRules.NatureOf(sheet.RacialIdentity) == RacialKnowledgeRules.Nature(ability);
        var sides = (state.Assets?.Catalog?.Manifestations ?? []).Where(d => d.Access.MasteryId == mastery).Select(Side).OfType<RacialEnergyNature>().Distinct().ToArray();
        return sides.Length == 0 || sheet.RacialIdentity is { } identity && sides.Any(side => identity.Origin switch
        {
            RacialOrigin.PureDemon => side == RacialEnergyNature.Demonic,
            RacialOrigin.PureGoddess => side == RacialEnergyNature.Divine,
            RacialOrigin.Hybrid or RacialOrigin.Profane => identity.Nature is null || identity.Nature == side,
            _ => false
        });
    }
    private static RacialEnergyNature? Side(ManifestationDefinition d) => d.Targeting switch
    {
        { StrahlSalvo: not null } or { StrahlVariant: not null } or { Regeneration: true } => RacialEnergyNature.Demonic,
        { Hartowanie: true } or { Trwanie: true } => RacialEnergyNature.Divine,
        { Racial.Kind: RacialCapabilityKind.Instinct or RacialCapabilityKind.Blutspur or RacialCapabilityKind.Hollenschrei } => RacialEnergyNature.Demonic,
        { Racial: not null } => RacialEnergyNature.Divine,
        _ => null
    };
    public static MasteryAptitudeChoice[] Draw(IEnumerable<string> masteries, decimal[]? weights, string seed)
    {
        var dice = new CombatDice(seed, 0); var share = weights ?? DefaultWeights;
        return [.. masteries.Select(id =>
        {
            var left = dice.Draw(10_000); var pick = 0;
            while (left > share[pick] * 100) left -= (int)(share[pick++] * 100);
            return new MasteryAptitudeChoice(id, (MasteryLearningAptitude)pick);
        })];
    }
}
