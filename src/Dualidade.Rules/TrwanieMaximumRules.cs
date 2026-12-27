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
    // Peça e implante refazem os próprios modificadores a cada comando: contam pela soma, não pela lista.
    public const string AutomaticId = "automatic-constitution";
    private static bool Automatic(AttributeModifier m) => m.Active && m.Attribute == AttributeKind.Constitution
        && (m.Id.StartsWith(EquipmentAttributeRules.ModifierPrefix, StringComparison.Ordinal) || m.Id.StartsWith(CyberneticsRules.ModifierPrefix, StringComparison.Ordinal));
    private static decimal Automatic(IEnumerable<AttributeModifier> modifiers) => modifiers.Where(Automatic).Sum(m => m.Value);
    private static decimal NaturalWith(SheetState sheet, decimal automatic)
    {
        var plain = sheet.Modifiers.Where(m => !Automatic(m)).ToArray();
        var other = sheet with { Modifiers = automatic == 0 ? plain : [.. plain, new(AutomaticId, AttributeKind.Constitution, ModifierLayer.Temporary, ModifierOperation.Add, automatic)] };
        // Uma ficha que não comporta aquela soma não tem como tê-la devolvido.
        return SheetRules.Derive(other).IsSuccess ? SheetRules.NaturalHpMaximum(other) : SheetRules.NaturalHpMaximum(sheet);
    }
    // Cada Trwanie encerrada com perda segura o máximo em cima do que as anteriores já seguravam. A parte que volta é descontada uma vez só,
    // na ordem em que os vínculos nasceram: devolver peça ou implante nunca baixa o máximo, e devolver tudo dá o máximo natural.
    private static decimal Automatic(SheetState sheet, decimal automatic)
    {
        var links = Links(sheet).Where(n => Active(sheet, n.Source)).ToArray();
        if (links.Length == 0) return NaturalWith(sheet, automatic);
        var held = links.Select(n => n.Source.Automatic!.Settled).Append(automatic).Distinct().ToDictionary(x => x, x => NaturalWith(sheet, x));
        foreach (var n in links)
        {
            var settled = n.Source.Automatic!.Settled; var floor = held[settled] + n.Amount;
            foreach (var x in held.Keys.ToArray()) held[x] = x <= settled ? held[x] + n.Amount : Math.Max(held[x], floor);
        }
        return held[automatic];
    }
    private static decimal AutomaticContribution(SheetState sheet) => Links(sheet).Length == 0 ? 0 : Automatic(sheet, Automatic(sheet.Modifiers)) - SheetRules.NaturalHpMaximum(sheet);
    // Durante a Trwanie a peça pode voltar e sair de novo: o vínculo anterior só acaba se ela estiver de volta no encerramento.
    public static SheetState ReleaseReturned(SheetState sheet) => Links(sheet).All(n => Active(sheet, n.Source)) ? sheet : sheet with
    {
        Resources = sheet.Resources! with { Health = sheet.Resources.Health! with { MaximumNeutralizations = [.. sheet.Resources.Health.MaximumNeutralizations!.Select(n => n.Source.Automatic is not null && !Active(sheet, n.Source) ? n with { Released = true } : n)] } }
    };
    public static MaximumNeutralization[] Links(SheetState sheet) => [.. (sheet.Resources?.Health?.MaximumNeutralizations ?? []).Where(n => !n.Released && n.Source.Automatic is not null)];
    // Parte do máximo que o HP não acompanhou quando a Trwanie segurou a perda: devolver a peça não cura, e tirar de novo não fere duas vezes.
    public static decimal Held(SheetState sheet, MaximumNeutralization[] links)
    {
        if (links.Length == 0) return 0;
        decimal low = links.Min(n => n.Source.Automatic!.Settled), high = links.Max(n => n.Source.Automatic!.Entry), now = Automatic(sheet.Modifiers);
        var counted = now <= low ? now : now <= high ? low : low + now - high;
        return SheetRules.NaturalHpMaximum(sheet) - NaturalWith(sheet, counted) + AutomaticContribution(sheet);
    }
    // Quais origens de CON mudaram entre as duas fichas. Só proveniência: não diz quem as aplicou.
    public static string? Changed(SheetState before, SheetState after)
    {
        var old = Sources(before); var next = Sources(after);
        var ids = old.Except(next).Concat(next.Except(old)).Select(s => s.Id).Distinct().Order(StringComparer.Ordinal).ToArray();
        return ids.Length == 0 ? null : string.Join(", ", ids);
    }
    public static bool Active(SheetState sheet, MaximumReductionSource source) => source.Automatic is { } link ? Automatic(sheet.Modifiers) < link.Entry : Sources(sheet).Any(s => s == source with { PreviousConstitution = null });
    public static decimal Contribution(SheetState sheet) => (sheet.Resources?.Health?.MaximumNeutralizations ?? []).Where(n => !n.Released && n.Source.Automatic is null && Active(sheet, n.Source)).Sum(n => n.Amount) + AutomaticContribution(sheet);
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
        var candidates = Sources(sheet).Where(s => !(s.Modifier is { } m && Automatic(m)) && !baseline.Contains(s)).Select(s => s.Constitution is not null ? s with
        { PreviousConstitution = baseline.FirstOrDefault(b => b.Constitution is not null)?.Constitution } : s)
            .Where(s => s.Constitution is null || s.PreviousConstitution is not null)
            .Where(s => SheetRules.NaturalHpMaximum(Undo(sheet, s)) > maximum).ToArray();
        var link = new AutomaticConstitution(Automatic(baseline.Where(b => b.Modifier is not null).Select(b => b.Modifier!)), Automatic(sheet.Modifiers));
        if (baseline.Length > 0 && link.Settled < link.Entry && NaturalWith(sheet, link.Entry) is var restored && restored > maximum)
            return candidates.Length == 0 && restored + SheetRules.HpMaximum(sheet) - maximum >= active.FrozenHp
                ? Result<MaximumReductionSource>.Success(new(AutomaticId, Automatic: link)) : Result<MaximumReductionSource>.Fail("trwanie_maximum_sources_require_arbitration");
        return candidates.Length == 1 && SheetRules.NaturalHpMaximum(Undo(sheet, candidates[0])) >= active.FrozenHp
            ? Result<MaximumReductionSource>.Success(candidates[0]) : Result<MaximumReductionSource>.Fail("trwanie_maximum_sources_require_arbitration");
    }
    private static string Signature(SheetState sheet) => JsonSerializer.Serialize(new { sheet.Level, Sources = Sources(sheet).Where(s => !(s.Modifier is { } m && Automatic(m))).OrderBy(s => s.Id, StringComparer.Ordinal) });
    public static bool PermittedChange(SheetState before, SheetState after)
    {
        var active = (before.Resources?.Health?.MaximumNeutralizations ?? []).Where(n => !n.Released && n.Source.Automatic is null && Active(before, n.Source)).ToArray();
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
