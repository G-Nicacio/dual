using Dualidade.Domain;
using System.Numerics;

namespace Dualidade.Rules;

public static class CombatTurns
{
    public static void Start(CombatSession s)
    {
        var initiative = new List<(Guid Id, decimal Score, decimal Speed, BigInteger Tie)>();
        foreach (var p in s.Encounter.Participants.OrderBy(p => p.Profile.CharacterId))
        {
            var id = p.Profile.CharacterId; var sheet = s.Sheet(id); var natural = s.Dice.Draw(20);
            var score = natural + CombatMath.Mod(sheet, AttributeKind.Speed) + CombatMath.Skill(sheet, p.Profile.InitiativeSkill, s.State) + PerkRules.Initiative(s.State, p);
            initiative.Add((id, score, CombatMath.Attribute(sheet, AttributeKind.Speed), 0));
            s.SetParticipant(id, old => old with { Initiative = score });
            s.SetSheet(id, sheet with { AllocationLocked = true, PendingEncounterOverride = p.Profile.PendingAllocationApproval ?? sheet.PendingEncounterOverride });
            s.Event("initiative", id, message: "Iniciativa calculada.", details: new(0, s.CommandId, s.Time, "initiative", Natural: natural, AttackTotal: score));
        }
        var attempts = 0;
        while (initiative.GroupBy(x => (x.Score, x.Speed, x.Tie)).Any(g => g.Count() > 1))
        {
            if (++attempts > 1000) throw new InvalidOperationException("initiative_tie_requires_arbitration");
            foreach (var tied in initiative.GroupBy(x => (x.Score, x.Speed, x.Tie)).Where(g => g.Count() > 1).ToArray())
            {
                foreach (var id in tied.Select(x => x.Id)) { var i = initiative.FindIndex(x => x.Id == id); initiative[i] = initiative[i] with { Tie = initiative[i].Tie * 32 + s.Dice.Draw(20) }; }
            }
        }
        var order = initiative.OrderByDescending(x => x.Score).ThenByDescending(x => x.Speed).ThenByDescending(x => x.Tie).Select(x => x.Id).ToArray();
        s.ApplyAsset(new(AssetAction.StartScope, Id: "combat:" + s.Encounter.Id, Reason: "Fixação de revisões para o encontro"));
        s.Encounter = s.Encounter with { Started = true, ZeroHpPolicy = true, Order = order, ScopeId = "combat:" + s.Encounter.Id, NextIndex = 1 };
        foreach (var id in order) CombatResurgenceRules.EnsureAwakeningCondition(s, id);
        BeginTurn(s, order[0], false);
    }
    private static void BeginTurn(CombatSession s, Guid actor, bool extra)
    {
        CombatResurgenceRules.EnsureAwakeningCondition(s, actor);
        s.SetParticipant(actor, p => p with { Conditions = (p.Conditions ?? []).Where(c => c.RemoveAtTurnStart != true).ToArray() });
        s.Encounter = s.Encounter with { Turn = new(actor, Extra: extra) };
        EnergyTalents.BeginTurn(s, actor);
        if (!extra) PerkRules.BeginNormalTurn(s, actor);
        if (!extra) CombatTalents.BeginNormalTurn(s, actor);
        if (!extra) CyberneticsCombat.BeginNormalTurn(s, actor);
        s.Encounter = s.Encounter with { Turn = s.Encounter.Turn! with { MovementRemaining = CombatMovement.Maximum(s.State, s.Encounter, actor) } };
        VoxRecitationRules.CommitRound(s, actor, extra);
        s.Event(extra ? "extra_turn_started" : "turn_started", actor);
        if (!extra) VoxOriginalAutomaticRules.BeginNormalTurn(s, actor);
        if (!extra) BlastRules.Linger(s, actor);
    }
    public static void Tick(CombatSession s, TickUnit unit, Guid? actor = null, bool extra = false)
    {
        foreach (var p in s.Encounter.Participants.ToArray())
        {
            var id = p.Profile.CharacterId; if (unit == TickUnit.TargetTurn && actor != id) continue;
            var keep = new List<ConditionInstance>();
            foreach (var c in p.Conditions ?? [])
            {
                if (c.Id == CombatResurgenceRules.AwakeningConditionId || c.Unit != unit || extra && (!c.TickOnExtraTurn || c.DefinitionId == "bleeding")) { keep.Add(c); continue; }
                // Conventional periodic effects keep expiring while downed; suppressed ticks are never owed.
                if ((c.PeriodicHpFraction > 0 || c.VoxPeriodicMagnitude is > 0) && s.Sheet(id).Resources!.Health!.Life == LifeState.Alive)
                {
                    var amount = c.VoxPeriodicMagnitude ?? Numbers.Floor(SheetRules.HpMaximum(s.Sheet(id)) * c.PeriodicHpFraction);
                    var damage = CombatMath.Damage([new(c.PeriodicType, amount, false, false)], p.Profile.Traits ?? [], [.. p.Profile.Mitigations ?? [], .. PerkRules.Bleeding(s, id, c)], SheetRules.HpMaximum(s.Sheet(id))).Value!;
                    var applied = CombatAttackResolution.ApplyDamage(s, id, damage, $"{c.Id}:{unit}:{s.Encounter.Events?.LastOrDefault()?.Sequence}",
                        source: c.SourceCharacter is { } origin && origin != Guid.Empty ? new(CharacterId: origin) : null);
                    s.Event("condition_tick", c.SourceCharacter, id, c.Source, new(0, s.CommandId, s.Time, "condition_tick", Damage: damage, Effective: applied.Applied, Overkill: applied.Excess));
                }
                if (c.DefinitionId == "unconscious") keep.Add(c);
                else if (c.Remaining > 1) keep.Add(c with { Remaining = c.Remaining - 1 });
                else if (c.DefinitionId == "feint-duration")
                    foreach (var affected in s.Encounter.Participants.Where(p => p.FeintedBy == id).ToArray()) s.SetParticipant(affected.Profile.CharacterId, current => current with { FeintedBy = null });
            }
            s.SetParticipant(id, old => old with { Conditions = keep.ToArray() });
        }
    }
    public static void EndTurn(CombatSession s)
    {
        var turn = s.Encounter.Turn!; var actor = turn.CharacterId;
        var wasLiving = CombatValidation.Living(s.Sheet(actor));
        var wasResurgenceAwakening = s.Sheet(actor).Resurgence is { AwaitingAwakening: true };
        RegenerationCombatRules.GuardEndTurn(s);
        Tick(s, TickUnit.TargetTurn, actor, turn.Extra);
        if (RegenerationCombatRules.AtEndTurn(s, wasLiving, wasResurgenceAwakening)) return;
        CompleteEndTurn(s, wasLiving, wasResurgenceAwakening);
    }
    public static decimal DeathFailureLimit(SheetState sheet, CampaignState? campaign = null) =>
        3 + Math.Max(0, Numbers.Floor(CombatMath.Mod(sheet, AttributeKind.Will) / 3))
        + (campaign is null ? 0 : ReviewedObstinacy.AdditionalFailures(campaign, sheet));
    public static void CompleteEndTurn(CombatSession s, bool wasLiving, bool wasResurgenceAwakening)
    {
        var actor = s.Encounter.Turn!.CharacterId;
        var sheet = s.Sheet(actor); var health = sheet.Resources!.Health!;
        if (health.Life == LifeState.Dying && SurvivalRules.DiesAtZero(s.State, actor, sheet))
        {
            s.SetSheet(actor, SurvivalRules.Kill(sheet)); s.Event("died_at_zero", actor);
        }
        else if (health.Life == LifeState.Dying && health.DeathFailures >= DeathFailureLimit(sheet, s.State))
            s.SetSheet(actor, sheet with { Resources = sheet.Resources with { Health = health with { Life = LifeState.Dead } } });
        else if (health.Life == LifeState.Dying)
        {
            var natural = s.Dice.Draw(20); var success = s.Participant(actor).DeathSuccesses + (natural is >= 10 and < 20 ? 1 : 0);
            var failures = health.DeathFailures + GuardTalents.Grace(s, actor, natural == 1 ? 2 : natural < 10 ? 1 : 0); sheet = s.Sheet(actor);
            if (natural == 20 || success >= 3)
            {
                health = health with { Life = LifeState.Alive, DeathFailures = 0, RequiresArbitration = true };
                s.SetSheet(actor, VitalJournal.Add(sheet with { CurrentHp = 1, Resources = sheet.Resources! with { Health = health } },
                    new("death-save", VitalCause.DeathSave, sheet.CurrentHp!.Value - 1, LifeState.Alive)));
                s.SetParticipant(actor, p => p with { DeathSuccesses = 0 }); s.AddCondition(actor, CombatSession.BuiltIn("prone"));
            }
            else
            {
                if (failures >= DeathFailureLimit(sheet, s.State)) health = health with { Life = LifeState.Dead };
                s.SetSheet(actor, VitalJournal.Add(sheet with { Resources = sheet.Resources! with { Health = health with { DeathFailures = failures } } },
                    new("death-save", VitalCause.DeathSave, 0, health.Life)));
                s.SetParticipant(actor, p => p with { DeathSuccesses = success });
            }
            s.Event("death_save", actor, message: "Sobrevivência resolvida; recuperação legítima não reconcilia parcelas automaticamente (P06).", details: new(0, s.CommandId, s.Time, "death_save", Natural: natural));
        }
        if (wasResurgenceAwakening) CombatResurgenceRules.AwakenAtEndOfTurn(s, actor);
        else if (wasLiving) CombatAwakeningRules.AwakenAtEndOfTurn(s, actor);
        s.SetParticipant(actor, p => p with { AwakeningAssist = null });
        if (!s.Encounter.Turn!.Extra)
        {
            foreach (var active in (s.Sheet(actor).Resources?.Arsenal?.Active ?? []).Where(a => a.Kind == RacialCapabilityKind.Cisza && a.RemainingOwnTurns.HasValue).ToArray())
            {
                if (!active.SkipActivationTurn && active.RemainingOwnTurns <= 1) s.State = RacialArsenalCommands.End(s.State, actor, active.Id);
                else s.State = RacialCapabilityRules.Store(s.State, actor, s.Sheet(actor).Resources!.Arsenal!.Active.Select(a => a.Id == active.Id
                    ? a with { RemainingOwnTurns = a.RemainingOwnTurns - (a.SkipActivationTurn ? 0 : 1), SkipActivationTurn = false } : a).ToArray());
            }
        }
        if (!s.Encounter.Turn.Extra) PerkRules.EndNormalTurn(s, actor);
        if (!s.Encounter.Turn.Extra) CombatTalents.EndNormalTurn(s, actor);
        if (!s.Encounter.Turn.Extra) CyberneticsCombat.EndNormalTurn(s, actor);
        if (!s.Encounter.Turn.Extra && (ConventionalMasteryRules.TracksMovement(s.Participant(actor).Profile) || PerkRules.TracksMovement(s.State, s.Participant(actor).Profile)))
            s.SetParticipant(actor, p => p with { LastTurnMovement = s.Encounter.Turn.MovementSpent });
        s.Event("turn_ended", actor);
        Next(s);
    }
    private static void Next(CombatSession s, bool resumeDivine = false)
    {
        var e = s.Encounter;
        if ((e.ExtraTurns?.Length ?? 0) > 0)
        {
            var actor = e.ExtraTurns![0]; s.Encounter = e with { ExtraTurns = e.ExtraTurns.Skip(1).ToArray() }; BeginTurn(s, actor, true); return;
        }
        if (e.NextIndex >= e.Order.Length)
        {
            var target = e.RoundTargetTime ?? s.Time + 10;
            RacialBoundaryRules.GuardCombat(s, target);
            TrwanieCombatRules.GuardBoundary(s, target);
            HartowanieCombatRules.GuardBoundary(s, target);
            s.Encounter = s.Encounter with { RoundDue = true, RoundTargetTime = target, Turn = null };
            s.State = s.State with { Encounters = s.State.Encounters!.Select(current => current.Id == s.Encounter.Id ? s.Encounter : current).ToArray() };
            if (s.Time < target) s.ApplyResource(null, new(ResourceAction.AdvanceTime, Seconds: target - s.Time, Reason: "Fronteira de rodada global do encontro"));
            if (s.State.Timeline?.Decision is not null)
            { s.Event("round_paused", message: "Relógio pausado na fronteira; resolva a decisão e continue sem repetir o turno."); return; }
            if (!resumeDivine)
            {
                Tick(s, TickUnit.GlobalRound);
                DebitAscensionRounds(s, e.Round);
            }
            if (!DivineMaintenanceBoundary.Process(s)) return;
            TrwanieCombatRules.AtBoundary(s);
            HartowanieCombatRules.AtBoundary(s);
            s.Encounter = s.Encounter with { Round = checked(e.Round + 1), NextIndex = 0, RoundDue = false, RoundTargetTime = null, Participants = s.Encounter.Participants.Select(p => p with { ReactionsUsed = 0, MindReacted = false, CrimsonRounds = Math.Max(0, p.CrimsonRounds - 1) }).ToArray() };
            s.Event("round_started", message: "Rodada global: +10 segundos, reações renovadas uma vez.");
            CyberneticsCombat.RoundStarted(s); BlastRules.Fade(s);
        }
        var index = s.Encounter.NextIndex; var next = s.Encounter.Order[index]; s.Encounter = s.Encounter with { NextIndex = index + 1 };
        BeginTurn(s, next, false);
    }
    // Apenas na virada concluída, depois de eventual decisão do relógio.
    private static void DebitAscensionRounds(CombatSession s, int round)
    {
        foreach (var participant in s.Encounter.Participants)
        {
            var id = participant.Profile.CharacterId;
            var sheet = s.Sheet(id);
            if (sheet.AscensionRound is not { } use || use.EncounterId != s.Encounter.Id || use.Round != round)
            {
                if (sheet.ConventionalAscensionActive == true || sheet.AscensionRound is { Debited: false })
                    throw new InvalidOperationException("ascension_round_not_recorded");
                continue;
            }
            var debited = AscensionBudgetRules.DebitRecordedRound(sheet, s.Encounter.Id, round);
            if (!debited.IsSuccess) throw new InvalidOperationException(debited.Error);
            sheet = debited.Value!;
            if (sheet.ConventionalAscensionActive == true)
            {
                var marked = AscensionBudgetRules.RecordActiveRound(sheet, s.Encounter.Id, checked(round + 1));
                if (!marked.IsSuccess) throw new InvalidOperationException(marked.Error);
                sheet = marked.Value!;
            }
            s.SetSheet(id, sheet);
        }
    }
    public static void ContinueRound(CombatSession s) => Next(s);
    public static void ChooseDivineMaintenance(CombatSession s, CombatChange c)
    {
        DivineMaintenanceBoundary.Choose(s, c);
        Next(s, resumeDivine: true);
    }
    public static void Delay(CombatSession s)
    {
        var e = s.Encounter; if (e.Turn!.Extra || e.Turn.Acted || e.NextIndex >= e.Order.Length) throw new InvalidOperationException("cannot_delay_turn");
        var actor = e.Turn.CharacterId; var order = e.Order.ToList(); var index = order.IndexOf(actor); order.RemoveAt(index); order.Add(actor);
        s.Encounter = e with { Order = order.ToArray(), NextIndex = index + 1 }; PerkRules.Delayed(s, actor, e.Turn.PerkMovement); BeginTurn(s, order[index], false); s.Event("turn_delayed", actor);
    }
    public static Result<bool> ValidateHeal(CampaignState state, Encounter e, CombatChange c)
    {
        var p = CombatValidation.Participant(state, e, c.ActorId!.Value); var heal = (p.Profile.Heals ?? []).FirstOrDefault(h => h.Id == c.HealId);
        if (heal is null || c.TargetId is null || !e.Participants.Any(x => x.Profile.CharacterId == c.TargetId)) return Result<bool>.Fail("combat_heal_unavailable");
        var cost = CombatValidation.Cost(e.Turn!, p, heal.Cost, heal.RequiresBody); if (!cost.IsSuccess) return cost;
        if (CombatMath.Distance(p.Profile.Position, CombatValidation.Participant(e, c.TargetId.Value).Profile.Position) > heal.RangeMetres) return Result<bool>.Fail("combat_target_out_of_range");
        var payment = CombatValidation.Payment(CombatValidation.Sheet(state, c.ActorId.Value), heal.EnergyPolicyIds, p.CrimsonRounds > 0, state); if (!payment.IsSuccess) return Result<bool>.Fail(payment.Error!);
        var health = HealthRules.Apply(CombatValidation.Sheet(state, c.TargetId.Value), new(HealthAction.Heal, heal.Amount, Method: heal.Method, ParcelIds: c.ParcelIds), "preview", state.Timeline?.Seconds ?? 0);
        return health.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Fail(health.Error!);
    }
    public static void Heal(CombatSession s, CombatChange c)
    {
        s.Require(ValidateHeal(s.State, s.Encounter, c)); var heal = s.Participant(c.ActorId!.Value).Profile.Heals!.Single(h => h.Id == c.HealId);
        s.SetSheet(c.ActorId.Value, CombatValidation.Payment(s.Sheet(c.ActorId.Value), heal.EnergyPolicyIds, s.Participant(c.ActorId.Value).CrimsonRounds > 0, s.State).Value!); s.Spend(heal.Cost); MasteryLearningAwards.Healed(s, c.ActorId.Value, heal);
        var before = s.Sheet(c.TargetId!.Value).CurrentHp; var amount = PerkRules.Treatment(s, c.TargetId.Value, heal);
        s.ApplyResource(c.TargetId, new(ResourceAction.Health, Health: new(HealthAction.Heal, amount, Method: heal.Method, ParcelIds: c.ParcelIds), Reason: heal.Source));
        s.SetSheet(c.TargetId.Value, VitalJournal.Credit(s.Sheet(c.TargetId.Value), s.CommandId.ToString("N"), VitalCause.Healing, c.ActorId.Value));
        if (s.Sheet(c.TargetId.Value).Resources!.Health!.Life == LifeState.Alive) s.SetParticipant(c.TargetId.Value, p => p with { DeathSuccesses = 0 });
        s.Event("heal", c.ActorId, c.TargetId, "Recuperação efetiva aplicada às parcelas autorizadas.", new(0, s.CommandId, s.Time, "heal", Effective: s.Sheet(c.TargetId.Value).CurrentHp!.Value - before!.Value));
    }
    public static void Recovery(CombatSession s, CombatChange c)
    {
        var recovery = (s.Encounter.Recoveries ?? []).FirstOrDefault(r => r.Id == c.RecoveryId) ?? throw new InvalidOperationException("combat_recovery_unavailable");
        s.ApplyResource(recovery.CharacterId, new(ResourceAction.Health, Health: new(HealthAction.Heal, recovery.Amount, ParcelIds: c.ParcelIds) { OwnAllocation = c.ParcelIds is { Length: > 0 } }, Reason: "Carmim: alocação explícita P06 pelo mestre"));
        s.SetSheet(recovery.CharacterId, VitalJournal.Credit(s.Sheet(recovery.CharacterId), s.CommandId.ToString("N"), VitalCause.Healing, recovery.CharacterId));
        s.Encounter = s.Encounter with { Recoveries = s.Encounter.Recoveries!.Where(r => r.Id != recovery.Id).ToArray() }; s.Event("recovery", target: recovery.CharacterId);
    }
    public static void End(CombatSession s, CombatChange c)
    {
        if (s.Encounter.Pending is not null) throw new InvalidOperationException("combat_resolution_pending");
        foreach (var participant in s.Encounter.Participants)
        {
            var id = participant.Profile.CharacterId;
            var settled = CombatAscensionRules.SettleEncounter(s.Sheet(id), s.Encounter.Id, s.Encounter.Round);
            if (!settled.IsSuccess) throw new InvalidOperationException(settled.Error);
            var sheet = settled.Value! with { AllocationLocked = false };
            s.SetSheet(id, sheet);
            foreach (var active in (sheet.Resources?.Arsenal?.Active ?? []).Where(a => a.Kind == RacialCapabilityKind.Cisza).ToArray())
                s.State = RacialArsenalCommands.End(s.State, id, active.Id);
        }
        foreach (var p in s.Encounter.Participants) s.SetSheet(p.Profile.CharacterId, CheckRules.NewScene(s.Sheet(p.Profile.CharacterId), s.Time));
        EnergyTalents.EndCombat(s);
        var ending = s.Encounter.Participants.Where(p => p.Trwanie is not null
            || s.Sheet(p.Profile.CharacterId).Resources?.Health is { Frozen: true, Trwanie: not null }).Select(p => p.Profile.CharacterId).ToArray();
        var snapshot = s.State with { Encounters = s.State.Encounters!.Select(e => e.Id == s.Encounter.Id ? s.Encounter : e).ToArray() };
        var trwanie = TrwanieCombatRules.EndEncounter(snapshot, s.Encounter);
        if (!trwanie.IsSuccess) throw new InvalidOperationException(trwanie.Error);
        s.State = trwanie.Value!;
        s.Encounter = CombatEngine.Find(s.State, s.Encounter.Id)!;
        foreach (var actor in ending) s.Event("trwanie_ended", actor, message: "trwanie_encounter_end");
        // Só depois da dívida da Trwanie: quem morre ao pagá-la não aprende como sobrevivente.
        MasteryLearningAwards.End(s);
        if (s.Encounter.ScopeId is { } scope) s.ApplyAsset(new(AssetAction.EndScope, Id: scope, Reason: "Encerramento do encontro: " + c.Reason));
        s.Encounter = s.Encounter with
        {
            Ended = true,
            Turn = null,
            Participants = s.Encounter.Participants.Select(p => p with { AwakeningAssist = null }).ToArray()
        };
        s.Event("encounter_ended", message: c.Reason!);
    }
}
