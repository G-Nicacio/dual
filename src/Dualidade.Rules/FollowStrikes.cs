using Dualidade.Domain;

namespace Dualidade.Rules;

// Ataques adicionais dados por talento, sempre depois de um ataque comum no próprio turno e um só por ataque comum.
public static class FollowStrikes
{
    private static WeaponDefinition? Weapon(CampaignState state, string? id) => (state.Assets?.Items ?? []).FirstOrDefault(i => i.Id == id) is { } item
        ? (state.Assets!.Catalog?.Items ?? []).FirstOrDefault(m => m.Id == item.ModelId && m.Version == item.ModelVersion)?.Weapon : null;
    private static bool OneHanded(CampaignState state, CombatAttack attack) => attack is { TwoHanded: false, Strahl: null, Area: false } && Weapon(state, attack.WeaponId) is { Hands: 1 };
    private static string Form(CombatAttack attack) => $"{attack.Type}/{attack.Form}";
    private static CombatAttack? Find(Participant p, string id) => p.Profile.Attacks.FirstOrDefault(a => a.Id == id);

    private static bool Offers(CampaignState state, Encounter e, Guid actor, FollowStrike kind, CombatAttack attack)
    {
        if (e.Turn is not { LastStrike: { Followed: false } last } turn || turn.CharacterId != actor || attack.Cost != CombatCost.Main) return false;
        var sheet = CombatValidation.Sheet(state, actor); var p = CombatValidation.Participant(e, actor);
        return kind switch
        {
            FollowStrike.SecondWeapon or FollowStrike.SecondWeaponFree => last.WeaponId is not null && attack.WeaponId is not null && attack.WeaponId != last.WeaponId && OneHanded(state, attack)
                && Find(p, last.AttackId) is { } first && OneHanded(state, first) && CombatValidation.Equipment(state, actor, attack.WeaponId, ItemKind.Weapon).IsSuccess
                && TalentEffects.Has(state, sheet, TalentEffectKind.OffhandShare) && (kind == FollowStrike.SecondWeapon || TalentEffects.Ready(state, sheet, TalentEffectKind.OffhandFree)),
            FollowStrike.SecondAttempt => !last.Hit && attack.WeaponId == last.WeaponId && CombatTalents.Dueling(state, p.Profile, attack) && TalentEffects.Ready(state, sheet, TalentEffectKind.SecondAttempt),
            FollowStrike.Combo => last is { Hit: true, Sequence: true } && ItemMechanicsRules.Unarmed(attack) && TalentEffects.Ready(state, sheet, TalentEffectKind.ComboStrike),
            _ => false
        };
    }
    internal static Result<bool> Validate(CampaignState state, Encounter e, ActionPlan plan, CombatAttack attack) => plan.Follow == FollowStrike.None
        || Enum.IsDefined(plan.Follow) && !plan.UsePerk && Offers(state, e, plan.ActorId, plan.Follow, attack) ? Result<bool>.Success(true) : Result<bool>.Fail("follow_strike_unavailable");
    public static FollowOption[] Options(CampaignState state, Encounter e, Guid actor)
    {
        if (e is not { Started: true, Ended: false, Pending: null, Turn.LastStrike: { Followed: false } }) return [];
        var p = CombatValidation.Participant(e, actor); var bonus = e.Turn!.BonusAvailable || e.Turn.ExtraBonus > 0;
        return Enum.GetValues<FollowStrike>().Where(k => k != FollowStrike.None && (bonus || k == FollowStrike.SecondWeaponFree))
            .Select(k => new FollowOption(k, p.Profile.Attacks.Where(a => Offers(state, e, actor, k, a)).Select(a => a.Id).ToArray())).Where(o => o.AttackIds.Length > 0).ToArray();
    }

    // Em Postura, com duas armas de uma mão em uso.
    internal static decimal DualGuard(CombatSession s, Participant p) => (p.Conditions ?? []).Any(c => c.DefinitionId == "stance")
        && TalentEffects.Value(s.State, s.Sheet(p.Profile.CharacterId), TalentEffectKind.DualGuard) is > 0 and var guard
        && p.Profile.Attacks.Where(a => OneHanded(s.State, a) && a.Melee && CombatValidation.Equipment(s.State, p.Profile.CharacterId, a.WeaponId, ItemKind.Weapon).IsSuccess).Select(a => a.WeaponId).Distinct().Count() >= 2 ? guard : 0;

    public static CombatCost? Cost(FollowStrike follow, CombatCost? common) => follow switch { FollowStrike.None => common, FollowStrike.SecondWeaponFree => CombatCost.Free, _ => CombatCost.Bonus };
    internal static bool Pay(CombatSession s, ActionPlan plan)
    {
        if (plan.Follow == FollowStrike.None) return false;
        if (plan.Follow != FollowStrike.SecondWeaponFree) s.Spend(CombatCost.Bonus);
        if (plan.Follow switch { FollowStrike.SecondWeaponFree => TalentEffectKind.OffhandFree, FollowStrike.SecondAttempt => TalentEffectKind.SecondAttempt, FollowStrike.Combo => TalentEffectKind.ComboStrike, _ => (TalentEffectKind?)null } is { } spent)
            TalentEffects.Spend(s, plan.ActorId, spent);
        return true;
    }
    internal static (decimal Accuracy, int Dice, decimal Share) Before(CombatSession s, ActionPlan plan, CombatAttack attack)
    {
        if (plan.Follow == FollowStrike.None || s.Encounter.Turn?.LastStrike is not { } last) return (0, 0, 1);
        var sheet = s.Sheet(plan.ActorId); decimal Value(TalentEffectKind kind) => TalentEffects.Value(s.State, sheet, kind);
        if (plan.Follow == FollowStrike.SecondAttempt) return (0, 0, 1);
        if (plan.Follow == FollowStrike.Combo) return (0, 0, Value(TalentEffectKind.ComboStrike));
        var same = last.Target == plan.TargetId;
        return (Value(!same ? TalentEffectKind.OffhandOtherTarget : last.Hit ? TalentEffectKind.OffhandSameTarget : TalentEffectKind.OffhandAfterMiss),
            same && last.Hit && last.Form != Form(attack) ? (int)Value(TalentEffectKind.OffhandContrast) : 0, Value(TalentEffectKind.OffhandShare));
    }
    internal static void After(CombatSession s, ActionPlan plan, CombatAttack attack, bool hit, bool sequence, bool opportunity)
    {
        if (s.Encounter.Turn is not { } turn || turn.CharacterId != plan.ActorId || plan.Counter || opportunity) return;
        var sheet = s.Sheet(plan.ActorId); if (sheet.Talents.Length == 0) return;
        if (plan.Follow != FollowStrike.None)
        {
            var last = turn.LastStrike!; s.Encounter = s.Encounter with { Turn = turn with { LastStrike = last with { Followed = true } } };
            if (plan.Follow is FollowStrike.SecondWeapon or FollowStrike.SecondWeaponFree && hit && last.Hit && last.Target == plan.TargetId && TalentEffects.Value(s.State, sheet, TalentEffectKind.OffhandCross) is > 0 and var opened)
                CombatTalents.Cross(s, plan.TargetId!.Value, plan.ActorId, opened);
        }
        else if (attack.Cost == CombatCost.Main && !plan.UsePerk && TalentEffects.All(s.State, sheet).Any(x => x.Effect.Kind is TalentEffectKind.OffhandShare or TalentEffectKind.SecondAttempt or TalentEffectKind.ComboStrike))
            s.Encounter = s.Encounter with { Turn = turn with { LastStrike = new(attack.Id, attack.WeaponId, plan.TargetId!.Value, hit, Form(attack), sequence) } };
    }
}
