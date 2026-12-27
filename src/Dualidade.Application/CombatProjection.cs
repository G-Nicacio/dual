using System.Text.Json;
using Dualidade.Domain;
using Dualidade.Rules;

namespace Dualidade.Application;

public static class CombatProjection
{
    public static string ControlledStateFingerprint(CampaignState state, Guid actor, string? encounterId)
    {
        var e = CombatEngine.Find(state, encounterId); if (e is null) return "[]";
        var profiles = Project(state, actor).FirstOrDefault(v => v.Id == e.Id)?.Profiles ?? [];
        var owned = state.Characters.Where(c => c.Sheet is not null && e.Participants.Any(p => p.Profile.CharacterId == c.Id) && AccessPolicy.CanControl(state, actor, c.Id)).OrderBy(c => c.Id).Select(c =>
        {
            var sheet = c.Sheet!; var derived = sheet.Resources is null ? null : EnergyRules.Derive(state, sheet).Value;
            var costs = (sheet.Resources?.Policies ?? []).Where(p => p.KnownToController).Select(p =>
            {
                decimal? cost = derived is null ? null : EnergyRules.KnownCost(state, sheet, p);
                return new { p.Id, Cost = cost };
            }).ToArray();
            return new { c.Id, Sheet = SheetRules.Project(sheet, false, state.Timeline?.Seconds ?? 0, state), Costs = costs, Inventory = AssetProjection.CharacterFingerprint(state, c.Id), Cybernetics = CyberneticsRules.Body(state, c.Id), Profile = profiles.FirstOrDefault(p => p.CharacterId == c.Id) };
        }).ToArray();
        return JsonSerializer.Serialize(owned);
    }
    public static long Revision(CampaignState state, Guid actor, string? id) => AccessPolicy.IsGameMaster(state, actor) ? state.Revision
        : (CombatEngine.Find(state, id)?.Revisions ?? []).FirstOrDefault(r => r.ActorId == actor)?.Revision ?? 0;
    public static CombatView[] Project(CampaignState state, Guid actor)
    {
        var gm = AccessPolicy.IsGameMaster(state, actor);
        bool Control(Guid id) => AccessPolicy.CanControl(state, actor, id);
        bool KnownPolicies(Guid id, string[]? policies) => (policies ?? []).All(policy => (state.Characters.FirstOrDefault(c => c.Id == id)?.Sheet?.Resources?.Policies ?? []).Any(p => p.Id == policy && p.KnownToController));
        var views = new List<CombatView>();
        foreach (var e in state.Encounters ?? [])
        {
            bool Visible(Guid id) => state.Characters.Any(c => c.Id == id && AccessPolicy.CanView(state, actor, c)) && (state.Arena?.Instance?.EncounterId != e.Id || ArenaProjection.CanLocate(state, actor, id));
            var participants = e.Participants.Where(p => gm || Visible(p.Profile.CharacterId)).ToArray();
            if (participants.Length == 0) continue;
            var profiles = e.Participants.Where(p => gm || Control(p.Profile.CharacterId)).Select(p =>
            {
                var sheet = CombatValidation.Sheet(state, p.Profile.CharacterId);
                var current = p.Profile with { Attacks = p.Profile.Attacks.Select(a => a.Strahl is null ? a : a with { MasteryRank = CombatMath.Mastery(sheet, a.MasteryId), StrahlAmplificationUses = StrahlTalentRules.Acquisition(sheet, TalentExecutorRules.ExecutableRevisions(state), TalentEffectKind.StrahlDevastation)?.RemainingUses }).ToArray() };
                return gm ? current : current with
                {
                    Source = "",
                    Hartowanie = HartowanieAccess.KnownPin(state, p.Profile),
                    Trwanie = TrwanieAccess.KnownPin(state, p.Profile),
                    Regeneration = RegenerationAccess.KnownPin(state, p.Profile),
                    RacialCapabilities = RacialArsenalProjection.Known(state, actor, p.Profile),
                    StrahlVariants = StrahlVariantAccess.KnownPins(state, p.Profile) is { Length: > 0 } knownVariants ? knownVariants : null,
                    StrahlSalvos = StrahlSalvoAccess.KnownPins(state, p.Profile) is { Length: > 0 } knownSalvos ? knownSalvos : null,
                    Traits = [],
                    Mitigations = [],
                    Team = null,
                    ManeuverApprovals = (p.Profile.ManeuverApprovals ?? []).Where(a => Visible(a.TargetId)).Select(a => a with { Source = "" }).ToArray(),
                    PendingAllocationApproval = null,
                    CriticalExtraResistance = 0,
                    CounterAttackId = p.Profile.Attacks.Any(a => a.Id == p.Profile.CounterAttackId && a.KnownToController && KnownPolicies(p.Profile.CharacterId, a.EnergyPolicyIds)) ? p.Profile.CounterAttackId : null,
                    Attacks = current.Attacks.Where(a => a.KnownToController && KnownPolicies(p.Profile.CharacterId, a.EnergyPolicyIds)).Select(a => a with { Source = "", OnHitConditions = (a.OnHitConditions ?? []).Where(c => c.KnownToController).Select(c => c with { Source = "", SourceCharacter = c.SourceCharacter is { } id && Visible(id) ? id : null }).ToArray() }).ToArray(),
                    Heals = (p.Profile.Heals ?? []).Where(h => h.KnownToController && KnownPolicies(p.Profile.CharacterId, h.EnergyPolicyIds)).Select(h => h with { Source = "" }).ToArray()
                };
            }).ToArray();
            ReactionWindow? window = null;
            if (e.DamageReroll is null && e.Pending is { } pending && (gm || Control(pending.ReactorId))
                && (gm || Visible(pending.Plan.ActorId) || !(pending.EligibleAttackIds ?? []).Any(id =>
                    e.Participants.Single(p => p.Profile.CharacterId == pending.ReactorId).Profile.Attacks.Any(a => a.Id == id && a.Strahl is not null))))
            {
                var eligible = pending.Kind is "arena-movement" or "movement" ? (pending.EligibleAttackIds ?? (pending.Kind == "movement" ? profiles.FirstOrDefault(p => p.CharacterId == pending.ReactorId)?.Attacks.Where(a => a.Strahl is null).Select(a => a.Id).ToArray() ?? [] : [])).Where(id =>
                    profiles.Any(p => p.CharacterId == pending.ReactorId && p.Attacks.Any(a => a.Id == id))
                    && (pending.Kind == "arena-movement" ? SpatialExecution.ValidateResponse(state, e, pending, new(CombatAction.React, ActorId: pending.ReactorId, Defense: DefenseChoice.Opportunity, AttackId: id)) : CombatMovement.ValidateResponse(state, e, pending, new(CombatAction.React, ActorId: pending.ReactorId, Defense: DefenseChoice.Opportunity, AttackId: id))).IsSuccess).ToArray() : null;
                var choices = pending.Priority is { } priority && priority.PrimaryReactorId != pending.ReactorId ? new[] { DefenseChoice.None } : pending.Kind is Quickhacks.Window or "racial-construction" or "racial-enclosure" or "racial-manifestation" ? new[] { DefenseChoice.None } : pending.Kind == "reflected-attack" ? new[] { DefenseChoice.None, DefenseChoice.Dodge, DefenseChoice.Block, DefenseChoice.HalfBlock }.Where(choice => RacialReflectionRules.ValidateDefense(state, e, pending, choice).IsSuccess).ToArray() : pending.Kind == "attack" ? new[] { DefenseChoice.None, DefenseChoice.Dodge, DefenseChoice.Block, DefenseChoice.Parry, DefenseChoice.HalfBlock }
                    .Where(choice => CombatAttackResolution.ValidateDefense(state, e, pending, choice).IsSuccess).ToArray()
                    : pending.Kind == StrahlVariantWindowRules.Kind ? new[] { DefenseChoice.None, DefenseChoice.Dodge, DefenseChoice.Block, DefenseChoice.HalfBlock }
                    .Where(choice => StrahlVariantWindowRules.ValidateChoice(state, e, pending, choice).IsSuccess).ToArray()
                    : pending.Kind == StrahlSalvoWindowRules.Kind ? new[] { DefenseChoice.None, DefenseChoice.Dodge, DefenseChoice.Block, DefenseChoice.HalfBlock }
                    .Where(choice => StrahlSalvoWindowRules.ValidateChoice(state, e, pending, choice).IsSuccess).ToArray()
                    : pending.Kind == "maneuver" ? new[] { DefenseChoice.None, DefenseChoice.Strength, DefenseChoice.Speed, DefenseChoice.Precision }.Where(choice => CombatManeuvers.ValidateDefense(state, e, pending.Plan, choice).IsSuccess).ToArray()
                    : eligible is { Length: 0 } ? new[] { DefenseChoice.None } : new[] { DefenseChoice.None, DefenseChoice.Opportunity };
                window = new(pending.Plan.Id, pending.ReactorId, gm || Visible(pending.Plan.ActorId) ? pending.Plan.ActorId : null,
                    pending.Plan.TargetId is { } target && (gm || Visible(target)) ? target : null, pending.Kind, choices, eligible,
                    (gm || TrwanieAccess.KnownPin(state, e.Participants.Single(p => p.Profile.CharacterId == pending.ReactorId).Profile) is not null)
                        && TrwanieCombatRules.Prepare(state, e, new(CombatAction.ActivateReactiveTrwanie, ActorId: pending.ReactorId, TrwanieWindowId: pending.Plan.Id)).IsSuccess, pending.TrwanieReactionUsed,
                    ConventionalMasteryRules.Intercept(state, e, pending.ReactorId, null).IsSuccess,
                    ConventionalMasteryRules.InterruptAttacks(state, e, pending.ReactorId).Where(id => profiles.Any(p => p.CharacterId == pending.ReactorId && p.Attacks.Any(a => a.Id == id))).ToArray() is { Length: > 0 } shots ? shots : null,
                    pending.Kind == "maneuver" && pending.Priority is null && PerkRules.ValidateAnchor(state, e, pending.Plan).IsSuccess,
                    CyberneticsCombat.Responses(state, e, pending.ReactorId) is { Length: > 0 } cyber ? cyber : null, pending.Plan.Interruption,
                    (gm || Control(pending.ReactorId)) && choices.Contains(DefenseChoice.Block) && CombatTalents.CanHalve(state, pending, DefenseChoice.Block),
                    GuardTalents.CanGuard(state, e, pending.ReactorId), (gm || Control(pending.ReactorId)) && choices.Contains(DefenseChoice.Dodge) && GuardTalents.EvasiveStep(state, pending) is > 0 and var step ? step : null,
                    choices.Contains(DefenseChoice.Opportunity) && (gm || Control(pending.ReactorId)) && GuardTalents.TwinReady(state, e, pending));
            }
            bool KnownRegeneration(CombatEvent evt) => gm || evt.TargetId is { } target && Control(target)
                && e.Participants.Any(p => p.Profile.CharacterId == target && RegenerationAccess.KnownPin(state, p.Profile) is not null);
            string EventKind(CombatEvent evt) => evt.Kind == "attack_awaits_regeneration" && !KnownRegeneration(evt) ? "attack_pending_resolution" : evt.Kind;
            bool VitalEvent(CombatEvent evt) => evt.Kind.StartsWith("racial_", StringComparison.Ordinal) || evt.Kind.StartsWith("regeneration_", StringComparison.Ordinal) || evt.Kind is "strahl_energy_committed" or "strahl_vital_settled" or "strahl_drain_settled" or "strahl_salvo_declared" or "strahl_salvo_defense_selected" or "strahl_variant_declared" or "strahl_variant_defense_selected";
            // A leitura de uma análise energética é só de quem a fez.
            var events = (e.Events ?? []).Where(evt => gm || evt.Kind != "energy_analysis" || evt.ActorId is { } reader && Control(reader)).Where(evt => !VitalEvent(evt) || gm || evt.ActorId is { } payer && Control(payer)).Where(evt => gm || evt.Kind is not ("ascension_activated" or "ascension_deactivated" or "resurgence_granted" or "resurgence_integrity_damaged" or "resurgence_integrity_broken" or "resurgence_awakening" or "awakening_hidden" or "hartowanie_upkeep" or "hartowanie_ended" or "hartowanie_activated" or "trwanie_activated" or "trwanie_upkeep" or "trwanie_ended") && (evt.ActorId is null || Visible(evt.ActorId.Value)) && (evt.TargetId is null || Visible(evt.TargetId.Value))
                && (evt.ActorId is { } a && Control(a) || evt.TargetId is { } t && Control(t))).Select((evt, index) => new CombatEventView(gm ? evt.Sequence : index + 1,
                    EventKind(evt), evt.ActorId, evt.TargetId, EventKind(evt) == "attack_pending_resolution" ? "Ataque acertou; resolução pendente." : gm || VitalEvent(evt) || evt.Kind == "energy_analysis" ? evt.Message : evt.Kind,
                    gm || evt.ActorId is { } a && Control(a) ? evt.Natural : null, gm || evt.ActorId is { } origin && Control(origin) ? evt.AttackTotal : null,
                    evt.Hit, evt.Critical, evt.Echo, gm || evt.TargetId is { } target && Control(target) ? evt.Effective : null,
                    (state.Table?.Corrections ?? []).Any(c => c.InvalidatedCommands.Contains(evt.CommandId)))).ToArray();
            views.Add(new(e.Id, gm ? e.Name : "Encontro autorizado", e.Round, e.Started, e.Ended,
                e.Turn is { } turn && (gm || Visible(turn.CharacterId)) ? turn.CharacterId : null, Revision(state, actor, e.Id),
                participants.Select(p => new CombatParticipantView(p.Profile.CharacterId, p.Profile.Position, gm || Control(p.Profile.CharacterId) ? p.Initiative : null,
                    gm || Control(p.Profile.CharacterId) ? Math.Max(0, p.ReactionLimit - p.ReactionsUsed) : null,
                    gm ? p.Conditions ?? [] : Control(p.Profile.CharacterId) ? (p.Conditions ?? []).Where(c => c.KnownToController).Select(c => c with { Source = "", SourceCharacter = c.SourceCharacter is { } id && Visible(id) ? id : null }).ToArray() : null,
                    gm || Control(p.Profile.CharacterId) ? TrwanieRules.Effective(CombatValidation.Sheet(state, p.Profile.CharacterId), p).Anatomy ?? [] : null,
                    gm && (p.Profile.Hartowanie is not null || p.Hartowanie is not null)
                        || Control(p.Profile.CharacterId) && HartowanieAccess.KnownPin(state, p.Profile) is not null
                        ? p.Hartowanie is not null : null, TrwanieAccess.Project(state, e, p, gm, Control(p.Profile.CharacterId)), RegenerationAccess.Project(state, e, p, gm, Control(p.Profile.CharacterId)))).ToArray(),
                e.Turn is { } own && (gm || Control(own.CharacterId)) ? own with { MovementRemaining = CombatMovement.Remaining(state, e) } : null, window, events, profiles,
                gm ? e.Recoveries ?? [] : [], gm ? e : null,
                gm || e.Ended ? null : profiles.Select(p => StrahlVariantAccess.DrainOptions(state, p)).OfType<StrahlDrainAllocation>().ToArray(),
                e.DivineMaintenance is { } decision && (gm || Control(decision.ActorId) && profiles.Any(p => p.CharacterId == decision.ActorId && p.Hartowanie is not null && p.Trwanie is not null)) ? decision : null, RegenerationAccess.Window(state, e, gm, Control), RacialArsenalProjection.Project(state, e, actor), RacialArsenalProjection.Interruption(state, e, actor),
                e.AnatomyProtections is [var wound, ..] && (gm || Control(wound.DefenderId)) ? Protection(e, wound) : null,
                e.Turn is { } active && (gm || Control(active.CharacterId)) && PerkRules.Options(state, e, active.CharacterId) is { Length: > 0 } options ? options : null,
                e.Turn is { } attacker && (gm || Control(attacker.CharacterId)) && PerkRules.Declarable(state, e.Participants.Single(p => p.Profile.CharacterId == attacker.CharacterId).Profile) is { Length: > 0 } declared ? declared : null,
                e.Turn is { } marksman && (gm || Control(marksman.CharacterId)) && MarksmanRules.Options(state, e, marksman.CharacterId) is { Length: > 0 } aims ? aims : null,
                e.Turn is { } heavy && (gm || Control(heavy.CharacterId)) && CombatTalents.HeavyOptions(state, e, heavy.CharacterId) is { Length: > 0 } blows ? blows : null,
                e.Turn is { } quick && (gm || Control(quick.CharacterId)) && CombatTalents.BonusActions(state, e, quick.CharacterId) is { Length: > 0 } bonuses ? bonuses : null,
                e.Turn is { } again && (gm || Control(again.CharacterId)) && FollowStrikes.Options(state, e, again.CharacterId) is { Length: > 0 } follows ? follows : null,
                e.Turn is { } opened && (gm || Control(opened.CharacterId)) && TalentManeuvers.Options(state, e, opened.CharacterId) is { Length: > 0 } maneuvers ? maneuvers : null,
                e.Turn is { } trained && (gm || Control(trained.CharacterId)) && TalentManeuvers.Extras(state, trained.CharacterId) is { Length: > 0 } extras ? extras : null,
                e.Turn is { } dueling && (gm || Control(dueling.CharacterId)) ? e.Participants.Single(p => p.Profile.CharacterId == dueling.CharacterId).Talents?.Challenge : null,
                e.DamageReroll is { } blow && (gm || Control(blow.ActorId)) ? DamageRerollRules.View(state, blow, gm || Visible(blow.TargetId)) : null,
                !gm && e.Started && !e.Ended && EnergySense.Sensed(state, e, Control, Visible) is { Length: > 0 } sensed ? sensed : null));
        }
        return views.ToArray();
    }
    // O número do acerto não aparece para ninguém aqui; a pessoa decide sabendo o que está em risco.
    private static AnatomyProtectionWindowView Protection(Encounter e, AnatomyProtectionWindow w)
    {
        var defender = e.Participants.Single(p => p.Profile.CharacterId == w.DefenderId);
        return new(w.Id, w.DefenderId, w.RegionId, (defender.Anatomy ?? []).FirstOrDefault(r => r.Id == w.RegionId)?.Name ?? w.RegionId, w.Severity, w.Bonus, w.Penetrates,
            AnatomyProtectionRules.Options(defender, w.RegionId));
    }
    public static CampaignState Refresh(CampaignState before, CampaignState after)
    {
        return after with
        {
            Encounters = (after.Encounters ?? []).Select(e =>
            {
                var revisions = new List<EncounterRevision>();
                foreach (var member in after.Members.Where(m => m.Role == CampaignRole.Player))
                {
                    var oldView = Project(before, member.UserId).FirstOrDefault(v => v.Id == e.Id);
                    var newView = Project(after, member.UserId).FirstOrDefault(v => v.Id == e.Id);
                    var prior = (e.Revisions ?? []).FirstOrDefault(r => r.ActorId == member.UserId)?.Revision ?? 0;
                    var changed = (before.Table?.Paused ?? false) != (after.Table?.Paused ?? false)
                        || JsonSerializer.Serialize(oldView is null ? null : oldView with { Revision = 0 }) != JsonSerializer.Serialize(newView is null ? null : newView with { Revision = 0 })
                        || ControlledStateFingerprint(before, member.UserId, e.Id) != ControlledStateFingerprint(after, member.UserId, e.Id)
                        || (newView?.Profiles.Any(p => p.StrahlSalvos is { Length: > 0 } || p.StrahlVariants is { Length: > 0 }) == true || oldView?.Profiles.Any(p => p.StrahlSalvos is { Length: > 0 } || p.StrahlVariants is { Length: > 0 }) == true)
                        && JsonSerializer.Serialize(before.Arena?.Instance?.EncounterId == e.Id ? ArenaProjection.Scene(before, member.UserId) : null)
                            != JsonSerializer.Serialize(after.Arena?.Instance?.EncounterId == e.Id ? ArenaProjection.Scene(after, member.UserId) : null);
                    revisions.Add(new(member.UserId, checked(prior + (changed ? 1 : 0))));
                }
                return e with { Revisions = revisions.ToArray() };
            }).ToArray()
        };
    }
}
