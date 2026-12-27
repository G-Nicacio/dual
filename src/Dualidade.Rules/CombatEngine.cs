using Dualidade.Domain;

namespace Dualidade.Rules;

public static class CombatEngine
{
    public const string Version = "combat-1";
    public static Encounter? Find(CampaignState state, string? id) => (state.Encounters ?? []).FirstOrDefault(e => id is null ? !e.Ended : e.Id == id);
    public static Result<bool> Validate(CampaignState state, CombatChange change, bool controllerSalvoPreview = false, SpatialScene? perceivedScene = null)
    {
        try { return ValidateCore(state, change, controllerSalvoPreview, perceivedScene); }
        catch (OverflowException) { return Result<bool>.Fail("numeric_overflow"); }
        catch (InvalidOperationException) { return Result<bool>.Fail("invalid_combat_command"); }
    }
    private static Result<bool> ValidateCore(CampaignState state, CombatChange change, bool controllerSalvoPreview, SpatialScene? perceivedScene)
    {
        if (change.Racial is not null && change.Action is not (CombatAction.UseRacialCapability or CombatAction.ResolveRacialInterruption)) return Result<bool>.Fail("invalid_racial_choice");
        if (change.Action is not (CombatAction.Regenerate or CombatAction.ResolveRegeneration) && (change.Regeneration is not null || change.RegenerationWindowId is not null || change.RegenerationAccepted is not null)) return Result<bool>.Fail("invalid_regeneration_request");
        if (change.Action != CombatAction.ChooseDivineMaintenance && (change.DivineMaintenanceId is not null || change.DivineMaintenancePriority is not null))
            return Result<bool>.Fail("invalid_combat_command");
        if (change.StrahlAmplified && change.Action is not (CombatAction.Attack or CombatAction.DeclareStrahlSalvo or CombatAction.DeclareStrahlVariant) && !(change.Action == CombatAction.React && change.Defense == DefenseChoice.Opportunity)) return Result<bool>.Fail("invalid_strahl_choice");
        if (change.Salvo is not null && change.Action != CombatAction.DeclareStrahlSalvo || change.SalvoWindowId is not null && change.Action != CombatAction.React) return Result<bool>.Fail("invalid_strahl_salvo");
        if (change.Variant is not null && change.Action != CombatAction.DeclareStrahlVariant || change.VariantWindowId is not null && change.Action != CombatAction.React
            || change.VariantWindowId is not null && change.SalvoWindowId is not null) return Result<bool>.Fail("invalid_strahl_variant");
        if (!Enum.IsDefined(change.Action) || change.Reason?.Length > 1000 || !Enum.IsDefined(change.Defense)) return Result<bool>.Fail("invalid_combat_command");
        if (change.Action is not (CombatAction.GrantResurgence or CombatAction.DamageResurgenceIntegrity)
            && (change.ResurgenceHistoryConfirmed is not null || change.ResurgenceIntegrity is not null)) return Result<bool>.Fail("invalid_combat_command");
        // Encerrar um encontro não distribui aprendizado igual para todos: a concessão é individual, pela ficha.
        if (change.MasteryExperience != 0 || change.RelevantMasteries is { Length: > 0 }) return Result<bool>.Fail("combat_experience_retired");
        if (change.LevelExperience != 0) return Result<bool>.Fail("general_experience_retired");
        // A recompensa nasce com o encontro. Zero não é uma configuração: ou o mestre define, ou fica ausente.
        if (change.Reward is { } reward && (change.Action != CombatAction.Create || !Enum.IsDefined(reward.Unit) || reward.Amount <= 0)) return Result<bool>.Fail("invalid_combat_reward");
        if (state.Table?.Paused == true && !TableRules.CombatArbitration(change.Action)) return Result<bool>.Fail("session_paused");
        if (change.Action == CombatAction.Create)
        {
            if (!AssetCatalogRules.Text(change.Name, 100) || !AssetCatalogRules.Text(change.Reason) || (state.Encounters ?? []).Any(e => !e.Ended)) return Result<bool>.Fail("encounter_already_active");
            var profiles = CombatValidation.Profiles(state, change.Profiles); return profiles.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Fail(profiles.Error!);
        }
        var e = Find(state, change.EncounterId); if (e is null || e.Ended || e.RuleVersion != Version) return Result<bool>.Fail("encounter_unavailable");
        if (ArenaRules.Attached(state, e))
        {
            if (change.Action is CombatAction.Move or CombatAction.Attack) return Result<bool>.Fail("use_arena_planner");
            if (state.Arena!.Instance!.Trajectory is not null && change.Action is not (CombatAction.React or CombatAction.CancelPending or CombatAction.AddCondition or CombatAction.RemoveCondition or CombatAction.ExtraTurn or CombatAction.ResolveRecovery or CombatAction.UseRacialCapability or CombatAction.ResolveRacialInterruption or CombatAction.ResolveAnatomyProtection or CombatAction.ResolveDamageReroll or CombatAction.InterceptAttack or CombatAction.InterruptShot or CombatAction.GuardAlly)) return Result<bool>.Fail("spatial_trajectory_pending");
        }
        if (change.Action == CombatAction.Start)
        {
            if (e.Started || (state.Assets?.Scopes ?? []).Any(s => s.End is null) || state.Timeline?.ActiveRestId is not null || state.Timeline?.Decision is not null) return Result<bool>.Fail("combat_start_blocked");
            foreach (var p in e.Participants)
            {
                var s = CombatValidation.Sheet(state, p.Profile.CharacterId);
                if (s.Resources?.Health is null || s.Resources.Health.Life is LifeState.Dead or LifeState.Unrecorded
                    || !SheetRules.CanEnterEncounter(s) && string.IsNullOrWhiteSpace(p.Profile.PendingAllocationApproval)) return Result<bool>.Fail("pending_allocation");
                if (!CombatMath.Available(s, AttributeKind.Speed)) return Result<bool>.Fail("combat_action_impossible");
            }
            return Result<bool>.Success(true);
        }
        if (!e.Started) return Result<bool>.Fail("encounter_not_started");
        if ((change.DamageWindowId is not null || change.RerollDamage) && change.Action != CombatAction.ResolveDamageReroll) return Result<bool>.Fail("invalid_combat_command");
        if (change.Action == CombatAction.ResolveDamageReroll) return DamageRerollRules.Validate(e, change);
        // O mestre pode desfazer a espera; o golpe volta ao ponto anterior à rolagem.
        if (e.DamageReroll is not null) return change.Action == CombatAction.CancelPending ? Result<bool>.Success(true) : Result<bool>.Fail("damage_reroll_pending");
        if (change.UseTalent && !UsesTalent(change.Action)) return Result<bool>.Fail("invalid_combat_command");
        if (change.AnatomyWindowId is not null && change.Action != CombatAction.ResolveAnatomyProtection) return Result<bool>.Fail("invalid_combat_command");
        if (change.Action == CombatAction.ResolveAnatomyProtection) return AnatomyProtectionRules.Validate(e, change);
        if (e.AnatomyProtections is not null) return Result<bool>.Fail("anatomy_protection_pending");
        if (change.Action == CombatAction.ResolveRacialInterruption) return RacialInterruptionRules.ValidateChoice(state, e, change);
        if (e.RacialInterruption is not null) return Result<bool>.Fail("racial_interruption_pending");
        if (change.Action == CombatAction.UseRacialCapability)
        { var racial = RacialArsenalCommands.Prepare(state, e, change, Guid.Empty, perceivedScene); return racial.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Fail(racial.Error!); }
        if (change.Action == CombatAction.ResolveRegeneration) return RegenerationCombatRules.Validate(state, e, change);
        if (e.RegenerationWindow is not null) return Result<bool>.Fail("regeneration_window_pending");
        if (change.Action == CombatAction.Regenerate) return RegenerationCombatRules.Validate(state, e, change);
        if (change.Action == CombatAction.ChooseDivineMaintenance) return DivineMaintenanceBoundary.ValidateChoice(state, e, change);
        if (e.DivineMaintenance is not null) return Result<bool>.Fail("combat_resolution_pending");
        if (change.TrwanieWindowId is not null && change.Action != CombatAction.ActivateReactiveTrwanie) return Result<bool>.Fail("invalid_combat_command");
        if (change.Action is CombatAction.ActivateTrwanie or CombatAction.DeactivateTrwanie or CombatAction.ActivateReactiveTrwanie)
        {
            var trwanie = TrwanieCombatRules.Prepare(state, e, change);
            return trwanie.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Fail(trwanie.Error!);
        }
        if (change.Action == CombatAction.ActivateHartowanie)
        {
            var candidate = HartowanieCombatRules.PrepareActivation(state, e, change);
            return candidate.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Fail(candidate.Error!);
        }
        if (change.Action == CombatAction.DeactivateHartowanie)
        {
            var candidate = HartowanieCombatRules.PrepareDeactivation(state, e, change);
            return candidate.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Fail(candidate.Error!);
        }
        if (change.Action == CombatAction.DeclareStrahlSalvo)
        {
            var salvo = StrahlSalvoWindowRules.Preview(state, e, change, controllerSalvoPreview, perceivedScene);
            return salvo.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Fail(salvo.Error!);
        }
        if (change.Action == CombatAction.DeclareStrahlVariant)
        {
            var variant = StrahlVariantWindowRules.Preview(state, e, change, controllerSalvoPreview, perceivedScene);
            return variant.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Fail(variant.Error!);
        }
        if (change.Action is CombatAction.GrantResurgence or CombatAction.DamageResurgenceIntegrity)
        {
            var candidate = CombatResurgenceRules.Prepare(state, e, change, new Guid("00000000-0000-4000-8000-000000000001"));
            return candidate.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Fail(candidate.Error!);
        }
        if (change.Action == CombatAction.ContinueRound) return e.RoundDue && state.Timeline?.Decision is null ? Result<bool>.Success(true) : Result<bool>.Fail("combat_clock_decision_pending");
        if (change.Action == CombatAction.End)
        {
            if (e.Pending is not null) return Result<bool>.Fail("combat_resolution_pending");
            foreach (var p in e.Participants)
            {
                var participantSheet = CombatValidation.Sheet(state, p.Profile.CharacterId);
                if (participantSheet.Resurgence is { RemainingIntegrity: > 0 }) return Result<bool>.Fail("resurgence_encounter_end_requires_resolution");
                var settled = CombatAscensionRules.SettleEncounter(participantSheet, e.Id, e.Round);
                if (!settled.IsSuccess) return Result<bool>.Fail(settled.Error!);
            }
            var trwanieEnd = TrwanieCombatRules.EndEncounter(state, e);
            return trwanieEnd.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Fail(trwanieEnd.Error!);
        }
        if (change.Action is CombatAction.ActivateAscension or CombatAction.DeactivateAscension)
        {
            if (change.ActorId is not { } ascender) return Result<bool>.Fail("invalid_combat_target");
            var candidate = CombatAscensionRules.Prepare(state, e, ascender, change.Action == CombatAction.ActivateAscension);
            return candidate.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Fail(candidate.Error!);
        }
        if (change.Action == CombatAction.CancelPending) return e.Pending is not null ? Result<bool>.Success(true) : Result<bool>.Fail("reaction_window_unavailable");
        if (change.Action == CombatAction.ResolveRecovery) return (e.Recoveries ?? []).Any(r => r.Id == change.RecoveryId) ? Result<bool>.Success(true) : Result<bool>.Fail("combat_recovery_unavailable");
        if (change.Action is CombatAction.ExtraTurn or CombatAction.AddCondition or CombatAction.RemoveCondition)
        {
            if (!e.Participants.Any(p => p.Profile.CharacterId == change.TargetId)) return Result<bool>.Fail("invalid_combat_target");
            if (change.Action == CombatAction.AddCondition && (change.Condition is null || !CombatValidation.Condition(change.Condition))) return Result<bool>.Fail("invalid_combat_condition");
            if (change.Action == CombatAction.RemoveCondition && change.ConditionId == CombatResurgenceRules.AwakeningConditionId)
                return Result<bool>.Fail("resurgence_awakening_required");
            if (change.Action == CombatAction.ExtraTurn && !CombatValidation.Living(CombatValidation.Sheet(state, change.TargetId!.Value))) return Result<bool>.Fail("combat_action_impossible");
            return Result<bool>.Success(true);
        }
        if (change.HalveBlocked && (change.Action != CombatAction.React || e.Pending?.Kind != "attack")) return Result<bool>.Fail("talent_defense_unavailable");
        if (change.UsePerk && change.Action is not (CombatAction.Attack or CombatAction.Maneuver) && !(change.Action == CombatAction.React && e.Pending?.Kind == "maneuver") || (change.Heavy != HeavyStrike.None || change.Follow != FollowStrike.None) && change.Action != CombatAction.Attack || change.AsBonus && change.Action is not (CombatAction.Dash or CombatAction.Watch or CombatAction.Disengage or CombatAction.Stance) || (change.Talent != TalentManeuver.None || change.Feint != FeintUse.Accuracy || change.Unanswered || change.Projected) && change.Action != CombatAction.Maneuver || change.AmmunitionId is not null && change.Action != CombatAction.Reload
            || (change.CyberId is not null || change.CyberEnergy) && change.Action is not (CombatAction.ActivateCyber or CombatAction.EndCyber or CombatAction.Attack or CombatAction.React)) return Result<bool>.Fail("invalid_combat_command");
        if (change.Action is CombatAction.InterceptAttack or CombatAction.InterruptShot)
        {
            if (e.Pending?.ReactorId != change.ActorId || change.ActorId is not { } responder) return Result<bool>.Fail("reaction_window_unavailable");
            if (change.Action == CombatAction.InterceptAttack && change.Destination is null) return Result<bool>.Fail("combat_action_impossible");
            var response = change.Action == CombatAction.InterceptAttack ? ConventionalMasteryRules.Intercept(state, e, responder, change.Destination) : ConventionalMasteryRules.Interrupt(state, e, responder, change.AttackId);
            return response.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Fail(response.Error!);
        }
        if (change.Action == CombatAction.GuardAlly) return e.Pending?.ReactorId == change.ActorId && GuardTalents.CanGuard(state, e, change.ActorId!.Value) ? Result<bool>.Success(true) : Result<bool>.Fail("talent_defense_unavailable");
        if (change.Action == CombatAction.React)
        {
            if (change.UseTalent && (change.Defense != DefenseChoice.Opportunity || change.ActorId is not { } twin || GuardTalents.Second(state, e, twin, change.AttackId) is null)) return Result<bool>.Fail("talent_use_unavailable");
            if (e.Pending is not { } pending || pending.ReactorId != change.ActorId) return Result<bool>.Fail("reaction_window_unavailable");
            if (pending.Kind == Quickhacks.Window) return Quickhacks.ValidateResponse(state, e, change);
            if (change.CyberId is not null && pending.Kind is not ("attack" or "maneuver")) return Result<bool>.Fail("cyber_unavailable");
            if (pending.Priority is null) { var cyber = CyberneticsCombat.ValidateResponse(state, e, change); if (!cyber.IsSuccess) return cyber; }
            if (pending.Priority is not null) return ReactionPriorityRules.Validate(state, e, change);
            if (pending.Kind == "racial-manifestation") return change.Defense == DefenseChoice.None && change.Destination is null && change.AttackId is null && change.PhysicalRolls is null ? Result<bool>.Success(true) : Result<bool>.Fail("invalid_combat_command");
            if (pending.Kind == "racial-enclosure") return RacialFormationRules.Validate(state, e, change);
            if (pending.Kind == "racial-construction") return change.Defense == DefenseChoice.None && change.PhysicalRolls is null ? Result<bool>.Success(true) : Result<bool>.Fail("invalid_combat_defense");
            if (pending.Kind == "reflected-attack") return RacialReflectionRules.ValidateDefense(state, e, pending, change.Defense);
            if (pending.Kind == StrahlVariantWindowRules.Kind) return StrahlVariantWindowRules.ValidateResponse(state, e, change);
            if (change.VariantWindowId is not null) return Result<bool>.Fail("reaction_window_unavailable");
            if (pending.Kind == StrahlSalvoWindowRules.Kind) return StrahlSalvoWindowRules.ValidateResponse(state, e, change);
            if (change.SalvoWindowId is not null) return Result<bool>.Fail("reaction_window_unavailable");
            if (pending.Kind == "attack")
            {
                if (VoxReactionRules.HasUnresolvedEffects(state, pending.Plan.Id)) return Result<bool>.Fail("vox_reaction_effects_pending");
                var valid = CombatValidation.Attack(state, e, pending.Plan, pending.Plan.Interruption, ignoreRange: pending.RacialResponse is { Kind: RacialCapabilityKind.Przeskok, Evaded: true }); if (!valid.IsSuccess) return valid;
                return change.HalveBlocked && !CombatTalents.CanHalve(state, pending, change.Defense) ? Result<bool>.Fail("talent_defense_unavailable")
                    : GuardTalents.ValidateStep(state, e, pending, change) is { IsSuccess: false } step ? step : CombatAttackResolution.ValidateDefense(state, e, pending, change.Defense);
            }
            if (pending.Kind == "maneuver")
            {
                var anchor = change.UsePerk ? PerkRules.ValidateAnchor(state, e, pending.Plan) : Result<bool>.Success(true);
                return anchor.IsSuccess ? CombatManeuvers.ValidateDefense(state, e, pending.Plan, change.Defense) : anchor;
            }
            if (pending.Kind == "arena-movement") return SpatialExecution.ValidateResponse(state, e, pending, change);
            if (pending.Kind == "movement") return CombatMovement.ValidateResponse(state, e, pending, change);
            return Result<bool>.Fail("invalid_combat_command");
        }
        if (e.Pending is not null) return Result<bool>.Fail("combat_resolution_pending");
        if (e.Turn?.CharacterId != change.ActorId) return Result<bool>.Fail("not_your_turn");
        var participant = CombatValidation.Participant(e, change.ActorId!.Value); var sheet = CombatValidation.Sheet(state, change.ActorId.Value);
        participant = TrwanieRules.Effective(sheet, participant);
        if (change.Action == CombatAction.EndTurn) return Result<bool>.Success(true);
        // A mente digital age mesmo com o hospedeiro caído; o corpo, não.
        if (change.Action == CombatAction.ActivateCyber && Quickhacks.ByMind(change.CyberId)) return CyberneticsCombat.Validate(state, e, change);
        if (!CombatValidation.Living(sheet)) return Result<bool>.Fail("combat_action_impossible");
        if (change.Action is CombatAction.ActivateCyber or CombatAction.EndCyber) return CyberneticsCombat.Validate(state, e, change);
        if (change.Action == CombatAction.AllocatePassive)
        {
            if (e.Turn!.Acted) return Result<bool>.Fail("passive_window_closed");
            var passive = ResourceEngine.Apply(state, Guid.Empty, change.ActorId, new(ResourceAction.AllocatePassive, Passive: change.Passive));
            return passive.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Fail(passive.Error!);
        }
        if (change.Action == CombatAction.Attack) return CombatValidation.Attack(state, e, new("preview", change.ActorId.Value, change.TargetId, change.AttackId, RegionId: change.RegionId, StrahlAmplified: change.StrahlAmplified, UsePerk: change.UsePerk, CyberId: change.CyberId, CyberEnergy: change.CyberEnergy, Heavy: change.Heavy, Follow: change.Follow));
        if (change.Action == CombatAction.Heal) return CombatTurns.ValidateHeal(state, e, change);
        if (CombatValidation.Restricted(participant, ActionRestriction.Body)) return Result<bool>.Fail("combat_action_impossible");
        if (change.Action == CombatAction.AssistAwakening) return CombatAwakeningRules.ValidateAssist(state, e, change);
        if (change.Action == CombatAction.ActivatePerk) return PerkRules.ValidateActivation(state, e, change);
        if (change.Action == CombatAction.Aim) return MarksmanRules.Validate(state, e, change.ActorId.Value, change.AimPayment) is { IsSuccess: false } refused ? Result<bool>.Fail(refused.Error!) : Result<bool>.Success(true);
        if (change.Action == CombatAction.Reload) return CombatInventory.ValidateReload(state, e, change);
        if (change.Action == CombatAction.Interact) return CombatInventory.Validate(state, e, change);
        if (change.Action == CombatAction.StandUp) return TalentManeuvers.HeldDown(state, participant) ? Result<bool>.Fail("held_on_the_ground") : (participant.Conditions ?? []).Any(c => c.DefinitionId == "prone") && CombatMovement.Remaining(state, e) >= CombatMovement.StandUpCost(state, e, change.ActorId.Value) && CombatMovement.Maximum(state, e, change.ActorId.Value) > 0 ? Result<bool>.Success(true) : Result<bool>.Fail("insufficient_movement");
        if (change.Action == CombatAction.Move)
        {
            if (change.Destination is null || CombatValidation.Restricted(participant, ActionRestriction.Movement)) return Result<bool>.Fail("combat_action_impossible");
            var length = CombatMovement.Cost(e, change.ActorId.Value, change.Destination);
            return length > 0 && length <= MovementTalents.HeadlessRemaining(state, e, change.ActorId.Value, change.Destination!) && CombatMovement.Maximum(state, e, change.ActorId.Value) > 0 ? Result<bool>.Success(true) : Result<bool>.Fail("insufficient_movement");
        }
        if (change.Action == CombatAction.Maneuver) return CombatManeuvers.Validate(state, e, change);
        if (change.Action == CombatAction.Analyze) return EnergySense.ValidateAnalysis(state, e, change);
        if ((change.ObjectId is not null) != (change.Action == CombatAction.StrikeObject)) return Result<bool>.Fail("invalid_combat_command");
        if (change.Action == CombatAction.StrikeObject) return ObjectRules.Validate(state, e, change);
        if (change.Action == CombatAction.Blast) return BlastRules.Validate(state, e, change);
        if (change.Action == CombatAction.Hide) return EnergySense.ValidateHide(state, e, change);
        if (change.Action == CombatAction.Watch) return MovementTalents.ValidateWatch(state, e, change);
        if (change.Action == CombatAction.Help) return GuardTalents.ValidateHelp(state, e, change);
        if (change.Action == CombatAction.Challenge) return TalentManeuvers.ValidateChallenge(state, e, change);
        if (change.Action == CombatAction.Stance && participant.Profile.StanceNormalTurns is not > 0) return Result<bool>.Fail("stance_duration_requires_gm");
        var price = CombatTalents.ActionCost(state, change.ActorId.Value, change.Action, change.AsBonus);
        return price.IsSuccess ? CombatValidation.Cost(e.Turn!, participant, price.Value) : Result<bool>.Fail(price.Error!);
    }
    private static bool UsesTalent(CombatAction action) => action is CombatAction.Regenerate or CombatAction.Help or CombatAction.React or CombatAction.Analyze;
    public static Result<CampaignState> Apply(CampaignState original, Guid commandId, CombatChange change, string? creationSeed = null)
    {
        original = ConventionalMasteryRules.CloseOpening(original, change);
        var applied = ApplyCore(original, commandId, change, creationSeed);
        return applied.IsSuccess ? Result<CampaignState>.Success(SurvivalRules.Settle(original, applied.Value!)) : applied;
    }
    private static Result<CampaignState> ApplyCore(CampaignState original, Guid commandId, CombatChange change, string? creationSeed, bool[]? rerolls = null)
    {
        try
        {
            var valid = Validate(original, change); if (!valid.IsSuccess) return Result<CampaignState>.Fail(valid.Error!);
            if (change.Action == CombatAction.Create)
            {
                var profiles = CombatValidation.Profiles(original, change.Profiles).Value!;
                var encounter = new Encounter(commandId.ToString("N"), change.Name!, Version, creationSeed ?? commandId.ToString("N"), 0,
                    profiles.Select(p =>
                    {
                        var carried = CombatAwakeningRules.CarryToEncounter(original, p.CharacterId);
                        return new Participant(p, Conditions: carried.Length == 0 ? null : carried, Anatomy: p.Anatomy ?? []);
                    }).ToArray(), [], Reward: change.Reward);
                return Result<CampaignState>.Success(original with { Encounters = [.. original.Encounters ?? [], encounter] });
            }
            var current = Find(original, change.EncounterId)!;
            if (change.Action == CombatAction.ResolveDamageReroll)
            {
                var (window, clean, choices) = DamageRerollRules.Reopen(original, current, change);
                return window.Replay is { } replay ? ApplyCore(clean, window.CommandId, DamageRerollRules.Replay(current, window, replay, change), null, choices) : DamageRerollRules.Finish(clean, Find(clean, current.Id)!, window, choices);
            }
            if (change.Action == CombatAction.React && current.Pending?.Priority is not null) return ReactionPriorityRules.Respond(original, current, commandId, change);
            if (change.Action == CombatAction.GuardAlly) return GuardTalents.Guard(original, current, commandId, change.ActorId!.Value);
            if (change.Action is CombatAction.UseRacialCapability or CombatAction.ResolveRacialInterruption) return RacialArsenalExecution.Execute(original, current, change, commandId);
            if (change.Action is CombatAction.ActivateTrwanie or CombatAction.DeactivateTrwanie or CombatAction.ActivateReactiveTrwanie)
            {
                var candidate = TrwanieCombatRules.Prepare(original, current, change, commandId.ToString("N"));
                if (!candidate.IsSuccess) return candidate;
                var trwanieSession = new CombatSession(candidate.Value!, Find(candidate.Value!, current.Id)!, commandId, null);
                trwanieSession.Event(change.Action == CombatAction.DeactivateTrwanie ? "trwanie_ended" : "trwanie_activated", change.ActorId);
                return Result<CampaignState>.Success(trwanieSession.Finish());
            }
            if (change.Action == CombatAction.ActivateHartowanie)
            {
                var candidate = HartowanieCombatRules.PrepareActivation(original, current, change);
                if (!candidate.IsSuccess) return candidate;
                var next = candidate.Value!;
                var hartSession = new CombatSession(next, Find(next, current.Id)!, commandId, null);
                hartSession.Event("hartowanie_activated", change.ActorId);
                return Result<CampaignState>.Success(hartSession.Finish());
            }
            if (change.Action == CombatAction.DeactivateHartowanie)
            {
                var candidate = HartowanieCombatRules.PrepareDeactivation(original, current, change);
                if (!candidate.IsSuccess) return candidate;
                var next = candidate.Value!;
                var hartSession = new CombatSession(next, Find(next, current.Id)!, commandId, null);
                hartSession.Event("hartowanie_ended", change.ActorId, message: "hartowanie_voluntary_end");
                return Result<CampaignState>.Success(hartSession.Finish());
            }
            if (change.Action == CombatAction.DeclareStrahlSalvo) return StrahlSalvoWindowRules.Begin(original, current, commandId, change);
            if (change.Action == CombatAction.React && current.Pending?.Kind == StrahlSalvoWindowRules.Kind)
                return StrahlSalvoWindowRules.Respond(original, current, commandId, change);
            if (change.Action == CombatAction.DeclareStrahlVariant) return StrahlVariantWindowRules.Begin(original, current, commandId, change);
            if (change.Action == CombatAction.React && current.Pending?.Kind == StrahlVariantWindowRules.Kind)
                return StrahlVariantWindowRules.Respond(original, current, commandId, change);
            var session = new CombatSession(original, current, commandId, change.PhysicalRolls) { Rerolls = new(rerolls ?? []) };
            try { session.Run(change); }
            // Nada do comando vale ainda: a mesa guarda só o que falta decidir e refaz tudo com a escolha.
            catch (DamageRerollPause pause) { return Result<CampaignState>.Success(DamageRerollRules.Wait(original, current, pause.Window(commandId, rerolls) with { Replay = change, Drawn = change.PhysicalRolls is null ? null : [.. session.Dice.Rolls], Unused = change.PhysicalRolls?[session.Dice.Rolls.Count..] })); }
            if (!session.Dice.Complete) return Result<CampaignState>.Fail("invalid_physical_rolls");
            return Result<CampaignState>.Success(session.Finish());
        }
        catch (OverflowException) { return Result<CampaignState>.Fail("numeric_overflow"); }
        catch (InvalidOperationException error) { return Result<CampaignState>.Fail(error.Message); }
    }
}

public sealed class CombatSession
{
    public CampaignState State { get; set; }
    public Encounter Encounter { get; set; }
    public CombatDice Dice { get; }
    public Guid CommandId { get; }
    // Escolhas de rerrolagem já feitas, na ordem. Nulo: esta sessão não para para perguntar.
    public Queue<bool>? Rerolls { get; init; }
    private readonly Guid? supreme;
    public decimal Time => State.Timeline?.Seconds ?? 0;
    public CombatSession(CampaignState state, Encounter encounter, Guid commandId, DiceRoll[]? physical)
    {
        supreme = encounter.Turn is { LastHit.Supreme: true } turn ? turn.CharacterId : null;
        State = state with { Characters = state.Characters.ToList() }; Encounter = encounter; CommandId = commandId; Dice = new(encounter.Seed, encounter.RandomCursor, physical);
    }
    public SheetState Sheet(Guid id) => CombatValidation.Sheet(State, id);
    public Participant Participant(Guid id) => CombatValidation.Participant(State, Encounter, id);
    public void SetSheet(Guid id, SheetState sheet) { var index = State.Characters.FindIndex(c => c.Id == id); State.Characters[index] = State.Characters[index] with { Sheet = CorrosionRules.Reconcile(State.Characters[index].Sheet!, sheet) }; CombatResurgenceRules.ReleaseTrwanie(this); }
    public void SetParticipant(Guid id, Func<Participant, Participant> update) => Encounter = Encounter with { Participants = Encounter.Participants.Select(p => p.Profile.CharacterId == id ? update(p) : p).ToArray() };
    public void Event(string kind, Guid? actor = null, Guid? target = null, string message = "", CombatEvent? details = null)
    {
        var sequence = (Encounter.Events?.LastOrDefault()?.Sequence ?? 0) + 1;
        // O histórico conserva o contrato atual; prevenção por etapa pertence ao placar do mestre.
        if (details?.Damage?.Stages is not null) details = details with { Damage = details.Damage with { Stages = null } };
        var evt = (details ?? new(sequence, CommandId, Time, kind)) with { Sequence = sequence, CommandId = CommandId, At = Time, Kind = kind, ActorId = actor, TargetId = target, Message = message, PhysicalDice = Dice.Physical };
        Encounter = Encounter with { Events = [.. Encounter.Events ?? [], evt] };
    }
    public void Require(Result<bool> result) { if (!result.IsSuccess) throw new InvalidOperationException(result.Error); }
    public void ApplyResource(Guid? target, ResourceChange change)
    { var r = ResourceEngine.Apply(State, CommandId, target, change); if (!r.IsSuccess) throw new InvalidOperationException(r.Error); State = r.Value!; CombatResurgenceRules.ReleaseTrwanie(this); }
    public void ApplyAsset(AssetChange change)
    { var r = AssetEngine.Apply(State, CommandId, change); if (!r.IsSuccess) throw new InvalidOperationException(r.Error); State = r.Value!; CombatResurgenceRules.ReleaseTrwanie(this); }
    public void Spend(CombatCost cost)
    {
        var t = Encounter.Turn!;
        var spent = CombatActionRules.Spend(t, Sheet(t.CharacterId), cost);
        Encounter = Encounter with { Turn = spent.Turn };
        SetSheet(t.CharacterId, spent.Sheet);
    }
    public void AddCondition(Guid target, ConditionInstance condition, bool allowVoxPeriodic = false)
    {
        if (!CombatValidation.Condition(condition, allowVoxPeriodic)) throw new InvalidOperationException("invalid_combat_condition");
        condition = CombatConditions.Normalize(condition);
        // D03: somente inconsciência explícita encerra a forma convencional aqui.
        // Moribundo, atordoamento e HP zero não comprovam inconsciência.
        if (condition.DefinitionId == "unconscious" && Sheet(target).ConventionalAscensionActive == true)
        {
            var ended = AscensionBudgetRules.EndConventionalAscension(Sheet(target));
            if (!ended.IsSuccess) throw new InvalidOperationException(ended.Error);
            SetSheet(target, ended.Value!);
        }
        SetParticipant(target, p => p with
        {
            Conditions = condition.Independent ? [.. p.Conditions ?? [], condition]
            : [.. (p.Conditions ?? []).Where(c => c.DefinitionId != condition.DefinitionId || c.Id == CombatResurgenceRules.AwakeningConditionId), condition with { Grade = Math.Max(condition.Grade, (p.Conditions ?? []).Where(c => c.DefinitionId == condition.DefinitionId).Select(c => c.Grade).DefaultIfEmpty(0).Max()) }]
        });
    }
    public static ConditionInstance BuiltIn(string id, Guid? source = null) => id switch
    {
        "grappled" => new(id, id, "Baseline combate", source, Remaining: int.MaxValue, KnownToController: true),
        "hidden" => new(id, id, "Baseline combate", source, Remaining: int.MaxValue, KnownToController: true),
        "prone" => new(id, id, "Baseline combate", source, Remaining: int.MaxValue, KnownToController: true),
        "immobilized" => new(id, id, "Baseline combate", source, Remaining: int.MaxValue, Restrictions: ActionRestriction.Movement, KnownToController: true),
        _ => throw new InvalidOperationException("invalid_combat_condition")
    };
    public CampaignState Finish()
    {
        Encounter = Encounter with { RandomCursor = Dice.Cursor };
        // A derrubada declarada fica pendente e continua valendo; o resto do que a pessoa fez neste comando encerra a sequência.
        if (supreme is { } who && Encounter.Pending?.Plan.Talent != TalentManeuver.SupremeTrip && (Encounter.Events ?? []).Any(e => e.CommandId == CommandId && e.ActorId == who)) Encounter = TalentManeuvers.Interleaved(Encounter, who);
        if (Encounter.Participants.Any(p => p.AwakeningAssist is not null && !CombatAwakeningRules.Eligible(Sheet(p.Profile.CharacterId), p)))
            Encounter = Encounter with
            {
                Participants = Encounter.Participants.Select(p =>
                p.AwakeningAssist is not null && !CombatAwakeningRules.Eligible(Sheet(p.Profile.CharacterId), p) ? p with { AwakeningAssist = null } : p).ToArray()
            };
        CyberneticsCombat.Settle(this);
        ConventionalMasteryRules.Resume(this);
        // Uma estrutura pode quebrar por qualquer dano recebido, inclusive fora de um ataque.
        foreach (var participant in Encounter.Participants) CombatResurgenceRules.EnsureAwakeningCondition(this, participant.Profile.CharacterId);
        ReactionPriorityRules.Open(this);
        RacialFallRules.Settle(this);
        if (Encounter.Turn is { } turn) Encounter = Encounter with { Turn = turn with { MovementRemaining = CombatMovement.Remaining(State, Encounter) } };
        var trwanie = TrwanieCombatRules.Reconcile(HartowanieCombatRules.Reconcile(VoxRecitationRules.InterruptInvalid(VoxOriginalPassiveRules.Reconcile(RacialCapabilityRules.Reconcile(State) with { Encounters = (State.Encounters ?? []).Select(e => e.Id == Encounter.Id ? Encounter : e).ToArray() }, CommandId), CommandId)));
        if (!trwanie.IsSuccess) throw new InvalidOperationException(trwanie.Error);
        return trwanie.Value!;
    }
    public void Run(CombatChange c)
    {
        var actor = c.ActorId ?? Encounter.Turn?.CharacterId ?? Encounter.Participants[0].Profile.CharacterId;
        switch (c.Action)
        {
            case CombatAction.Regenerate: RegenerationCombatRules.Deliberate(this, c); break;
            case CombatAction.ResolveRegeneration: RegenerationCombatRules.Respond(this, c); break;
            case CombatAction.ResolveAnatomyProtection: AnatomyProtectionRules.Respond(this, c); break;
            case CombatAction.Start: CombatTurns.Start(this); break;
            case CombatAction.ContinueRound: CombatTurns.ContinueRound(this); break;
            case CombatAction.ChooseDivineMaintenance: CombatTurns.ChooseDivineMaintenance(this, c); break;
            case CombatAction.Attack:
                var declared = Participant(actor).Profile.Attacks.Single(a => a.Id == c.AttackId);
                var plan = new ActionPlan(CommandId.ToString("N"), actor, c.TargetId, c.AttackId, RegionId: c.RegionId,
                    PaymentApproval: CombatValidation.PaymentFingerprint(Sheet(actor), declared, Participant(actor).CrimsonRounds > 0, State, c.StrahlAmplified), StrahlAmplified: c.StrahlAmplified, UsePerk: c.UsePerk, CyberId: c.CyberId, CyberEnergy: c.CyberEnergy, Heavy: c.Heavy, Follow: c.Follow);
                plan = TalentManeuvers.Deny(this, plan);
                if (TalentManeuvers.Answerable(this, plan)) Encounter = Encounter with { Pending = new(plan, c.TargetId!.Value, "attack") };
                else CombatAttackResolution.Resolve(this, plan, DefenseChoice.None, c.AuthorizeFirstEcho);
                Event("attack_planned", actor, c.TargetId, "Ataque confirmado; custos e alvo serão revalidados antes da resolução."); break;
            case CombatAction.React:
                var pending = Encounter.Pending!;
                if (pending.Kind == Quickhacks.Window) { Quickhacks.Respond(this, pending, c); break; }
                CyberneticsCombat.Respond(this, c);
                if (pending.Kind == "racial-manifestation") RacialDeclarationRules.Next(this, pending);
                else if (pending.Kind == "racial-enclosure") RacialFormationRules.Resolve(this, c);
                else if (pending.Kind == "racial-construction") RacialContactRules.Next(this, pending);
                else if (pending.Kind == "reflected-attack") RacialReflectionRules.Resolve(this, pending, c.Defense);
                else if (pending.Kind == "attack") CombatAttackResolution.Resolve(this, c.HalveBlocked ? pending.Plan with { HalveBlocked = true } : pending.Plan, c.Defense, c.AuthorizeFirstEcho, opportunity: pending.Plan.Interruption, step: c.Destination);
                else if (pending.Kind == "maneuver") CombatManeuvers.Resolve(this, pending.Plan, c.Defense, c.UsePerk);
                else if (pending.Kind == "arena-movement") SpatialExecution.Respond(this, pending, c);
                else CombatMovement.Respond(this, pending, c);
                if (pending.Kind is "attack" or "maneuver" && Encounter.Pending?.Kind != "reflected-attack") Encounter = Encounter with { Pending = null }; break;
            case CombatAction.GrantResurgence:
            case CombatAction.DamageResurgenceIntegrity:
                CombatResurgenceRules.Apply(this, c);
                break;
            case CombatAction.ActivateAscension:
            case CombatAction.DeactivateAscension:
                var ascension = CombatAscensionRules.Prepare(State, Encounter, actor, c.Action == CombatAction.ActivateAscension);
                if (!ascension.IsSuccess) throw new InvalidOperationException(ascension.Error);
                SetSheet(actor, ascension.Value!.Sheet);
                Encounter = Encounter with { Turn = ascension.Value.Turn };
                Event(c.Action == CombatAction.ActivateAscension ? "ascension_activated" : "ascension_deactivated", actor);
                break;
            case CombatAction.EndTurn: CombatTurns.EndTurn(this); break;
            case CombatAction.Move: CombatMovement.Begin(this, actor, c.Destination!); break;
            case CombatAction.ActivatePerk: PerkRules.Activate(this, c); break;
            case CombatAction.ActivateCyber: CyberneticsCombat.Activate(this, c); break;
            case CombatAction.EndCyber: CyberneticsCombat.End(this, c); break;
            case CombatAction.Aim: MarksmanRules.Aim(this, actor, c.AimPayment); break;
            case CombatAction.Reload: CombatInventory.Reload(this, c); break;
            case CombatAction.InterceptAttack: ConventionalMasteryRules.Intercept(this, c); break;
            case CombatAction.InterruptShot: ConventionalMasteryRules.Interrupt(this, c); break;
            case CombatAction.Interact: CombatInventory.Apply(this, c); break;
            case CombatAction.AllocatePassive: ApplyResource(actor, new(ResourceAction.AllocatePassive, Passive: c.Passive)); Event("passive_allocated", actor); break;
            case CombatAction.StandUp:
                Spend(CombatCost.Free);
                Encounter = Encounter with { Turn = Encounter.Turn! with { MovementSpent = checked(Encounter.Turn.MovementSpent + CombatMovement.StandUpCost(State, Encounter, actor)) } };
                PerkRules.StoodUp(this, actor);
                SetParticipant(actor, p => p with { Conditions = (p.Conditions ?? []).Where(c => c.DefinitionId != "prone").ToArray() }); Event("stand_up", actor); break;
            case CombatAction.Stance:
                CombatTalents.PayAction(this, actor, c.Action, c.AsBonus); Encounter = Encounter with { Turn = Encounter.Turn! with { Stance = true } };
                AddCondition(actor, new("stance", "stance", Participant(actor).Profile.Source, Remaining: checked(Participant(actor).Profile.StanceNormalTurns!.Value + 1), TickOnExtraTurn: Participant(actor).Profile.StanceTickOnExtraTurn, KnownToController: true));
                Event("stance", actor, message: "Postura assumida com duração aprovada no perfil."); break;
            case CombatAction.Analyze: EnergySense.Analyze(this, actor, c); break;
            case CombatAction.StrikeObject: ObjectRules.Strike(this, actor, c); break;
            case CombatAction.Blast: BlastRules.Resolve(this, actor, c); break;
            case CombatAction.Hide: EnergySense.Hide(this, actor); break;
            case CombatAction.Watch: MovementTalents.Watch(this, actor, c); break;
            case CombatAction.Dash: CombatTalents.PayAction(this, actor, c.Action, c.AsBonus); Encounter = Encounter with { Turn = Encounter.Turn! with { MovementGrants = checked(Encounter.Turn.MovementGrants + 1) } }; Event("dash", actor); break;
            case CombatAction.Disengage: CombatTalents.PayAction(this, actor, c.Action, c.AsBonus); Encounter = Encounter with { Turn = Encounter.Turn! with { Disengaging = true } }; Event("disengage", actor); break;
            case CombatAction.AssistAwakening: CombatAwakeningRules.Assist(this, c); break;
            case CombatAction.Help:
                if (c.TargetId is null || !Encounter.Participants.Any(p => p.Profile.CharacterId == c.TargetId) || c.TargetId == actor) throw new InvalidOperationException("invalid_combat_target");
                Spend(CombatCost.Main); if (c.UseTalent) GuardTalents.Protect(this, actor, c.TargetId.Value); else SetParticipant(c.TargetId.Value, p => p with { HelpedBy = actor }); Event("help", actor, c.TargetId); break;
            case CombatAction.Challenge: TalentManeuvers.Challenge(this, actor, c.TargetId); break;
            case CombatAction.Maneuver:
                Encounter = Encounter with { Pending = new(new(CommandId.ToString("N"), actor, c.TargetId, Maneuver: c.Maneuver, Destination: c.Destination, ManeuverAttribute: c.ManeuverAttribute, UsePerk: c.UsePerk, Talent: c.Talent, Feint: c.Feint, Unanswered: c.Unanswered, Projected: c.Projected), c.TargetId!.Value, "maneuver") }; Event("maneuver_planned", actor, c.TargetId); break;
            case CombatAction.Heal: CombatTurns.Heal(this, c); break;
            case CombatAction.AddCondition:
                if (c.TargetId is null || c.Condition is null) throw new InvalidOperationException("invalid_combat_condition");
                AddCondition(c.TargetId.Value, c.Condition); Event("condition_added", target: c.TargetId, message: c.Reason!); break;
            case CombatAction.RemoveCondition:
                if (c.TargetId is null) throw new InvalidOperationException("invalid_combat_target");
                SetParticipant(c.TargetId.Value, p => p with { Conditions = (p.Conditions ?? []).Where(x => x.Id != c.ConditionId).ToArray() }); Event("condition_removed", target: c.TargetId, message: c.Reason!); break;
            case CombatAction.ExtraTurn:
                if (c.TargetId is null || !CombatValidation.Living(Sheet(c.TargetId.Value))) throw new InvalidOperationException("invalid_combat_target");
                Encounter = Encounter with { ExtraTurns = [.. Encounter.ExtraTurns ?? [], c.TargetId.Value] }; Event("extra_turn_granted", target: c.TargetId, message: c.Reason!); break;
            case CombatAction.Delay: CombatTurns.Delay(this); break;
            case CombatAction.End: CombatTurns.End(this, c); break;
            case CombatAction.CancelPending when Encounter.DamageReroll is not null:
                Encounter = Encounter with { DamageReroll = null }; Event("pending_cancelled", message: c.Reason!); break;
            case CombatAction.CancelPending:
                if (Encounter.Pending is { Kind: "racial-enclosure", Formation: { } formation } && RacialArsenalStructures.Find(State, formation.RootId) is { } enclosure)
                    State = RacialArsenalCommands.End(State, enclosure.Actor, enclosure.Active.Id);
                State = VoxReactionRules.CancelHealing(State, Encounter);
                Encounter = Encounter with { Pending = null }; Event("pending_cancelled", message: c.Reason!); break;
            case CombatAction.ResolveRecovery: CombatTurns.Recovery(this, c); break;
            default: throw new InvalidOperationException("invalid_combat_command");
        }
    }
}
