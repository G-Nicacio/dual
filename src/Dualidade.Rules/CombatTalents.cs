using Dualidade.Domain;

namespace Dualidade.Rules;

public readonly record struct TalentStrike(decimal Accuracy = 0, int Margin = 0, int Dice = 0, decimal Damage = 0, decimal BlockPierce = 0, decimal WearFactor = 1, bool Exposed = false, bool Sequence = false, bool Impulse = false);

// Talentos marciais, defensivos e de mobilidade que o combate resolve sozinho. Valem só para o ataque convencional, inclusive com Relíquia ou arma divina.
public static class CombatTalents
{
    // Combate com uma única arma corpo a corpo, com ou sem escudo.
    internal static bool Dueling(CampaignState state, CombatProfile profile, CombatAttack attack) => attack is { Melee: true, WeaponId: not null, Strahl: null }
        && !profile.Attacks.Any(a => a.WeaponId is not null && a.WeaponId != attack.WeaponId && CombatValidation.Equipment(state, profile.CharacterId, a.WeaponId, ItemKind.Weapon).IsSuccess);
    private static bool TwoHanded(CampaignState state, CombatAttack attack) => attack is { Melee: true, WeaponId: not null, Strahl: null }
        && (attack.TwoHanded || (state.Assets?.Items ?? []).FirstOrDefault(i => i.Id == attack.WeaponId) is { } item
            && (state.Assets!.Catalog?.Items ?? []).Any(m => m.Id == item.ModelId && m.Version == item.ModelVersion && m.Weapon?.Hands == 2));
    private static bool Down(Participant p) => (p.Conditions ?? []).Any(c => c.DefinitionId == "prone");
    private static bool Flanked(Participant target, Guid actor) => (target.Conditions ?? []).Any(c => c.DefinitionId == PerkRules.Flanked && (c.SourceCharacter is null || c.SourceCharacter == Guid.Empty || c.SourceCharacter == actor));
    internal static void Update(CombatSession s, Guid id, Func<TalentCombatState, TalentCombatState> change) => s.SetParticipant(id, p => p with { Talents = Clean(change(p.Talents ?? new())) });
    private static TalentCombatState? Clean(TalentCombatState next) => (next with { Openings = next.Openings is { Length: > 0 } ? next.Openings : null }) is var left && left == new TalentCombatState() ? null : left;
    // Os aliados de quem acertou os dois golpes aproveitam a guarda aberta do alvo.
    internal static void Cross(CombatSession s, Guid target, Guid by, decimal value) => Give(s, target, new(TalentOpeningKind.Crossed, by, value, UntilTurnOf: by));
    internal static TalentOpening[] Openings(Participant p) => p.Talents?.Openings ?? [];
    // A mesma fonte não acumula consigo: a abertura nova toma o lugar da anterior.
    internal static void Give(CombatSession s, Guid id, TalentOpening opening) =>
        Update(s, id, t => t with { Openings = [.. (t.Openings ?? []).Where(o => o.Kind != opening.Kind || o.Against != opening.Against), opening] });

    // ---- Golpe Pesado: declarado antes da rolagem

    public static Result<bool> ValidateHeavy(CampaignState state, Encounter e, ActionPlan plan, CombatAttack attack, bool reaction)
    {
        if (plan.Heavy == HeavyStrike.None) return Result<bool>.Success(true);
        var sheet = CombatValidation.Sheet(state, plan.ActorId);
        return Enum.IsDefined(plan.Heavy) && !reaction && e.Turn?.CharacterId == plan.ActorId && TwoHanded(state, attack)
            && TalentEffects.Has(state, sheet, plan.Heavy == HeavyStrike.Committed ? TalentEffectKind.CommittedDamage : TalentEffectKind.HeavyDamage)
            ? Result<bool>.Success(true) : Result<bool>.Fail("heavy_strike_unavailable");
    }
    public static HeavyStrike[] HeavyOptions(CampaignState state, Encounter e, Guid actor) => CombatValidation.Participant(e, actor).Profile.Attacks.Any(a => TwoHanded(state, a) && CombatValidation.Equipment(state, actor, a.WeaponId, ItemKind.Weapon).IsSuccess)
        ? new[] { HeavyStrike.Heavy, HeavyStrike.Committed }.Where(h => TalentEffects.Has(state, CombatValidation.Sheet(state, actor), h == HeavyStrike.Committed ? TalentEffectKind.CommittedDamage : TalentEffectKind.HeavyDamage)).ToArray() : [];

    // ---- Ataque

    // O ataque foi pago. O que valia só para o próximo ataque acaba aqui, seja qual for o tipo de ataque e mesmo que ele não chegue a rolar.
    internal static void Commit(CombatSession s, ActionPlan plan, CombatAttack attack, bool opportunity)
    {
        var (id, target) = (plan.ActorId, plan.TargetId!.Value);
        Attacked(s, id);
        if (s.Encounter.Turn is not { } turn || turn.CharacterId != id || plan.Counter || opportunity || attack.Strahl is not null) return;
        FollowStrikes.Commit(s, plan, attack); if (turn.LastHit is not null && plan.Follow is not (FollowStrike.Sweep or FollowStrike.SweepAll)) s.Encounter = s.Encounter with { Turn = s.Encounter.Turn! with { LastHit = null } };
    }

    // "Seu próximo ataque" é o próximo que a pessoa pagar, contra quem for: a marca não espera o alvo da finta.
    internal static void Attacked(CombatSession s, Guid id) => s.Encounter = Attacked(s.Encounter, id);
    internal static CampaignState Attacked(CampaignState state, Guid id) => state.Encounters is not { } all ? state : state with { Encounters = [.. all.Select(e => e is { Started: true, Ended: false } ? Attacked(e, id) : e)] };
    internal static Encounter Attacked(Encounter e, Guid id) => !e.Participants.Any(p => p.Profile.CharacterId == id && Openings(p).Any(o => o.Kind == TalentOpeningKind.Unanswered)) ? e : e with
    {
        Participants = [.. e.Participants.Select(p => p.Profile.CharacterId != id ? p : p with { Talents = Clean(p.Talents! with { Openings = [.. p.Talents!.Openings!.Where(o => o.Kind != TalentOpeningKind.Unanswered)] }) })]
    };

    // Antes da rolagem e antes de contar a reação deste golpe. Consome as aberturas que ele aproveita.
    public static TalentStrike Before(CombatSession s, ActionPlan plan, CombatAttack attack, DefenseChoice defense, bool opportunity, bool parried)
    {
        var (id, target) = (plan.ActorId, plan.TargetId!.Value); var p = s.Participant(id); var foe = s.Participant(target); var result = new TalentStrike(WearFactor: 1);
        // As penalidades que o próprio atacante carrega valem mesmo que ele não tenha talento nenhum.
        var held = Openings(p); var used = held.Where(o => o.Kind switch
        {
            TalentOpeningKind.Broken => o.Against == target,
            // Esta marca está no alvo, não em quem ataca.
            TalentOpeningKind.Crossed => false,
            // Dura o turno inteiro, com ou sem ataque.
            TalentOpeningKind.Slipped or TalentOpeningKind.Shielded or TalentOpeningKind.Guard => false,
            TalentOpeningKind.Suppressed => true,
            TalentOpeningKind.Covered => target != o.Against && s.Participant(o.Against).Profile.Team is { } team && team == foe.Profile.Team,
            _ => o.Against == target
        }).ToArray();
        if (used.Length > 0)
        {
            result = result with { Accuracy = used.Where(o => o.Kind != TalentOpeningKind.Pierce).Sum(o => o.Value), BlockPierce = used.Where(o => o.Kind == TalentOpeningKind.Pierce).Sum(o => o.Value), Dice = (int)used.Where(o => o.Kind == TalentOpeningKind.Missed).Sum(o => o.Dice) };
            Update(s, id, t => t with { Openings = held.Except(used).ToArray() });
        }
        var crossed = Openings(foe).Where(o => o.Kind == TalentOpeningKind.Crossed && o.Against != id && s.Participant(o.Against).Profile.Team is { } side && side == p.Profile.Team).ToArray();
        if (crossed.Length > 0)
        {
            result = result with { Accuracy = result.Accuracy + crossed.Max(o => o.Value) };
            Update(s, target, t => t with { Openings = t.Openings!.Except(crossed).ToArray() });
        }
        // Trocar de alvo encerra a leitura que só terminaria acertando.
        if (Openings(s.Participant(id)).Any(o => o.Persistent)) Update(s, id, t => t with { Openings = t.Openings!.Where(o => !o.Persistent).ToArray() });
        var sheet = s.Sheet(id); if (sheet.Talents.Length == 0) return result;
        var effects = TalentEffects.All(s.State, sheet).Select(x => x.Effect).ToArray(); if (effects.Length == 0) return result;
        int Value(TalentEffectKind kind) => (int)Share(kind);
        decimal Share(TalentEffectKind kind) => effects.Where(e => e.Kind == kind).Select(e => e.Value ?? 0).DefaultIfEmpty(0).Max();
        decimal accuracy = 0; int margin = 0, dice = 0; decimal damage = 0, pierce = 0, wear = 1; var sequence = false;
        var exposed = defense == DefenseChoice.None && !CombatAttackResolution.CanReact(s, foe);
        if (exposed && Dueling(s.State, p.Profile, attack)) margin += Value(TalentEffectKind.ExposedCritical);
        if (parried) { margin += Value(TalentEffectKind.CounterCritical); dice += Value(TalentEffectKind.CounterDie); }
        if (attack.Melee && Flanked(foe, id)) accuracy += Value(TalentEffectKind.FlankAccuracy);
        if (ItemMechanicsRules.Unarmed(attack))
        {
            if (Down(foe)) accuracy += Value(TalentEffectKind.GroundStrike);
            // Turnos consecutivos: o golpe comparado é o último da rodada anterior.
            if (!opportunity && !plan.Counter && p.Talents?.Unarmed is { } last && last.Round == s.Encounter.Round - 1 && last.Attribute != attack.Attribute && Value(TalentEffectKind.UnarmedAlternation) is > 0 and var alternate)
            { sequence = true; accuracy += alternate; if (last.Hit) dice += Value(TalentEffectKind.UnarmedAlternationDie); }
        }
        var own = s.Encounter.Turn?.CharacterId == id && !plan.Counter && !opportunity; var impulse = false;
        if (own && attack.Melee && s.Encounter.Turn is { ImpulseTaken: false } turn && Value(TalentEffectKind.ImpulseDie) is > 0 and var rush && Rushed(s, id, foe))
        { impulse = true; dice += rush; s.Encounter = s.Encounter with { Turn = turn with { ImpulseTaken = true } }; }
        if (p.Talents?.Challenge is { } rival && CombatValidation.Living(s.Sheet(rival)) && Value(TalentEffectKind.Challenge) is > 0 and var duel) accuracy += rival == target ? duel : -duel;
        if (plan.Heavy != HeavyStrike.None)
        {
            var committed = plan.Heavy == HeavyStrike.Committed;
            var steady = !committed && s.Encounter.Turn!.MovementSpent == 0 ? Value(TalentEffectKind.HeavySteadyPenalty) : 0;
            accuracy -= steady > 0 ? steady : Value(committed ? TalentEffectKind.CommittedPenalty : TalentEffectKind.HeavyPenalty);
            damage = Share(committed ? TalentEffectKind.CommittedDamage : TalentEffectKind.HeavyDamage); pierce = Share(TalentEffectKind.HeavyBlockPierce);
            wear = Math.Max(1, Share(TalentEffectKind.HeavyWear));
            if (Down(foe)) dice += Value(TalentEffectKind.HeavyProneDie);
            if (impulse) accuracy += Value(TalentEffectKind.HeavyImpulse);
        }
        return new(result.Accuracy + accuracy, margin, result.Dice + dice, damage, 1 - (1 - pierce) * (1 - result.BlockPierce), wear, exposed, sequence, impulse);
    }
    // Aproximou-se do alvo, em linha reta, ao menos metade do deslocamento de um movimento normal.
    private static bool Rushed(CombatSession s, Guid id, Participant foe)
    {
        if (s.Encounter.Turn is not { StartedAt: { } start } || CombatMovement.Maximum(s.State, s.Encounter, id) is not (> 0 and var maximum)) return false;
        return CombatMath.Distance(start, foe.Profile.Position) - CombatMath.Distance(s.Participant(id).Profile.Position, foe.Profile.Position) >= maximum / 2;
    }
    public static int CriticalDice(CombatSession s, Guid id, CombatAttack attack, TalentStrike strike, bool critical) => critical && strike.Exposed && Dueling(s.State, s.Participant(id).Profile, attack)
        ? (int)TalentEffects.Value(s.State, s.Sheet(id), TalentEffectKind.ExposedCriticalDie) : 0;
    // Dado adicional é mais um dado da própria arma.
    public static CombatAttack With(CombatAttack attack, int dice) => dice <= 0 || attack.Dice.Length == 0 ? attack : attack with { Dice = [.. attack.Dice, new(dice, attack.Dice[0].Sides)] };

    public static void After(CombatSession s, ActionPlan plan, CombatAttack attack, DefenseChoice defense, bool hit, bool blocked, TalentStrike strike, bool opportunity)
    {
        var exposed = strike.Exposed;
        var (id, target) = (plan.ActorId, plan.TargetId!.Value); var e = s.Encounter; var sheet = s.Sheet(id); var ownTurn = e.Turn?.CharacterId == id;
        // Até o fim do próximo turno: fora do próprio turno falta um fim de turno; dentro dele, faltam dois.
        int Next(Guid who) => e.Turn?.CharacterId == who ? 2 : 1;
        if (sheet.Talents.Length > 0)
        {
            decimal Value(TalentEffectKind kind) => TalentEffects.Value(s.State, sheet, kind);
            if (Dueling(s.State, s.Participant(id).Profile, attack))
            {
                if (!hit && Value(TalentEffectKind.MissOpening) is > 0 and var read)
                {
                    var persists = TalentEffects.Has(s.State, sheet, TalentEffectKind.MissOpeningPersists);
                    Give(s, id, new(TalentOpeningKind.Missed, target, read, persists ? 0 : Next(id), null, (int)Value(TalentEffectKind.MissOpeningDie), persists));
                }
                if (hit && defense != DefenseChoice.None && Value(TalentEffectKind.DefendedOpening) is > 0 and var pressure) Give(s, id, new(TalentOpeningKind.Pressed, target, pressure));
                if (hit && exposed && Value(TalentEffectKind.RhythmBreak) is > 0 and var broken) Give(s, target, new(TalentOpeningKind.Broken, id, -broken));
            }
            if (hit && MarksmanRules.Ranged(attack) && Value(TalentEffectKind.CoveringFire) is > 0 and var cover) Give(s, target, new(TalentOpeningKind.Covered, id, -cover, 0, id));
            if (ownTurn && !opportunity && !plan.Counter && ItemMechanicsRules.Unarmed(attack) && Value(TalentEffectKind.UnarmedAlternation) > 0) Update(s, id, t => t with { Unarmed = new(e.Round, attack.Attribute, hit) });
        }
        TalentManeuvers.Landed(s, plan, attack, hit, blocked, strike.Impulse, opportunity);
        var defender = s.Sheet(target);
        if (hit || defense != DefenseChoice.Dodge || defender.Talents.Length == 0) return;
        if (TalentEffects.Value(s.State, defender, TalentEffectKind.DodgeGuard) is > 0 and var guard) Give(s, target, new(TalentOpeningKind.Guard, target, guard, 0, target));
        if (TalentEffects.Value(s.State, defender, TalentEffectKind.DodgeOpening) is > 0 and var riposte) Give(s, target, new(TalentOpeningKind.Dodged, id, riposte, Next(target)));
    }

    // ---- Defesa, mobilidade e turno

    // O primeiro Aparo bem-sucedido devolve a reação que ele gastou, tenha sobrado outra ou não. O limite de reações não muda.
    public static void RecoverParry(CombatSession s, Guid id)
    {
        if (!TalentEffects.Ready(s.State, s.Sheet(id), TalentEffectKind.ParryRecovery)) return;
        TalentEffects.Spend(s, id, TalentEffectKind.ParryRecovery); s.SetParticipant(id, x => x with { ReactionsUsed = Math.Max(0, x.ReactionsUsed - 1) });
        s.Event("parry_recovered", id, message: "Aparo perfeito: a reação gasta voltou.");
    }

    public static decimal PassiveGuard(Participant p) => Openings(p).Where(o => o.Kind is TalentOpeningKind.Guard or TalentOpeningKind.Shielded).Sum(o => o.Value);
    public static MitigationPolicy[] Residual(CombatSession s, Guid target, bool blocked) => blocked && s.Sheet(target).Talents.Length > 0
        && TalentEffects.Value(s.State, s.Sheet(target), TalentEffectKind.BlockResidual) is > 0 and var share ? [new("talent:block-residual", "Talento defensivo", share, DirectOnly: true)] : [];
    // Só para um golpe comum, bloqueando. O uso sai apenas se o Bloqueio segurar.
    public static bool CanHalve(CampaignState state, PendingResolution pending, DefenseChoice defense) => pending.Kind == "attack" && defense is DefenseChoice.Block or DefenseChoice.HalfBlock
        && TalentEffects.Ready(state, CombatValidation.Sheet(state, pending.ReactorId), TalentEffectKind.BlockHalving);
    public static MitigationPolicy[] Halve(CombatSession s, Guid target, ActionPlan plan, bool blocked)
    {
        if (!plan.HalveBlocked || !blocked || TalentEffects.Spend(s, target, TalentEffectKind.BlockHalving) is not { Value: { } share }) return [];
        s.Event("block_reinforced", target, plan.ActorId, "Muralha: o dano que passou do Bloqueio caiu."); return [new("talent:block-halving", "Talento defensivo", share, DirectOnly: true)];
    }
    public static decimal? StandUpShare(CampaignState state, Guid actor) => TalentEffects.Find(state, CombatValidation.Sheet(state, actor), TalentEffectKind.StandUpShare)?.Effect.Value;

    private static TalentEffectKind? BonusKind(CombatAction action) => action switch
    {
        CombatAction.Dash => TalentEffectKind.BonusDash,
        CombatAction.Disengage => TalentEffectKind.BonusDisengage,
        CombatAction.Stance => TalentEffectKind.BonusStance,
        CombatAction.Watch => TalentEffectKind.VigilBonus,
        _ => null
    };
    // Com dois talentos para a mesma ação, vale o que não gasta uso.
    private static (TalentAcquisition Own, TalentEffect Effect)? Bonus(CampaignState state, Guid actor, CombatAction action) => BonusKind(action) is { } kind
        ? TalentEffects.All(state, CombatValidation.Sheet(state, actor)).Where(x => x.Effect.Kind == kind && (x.Own.MaxUses is null || x.Own.RemainingUses > 0)).OrderBy(x => x.Own.MaxUses is not null).Select(x => ((TalentAcquisition, TalentEffect)?)x).FirstOrDefault() : null;
    public static Result<CombatCost> ActionCost(CampaignState state, Guid actor, CombatAction action, bool asBonus) => !asBonus ? Result<CombatCost>.Success(CombatCost.Main)
        : Bonus(state, actor, action) is null ? Result<CombatCost>.Fail("talent_bonus_action_unavailable") : Result<CombatCost>.Success(CombatCost.Bonus);
    public static void PayAction(CombatSession s, Guid actor, CombatAction action, bool asBonus)
    {
        var used = asBonus ? Bonus(s.State, actor, action)?.Own : null; s.Spend(asBonus ? CombatCost.Bonus : CombatCost.Main);
        if (used?.MaxUses is not null) { var sheet = s.Sheet(actor); s.SetSheet(actor, sheet with { Talents = sheet.Talents.Select(t => t == used ? t with { RemainingUses = t.RemainingUses - 1 } : t).ToArray() }); }
    }
    public static CombatAction[] BonusActions(CampaignState state, Encounter e, Guid actor) => e is { Started: true, Ended: false, Pending: null, Turn: { } turn } && turn.CharacterId == actor && (turn.BonusAvailable || turn.ExtraBonus > 0)
        ? new[] { CombatAction.Stance, CombatAction.Dash, CombatAction.Disengage, CombatAction.Watch }.Where(a => Bonus(state, actor, a) is not null).ToArray() : [];

    public static void BeginNormalTurn(CombatSession s, Guid actor)
    {
        if (s.Participant(actor).Talents?.Vigil is not null) Update(s, actor, t => t with { Vigil = null });
        foreach (var p in s.Encounter.Participants.Where(p => Openings(p).Any(o => o.UntilTurnOf == actor)).ToArray())
            Update(s, p.Profile.CharacterId, t => t with { Openings = t.Openings!.Where(o => o.UntilTurnOf != actor).ToArray() });
        if (s.Participant(actor).Talents?.Duel is { } duel) Update(s, actor, t => t with { Duel = duel.Now.Length == 0 ? null : new([], duel.Now) });
        if (TalentEffects.Has(s.State, s.Sheet(actor), TalentEffectKind.ImpulseDie)) s.Encounter = s.Encounter with { Turn = s.Encounter.Turn! with { StartedAt = s.Participant(actor).Profile.Position } };
    }
    public static void EndNormalTurn(CombatSession s, Guid actor)
    {
        if (Openings(s.Participant(actor)).Any(o => o.OwnTurnEnds > 0))
            Update(s, actor, t => t with { Openings = t.Openings!.Where(o => o.OwnTurnEnds != 1).Select(o => o.OwnTurnEnds > 1 ? o with { OwnTurnEnds = o.OwnTurnEnds - 1 } : o).ToArray() });
    }
}
