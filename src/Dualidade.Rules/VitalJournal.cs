using Dualidade.Domain;

namespace Dualidade.Rules;

// Anota na própria ficha o que mudou o HP. Como acompanha a ficha, um candidato descartado
// (prévia, regeneração recusada) descarta junto os seus fatos.
internal static class VitalJournal
{
    public static SheetState Add(SheetState sheet, VitalFact fact)
    {
        if (sheet.Resources?.Health is not { } health || !Happened(fact)) return sheet;
        return sheet with { Resources = sheet.Resources with { Health = health with { Journal = [.. health.Journal ?? [], fact] } } };
    }

    // HP igual não significa que nada houve: golpe em moribundo, defesa total e morte a 0 HP também são fatos.
    private static bool Happened(VitalFact fact) => fact.Change != 0 || fact.Prevention is { Length: > 0 }
        || (fact.Shares ?? []).Any(s => s.Effective != 0 || s.Overkill != 0)
        || fact.Life == LifeState.Dead && fact.Cause is (VitalCause.Adjustment or VitalCause.DeathSave);

    // Completa o fato recém-registrado com o que só o chamador sabe. Sem fato com esse id, nada muda.
    public static SheetState Amend(SheetState sheet, string id, VitalCause cause, Func<VitalFact, VitalFact> update)
    {
        if (sheet.Resources?.Health is not { Journal: { Length: > 0 } journal } health) return sheet;
        var index = Array.FindLastIndex(journal, f => f.Id == id && f.Cause == cause);
        if (index < 0) return sheet;
        var next = journal.ToArray(); next[index] = update(next[index]);
        return sheet with { Resources = sheet.Resources with { Health = health with { Journal = next } } };
    }

    public static SheetState Credit(SheetState sheet, string id, VitalCause cause, Guid author) =>
        Amend(sheet, id, cause, f => f with { Shares = [new(author, Math.Abs(f.Change), (f.Shares ?? []).Sum(s => s.Overkill))] });

    public static SheetState Prevented(SheetState sheet, string id, DamageResolution damage, DamageComponentSource?[]? sources) =>
        damage.Stages is { Length: > 0 } stages && sheet.Resources?.Health is { } health
            ? Add(sheet, new(id, VitalCause.Damage, 0, health.Life, sources?.Select(s => Share(s, 0, 0)).ToArray(), stages,
                Frozen: health.Frozen)) : sheet;

    public static VitalShare Share(DamageComponentSource? source, decimal effective, decimal overkill) =>
        new(source?.ReflectorId ?? source?.CharacterId, effective, overkill, source?.ReflectorId is null ? null : source.CharacterId);
}
