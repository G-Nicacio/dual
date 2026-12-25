using Dualidade.Domain;

namespace Dualidade.Rules;

// ML-P05: six author-approved pairs. Relations are direct and mutual; they never chain through a third family.
public static class MasteryRelations
{
    private static readonly (string A, string B)[] Pairs = [
        ("short-blades", "long-blades"), ("short-blades", "polearms"), ("long-blades", "polearms"),
        ("polearms", "blunt"), ("blunt", "flexible"), ("bows", "crossbows")];

    // Null means that no decision exists (Vox and supernatural manifestations), which is different from "no relation".
    public static IReadOnlyList<string>? For(string groupId) =>
        SheetCatalog.Masteries.Any(m => m.Id == groupId && m.Conventional)
            ? [.. Pairs.Where(p => p.A == groupId || p.B == groupId).Select(p => p.A == groupId ? p.B : p.A)]
            : null;

    public static IReadOnlyList<MasteryLearningRelatedRank>? Ranks(SheetState sheet, string groupId) =>
        For(groupId)?.Select(id => new MasteryLearningRelatedRank(id, sheet.Masteries.FirstOrDefault(m => m.GroupId == id)?.Rank ?? 0)).ToArray();
}
