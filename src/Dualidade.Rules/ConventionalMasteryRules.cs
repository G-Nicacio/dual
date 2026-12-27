using Dualidade.Domain;

namespace Dualidade.Rules;

// Benefícios de Expert (4) e Mestre (5) das famílias convencionais que o combate resolve sozinho.
// O patamar vem do ataque já vinculado à ficha, nunca de um campo enviado pelo jogador.
public static class ConventionalMasteryRules
{
    public const int Expert = 4;
    public const int Master = 5;
    public const string SlowedByImpact = "impact-slow";
    // O mestre marca no alvo que ele está de costas. Sem origem, vale para todos; com origem, só para aquela pessoa.
    public const string BackTurned = "back-turned";
    public const string RerollCounter = "mastery:long-blades";
    private const int Bonus = 3;

    private static bool Has(CombatAttack attack, string family, int rank) => attack.MasteryId == family && attack.MasteryRank >= rank;
    private static bool Wields(CampaignState state, CombatProfile profile, string family, int rank) => profile.Attacks.Any(a => Has(a, family, rank)
        && CombatValidation.Equipment(state, profile.CharacterId, a.WeaponId, ItemKind.Weapon).IsSuccess);

    // Flexíveis, Mestre: o Aparo convencional não alcança a arma. As outras defesas continuam.
    public static CombatAttack Bind(CombatAttack attack) => Has(attack, "flexible", Master) ? attack with { ParryCompatible = false } : attack;

    // Escudos: a permissão que o mestre marcava à mão passa a vir da maestria. Marcação manual continua valendo.
    public static CombatProfile Bind(SheetState sheet, CombatProfile profile)
    {
        var rank = profile.ShieldId is null ? 0 : CombatMath.Mastery(sheet, "shields");
        return rank < Expert ? profile : profile with { ShieldExpert = true, ShieldMasterHalfBlock = profile.ShieldMasterHalfBlock || rank >= Master };
    }

    // Haste, Mestre: entrar no alcance também provoca a reação de oportunidade, só com a própria arma.
    public static bool OpensOnEntry(CombatProfile profile, CombatAttack attack) => profile.OpportunityOnEntry || Has(attack, "polearms", Master);

    public static decimal Accuracy(CombatAttack attack, decimal distance, bool opportunity) =>
        (opportunity && Has(attack, "polearms", Expert) ? Bonus : 0) + (distance > ItemMechanicsRules.AdjacentMetres && Has(attack, "flexible", Expert) ? Bonus : 0);

    private static bool Behind(Participant actor, Participant target) => (target.Conditions ?? []).Any(c => c.DefinitionId == BackTurned
        && (c.SourceCharacter is null || c.SourceCharacter == Guid.Empty || c.SourceCharacter == actor.Profile.CharacterId));
    // Lâminas curtas, Expert: +3 pelas costas.
    public static decimal BehindAccuracy(Participant actor, Participant target, CombatAttack attack) => Has(attack, "short-blades", Expert) && Behind(actor, target) ? Bonus : 0;


    // Bestas, Expert: difícil de pegar na saída.
    public static decimal OpportunityDefense(CampaignState state, CombatProfile target) => Wields(state, target, "crossbows", Expert) ? Bonus : 0;

    // Arcos: parado no turno anterior. Sem turno anterior registrado, o benefício ainda não existe.
    private static bool Steady(Participant actor, CombatAttack attack) => Has(attack, "bows", Expert) && actor.LastTurnMovement == 0;
    public static int CriticalMargin(Participant actor, Participant target, CombatAttack attack) =>
        (Steady(actor, attack) ? 1 : 0) + (Has(attack, "short-blades", Master) && Behind(actor, target) ? 2 : 0);
    public static decimal AimedPenalty(Participant actor, CombatAttack attack, decimal penalty) =>
        Has(attack, "bows", Master) && Steady(actor, attack) ? penalty / 2 : penalty;
    public static bool TracksMovement(CombatProfile profile) => profile.Attacks.Any(a => Has(a, "bows", Expert));

    private static bool Heavy(CombatAttack attack, decimal diceTotal, decimal final) => final > 0 && diceTotal > attack.Dice.Sum(d => d.Count * (d.Sides + 1) / 2m);
    // Contundentes, Expert: a rolagem precisa passar da média dos dados e o golpe precisa ferir.
    public static ConditionInstance? Impact(CombatAttack attack, decimal diceTotal, decimal final, string id, Guid actor) =>
        Has(attack, "blunt", Expert) && Heavy(attack, diceTotal, final)
            ? new(id, SlowedByImpact, "Maestria Expert em Contundentes", actor, MovementMultiplier: .5m, KnownToController: true, Nature: ConditionNature.BodilyConsequence) : null;

    // Artes Marciais, Expert: toda manobra que age sobre o adversário. Escapar não é ofensiva.
    public static decimal Maneuver(SheetState sheet, ManeuverKind maneuver) =>
        maneuver != ManeuverKind.Escape && CombatMath.Mastery(sheet, "martial-arts") >= Expert ? Bonus : 0;

    // Artes Marciais, Mestre: a Esquiva bem-sucedida responde com um golpe desarmado que alcance o agressor.
    public static string? DodgeCounter(CampaignState state, Encounter encounter, CombatProfile defender, Guid attacker, string planId) => defender.Attacks
        .Where(a => Has(a, "martial-arts", Master) && a.Melee && !a.Area && CombatValidation.Attack(state, encounter,
            new ActionPlan(planId, defender.CharacterId, attacker, a.Id, Counter: true), true).IsSuccess)
        .OrderByDescending(a => a.Id == defender.CounterAttackId).Select(a => a.Id).FirstOrDefault();

    // Contundentes, Mestre: o golpe que cumpre a condição do Expert abre, logo em seguida, uma tentativa gratuita. Uma vez por turno normal.
    public static bool FreeManeuver(TurnState? turn, Guid? target, ManeuverKind? maneuver) => turn is { ImpactOpening: { } struck, ImpactUsed: false }
        && struck == target && maneuver is ManeuverKind.Push or ManeuverKind.Trip;
    public static CombatCost ManeuverCost(TurnState? turn, Guid? target, ManeuverKind? maneuver) => FreeManeuver(turn, target, maneuver) ? CombatCost.Free : CombatCost.Main;
    public static void Landed(CombatSession s, ActionPlan plan, CombatAttack attack, decimal diceTotal, decimal final)
    {
        if (Heavy(attack, diceTotal, final) && !plan.Counter && !plan.Interruption && plan.OpportunityPosition is null && Has(attack, "blunt", Master)
            && s.Encounter.Turn is { ImpactUsed: false, Extra: false } turn && turn.CharacterId == plan.ActorId)
            s.Encounter = s.Encounter with { Turn = turn with { ImpactOpening = plan.TargetId } };
    }
    // A tentativa é imediata: qualquer outra coisa que a pessoa faça no turno fecha a oportunidade, e ela não se guarda para o golpe seguinte.
    public static CampaignState CloseOpening(CampaignState state, CombatChange change)
    {
        if (CombatEngine.Find(state, change.EncounterId) is not { Turn: { ImpactOpening: not null } turn, Pending: null, RegenerationWindow: null, AnatomyProtections: null, RacialInterruption: null } e || change.ActorId != turn.CharacterId
            || change is { Action: CombatAction.Maneuver, UsePerk: false } && FreeManeuver(turn, change.TargetId, change.Maneuver)) return state;
        return state with { Encounters = state.Encounters!.Select(n => n.Id == e.Id ? e with { Turn = turn with { ImpactOpening = null } } : n).ToArray() };
    }

    // Bestas, Mestre: atirou antes de andar, andou, e troca a reação da rodada por mais um disparo.
    public static bool FollowUp(TurnState? turn, Participant actor, CombatAttack attack) => turn is { CrossbowOpening: true, CrossbowFollowed: false, MovementSpent: > 0 }
        && turn.CharacterId == actor.Profile.CharacterId && Has(attack, "crossbows", Master) && attack.Cost == CombatCost.Main && !turn.MainAvailable
        && actor.ReactionsUsed < actor.ReactionLimit && !CombatValidation.Restricted(actor, ActionRestriction.Reaction | ActionRestriction.Main);
    public static void Spend(CombatSession s, Guid actor, CombatAttack attack)
    {
        if (FollowUp(s.Encounter.Turn, s.Participant(actor), attack))
        {
            s.SetParticipant(actor, p => p with { ReactionsUsed = checked(p.ReactionsUsed + 1) });
            s.Encounter = s.Encounter with { Turn = s.Encounter.Turn! with { CrossbowFollowed = true } };
            return;
        }
        s.Spend(attack.Cost);
        if (Has(attack, "crossbows", Master) && s.Encounter.Turn is { MovementSpent: 0 } turn) s.Encounter = s.Encounter with { Turn = turn with { CrossbowOpening = true } };
    }

    // Lâminas longas, Expert: duas vezes por descanso curto. O uso só é gasto quando a primeira rolagem fica abaixo da média.
    public const int Rerolls = 2;
    private static RestUseCounter Counter(SheetState sheet) => (sheet.Resources?.Counters ?? []).FirstOrDefault(c => c.Id == RerollCounter)
        ?? new(RerollCounter, "Lâminas longas: rerrolar o dano", Rerolls, Rerolls, RechargeKind.Short, KnownToController: true);
    public static bool CanReroll(SheetState sheet, CombatAttack attack) => Has(attack, "long-blades", Expert) && attack.Dice.Length > 0 && sheet.Resources is not null && Counter(sheet).Value > 0;
    public static decimal Reroll(CombatSession s, ActionPlan plan, CombatAttack attack, decimal first)
    {
        var sheet = s.Sheet(plan.ActorId);
        if (!plan.RerollDamage || !CanReroll(sheet, attack) || first >= attack.Dice.Sum(d => d.Count * (d.Sides + 1) / 2m)) return first;
        var counter = Counter(sheet); decimal second = 0;
        foreach (var term in attack.Dice) for (var n = 0; n < term.Count; n++) second = checked(second + s.Dice.Draw(term.Sides));
        s.SetSheet(plan.ActorId, sheet with { Resources = sheet.Resources! with { Counters = [.. (sheet.Resources.Counters ?? []).Where(c => c.Id != RerollCounter), counter with { Value = counter.Value - 1 }] } });
        s.Event("mastery_reroll", plan.ActorId, message: "Dano rerrolado; vale o melhor total.");
        return Math.Max(first, second);
    }

    // Armas de fogo, Expert.
    public static bool FreeReload(SheetState sheet, string family) => family == "firearms" && CombatMath.Mastery(sheet, family) >= Expert;

    private static bool Interruptible(PendingResolution? pending) => pending is { Kind: "attack", RacialResponse: null, PrimaryRacial: null, VoxReactionUsed: false, TrwanieReactionUsed: false, Plan: { Counter: false, OpportunityPosition: null, Interruption: false } };
    // Lâminas longas, Mestre: entrar na frente de alguém do mesmo grupo e virar o alvo do golpe.
    public static Result<ActionPlan> Intercept(CampaignState state, Encounter e, Guid actor, Position3? destination)
    {
        var refused = Result<ActionPlan>.Fail("mastery_reaction_unavailable");
        if (!Interruptible(e.Pending) || e.Pending is not { } pending || pending.Plan.TargetId is not { } ally || ally == actor || pending.Plan.ActorId == actor) return refused;
        var p = CombatValidation.Participant(state, e, actor); var protectedOne = CombatValidation.Participant(state, e, ally); var attacker = CombatValidation.Participant(state, e, pending.Plan.ActorId);
        if (p.Profile.Team is null || p.Profile.Team != protectedOne.Profile.Team || p.Profile.Team == attacker.Profile.Team || !Wields(state, p.Profile, "long-blades", Master)
            || !CombatAttackResolution.CanReact(new(state, e, Guid.Empty, null), p) || attacker.Profile.Attacks.FirstOrDefault(a => a.Id == pending.Plan.AttackId) is not { Area: false }) return refused;
        var reach = CombatMovement.Maximum(state, e, actor);
        var gap = CombatMath.Distance(p.Profile.Position, protectedOne.Profile.Position);
        // Sem destino é só a pergunta se dá para chegar; a confirmação exige o ponto exato.
        if (reach <= 0 || destination is null && gap > reach + ItemMechanicsRules.AdjacentMetres) return refused;
        if (destination is null) return Result<ActionPlan>.Success(pending.Plan);
        if (CombatMath.Distance(p.Profile.Position, destination) > reach || CombatMath.Distance(destination, protectedOne.Profile.Position) > ItemMechanicsRules.AdjacentMetres) return Result<ActionPlan>.Fail("insufficient_movement");
        if (ArenaRules.Attached(state, e))
        {
            var scene = PerceptionService.Scene(state, e); var navigation = state.Arena!.Instance!.Profiles.Single(n => n.CharacterId == actor);
            if (destination != p.Profile.Position && !SpatialService.Segment(scene, navigation, p.Profile.Position, destination, true)) return Result<ActionPlan>.Fail("spatial_action_unavailable");
        }
        var plan = pending.Plan with { TargetId = actor, RegionId = null };
        var moved = e with { Participants = e.Participants.Select(n => n.Profile.CharacterId == actor ? n with { Profile = n.Profile with { Position = destination } } : n).ToArray() };
        var valid = CombatValidation.Attack(state with { Encounters = state.Encounters!.Select(n => n.Id == e.Id ? moved : n).ToArray() }, moved, plan);
        return valid.IsSuccess ? Result<ActionPlan>.Success(plan) : Result<ActionPlan>.Fail(valid.Error!);
    }
    public static void Intercept(CombatSession s, CombatChange c)
    {
        var actor = c.ActorId!.Value; var planned = Intercept(s.State, s.Encounter, actor, c.Destination);
        if (!planned.IsSuccess) throw new InvalidOperationException(planned.Error);
        s.SetParticipant(actor, p => p with { ReactionsUsed = checked(p.ReactionsUsed + 1), Profile = p.Profile with { Position = c.Destination! } });
        // A rodada de respostas de terceiros já passou por esta pessoa; quem protege só ainda pode se defender se tiver outra reação.
        s.Encounter = s.Encounter with { Pending = new(planned.Value!, actor, "attack", PriorityCompleted: true) };
        s.State = s.State with { Encounters = s.State.Encounters!.Select(e => e.Id == s.Encounter.Id ? s.Encounter : e).ToArray() };
        s.Event("attack_intercepted", actor, planned.Value!.ActorId, "Golpe interceptado; o alvo mudou.");
        if (CombatAttackResolution.CanReact(s, s.Participant(actor))) return;
        CombatAttackResolution.Resolve(s, planned.Value!, DefenseChoice.None);
        if (s.Encounter.Pending?.Kind == "attack") s.Encounter = s.Encounter with { Pending = null };
    }

    // Armas de fogo, Mestre: atirar em quem ataca antes de o golpe ser resolvido. Só impede a ação quem ficou de fato incapaz de agir.
    public static Result<ActionPlan> Interrupt(CampaignState state, Encounter e, Guid actor, string? attackId)
    {
        var refused = Result<ActionPlan>.Fail("mastery_reaction_unavailable");
        if (!Interruptible(e.Pending) || e.Pending is not { } pending || pending.Plan.ActorId == actor) return refused;
        var p = CombatValidation.Participant(state, e, actor); var attack = p.Profile.Attacks.FirstOrDefault(a => a.Id == attackId);
        if (attack is null || attack.Area || !Has(attack, "firearms", Master) || !CombatAttackResolution.CanReact(new(state, e, Guid.Empty, null), p)
            || p.Profile.Team is { } team && team == CombatValidation.Participant(state, e, pending.Plan.ActorId).Profile.Team) return refused;
        var plan = new ActionPlan(pending.Plan.Id + ":interrupt:" + actor.ToString("N"), actor, pending.Plan.ActorId, attackId, Interruption: true);
        var valid = CombatValidation.Attack(state, e, plan, true);
        return valid.IsSuccess ? Result<ActionPlan>.Success(plan) : Result<ActionPlan>.Fail(valid.Error!);
    }
    public static string[] InterruptAttacks(CampaignState state, Encounter e, Guid actor) => e.Participants.FirstOrDefault(p => p.Profile.CharacterId == actor)?.Profile.Attacks
        .Where(a => Interrupt(state, e, actor, a.Id).IsSuccess).Select(a => a.Id).ToArray() ?? [];
    public static bool CanRespond(CampaignState state, Encounter e, Guid actor) => Intercept(state, e, actor, null).IsSuccess || InterruptAttacks(state, e, actor).Length > 0;
    public static void Interrupt(CombatSession s, CombatChange c)
    {
        var actor = c.ActorId!.Value; var shot = Interrupt(s.State, s.Encounter, actor, c.AttackId);
        if (!shot.IsSuccess) throw new InvalidOperationException(shot.Error);
        var pending = s.Encounter.Pending!; var plan = shot.Value!; var target = plan.TargetId!.Value;
        s.SetParticipant(actor, p => p with { ReactionsUsed = checked(p.ReactionsUsed + 1) });
        // O golpe original fica guardado. O disparo é um ataque comum: quem o recebe ainda pode se defender, se tiver reação.
        // Um disparo de interrupção não pode ser interrompido nem interceptado, então a cadeia sempre termina.
        s.Encounter = s.Encounter with { Interrupted = pending, Pending = new(plan, target, "attack", PriorityCompleted: true) };
        s.State = s.State with { Encounters = s.State.Encounters!.Select(e => e.Id == s.Encounter.Id ? s.Encounter : e).ToArray() };
        if (CombatAttackResolution.CanReact(s, s.Participant(target))) { s.Event("interrupt_declared", actor, target, "Disparo de interrupção declarado; quem ataca ainda pode se defender."); return; }
        CombatAttackResolution.Resolve(s, plan, DefenseChoice.None, opportunity: true);
        s.Encounter = s.Encounter with { Pending = null };
    }
    // Volta ao golpe original quando o disparo e tudo o que ele abriu terminou. O golpe ainda não custou nada;
    // se deixou de ser possível, a ação declarada foi perdida. Acertar o disparo, sozinho, não cancela nada.
    public static void Resume(CombatSession s)
    {
        if (s.Encounter is not { Interrupted: { } original, Pending: null, RegenerationWindow: null, AnatomyProtections: null, RacialInterruption: null }) return;
        s.Encounter = s.Encounter with { Interrupted = null, Pending = original };
        if (CombatValidation.Attack(s.State, s.Encounter, original.Plan).IsSuccess) return;
        var attacker = original.Plan.ActorId;
        Spend(s, attacker, s.Participant(attacker).Profile.Attacks.Single(a => a.Id == original.Plan.AttackId));
        s.Encounter = s.Encounter with { Pending = null };
        s.Event("attack_interrupted", attacker, original.Plan.TargetId, "O disparo impediu o ataque; a ação declarada foi perdida.");
    }
}
