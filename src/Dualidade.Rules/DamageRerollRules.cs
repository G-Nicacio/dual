using Dualidade.Domain;

namespace Dualidade.Rules;

// Interrompe a resolução no instante em que os dados de dano são conhecidos.
internal sealed class DamageRerollPause(Guid actor, Guid target, DiceRoll[] rolls, decimal total) : Exception("damage_reroll_pending")
{
    public DamageRerollWindow Window(Guid command, bool[]? decisions) => new($"{command:N}:reroll:{decisions?.Length ?? 0}", actor, target, command, rolls, total, decisions ?? []);
}

// Lâminas longas, Expert (decisão do CCO de 27/12/2026): quem atacou vê o dano, escolhe rerrolar todos os dados e fica com o melhor total.
// Não há exigência de rolagem ruim. O uso só sai quando a pessoa rerrola de fato.
public static class DamageRerollRules
{
    private static decimal Draw(CombatSession s, CombatAttack attack)
    {
        var total = 0m;
        foreach (var term in attack.Dice) for (var n = 0; n < term.Count; n++) total = checked(total + s.Dice.Draw(term.Sides));
        return total;
    }
    internal static decimal Roll(CombatSession s, ActionPlan plan, CombatAttack attack, bool conventional)
    {
        var start = s.Dice.Rolls.Count; var first = Draw(s, attack);
        // Dados todos no máximo não têm como melhorar: não há o que perguntar.
        if (!conventional || s.Rerolls is not { } choices || !ConventionalMasteryRules.CanReroll(s.Sheet(plan.ActorId), attack) || first >= attack.Dice.Sum(d => (decimal)d.Count * d.Sides)) return first;
        if (!choices.TryDequeue(out var again)) throw new DamageRerollPause(plan.ActorId, plan.TargetId!.Value, [.. s.Dice.Rolls.Skip(start)], first);
        if (!again) return first;
        ConventionalMasteryRules.SpendReroll(s, plan.ActorId);
        return Math.Max(first, Draw(s, attack));
    }
    // O golpe que fecha um trajeto: se parar para perguntar, só ele volta atrás. O caminho andado continua andado.
    internal static void Strike(CombatSession s, ActionPlan plan, bool[]? decisions = null)
    {
        var (state, encounter, cursor, rolls) = (s.State with { Characters = [.. s.State.Characters] }, s.Encounter, s.Dice.Cursor, s.Dice.Rolls.Count);
        try { CombatAttackResolution.Resolve(s, plan, DefenseChoice.None); }
        catch (DamageRerollPause pause)
        {
            s.Dice.Rewind(cursor, rolls); s.State = state;
            s.Encounter = encounter with { DamageReroll = pause.Window(s.CommandId, decisions) with { Plan = plan } };
        }
    }
    public static Result<bool> Validate(Encounter e, CombatChange c)
    {
        if (e.DamageReroll is not { } w || c.DamageWindowId != w.Id || c.ActorId != w.ActorId) return Result<bool>.Fail("damage_reroll_unavailable");
        return c != new CombatChange(CombatAction.ResolveDamageReroll, Reason: c.Reason, EncounterId: c.EncounterId, ActorId: c.ActorId, RerollDamage: c.RerollDamage, DamageWindowId: c.DamageWindowId, PhysicalRolls: c.PhysicalRolls)
            || c.PhysicalRolls is not null && w.Drawn is null ? Result<bool>.Fail("invalid_combat_command") : Result<bool>.Success(true);
    }
    internal static CampaignState Wait(CampaignState state, Encounter e, DamageRerollWindow? window) => state with { Encounters = [.. state.Encounters!.Select(x => x.Id == e.Id ? e with { DamageReroll = window } : x)] };
    internal static (DamageRerollWindow Window, CampaignState Clean, bool[] Choices) Reopen(CampaignState state, Encounter e, CombatChange c) =>
        (e.DamageReroll!, Wait(state, e, null), [.. e.DamageReroll!.Decisions, c.RerollDamage]);
    // Os dados físicos já lançados continuam os mesmos; os da rerrolagem entram logo depois deles. Quem não informa dado físico rola na mesa digital.
    internal static CombatChange Replay(Encounter e, DamageRerollWindow w, CombatChange replay, CombatChange c)
    {
        if (w.Drawn is null) return replay;
        var digital = new CombatDice(e.Seed, checked(e.RandomCursor + w.Drawn.Length));
        return replay with { PhysicalRolls = [.. w.Drawn, .. c.PhysicalRolls ?? (c.RerollDamage ? [.. w.Rolls.Select(r => new DiceRoll(r.Sides, digital.Draw(r.Sides)))] : []), .. w.Unused ?? []] };
    }
    internal static Result<CampaignState> Finish(CampaignState clean, Encounter e, DamageRerollWindow w, bool[] choices)
    {
        var session = new CombatSession(clean, e, w.CommandId, null) { Rerolls = new(choices) };
        Strike(session, w.Plan!, choices);
        return Result<CampaignState>.Success(session.Finish());
    }
    public static DamageRerollView View(CampaignState state, DamageRerollWindow w, bool targetVisible) =>
        new(w.Id, w.ActorId, targetVisible ? w.TargetId : null, w.Rolls, w.Total, ConventionalMasteryRules.RerollsLeft(CombatValidation.Sheet(state, w.ActorId)));
}
