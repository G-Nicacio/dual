using Dualidade.Domain;

namespace Dualidade.Rules;

// O aprendizado de maestria que o fim do combate e a aula do mestre pagam. A conta é a aprovada em ML-P01 a ML-P08.
public static class MasteryLearningAwards
{
    // A aptidão é do mestre e não aparece para mais ninguém. Sem ela não há conta, e o convencional não é presumido.
    private static MasteryLearningAptitude? Aptitude(CampaignState state, Guid character, string mastery) =>
        (state.MasteryAptitudes ?? []).Where(a => a?.Definition is not null && a.CharacterId == character && a.Definition.Id == mastery).ToArray() is [var only] && Enum.IsDefined(only.Aptitude) ? only.Aptitude : null;
    internal static bool Known(CampaignState state, string mastery) => SheetCatalog.Masteries.Concat(state.MasteryCatalog ?? []).Count(m => m is not null && m.Id == mastery) == 1;

    // Fora das armas convencionais não há relação registrada entre famílias: nada é transferido.
    private static MasteryLearningInput Input(SheetState sheet, string mastery, int rank, decimal amount, bool formal) =>
        new(mastery, rank, amount, formal ? MasteryLearningOrigin.NaturalFormalTraining : MasteryLearningOrigin.Natural, MasteryRelations.Ranks(sheet, mastery) ?? []);
    private static decimal Mind(SheetState sheet) => sheet.Attributes.Single(a => a.Kind == AttributeKind.Intelligence) is var mind ? mind.NaturalValue + mind.InvestedPoints : 0;
    // Tudo o que a conta lê da ficha, menos o progresso e a aptidão. Medido no patamar mais baixo, onde cabe também o bônus de quem está começando.
    public static LearningContext? Context(CampaignState state, SheetState sheet, string mastery) =>
        MasteryLearningComponents.Quote(state, sheet, Input(sheet, mastery, 0, 1, false)) is { IsSuccess: true, Value: { Transfer.TotalFraction: { } transfer } now }
            ? new(Mind(sheet), (now.MT01?.Fraction ?? 0) + (now.MT02?.Fraction ?? 0), now.MT05?.Fraction ?? 0, transfer) : null;

    public static Result<SheetState> Learn(CampaignState state, Guid character, SheetState sheet, string mastery, decimal amount, MasteryLearningUnit unit, int? level, bool formal, LearningContext? kept = null)
    {
        if (!Known(state, mastery)) return Result<SheetState>.Fail("invalid_mastery");
        if (Aptitude(state, character, mastery) is not { } aptitude) return Result<SheetState>.Fail("mastery_aptitude_required");
        var progress = sheet.Masteries.FirstOrDefault(m => m.GroupId == mastery) ?? new(mastery, 0, 0);
        var quote = MasteryLearningRepricing.Quote(state, sheet, new(progress.Rank, progress.LearningPercent), Input(sheet, mastery, progress.Rank, amount, formal),
            unit, unit == MasteryLearningUnit.RawExperience ? level : null, kept?.Intelligence ?? Mind(sheet), aptitude, kept);
        if (!quote.IsSuccess) return Result<SheetState>.Fail(quote.Error!); var next = quote.Value!.Progress;
        return Result<SheetState>.Success(next.Rank == progress.Rank && next.PercentagePoints == progress.LearningPercent ? sheet
            : sheet with { Masteries = [.. sheet.Masteries.Where(m => m.GroupId != mastery), progress with { Rank = next.Rank, LearningPercent = next.PercentagePoints }] });
    }

    // ---- O que conta como uso na luta. Só o encontro com recompensa anota.

    internal static void Practise(CombatSession s, Guid actor, string? mastery)
    {
        if (s.Encounter.Reward is not null) s.Encounter = Noted(s.State, s.Encounter, actor, mastery);
    }
    // Bater em gente do próprio time não ensina, e quem se defende treina o que usou para se defender.
    internal static void Exchange(CombatSession s, ActionPlan plan, CombatAttack attack, DefenseChoice defense)
    {
        if (plan.TargetId is not { } id || GuardTalents.Allies(s.Participant(plan.ActorId), s.Participant(id))) return;
        Practise(s, plan.ActorId, attack.MasteryId); var profile = s.Participant(id).Profile;
        if (defense is DefenseChoice.Block or DefenseChoice.HalfBlock && CombatValidation.ShieldAvailable(s.State, profile)) Practise(s, id, "shields");
        if (defense == DefenseChoice.Parry) Practise(s, id, profile.Attacks.FirstOrDefault(a => a.Id == profile.CounterAttackId)?.MasteryId);
    }
    // O Guardião declara antes e só bloqueia quando o golpe chega: é aí que ele treina o próprio escudo.
    internal static void Guarded(CombatSession s, Guid guardian)
    {
        if (CombatValidation.ShieldAvailable(s.State, s.Participant(guardian).Profile)) Practise(s, guardian, "shields");
    }
    // A cura diz a maestria que usa, ou aponta para a manifestação pela política de Energy. Duas maestrias diferentes não têm como ser escolhidas aqui.
    internal static void Healed(CombatSession s, Guid actor, CombatHeal heal)
    {
        var ids = (s.Sheet(actor).Resources?.Policies ?? []).Where(p => (heal.EnergyPolicyIds ?? []).Contains(p.Id)).Select(p => p.ManifestationId).OfType<string>().ToHashSet(StringComparer.Ordinal);
        Practise(s, actor, heal.MasteryId ?? ((s.State.Assets?.Catalog?.Manifestations ?? []).Where(d => ids.Contains(d.Id)).Select(d => d.Access.MasteryId).OfType<string>().Distinct().ToArray() is [var only] ? only : null));
    }
    private static Encounter Noted(CampaignState state, Encounter e, Guid actor, string? mastery) => string.IsNullOrEmpty(mastery) || !Known(state, mastery) ? e
        : e with { Participants = [.. e.Participants.Select(p => p.Profile.CharacterId != actor || (p.Practised ?? []).Contains(mastery) ? p : p with { Practised = [.. p.Practised ?? [], mastery] })] };
    // Vox, capacidade racial e cibernética não passam pelo golpe: compara antes e depois do comando e anota a maestria do que foi usado.
    public static CampaignState Observe(CampaignState before, CampaignState after, CombatChange? change = null)
    {
        if (!(after.Encounters ?? []).Any(e => e is { Reward: not null, Started: true, Ended: false })) return after;
        string? Of(DefinitionPin? pin) => pin is null ? null : (after.Assets?.Catalog?.Manifestations ?? []).FirstOrDefault(d => d.Id == pin.Id && d.Version == pin.Version)?.Access.MasteryId;
        var cast = (after.Assets?.Instances ?? []).ExceptBy((before.Assets?.Instances ?? []).Select(i => i.Id), i => i.Id).ToArray();
        return after with
        {
            Encounters = [.. after.Encounters!.Select(e =>
            {
                if (e is not { Reward: not null, Started: true, Ended: false }) return e;
                var old = (before.Encounters ?? []).FirstOrDefault(n => n.Id == e.Id); var seen = old?.Events?.LastOrDefault()?.Sequence ?? 0;
                if (change?.Racial is { } racial && change.EncounterId == e.Id && change.ActorId is { } user) e = Noted(after, e, user, Of(racial.Definition));
                foreach (var i in cast) e = Noted(after, e, i.CasterId, Of(new(i.DefinitionId, i.DefinitionVersion)));
                foreach (var happened in (e.Events ?? []).Where(n => n.Sequence > seen && n.ActorId is not null).ToArray())
                    if (happened.Kind is "cyber_activated" or "quickhack" or "quickhack_answered") e = Noted(after, e, happened.ActorId!.Value, CyberneticsRules.Mastery);
                    else if (happened.Kind == "regeneration_deliberate") e = Noted(after, e, happened.ActorId!.Value, Of(e.Participants.FirstOrDefault(p => p.Profile.CharacterId == happened.ActorId)?.Profile.Regeneration));
                foreach (var p in e.Participants)
                {
                    var was = old?.Participants.FirstOrDefault(n => n.Profile.CharacterId == p.Profile.CharacterId);
                    if (p.Trwanie is { } held && was?.Trwanie is null) e = Noted(after, e, p.Profile.CharacterId, Of(held.Binding.Definition));
                    if (p.Hartowanie is { } hard && was?.Hartowanie is null) e = Noted(after, e, p.Profile.CharacterId, Of(hard.Binding.Definition));
                }
                return e;
            })]
        };
    }

    // ---- Pagamento

    // Quem cai a 0 HP ao pagar a dívida e não tem sobrevivência morre no fecho deste mesmo comando: já não conta como vivo aqui.
    private static bool Lost(CampaignState state, Guid id, SheetState sheet) => sheet.Resources?.Health?.Life is LifeState.Dead
        || sheet is { CurrentHp: 0, Resources.Health.Life: LifeState.Dying } && SurvivalRules.DiesAtZero(state, id, sheet);
    // Cada participante vivo que usou uma maestria recebe a base inteira nela, sem dividir. Não há contribuição mínima nem bônus: a fórmula do bônus nunca foi aprovada.
    internal static void End(CombatSession s)
    {
        if (s.Encounter.Reward is not { } reward) return; var owed = new List<LearningOwed>();
        foreach (var p in s.Encounter.Participants.Where(p => p.Practised is { Length: > 0 }).ToArray())
        {
            var id = p.Profile.CharacterId; var start = s.Sheet(id); if (Lost(s.State, id, start)) continue;
            // As maestrias da mesma luta leem a mesma ficha: a ordem do pagamento não muda a conta.
            foreach (var (mastery, context) in p.Practised!.Select(m => (m, Context(s.State, start, m))).ToArray())
            {
                var sheet = s.Sheet(id); var learned = Learn(s.State, id, sheet, mastery, reward.Amount, reward.Unit, start.Level, false, context);
                if (!learned.IsSuccess) { owed.Add(new(id, mastery, start.Level, context)); continue; }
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
            var learned = Learn(state, character, record.Sheet, mastery, e.Reward!.Amount, e.Reward.Unit, owed.Level, false, owed.Context); if (!learned.IsSuccess) continue;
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
