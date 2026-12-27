using Dualidade.Domain;

namespace Dualidade.Rules;

public static class RacialInterruptionRules
{
    public static Result<RacialCapabilityQuote> Prepare(CampaignState state, Encounter e, CombatChange c, Guid command, ManifestationDefinition d, SpatialScene? perceived = null)
    {
        Result<RacialCapabilityQuote> Fail(string error) => Result<RacialCapabilityQuote>.Fail(error);
        var actor = c.ActorId!.Value; var r = c.Racial!;
        if (e.Pending is null || e.Pending.Kind == "racial-manifestation" && e.Pending.ReactorId != actor || e.RacialInterruption is not null || r != new RacialCapabilityRequest(r.Definition) || c.TargetId is not null)
            return Fail("racial_reaction_unavailable");
        var sheet = CombatValidation.Sheet(state, actor); var p = e.Participants.Single(p => p.Profile.CharacterId == actor);
        if (p.ReactionsUsed >= p.ReactionLimit || !CombatValidation.Living(sheet)
            || CombatValidation.Restricted(TrwanieRules.Effective(sheet, p), ActionRestriction.Reaction | ActionRestriction.Speech | ActionRestriction.Body))
            return Fail("racial_reaction_unavailable");
        var rank = CombatMath.Mastery(sheet, d.Access.MasteryId); var maximum = (2 + Math.Min(rank, 3)) * 6 * CombatMath.Attribute(sheet, AttributeKind.Will) / 100;
        foreach (var target in Targets(state, e, actor, d, rank).Where(id => perceived is null || perceived.Tokens.Any(t => t.CharacterId == id)))
        {
            var s = CombatValidation.Sheet(state, target);
            if (s.Resources?.Health is not { RequiresArbitration: false } || s.CurrentHp is null) return Fail("racial_impact_requires_arbitration");
            // Não ampliar silenciosamente Expert para impactos de área com múltiplas
            // decisões letais. O guard depende do máximo, nunca de uma face futura.
            var regen = RegenerationRules.Bind(state, e, target);
            if (regen.IsSuccess && regen.Value >= 4 && s.CurrentHp <= maximum && s.Resources.Health.Frozen != true)
                return Fail("racial_area_regeneration_requires_arbitration");
        }
        var policies = RacialArsenalCommands.Payment(state, actor, d); if (!policies.IsSuccess) return Fail(policies.Error!);
        var paid = EnergyRules.Pay(state, sheet, policies.Value!.Select(policy => RacialCapabilityRules.ContextPolicy(sheet, p, policy)).ToArray(), true, state.Timeline?.Seconds ?? 0);
        if (!paid.IsSuccess) return Fail(paid.Error!);
        var candidate = state with
        {
            Characters = state.Characters.Select(ch => ch.Id == actor ? ch with { Sheet = paid.Value!.Sheet } : ch).ToList(),
            Encounters = state.Encounters!.Select(n => n.Id == e.Id ? n with
            {
                Pending = n.Pending! with { RacialResponse = new(RacialCapabilityKind.Hollenschrei, actor, r.Definition) },
                Participants = n.Participants.Select(p => p.Profile.CharacterId == actor ? p with { ReactionsUsed = p.ReactionsUsed + 1 } : p).ToArray()
            } : n).ToArray()
        };
        return Result<RacialCapabilityQuote>.Success(new(candidate, d, null, paid.Value!.OwnCost, 0, true));
    }
    private static Guid[] Targets(CampaignState state, Encounter e, Guid actor, ManifestationDefinition d, int rank)
    {
        var origin = e.Participants.Single(p => p.Profile.CharacterId == actor).Profile.Position;
        return e.Participants.Where(p => p.Profile.CharacterId != actor && CombatMath.Distance(origin, p.Profile.Position) <= (rank >= 4 ? 12 : 8))
            .Where(p => !d.Targeting.LineOfEffect || SpatialCombat.LineOfEffect(state, e, actor, p.Profile.CharacterId))
            .Select(p => p.Profile.CharacterId).OrderBy(id => Array.IndexOf(e.Order, id)).ToArray();
    }
    public static void Begin(CombatSession s, CombatChange c, ManifestationDefinition d)
    {
        var actor = c.ActorId!.Value; var rank = CombatMath.Mastery(s.Sheet(actor), d.Access.MasteryId);
        decimal dice = 0; for (var i = 0; i < 2 + Math.Min(rank, 3); i++) dice += s.Dice.Draw(6);
        var magnitude = dice * CombatMath.Attribute(s.Sheet(actor), AttributeKind.Will) / 100;
        var difficulty = 11 + CombatMath.Mod(s.Sheet(actor), AttributeKind.Will) + rank + RacialTalents.Value(s.State, s.Sheet(actor), TalentEffectKind.RoarDifficulty);
        var victims = Targets(s.State, s.Encounter, actor, d, rank).Select(target =>
        {
            var bonus = CombatMath.Mod(s.Sheet(target), AttributeKind.Will) + RacialTalents.Interruption(s.State, s.Sheet(target), s.Time) + Incantation(s, target);
            var natural = s.Dice.Draw(20); if (Reciting(s, target)) natural = GuardTalents.Retry(s, target, natural, natural + bonus >= difficulty, TalentEffectKind.IncantationRetry, "Voz inabalável: o teste para manter o encantamento foi rolado de novo.");
            var total = natural + bonus;
            return new RacialInterruptionVictim(target, natural, total, total >= difficulty);
        }).ToArray();
        s.Encounter = s.Encounter with { RacialInterruption = new(actor, c.Racial!.Definition, rank, magnitude, difficulty, victims) };
        s.Event("racial_interruption_declared", actor);
        Continue(s);
    }
    public static RacialActiveCapability? Cisza(SheetState sheet, decimal at) => !CombatValidation.Living(sheet) ? null : (sheet.Resources?.Arsenal?.Active ?? [])
        .SingleOrDefault(a => a.Kind == RacialCapabilityKind.Cisza && (a.RemainingOwnTurns > 0 || a.ExpiresAt > at) && RacialCapabilityRules.HasNature(sheet, a.Kind) && a.MasteryRank == 5 && !a.RerollUsed);

    public static Result<bool> ValidateChoice(CampaignState state, Encounter e, CombatChange c)
    {
        if (e.RacialInterruption is not { } pending || pending.Index >= pending.Victims.Length || c.ActorId != pending.Victims[pending.Index].CharacterId
            || c.Racial is not { } r || c != new CombatChange(CombatAction.ResolveRacialInterruption, Reason: c.Reason, EncounterId: c.EncounterId, ActorId: c.ActorId, Racial: r, PhysicalRolls: c.PhysicalRolls)
            || r != new RacialCapabilityRequest(r.Definition, Reroll: r.Reroll) || pending.Victims[pending.Index].Passed
            || state.Table?.Paused == true) return Result<bool>.Fail("racial_interruption_unavailable");
        var active = Cisza(CombatValidation.Sheet(state, c.ActorId!.Value), state.Timeline?.Seconds ?? 0);
        // Manter o resultado não usa a capacidade. Perda/selamento após a abertura
        // retira a rerrolagem, mas não pode deixar a resolução persistente sem saída.
        if (!r.Reroll) return Result<bool>.Success(true);
        return active?.Definition == r.Definition && RacialCapabilityRules.Bind(state, e, c.ActorId.Value, r.Definition).IsSuccess ? Result<bool>.Success(true) : Result<bool>.Fail("racial_interruption_unavailable");
    }
    public static void Choose(CombatSession s, CombatChange c)
    {
        var pending = s.Encounter.RacialInterruption!; var victim = pending.Victims[pending.Index];
        if (c.Racial!.Reroll)
        {
            var active = Cisza(s.Sheet(victim.CharacterId), s.Time)!; var natural = s.Dice.Draw(20);
            var total = natural + CombatMath.Mod(s.Sheet(victim.CharacterId), AttributeKind.Will) + RacialTalents.Interruption(s.State, s.Sheet(victim.CharacterId), s.Time) + Incantation(s, victim.CharacterId);
            s.State = RacialCapabilityRules.Store(s.State, victim.CharacterId, s.Sheet(victim.CharacterId).Resources!.Arsenal!.Active
                .Select(a => a.Id == active.Id ? a with { RerollUsed = true } : a).ToArray());
            victim = victim with { Natural = total > victim.Total ? natural : victim.Natural, Total = Math.Max(victim.Total, total), Passed = total >= pending.Difficulty };
        }
        victim = victim with { Decided = true };
        s.Encounter = s.Encounter with { RacialInterruption = pending with { Victims = pending.Victims.Select((v, i) => i == pending.Index ? victim : v).ToArray() } };
        Continue(s);
    }
    // Só quem está no meio de um encantamento tem o que preservar.
    private static bool Reciting(CombatSession s, Guid id) => VoxRecitationRules.Pending(s.State, id) is not null;
    private static decimal Incantation(CombatSession s, Guid id) => Reciting(s, id) ? TalentEffects.Value(s.State, s.Sheet(id), TalentEffectKind.IncantationGuard) : 0;
    private static void Continue(CombatSession s)
    {
        while (s.Encounter.RacialInterruption is { } resolution && resolution.Index < resolution.Victims.Length)
        {
            var v = resolution.Victims[resolution.Index]; var before = s.Sheet(v.CharacterId);
            if (!v.Passed && !v.Decided && Cisza(before, s.Time) is not null) return;
            var mitigations = HartowanieCombatRules.RequireMitigations(s, v.CharacterId, true).ToList();
            if (ItemMechanicsRules.Armor(s.State, v.CharacterId, s.Participant(v.CharacterId).Profile.ArmorId) is { } armor) mitigations.Add(armor);
            var damage = BastionImpactRules.Resolve(s, v.CharacterId, [new(DamageType.Cursed, resolution.Magnitude * (v.Passed ? .5m : 1))],
                s.Participant(v.CharacterId).Profile.Traits ?? [], mitigations.ToArray(), SheetRules.HpMaximum(before));
            if (!damage.IsSuccess) throw new InvalidOperationException(damage.Error);
            before = s.Sheet(v.CharacterId);
            var applied = CombatImpactRules.ApplyResolved(before, damage.Value!, "racial:" + s.CommandId.ToString("N") + ":" + resolution.Index, s.Time,
                sources: [new(CharacterId: resolution.ActorId, DefinitionId: resolution.Definition.Id, DefinitionVersion: resolution.Definition.Version,
                    Nature: DamageSourceNature.Demonic, Recovery: RecoveryOrigin.Conventional)], campaign: s.State, receiver: v.CharacterId);
            if (!applied.IsSuccess) throw new InvalidOperationException(applied.Error); s.SetSheet(v.CharacterId, applied.Value!.Sheet);
            if (!v.Passed)
            {
                s.SetParticipant(v.CharacterId, p => p with { Conditions = (p.Conditions ?? []).Where(c => c.DefinitionId != "stance").ToArray() });
                if (s.Encounter.Turn?.CharacterId == v.CharacterId) s.Encounter = s.Encounter with { Turn = s.Encounter.Turn with { Stance = false } };
                s.State = VoxRecitationRules.InterruptActor(s.State, s.CommandId, v.CharacterId);
                foreach (var instance in (s.State.Assets?.Instances ?? []).Where(i => i.CasterId == v.CharacterId && i.Status == InstanceStatus.Active
                    && (s.State.Assets?.Catalog?.Manifestations ?? []).Any(d => d.Id == i.DefinitionId && d.Version == i.DefinitionVersion && d.Duration.RequiresConcentration == true)).ToArray())
                {
                    var ended = AssetEngine.EndLifecycleInstance(s.State, s.CommandId, instance.Id, "Interrupção explícita de concentração");
                    if (!ended.IsSuccess) throw new InvalidOperationException(ended.Error); s.State = ended.Value!;
                }
                if (resolution.Rank == 5) s.AddCondition(v.CharacterId, new("racial-suppression:" + s.CommandId.ToString("N"), "reaction-suppressed", "Interrupção recebida",
                    Restrictions: ActionRestriction.Reaction, RemoveAtTurnStart: true, KnownToController: true));
            }
            s.Event("racial_interruption_impact", resolution.ActorId, v.CharacterId, "Resistência e impacto resolvidos.",
                new(0, s.CommandId, s.Time, "racial_interruption_impact", Natural: v.Natural, AttackTotal: v.Total, Hit: !v.Passed, Damage: damage.Value, Effective: applied.Value.Applied));
            s.Encounter = s.Encounter with
            {
                RacialInterruption = resolution with
                { Index = resolution.Index + 1, Victims = resolution.Victims.Select((n, i) => i == resolution.Index ? v with { Applied = true } : n).ToArray() }
            };
        }
        var complete = s.Encounter.RacialInterruption!;
        var interrupted = complete.Victims.Where(v => !v.Passed).Select(v => v.CharacterId).ToHashSet();
        if (s.Encounter.Pending is { } primary && (interrupted.Contains(primary.Plan.ActorId) || !CombatValidation.Living(s.Sheet(primary.Plan.ActorId))))
        {
            s.State = VoxReactionRules.CancelHealing(s.State, s.Encounter);
            s.Encounter = s.Encounter with { Pending = null };
            if (s.State.Arena?.Instance?.Trajectory is { } trajectory && interrupted.Contains(trajectory.ActorId))
                s.State = s.State with { Arena = s.State.Arena with { Instance = s.State.Arena.Instance with { Trajectory = null } } };
            s.Event("racial_action_interrupted", complete.ActorId, primary.Plan.ActorId, "Resolução ainda não comprometida cancelada; ações anteriores preservadas.");
        }
        else if (s.Encounter.Pending is { Kind: "racial-manifestation" } declaration) RacialDeclarationRules.Next(s, declaration);
        else if (s.Encounter.Pending is { } kept) s.Encounter = s.Encounter with { Pending = kept with { RacialResponse = null } };
        s.Encounter = s.Encounter with { RacialInterruption = null };
    }
}
