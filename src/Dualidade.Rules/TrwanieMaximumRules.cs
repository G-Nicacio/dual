using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules;

// P07: neutralização persistente vinculada à redução original, não um bônus
// acumulável de CON/HP e não um piso que expira quando HP diminui ou é curado.
public static class TrwanieMaximumRules
{
    public static MaximumReductionSource[] Sources(SheetState sheet) => [
        .. sheet.Modifiers.Where(m => m.Active && m.Attribute == AttributeKind.Constitution).Select(m => new MaximumReductionSource("modifier:" + m.Id, Modifier: m)),
        .. (sheet.PropertyOverlays ?? []).Where(p => p.Binding == PropertyBinding.Constitution).Select(p => new MaximumReductionSource("property:" + p.PropertyId, Property: p)),
        new("constitution-base", Constitution: sheet.Attributes.Single(a => a.Kind == AttributeKind.Constitution))];
    // Quais origens de CON mudaram entre as duas fichas. Só proveniência: não diz quem as aplicou.
    public static string? Changed(SheetState before, SheetState after)
    {
        var old = Sources(before); var next = Sources(after);
        var ids = old.Except(next).Concat(next.Except(old)).Select(s => s.Id).Distinct().Order(StringComparer.Ordinal).ToArray();
        return ids.Length == 0 ? null : string.Join(", ", ids);
    }
    public static bool Active(SheetState sheet, MaximumReductionSource source) => Sources(sheet).Any(s => s == source with { PreviousConstitution = null });
    public static decimal Contribution(SheetState sheet) => (sheet.Resources?.Health?.MaximumNeutralizations ?? []).Where(n => !n.Released && Active(sheet, n.Source)).Sum(n => n.Amount);
    private static SheetState Undo(SheetState sheet, MaximumReductionSource source) => sheet with
    {
        Modifiers = sheet.Modifiers.Where(m => source.Modifier is null || m.Id != source.Modifier.Id).ToArray(),
        PropertyOverlays = (sheet.PropertyOverlays ?? []).Where(p => source.Property is null || p.PropertyId != source.Property.PropertyId).ToArray(),
        Attributes = sheet.Attributes.Select(a => source.Constitution is not null && a.Kind == AttributeKind.Constitution
            ? source.PreviousConstitution ?? a : a).ToArray()
    };
    public static Result<MaximumReductionSource> Reduction(SheetState sheet, TrwanieState active)
    {
        var baseline = active.MaximumSourcesAtEntry ?? [];
        var maximum = SheetRules.NaturalHpMaximum(sheet);
        var candidates = Sources(sheet).Where(s => !baseline.Contains(s)).Select(s => s.Constitution is not null ? s with
        { PreviousConstitution = baseline.FirstOrDefault(b => b.Constitution is not null)?.Constitution } : s)
            .Where(s => s.Constitution is null || s.PreviousConstitution is not null)
            .Where(s => SheetRules.NaturalHpMaximum(Undo(sheet, s)) > maximum).ToArray();
        return candidates.Length == 1 && SheetRules.NaturalHpMaximum(Undo(sheet, candidates[0])) >= active.FrozenHp
            ? Result<MaximumReductionSource>.Success(candidates[0]) : Result<MaximumReductionSource>.Fail("trwanie_maximum_sources_require_arbitration");
    }
    private static string Signature(SheetState sheet) => JsonSerializer.Serialize(new { sheet.Level, Sources = Sources(sheet).OrderBy(s => s.Id, StringComparer.Ordinal) });
    public static bool PermittedChange(SheetState before, SheetState after)
    {
        var active = (before.Resources?.Health?.MaximumNeutralizations ?? []).Where(n => !n.Released && Active(before, n.Source)).ToArray();
        if (active.Length == 0 || Signature(before) == Signature(after)) return true;
        var removed = active.Where(n => n.Source.Modifier is { } m ? !after.Modifiers.Any(a => a.Id == m.Id && a.Active)
            : n.Source.Property is { } p ? !(after.PropertyOverlays ?? []).Any(a => a.PropertyId == p.PropertyId)
            : n.Source.PreviousConstitution is { } old && after.Attributes.Contains(old)).ToArray();
        if (removed.Length == 0) return false;
        var expected = before;
        foreach (var n in removed) expected = Undo(expected, n.Source);
        return Signature(expected) == Signature(after);
    }
}
