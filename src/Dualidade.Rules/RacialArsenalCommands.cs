using Dualidade.Domain;

namespace Dualidade.Rules;

public sealed record RacialCapabilityQuote(CampaignState State, ManifestationDefinition Definition,
    CombatCost? ActionCost, decimal EnergyCost, decimal MovementCost, bool Reaction = false);

public static class RacialArsenalCommands
{
    public static Result<RacialCapabilityQuote> Prepare(CampaignState state, Encounter e, CombatChange c, Guid command, SpatialScene? perceived = null)
    {
        try { return PrepareCore(state, e, c, command, perceived); }
        catch (OverflowException) { return Result<RacialCapabilityQuote>.Fail("numeric_overflow"); }
        catch (InvalidOperationException) { return Result<RacialCapabilityQuote>.Fail("racial_capability_unavailable"); }
    }

    private static Result<RacialCapabilityQuote> PrepareCore(CampaignState state, Encounter e, CombatChange c, Guid command, SpatialScene? perceived)
    {
        Result<RacialCapabilityQuote> Fail(string error) => Result<RacialCapabilityQuote>.Fail(error);
        if (c.ActorId is not { } actor || c.Racial is not { } r
            || c != new CombatChange(CombatAction.UseRacialCapability, Reason: c.Reason, EncounterId: c.EncounterId,
                ActorId: actor, TargetId: c.TargetId, Racial: r, PhysicalRolls: c.PhysicalRolls)) return Fail("invalid_combat_command");
        if (e.RegenerationWindow is not null || e.AnatomyProtections is not null || e.DamageReroll is not null || e.DivineMaintenance is not null || e.RoundDue || e.RacialInterruption is not null || e.Pending?.Kind is "racial-enclosure" or "racial-fall-arbitration")
            return Fail("combat_resolution_pending");
        if (e.Pending?.Priority is not null && e.Pending.ReactorId != actor) return Fail("reaction_priority_unavailable");
        var bound = RacialCapabilityRules.Bind(state, e, actor, r.Definition, !r.End);
        if (!bound.IsSuccess) return Fail(bound.Error!); var d = bound.Value!; var kind = d.Targeting.Racial!.Kind;
        // Proteger, ancorar, refletir ou saltar é defesa do alvo da finta; o grito que interrompe não é, e quem está de fora responde normalmente.
        if (!r.End && e.Pending is { Plan.Unanswered: true } && e.Pending.Plan.TargetId == actor && kind is RacialCapabilityKind.Bastion or RacialCapabilityKind.Kotwica or RacialCapabilityKind.Odbicie or RacialCapabilityKind.Przeskok) return Fail("combat_reaction_unavailable");
        if (c.PhysicalRolls is not null && (r.End || kind is not (RacialCapabilityKind.Hollenschrei or RacialCapabilityKind.Rozbicie or RacialCapabilityKind.Klatka))) return Fail("invalid_physical_rolls");
        var original = CombatValidation.Sheet(state, actor); var active = original.Resources?.Arsenal?.Active ?? [];
        if (r.End)
        {
            if (r != new RacialCapabilityRequest(r.Definition, End: true, ActiveId: r.ActiveId) || c.TargetId is not null
                || !active.Any(a => a.Id == r.ActiveId && a.Definition == r.Definition)
                    && !(kind == RacialCapabilityKind.Zbrojownia && (original.Resources?.Arsenal?.Materializations ?? []).Any(m => m.ItemId == r.ActiveId && m.Definition == r.Definition && m.CreatorId == actor))) return Fail("racial_capability_unavailable");
            var boundary = CombatActionRules.PrepareTurnAction(state, state.Revision, e.Id, actor, CombatCost.Free, requiresBody: false);
            if (!boundary.IsSuccess) return Fail(boundary.Error!);
            if (kind == RacialCapabilityKind.Zbrojownia)
            {
                var item = (state.Assets?.Items ?? []).SingleOrDefault(i => i.Id == r.ActiveId && !InventoryRules.IsDestroyed(i));
                if (item is null) return Fail("racial_capability_unavailable");
                var dissolved = state with
                {
                    Assets = state.Assets! with
                    {
                        Items = state.Assets!.Items!.Select(i => i.Id == item.Id
                    ? i with { Integrity = 0, Destroyed = true, History = [.. i.History ?? [], "Materialização dissipada pelo criador"] } : i).ToArray()
                    }
                };
                return Result<RacialCapabilityQuote>.Success(new(dissolved, d, null, 0, 0));
            }
            return Result<RacialCapabilityQuote>.Success(new(End(state, actor, r.ActiveId!), d, null, 0, 0));
        }
        if (kind is RacialCapabilityKind.Instinct or RacialCapabilityKind.Flight) return Fail("racial_passive_no_activation");
        if (kind == RacialCapabilityKind.Rozbicie && e.Pending is { Kind: "racial-construction" })
            return RacialArsenalStructures.PrepareContact(state, e, c, d);
        if (kind == RacialCapabilityKind.Przeskok && e.Pending is not null)
            return RacialArsenalReactions.PreparePrzeskok(state, e, c, d, perceived);
        if (kind == RacialCapabilityKind.Bastion && r.Fortress)
            return RacialBastionRules.PrepareFortress(state, e, c, command, d);
        if (kind is RacialCapabilityKind.Kotwica or RacialCapabilityKind.Bastion or RacialCapabilityKind.Hollenschrei or RacialCapabilityKind.Odbicie)
            return RacialArsenalReactions.Prepare(state, e, c, command, d, perceived);
        var mastery = CombatMath.Mastery(original, d.Access.MasteryId);
        if (r.BonusActivation && !(kind == RacialCapabilityKind.Doskonalosc && mastery >= 4 || kind == RacialCapabilityKind.Zbrojownia && QuickForge(state, original, r))) return Fail("racial_bonus_unavailable");
        var cost = r.BonusActivation ? CombatCost.Bonus : kind is RacialCapabilityKind.Doskonalosc or RacialCapabilityKind.Przeskok ? CombatCost.Free
            : kind is RacialCapabilityKind.Blutspur or RacialCapabilityKind.Cisza ? CombatCost.Bonus : CombatCost.Main;
        var turn = CombatActionRules.PrepareTurnAction(state, state.Revision, e.Id, actor, cost);
        if (!turn.IsSuccess) return Fail(turn.Error!);
        var candidate = turn.Value!; decimal movement = 0;
        if (!r.BonusActivation && kind is (RacialCapabilityKind.Doskonalosc or RacialCapabilityKind.Przeskok))
        {
            movement = CombatMovement.Maximum(state, e, actor);
            if (movement <= 0 || CombatMovement.Remaining(state, e) < movement) return Fail("insufficient_movement");
            candidate = candidate with
            {
                Encounters = candidate.Encounters!.Select(n => n.Id == e.Id ? n with
                { Turn = n.Turn! with { MovementSpent = n.Turn.MovementSpent + movement, MovementRemaining = 0 } } : n).ToArray()
            };
        }
        var policies = Payment(state, actor, d, r);
        if (!policies.IsSuccess) return Fail(policies.Error!);
        var p = e.Participants.Single(p => p.Profile.CharacterId == actor);
        var paid = EnergyRules.Pay(state, original, policies.Value!.Select(policy => RacialCapabilityRules.ContextPolicy(original, p, policy)).ToArray(), true, state.Timeline?.Seconds ?? 0);
        if (!paid.IsSuccess) return Fail(paid.Error!);
        candidate = candidate with
        {
            Characters = candidate.Characters.Select(ch => ch.Id == actor ? ch with
            {
                Sheet = paid.Value!.Sheet with
                { Resources = paid.Value.Sheet.Resources! with { ActedThisRound = true, PassiveWindowRound = null } }
            } : ch).ToList()
        };
        var rank = CombatMath.Mastery(original, d.Access.MasteryId); var now = state.Timeline?.Seconds ?? 0;
        var entry = new RacialActiveCapability(command.ToString("N"), r.Definition, kind, now, null, rank, d.Source);
        if (active.Any(a => a.Kind == kind) && kind is RacialCapabilityKind.Doskonalosc or RacialCapabilityKind.Blutspur or RacialCapabilityKind.Cisza)
            return Fail("racial_capability_already_active");
        switch (kind)
        {
            case RacialCapabilityKind.Doskonalosc:
                if (r != new RacialCapabilityRequest(r.Definition, ChosenTechniqueId: r.ChosenTechniqueId, ChosenRelicId: r.ChosenRelicId, BonusActivation: r.BonusActivation) || c.TargetId is not null
                    || r.ChosenTechniqueId is not null && r.ChosenRelicId is not null) return Fail("invalid_racial_choice");
                if (!RacialArsenalEffects.ValidAmplificationChoice(state, actor, r)) return Fail("invalid_racial_choice");
                entry = entry with { ChosenTechniqueId = r.ChosenTechniqueId, ChosenRelicId = r.ChosenRelicId };
                break;
            case RacialCapabilityKind.Cisza:
                if (r != new RacialCapabilityRequest(r.Definition) || c.TargetId is not null) return Fail("invalid_racial_choice");
                entry = entry with { RemainingOwnTurns = rank >= 4 ? 3 : 2, SkipActivationTurn = e.Turn?.Extra != true };
                break;
            case RacialCapabilityKind.Blutspur:
                if (r != new RacialCapabilityRequest(r.Definition, BloodSampleId: r.BloodSampleId) || c.TargetId is not null) return Fail("invalid_racial_choice");
                var sample = (state.Assets?.BloodSamples ?? []).SingleOrDefault(s => s.Id == r.BloodSampleId && s.HolderId == actor);
                if (sample is null) return Fail("racial_sample_unavailable");
                entry = entry with { TrackedTargetId = sample.TargetId, ExpiresAt = checked(now + (rank >= 4 ? 86400 : 3600)) };
                break;
            case RacialCapabilityKind.Przeskok:
                if (r != new RacialCapabilityRequest(r.Definition, Destination: r.Destination) || c.TargetId is not null) return Fail("invalid_racial_choice");
                var moved = RacialArsenalEffects.Przeskok(candidate, e.Id, actor, d, r.Destination, rank, perceived);
                return moved.IsSuccess ? Result<RacialCapabilityQuote>.Success(new(moved.Value!, d, cost, paid.Value!.OwnCost, movement)) : Fail(moved.Error!);
            case RacialCapabilityKind.Zbrojownia:
                if (r != new RacialCapabilityRequest(r.Definition, ModelId: r.ModelId, ModelVersion: r.ModelVersion, BonusActivation: r.BonusActivation) || c.TargetId is not null) return Fail("invalid_racial_choice");
                var materialized = RacialArsenalEffects.Materialize(candidate, actor, d, r, entry.Id);
                return materialized.IsSuccess ? Result<RacialCapabilityQuote>.Success(new(materialized.Value!, d, cost, paid.Value!.OwnCost, 0)) : Fail(materialized.Error!);
            case RacialCapabilityKind.Klatka:
                return RacialArsenalStructures.PrepareKlatka(candidate, e, c, d, entry, paid.Value!.OwnCost, perceived);
            case RacialCapabilityKind.Rozbicie:
                return RacialArsenalStructures.PrepareRozbicie(candidate, e, c, d, paid.Value!.OwnCost);
            default: return Fail("racial_modality_not_adapted");
        }
        candidate = RacialCapabilityRules.Store(candidate, actor, [.. active, entry]);
        if (entry.ExpiresAt is { } end)
            candidate = candidate with
            {
                Timeline = (candidate.Timeline ?? new()) with
                {
                    Effects = [.. candidate.Timeline?.Effects ?? [],
                new("racial:" + entry.Id, actor, TimedEffectKind.ModifierExpiry, end, Source: d.Source, RacialInstanceId: entry.Id)]
                }
            };
        return Result<RacialCapabilityQuote>.Success(new(candidate, d, cost, paid.Value!.OwnCost, movement));
    }

    // O talento acelera armas; munição continua pela ação principal.
    private static bool QuickForge(CampaignState state, SheetState sheet, RacialCapabilityRequest r) => TalentEffects.Has(state, sheet, TalentEffectKind.QuickForge)
        && (state.Assets?.Catalog?.Items ?? []).Any(m => m.Id == r.ModelId && m.Version == r.ModelVersion && m.Kind == ItemKind.Weapon);
    public static Result<EnergyPolicy[]> Payment(CampaignState state, Guid actor, ManifestationDefinition d, RacialCapabilityRequest? request = null)
    {
        var policies = CombatValidation.Sheet(state, actor).Resources?.Policies ?? [];
        var ids = d.EnergyPolicyIds ?? [];
        if (ids.Length == 0 || ids.Distinct().Count() != ids.Length) return Result<EnergyPolicy[]>.Fail("racial_payment_requires_definition");
        var found = ids.Select(id => policies.SingleOrDefault(p => p.Id == id)).ToArray();
        if (found.Any(p => p is null || p.Category != EnergyCategory.Conventional || p.Origin != EnergyOrigin.Own
            || p.Maintenance || p.VitalPayment || p.EcoEligible || EnergyRules.Manifestation(p) != d.Id))
            return Result<EnergyPolicy[]>.Fail("racial_payment_requires_definition");
        if (d.Targeting.Racial?.Kind == RacialCapabilityKind.Rozbicie)
        {
            if (request?.EntityId is { } mundaneId && RacialMundaneRules.Find(state, mundaneId) is { } mundane)
            {
                if (found.Length != 1) return Result<EnergyPolicy[]>.Fail("racial_payment_requires_definition");
                return Result<EnergyPolicy[]>.Success([found[0]! with { ReferenceCost = mundane.Rupture!.ReferenceCost }]);
            }
            if (request?.EntityId is not { } entity || RacialArsenalStructures.Find(state, entity)?.Active.ReferenceCost is not { } targetCost || found.Length != 1)
                return Result<EnergyPolicy[]>.Fail("racial_structure_unavailable");
            found[0] = found[0]! with { ReferenceCost = Math.Max(300, targetCost * .5m) };
        }
        if (d.Targeting.Racial?.Kind == RacialCapabilityKind.Zbrojownia && request?.ModelId is { } model
            && (state.Assets?.Catalog?.Items ?? []).SingleOrDefault(m => m.Id == model && m.Version == request.ModelVersion)?.Kind == ItemKind.Ammunition)
        {
            if (d.Targeting.Racial.AmmunitionReferenceCost is not >= 0 || found.Length != 1) return Result<EnergyPolicy[]>.Fail("racial_ammunition_requires_definition");
            found[0] = found[0]! with { ReferenceCost = d.Targeting.Racial.AmmunitionReferenceCost.Value };
        }
        return Result<EnergyPolicy[]>.Success(found.Select(p => p!).ToArray());
    }

    public static CampaignState End(CampaignState state, Guid actor, string id)
    {
        var active = CombatValidation.Sheet(state, actor).Resources!.Arsenal!.Active;
        var ended = active.SingleOrDefault(a => a.Id == id);
        state = RacialCapabilityRules.Store(state, actor, active.Where(a => a.Id != id).ToArray());
        if (ended?.EntityId is { } entity && state.Arena?.Instance is { } map)
            state = state with
            {
                Arena = state.Arena with
                {
                    Instance = map with
                    { DynamicEntities = map.DynamicEntities.Select(e => e.Id == entity || (e.Properties ?? []).Contains("racial-root:" + entity) ? e with { Active = false } : e).ToArray(), GeometryRevision = checked(map.GeometryRevision + 1) }
                }
            };
        return RacialCapabilityRules.RefreshAmbientIsolation(state with { Timeline = (state.Timeline ?? new()) with { Effects = (state.Timeline?.Effects ?? []).Where(e => e.RacialInstanceId != id).ToArray() } });
    }
}
