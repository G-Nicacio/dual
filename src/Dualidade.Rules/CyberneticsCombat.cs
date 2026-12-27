using Dualidade.Domain;

namespace Dualidade.Rules;

// O que a cibernética acrescenta a um golpe. Só alcança dano e ataque físico convencional.
public sealed record CyberStrike(decimal Accuracy = 0, int Margin = 0, decimal AimedFactor = 1, bool Guaranteed = false, decimal Damage = 1, decimal CriticalDamage = 1);

// Cibernética dentro do encontro: ativar, sustentar por rodada global, encerrar e somar ao que o combate já resolve.
public static class CyberneticsCombat
{
    public const string UnitPrefix = "unit:";
    public const string AttackPrefix = "cyber:";
    private const string Collapse = "cyber-collapse";
    private static readonly CyberPropertyKind[] Instant = [CyberPropertyKind.HealFraction, CyberPropertyKind.LeapMultiplier];
    private static Result<bool> Fail(string error) => Result<bool>.Fail(error);
    private static readonly Result<bool> Yes = Result<bool>.Success(true);

    internal static CyberneticsRules.Reading[] Read(CampaignState state, Encounter e, Guid id, string? strikeUnit = null) =>
        CyberneticsRules.Body(state, id) is { } body ? CyberneticsRules.Read(state, body, e, strikeUnit) : [];
    internal static CyberUnit? Unit(CyberBody body, string? id) => CyberneticsRules.Units(body).FirstOrDefault(u => UnitPrefix + u.Id == id);
    internal static CyberPropertyKind? Specific(CyberModel model) => model.Kind == CyberKind.Implant ? CyberPropertyKind.ImplantCost : null;

    // ---- Ativação

    // Tudo que não depende de quem tem a vez: funciona, já recarregou, não está ligado e dá para pagar.
    internal static Result<(CyberBody Body, CyberUnit Unit, CyberModel Model, decimal Charge)> Ready(CampaignState state, Encounter e, Guid actor, string? id, bool energy)
    {
        static Result<(CyberBody, CyberUnit, CyberModel, decimal)> No(string error) => Result<(CyberBody, CyberUnit, CyberModel, decimal)>.Fail(error);
        if (CyberneticsRules.Body(state, actor) is not { } body || Unit(body, id) is not { } unit) return No("cyber_unavailable");
        var model = CyberneticsRules.Model(state, unit); var sheet = CombatValidation.Sheet(state, actor);
        if (model.Activation is not { } activation || !CyberneticsRules.UnitWorks(state, body, unit, e)) return No("cyber_unavailable");
        var readings = CyberneticsRules.Read(state, body, e);
        if (model.Kind == CyberKind.Implant && readings.Any(r => r.Property.Kind == CyberPropertyKind.ImplantActivationBlocked)) return No("cyber_activation_blocked");
        if ((body.Active ?? []).Any(a => a.UnitId == unit.Id)) return No("cyber_already_active");
        if (CyberneticsRules.Waiting(body, unit.Id, e) is not null) return No("cyber_cooling_down");
        var charge = CyberneticsRules.Cost(state, sheet, readings, activation.Charge, Specific(model));
        var paid = CyberneticsRules.Pay(state, sheet, body, charge, energy);
        return paid.IsSuccess ? Result<(CyberBody, CyberUnit, CyberModel, decimal)>.Success((body, unit, model, charge)) : No(paid.Error!);
    }
    private static Result<bool> Choice(CyberModel model, AttributeKind? choice) => (model.Activation!.Choices is { } c ? choice is { } picked && c.Contains(picked) : choice is null) ? Yes : Fail("cyber_choice_required");

    public static Result<bool> Validate(CampaignState state, Encounter e, CombatChange c)
    {
        var actor = c.ActorId!.Value;
        if (c.Action == CombatAction.EndCyber)
            return CyberneticsRules.Body(state, actor) is { } own && Unit(own, c.CyberId) is { } on && (own.Active ?? []).Any(a => a.UnitId == on.Id) ? Yes : Fail("cyber_not_active");
        if (Quickhacks.Handles(c.CyberId)) return Quickhacks.Validate(state, e, c);
        var ready = Ready(state, e, actor, c.CyberId, c.CyberEnergy); if (!ready.IsSuccess) return Fail(ready.Error!);
        var model = ready.Value.Model; var turn = e.Turn!; var participant = CombatValidation.Participant(state, e, actor);
        var choice = Choice(model, c.CyberAttribute); if (!choice.IsSuccess) return choice;
        if (model.Activation!.QuickhackId is not null) { var area = Quickhacks.ValidateArea(state, e, actor, model); if (!area.IsSuccess) return area; }
        if (model.Properties.Any(p => p.Kind == CyberPropertyKind.HealFraction) && CombatValidation.Sheet(state, actor) is var hurt && hurt.CurrentHp >= SheetRules.HpMaximum(hurt)) return Fail("cyber_nothing_to_heal");
        return model.Activation.Cost switch
        {
            CyberCost.Bonus or CyberCost.BonusOrReaction => CombatValidation.Cost(turn, participant, CombatCost.Bonus, false),
            // Uma arma embutida gasta a principal no próprio ataque, não aqui.
            CyberCost.Main when model.Weapon is null => CombatValidation.Cost(turn, participant, CombatCost.Main, false),
            CyberCost.Movement => turn.MovementSpent == 0 && CombatMovement.Remaining(state, e) > 0 && !CombatValidation.Restricted(participant, ActionRestriction.Movement) ? Yes : Fail("insufficient_movement"),
            CyberCost.Free => Yes,
            _ => Fail("cyber_unavailable")
        };
    }
    public static void Activate(CombatSession s, CombatChange c)
    {
        s.Require(Validate(s.State, s.Encounter, c)); var actor = c.ActorId!.Value;
        if (Quickhacks.Handles(c.CyberId)) { Quickhacks.Execute(s, c); return; }
        var model = Ready(s.State, s.Encounter, actor, c.CyberId, c.CyberEnergy).Value.Model;
        s.Spend(model.Activation!.Cost switch { CyberCost.Bonus or CyberCost.BonusOrReaction => CombatCost.Bonus, CyberCost.Main => CombatCost.Main, _ => CombatCost.Free });
        Start(s, actor, c.CyberId!, c.CyberEnergy, c.CyberAttribute, c.ParcelIds);
    }
    // Cobra e liga. Quem chama já gastou a ação, a reação ou o golpe.
    private static void Start(CombatSession s, Guid actor, string id, bool energy, AttributeKind? choice, string[]? parcels)
    {
        var ready = Ready(s.State, s.Encounter, actor, id, energy); if (!ready.IsSuccess) throw new InvalidOperationException(ready.Error);
        var (body, unit, model, charge) = ready.Value; var e = s.Encounter; var activation = model.Activation!;
        var paid = CyberneticsRules.Pay(s.State, s.Sheet(actor), body, charge, energy).Value; s.SetSheet(actor, paid.Sheet); body = paid.Body;
        var budget = Budget(s.State, e, actor);
        if (unit.Id != body.System.Id && (body.Active ?? []).Any(a => a.UnitId == body.System.Id) && CyberneticsRules.Sum(Read(s.State, e, actor), CyberPropertyKind.ImplantUseWear) is > 0 and var strain)
            body = Strained(s.State, body, u => u.Id == unit.Id, CyberneticsRules.IntegrityMaximum(s.State, unit) * strain);
        if (activation.Rounds > 0)
            body = body with { Active = [.. body.Active ?? [], new(unit.Id, e.Id, e.Round, e.Round, checked(e.Round + activation.Rounds - 1), energy, choice)] };
        else
        {
            var last = e.Round; var lasting = model.Properties.Where(p => p.Phase == CyberPhase.Active && !Instant.Contains(p.Kind) && activation.Cost != CyberCost.Strike).ToArray();
            body = body with { Cooldowns = CyberneticsRules.Cool(body, unit.Id, e, last + activation.Cooldown + 1) };
            if (lasting.Length > 0) body = body with { Effects = [.. body.Effects ?? [], .. lasting.Select((p, i) => new CyberEffect($"now:{unit.Id}:{e.Round}:{i}", model.Name, e.Id, e.Round, e.Round, p, unit.Id))] };
        }
        Store(s, body);
        // Ampliar o orçamento soma o que faltava; o que já foi gasto continua gasto.
        Grant(s, actor, budget);
        s.Event("cyber_activated", actor, message: $"{model.Name}: {Number(charge)} de carga{(energy ? ", pagos em Energy" : "")}.");
        if (activation.Rounds > 0) return;
        foreach (var p in model.Properties.Where(p => p.Phase == CyberPhase.Active))
            if (p.Kind == CyberPropertyKind.LeapMultiplier && s.Encounter.Turn is { } turn)
                s.Encounter = s.Encounter with { Turn = turn with { PerkMovement = turn.PerkMovement + CombatMovement.Maximum(s.State, s.Encounter, actor) * (p.Value - 1) } };
            else if (p.Kind == CyberPropertyKind.HealFraction)
            {
                s.ApplyResource(actor, new(ResourceAction.Health, Health: new(HealthAction.Heal, Numbers.Floor(SheetRules.HpMaximum(s.Sheet(actor)) * p.Value), ParcelIds: parcels), Reason: model.Name));
                s.SetSheet(actor, VitalJournal.Credit(s.Sheet(actor), s.CommandId.ToString("N"), VitalCause.Healing, actor));
            }
        if (activation.QuickhackId is not null) Quickhacks.Area(s, actor, model);
    }
    public static void End(CombatSession s, CombatChange c)
    {
        s.Require(Validate(s.State, s.Encounter, c)); var actor = c.ActorId!.Value; var body = CyberneticsRules.Body(s.State, actor)!; var unit = Unit(body, c.CyberId)!;
        Finish(s, body, body.Active!.First(a => a.UnitId == unit.Id), s.Encounter.Round, false);
    }
    internal static void Finish(CombatSession s, CyberBody body, CyberActive active, int lastRound, bool full, bool settle = true)
    {
        var budget = Budget(s.State, s.Encounter, body.CharacterId); var name = CyberneticsRules.Model(s.State, CyberneticsRules.Units(body).First(u => u.Id == active.UnitId)).Name;
        Store(s, CyberneticsRules.End(s.State, body, active, s.Encounter, lastRound, full), settle);
        Grant(s, body.CharacterId, budget);
        if (full && CyberneticsRules.Defects(s.State, CyberneticsRules.Units(body).First(u => u.Id == active.UnitId), CyberPropertyKind.Overheat) is > 0 and var heat) Quickhacks.Hurt(s, body.CharacterId, heat, "Superaquecimento");
        s.Event("cyber_ended", body.CharacterId, message: full ? $"{name}: duração máxima atingida." : $"{name}: encerrado.");
        if (Read(s.State, s.Encounter, body.CharacterId).Any(r => r.Property is { Kind: CyberPropertyKind.Incapacitated })) Stun(s, body.CharacterId, name, 1);
    }
    private static CyberBody Strained(CampaignState state, CyberBody body, Func<CyberUnit, bool> which, decimal amount) =>
        body with { Implants = [.. (body.Implants ?? []).Select(u => which(u) ? u with { Integrity = Math.Max(0, u.Integrity - Numbers.Ceil(amount)) } : u)] };
    // Só com o defeito: o que segura o golpe gasta como a armadura gasta, na proporção que o catálogo escreveu.
    public static void WearDefenders(CombatSession s, Guid target, decimal armorWear)
    {
        if (CyberneticsRules.Body(s.State, target) is not { } body || CyberneticsRules.Sum(Read(s.State, s.Encounter, target), CyberPropertyKind.DefensiveImplantWear) is not (> 0 and var share)) return;
        bool Holds(CyberUnit u) => u.Integrity > 0 && CyberneticsRules.Model(s.State, u).Properties.Any(p => p.Kind == CyberPropertyKind.PhysicalReduction && (p.Phase == CyberPhase.Passive || p.Phase == CyberPhase.Active && (body.Active ?? []).Any(a => a.UnitId == u.Id)));
        Store(s, Strained(s.State, body, Holds, armorWear * share)); Settle(s);
    }
    internal static void Stun(CombatSession s, Guid target, string source, int rounds) => s.AddCondition(target, new($"{Collapse}:{s.CommandId:N}:{target:N}", Collapse, source, Remaining: rounds, Unit: TickUnit.GlobalRound,
        Restrictions: ActionRestriction.Main | ActionRestriction.Bonus | ActionRestriction.Movement | ActionRestriction.Reaction, KnownToController: true, Nature: ConditionNature.Neurological));
    internal static void Store(CombatSession s, CyberBody body, bool settle = true)
    {
        s.State = CyberneticsRules.Store(s.State, body); if (!settle) return;
        var sheet = s.Sheet(body.CharacterId); var next = CyberneticsRules.Attributes(s.State, body, sheet, s.Encounter);
        if (!ReferenceEquals(sheet, next)) s.SetSheet(body.CharacterId, AttributeBonusRules.Vitality(sheet, next));
    }

    // ---- Orçamento de ações

    private readonly record struct ActionBudget(int Main, int Bonus, int Movement, int Reactions);
    private static ActionBudget Budget(CampaignState state, Encounter e, Guid id)
    {
        var r = Read(state, e, id); int Take(CyberPropertyKind kind) => (int)CyberneticsRules.Sum(r, kind);
        return r.Length == 0 ? default : new(Take(CyberPropertyKind.MainActions), Take(CyberPropertyKind.BonusActions), Take(CyberPropertyKind.MovementActions), Take(CyberPropertyKind.Reactions));
    }
    private static void Grant(CombatSession s, Guid actor, ActionBudget before)
    {
        var now = Budget(s.State, s.Encounter, actor); if (now == before) return;
        s.SetParticipant(actor, p => p with { ExtraReactions = now.Reactions });
        if (s.Encounter.Turn is not { Extra: false } turn || turn.CharacterId != actor) return;
        s.Encounter = s.Encounter with
        {
            Turn = turn with
            {
                ExtraMain = Math.Max(0, turn.ExtraMain + now.Main - before.Main),
                ExtraBonus = Math.Max(0, turn.ExtraBonus + now.Bonus - before.Bonus),
                ExtraMoves = Math.Max(0, turn.ExtraMoves + now.Movement - before.Movement)
            }
        };
    }
    // Só o turno normal recebe ações a mais: turno extra não é outra rodada.
    public static void BeginNormalTurn(CombatSession s, Guid actor)
    {
        if (CyberneticsRules.Body(s.State, actor) is null) return;
        Quickhacks.BeginTurn(s, actor);
        var b = Budget(s.State, s.Encounter, actor);
        s.Encounter = s.Encounter with { Turn = s.Encounter.Turn! with { ExtraMain = Math.Max(0, b.Main), ExtraBonus = Math.Max(0, b.Bonus), ExtraMoves = Math.Max(0, b.Movement) } };
    }
    public static void EndNormalTurn(CombatSession s, Guid actor)
    {
        if (CyberneticsRules.Body(s.State, actor) is not { } body || (body.Active ?? []).Length > 0 || !CyberneticsRules.SystemWorks(s.State, body, s.Encounter)) return;
        var gain = CyberneticsRules.Sum(Read(s.State, s.Encounter, actor), CyberPropertyKind.ChargePerTurn);
        if (gain > 0) Store(s, body with { Charge = Math.Max(body.Charge, Math.Min(CyberneticsRules.ChargeMaximum(s.State, body), body.Charge + gain)) });
    }
    // O que os implantes perdem na mesma virada em que a Trwanie acaba entra no teto antes da dívida. Só o teto: carga, recarga e Energy seguem para RoundStarted.
    internal static CampaignState BeforeRound(CampaignState state, Encounter e, Guid id)
    {
        if (CyberneticsRules.Body(state, id) is not { } body) return state;
        var sheet = CombatValidation.Sheet(state, id); var paying = sheet; var next = e with { Round = checked(e.Round + 1) }; body = CyberneticsRules.Clean(state, body, sheet, next);
        foreach (var active in body.Active ?? [])
        {
            var model = CyberneticsRules.Model(state, CyberneticsRules.Units(body).First(u => u.Id == active.UnitId)); var full = next.Round > active.LastRound;
            var current = CyberneticsRules.Store(state, body);
            var paid = full ? default : CyberneticsRules.Pay(current, paying, body, CyberneticsRules.Cost(current, paying, CyberneticsRules.Read(current, body, next), model.Activation!.Maintenance, Specific(model)), active.PayWithEnergy);
            if (paid is { IsSuccess: true }) (paying, body) = paid.Value; else body = CyberneticsRules.End(current, body, active, next, e.Round, full);
        }
        var changed = CyberneticsRules.Attributes(CyberneticsRules.Store(state, body), body, sheet, next);
        return ReferenceEquals(sheet, changed) ? state : state with { Characters = [.. state.Characters.Select(c => c.Id == id ? c with { Sheet = AttributeBonusRules.Vitality(sheet, changed) } : c)] };
    }
    // Manutenção no começo da rodada global, antes de qualquer ação extra. Sem pagamento inteiro, a capacidade termina.
    public static void RoundStarted(CombatSession s)
    {
        foreach (var id in s.Encounter.Participants.Select(p => p.Profile.CharacterId).ToArray())
        {
            if (CyberneticsRules.Body(s.State, id) is not { } body) continue;
            var budget = Budget(s.State, s.Encounter with { Round = s.Encounter.Round - 1 }, id);
            // Atributo e HP fecham uma vez, com tudo que acabou e tudo que foi pago: um passo no meio cobraria a mesma perda duas vezes.
            Store(s, CyberneticsRules.Clean(s.State, body, s.Sheet(id), s.Encounter), false);
            foreach (var unit in (body.Active ?? []).Select(a => a.UnitId).ToArray())
            {
                body = CyberneticsRules.Body(s.State, id)!;
                if ((body.Active ?? []).FirstOrDefault(a => a.UnitId == unit) is not { } active || active.ThroughRound >= s.Encounter.Round) continue;
                if (s.Encounter.Round > active.LastRound) { Finish(s, body, active, s.Encounter.Round - 1, true, false); continue; }
                var model = CyberneticsRules.Model(s.State, CyberneticsRules.Units(body).First(u => u.Id == unit)); var sheet = s.Sheet(id);
                var charge = CyberneticsRules.Cost(s.State, sheet, CyberneticsRules.Read(s.State, body, s.Encounter), model.Activation!.Maintenance, Specific(model));
                var paid = CyberneticsRules.Pay(s.State, sheet, body, charge, active.PayWithEnergy);
                if (!paid.IsSuccess) { Finish(s, body, active, s.Encounter.Round - 1, false, false); continue; }
                s.SetSheet(id, paid.Value.Sheet);
                Store(s, paid.Value.Body with { Active = paid.Value.Body.Active!.Select(a => a.UnitId == unit ? a with { ThroughRound = s.Encounter.Round } : a).ToArray() }, false);
                s.Event("cyber_sustained", id, message: $"{model.Name}: manutenção de {Number(charge)}{(active.PayWithEnergy ? " em Energy" : " de carga")}.");
            }
            Store(s, CyberneticsRules.Body(s.State, id)!); Grant(s, id, budget);
        }
    }
    // Depois de qualquer comando do encontro: quem caiu ou perdeu o sistema não sustenta nada.
    public static void Settle(CombatSession s)
    {
        if (s.State.Cybernetics?.Bodies is not { Length: > 0 }) return;
        foreach (var id in s.Encounter.Participants.Select(p => p.Profile.CharacterId).ToArray())
        {
            if (CyberneticsRules.Body(s.State, id) is not { } body) continue;
            foreach (var active in body.Active ?? [])
                if (!CombatValidation.Living(s.Sheet(id)) || !CyberneticsRules.UnitWorks(s.State, CyberneticsRules.Body(s.State, id)!, CyberneticsRules.Units(body).First(u => u.Id == active.UnitId), s.Encounter))
                    Finish(s, CyberneticsRules.Body(s.State, id)!, active, s.Encounter.Round, false);
            Store(s, CyberneticsRules.Body(s.State, id)!);
            var extra = Budget(s.State, s.Encounter, id).Reactions;
            if (s.Participant(id).ExtraReactions != extra) s.SetParticipant(id, p => p with { ExtraReactions = extra });
        }
    }

    // ---- Ataque

    private static bool Physical(CombatAttack attack) => attack.Type == DamageType.Physical && attack.Strahl is null;
    // Reforço de golpe vale para o corpo desarmado, que é onde o implante está.
    public static Result<bool> ValidateStrike(CampaignState state, Encounter e, ActionPlan plan, CombatAttack attack)
    {
        if (attack.ImplantId is { } implant)
        {
            if (CyberneticsRules.Body(state, plan.ActorId) is not { } body || (body.Implants ?? []).FirstOrDefault(u => u.Id == implant) is not { } unit || !CyberneticsRules.UnitWorks(state, body, unit, e)) return Fail("cyber_unavailable");
            if (CyberneticsRules.Model(state, unit).Activation is not null)
            { var ready = Ready(state, e, plan.ActorId, UnitPrefix + implant, plan.CyberEnergy); if (!ready.IsSuccess) return Fail(ready.Error!); }
        }
        if (plan.CyberId is null) return plan.CyberEnergy && attack.ImplantId is null ? Fail("invalid_combat_command") : Yes;
        if (attack.WeaponId is not null || attack.ImplantId is not null || !Physical(attack) || attack.MasteryId != "martial-arts") return Fail("cyber_strike_incompatible");
        var strike = Ready(state, e, plan.ActorId, plan.CyberId, plan.CyberEnergy); if (!strike.IsSuccess) return Fail(strike.Error!);
        return strike.Value.Model.Activation!.Cost == CyberCost.Strike ? Yes : Fail("cyber_strike_incompatible");
    }
    // Pago na tentativa, antes da rolagem: errar não devolve.
    public static void PayStrike(CombatSession s, ActionPlan plan, CombatAttack attack)
    {
        if (attack.ImplantId is { } implant && CyberneticsRules.Body(s.State, plan.ActorId) is { } body && Unit(body, UnitPrefix + implant) is { } unit && CyberneticsRules.Model(s.State, unit).Activation is not null)
            Start(s, plan.ActorId, UnitPrefix + implant, plan.CyberEnergy, null, null);
        if (plan.CyberId is { } id) Start(s, plan.ActorId, id, plan.CyberEnergy, null, null);
    }
    public static CyberStrike Strike(CombatSession s, ActionPlan plan, CombatAttack attack)
    {
        if (!Physical(attack)) return new();
        var r = Read(s.State, s.Encounter, plan.ActorId, plan.CyberId?[UnitPrefix.Length..]); if (r.Length == 0) return new();
        return new(CyberneticsRules.Sum(r, CyberPropertyKind.Accuracy), (int)CyberneticsRules.Sum(r, CyberPropertyKind.CriticalMargin),
            r.Where(x => x.Property.Kind == CyberPropertyKind.AimedRelief).Aggregate(1m, (total, x) => total * (1 - Math.Min(1, x.Value))),
            r.Any(x => x.Property.Kind == CyberPropertyKind.GuaranteedCritical), CyberneticsRules.Product(r, CyberPropertyKind.PhysicalDamage), CyberneticsRules.Product(r, CyberPropertyKind.CriticalDamage));
    }
    // Cada fonte corta o que sobrou das defesas. Só a parcela física direta; o resto do golpe passa inteiro.
    public static MitigationPolicy[] Residual(CampaignState state, Encounter e, Guid target) => [.. Read(state, e, target).Where(r => r.Property.Kind == CyberPropertyKind.PhysicalReduction)
        .Select((r, i) => r.Property.Form is { } form ? new MitigationPolicy($"cyber:{i}", r.Source, Type: DamageType.Physical, ByForm: [new(Math.Min(1, r.Value), form)])
            : new MitigationPolicy($"cyber:{i}", r.Source, Math.Min(1, r.Value), DamageType.Physical))];
    public static decimal WeaponWear(CombatSession s, Guid actor) => CyberneticsRules.Product(Read(s.State, s.Encounter, actor), CyberPropertyKind.WeaponWear);
    public static decimal Defense(CampaignState state, Encounter e, Guid target) => CyberneticsRules.Sum(Read(state, e, target), CyberPropertyKind.DefenseBonus);
    public static decimal Movement(CampaignState state, Encounter e, Guid actor)
    {
        var r = Read(state, e, actor); if (r.Length == 0) return 1;
        return Math.Max(0, 1 + CyberneticsRules.Sum(r, CyberPropertyKind.MovementFraction)) * r.Where(x => x.Property.Kind == CyberPropertyKind.MovementMultiplier).Aggregate(1m, (total, x) => total * x.Value);
    }
    public static decimal Carry(CampaignState state, Guid character) => CyberneticsRules.Body(state, character) is { } body
        ? 1 + CyberneticsRules.Sum(CyberneticsRules.Read(state, body, CyberneticsRules.Fight(state, character)), CyberPropertyKind.CarryFraction) : 1;
    public static decimal ForcedMovement(CombatSession s, Guid target) =>
        Read(s.State, s.Encounter, target).Where(r => r.Property.Kind == CyberPropertyKind.ForcedMovementReduction).Aggregate(1m, (total, r) => total * (1 - Math.Min(1, r.Value)));

    // ---- Resposta

    public static Result<bool> ValidateResponse(CampaignState state, Encounter e, CombatChange c)
    {
        if (c.CyberId is null) return c.CyberEnergy ? Fail("invalid_combat_command") : Yes;
        var actor = c.ActorId!.Value; var p = CombatValidation.Participant(state, e, actor);
        // A ativação é uma reação e a defesa é outra: só faz as duas quem tem as duas.
        if (CombatValidation.Restricted(p, ActionRestriction.Reaction) || p.ReactionLimit - p.ReactionsUsed < (c.Defense == DefenseChoice.None || e.Pending!.Kind == "maneuver" ? 1 : 2)) return Fail("combat_reaction_unavailable");
        var ready = Ready(state, e, actor, c.CyberId, c.CyberEnergy); if (!ready.IsSuccess) return Fail(ready.Error!);
        return ready.Value.Model.Activation!.Cost is CyberCost.Reaction or CyberCost.BonusOrReaction && ready.Value.Model.Properties.Any(x => x.Phase == CyberPhase.Active
            && (e.Pending!.Kind == "attack" ? x.Kind == CyberPropertyKind.PhysicalReduction : e.Pending.Kind == "maneuver" && x.Kind == CyberPropertyKind.ForcedMovementReduction)) ? Yes : Fail("cyber_unavailable");
    }
    public static void Respond(CombatSession s, CombatChange c)
    {
        if (c.CyberId is null) return;
        s.Require(ValidateResponse(s.State, s.Encounter, c));
        s.SetParticipant(c.ActorId!.Value, p => p with { ReactionsUsed = checked(p.ReactionsUsed + 1) });
        Start(s, c.ActorId.Value, c.CyberId, c.CyberEnergy, null, null);
    }

    // Ativações do corpo e operações, com o motivo de ainda não estarem prontas. Na janela de resposta, só o que responde a ela.
    public static CyberOption[] Options(CampaignState state, Encounter? e, CyberBody body, bool reaction = false)
    {
        var sheet = CombatValidation.Sheet(state, body.CharacterId); var readings = CyberneticsRules.Read(state, body, e);
        var units = CyberneticsRules.Units(body).Select(u => (Unit: u, Model: CyberneticsRules.Model(state, u))).Where(x => x.Model.Activation is not null && x.Model.Weapon is null).Select(x =>
        {
            var a = x.Model.Activation!; var id = UnitPrefix + x.Unit.Id; var charge = CyberneticsRules.Cost(state, sheet, readings, a.Charge, Specific(x.Model));
            return new CyberOption(id, x.Model.Name, x.Unit.Id, a.Cost, charge, CyberneticsRules.EnergyCost(state, charge), a.Rounds, string.Join("; ", x.Model.Properties.Where(p => p.Phase == CyberPhase.Active).Select(CyberneticsEngine.Describe)),
                e is not null && (Ready(state, e, body.CharacterId, id, false).IsSuccess || Ready(state, e, body.CharacterId, id, true).IsSuccess), CyberneticsRules.Waiting(body, x.Unit.Id, e),
                (body.Active ?? []).Any(on => on.UnitId == x.Unit.Id), a.Choices);
        });
        return [.. units, .. Quickhacks.Options(state, e, body, reaction)];
    }
    public static (CombatCost? Cost, decimal Energy) Quote(CampaignState state, Encounter e, CombatChange c)
    {
        var option = Options(state, e, CyberneticsRules.Body(state, c.ActorId!.Value)!).Single(o => o.Id == c.CyberId);
        // A ação da mente e o movimento não saem do orçamento de ações do corpo.
        return (option.ByMind ? null : option.Cost switch { CyberCost.Main => CombatCost.Main, CyberCost.Bonus or CyberCost.BonusOrReaction => CombatCost.Bonus, CyberCost.Free => CombatCost.Free, _ => null }, c.CyberEnergy ? option.Energy : 0);
    }
    public static string Preview(CampaignState state, Encounter e, CombatChange c)
    {
        var body = CyberneticsRules.Body(state, c.ActorId!.Value)!;
        if (c.Action == CombatAction.EndCyber) return "Encerrar agora não devolve carga, e a recarga começa a contar.";
        var option = Options(state, e, body).Single(o => o.Id == c.CyberId);
        return $"{option.Name}: {(c.CyberEnergy ? $"{Number(option.Energy)} de Energy" : $"{Number(option.Charge)} de carga")}{(option.ByMind ? ", ação digital da mente" : "")}. {option.Effect}{(option.NeedsTarget ? " O custo sai na tentativa, mesmo que a proteção barre." : "")}";
    }
    public static CyberOption[] Responses(CampaignState state, Encounter e, Guid reactor)
    {
        if (e.Pending is not { } pending || CyberneticsRules.Body(state, reactor) is not { } body) return [];
        return [.. Options(state, e, body, pending.Kind == Quickhacks.Window).Where(o => o.Ready && (pending.Kind == Quickhacks.Window ? Quickhacks.Handles(o.Id) && Quickhacks.Responses(state, e, reactor).Contains(o.Id)
            : new[] { false, true }.Any(energy => ValidateResponse(state, e, new(CombatAction.React, ActorId: reactor, CyberId: o.Id, CyberEnergy: energy)).IsSuccess)))];
    }

    // ---- Armas embutidas

    // A arma vem do implante instalado, nunca do pedido. Usa a família convencional e os dados da maestria como qualquer outra.
    public static CombatAttack[] Weapons(CampaignState state, SheetState sheet, Guid character, CombatAttack[] own)
    {
        if (CyberneticsRules.Body(state, character) is not { } body) return [];
        var attacks = new List<CombatAttack>();
        foreach (var unit in body.Implants ?? [])
        {
            var model = CyberneticsRules.Model(state, unit); if (unit.Integrity <= 0) continue;
            if (model.Unarmed is { } claw) attacks.AddRange(Claws(unit, model, claw, own));
            if (model.Weapon is not { } w) continue;
            var rank = CombatMath.Mastery(sheet, w.Family);
            var stack = w.AmmunitionType is null ? null : (state.Assets?.Items ?? []).FirstOrDefault(i => i.OwnerCharacterId == character && i.Quantity > 0
                && (state.Assets!.Catalog?.Items ?? []).Any(m => m.Id == i.ModelId && m.Version == i.ModelVersion && m.Kind == ItemKind.Ammunition && m.Mechanics?.AmmunitionType == w.AmmunitionType))?.Id;
            foreach (var attribute in w.Attributes)
                attacks.Add(ConventionalMasteryRules.Bind(new CombatAttack($"{AttackPrefix}{unit.Id}:{attribute}", model.Name + (w.Attributes.Length > 1 ? $" ({Label(attribute)})" : ""), model.Source, model.Version, attribute,
                    w.Dice.Select(d => d with { Count = checked(d.Count + Math.Min(rank, 3)) }).ToArray(), MasteryId: w.Family, ReachMetres: w.ReachMetres, Melee: w.Melee, ParryCompatible: w.Melee, AccuracyBonus: unit.Rarity,
                    AnatomyCompatible: true, KnownToController: true, Type: w.Type, MasteryRank: rank, RequiresAmmunition: w.AmmunitionType is not null, AmmunitionItemId: stack, Form: w.Form,
                    DamageBonus: ItemMechanicsRules.RarityShare(unit.Rarity), ImplantId: unit.Id)));
        }
        return attacks.ToArray();
    }
    // Cada golpe desarmado que ainda não leva uma peça ganha uma versão por forma da garra. O golpe original continua disponível.
    private static IEnumerable<CombatAttack> Claws(CyberUnit unit, CyberModel model, UnarmedRule rule, CombatAttack[] own) => own.Where(a => ItemMechanicsRules.Unarmed(a) && a.GearId is null)
        .SelectMany(a => (rule.Forms is { } forms ? forms.Select(f => (PhysicalForm?)f) : [a.Form]).Select(form => a with
        {
            Id = $"{AttackPrefix}{unit.Id}:{a.Id}:{form}",
            Name = $"{a.Name} com {model.Name}{(form is { } shape ? $" ({ShapeName(shape)})" : "")}",
            GearId = AttackPrefix + unit.Id,
            Form = form,
            GearForm = rule.Forms is not null,
            BareForm = a.Form
        }));
    private static string ShapeName(PhysicalForm form) => form switch { PhysicalForm.Slashing => "cortante", PhysicalForm.Piercing => "perfurante", PhysicalForm.Blunt => "contundente", _ => "projétil" };
    // Lida na hora do golpe: implante desligado ou quebrado deixa de ajudar, e o soco continua sendo o soco.
    internal static (UnarmedRule? Rule, int Rarity)? Claw(CampaignState state, Guid character, string gear)
    {
        if (!gear.StartsWith(AttackPrefix, StringComparison.Ordinal)) return null;
        var body = CyberneticsRules.Body(state, character); var unit = (body?.Implants ?? []).FirstOrDefault(u => u.Id == gear[AttackPrefix.Length..]);
        var fight = (state.Encounters ?? []).FirstOrDefault(e => e.Started && !e.Ended && e.Participants.Any(p => p.Profile.CharacterId == character));
        return unit is null || !CyberneticsRules.UnitWorks(state, body!, unit, fight) ? (null, 0) : (CyberneticsRules.Model(state, unit).Unarmed, unit.Rarity);
    }
    internal static string Label(AttributeKind kind) => kind switch
    { AttributeKind.Strength => "FOR", AttributeKind.Speed => "VEL", AttributeKind.Constitution => "CON", AttributeKind.Precision => "PRE", AttributeKind.Intelligence => "INT", _ => "VON" };
    internal static string Number(decimal value) => value.ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"));
}
