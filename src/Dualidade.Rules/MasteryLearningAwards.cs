using Dualidade.Domain;

namespace Dualidade.Rules;

// O aprendizado de maestria que o fim do combate e a aula do mestre pagam. A conta é a aprovada em ML-P01 a ML-P08.
public static class MasteryLearningAwards
{
    // A aptidão é do mestre e não aparece para mais ninguém. Sem ela não há conta, e o convencional não é presumido.
    private static MasteryLearningAptitude? Aptitude(CampaignState state, Guid character, string mastery) =>
        (state.MasteryAptitudes ?? []).Where(a => a?.Definition is not null && a.CharacterId == character && a.Definition.Id == mastery).ToArray() is [var only] && Enum.IsDefined(only.Aptitude) ? only.Aptitude : null;
    private static bool Known(CampaignState state, string mastery) => SheetCatalog.Masteries.Concat(state.MasteryCatalog ?? []).Count(m => m is not null && m.Id == mastery) == 1;

    public static Result<SheetState> Learn(CampaignState state, Guid character, SheetState sheet, string mastery, decimal amount, MasteryLearningUnit unit, int? level, bool formal)
    {
        if (!Known(state, mastery)) return Result<SheetState>.Fail("invalid_mastery");
        if (Aptitude(state, character, mastery) is not { } aptitude) return Result<SheetState>.Fail("mastery_aptitude_required");
        var progress = sheet.Masteries.FirstOrDefault(m => m.GroupId == mastery) ?? new(mastery, 0, 0);
        // Fora das armas convencionais não há relação registrada entre famílias: nada é transferido.
        var quote = MasteryLearningRepricing.Quote(state, sheet, new(progress.Rank, progress.LearningPercent),
            new(mastery, progress.Rank, amount, formal ? MasteryLearningOrigin.NaturalFormalTraining : MasteryLearningOrigin.Natural, MasteryRelations.Ranks(sheet, mastery) ?? []),
            unit, unit == MasteryLearningUnit.RawExperience ? level : null, sheet.Attributes.Single(a => a.Kind == AttributeKind.Intelligence).BaseValue(), aptitude);
        if (!quote.IsSuccess) return Result<SheetState>.Fail(quote.Error!); var next = quote.Value!.Progress;
        return Result<SheetState>.Success(next.Rank == progress.Rank && next.PercentagePoints == progress.LearningPercent ? sheet
            : sheet with { Masteries = [.. sheet.Masteries.Where(m => m.GroupId != mastery), progress with { Rank = next.Rank, LearningPercent = next.PercentagePoints }] });
    }
    private static decimal BaseValue(this AttributeAllocation a) => a.NaturalValue + a.InvestedPoints;

    // Atacou com ela: é relevante. Só o encontro com recompensa anota.
    internal static void Practise(CombatSession s, Guid actor, string? mastery)
    {
        if (s.Encounter.Reward is null || string.IsNullOrEmpty(mastery) || !Known(s.State, mastery) || (s.Participant(actor).Practised ?? []).Contains(mastery)) return;
        s.SetParticipant(actor, p => p with { Practised = [.. p.Practised ?? [], mastery] });
    }
    // Cada participante vivo recebe a base inteira em cada maestria que usou.
    internal static void End(CombatSession s)
    {
        if (s.Encounter.Reward is not { } reward) return; var owed = new List<LearningOwed>();
        foreach (var p in s.Encounter.Participants.Where(p => p.Practised is { Length: > 0 }).ToArray())
        {
            var id = p.Profile.CharacterId; if (s.Sheet(id).Resources?.Health?.Life == LifeState.Dead) continue;
            foreach (var mastery in p.Practised!)
            {
                var sheet = s.Sheet(id); var learned = Learn(s.State, id, sheet, mastery, reward.Amount, reward.Unit, sheet.Level, false);
                if (!learned.IsSuccess) { owed.Add(new(id, mastery, sheet.Level)); continue; }
                s.SetSheet(id, learned.Value!); if (learned.Value != sheet) s.Event("mastery_learned", id, message: "Aprendizado de maestria do combate.");
            }
        }
        if (owed.Count > 0) s.Encounter = s.Encounter with { Learning = [.. owed] };
    }
    // A aptidão chegou depois: paga o que os combates encerrados deixaram esperando.
    public static CampaignState Settle(CampaignState state, Guid character, string mastery)
    {
        foreach (var e in (state.Encounters ?? []).Where(e => e.Ended && e.Reward is not null && (e.Learning ?? []).Any(o => o.CharacterId == character && o.MasteryId == mastery)).ToArray())
        {
            var owed = e.Learning!.First(o => o.CharacterId == character && o.MasteryId == mastery); var record = state.Characters.FirstOrDefault(c => c.Id == character); if (record?.Sheet is null) continue;
            var learned = Learn(state, character, record.Sheet, mastery, e.Reward!.Amount, e.Reward.Unit, owed.Level, false); if (!learned.IsSuccess) continue;
            var left = e.Learning!.Where(o => o != owed).ToArray();
            state = state with
            {
                Characters = [.. state.Characters.Select(c => c.Id == character ? c with { Sheet = learned.Value, Revision = checked(c.Revision + 1) } : c)],
                Encounters = [.. state.Encounters!.Select(n => n.Id == e.Id ? n with { Learning = left.Length == 0 ? null : left } : n)]
            };
        }
        return state;
    }
}
