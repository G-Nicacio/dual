using Dualidade.Domain;

namespace Dualidade.Rules;

public static class RegenerationCombatRules
{
    private static decimal? Control(SheetState sheet, Participant p) => p.CrimsonRounds > 0 ? Math.Max(EnergyRules.Derive(sheet).Value!.Control, RacialCapabilityRules.Doskonalosc(sheet) ? 1 : .95m) : null;
    public static RegenerationRequest MaximumRequest(SheetState sheet, decimal maximum) => new(maximum,
        (sheet.Resources?.Health?.Parcels ?? []).Where(RegenerationRules.Eligible).OrderBy(p => RegenerationRules.Origin(p) == RecoveryOrigin.Divine ? 3 : 1)
            .ThenBy(p => p.GameTime).ThenBy(p => p.Id, StringComparer.Ordinal).Select(p => p.Id).ToArray(), []);
    public static Result<RegenerationQuote> Quote(CampaignState state, Encounter e, CombatChange c)
    {
        if (c.ActorId is not { } actor || c.Regeneration is not { } request) return Result<RegenerationQuote>.Fail("invalid_regeneration_request");
        var rank = RegenerationRules.Bind(state, e, actor); if (!rank.IsSuccess) return Result<RegenerationQuote>.Fail(rank.Error!);
        var p = e.Participants.Single(p => p.Profile.CharacterId == actor); var sheet = CombatValidation.Sheet(state, actor);
        var mode = c.Action == CombatAction.Regenerate ? RegenerationMode.Deliberate : e.RegenerationWindow!.Mode;
        if (mode == RegenerationMode.Expert)
        {
            var candidate = ExpertSheet(sheet, e.RegenerationWindow!, state.Timeline?.Seconds ?? 0, state);
            if (!candidate.IsSuccess) return Result<RegenerationQuote>.Fail(candidate.Error!); sheet = candidate.Value!;
        }
        var quote = RegenerationRules.Quote(sheet, rank.Value, p.Profile.Regeneration!.Id, mode, request, Control(sheet, p), state.Timeline?.Seconds ?? 0, state);
        if (quote.IsSuccess && mode == RegenerationMode.Expert && quote.Value!.HealedHp <= Math.Max(0, e.RegenerationWindow!.Damage!.Final - CombatValidation.Sheet(state, actor).CurrentHp!.Value))
            return Result<RegenerationQuote>.Fail("regeneration_expert_insufficient");
        return quote;
    }
    public static Result<bool> Validate(CampaignState state, Encounter e, CombatChange c)
    {
        if (c.ActorId is not { } actor || !e.Participants.Any(p => p.Profile.CharacterId == actor)
            || c != new CombatChange(c.Action, Reason: c.Reason, EncounterId: c.EncounterId, ActorId: actor, Regeneration: c.Regeneration,
                RegenerationWindowId: c.RegenerationWindowId, RegenerationAccepted: c.RegenerationAccepted, PhysicalRolls: c.PhysicalRolls, UseTalent: c.UseTalent && c.Action == CombatAction.Regenerate)) return Result<bool>.Fail("invalid_regeneration_request");
        if (!e.Started || e.Ended || e.RoundDue || state.Timeline?.Decision is not null || state.Table?.Paused == true)
            return Result<bool>.Fail("combat_resolution_pending");
        if (c.Action == CombatAction.ResolveRegeneration)
        {
            if (e.RegenerationWindow is not { } w || w.Id != c.RegenerationWindowId || w.ActorId != actor || c.RegenerationAccepted is null)
                return Result<bool>.Fail("regeneration_window_unavailable");
            if (c.PhysicalRolls is not null && w.Mode != RegenerationMode.Vital) return Result<bool>.Fail("invalid_physical_rolls");
            if (c.RegenerationAccepted == false) return c.Regeneration is null ? PhysicalSurvival(state, actor, c, w.Mode == RegenerationMode.Vital) : Result<bool>.Fail("invalid_regeneration_request");
            var quote = Quote(state, e, c);
            // A opção vital insuficiente segue a sobrevivência, sem cobrar ou curar parcialmente a taxa fixa.
            return quote.IsSuccess || w.Mode == RegenerationMode.Vital && Unaffordable(quote.Error)
                ? PhysicalSurvival(state, actor, c, !quote.IsSuccess) : Result<bool>.Fail(quote.Error!);
        }
        if (c.PhysicalRolls is not null) return Result<bool>.Fail("invalid_physical_rolls");
        if (e.RegenerationWindow is not null || e.Pending is not null || e.DivineMaintenance is not null || state.Arena?.Instance?.Trajectory is not null
            || e.Turn?.CharacterId != actor || c.RegenerationWindowId is not null || c.RegenerationAccepted is not null)
            return Result<bool>.Fail("combat_resolution_pending");
        var p = CombatValidation.Participant(state, e, actor); var sheet = CombatValidation.Sheet(state, actor);
        if (!CombatValidation.Living(sheet)) return Result<bool>.Fail("combat_action_impossible");
        if (c.UseTalent && !TalentEffects.Ready(state, sheet, TalentEffectKind.FreeRegeneration)) return Result<bool>.Fail("talent_use_unavailable");
        var cost = CombatValidation.Cost(e.Turn!, p, c.UseTalent ? CombatCost.Free : CombatCost.Bonus); if (!cost.IsSuccess) return cost;
        var result = Quote(state, e, c); return result.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Fail(result.Error!);
    }
    private static Result<bool> PhysicalSurvival(CampaignState state, Guid actor, CombatChange c, bool survival)
    {
        if (c.PhysicalRolls is null) return Result<bool>.Success(true);
        var sheet = CombatValidation.Sheet(state, actor); var health = sheet.Resources!.Health!;
        return survival && health.Life == LifeState.Dying && health.DeathFailures < CombatTurns.DeathFailureLimit(sheet, state)
            && c.PhysicalRolls is [{ Sides: 20, Value: >= 1 and <= 20 }]
            ? Result<bool>.Success(true) : Result<bool>.Fail("invalid_physical_rolls");
    }
    private static bool Unaffordable(string? error) => error is "regeneration_fixed_cost_unaffordable" or "regeneration_nothing_recoverable" or "insufficient_energy" or "energy_limit_exceeded";
    public static void Deliberate(CombatSession s, CombatChange c)
    {
        s.Require(Validate(s.State, s.Encounter, c)); var actor = c.ActorId!.Value;
        var p = s.Participant(actor); var sheet = s.Sheet(actor); var rank = RegenerationRules.Bind(s.State, s.Encounter, actor).Value;
        var result = RegenerationRules.Apply(sheet, rank, p.Profile.Regeneration!.Id, RegenerationMode.Deliberate, c.Regeneration!, s.CommandId.ToString("N"), s.Time, Control(sheet, p), s.State);
        if (!result.IsSuccess) throw new InvalidOperationException(result.Error);
        s.SetSheet(actor, result.Value!); if (c.UseTalent) TalentEffects.Spend(s, actor, TalentEffectKind.FreeRegeneration); s.Spend(c.UseTalent ? CombatCost.Free : CombatCost.Bonus); RestoreAnatomy(s, actor); s.Event("regeneration_deliberate", actor);
    }
    private static void RestoreAnatomy(CombatSession s, Guid actor)
    {
        var injuries = s.Sheet(actor).Resources!.Health!.Injuries ?? [];
        var recovered = injuries.Where(i => i.Regeneration?.Reconstructed == true).Select(i => i.Region).Distinct().ToArray();
        s.SetParticipant(actor, p => p with
        {
            DeathSuccesses = s.Sheet(actor).Resources!.Health!.Life == LifeState.Alive ? 0 : p.DeathSuccesses,
            Anatomy = (p.Anatomy ?? []).Select(r => recovered.Contains(r.Id) && !r.Neurological
                && !injuries.Any(i => i.Region == r.Id && i.Regeneration?.Reconstructed != true) ? r with { Functional = true, Severity = 0 } : r).ToArray()
        });
    }
    public static bool AtEndTurn(CombatSession s, bool wasLiving, bool wasResurgenceAwakening)
    {
        var t = s.Encounter.Turn!; var actor = t.CharacterId; if (t.Extra) return false;
        var bound = RegenerationRules.Bind(s.State, s.Encounter, actor); if (!bound.IsSuccess) return false;
        var sheet = s.Sheet(actor); var health = sheet.Resources!.Health!;
        if (health.Life == LifeState.Dead || health.Life == LifeState.Dying && health.DeathFailures >= CombatTurns.DeathFailureLimit(sheet, s.State)) return false;
        if (health.Life == LifeState.Dying)
        {
            s.Encounter = s.Encounter with { RegenerationWindow = new(s.CommandId.ToString("N") + ":vital", actor, RegenerationMode.Vital, wasLiving, wasResurgenceAwakening) };
            s.Event("regeneration_vital_window", actor); return true;
        }
        if (sheet.RacialIdentity?.Origin != RacialOrigin.PureDemon || sheet.CurrentHp >= SheetRules.HpMaximum(sheet)) return false;
        var req = MaximumRequest(sheet, SheetRules.HpMaximum(sheet));
        var result = RegenerationRules.Apply(sheet, bound.Value, s.Participant(actor).Profile.Regeneration!.Id, RegenerationMode.Automatic, req,
            $"normal:{s.Encounter.Id}:{s.Encounter.Round}:{actor}", s.Time, Control(sheet, s.Participant(actor)), s.State);
        if (!result.IsSuccess)
        {
            if (Unaffordable(result.Error) || result.Error == "regeneration_already_resolved") return false;
            throw new InvalidOperationException(result.Error);
        }
        s.SetSheet(actor, result.Value!); s.Event("regeneration_automatic", actor); return false;
    }
    // Sangramento tem ordem decidida: dano primeiro, depois as reações e a regeneração (parecer de 26/12, 4.2).
    // Outros danos periódicos da mesma fronteira seguem com o mestre.
    public static void GuardEndTurn(CombatSession s)
    {
        var turn = s.Encounter.Turn!;
        if (!turn.Extra && (s.Sheet(turn.CharacterId).RacialIdentity?.Origin == RacialOrigin.PureDemon || s.Sheet(turn.CharacterId).Resources?.Health?.Life == LifeState.Dying)
            && RegenerationRules.Bind(s.State, s.Encounter, turn.CharacterId).IsSuccess
            && (s.Participant(turn.CharacterId).Conditions ?? []).Any(c => c.Unit == TickUnit.TargetTurn && c.DefinitionId != "bleeding" && (c.PeriodicHpFraction > 0 || c.VoxPeriodicMagnitude > 0)))
            throw new InvalidOperationException("regeneration_boundary_requires_arbitration");
    }
    private static Result<SheetState> ExpertSheet(SheetState before, RegenerationWindow w, decimal at, CampaignState state)
    {
        var impact = CombatImpactRules.ApplyBody(before, w.Damage!, w.ImpactId!, at, w.Critical, w.Sources, campaign: state);
        if (!impact.IsSuccess) return Result<SheetState>.Fail(impact.Error!);
        var sheet = impact.Value!.Sheet; var health = sheet.Resources!.Health!;
        // Candidato conjunto: só pode ser confirmado se cura - excedente >0.
        // Nesse caso todo o golpe cabe no HP sustentado pela regeneração, sem curar overkill.
        var entries = (health.Parcels ?? []).ToList();
        for (var i = 0; i < impact.Value.Components.Length; i++)
        {
            var c = impact.Value.Components[i]; if (c.Overkill <= 0) continue;
            var id = w.ImpactId + ":" + i; var index = entries.FindIndex(p => p.Id == id);
            if (index >= 0) entries[index] = entries[index] with { Applied = entries[index].Applied + c.Overkill, Remaining = entries[index].Remaining + c.Overkill };
            else entries.Add(new(id, c.Resolved.Type == DamageType.Solar ? HealthParcelKind.Solar : c.Resolved.Type == DamageType.Cursed ? HealthParcelKind.Cursed : HealthParcelKind.Conventional,
                "Combate " + w.ImpactId, c.Overkill, c.Overkill, c.Resolved.Restrictions, at, new(w.ImpactId!, c.Resolved.Type, c.Resolved.Direct, c.Source)));
        }
        sheet = sheet with { Resources = sheet.Resources with { Health = health with { Life = LifeState.Alive, Parcels = entries.ToArray() } } };
        // Sustentado pela regeneração, o golpe inteiro é efetivo e não houve queda.
        return Result<SheetState>.Success(VitalJournal.Amend(sheet, w.ImpactId!, VitalCause.Damage, f => f with
        {
            Change = w.Damage!.Final,
            Life = LifeState.Alive,
            Shares = (f.Shares ?? []).Select(s => s with { Effective = s.Effective + s.Overkill, Overkill = 0 }).ToArray()
        }));
    }
    public static bool TryExpert(CombatSession s, Guid actor, DamageResolution damage, string impactId, bool critical, DamageComponentSource?[]? sources)
    {
        if (s.Encounter.RegenerationWindow is not null) throw new InvalidOperationException("regeneration_joint_impact_requires_arbitration");
        var sheet = s.Sheet(actor); var p = s.Participant(actor);
        if (!CombatValidation.Living(sheet) || sheet.Resources!.Health!.Frozen || damage.Final < sheet.CurrentHp || !damage.Components.Any(c => c.Direct)
            || p.ReactionsUsed >= p.ReactionLimit || CombatValidation.Restricted(p, ActionRestriction.Reaction | ActionRestriction.Body)) return false;
        var rank = RegenerationRules.Bind(s.State, s.Encounter, actor);
        if (!rank.IsSuccess || rank.Value < 4 || (sheet.Resources.Counters ?? []).Any(c => c.Id == CounterId(p) && c.Value >= 1)) return false;
        var w = new RegenerationWindow(s.CommandId.ToString("N") + ":expert", actor, RegenerationMode.Expert, Damage: damage, ImpactId: impactId, Critical: critical, Sources: sources, ResolutionCommandId: s.CommandId);
        var candidate = ExpertSheet(sheet, w, s.Time, s.State); if (!candidate.IsSuccess) return false;
        var req = MaximumRequest(candidate.Value!, SheetRules.HpMaximum(sheet));
        var quote = RegenerationRules.Quote(candidate.Value!, rank.Value, p.Profile.Regeneration!.Id, RegenerationMode.Expert, req, Control(sheet, p), campaign: s.State);
        if (!quote.IsSuccess || quote.Value!.HealedHp <= Math.Max(0, damage.Final - sheet.CurrentHp!.Value)) return false;
        if (s.State.Arena?.Instance?.Trajectory is not null || s.Encounter.Pending?.Kind is "movement" or "arena-movement" or StrahlSalvoWindowRules.Kind or StrahlVariantWindowRules.Kind)
            throw new InvalidOperationException("regeneration_joint_impact_requires_arbitration");
        s.Encounter = s.Encounter with { RegenerationWindow = w }; s.Event("regeneration_expert_window", actor); return true;
    }
    private static string CounterId(Participant p) => "regeneration-expert:" + p.Profile.Regeneration!.Id;
    public static void Respond(CombatSession s, CombatChange c)
    {
        s.Require(Validate(s.State, s.Encounter, c)); var w = s.Encounter.RegenerationWindow!; var actor = w.ActorId;
        var accepted = c.RegenerationAccepted == true; var quote = accepted ? Quote(s.State, s.Encounter, c) : null;
        if (accepted && quote?.IsSuccess != true) accepted = false;
        var before = s.Sheet(actor); var sheet = before; var p = s.Participant(actor);
        if (w.Mode == RegenerationMode.Expert)
        {
            if (accepted) sheet = ExpertSheet(before, w, s.Time, s.State).Value!;
            else
            {
                var applied = CombatImpactRules.ApplyResolved(before, w.Damage!, w.ImpactId!, s.Time, w.Critical, w.Sources, campaign: s.State, receiver: actor);
                if (!applied.IsSuccess) throw new InvalidOperationException(applied.Error); sheet = applied.Value!.Sheet;
            }
        }
        if (accepted)
        {
            var rank = RegenerationRules.Bind(s.State, s.Encounter, actor).Value;
            var paid = RegenerationRules.Apply(sheet, rank, p.Profile.Regeneration!.Id, w.Mode, c.Regeneration!, w.Id, s.Time, Control(sheet, p), s.State);
            if (!paid.IsSuccess) throw new InvalidOperationException(paid.Error); sheet = paid.Value!;
            if (w.Mode == RegenerationMode.Expert)
            {
                sheet = sheet with { CurrentHp = sheet.CurrentHp - Math.Max(0, w.Damage!.Final - before.CurrentHp!.Value) };
                var received = w.Damage.Components!.Where((_, i) => w.Sources?[i] is not { ReflectorId: null } source || source.CharacterId != actor).Sum(c => c.Amount);
                var worn = ResurgenceIntegrityRules.Settle(before, sheet, received, s.Time);
                if (!worn.IsSuccess) throw new InvalidOperationException(worn.Error); sheet = worn.Value!;
                var counter = new RestUseCounter(CounterId(p), "Instinto de Sobrevivência", 1, 1, RechargeKind.Short, CounterReset.Zero, (s.State.Assets?.Catalog?.Manifestations ?? []).Any(d => d.Id == p.Profile.Regeneration!.Id && d.Version == p.Profile.Regeneration.Version && d.Visibility != AssetVisibility.MasterOnly));
                sheet = sheet with { Resources = sheet.Resources! with { Counters = [.. (sheet.Resources.Counters ?? []).Where(c => c.Id != counter.Id), counter] } };
                s.SetParticipant(actor, p => p with { ReactionsUsed = p.ReactionsUsed + 1 });
            }
        }
        s.SetSheet(actor, sheet); if (accepted) RestoreAnatomy(s, actor);
        if (w.Mode == RegenerationMode.Expert)
            s.Event("regeneration_impact_settled", actor, actor, "Impacto original liquidado uma vez, sem nova rolagem.",
                new(0, s.CommandId, s.Time, "regeneration_impact_settled", Damage: w.Damage,
                    Effective: accepted ? w.Damage!.Final : Math.Min(before.CurrentHp!.Value, w.Damage!.Final),
                    Overkill: accepted ? 0 : Math.Max(0, w.Damage!.Final - before.CurrentHp!.Value)));
        s.Encounter = s.Encounter with { RegenerationWindow = null };
        s.Event(accepted ? "regeneration_accepted" : "regeneration_declined", actor);
        if (w.Wound is { } wound) AnatomyProtectionRules.Settle(s, wound, w.WoundProtectable);
        if (w.Mode == RegenerationMode.Vital) CombatTurns.CompleteEndTurn(s, w.WasLiving, w.WasResurgenceAwakening);
    }
}
