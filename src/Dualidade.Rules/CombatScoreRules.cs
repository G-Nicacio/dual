using Dualidade.Domain;

namespace Dualidade.Rules;

// Transforma os fatos de um comando confirmado em linhas acumuladas do encontro.
// Não soma eventos: a retenção pode cortá-los sem mudar o placar.
public static class CombatScoreRules
{
    public static CampaignState Commit(CampaignState before, CampaignState after)
    {
        var encounters = (after.Encounters ?? []).Select(e => Accumulate(before, after, e)).ToArray();
        return Clear(after with { Encounters = after.Encounters is null ? null : encounters });
    }

    // A correção devolve o placar salvo com o encontro. A volta do HP não é dano nem cura.
    public static CampaignState Clear(CampaignState state) =>
        !state.Characters.Any(c => c.Sheet?.Resources?.Health?.Journal is not null) ? state : state with
        {
            Characters = state.Characters.Select(c => c.Sheet?.Resources?.Health is { Journal: not null } health
                ? c with { Sheet = c.Sheet with { Resources = c.Sheet.Resources with { Health = health with { Journal = null } } } } : c).ToList()
        };

    private static Encounter Accumulate(CampaignState before, CampaignState after, Encounter e)
    {
        var old = (before.Encounters ?? []).FirstOrDefault(x => x.Id == e.Id);
        if (!e.Started || old?.Ended == true) return e;
        var score = e.Score ?? new([], [], Incomplete: old?.Started == true);
        var lines = score.Lines.ToList(); var milestones = score.Milestones.ToList(); var incomplete = score.Incomplete;
        foreach (var id in e.Participants.Select(p => p.Profile.CharacterId))
        {
            var health = after.Characters.FirstOrDefault(c => c.Id == id)?.Sheet?.Resources?.Health;
            var previous = before.Characters.FirstOrDefault(c => c.Id == id)?.Sheet;
            if (health is null || previous?.CurrentHp is not { } hp) continue;
            var life = previous.Resources?.Health?.Life ?? LifeState.Unrecorded;
            foreach (var fact in health.Journal ?? [])
            {
                Add(lines, id, fact);
                Reached(fact.Life, fact);
            }
            Reached(health.Life, null);
            var left = hp - (after.Characters.First(c => c.Id == id).Sheet!.CurrentHp ?? hp) - (health.Journal ?? []).Sum(f => f.Change);
            if (left != 0) { Merge(lines, new(ScoreCategory.Unexplained, id, left)); incomplete = true; }

            void Reached(LifeState next, VitalFact? fact)
            {
                if (life == LifeState.Alive && next is (LifeState.Dying or LifeState.Dead)) Milestone(false);
                if (life != LifeState.Dead && next == LifeState.Dead) Milestone(true);
                life = next;
                void Milestone(bool death) => milestones.Add(new(death, id, after.Timeline?.Seconds ?? 0, fact?.Cause, fact?.Shares,
                    lines.Where(l => l.Category == ScoreCategory.Damage && l.TargetId == id)
                        .Select(l => new VitalShare(l.AuthorId, l.Amount, l.Overkill, l.OriginatorId)).ToArray() is { Length: > 0 } dealt ? dealt : null));
            }
        }
        return e with { Score = new(lines.ToArray(), milestones.ToArray(), incomplete) };
    }

    private static void Add(List<ScoreLine> lines, Guid target, VitalFact fact)
    {
        // Golpe de mais de uma origem não informa qual delas cada etapa deteve: fica sem atacante.
        var origins = (fact.Shares ?? []).Select(s => (s.AuthorId, s.OriginatorId)).Distinct().ToArray();
        var against = origins.Length == 1 ? origins[0] : default;
        foreach (var stage in fact.Prevention ?? [])
            Merge(lines, new(ScoreCategory.Prevention, target, stage.Amount, stage.AuthorId ?? target, OriginatorId: against.OriginatorId,
                Stage: stage.Kind, Detail: stage.Detail, AgainstId: against.AuthorId, Frozen: fact.Frozen));
        var category = fact.Cause switch
        {
            VitalCause.Damage => ScoreCategory.Damage,
            VitalCause.VitalCost => ScoreCategory.VitalCost,
            VitalCause.Healing => ScoreCategory.Healing,
            VitalCause.DeathSave => ScoreCategory.DeathSave,
            VitalCause.Adjustment => ScoreCategory.Adjustment,
            VitalCause.Maximum => ScoreCategory.Maximum,
            _ => ScoreCategory.Resurgence
        };
        // Dano, custo e cura são quantidades positivas; ajustes conservam o sinal de HP antes menos depois.
        if (fact.Cause is not (VitalCause.Damage or VitalCause.VitalCost or VitalCause.Healing)) { Merge(lines, new(category, target, fact.Change, Detail: fact.Detail)); return; }
        var self = fact.Self || fact.Cause == VitalCause.VitalCost;
        if (fact.Change == 0 && fact.Shares is null) return;
        foreach (var share in fact.Shares ?? [new(null, Math.Abs(fact.Change))])
            Merge(lines, new(category, target, share.Effective, self ? target : share.AuthorId, share.Overkill, share.OriginatorId));
    }

    private static void Merge(List<ScoreLine> lines, ScoreLine line)
    {
        if (line.Amount == 0 && line.Overkill == 0) return;
        var index = lines.FindIndex(l => l with { Amount = 0, Overkill = 0 } == line with { Amount = 0, Overkill = 0 });
        if (index < 0) lines.Add(line);
        else lines[index] = lines[index] with { Amount = checked(lines[index].Amount + line.Amount), Overkill = checked(lines[index].Overkill + line.Overkill) };
    }
}
