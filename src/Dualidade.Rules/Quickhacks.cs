using Dualidade.Domain;

namespace Dualidade.Rules;

// Operações digitais como abstração de jogo: alvo com interface, disputa de INT, custo pago na tentativa e efeito do catálogo.
// Só alcança quem tem sistema instalado. Corpo orgânico, alma, Relíquia e manifestação sobrenatural não são alvo.
public static class Quickhacks
{
    public const string Window = "quickhack";
    private const string HostPrefix = "hack:", MindPrefix = "mind:";
    private static readonly decimal[] Attack = [0, 0, 3, 6, 10];
    private static readonly decimal[] Protection = [0, 2, 4, 6, 10];
    private static readonly decimal[] Range = [0, 0, 30, 100, 300];
    private static Result<bool> Fail(string error) => Result<bool>.Fail(error);
    private static readonly Result<bool> Yes = Result<bool>.Success(true);

    public static bool Handles(string? id) => id?.StartsWith(HostPrefix, StringComparison.Ordinal) == true || ByMind(id);
    public static bool ByMind(string? id) => id?.StartsWith(MindPrefix, StringComparison.Ordinal) == true;
    // Sempre pela revisão. Peça antiga sem revisão só resolve quando o catálogo tem uma única: adivinhar qual vale mudaria o que ela faz.
    public static QuickhackModel? Pinned(CampaignState state, CyberActivation? activation)
    {
        var known = (state.Cybernetics?.Catalog.Quickhacks ?? []).Where(h => h.Id == activation?.QuickhackId && (activation.QuickhackVersion is null || h.Version == activation.QuickhackVersion)).Take(2).ToArray();
        return known.Length == 1 ? known[0] : null;
    }
    public static QuickhackModel? Installed(CampaignState state, CyberBody body, string? id) =>
        (body.System.Quickhacks ?? []).FirstOrDefault(p => p.Id == id) is { } pin ? Definition(state, pin) : null;
    private static QuickhackModel? Definition(CampaignState state, DefinitionPin pin) => (state.Cybernetics?.Catalog.Quickhacks ?? []).FirstOrDefault(h => h.Id == pin.Id && h.Version == pin.Version);
    private static bool Has(QuickhackModel hack, QuickhackStepKind kind) => hack.Steps.Any(s => s.Kind == kind);
    private static bool Answers(QuickhackModel hack) => Has(hack, QuickhackStepKind.Counter) || Has(hack, QuickhackStepKind.Reflect);
    private static bool NeedsUnit(QuickhackModel hack) => hack.Steps.Any(s => s.Kind is QuickhackStepKind.DisableImplant or QuickhackStepKind.WearImplant or QuickhackStepKind.Command || s.Property?.Kind == CyberPropertyKind.PerksSuppressed);
    private static int Reach(QuickhackModel hack) => (int)(hack.Steps.FirstOrDefault(s => s.Kind == QuickhackStepKind.Spread)?.Value ?? 1);
    // Espalhar sem efeito próprio quer dizer executar outra operação conhecida em cada alvo.
    private static bool NeedsInner(QuickhackModel hack) => hack.Steps is [{ Kind: QuickhackStepKind.Spread }];

    private static QuickhackModel? Known(CampaignState state, CyberBody body, string? id)
    {
        if (id is null) return null;
        var pins = ByMind(id) ? body.Mind?.Quickhacks : body.System.Quickhacks; var name = id[HostPrefix.Length..];
        return (pins ?? []).FirstOrDefault(p => p.Id == name) is { } pin ? Definition(state, pin) : null;
    }
    // Uma mente contida obedece às próprias travas mesmo quando recebe a ordem.
    public static bool Allowed(CyberMind mind, QuickhackModel hack) => (mind.MayAttack || !hack.Offensive) && !(mind.Contained && hack.Restricted);

    private static Result<(CyberBody Body, QuickhackModel Hack, decimal Charge)> Ready(CampaignState state, Encounter e, Guid actor, string? id, bool energy)
    {
        static Result<(CyberBody, QuickhackModel, decimal)> No(string error) => Result<(CyberBody, QuickhackModel, decimal)>.Fail(error);
        if (CyberneticsRules.Body(state, actor) is not { } body || !CyberneticsRules.SystemWorks(state, body, e) || Known(state, body, id) is not { } hack) return No("cyber_unavailable");
        if (CyberneticsRules.Waiting(body, id!, e) is not null) return No("cyber_cooling_down");
        if (ByMind(id))
        {
            if (body.Mind is not { Integrity: > 0 } mind || !Allowed(mind, hack)) return No("cyber_mind_refuses");
            // A maestria do hospedeiro não financia nem barateia a mente.
            return energy ? No("cyber_energy_requires_master") : mind.Charge < hack.Charge ? No("cyber_charge_short") : Result<(CyberBody, QuickhackModel, decimal)>.Success((body, hack, hack.Charge));
        }
        var sheet = CombatValidation.Sheet(state, actor); var charge = CyberneticsRules.Cost(state, sheet, CyberneticsRules.Read(state, body, e), hack.Charge, CyberPropertyKind.QuickhackCost);
        var paid = CyberneticsRules.Pay(state, sheet, body, charge, energy);
        return paid.IsSuccess ? Result<(CyberBody, QuickhackModel, decimal)>.Success((body, hack, charge)) : No(paid.Error!);
    }
    private static Result<bool> Target(CampaignState state, Encounter e, Guid actor, CyberBody own, QuickhackModel hack, Guid target, string? unit)
    {
        if (target == actor || e.Participants.FirstOrDefault(p => p.Profile.CharacterId == target) is not { } there) return Fail("invalid_combat_target");
        if (CyberneticsRules.Body(state, target) is not { } body || body.System.Integrity <= 0) return Fail("cyber_target_incompatible");
        if (CombatMath.Distance(CombatValidation.Participant(e, actor).Profile.Position, there.Profile.Position) > Range[own.System.Rarity]) return Fail("combat_target_out_of_range");
        // Vigente ou recém-vencida, a mesma operação não entra de novo: ninguém fica preso em repetição.
        if ((body.Effects ?? []).Any(x => x.QuickhackId == hack.Id && x.EncounterId == e.Id)) return Fail("cyber_target_protected");
        return NeedsUnit(hack) && !(body.Implants ?? []).Any(i => i.Id == unit && i.Integrity > 0) ? Fail("cyber_target_unit_required") : Yes;
    }
    private static Guid[] Targets(CombatChange c) => c.CyberTargets ?? (c.TargetId is { } one ? [one] : []);

    public static Result<bool> Validate(CampaignState state, Encounter e, CombatChange c)
    {
        var actor = c.ActorId!.Value; var ready = Ready(state, e, actor, c.CyberId, c.CyberEnergy); if (!ready.IsSuccess) return Fail(ready.Error!);
        var (body, hack, _) = ready.Value; var participant = CombatValidation.Participant(state, e, actor);
        if (Answers(hack) || hack.Cost == CyberCost.Reaction) return Fail("cyber_reaction_only");
        if (ByMind(c.CyberId) ? participant.MindActed : false) return Fail("cyber_mind_action_spent");
        if (!ByMind(c.CyberId))
        {
            var cost = hack.Cost == CyberCost.Free ? Yes : CombatValidation.Cost(e.Turn!, participant, hack.Cost == CyberCost.Main ? CombatCost.Main : CombatCost.Bonus, false); if (!cost.IsSuccess) return cost;
        }
        var targets = Targets(c); var inner = NeedsInner(hack) ? Known(state, body, c.CyberInnerId is null ? null : c.CyberId![..HostPrefix.Length] + c.CyberInnerId) : null;
        if (NeedsInner(hack) ? inner is not { Tier: 2, Offensive: true } || Answers(inner) || body.Mind is { } mind && ByMind(c.CyberId) && !Allowed(mind, inner) : c.CyberInnerId is not null) return Fail("cyber_inner_required");
        if (!hack.Offensive) return targets.Length == 0 && c.CyberUnitId is null ? Yes : Fail("invalid_combat_target");
        if (targets.Length == 0 || targets.Length > Reach(hack) || targets.Distinct().Count() != targets.Length) return Fail("invalid_combat_target");
        foreach (var target in targets) { var valid = Target(state, e, actor, body, inner ?? hack, target, c.CyberUnitId); if (!valid.IsSuccess) return valid; }
        return Yes;
    }
    // Já validado por quem chama. O custo sai uma vez, na tentativa, e cobre todos os alvos.
    public static void Execute(CombatSession s, CombatChange c)
    {
        var actor = c.ActorId!.Value; var id = c.CyberId!; var (_, hack, _) = Ready(s.State, s.Encounter, actor, id, c.CyberEnergy).Value;
        if (ByMind(id)) s.SetParticipant(actor, p => p with { MindActed = true });
        else s.Spend(hack.Cost switch { CyberCost.Main => CombatCost.Main, CyberCost.Free => CombatCost.Free, _ => CombatCost.Bonus });
        Commit(s, actor, id, c.CyberEnergy);
        s.Event("quickhack", actor, c.TargetId, $"{hack.Name} executado.");
        if (!hack.Offensive) { foreach (var step in hack.Steps) Apply(s, actor, actor, hack, step, null, 0); return; }
        var played = NeedsInner(hack) ? Known(s.State, CyberneticsRules.Body(s.State, actor)!, id[..HostPrefix.Length] + c.CyberInnerId)! : hack;
        Next(s, new(new(played.Id, played.Version), Targets(c), 0, c.CyberUnitId, ByMind(id)), actor);
    }
    private static void Commit(CombatSession s, Guid actor, string id, bool energy)
    {
        var (body, hack, charge) = Ready(s.State, s.Encounter, actor, id, energy) is { IsSuccess: true } ready ? ready.Value : throw new InvalidOperationException("cyber_unavailable");
        var delay = (int)CyberneticsRules.Sum(CyberneticsRules.Read(s.State, body, s.Encounter), CyberPropertyKind.QuickhackCooldown);
        if (ByMind(id)) body = body with { Mind = body.Mind! with { Charge = body.Mind.Charge - charge } };
        else { var paid = CyberneticsRules.Pay(s.State, s.Sheet(actor), body, charge, energy).Value; s.SetSheet(actor, paid.Sheet); body = paid.Body; }
        CyberneticsCombat.Store(s, body with { Cooldowns = CyberneticsRules.Cool(body, id, s.Encounter, s.Encounter.Round + hack.Cooldown + delay + 1) });
    }

    // ---- Disputa

    // Alvo por alvo. Quem pode responder recebe a janela antes de qualquer dado; quem não pode resolve direto.
    private static void Next(CombatSession s, PendingQuickhack play, Guid actor)
    {
        for (var i = play.Index; i < play.Targets.Length; i++)
        {
            var target = play.Targets[i];
            if (Defenders(s.State, s.Encounter, actor, target).FirstOrDefault(d => !(play.Asked ?? []).Contains(d) && Responses(s.State, s.Encounter, d, target).Length > 0) is var defender && defender != Guid.Empty)
            {
                s.Encounter = s.Encounter with { Pending = new(new($"{s.CommandId:N}:{i}", actor, target), defender, Window, Quickhack: play with { Index = i }) };
                return;
            }
            Resolve(s, actor, target, play); play = play with { Asked = null };
        }
        if (s.Encounter.Pending?.Kind == Window) s.Encounter = s.Encounter with { Pending = null };
    }
    // O alvo responde primeiro. Depois, quem é da mesma equipe, tem sistema funcionando e alcança o alvo com ele: é isso que conta como estar conectado.
    private static IEnumerable<Guid> Defenders(CampaignState state, Encounter e, Guid actor, Guid target)
    {
        yield return target;
        var there = CombatValidation.Participant(e, target).Profile;
        if (there.Team is null || CyberneticsRules.Body(state, target) is not { } body || !CyberneticsRules.SystemWorks(state, body, e)) yield break;
        foreach (var p in e.Participants.Select(p => p.Profile).Where(p => p.Team == there.Team && p.CharacterId != target && p.CharacterId != actor))
            if (CyberneticsRules.Body(state, p.CharacterId) is { } ally && CombatMath.Distance(p.Position, there.Position) <= Range[ally.System.Rarity]) yield return p.CharacterId;
    }
    private static decimal Modifier(decimal value) => Numbers.AttributeModifier(new(value));
    private static decimal Bonus(CampaignState state, Encounter e, CyberBody body, bool mind) => mind ? Modifier(body.Mind!.Intelligence)
        : CombatMath.Mod(CombatValidation.Sheet(state, body.CharacterId), AttributeKind.Intelligence) + (CyberneticsRules.Model(state, body.System).Architecture == CyberArchitecture.Intrusion ? Attack[body.System.Rarity] : 0)
            + CyberneticsRules.Sum(CyberneticsRules.Read(state, body, e), CyberPropertyKind.DigitalAttack);
    // Sistema desligado ainda é hardware com proteção de fábrica; só perde o que a assistência somava.
    private static decimal Defense(CampaignState state, Encounter e, CyberBody body) => CombatMath.Mod(CombatValidation.Sheet(state, body.CharacterId), AttributeKind.Intelligence)
        + Protection[body.System.Rarity] + CyberneticsRules.Sum(CyberneticsRules.Read(state, body, e), CyberPropertyKind.DigitalDefense);

    private static void Resolve(CombatSession s, Guid actor, Guid target, PendingQuickhack play)
    {
        var hack = Definition(s.State, play.Definition)!; var own = CyberneticsRules.Body(s.State, actor); var body = CyberneticsRules.Body(s.State, target);
        // Depois da janela o alvo pode ter mudado; a tentativa já foi paga e apenas não encontra nada.
        if (own is null || body is null || !Target(s.State, s.Encounter, actor, own, hack, target, play.UnitId).IsSuccess) { s.Event("quickhack_failed", actor, target, $"{hack.Name}: alvo indisponível."); return; }
        var start = s.Dice.Rolls.Count; var natural = s.Dice.Draw(20); var total = natural + Bonus(s.State, s.Encounter, own, play.ByMind); var defense = s.Dice.Draw(20) + Defense(s.State, s.Encounter, body) + PerkRules.Firmware(s, target);
        // Empate favorece a defesa.
        var success = total > defense;
        s.Event(success ? "quickhack_landed" : "quickhack_failed", actor, target, success ? $"{hack.Name} passou pela proteção." : $"{hack.Name} foi barrado pela proteção.",
            new(0, s.CommandId, s.Time, "quickhack", Rolls: s.Dice.Rolls.Skip(start).ToArray(), Natural: natural, AttackTotal: total, Hit: success));
        if (success) { Land(s, actor, target, hack, play.UnitId, total); return; }
        var backlash = play.ByMind ? 0 : CyberneticsRules.Sum(CyberneticsRules.Read(s.State, own, s.Encounter), CyberPropertyKind.HackBacklash);
        if (backlash > 0) Hurt(s, actor, backlash, "Retorno neural");
    }
    private static void Land(CombatSession s, Guid actor, Guid target, QuickhackModel hack, string? unit, decimal total)
    {
        foreach (var step in hack.Steps)
        {
            if (step.Will)
            {
                var start = s.Dice.Rolls.Count; var natural = s.Dice.Draw(20); var resisted = natural + CombatMath.Mod(s.Sheet(target), AttributeKind.Will) >= total;
                s.Event("quickhack_will", target, actor, resisted ? $"{hack.Name}: a vontade resistiu." : $"{hack.Name}: a vontade cedeu.", new(0, s.CommandId, s.Time, "quickhack", Rolls: s.Dice.Rolls.Skip(start).ToArray(), Natural: natural, Hit: !resisted));
                if (resisted) continue;
            }
            Apply(s, actor, target, hack, step, unit, total);
        }
        if (CyberneticsRules.Body(s.State, target) is not { } body) return;
        // Só a próxima tentativa encontra a proteção caída.
        body = body with { Effects = (body.Effects ?? []).Where(x => x.Id != "after-hack").ToArray() };
        if (CyberneticsRules.Sum(CyberneticsRules.Read(s.State, body, s.Encounter), CyberPropertyKind.DigitalDefenseAfterHack) is < 0 and var drop)
            body = body with { Effects = [.. body.Effects ?? [], new("after-hack", "Firewall comprometido", s.Encounter.Id, s.Encounter.Round, s.Encounter.Round + 1, new(CyberPropertyKind.DigitalDefense, drop))] };
        CyberneticsCombat.Store(s, body);
    }
    // Cada alvo sente a duração inteira nos próprios turnos: quem já agiu nesta rodada conta a partir da próxima.
    private static int Through(Encounter e, Guid target, int rounds) => e.Round + rounds - (Array.IndexOf(e.Order, target) is var index && index >= 0 && index < e.NextIndex && e.Turn?.CharacterId != target ? 0 : 1);

    private static void Apply(CombatSession s, Guid actor, Guid target, QuickhackModel hack, QuickhackStep step, string? unit, decimal total)
    {
        var body = CyberneticsRules.Body(s.State, target)!; var e = s.Encounter;
        void Effect(CyberProperty property, string? on = null) => CyberneticsCombat.Store(s, body with
        {
            Effects = [.. body.Effects ?? [], new($"{hack.Id}:{(body.Effects ?? []).Length}", hack.Name, e.Id, e.Round, Through(e, target, step.Rounds), property, on, hack.Id, actor, step.WillEnds ? total : null)]
        });
        switch (step.Kind)
        {
            case QuickhackStepKind.Reveal: CyberneticsCombat.Store(s, body with { RevealedTo = [.. (body.RevealedTo ?? []).Where(id => id != actor), actor] }); break;
            case QuickhackStepKind.Impose: case QuickhackStepKind.Fortify: Effect(step.Property!, step.Property!.Kind == CyberPropertyKind.PerksSuppressed ? unit : null); break;
            case QuickhackStepKind.DisableImplant: Effect(new(CyberPropertyKind.ImplantDisabled), unit); CyberneticsCombat.Settle(s); break;
            case QuickhackStepKind.DisableSystem: Effect(new(CyberPropertyKind.SystemDisabled)); CyberneticsCombat.Settle(s); break;
            case QuickhackStepKind.DrainCharge: CyberneticsCombat.Store(s, body with { Charge = body.Charge * (1 - step.Value) }); break;
            case QuickhackStepKind.WearImplant:
                CyberneticsCombat.Store(s, body with { Implants = body.Implants!.Select(i => i.Id == unit ? Worn(s.State, i, step.Value) : i).ToArray() }); CyberneticsCombat.Settle(s); break;
            case QuickhackStepKind.WearSystem: CyberneticsCombat.Store(s, body with { System = Worn(s.State, body.System, step.Value) }); CyberneticsCombat.Settle(s); break;
            case QuickhackStepKind.EndSustained:
                foreach (var active in body.Active ?? []) CyberneticsCombat.Finish(s, CyberneticsRules.Body(s.State, target)!, active, e.Round, false); break;
            case QuickhackStepKind.HostDamage: Hurt(s, target, step.Value, hack.Name, actor); break;
            case QuickhackStepKind.Incapacitate: CyberneticsCombat.Stun(s, target, hack.Name, Through(e, target, step.Rounds) - e.Round + 1); break;
            case QuickhackStepKind.Narrative: case QuickhackStepKind.Command: s.Event("quickhack_narrative", actor, target == actor ? null : target, hack.Description); break;
        }
    }
    private static CyberUnit Worn(CampaignState state, CyberUnit unit, decimal fraction) => unit with { Integrity = Math.Max(0, unit.Integrity - Numbers.Ceil(CyberneticsRules.IntegrityMaximum(state, unit) * fraction)) };
    // Dano tecnológico: fração do HP máximo, sem bloqueio nem crítico, ainda sujeito ao que o alvo mitiga por natureza.
    internal static void Hurt(CombatSession s, Guid target, decimal fraction, string source, Guid? actor = null)
    {
        var maximum = SheetRules.HpMaximum(s.Sheet(target)); var profile = s.Participant(target).Profile;
        var damage = CombatMath.Damage([new(DamageType.Other, Numbers.Floor(maximum * fraction), false)], profile.Traits ?? [], profile.Mitigations ?? [], maximum);
        if (!damage.IsSuccess) throw new InvalidOperationException(damage.Error);
        var before = s.Sheet(target).CurrentHp; CombatAttackResolution.ApplyDamage(s, target, damage.Value!, $"{s.CommandId:N}:tech:{target:N}:{s.Encounter.Events?.LastOrDefault()?.Sequence}", source: actor is { } id ? new(CharacterId: id) : null);
        s.Event("quickhack_damage", actor, target, source, new(0, s.CommandId, s.Time, "quickhack", Damage: damage.Value, Effective: Math.Max(0, (before ?? 0) - (s.Sheet(target).CurrentHp ?? 0))));
    }

    // ---- Resposta

    public static string[] Responses(CampaignState state, Encounter e, Guid target, Guid? attacked = null)
    {
        // Devolver ao emissor só serve a quem foi atacado; pelo aliado, só dá para barrar.
        var ally = (attacked ?? (e.Pending is { Kind: Window } open ? open.Plan.TargetId : null)) is { } victim && victim != target;
        if (CyberneticsRules.Body(state, target) is not { } body || e.Participants.FirstOrDefault(p => p.Profile.CharacterId == target) is null) return [];
        var p = CombatValidation.Participant(state, e, target);
        var host = CombatValidation.Living(CombatValidation.Sheet(state, target)) && !CombatValidation.Restricted(p, ActionRestriction.Reaction) && p.ReactionsUsed < p.ReactionLimit;
        return [.. (body.System.Quickhacks ?? []).Select(h => HostPrefix + h.Id).Where(_ => host).Concat((body.Mind?.Quickhacks ?? []).Select(h => MindPrefix + h.Id).Where(_ => !p.MindReacted))
            .Where(id => Known(state, body, id) is { } hack && (ally ? Has(hack, QuickhackStepKind.Counter) : Answers(hack)) && (Ready(state, e, target, id, false).IsSuccess || Ready(state, e, target, id, true).IsSuccess))];
    }
    public static Result<bool> ValidateResponse(CampaignState state, Encounter e, CombatChange c)
    {
        if (c.Defense != DefenseChoice.None || c.Destination is not null || c.AttackId is not null) return Fail("invalid_combat_defense");
        if (c.CyberId is null) return Yes;
        if (!Responses(state, e, c.ActorId!.Value).Contains(c.CyberId)) return Fail("cyber_unavailable");
        var ready = Ready(state, e, c.ActorId.Value, c.CyberId, c.CyberEnergy); return ready.IsSuccess ? Yes : Fail(ready.Error!);
    }
    public static void Respond(CombatSession s, PendingResolution pending, CombatChange c)
    {
        s.Require(ValidateResponse(s.State, s.Encounter, c)); var play = pending.Quickhack!; var actor = pending.Plan.ActorId; var target = pending.Plan.TargetId!.Value; var defender = pending.ReactorId;
        s.Encounter = s.Encounter with { Pending = null };
        // Quem deixa passar libera a vez do próximo que ainda pode defender o mesmo alvo.
        if (c.CyberId is not { } id) { Next(s, play with { Asked = [.. play.Asked ?? [], defender] }, actor); return; }
        if (!Answered(s, actor, defender, play, id, c.CyberEnergy)) Resolve(s, actor, target, play);
        Next(s, play with { Index = play.Index + 1, Asked = null }, actor);
    }
    // Devolver acontece uma vez: quem emitiu recebe o próprio efeito, sem nova janela e sem nova disputa.
    private static bool Answered(CombatSession s, Guid actor, Guid target, PendingQuickhack play, string id, bool energy)
    {
        var answer = Known(s.State, CyberneticsRules.Body(s.State, target)!, id)!; var mind = ByMind(id);
        s.SetParticipant(target, p => mind ? p with { MindReacted = true } : p with { ReactionsUsed = checked(p.ReactionsUsed + 1) });
        Commit(s, target, id, energy);
        var own = CyberneticsRules.Body(s.State, actor)!; var body = CyberneticsRules.Body(s.State, target)!; var start = s.Dice.Rolls.Count;
        var natural = s.Dice.Draw(20); var mine = natural + Bonus(s.State, s.Encounter, body, mind); var theirs = s.Dice.Draw(20) + Bonus(s.State, s.Encounter, own, play.ByMind); var success = mine > theirs;
        s.Event("quickhack_answered", target, actor, success ? $"{answer.Name} neutralizou a operação." : $"{answer.Name} não conteve a operação.", new(0, s.CommandId, s.Time, "quickhack", Rolls: s.Dice.Rolls.Skip(start).ToArray(), Natural: natural, AttackTotal: mine, Hit: success));
        if (!success) return false;
        var hack = Definition(s.State, play.Definition)!;
        if (Has(answer, QuickhackStepKind.Reflect) && !NeedsUnit(hack) && Target(s.State, s.Encounter, target, body, hack, actor, null).IsSuccess) Land(s, target, actor, hack, null, mine);
        return true;
    }

    // ---- Pulsos de implante e tempo

    private static Guid[] Around(CampaignState state, Encounter e, Guid actor, CyberModel model) => [.. e.Participants.Where(p => p.Profile.CharacterId != actor && CyberneticsRules.Body(state, p.Profile.CharacterId) is not null
        && CombatMath.Distance(p.Profile.Position, CombatValidation.Participant(e, actor).Profile.Position) <= (model.Activation!.Radius ?? 0)).Select(p => p.Profile.CharacterId)];
    public static Result<bool> ValidateArea(CampaignState state, Encounter e, Guid actor, CyberModel model) => Pinned(state, model.Activation) is null ? Fail("cyber_unavailable") : Around(state, e, actor, model).Length > 0 ? Yes : Fail("cyber_target_incompatible");
    // Atinge todo sistema no raio, aliado ou não, com um teste por alvo.
    public static void Area(CombatSession s, Guid actor, CyberModel model)
    {
        var hack = Pinned(s.State, model.Activation)!; var play = new PendingQuickhack(new(hack.Id, hack.Version), [], 0);
        foreach (var target in Around(s.State, s.Encounter, actor, model)) Resolve(s, actor, target, play);
    }
    public static void BeginTurn(CombatSession s, Guid actor)
    {
        s.SetParticipant(actor, p => p.MindActed ? p with { MindActed = false } : p);
        var body = CyberneticsRules.Body(s.State, actor)!;
        foreach (var group in (body.Effects ?? []).Where(x => x.WillDifficulty is not null && CyberneticsRules.Now(x, s.Encounter)).GroupBy(x => x.QuickhackId).ToArray())
        {
            var start = s.Dice.Rolls.Count; var natural = s.Dice.Draw(20); var free = natural + CombatMath.Mod(s.Sheet(actor), AttributeKind.Will) >= group.First().WillDifficulty;
            s.Event("quickhack_will", actor, message: free ? $"{group.First().Name}: a vontade encerrou o efeito." : $"{group.First().Name}: o efeito continua.", details: new(0, s.CommandId, s.Time, "quickhack", Rolls: s.Dice.Rolls.Skip(start).ToArray(), Natural: natural, Hit: !free));
            // Encerrado agora, mas lembrado como recém-vencido para não ser reaplicado em seguida.
            if (free) CyberneticsCombat.Store(s, CyberneticsRules.Body(s.State, actor)! is var now ? now with { Effects = now.Effects!.Select(x => x.QuickhackId == group.Key ? x with { ThroughRound = s.Encounter.Round - 1, WillDifficulty = null } : x).ToArray() } : body);
        }
    }

    // ---- Leitura e sorteio

    public static CyberOption[] Options(CampaignState state, Encounter? e, CyberBody body, bool reaction)
    {
        var sheet = CombatValidation.Sheet(state, body.CharacterId); var readings = CyberneticsRules.Read(state, body, e);
        IEnumerable<CyberOption> From(DefinitionPin[]? pins, string prefix) => (pins ?? []).Select(p => (Pin: p, Hack: Definition(state, p))).Where(x => x.Hack is not null && (reaction || !Answers(x.Hack!) || e is null) && (!reaction || Answers(x.Hack!)))
            .Select(x =>
            {
                var hack = x.Hack!; var mind = prefix == MindPrefix; var id = prefix + hack.Id;
                var charge = mind ? hack.Charge : CyberneticsRules.Cost(state, sheet, readings, hack.Charge, CyberPropertyKind.QuickhackCost); var wait = CyberneticsRules.Waiting(body, id, e);
                return new CyberOption(id, hack.Name, mind ? "mind" : body.System.Id, hack.Cost, charge, mind ? 0 : CyberneticsRules.EnergyCost(state, charge), hack.Steps.Max(t => t.Rounds), hack.Description,
                    e is not null && (Ready(state, e, body.CharacterId, id, false).IsSuccess || Ready(state, e, body.CharacterId, id, true).IsSuccess), wait, NeedsTarget: hack.Offensive, NeedsUnit: NeedsUnit(hack), ByMind: mind, Reach: Reach(hack) is > 1 and var reach ? reach : null, NeedsInner: NeedsInner(hack));
            });
        return [.. From(body.System.Quickhacks, HostPrefix), .. From(body.Mind?.Quickhacks, MindPrefix)];
    }
    public static bool Fills(CampaignState state, QuickhackSlots slots, DefinitionPin[] pins)
    {
        var hacks = pins.Select(p => p is null ? null : Definition(state, p)).ToArray();
        return hacks.All(h => h is { Verified: true }) && pins.DistinctBy(p => p.Id).Count() == pins.Length
            && hacks.Count(h => h!.Tier == 2) == slots.Rare && hacks.Count(h => h!.Tier == 3) == slots.Epic && hacks.Count(h => h!.Tier == 4) == slots.Legendary;
    }
    // Sorteio sem reposição por raridade, preso à semente. Acervo que não alcança a quantidade é recusado, nunca completado com o que não serve.
    // Sem perfil, todas as operações da raridade têm a mesma chance. Com perfil, as garantidas entram primeiro e o resto sai pelo peso.
    public static Result<DefinitionPin[]> Draw(CyberCatalog catalog, QuickhackSlots slots, string seed, Func<QuickhackModel, bool> eligible, QuickhackLibrary? library = null)
    {
        static byte[] Hash(string text) => System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text));
        static DefinitionPin Pin(QuickhackModel h) => new(h.Id, h.Version);
        static Result<DefinitionPin[]> Short() => Result<DefinitionPin[]>.Fail("cyber_quickhack_pool_short");
        var pool = (catalog.Quickhacks ?? []).Where(h => h.Verified && eligible(h)).GroupBy(h => h.Id).Select(g => g.Last()).ToArray(); var picked = new List<DefinitionPin>();
        if ((library?.Guaranteed ?? []).Any(id => pool.All(h => h.Id != id))) return Short();
        foreach (var (tier, count) in new[] { (2, slots.Rare), (3, slots.Epic), (4, slots.Legendary) })
        {
            var options = pool.Where(h => h.Tier == tier).ToArray();
            if (library is null)
            {
                if (options.Length < count) return Short();
                picked.AddRange(options.OrderBy(h => Convert.ToHexString(Hash($"{seed}|{h.Id}")), StringComparer.Ordinal).Take(count).Select(Pin));
                continue;
            }
            var certain = options.Where(h => (library.Guaranteed ?? []).Contains(h.Id)).ToArray(); if (certain.Length > count) return Short();
            picked.AddRange(certain.Select(Pin));
            var open = options.Except(certain).Select(h => (Hack: h, Weight: (library.Weights ?? []).FirstOrDefault(w => w.Id == h.Id)?.Weight ?? 1)).Where(x => x.Weight > 0).OrderBy(x => x.Hack.Id, StringComparer.Ordinal).ToList();
            for (var draw = certain.Length; draw < count; draw++)
            {
                if (open.Count == 0) return Short();
                var ticket = (long)(System.Buffers.Binary.BinaryPrimitives.ReadUInt64BigEndian(Hash($"{seed}|{tier}|{draw}")) % (ulong)open.Sum(x => (long)x.Weight)); var at = 0;
                while (ticket >= open[at].Weight) ticket -= open[at++].Weight;
                picked.Add(Pin(open[at].Hack)); open.RemoveAt(at);
            }
        }
        return Result<DefinitionPin[]>.Success(picked.ToArray());
    }
    // O perfil do fabricante, quando o modelo tem um; senão o geral do modelo.
    public static QuickhackLibrary? Library(CyberModel model, string? manufacturer) => (model.Libraries ?? []).FirstOrDefault(l => l.Manufacturer is not null && l.Manufacturer == manufacturer)
        ?? (model.Libraries ?? []).FirstOrDefault(l => l.Manufacturer is null);
}
