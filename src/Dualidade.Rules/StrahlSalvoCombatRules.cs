using Dualidade.Domain;

namespace Dualidade.Rules;

public sealed record StrahlSalvoPrepared(Encounter Encounter, SheetState Before, CombatAttack Attack, StrahlSalvoCandidate Salvo);

// Candidato headless: escolhas defensivas já autorizadas pelo chamador futuro.
// Não é comando de rede e não concede conhecimento, visibilidade ou acesso a jogadores.
public static class StrahlSalvoCombatRules
{
    public static bool ValidDefinition(ManifestationDefinition d) => d.Targeting.StrahlSalvo is { } kind && Enum.IsDefined(kind) && d.Targeting.StrahlVariant is null
        && d.Category == ManifestationCategory.Racial && d.Origin == new ManifestationOrigin(EntityKind.Character)
        && d.Activation is { Kind: ActivationKind.Active, ActionCost: "main", Recitation: "", Trigger: "" }
        && d.Targeting is
        {
            RangeMetres: StrahlRules.RangeMetres, Resolution: ResolutionKind.Attack, Attribute: AttributeKind.Will,
            Area: "", Difficulty: null, LineOfSight: false, VoxHalfDamageOnSave: false, VoxSharedSave: false
        }
        && d.Targeting.Defense == ""
        && d.Targeting.Targets == (kind == StrahlSalvoKind.Salvenstrahl ? "one" : "multiple")
        && d.Access is { RequiresRelease: false } && !string.IsNullOrWhiteSpace(d.Access.MasteryId)
        && d.EnergyPolicyIds is { Length: 1 } && (d.MaintenancePolicyIds?.Length ?? 0) == 0
        && d.MaximumUses is null && d.CooldownSeconds is null && string.IsNullOrEmpty(d.ResourceCosts)
        && d.Duration is { Seconds: null, Tick: "" } && d.Duration.Unit is "seconds" or "event"
        && d.Effects is [
        {
            Operation: EffectOperation.Damage, DamageKind: HealthParcelKind.Cursed,
            OnResult: "success", ReferenceId: null, Restrictions: HealingRestriction.None
        } effect]
        && effect.Amount == (kind == StrahlSalvoKind.Salvenstrahl ? StrahlSalvoRules.SalvenDamage : StrahlSalvoRules.SplitterDamage);

    // O mestre vincula explicitamente cada variante à ficha/perfil, sem conceder por aptidão ou pelo nome.
    public static Result<ManifestationDefinition> Bind(CampaignState state, Guid actor, DefinitionPin pin)
    {
        var definition = (state.Assets?.Catalog?.Manifestations ?? []).SingleOrDefault(d => d.Id == pin.Id && d.Version == pin.Version);
        if (definition is not { Verified: true, Access: { Eligible: true, Known: true } } || !AssetCatalogRules.ValidManifestation(definition)
            || definition.Targeting.StrahlSalvo is not { } kind)
            return Result<ManifestationDefinition>.Fail("strahl_definition_unavailable");
        var sheet = CombatValidation.Sheet(state, actor);
        var access = RacialAccessRules.Inspect(sheet);
        if (access.DemonicEnergy != RacialEligibility.Eligible || access.Form == RacialForm.ResurgenceDemonic)
            return Result<ManifestationDefinition>.Fail("strahl_racial_access_required");
        var policy = (sheet.Resources?.Policies ?? []).SingleOrDefault(p => p.Id == definition.EnergyPolicyIds![0]);
        if (policy is not
            {
                Category: EnergyCategory.Strahl, Origin: EnergyOrigin.Own, IgnoreLimit: true, VitalPayment: false,
                EcoEligible: false, Maintenance: false, SurchargeApplies: true
            }
            || policy.ReferenceCost != (kind == StrahlSalvoKind.Salvenstrahl ? StrahlSalvoRules.SalvenReference : StrahlSalvoRules.SplitterReference)
            || EnergyRules.Manifestation(policy) != pin.Id)
            return Result<ManifestationDefinition>.Fail("strahl_policy_unavailable");
        return Result<ManifestationDefinition>.Success(definition);
    }

    public static Result<StrahlSalvoPrepared> Prepare(CampaignState original, long expectedRevision, string encounterId,
        Guid actorId, DefinitionPin pin, Guid[] targets, bool amplified = false, bool controllerPreview = false, SpatialScene? perceivedScene = null)
    {
        try
        {
            if (pin is null || targets is not { Length: > 0 }) return Result<StrahlSalvoPrepared>.Fail("invalid_strahl_salvo");
            var action = CombatActionRules.PrepareTurnAction(original, expectedRevision, encounterId, actorId, CombatCost.Main);
            if (!action.IsSuccess) return Result<StrahlSalvoPrepared>.Fail(action.Error!);
            if (!TableRules.SafeBoundary(original)) return Result<StrahlSalvoPrepared>.Fail("combat_resolution_pending");
            var encounter = CombatEngine.Find(original, encounterId)!;
            var definitions = original.Assets?.Catalog?.Manifestations ?? [];
            var bound = Bind(original, actorId, pin);
            if (!bound.IsSuccess) return Result<StrahlSalvoPrepared>.Fail(bound.Error!);
            var definition = bound.Value!;
            var kind = definition.Targeting.StrahlSalvo!.Value;
            if (!(original.Assets?.Scopes ?? []).Any(scope => scope.Id == encounter.ScopeId && scope.End is null && scope.Pins.Contains(pin)))
                return Result<StrahlSalvoPrepared>.Fail("manifestation_revision_pinned");
            if (CapabilitySealRules.Blocked(original, actorId, pin.Id)) return Result<StrahlSalvoPrepared>.Fail("capability_sealed");
            // Não cria grupo próprio para variante: exige referência convencional aprovada da mesma família.
            if (!definitions.Any(d => d.Id != pin.Id && d.Verified && AssetCatalogRules.ValidManifestation(d) && d.Category == ManifestationCategory.Racial
                && d.Origin == new ManifestationOrigin(EntityKind.Character) && d.Targeting is
                {
                    StrahlSalvo: null,
                    RangeMetres: StrahlRules.RangeMetres, Resolution: ResolutionKind.Attack, Attribute: AttributeKind.Will, Area: "", Targets: "one"
                }
                && d.Activation is { Kind: ActivationKind.Active, ActionCost: "main" }
                && d.Effects is [{ Operation: EffectOperation.Damage, Amount: StrahlRules.Damage, DamageKind: HealthParcelKind.Cursed }]
                && d.Targeting.StrahlVariant is null && d.Access.MasteryId == definition.Access.MasteryId))
                return Result<StrahlSalvoPrepared>.Fail("strahl_shared_mastery_required");
            var before = CombatValidation.Sheet(original, actorId);
            if (!CombatMath.Available(before, AttributeKind.Will)) return Result<StrahlSalvoPrepared>.Fail("combat_action_impossible");
            var actor = CombatValidation.Participant(encounter, actorId);
            var candidate = StrahlSalvoRules.Prepare(before, kind, actorId, targets, definition.EnergyPolicyIds![0], pin.Id,
                original.Timeline?.Seconds ?? 0, TalentExecutorRules.ExecutableRevisions(original), amplified, actor.CrimsonRounds > 0, original);
            if (!candidate.IsSuccess) return Result<StrahlSalvoPrepared>.Fail(candidate.Error!);
            var salvo = candidate.Value!;
            var rank = CombatMath.Mastery(before, definition.Access.MasteryId);
            var attack = new CombatAttack(pin.Id, definition.Name, definition.Source, definition.Version, AttributeKind.Will, [],
                [new(DamageType.Cursed, salvo.DamagePerBeam)], MasteryId: definition.Access.MasteryId, ReachMetres: StrahlRules.RangeMetres,
                Melee: false, ParryCompatible: false, Type: DamageType.Cursed, MasteryRank: rank, Strahl: pin);
            for (var i = 0; i < salvo.Targets.Length; i++)
            {
                var targetId = salvo.Targets[i];
                var target = encounter.Participants.FirstOrDefault(p => p.Profile.CharacterId == targetId);
                if (target is null || !controllerPreview && original.Characters.FirstOrDefault(c => c.Id == targetId)?.Sheet?.Resources?.Health is not { Life: LifeState.Alive or LifeState.Dying })
                    return Result<StrahlSalvoPrepared>.Fail("invalid_combat_target");
                if (ArenaRules.Attached(original, encounter))
                {
                    var spatial = controllerPreview
                        ? PerceivedAttack(perceivedScene, actorId, targetId, attack.ReachMetres)
                        : SpatialCombat.Attack(original, encounter, new("salvo-preview", actorId, targetId, attack.Id), attack);
                    if (!spatial.IsSuccess) return Result<StrahlSalvoPrepared>.Fail(spatial.Error!);
                }
                else if (CombatMath.Distance(actor.Profile.Position, target.Profile.Position) > attack.ReachMetres)
                    return Result<StrahlSalvoPrepared>.Fail("combat_target_out_of_range");
            }
            return Result<StrahlSalvoPrepared>.Success(new(encounter, before, attack, salvo));
        }
        catch (OverflowException) { return Result<StrahlSalvoPrepared>.Fail("numeric_overflow"); }
        catch (InvalidOperationException error) { return Result<StrahlSalvoPrepared>.Fail(error.Message); }
    }

    internal static Result<bool> PerceivedAttack(SpatialScene? scene, Guid actor, Guid target, decimal reach)
    {
        var from = scene?.Tokens.SingleOrDefault(t => t.CharacterId == actor);
        var to = scene?.Tokens.SingleOrDefault(t => t.CharacterId == target);
        if (scene is null || from is null || to is null) return Result<bool>.Fail("not_found");
        if (SpatialService.Distance(from.Position, from.Body, to.Position, to.Body) > reach)
            return Result<bool>.Fail("combat_target_out_of_range");
        return SpatialService.Ray(scene, from, to) ? Result<bool>.Success(true) : Result<bool>.Fail("spatial_action_unavailable");
    }

    public static Result<CampaignState> Resolve(CampaignState original, long expectedRevision, Guid commandId, string encounterId,
        Guid actorId, DefinitionPin pin, Guid[] targets, DefenseChoice[] defenses, bool amplified = false, DiceRoll[]? physical = null)
    {
        try
        {
            if (commandId == Guid.Empty || pin is null || targets is not { Length: > 0 } || defenses is null || targets.Length != defenses.Length)
                return Result<CampaignState>.Fail("invalid_strahl_salvo");
            var prepared = Prepare(original, expectedRevision, encounterId, actorId, pin, targets, amplified);
            if (!prepared.IsSuccess) return Result<CampaignState>.Fail(prepared.Error!);
            var (encounter, before, attack, salvo) = prepared.Value!;
            if ((encounter.Events ?? []).Any(e => e.CommandId == commandId)) return Result<CampaignState>.Fail("combat_command_already_applied");
            var rank = attack.MasteryRank;
            ActionPlan Plan(int index) => new(commandId.ToString("N") + ":beam:" + index, actorId, salvo.Targets[index], attack.Id, StrahlAmplified: amplified, Unanswered: TalentManeuvers.Checkmated(encounter, actorId, salvo.Targets[index]));
            var selected = new Dictionary<Guid, int>();
            for (var i = 0; i < salvo.Targets.Length; i++)
            {
                var targetId = salvo.Targets[i];
                var target = CombatValidation.Participant(encounter, targetId);
                var valid = CombatAttackResolution.ValidateDefenseForAttack(original, encounter, new(Plan(i), targetId, "attack"), defenses[i], attack);
                if (!valid.IsSuccess) return Result<CampaignState>.Fail(valid.Error!);
                if (defenses[i] != DefenseChoice.None)
                {
                    selected[targetId] = selected.GetValueOrDefault(targetId) + 1;
                    if (selected[targetId] > target.ReactionLimit - target.ReactionsUsed)
                        return Result<CampaignState>.Fail("combat_reaction_unavailable");
                }
            }
            // Apenas depois de todas as validações. Falhas tardias descartam a sessão inteira.
            var s = new CombatSession(original, encounter, commandId, physical);
            s.SetSheet(actorId, salvo.Payment.Sheet);
            s.Spend(CombatCost.Main); CombatTalents.Attacked(s, actorId);
            s.Event("strahl_energy_committed", actorId, message: $"Energy comprometida: {salvo.Payment.OwnCost}; feixes: {salvo.Targets.Length}.");
            for (var i = 0; i < salvo.Targets.Length; i++)
            {
                var targetId = salvo.Targets[i]; var plan = Plan(i);
                if (s.Sheet(targetId).Resources!.Health!.Life == LifeState.Dead)
                {
                    s.Event("attack", actorId, targetId, "Feixe sem consequência: alvo já morto.");
                    continue;
                }
                var defense = defenses[i];
                // Queda ou desgaste de equipamento por feixe anterior pode invalidar a reação escolhida.
                // Nesse caso só este feixe volta à defesa passiva, sem consumir reação indisponível.
                if (!CombatAttackResolution.ValidateDefenseForAttack(s.State, s.Encounter, new(plan, targetId, "attack"), defense, attack).IsSuccess)
                    defense = DefenseChoice.None;
                var distance = StrahlTalentRules.Distance(s.State, s.Encounter, actorId, targetId);
                var proximity = salvo.Proximity ? StrahlTalentRules.Proximity(distance) : 1;
                var benefits = new StrahlBenefits(rank, rank >= 4, false, salvo.AccuracyBonus, proximity,
                    salvo.DamageAt(distance), null, amplified);
                MasteryLearningAwards.Exchange(s, plan, attack, defense);
                CombatAttackResolution.ResolvePaidImpact(s, plan, defense, attack, before, salvo.Payment.Sheet, null, benefits);
            }
            if (!s.Dice.Complete) return Result<CampaignState>.Fail("invalid_physical_rolls");
            return Result<CampaignState>.Success(s.Finish());
        }
        catch (OverflowException) { return Result<CampaignState>.Fail("numeric_overflow"); }
        catch (InvalidOperationException error) { return Result<CampaignState>.Fail(error.Message); }
    }
}
