using Dualidade.Domain;

namespace Dualidade.Rules;

// Ataques adicionais dados por talento, sempre depois de um ataque comum no próprio turno e um só por ataque comum.
public static class FollowStrikes
{
    private static WeaponDefinition? Weapon(CampaignState state, string? id) => (state.Assets?.Items ?? []).FirstOrDefault(i => i.Id == id) is { } item
        ? (state.Assets!.Catalog?.Items ?? []).FirstOrDefault(m => m.Id == item.ModelId && m.Version == item.ModelVersion)?.Weapon : null;
    internal static bool OneHanded(CampaignState state, CombatAttack attack) => attack is { TwoHanded: false, Strahl: null, Area: false } && Weapon(state, attack.WeaponId) is { Hands: 1 };
    private static bool Splits(CampaignState state, CombatAttack attack) => (state.Assets?.Items ?? []).FirstOrDefault(i => i.Id == attack.WeaponId) is { } item
        && (state.Assets!.Catalog?.Items ?? []).FirstOrDefault(m => m.Id == item.ModelId && m.Version == item.ModelVersion)?.Mechanics?.Split == true;
    private static string Form(CombatAttack attack) => $"{attack.Type}/{attack.Form}";
    private static CombatAttack? Find(Participant p, string id) => p.Profile.Attacks.FirstOrDefault(a => a.Id == id);

    private static bool Offers(CampaignState state, Encounter e, Guid actor, FollowStrike kind, CombatAttack attack, Guid? target = null)
    {
        if (kind == FollowStrike.BurstFirst) return e.Turn?.CharacterId == actor && attack is { Cost: CombatCost.Main, Strahl: null } && Splits(state, attack);
        if (e.Turn is not { LastStrike: { } last } turn || turn.CharacterId != actor || attack.Cost != CombatCost.Main) return false;
        if (kind == FollowStrike.BurstSecond) return last.Burst && attack.Id == last.AttackId && target != last.Target;
        // Varrer todos e a segunda metade de um ataque dividido são continuação de outro ataque adicional.
        if (last.Followed != (kind is FollowStrike.SweepAll or FollowStrike.SplitSecond) || target is { } chosen && ((last.Struck ?? []).Contains(chosen) || Sweeps(kind) && chosen == last.Target)) return false;
        var sheet = CombatValidation.Sheet(state, actor); var p = CombatValidation.Participant(e, actor);
        return kind switch
        {
            FollowStrike.SecondWeapon or FollowStrike.SecondWeaponFree or FollowStrike.SplitFirst => last.WeaponId is not null && attack.WeaponId is not null && attack.WeaponId != last.WeaponId && OneHanded(state, attack)
                && Find(p, last.AttackId) is { } first && OneHanded(state, first) && CombatValidation.Equipment(state, actor, attack.WeaponId, ItemKind.Weapon).IsSuccess
                && TalentEffects.Has(state, sheet, TalentEffectKind.OffhandShare) && (kind != FollowStrike.SecondWeaponFree || TalentEffects.Ready(state, sheet, TalentEffectKind.OffhandFree)) && (kind != FollowStrike.SplitFirst || TalentEffects.Has(state, sheet, TalentEffectKind.SplitStrike)),
            FollowStrike.SplitSecond => last.Splitting && attack.Id == last.AttackId,
            FollowStrike.Sweep => last.Heavy != HeavyStrike.None && attack.Id == last.AttackId && TalentEffects.Has(state, sheet, TalentEffectKind.Sweep),
            FollowStrike.SweepAll => last.Heavy != HeavyStrike.None && last.Struck is not null && attack.Id == last.AttackId && (last.Sweeping || TalentEffects.Ready(state, sheet, TalentEffectKind.SweepAll)),
            FollowStrike.SecondAttempt => last is { Hit: false, Unresolved: false } && attack.WeaponId == last.WeaponId && CombatTalents.Dueling(state, p.Profile, attack) && TalentEffects.Ready(state, sheet, TalentEffectKind.SecondAttempt),
            FollowStrike.Combo => last is { Hit: true, Sequence: true } && ItemMechanicsRules.Unarmed(attack) && TalentEffects.Ready(state, sheet, TalentEffectKind.ComboStrike),
            _ => false
        };
    }
    internal static Result<bool> Validate(CampaignState state, Encounter e, ActionPlan plan, CombatAttack attack) => plan.Follow == FollowStrike.None
        || Enum.IsDefined(plan.Follow) && !plan.UsePerk && Offers(state, e, plan.ActorId, plan.Follow, attack, plan.TargetId)
            // A varredura é o mesmo Golpe Pesado; os outros adicionais podem ser declarados pesados ou não.
            && (!Sweeps(plan.Follow) || plan.Heavy == e.Turn!.LastStrike!.Heavy) ? Result<bool>.Success(true) : Result<bool>.Fail("follow_strike_unavailable");
    private static bool Sweeps(FollowStrike follow) => follow is FollowStrike.Sweep or FollowStrike.SweepAll;
    public static FollowOption[] Options(CampaignState state, Encounter e, Guid actor)
    {
        if (e is not { Started: true, Ended: false, Pending: null, Turn: not null }) return [];
        var p = CombatValidation.Participant(e, actor); var bonus = e.Turn!.BonusAvailable || e.Turn.ExtraBonus > 0;
        return Enum.GetValues<FollowStrike>().Where(k => k != FollowStrike.None && (k == FollowStrike.BurstFirst ? e.Turn.MainAvailable : bonus || Cost(k, null) == CombatCost.Free))
            .Select(k => new FollowOption(k, p.Profile.Attacks.Where(a => Offers(state, e, actor, k, a)).Select(a => a.Id).ToArray(), Sweeps(k) ? e.Turn.LastStrike?.Heavy ?? HeavyStrike.None : HeavyStrike.None)).Where(o => o.AttackIds.Length > 0).ToArray();
    }

    // Em Postura, com duas armas de uma mão em uso.
    internal static decimal DualGuard(CombatSession s, Participant p) => (p.Conditions ?? []).Any(c => c.DefinitionId == "stance")
        && TalentEffects.Value(s.State, s.Sheet(p.Profile.CharacterId), TalentEffectKind.DualGuard) is > 0 and var guard
        && p.Profile.Attacks.Where(a => OneHanded(s.State, a) && a.Melee && CombatValidation.Equipment(s.State, p.Profile.CharacterId, a.WeaponId, ItemKind.Weapon).IsSuccess).Select(a => a.WeaponId).Distinct().Count() >= 2 ? guard : 0;

    public static CombatCost? Cost(FollowStrike follow, CombatCost? common) => follow switch { FollowStrike.None or FollowStrike.BurstFirst => common, FollowStrike.BurstSecond or FollowStrike.SecondWeaponFree or FollowStrike.Sweep or FollowStrike.SweepAll or FollowStrike.SplitSecond => CombatCost.Free, _ => CombatCost.Bonus };
    internal static bool Pay(CombatSession s, ActionPlan plan)
    {
        if (plan.Follow is FollowStrike.None or FollowStrike.BurstFirst) return false;
        if (plan.Follow == FollowStrike.BurstSecond) { s.Encounter = s.Encounter with { Turn = s.Encounter.Turn! with { LastStrike = s.Encounter.Turn.LastStrike! with { Burst = false, Followed = true } } }; return true; }
        s.Spend(Cost(plan.Follow, null)!.Value); var last = s.Encounter.Turn!.LastStrike!; decimal? share = null;
        if (plan.Follow switch { FollowStrike.SecondWeaponFree => TalentEffectKind.OffhandFree, FollowStrike.SecondAttempt => TalentEffectKind.SecondAttempt, FollowStrike.Combo => TalentEffectKind.ComboStrike, FollowStrike.SweepAll when !last.Sweeping => TalentEffectKind.SweepAll, _ => (TalentEffectKind?)null } is { } spent)
            share = TalentEffects.Spend(s, plan.ActorId, spent)?.Value;
        // Pagou, gastou: a abertura e o alvo saem daqui, e não do desfecho. Evitado também conta.
        s.Encounter = s.Encounter with
        {
            Turn = s.Encounter.Turn! with
            {
                LastStrike = last with
                {
                    Followed = true,
                    Struck = Sweeps(plan.Follow) || plan.Follow is FollowStrike.SplitFirst or FollowStrike.SplitSecond ? [.. last.Struck ?? (Sweeps(plan.Follow) ? [last.Target] : []), plan.TargetId!.Value] : last.Struck,
                    Sweeping = last.Sweeping || plan.Follow == FollowStrike.SweepAll,
                    Splitting = plan.Follow == FollowStrike.SplitFirst,
                    AttackId = plan.AttackId!,
                    Share = share
                }
            }
        };
        return true;
    }
    internal static (decimal Accuracy, int Dice, decimal Share) Before(CombatSession s, ActionPlan plan, CombatAttack attack)
    {
        if (plan.Follow is FollowStrike.BurstFirst or FollowStrike.BurstSecond) return (0, 0, .5m);
        if (plan.Follow == FollowStrike.None || s.Encounter.Turn?.LastStrike is not { } last) return (0, 0, 1);
        var sheet = s.Sheet(plan.ActorId); decimal Value(TalentEffectKind kind) => TalentEffects.Value(s.State, sheet, kind);
        if (plan.Follow == FollowStrike.SecondAttempt) return (0, 0, 1);
        if (plan.Follow == FollowStrike.Combo) return (0, 0, last.Share ?? 1);
        if (Sweeps(plan.Follow)) return (0, 0, Value(TalentEffectKind.Sweep));
        var same = last.Target == plan.TargetId; var share = Value(plan.Follow is FollowStrike.SplitFirst or FollowStrike.SplitSecond ? TalentEffectKind.SplitStrike : TalentEffectKind.OffhandShare);
        return (Value(!same ? TalentEffectKind.OffhandOtherTarget : last.Hit ? TalentEffectKind.OffhandSameTarget : TalentEffectKind.OffhandAfterMiss) * (same && last.Unresolved ? 0 : 1),
            same && last.Hit && last.Form != Form(attack) ? (int)Value(TalentEffectKind.OffhandContrast) : 0, share);
    }
    // Um ataque comum pago toma o lugar do anterior antes de se saber se acertou. Sem isso, o evitado deixaria viva a abertura do golpe de antes.
    internal static void Commit(CombatSession s, ActionPlan plan, CombatAttack attack)
    {
        if (plan.Follow == FollowStrike.BurstFirst) { s.Encounter = s.Encounter with { Turn = s.Encounter.Turn! with { LastStrike = new(attack.Id, attack.WeaponId, plan.TargetId!.Value, false, Form(attack), Followed: true, Burst: true) } }; return; }
        if (s.Encounter.Turn is { } turn && Remembers(s, plan, attack)) s.Encounter = s.Encounter with { Turn = turn with { LastStrike = new(attack.Id, attack.WeaponId, plan.TargetId!.Value, false, Form(attack), Heavy: plan.Heavy, Unresolved: true) } };
    }
    private static bool Remembers(CombatSession s, ActionPlan plan, CombatAttack attack) => plan is { Follow: FollowStrike.None, UsePerk: false } && attack.Cost == CombatCost.Main && s.Sheet(plan.ActorId) is { Talents.Length: > 0 } sheet
        && TalentEffects.All(s.State, sheet).Any(x => x.Effect.Kind is TalentEffectKind.OffhandShare or TalentEffectKind.SecondAttempt or TalentEffectKind.ComboStrike or TalentEffectKind.Sweep or TalentEffectKind.TargetDance);
    internal static void After(CombatSession s, ActionPlan plan, CombatAttack attack, bool hit, bool sequence, bool opportunity)
    {
        if (s.Encounter.Turn is not { } turn || turn.CharacterId != plan.ActorId || plan.Counter || opportunity) return;
        var sheet = s.Sheet(plan.ActorId); if (sheet.Talents.Length == 0) return;
        if (plan.Follow != FollowStrike.None)
        {
            var last = turn.LastStrike!;
            if (plan.Follow is FollowStrike.SecondWeapon or FollowStrike.SecondWeaponFree or FollowStrike.SplitFirst or FollowStrike.SplitSecond && hit && last.Hit && last.Target == plan.TargetId && TalentEffects.Value(s.State, sheet, TalentEffectKind.OffhandCross) is > 0 and var opened)
                CombatTalents.Cross(s, plan.TargetId!.Value, plan.ActorId, opened);
        }
        else if (Remembers(s, plan, attack))
            s.Encounter = s.Encounter with { Turn = turn with { LastStrike = new(attack.Id, attack.WeaponId, plan.TargetId!.Value, hit, Form(attack), sequence, Heavy: plan.Heavy) } };
    }
}
