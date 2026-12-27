using Dualidade.Domain;

namespace Dualidade.Rules;

public static class ResourceTime
{
    public static Result<decimal> Rate(ActivityInterval interval)
    {
        var activity = interval.Activity;
        if (activity == ActivityKind.Watch)
        {
            if (interval.WatchAs is not (ActivityKind.Combat or ActivityKind.Everyday or ActivityKind.Repose)) return Result<decimal>.Fail("watch_activity_requires_ruling");
            activity = interval.WatchAs.Value;
        }
        return activity switch
        {
            ActivityKind.Combat => Result<decimal>.Success(0),
            ActivityKind.Everyday => Result<decimal>.Success(20),
            ActivityKind.Repose => Result<decimal>.Success(50),
            ActivityKind.Meditation => Result<decimal>.Success(80),
            ActivityKind.Sleep => Result<decimal>.Success(125),
            _ => Result<decimal>.Fail("invalid_rest_plan")
        };
    }
    public static Result<bool> ValidateRest(RestRequest request)
    {
        if (request.DurationSeconds <= 0 || request.Participants is null || request.Participants.Length == 0 || request.Participants.Length > 1000
            || request.Participants.Any(p => p is null) || request.Participants.Select(p => p.CharacterId).Distinct().Count() != request.Participants.Length) return Result<bool>.Fail("invalid_rest_plan");
        foreach (var person in request.Participants)
        {
            if (person.RecoveryMultiplier < 0 || person.Activities is null || person.Activities.Length is < 1 or > 1000 || person.Activities.Any(a => a is null || a.Renewed)
                || !Enum.IsDefined(person.Eligibility) || person.Conditions?.Length > 1000 || person.Food?.Length > 1000 || person.Accommodation?.Length > 1000 || person.ApprovalReason?.Length > 1000)
                return Result<bool>.Fail("invalid_rest_plan");
            decimal end = 0;
            foreach (var interval in person.Activities.OrderBy(a => a.StartOffset))
            {
                if (interval.StartOffset != end || interval.EndOffset <= interval.StartOffset || interval.EndOffset > request.DurationSeconds || !Enum.IsDefined(interval.Activity)) return Result<bool>.Fail("invalid_rest_intervals");
                var rate = Rate(interval); if (!rate.IsSuccess) return Result<bool>.Fail(rate.Error!); end = interval.EndOffset;
            }
            if (end != request.DurationSeconds) return Result<bool>.Fail("invalid_rest_intervals");
            if (!EligibilityValid(person.Eligibility, request.DurationSeconds, person.ApprovalReason)) return Result<bool>.Fail("rest_eligibility_required");
        }
        return Result<bool>.Success(true);
    }
    private static bool EligibilityValid(RestEligibility eligibility, decimal duration, string? reason) =>
        eligibility is RestEligibility.Undecided or RestEligibility.None || !string.IsNullOrWhiteSpace(reason)
        && duration >= (eligibility == RestEligibility.Long ? 28800 : 3600);
    private static Result<SheetState> RestoreUses(SheetState sheet, RestEligibility eligibility)
    {
        if (eligibility is not (RestEligibility.Short or RestEligibility.Long)) return Result<SheetState>.Success(sheet);
        bool Restore(RechargeKind kind) => kind is RechargeKind.Short or RechargeKind.Scene || kind == RechargeKind.Long && eligibility == RestEligibility.Long;
        return AscensionBudgetRules.RestoreApprovedRest(sheet with
        {
            VoxMasterBonusUsed = false,
            Talents = sheet.Talents.Select(t => Restore(t.RestRecharge) ? t with { RemainingUses = t.MaxUses, SpentAt = null } : t).ToArray(),
            Resources = sheet.Resources! with
            {
                Counters = (sheet.Resources!.Counters ?? []).Select(c => Restore(c.Recharge) ? c with { Value = c.Reset == CounterReset.Zero ? 0 : c.Maximum } : c).ToArray(),
                Imposition = eligibility == RestEligibility.Long && sheet.Resources!.Imposition is { } imposition
                    ? imposition with { Attempts = 0 } : sheet.Resources!.Imposition
            }
        }, eligibility);
    }
    private static RestUseResult[] UseSnapshot(SheetState sheet) => [
        .. (sheet.Resources!.Counters ?? []).Select(c => new RestUseResult("counter:" + c.Id, c.Name, c.Value, c.Value, c.KnownToController)),
        .. (sheet.Resources!.Imposition is { } imposition ? new[] { new RestUseResult("imposition:attempts", "Imposição — tentativas", imposition.Attempts, imposition.Attempts, false) } : Array.Empty<RestUseResult>()),
        .. sheet.Talents.Where(t => t.MaxUses is not null).Select(t => new RestUseResult("talent:" + t.DefinitionId, t.DefinitionId, t.RemainingUses, t.RemainingUses, true)),
        .. (VoxRules.IsMaster(sheet) || sheet.VoxMasterBonusUsed ? new[] { new RestUseResult("mastery:vox-bonus", "Vox — ação bônus de Mestre", sheet.VoxMasterBonusUsed ? 0 : 1, sheet.VoxMasterBonusUsed ? 0 : 1, true) } : Array.Empty<RestUseResult>())];
    private static RestParticipantResult UsesAt(CampaignState state, RestParticipantResult result)
    {
        var current = UseSnapshot(state.Characters.Single(c => c.Id == result.CharacterId).Sheet!);
        return result with { Uses = (result.Uses ?? []).Select(u => u with { After = current.FirstOrDefault(c => c.Id == u.Id)?.After ?? u.After }).ToArray() };
    }
    private static void SetSheet(CampaignState state, Guid id, SheetState sheet)
    { var index = state.Characters.FindIndex(c => c.Id == id); state.Characters[index] = state.Characters[index] with { Sheet = CorrosionRules.Reconcile(state.Characters[index].Sheet!, sheet) }; }
    // ADR 0014: encerrar forma convencional confirmada antes de iniciar/retomar descanso.
    // Assimilação e forma desconhecida não são convertidas em forma convencional inativa.
    private static Result<bool> EndAscensionsForRest(CampaignState state, RestParticipantPlan[] plans)
    {
        foreach (var person in plans)
        {
            var sheet = state.Characters.FirstOrDefault(c => c.Id == person.CharacterId)?.Sheet;
            if (sheet?.ConventionalAscensionActive != true) continue;
            var ended = AscensionBudgetRules.EndConventionalAscension(sheet);
            if (!ended.IsSuccess) return Result<bool>.Fail(ended.Error!);
            SetSheet(state, person.CharacterId, ended.Value!);
        }
        return Result<bool>.Success(true);
    }
    private static RestRecord? Active(CampaignState state) => (state.Timeline!.Rests ?? []).FirstOrDefault(r => r.Id == state.Timeline.ActiveRestId);
    private static CampaignState ReplaceRest(CampaignState state, RestRecord rest) => state with
    {
        Timeline = state.Timeline! with
        {
            Rests = [.. (state.Timeline.Rests ?? []).Where(r => r.Id != rest.Id), rest]
        }
    };
    public static Result<CampaignState> Apply(CampaignState state, Guid commandId, ResourceChange change)
    {
        if (string.IsNullOrWhiteSpace(change.Reason)) return Result<CampaignState>.Fail("reason_required");
        var timeline = state.Timeline!;
        switch (change.Action)
        {
            case ResourceAction.AdvanceTime:
                if (timeline.ActiveRestId is not null) return Result<CampaignState>.Fail("rest_in_progress");
                if (change.Seconds <= 0) return Result<CampaignState>.Fail("invalid_game_time");
                return Advance(state, checked(timeline.Seconds + change.Seconds), commandId) is { IsSuccess: true } advanced ? Result<CampaignState>.Success(CheckRules.SceneByTime(advanced.Value!)) : Advance(state, checked(timeline.Seconds + change.Seconds), commandId);
            case ResourceAction.Rest:
                if (timeline.ActiveRestId is not null || timeline.Decision is not null) return Result<CampaignState>.Fail("time_decision_pending");
                if (change.Rest is null) return Result<CampaignState>.Fail("invalid_rest_plan");
                var valid = ValidateRest(change.Rest); if (!valid.IsSuccess) return Result<CampaignState>.Fail(valid.Error!);
                var results = new List<RestParticipantResult>();
                foreach (var person in change.Rest.Participants)
                {
                    var sheet = state.Characters.FirstOrDefault(c => c.Id == person.CharacterId)?.Sheet;
                    if (sheet?.Resources is null || sheet.CurrentEnergy is null) return Result<CampaignState>.Fail("resources_not_initialized");
                    if (sheet.Resources.Health!.Life == LifeState.Dead) return Result<CampaignState>.Fail("dead_cannot_rest");
                    results.Add(new(person.CharacterId, sheet.CurrentEnergy.Value, sheet.CurrentEnergy.Value, sheet.CurrentHp, sheet.CurrentHp, true, false, UseSnapshot(sheet)));
                }
                var renewed = EnergyTalents.Renew(state, EnergyTalents.Settling(state, change.Rest.Participants)); if (!renewed.IsSuccess) return Result<CampaignState>.Fail(renewed.Error!);
                var restPlans = renewed.Value!;
                var ended = EndAscensionsForRest(state, restPlans);
                if (!ended.IsSuccess) return Result<CampaignState>.Fail(ended.Error!);
                var rest = new RestRecord(commandId, timeline.Seconds, checked(timeline.Seconds + change.Rest.DurationSeconds), RestStatus.Active, restPlans, results.ToArray());
                state = ReplaceRest(state, rest); state = state with { Timeline = state.Timeline! with { ActiveRestId = commandId } };
                return Advance(state, rest.TargetEnd, commandId);
            case ResourceAction.ContinueRest:
                var active = Active(state);
                if (active is null || change.RestId != active.Id) return Result<CampaignState>.Fail("rest_not_active");
                if (timeline.Decision is not null) return Result<CampaignState>.Fail("time_decision_pending");
                var resumed = EndAscensionsForRest(state, active.Plans);
                if (!resumed.IsSuccess) return Result<CampaignState>.Fail(resumed.Error!);
                return Advance(ReplaceRest(state, active with { Status = RestStatus.Active }), active.TargetEnd, commandId);
            case ResourceAction.CancelRest:
                var cancelled = Active(state);
                if (cancelled is null || cancelled.Id != change.RestId) return Result<CampaignState>.Fail("rest_not_active");
                state = ReplaceRest(state, cancelled with { Status = RestStatus.Cancelled, Results = ResultsAt(state, cancelled) });
                return Result<CampaignState>.Success(state with { Timeline = state.Timeline! with { ActiveRestId = null } });
            case ResourceAction.ResolveDecision:
                var decision = timeline.Decision;
                if (decision is null) return Result<CampaignState>.Fail("time_decision_not_pending");
                var effect = (timeline.Effects ?? []).FirstOrDefault(e => e.Id == decision.EffectId);
                if (effect is null) return Result<CampaignState>.Fail("invalid_timed_effect");
                if (change.Approve)
                {
                    var processed = ProcessEffect(state, effect, true, commandId); if (!processed.IsSuccess) return processed; state = processed.Value!;
                }
                else
                {
                    if (effect.RacialInstanceId is not null) return Result<CampaignState>.Fail("racial_end_required");
                    if (effect.ManifestationInstanceId is not null) return Result<CampaignState>.Fail("manifestation_end_required");
                    state = RemoveEffect(state, effect.Id);
                }
                return Result<CampaignState>.Success(state with { Timeline = state.Timeline! with { Decision = null } });
            case ResourceAction.ApproveRestUses:
                var completed = (timeline.Rests ?? []).FirstOrDefault(r => r.Id == change.RestId && r.Status == RestStatus.Completed);
                if (completed is null || change.Approvals is null || change.Approvals.Length == 0 || change.Approvals.Any(a => a is null)
                    || change.Approvals.Select(a => a.CharacterId).Distinct().Count() != change.Approvals.Length) return Result<CampaignState>.Fail("invalid_rest_approval");
                var approvals = completed.Results.ToArray(); var plans = completed.Plans.ToArray();
                foreach (var approval in change.Approvals)
                {
                    var index = Array.FindIndex(approvals, r => r.CharacterId == approval.CharacterId);
                    if (index < 0 || approvals[index].UsesDecided || approval.Eligibility == RestEligibility.Undecided || !Enum.IsDefined(approval.Eligibility)
                        || !EligibilityValid(approval.Eligibility, completed.TargetEnd - completed.Start, approval.Reason)) return Result<CampaignState>.Fail("invalid_rest_approval");
                    var sheet = state.Characters.Single(c => c.Id == approval.CharacterId).Sheet!;
                    var restored = RestoreUses(sheet, approval.Eligibility);
                    if (!restored.IsSuccess) return Result<CampaignState>.Fail(restored.Error!);
                    SetSheet(state, approval.CharacterId, restored.Value!);
                    approvals[index] = UsesAt(state, approvals[index] with { UsesPending = false, UsesDecided = true });
                    var p = Array.FindIndex(plans, p => p.CharacterId == approval.CharacterId);
                    plans[p] = plans[p] with { Eligibility = approval.Eligibility, ApprovalReason = approval.Reason };
                }
                return Result<CampaignState>.Success(ReplaceRest(state, completed with { Plans = plans, Results = approvals }));
            default: return Result<CampaignState>.Fail("invalid_resource_command");
        }
    }
    private static RestParticipantResult[] ResultsAt(CampaignState state, RestRecord record) => record.Results.Select(r =>
    {
        var sheet = state.Characters.Single(c => c.Id == r.CharacterId).Sheet!;
        return UsesAt(state, r with { AfterEnergy = sheet.CurrentEnergy ?? 0, AfterHp = sheet.CurrentHp });
    }).ToArray();
    private static CampaignState RemoveEffect(CampaignState state, string id) => state with { Timeline = state.Timeline! with { Effects = (state.Timeline.Effects ?? []).Where(e => e.Id != id).ToArray() } };
    private static Result<CampaignState> ProcessEffect(CampaignState state, TimedResourceEffect effect, bool authorized, Guid commandId)
    {
        var now = state.Timeline!.Seconds;
        if (effect.Kind == TimedEffectKind.Maintenance && effect.NextMaintenanceAt <= now && (effect.ExpiresAt is null || effect.ExpiresAt > now))
        {
            var competing = (state.Timeline.Effects ?? []).Where(due => due.CharacterId == effect.CharacterId && due.Kind == TimedEffectKind.Maintenance
                && due.NextMaintenanceAt <= now && (due.ExpiresAt is null || due.ExpiresAt > now)).ToArray();
            if (competing.Length > 1 && competing.Any(due => due.RacialInstanceId is not null))
                return Result<CampaignState>.Fail("racial_maintenance_order_requires_arbitration");
        }
        if (effect.RacialInstanceId is not null) return RacialArsenalExecution.ProcessEffect(state, effect, commandId);
        if (effect.ManifestationInstanceId is not null || effect.Kind == TimedEffectKind.ManifestationExpiry)
        {
            if (!ManifestationScheduleRules.Matches(state, effect)) return Result<CampaignState>.Fail("invalid_manifestation_schedule");
            if (now >= effect.ExpiresAt)
                return AssetEngine.EndLifecycleInstance(state, commandId, effect.ManifestationInstanceId!, "Expiração da agenda fixada");
        }
        if (effect.Kind == TimedEffectKind.PropertyExpiry)
        {
            var before = state.Characters.FirstOrDefault(c => c.Id == effect.CharacterId)?.Sheet;
            var restored = PropertyRules.Change(state, effect.PropertyId!, PropertyAction.Erase, null, null, true);
            if (!restored.IsSuccess) return restored;
            var after = restored.Value!.Characters.FirstOrDefault(c => c.Id == effect.CharacterId)?.Sheet;
            if (!authorized && before?.CurrentHp > 0 && after?.CurrentHp == 0) return Result<CampaignState>.Fail("time_decision_required");
            return restored;
        }
        var sheet = state.Characters.Single(c => c.Id == effect.CharacterId).Sheet!;
        if (!authorized && effect.Dangerous) return Result<CampaignState>.Fail("time_decision_required");
        if (effect.Kind == TimedEffectKind.Decision) return authorized ? Result<CampaignState>.Success(RemoveEffect(state, effect.Id)) : Result<CampaignState>.Fail("time_decision_required");
        if (effect.Kind == TimedEffectKind.ModifierExpiry)
        {
            var changed = SheetRules.Change(sheet, new(SheetAction.ExpireModifier, ModifierId: effect.ModifierId), true,
                state.TalentCatalog ?? [], state.MasteryRankCosts, [.. SheetCatalog.Masteries, .. state.MasteryCatalog ?? []]);
            if (!changed.IsSuccess) return Result<CampaignState>.Fail(changed.Error!);
            if (!authorized && sheet.CurrentHp > 0 && changed.Value!.CurrentHp == 0) return Result<CampaignState>.Fail("time_decision_required");
            SetSheet(state, effect.CharacterId, changed.Value!); return Result<CampaignState>.Success(RemoveEffect(state, effect.Id));
        }
        if (now >= effect.ExpiresAt) return Result<CampaignState>.Success(RemoveEffect(state, effect.Id));
        var policy = effect.PinnedPolicy ?? (sheet.Resources!.Policies ?? []).FirstOrDefault(p => p.Id == effect.PolicyId);
        if (policy is null) return Result<CampaignState>.Fail("energy_policy_unavailable");
        var payment = EnergyRules.Pay(state, sheet, effect.MaintenanceGroup ?? [policy], effect.MaintenanceGroup is not null, now);
        if (!payment.IsSuccess)
        {
            if ((payment.Error is "insufficient_energy" or "energy_limit_exceeded") && state.Assets is { } assets
                && (assets.Instances ?? []).Any(i => i.Id == effect.ManifestationInstanceId && RelicReleaseRules.IsRoot(assets, i)))
                return AssetEngine.EndLifecycleInstance(state, commandId, effect.ManifestationInstanceId!, "Manutenção de Liberação inviável: " + payment.Error);
            if ((payment.Error is "insufficient_energy" or "energy_limit_exceeded")
                && (state.Assets?.Instances ?? []).Any(i => i.Id == effect.ManifestationInstanceId && VoxOriginalSustainedRules.IsSustained(i)))
                return AssetEngine.Apply(state, commandId, new(AssetAction.EndManifestation, Id: effect.ManifestationInstanceId,
                    Reason: "Manutenção de Vox 0 inviável: " + payment.Error));
            return Result<CampaignState>.Fail(payment.Error!);
        }
        if (!authorized && (payment.Value!.VitalCost > 0 || sheet.CurrentHp > 0 && payment.Value.Sheet.CurrentHp == 0)) return Result<CampaignState>.Fail("time_decision_required");
        if (effect.ExpiresAt is null && (effect.IntervalSeconds > decimal.MaxValue - now || now + effect.IntervalSeconds <= now))
            return Result<CampaignState>.Fail("invalid_manifestation_schedule");
        SetSheet(state, effect.CharacterId, payment.Value!.Sheet);
        state = state with { Timeline = state.Timeline with { Effects = (state.Timeline.Effects ?? []).Select(e => e.Id == effect.Id ? e with { NextMaintenanceAt = checked(now + e.IntervalSeconds) } : e).ToArray() } };
        return Result<CampaignState>.Success(state);
    }
    public static Result<CampaignState> Advance(CampaignState state, decimal end, Guid commandId)
    {
        state = state with { Characters = state.Characters.ToList() };
        if (state.Timeline!.Decision is not null) return Result<CampaignState>.Fail("time_decision_pending");
        if ((state.Timeline.Effects ?? []).Any(e => e.ExpiresAt is null && (e.RacialInstanceId is not null
                ? !RacialArsenalExecution.Matches(state, e) : e.ManifestationInstanceId is null || !ManifestationScheduleRules.Matches(state, e))))
            return Result<CampaignState>.Fail("invalid_manifestation_schedule");
        state = VoxOriginalSustainedRules.Reconcile(state, commandId);
        var iterations = 0;
        while (state.Timeline!.Seconds < end || (state.Timeline.Effects ?? []).Any(e => e.ExpiresAt <= state.Timeline.Seconds || e.NextMaintenanceAt <= state.Timeline.Seconds))
        {
            if (++iterations > 100000) return Result<CampaignState>.Fail("time_advance_too_complex");
            var now = state.Timeline.Seconds; var next = end;
            var effects = state.Timeline.Effects ?? [];
            foreach (var effect in effects)
            {
                if (effect.ExpiresAt is { } expiry) next = Math.Min(next, expiry);
                if (effect.NextMaintenanceAt is { } at && (effect.ExpiresAt is null || at < effect.ExpiresAt)) next = Math.Min(next, at);
            }
            foreach (var seal in state.Assets?.CapabilitySeals ?? [])
                if (seal.ExpiresAt is { } expiry && expiry > now && seal.ReleasedAt is null) next = Math.Min(next, expiry);
            var needsRound = state.Characters.Any(c => c.Sheet?.Resources is { } r && (RacialBoundaryRules.NeedsRounds(c.Sheet!) || (r.ManifestationOverloads ?? []).Any(o => o.Accumulations > 0 || o.UsedThisRound) || r.ActedThisRound || r.PassiveWindowRound is not null));
            var round = needsRound ? checked((Numbers.Floor(now / 10) + 1) * 10) : end;
            if (needsRound) next = Math.Min(next, round);
            var racialGuard = RacialBoundaryRules.Guard(state, now, next);
            if (!racialGuard.IsSuccess) return Result<CampaignState>.Fail(racialGuard.Error!);
            var rest = Active(state);
            if (rest is not null)
            {
                foreach (var person in rest.Plans)
                    foreach (var segment in person.Activities)
                        if (rest.Start + segment.EndOffset > now) next = Math.Min(next, rest.Start + segment.EndOffset);
                if (next > now)
                {
                    foreach (var person in rest.Plans)
                    {
                        var interval = person.Activities.Single(i => rest.Start + i.StartOffset <= now && rest.Start + i.EndOffset >= next);
                        var rate = Rate(interval); if (!rate.IsSuccess) return Result<CampaignState>.Fail(rate.Error!);
                        var sheet = state.Characters.Single(c => c.Id == person.CharacterId).Sheet!;
                        var derived = EnergyRules.Derive(sheet); if (!derived.IsSuccess) return Result<CampaignState>.Fail(derived.Error!);
                        var balance = sheet.CurrentEnergy!.Value;
                        var talentFactor = ReviewedReposeRecovery.Factor(state, sheet, interval) * EnergyTalents.RestFactor(state, sheet, interval);
                        var units = checked(sheet.Resources!.RecoveryRemainder + derived.Value!.Reserve * rate.Value * (next - now) * person.RecoveryMultiplier * talentFactor * PerkRules.Meditation(state, person.CharacterId, interval));
                        var gain = Numbers.Floor(units / EnergyRules.RecoveryDenominator);
                        var reachesCap = units >= (derived.Value.Reserve - balance) * EnergyRules.RecoveryDenominator;
                        var after = reachesCap ? derived.Value.Reserve : Math.Min(derived.Value.Reserve, balance + gain);
                        sheet = sheet with { CurrentEnergy = after, Resources = sheet.Resources with { RecoveryRemainder = after >= derived.Value.Reserve ? 0 : units - gain * EnergyRules.RecoveryDenominator } };
                        SetSheet(state, person.CharacterId, sheet);
                    }
                }
            }
            state = state with { Timeline = state.Timeline with { Seconds = next } };
            if (needsRound && next == round)
                foreach (var character in state.Characters.ToArray())
                    if (character.Sheet?.Resources is { } resources)
                        SetSheet(state, character.Id, character.Sheet with { Resources = EnergyRules.NextRound(resources) });
            if (needsRound && next == round)
            {
                var racial = RacialBoundaryRules.Tick(state, next);
                if (!racial.IsSuccess) return racial;
                state = racial.Value!;
            }
            state = VoxOriginalSustainedRules.Reconcile(state, commandId);
            var due = (state.Timeline!.Effects ?? []).Where(e => e.ExpiresAt <= next || e.NextMaintenanceAt <= next).OrderBy(e => e.ExpiresAt <= next ? 0 : 1).ThenBy(e => e.Id, StringComparer.Ordinal).ToArray();
            // Fronteira atômica: nenhuma cobrança ganha prioridade implícita se outra falhar no mesmo instante.
            var frontier = state with { Characters = state.Characters.ToList() };
            foreach (var effect in due)
            {
                if ((frontier.Assets?.Instances ?? []).Any(i => i.Id == effect.ManifestationInstanceId
                    && i.Status == InstanceStatus.Ended && (VoxOriginalSustainedRules.IsSustained(i)
                        || i.BondId is not null && !(frontier.Timeline!.Effects ?? []).Any(e => e.Id == effect.Id)))) continue;
                var changed = ProcessEffect(frontier, effect, false, commandId);
                if (!changed.IsSuccess) return Pause(state, effect, changed.Error!);
                frontier = changed.Value!;
            }
            state = RacialCapabilityRules.Reconcile(VoxOriginalPassiveRules.Reconcile(frontier, commandId));
            if (next == end && !(state.Timeline!.Effects ?? []).Any(e => e.ExpiresAt <= next || e.NextMaintenanceAt <= next)) break;
        }
        var completed = Active(state);
        if (completed is not null && state.Timeline!.Seconds >= completed.TargetEnd)
        {
            var results = ResultsAt(state, completed);
            for (var i = 0; i < results.Length; i++)
            {
                var plan = completed.Plans.Single(p => p.CharacterId == results[i].CharacterId);
                if (plan.Eligibility != RestEligibility.Undecided)
                {
                    var sheet = state.Characters.Single(c => c.Id == plan.CharacterId).Sheet!;
                    var restored = RestoreUses(sheet, plan.Eligibility);
                    if (!restored.IsSuccess) return Result<CampaignState>.Fail(restored.Error!);
                    SetSheet(state, plan.CharacterId, restored.Value!);
                    results[i] = UsesAt(state, results[i] with { UsesPending = false, UsesDecided = true });
                }
            }
            state = ReplaceRest(state, completed with { Status = RestStatus.Completed, Results = results });
            state = state with { Timeline = state.Timeline! with { ActiveRestId = null } };
        }
        return Result<CampaignState>.Success(RacialCapabilityRules.Reconcile(VoxOriginalPassiveRules.Reconcile(state, commandId)));
    }
    private static Result<CampaignState> Pause(CampaignState state, TimedResourceEffect effect, string reason)
    {
        state = state with { Timeline = state.Timeline! with { Decision = new(effect.Id, effect.CharacterId, state.Timeline.Seconds, reason) } };
        var rest = Active(state);
        if (rest is not null) state = ReplaceRest(state, rest with
        {
            Status = RestStatus.Paused,
            Results = ResultsAt(state, rest),
            Plans = rest.Plans.Select(p => p with { Interrupted = true, Eligibility = RestEligibility.Undecided, ApprovalReason = "" }).ToArray()
        });
        return Result<CampaignState>.Success(state);
    }
    public static TimelineView Project(CampaignState state, Guid actor, bool gm)
    {
        var timeline = state.Timeline ?? new();
        bool Authorized(Guid id) => state.Characters.Any(c => c.Id == id && (gm || state.Access.Any(a => a.CharacterId == id && a.UserId == actor && a.Control)));
        return new(timeline.Seconds, (timeline.Rests ?? []).Select(r => new RestResultView(r.Id, r.Start, r.TargetEnd, r.Status,
            r.Results.Where(p => Authorized(p.CharacterId)).Select(p => p with { Uses = (p.Uses ?? []).Where(u => gm || u.KnownToController).ToArray() }).ToArray()))
            .Where(r => r.Results.Length > 0).ToArray(), gm ? new(timeline.Effects ?? [], timeline.Decision, timeline.Rests ?? []) : null);
    }
}
