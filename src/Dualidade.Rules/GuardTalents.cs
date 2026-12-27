using Dualidade.Domain;

namespace Dualidade.Rules;

// Talentos que mudam a defesa de quem os tem ou de um aliado, e os que seguram uma queda. O número vem da definição.
public static class GuardTalents
{
    internal static bool Allies(Participant a, Participant b) => a.Profile.Team is { } team && team == b.Profile.Team;
    internal static bool Adjacent(CampaignState state, Encounter e, Guid a, Guid b) => StrahlTalentRules.Distance(state, e, a, b, null) <= ItemMechanicsRules.AdjacentMetres;

    // ---- Bloqueio no lugar do aliado

    // O golpe comum contra alguém do mesmo grupo, ao alcance do braço, que ainda não escolheu se defender por conta própria.
    public static bool CanGuard(CampaignState state, Encounter e, Guid actor)
    {
        if (e.Pending is not { Kind: "attack", Plan: { Counter: false, OpportunityPosition: null, Interruption: false, Guardian: null } plan, RacialResponse: null, PrimaryRacial: null } pending || plan.TargetId is not { } ally
            || ally == actor || plan.ActorId == actor || pending.Priority?.PrimaryResponse is { } chosen && (chosen.Defense != DefenseChoice.None || chosen.CyberId is not null)) return false;
        var p = CombatValidation.Participant(state, e, actor); var sheet = CombatValidation.Sheet(state, actor);
        return Allies(p, CombatValidation.Participant(state, e, ally)) && !Allies(p, CombatValidation.Participant(state, e, plan.ActorId)) && CombatMath.Available(sheet, AttributeKind.Constitution)
            && CombatAttackResolution.CanReact(new(state, e, Guid.Empty, null), p) && Adjacent(state, e, actor, ally) && TalentEffects.Has(state, sheet, TalentEffectKind.AllyBlock)
            && CombatValidation.Participant(state, e, plan.ActorId).Profile.Attacks.FirstOrDefault(a => a.Id == plan.AttackId) is { Area: false };
    }
    internal static Result<CampaignState> Guard(CampaignState state, Encounter e, Guid command, Guid actor)
    {
        if (!CanGuard(state, e, actor)) return Result<CampaignState>.Fail("talent_defense_unavailable");
        var s = new CombatSession(state, e, command, null);
        s.SetParticipant(actor, p => p with { ReactionsUsed = checked(p.ReactionsUsed + 1) });
        s.Encounter = s.Encounter with { Pending = e.Pending! with { Plan = e.Pending.Plan with { Guardian = actor } } };
        s.Event("ally_guarded", actor, e.Pending.Plan.TargetId, "Guardião: o Bloqueio de quem está ao lado responde pelo golpe.");
        return ReactionPriorityRules.AfterGuard(s, actor);
    }

    // ---- Passo depois da Esquiva

    public static decimal EvasiveStep(CampaignState state, PendingResolution pending) => pending.Kind == "attack" ? TalentEffects.Value(state, CombatValidation.Sheet(state, pending.ReactorId), TalentEffectKind.EvasiveStep) : 0;
    internal static Result<bool> ValidateStep(CampaignState state, Encounter e, PendingResolution pending, CombatChange c)
    {
        if (c.Destination is not { } to) return Result<bool>.Success(true);
        var p = CombatValidation.Participant(state, e, pending.ReactorId); var metres = EvasiveStep(state, pending);
        if (c.Defense != DefenseChoice.Dodge || metres <= 0 || CombatValidation.Restricted(p, ActionRestriction.Movement)) return Result<bool>.Fail("talent_defense_unavailable");
        var length = CombatMath.Distance(p.Profile.Position, to); if (length <= 0 || length > metres) return Result<bool>.Fail("insufficient_movement");
        if (!ArenaRules.Attached(state, e)) return Result<bool>.Success(true);
        return SpatialService.Segment(PerceptionService.Scene(state, e), state.Arena!.Instance!.Profiles.Single(n => n.CharacterId == pending.ReactorId), p.Profile.Position, to, true) ? Result<bool>.Success(true) : Result<bool>.Fail("spatial_action_unavailable");
    }
    // Escapou do golpe: sai do lugar sem abrir oportunidade para ninguém. Quem caiu no meio da resolução fica onde está.
    internal static void Step(CombatSession s, Guid actor, Position3? to, bool dodged)
    {
        if (to is null || !dodged || !CombatValidation.Living(s.Sheet(actor))) return;
        s.SetParticipant(actor, p => p with { Profile = p.Profile with { Position = to } }); s.Event("evasive_step", actor, message: "Passo evasivo depois da Esquiva.");
    }

    // ---- Ajuda que protege

    internal static Result<bool> ValidateHelp(CampaignState state, Encounter e, CombatChange c)
    {
        var actor = c.ActorId!.Value; if (c.TargetId is not { } ally || ally == actor || !e.Participants.Any(p => p.Profile.CharacterId == ally)) return Result<bool>.Fail("invalid_combat_target");
        return !c.UseTalent || TalentEffects.Has(state, CombatValidation.Sheet(state, actor), TalentEffectKind.GuardingHelp) && Allies(CombatValidation.Participant(e, actor), CombatValidation.Participant(e, ally)) && Adjacent(state, e, actor, ally)
            ? CombatValidation.Cost(e.Turn!, CombatValidation.Participant(state, e, actor), CombatCost.Main) : Result<bool>.Fail("talent_use_unavailable");
    }
    internal static void Protect(CombatSession s, Guid actor, Guid ally) => CombatTalents.Give(s, ally, new(TalentOpeningKind.Shielded, actor, TalentEffects.Value(s.State, s.Sheet(actor), TalentEffectKind.GuardingHelp), UntilTurnOf: actor));
    // Vale para o próximo ataque, acerte ele ou não.
    internal static void Attacked(CombatSession s, Guid target)
    {
        if (CombatTalents.Openings(s.Participant(target)).Any(o => o.Kind == TalentOpeningKind.Shielded)) CombatTalents.Update(s, target, t => t with { Openings = [.. t.Openings!.Where(o => o.Kind != TalentOpeningKind.Shielded)] });
    }

    // ---- Sobrevivência

    // A primeira falha do teste não conta. O 1 natural vale duas: sobra uma.
    internal static int Grace(CombatSession s, Guid actor, int failures)
    {
        if (failures == 0 || TalentEffects.Spend(s, actor, TalentEffectKind.DeathGrace) is null) return failures;
        s.Event("death_failure_ignored", actor, message: "Último fôlego: a primeira falha não contou."); return failures - 1;
    }
    // Fica com 1 HP em vez de cair. Não vale para quem já estava caído nem contra a destruição de uma região vital.
    internal static DamageResolution Endure(CombatSession s, Guid target, DamageResolution damage, bool lethal)
    {
        var sheet = s.Sheet(target); var hp = sheet.CurrentHp ?? 0;
        if (lethal || hp <= 0 || !damage.Components.Any(c => c.Direct) || damage.Final < hp || sheet.Talents.Length == 0 || sheet.Resources?.Health is not { Life: LifeState.Alive, Frozen: false } || TalentEffects.Spend(s, target, TalentEffectKind.Indomitable) is null) return damage;
        s.Event("indomitable", target, message: "Vontade indomável: ficou de pé com 1 HP.");
        return Leave(damage, hp);
    }
    private static DamageResolution Leave(DamageResolution damage, decimal hp) => damage with { Final = hp - 1, Prevented = damage.Prevented + damage.Final - (hp - 1), Components = hp == 1 ? [] : CombatImpactRules.AllocateEffective(damage.Components!, hp - 1, damage.Final) };
    // Munição não letal: o golpe que derrubaria deixa com 1 HP e inconsciente, como em D&D.
    internal static DamageResolution Subdue(CombatSession s, Guid target, DamageResolution damage)
    {
        var sheet = s.Sheet(target); var hp = sheet.CurrentHp ?? 0; if (hp <= 0 || damage.Final < hp || sheet.Resources?.Health is not { Life: LifeState.Alive, Frozen: false }) return damage;
        s.AddCondition(target, new("subdued:" + s.CommandId.ToString("N"), "unconscious", "Munição não letal", Remaining: int.MaxValue, KnownToController: true)); s.AddCondition(target, CombatSession.BuiltIn("prone"));
        s.Event("subdued", target, message: "Incapacitação sem morte: inconsciente com 1 HP."); return Leave(damage, hp);
    }

    // ---- Repetições

    // Só o teste que falhou, uma vez, ficando com o melhor. Quem tem o talento não precisa pedir.
    internal static int Retry(CombatSession s, Guid actor, int natural, bool passed, TalentEffectKind kind, string message)
    {
        if (passed || TalentEffects.Spend(s, actor, kind) is null) return natural;
        var again = s.Dice.Draw(20); s.Event("talent_retry", actor, message: message, details: new(0, s.CommandId, s.Time, "talent_retry", Natural: again)); return Math.Max(natural, again);
    }
    // Técnica inata ou Relíquia: a política de Energy que o ataque paga diz de onde ele vem.
    public static bool Supernatural(CampaignState state, SheetState sheet, CombatAttack attack) => attack is { Strahl: null, EnergyPolicyIds: { Length: > 0 } ids }
        && ((sheet.Resources?.Policies ?? []).Any(p => ids.Contains(p.Id) && p.Category == EnergyCategory.Relic)
            || (state.Assets?.Catalog?.Manifestations ?? []).Any(d => d.Category == ManifestationCategory.Innate && ((d.EnergyPolicyIds ?? []).Intersect(ids).Any()
                || (sheet.Resources?.Policies ?? []).Any(p => ids.Contains(p.Id) && p.ManifestationId == d.Id))));

    // ---- Oportunidade com as duas armas

    // A outra arma de uma mão, ao alcance de quem está saindo.
    internal static CombatAttack? Second(CampaignState state, Encounter e, Guid actor, string? attackId)
    {
        var p = CombatValidation.Participant(e, actor); var first = p.Profile.Attacks.FirstOrDefault(a => a.Id == attackId);
        return first is null || !FollowStrikes.OneHanded(state, first) || !TalentEffects.Ready(state, CombatValidation.Sheet(state, actor), TalentEffectKind.TwinOpportunity) ? null
            : p.Profile.Attacks.FirstOrDefault(a => a.Melee && a.WeaponId is not null && a.WeaponId != first.WeaponId && FollowStrikes.OneHanded(state, a) && CombatValidation.Equipment(state, actor, a.WeaponId, ItemKind.Weapon).IsSuccess);
    }
    public static bool TwinReady(CampaignState state, Encounter e, PendingResolution pending) => (pending.EligibleAttackIds ?? []).Any(id => Second(state, e, pending.ReactorId, id) is not null);
    // Mesma reação, segundo golpe com a fração do talento. Se o primeiro derrubou ou a cena mudou, o uso não sai.
    internal static void Twin(CombatSession s, ActionPlan first, bool declared)
    {
        if (!declared || s.Encounter.RegenerationWindow is not null || s.Encounter.AnatomyProtections is not null || Second(s.State, s.Encounter, first.ActorId, first.AttackId) is not { } other) return;
        var plan = first with { Id = first.Id + ":twin", AttackId = other.Id, StrahlAmplified = false, PaymentApproval = null, Share = TalentEffects.Value(s.State, s.Sheet(first.ActorId), TalentEffectKind.TwinOpportunity) };
        if (!CombatValidation.Attack(s.State, s.Encounter, plan, true).IsSuccess) return;
        TalentEffects.Spend(s, first.ActorId, TalentEffectKind.TwinOpportunity); CombatAttackResolution.Resolve(s, plan, DefenseChoice.None, opportunity: true);
    }
}
