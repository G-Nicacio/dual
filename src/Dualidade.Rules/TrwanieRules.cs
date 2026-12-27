using Dualidade.Domain;

namespace Dualidade.Rules;

// Núcleo D07 compartilhado pelo ciclo pago e pelo registro arbitrado.
// P07 segue a decisão autoral de neutralização vinculada.
public static class TrwanieRules
{
    public static bool Suppressed(ConditionInstance c) => c.Nature == ConditionNature.BodilyConsequence
        && c.DefinitionId is not ("unconscious" or "stunned" or "grappled" or "immobilized");
    public static Participant Effective(SheetState sheet, Participant p) => sheet.Resources?.Health?.Frozen != true ? p : p with
    {
        Conditions = (p.Conditions ?? []).Where(c => !Suppressed(c)).ToArray(),
        // Mestre reconstrói regiões legítimas destruídas até o fim. Impactos ficam na fila;
        // não destroem a sobreposição nem modificam a anatomia real durante Trwanie.
        Anatomy = (p.Anatomy ?? []).Select(r => !r.Neurological && (r.Severity is 1 or 2 || r.Severity == 3 && sheet.Resources.Health.Trwanie?.MasteryRank == 5)
            && !(sheet.Resources.Health.Injuries ?? []).Any(i => i.Region == r.Id && i.Neurological)
            ? r with { Functional = true, TemporaryReconstruction = r.Severity == 3 } : r).ToArray()
    };

    public static Result<SheetState> Begin(SheetState sheet, string source, decimal time)
    {
        if (sheet.Resources?.Health is not { Frozen: false, Life: LifeState.Alive } h || sheet.CurrentHp is not > 0)
            return Result<SheetState>.Fail("trwanie_entry_unavailable");
        if (!AssetCatalogRules.Text(source) || time < 0) return Result<SheetState>.Fail("invalid_health_command");
        return Result<SheetState>.Success(sheet with
        {
            Resources = sheet.Resources with
            {
                Health = h with
                { Frozen = true, Trwanie = new(sheet.CurrentHp.Value, time, source, [], TrwanieMaximumRules.Sources(sheet)) }
            }
        });
    }

    public static Result<SheetState> Queue(SheetState sheet, DeferredHealthImpact impact)
    {
        if (sheet.Resources?.Health is not { Frozen: true } h || sheet.CurrentHp is not { } hp || hp <= 0 || h.Life != LifeState.Alive)
            return Result<SheetState>.Fail("trwanie_state_requires_arbitration");
        var active = h.Trwanie ?? new(hp, null, "Registro legado Frozen; início não conhecido", []);
        if (active.FrozenHp != hp || !Valid(impact)) return Result<SheetState>.Fail("invalid_deferred_impact");
        if (active.Impacts.Any(i => i.Id == impact.Id) || (h.TrwanieSettlements ?? []).Any(s => s.Impacts.Any(i => i.Id == impact.Id)))
            return Result<SheetState>.Fail("duplicate_deferred_impact");
        _ = checked(active.Impacts.Sum(i => i.Components.Sum(c => c.Amount)) + impact.Components.Sum(c => c.Amount));
        return Result<SheetState>.Success(sheet with
        {
            Resources = sheet.Resources with
            {
                Health = h with
                { Trwanie = active with { Impacts = [.. active.Impacts, impact] } }
            }
        });
    }

    // Ferimento cuja região só foi decidida depois do impacto entrar na fila.
    public static Result<SheetState> AttachAnatomy(SheetState sheet, string impactId, DeferredAnatomy anatomy)
    {
        if (sheet.Resources?.Health is not { Frozen: true, Trwanie: { } active } h || !active.Impacts.Any(i => i.Id == impactId)) return Result<SheetState>.Fail("invalid_deferred_impact");
        var impacts = active.Impacts.Select(i => i.Id == impactId ? i with { Anatomy = [.. i.Anatomy ?? [], anatomy] } : i).ToArray();
        return impacts.All(Valid) ? Result<SheetState>.Success(sheet with { Resources = sheet.Resources with { Health = h with { Trwanie = active with { Impacts = impacts } } } })
            : Result<SheetState>.Fail("invalid_deferred_impact");
    }
    private static bool Valid(DeferredHealthImpact i) => AssetCatalogRules.Text(i.Id, 200) && i.At >= 0 && i.Components is { Length: > 0 }
        && i.Components.All(c => c is not null && AssetCatalogRules.Text(c.Id, 220) && AssetCatalogRules.Text(c.Origin) && c.Amount >= 0
            && Enum.IsDefined(c.Kind) && c.Kind != HealthParcelKind.VitalCost && ((int)c.Restrictions & ~7) == 0
            && (c.Type is null || Enum.IsDefined(c.Type.Value)))
        && i.Components.Select(c => c.Id).Distinct().Count() == i.Components.Length
        && (i.Anatomy ?? []).All(a => a is not null && AssetCatalogRules.Text(a.RegionId, 100) && a.Severity is >= 1 and <= 3 && a.MaximumAtImpact > 0);

    internal static bool ValidState(SheetState sheet, HealthState h) => (h.Trwanie is null || h.Frozen && h.Trwanie.FrozenHp == sheet.CurrentHp
        && h.Trwanie.Impacts.All(Valid) && h.Trwanie.Impacts.Select(i => i.Id).Distinct().Count() == h.Trwanie.Impacts.Length)
        && (h.MaximumNeutralizations ?? []).All(n => n.Amount > 0 && AssetCatalogRules.Text(n.SettlementId, 200) && n.At >= 0);

    public static Result<SheetState> End(SheetState sheet, string id, decimal time)
    {
        var h = sheet.Resources?.Health;
        if (h is not { Frozen: true, Life: LifeState.Alive } || sheet.CurrentHp is not > 0)
            return Result<SheetState>.Fail("trwanie_not_active");
        if (!AssetCatalogRules.Text(id, 200) || time < 0 || !ValidState(sheet, h)) return Result<SheetState>.Fail("invalid_health_command");
        sheet = TrwanieMaximumRules.ReleaseReturned(sheet); h = sheet.Resources!.Health!;
        var active = h.Trwanie ?? new(sheet.CurrentHp!.Value, null, "Registro legado Frozen", []);
        var maximum = SheetRules.HpMaximum(sheet);
        MaximumNeutralization? neutralized = null;
        if (maximum < active.FrozenHp)
        {
            var source = TrwanieMaximumRules.Reduction(sheet, active);
            if (!source.IsSuccess) return Result<SheetState>.Fail(source.Error!);
            neutralized = new(id, time, active.FrozenHp - maximum, source.Value!);
        }
        var priorParcels = h.Parcels ?? [];
        var deficit = Math.Max(0, Math.Max(maximum, active.FrozenHp) - active.FrozenHp);
        var debt = priorParcels.Sum(p => p.Remaining) + h.UnattributedDeficit;
        var ledgerPending = deficit > 0 && debt > deficit;
        var reconciledParcels = deficit == 0 ? priorParcels.Select(p => p with { Remaining = 0 }).ToArray() : priorParcels;
        var unknownDeficit = deficit == 0 ? 0 : h.UnattributedDeficit + Math.Max(0, deficit - debt);
        var total = active.Impacts.Sum(i => i.Components.Sum(c => c.Amount));
        var candidate = sheet with
        {
            Resources = sheet.Resources! with
            {
                Health = h with
                {
                    Frozen = false,
                    Trwanie = null,
                    MaximumNeutralizations = neutralized is null ? h.MaximumNeutralizations : [.. h.MaximumNeutralizations ?? [], neutralized],
                    Parcels = reconciledParcels,
                    UnattributedDeficit = unknownDeficit,
                    LastMaximum = Math.Max(maximum, active.FrozenHp)
                }
            }
        };
        var before = candidate.Resources!.Health!;
        if (total > 0)
        {
            var paid = HealthRules.Damage(candidate, new(HealthAction.Damage, total, Origin: "Liquidação agregada Trwanie"), id, time);
            if (!paid.IsSuccess) return paid;
            candidate = paid.Value!;
            // Uma única perda de HP, repartida em proporção entre as origens (D13/AN05).
            var components = active.Impacts.SelectMany(i => i.Components).ToArray();
            var lost = active.FrozenHp - candidate.CurrentHp!.Value;
            var shares = CombatImpactRules.AllocateEffective(components.Select(c => new DamageComponent(DamageType.Other, c.Amount)).ToArray(), lost, total);
            candidate = VitalJournal.Amend(candidate, id, VitalCause.Damage, f => f with
            { Shares = components.Select((c, i) => VitalJournal.Share(c.Source, shares[i].Amount, c.Amount - shares[i].Amount)).ToArray() });
        }
        var applied = active.FrozenHp - candidate.CurrentHp!.Value;
        var attributionPending = applied != total;
        // Sem inventar rateio entre impactos/overkill da Fase11. Havendo clamp,
        // conservar a perda como déficit reservado e exigir reconciliação do ledger.
        var parcels = attributionPending ? Array.Empty<HealthParcel>() : active.Impacts.SelectMany(i => i.Components.Select(c => new HealthParcel(c.Id,
            c.Kind, c.Origin, c.Amount, c.Amount, c.Restrictions | (c.Kind == HealthParcelKind.Solar ? HealingRestriction.NoRegeneration : 0), i.At,
            new(i.Id, c.Type, c.Direct, c.Source)))).Where(p => p.Applied > 0).ToArray();
        var injuries = (h.Injuries ?? []).ToList();
        foreach (var impact in active.Impacts)
            foreach (var a in impact.Anatomy ?? [])
            {
                var injury = new InjuryRecord(impact.Id + ":injury:" + a.RegionId, a.RegionId, a.Severity == 3 ? "destruída" : a.Severity == 2 ? "incapacitada" : "comprometida");
                injuries.RemoveAll(i => i.Id == injury.Id); injuries.Add(injury);
            }
        var settled = candidate.Resources!.Health! with
        {
            Parcels = [.. before.Parcels ?? [], .. parcels],
            Injuries = injuries.ToArray(),
            UnattributedDeficit = before.UnattributedDeficit + (attributionPending ? applied : 0),
            RequiresArbitration = before.RequiresArbitration || attributionPending || ledgerPending,
            TrwanieSettlements = [.. h.TrwanieSettlements ?? [], new(id, time, active.FrozenHp, total, applied, total - applied,
                SheetRules.HpMaximum(candidate), active.Impacts, attributionPending, priorParcels, h.UnattributedDeficit)]
        };
        return Result<SheetState>.Success(candidate with { Resources = candidate.Resources with { Health = settled } });
    }

    public static Result<CampaignState> Transition(CampaignState state, Guid actor, HealthCommand command, string id)
    {
        if (command.Action is not (HealthAction.BeginTrwanie or HealthAction.EndTrwanie)
            || command != new HealthCommand(command.Action, Origin: command.Origin) || !AssetCatalogRules.Text(command.Origin))
            return Result<CampaignState>.Fail("invalid_health_command");
        var encounter = (state.Encounters ?? []).FirstOrDefault(e => !e.Ended && e.Participants.Any(p => p.Profile.CharacterId == actor));
        if (encounter?.Participants.Any(p => p.Profile.CharacterId == actor && p.Trwanie is not null) == true)
            return Result<CampaignState>.Fail("use_trwanie_combat_command");
        if (state.Timeline?.Decision is not null || state.Timeline?.ActiveRestId is not null || encounter?.Pending is not null || encounter?.DamageReroll is not null
            || encounter?.RoundDue == true || state.Arena?.Instance?.Trajectory is not null)
            return Result<CampaignState>.Fail("trwanie_transition_requires_arbitration");
        var sheet = state.Characters.Single(c => c.Id == actor).Sheet!;
        var next = command.Action == HealthAction.BeginTrwanie ? Begin(sheet, command.Origin, state.Timeline?.Seconds ?? 0) : End(sheet, id, state.Timeline?.Seconds ?? 0);
        if (!next.IsSuccess) return Result<CampaignState>.Fail(next.Error!);
        var candidate = next.Value!;
        var valid = EnergyRules.Validate(candidate);
        if (!valid.IsSuccess) return Result<CampaignState>.Fail(valid.Error!);
        return Result<CampaignState>.Success(Store(state, actor, candidate, command.Action == HealthAction.EndTrwanie));
    }

    internal static CampaignState Store(CampaignState state, Guid actor, SheetState candidate, bool ending)
    {
        var encounters = (state.Encounters ?? []).Select(e => e.Ended && !e.Participants.Any(p => p.Profile.CharacterId == actor && p.Trwanie is not null) ? e : e with
        {
            Recoveries = (e.Recoveries ?? []).Where(r => r.CharacterId != actor || r.Source != "crimson").ToArray(),
            Participants = e.Participants.Select(p => p.Profile.CharacterId == actor && ending ? p with
            {
                Anatomy = (p.Anatomy ?? []).Select(r =>
                {
                    var changes = candidate.Resources!.Health!.TrwanieSettlements!.Last().Impacts.SelectMany(i => i.Anatomy ?? []).Where(a => a.RegionId == r.Id).ToArray();
                    var severity = changes.Select(a => a.Severity).DefaultIfEmpty(0).Max();
                    return severity == 0 ? r : r with { Severity = Math.Max(r.Severity, severity), Functional = r.Functional && severity < 2 };
                }).ToArray()
            } : p).ToArray()
        }).ToArray();
        return state with { Characters = state.Characters.Select(c => c.Id == actor ? c with { Sheet = candidate } : c).ToList(), Encounters = encounters };
    }
}
