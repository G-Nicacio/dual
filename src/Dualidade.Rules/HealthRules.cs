using Dualidade.Domain;

namespace Dualidade.Rules;

public static class HealthRules
{
    public static HealthState Initialize(SheetState sheet) => new(sheet.CurrentHp is null ? LifeState.Unrecorded : sheet.CurrentHp == 0 ? LifeState.Dying : LifeState.Alive,
        SheetRules.HpMaximum(sheet), sheet.CurrentHp is { } hp ? Math.Max(0, SheetRules.HpMaximum(sheet) - hp) : 0, Parcels: [], Injuries: []);
    public static Result<bool> Validate(SheetState sheet)
    {
        var health = sheet.Resources!.Health!;
        if (!Enum.IsDefined(health.Life) || !TrwanieRules.ValidState(sheet, health) || health.UnattributedDeficit < 0 || health.DeathFailures < 0
            || health.Life == LifeState.Alive && sheet.CurrentHp is not > 0 || health.Life is LifeState.Dying or LifeState.Dead && sheet.CurrentHp != 0 && !health.Frozen
            || (health.Parcels ?? []).Any(p => p is null || string.IsNullOrWhiteSpace(p.Id) || p.Applied < 0 || p.Remaining < 0 || p.Remaining > p.Applied || !Enum.IsDefined(p.Kind) || p.Recovery is { } ro && !Enum.IsDefined(ro) || ((int)p.Restrictions & ~7) != 0)
            || (health.Injuries ?? []).Any(i => i.Regeneration is { } r && (!Enum.IsDefined(r.Kind) || !Enum.IsDefined(r.Origin)))
            || (health.Parcels ?? []).Select(p => p.Id).Distinct().Count() != (health.Parcels ?? []).Length) return Result<bool>.Fail("invalid_health_state");
        return Result<bool>.Success(true);
    }
    public static Result<SheetState> ReconcileMaximum(SheetState before, SheetState after, bool temporary)
    {
        var health = after.Resources!.Health!; var maximum = SheetRules.HpMaximum(after);
        if (!TrwanieMaximumRules.PermittedChange(before, after)) return Result<SheetState>.Fail("trwanie_new_maximum_interaction_requires_arbitration");
        health = health with
        {
            MaximumNeutralizations = health.MaximumNeutralizations?.Select(n => !n.Released && !(health.Frozen && n.Source.Automatic is not null) && TrwanieMaximumRules.Active(before, n.Source)
            && !TrwanieMaximumRules.Active(after, n.Source) ? n with { Released = true } : n).ToArray()
        };
        if (health.Frozen) return Result<SheetState>.Success(after with { Resources = after.Resources with { Health = health with { LastMaximum = maximum } } });
        var oldMaximum = before.Resources?.Health?.LastMaximum ?? SheetRules.HpMaximum(before);
        decimal? hp = after.CurrentHp;
        var links = TrwanieMaximumRules.Links(before);
        if (hp is > 0) hp = temporary ? Math.Max(0, Math.Min(maximum, hp.Value + maximum - oldMaximum - TrwanieMaximumRules.Held(after, links) + TrwanieMaximumRules.Held(before, links))) : Math.Min(hp.Value, maximum);
        if (health.Life is LifeState.Dead or LifeState.Dying) hp = 0;
        var changed = oldMaximum != maximum;
        var debt = (health.Parcels ?? []).Sum(p => p.Remaining) + health.UnattributedDeficit;
        // Remover a origem de P07 pode reabrir déficit anterior ao congelamento.
        // Reservá-lo sem escolher cura/origem ou ressuscitar parcelas já consumidas.
        var released = (before.Resources?.Health?.MaximumNeutralizations ?? []).Any(n => !n.Released
            && (health.MaximumNeutralizations ?? []).Any(a => a.SettlementId == n.SettlementId && a.Released));
        if (released && hp is { } currentHp && maximum - currentHp > debt)
            health = health with { UnattributedDeficit = health.UnattributedDeficit + maximum - currentHp - debt };
        // O déficit que a neutralização tinha absorvido reabre ou fecha junto com o máximo, sem mexer nas parcelas de dano.
        else if (temporary && links.Length > 0 && hp is > 0 and var held)
        {
            var parcels = (health.Parcels ?? []).Sum(p => p.Remaining);
            health = health with { UnattributedDeficit = Math.Max(0, maximum - held - parcels) }; debt = parcels + health.UnattributedDeficit;
        }
        var needsDecision = health.RequiresArbitration || changed && hp is { } known && (debt > maximum - known || before.CurrentHp == 0 && maximum > oldMaximum);
        health = health with { LastMaximum = maximum, Life = health.Life == LifeState.Alive && hp == 0 ? LifeState.Dying : health.Life, RequiresArbitration = needsDecision };
        var settled = after with { CurrentHp = hp, Resources = after.Resources with { Health = health } };
        // Anexa a mudança de máximo separada do que o próprio comando já fez ao HP.
        return Result<SheetState>.Success(VitalJournal.Add(settled, new("maximum", VitalCause.Maximum, (after.CurrentHp ?? 0) - (hp ?? 0), health.Life,
            Detail: TrwanieMaximumRules.Changed(before, after))));
    }
    public static Result<SheetState> Damage(SheetState sheet, HealthCommand command, string id, decimal time)
    {
        var state = sheet.Resources!; var health = state.Health!;
        if (sheet.CurrentHp is null || health.Life == LifeState.Unrecorded) return Result<SheetState>.Fail("health_not_recorded");
        if (command.Amount <= 0 || string.IsNullOrWhiteSpace(command.Origin) || command.Origin.Length > 1000 || !Enum.IsDefined(command.Kind) || ((int)command.Restrictions & ~7) != 0) return Result<SheetState>.Fail("invalid_health_command");
        if (health.Life == LifeState.Dead) return Result<SheetState>.Fail("dead_no_revival");
        if (health.Frozen) return TrwanieRules.Queue(sheet, new(id, time, [new(id, command.Kind, command.Origin, command.Amount, command.Restrictions)], command.Critical));
        var applied = Math.Min(sheet.CurrentHp.Value, command.Amount); var hp = sheet.CurrentHp.Value - applied;
        var restrictions = command.Restrictions | (command.Kind == HealthParcelKind.Solar ? HealingRestriction.NoRegeneration : HealingRestriction.None);
        var parcels = applied > 0 ? new[] { new HealthParcel(id, command.Kind, command.Origin, applied, applied, restrictions, time, Recovery: command.Recovery) } : [];
        health = health with
        {
            Life = hp == 0 ? LifeState.Dying : health.Life,
            Parcels = [.. health.Parcels ?? [], .. parcels],
            DeathFailures = checked(health.DeathFailures + (health.Life == LifeState.Dying && command.Kind != HealthParcelKind.VitalCost ? command.Critical ? 2 : 1 : 0))
        };
        return Result<SheetState>.Success(VitalJournal.Add(sheet with { CurrentHp = hp, Resources = state with { Health = health } },
            new(id, command.Kind == HealthParcelKind.VitalCost ? VitalCause.VitalCost : VitalCause.Damage, applied, health.Life, [new(null, applied, command.Amount - applied)])));
    }
    // No mesmo instante vale a ordem em que os danos foram registrados; o identificador é aleatório e não diz quem veio antes.
    private static string[] OldestFirst(HealthState health) => (health.Parcels ?? [])
        .Where(p => p.Remaining > 0 && (p.Restrictions & (HealingRestriction.MasterDecision | HealingRestriction.NoCure)) == 0)
        .OrderBy(p => p.GameTime).Select(p => p.Id).ToArray();
    private static (HealthParcel[] Parcels, decimal Healed) Allocate(HealthState health, string[] order, decimal budget)
    {
        var parcels = (health.Parcels ?? []).ToArray(); var remaining = budget;
        foreach (var id in order)
        {
            var index = Array.FindIndex(parcels, p => p.Id == id);
            var amount = Math.Min(remaining, parcels[index].Remaining);
            parcels[index] = parcels[index] with { Remaining = parcels[index].Remaining - amount };
            remaining -= amount;
        }
        return (parcels, budget - remaining);
    }
    public static Result<SheetState> Apply(SheetState sheet, HealthCommand command, string id, decimal time)
    {
        var state = sheet.Resources!; var health = state.Health!; VitalFact? fact = null;
        if (!Enum.IsDefined(command.Action) || command.Recovery is { } recoveryOrigin && !Enum.IsDefined(recoveryOrigin)) return Result<SheetState>.Fail("invalid_health_command");
        if (command.Action == HealthAction.Damage)
        {
            var hurt = Damage(sheet, command, id, time);
            return !hurt.IsSuccess || command.Kind == HealthParcelKind.VitalCost ? hurt : ResurgenceIntegrityRules.Settle(sheet, hurt.Value!,
                health.Frozen ? command.Amount : (sheet.CurrentHp ?? 0) - (hurt.Value!.CurrentHp ?? 0), time);
        }
        if (health.Frozen && command.Action == HealthAction.Heal)
            return command.Amount > 0 && Enum.IsDefined(command.Method) && (command.ParcelIds is null || command.ParcelIds.Distinct().Count() == command.ParcelIds.Length)
                ? Result<SheetState>.Success(sheet) : Result<SheetState>.Fail("invalid_health_command");
        if (health.Frozen && command.Action != HealthAction.RecordInjury) return Result<SheetState>.Fail("trwanie_health_operation_requires_arbitration");
        switch (command.Action)
        {
            case HealthAction.Initialize:
                if (health.Life != LifeState.Unrecorded || command.InitialHp is null || command.InitialHp < 0 || command.InitialHp > SheetRules.HpMaximum(sheet)) return Result<SheetState>.Fail("invalid_health_command");
                sheet = sheet with { CurrentHp = command.InitialHp }; health = Initialize(sheet); break;
            case HealthAction.MarkDead:
                fact = new(id, VitalCause.Adjustment, sheet.CurrentHp ?? 0, LifeState.Dead);
                sheet = sheet with { CurrentHp = 0 }; health = health with { Life = LifeState.Dead }; break;
            case HealthAction.RecordInjury:
                if (command.Injury is not { } injury || string.IsNullOrWhiteSpace(injury.Id) || string.IsNullOrWhiteSpace(injury.Region) || string.IsNullOrWhiteSpace(injury.Condition) || injury.Regeneration is { } regen && (!Enum.IsDefined(regen.Kind) || !Enum.IsDefined(regen.Origin) || regen.Reconstructed)) return Result<SheetState>.Fail("invalid_health_command");
                health = health with { Injuries = [.. (health.Injuries ?? []).Where(i => i.Id != injury.Id), injury] }; break;
            case HealthAction.ClassifyRegeneration:
                if (command.Recovery is not { } recovery || !Enum.IsDefined(recovery) || command.ParcelIds is not { Length: > 0 }
                    || command.ParcelIds.Any(id => !(health.Parcels ?? []).Any(p => p.Id == id)) || string.IsNullOrWhiteSpace(command.Origin))
                    return Result<SheetState>.Fail("invalid_health_command");
                health = health with { Parcels = (health.Parcels ?? []).Select(p => command.ParcelIds.Contains(p.Id) ? p with { Recovery = recovery } : p).ToArray() }; break;
            case HealthAction.RegisterPriorWound:
                if (command.Amount <= 0 || command.Amount > health.UnattributedDeficit || string.IsNullOrWhiteSpace(command.Origin) || !Enum.IsDefined(command.Kind) || ((int)command.Restrictions & ~7) != 0) return Result<SheetState>.Fail("invalid_health_command");
                health = health with
                {
                    UnattributedDeficit = health.UnattributedDeficit - command.Amount,
                    Parcels = [.. health.Parcels ?? [], new(id, command.Kind, command.Origin, command.Amount, command.Amount,
                        command.Restrictions | (command.Kind == HealthParcelKind.Solar ? HealingRestriction.NoRegeneration : 0), time)]
                }; break;
            case HealthAction.ReconcileLedger:
                if (command.ParcelIds is null || command.Allocations is null || command.ParcelIds.Length != command.Allocations.Length
                    || command.ParcelIds.Distinct().Count() != command.ParcelIds.Length || command.UnattributedDeficit is null || command.UnattributedDeficit < 0 || command.UnattributedDeficit > health.UnattributedDeficit)
                    return Result<SheetState>.Fail("invalid_health_command");
                var ledger = (health.Parcels ?? []).ToArray();
                for (var i = 0; i < command.ParcelIds.Length; i++)
                {
                    var index = Array.FindIndex(ledger, p => p.Id == command.ParcelIds[i]);
                    if (index < 0 || command.Allocations[i] < 0 || command.Allocations[i] > ledger[index].Remaining) return Result<SheetState>.Fail("invalid_health_command");
                    ledger[index] = ledger[index] with { Remaining = command.Allocations[i] };
                }
                if (sheet.CurrentHp is null || ledger.Sum(p => p.Remaining) + command.UnattributedDeficit > SheetRules.HpMaximum(sheet) - sheet.CurrentHp) return Result<SheetState>.Fail("ledger_policy_pending");
                health = health with { Parcels = ledger, UnattributedDeficit = command.UnattributedDeficit.Value, RequiresArbitration = false }; break;
            case HealthAction.Heal:
                if (health.Life == LifeState.Dead) return Result<SheetState>.Fail("dead_no_revival");
                if (health.RequiresArbitration) return Result<SheetState>.Fail("ledger_policy_pending");
                // Cura comum: da ferida mais antiga para a mais nova, pulando o que ela não alcança. Escolha explícita não fura essa ordem.
                var oldest = command is { Method: HealingMethod.Cure, OwnAllocation: false } ? OldestFirst(health) : null;
                var order = oldest is not null && command.ParcelIds is not { Length: > 0 } ? oldest : command.ParcelIds;
                // HP que falta sem ferida registrada: o mestre atribui a origem antes, porque só ela diz o que pode curar.
                if (sheet.CurrentHp is not null && command.Amount > 0 && oldest is { Length: 0 } && command.ParcelIds is not { Length: > 0 } && health.UnattributedDeficit > 0)
                    return Result<SheetState>.Fail("healing_deficit_without_origin");
                if (sheet.CurrentHp is null || command.Amount <= 0 || !Enum.IsDefined(command.Method) || order is not { Length: > 0 } || order.Distinct().Count() != order.Length)
                    return Result<SheetState>.Fail("healing_allocation_required");
                var budget = Math.Min(Numbers.Floor(command.Amount), SheetRules.HpMaximum(sheet) - sheet.CurrentHp.Value);
                foreach (var selected in order)
                {
                    var index = Array.FindIndex(health.Parcels ?? [], p => p.Id == selected); if (index < 0) return Result<SheetState>.Fail("healing_allocation_required");
                    var restriction = health.Parcels![index].Restrictions;
                    if ((restriction & HealingRestriction.MasterDecision) != 0 || command.Method == HealingMethod.Regeneration && (restriction & HealingRestriction.NoRegeneration) != 0
                        || command.Method == HealingMethod.Cure && (restriction & HealingRestriction.NoCure) != 0) return Result<SheetState>.Fail("healing_restricted");
                }
                var (entries, healed) = Allocate(health, order, budget);
                // A lista só passa quando dá exatamente o mesmo resultado da ordem de chegada.
                if (oldest is not null && !entries.SequenceEqual(Allocate(health, oldest, budget).Parcels)) return Result<SheetState>.Fail("healing_oldest_first_required");
                sheet = sheet with { CurrentHp = sheet.CurrentHp + healed };
                health = health with { Parcels = entries, Life = healed > 0 ? LifeState.Alive : health.Life, DeathFailures = healed > 0 ? 0 : health.DeathFailures };
                fact = new(id, VitalCause.Healing, -healed, health.Life, Self: command.Method == HealingMethod.Regeneration); break;
            default: return Result<SheetState>.Fail("invalid_health_command");
        }
        sheet = sheet with { Resources = state with { Health = health } };
        return Result<SheetState>.Success(fact is null ? sheet : VitalJournal.Add(sheet, fact));
    }
}
