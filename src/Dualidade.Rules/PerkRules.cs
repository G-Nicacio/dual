using Dualidade.Domain;

namespace Dualidade.Rules;

// O que os perks do equipamento mudam num golpe. Neutro quando ninguém tem perk.
public sealed record PerkStrikeBonus(decimal Accuracy = 0, int Margin = 0, decimal AimedFactor = 1, decimal Pierce = 0);

// Perks de equipamento que o combate resolve sozinho. O gatilho fica aqui; o número vem do catálogo.
// Um perk cujo gatilho o sistema não enxerga não é imitado: ele aparece na peça e o mestre aplica.
public static class PerkRules
{
    // O mestre marca no alvo que ele está flanqueado, como já faz com as costas. Sem origem, vale para todos.
    public const string Flanked = "flanked";
    public const int MaximumStrikes = 200;
    private sealed record Worn(string ItemId, ItemKind Kind, PerkDefinition Perk)
    {
        public PerkRule Rule => Perk.Rule!;
    }

    public static bool ValidDefinition(PerkDefinition p) => AssetCatalogRules.Text(p.Id, 100) && AssetCatalogRules.Text(p.Version, 100) && AssetCatalogRules.Text(p.Name, 100)
        && p.Rarity is 3 or 4 && AssetCatalogRules.Text(p.Family, 100) && AssetCatalogRules.Text(p.Compatibility) && AssetCatalogRules.Text(p.Trigger) && AssetCatalogRules.Text(p.Effect, 2000)
        && AssetCatalogRules.Text(p.Limit) && AssetCatalogRules.Text(p.Source) && Enum.IsDefined(p.Visibility) && (p.Blocked is null || AssetCatalogRules.Text(p.Blocked) && p.Rule is null)
        && p.Fit is { Kinds: { Length: > 0 and <= 7 } kinds } fit && kinds.All(k => k is ItemKind.Weapon or ItemKind.Shield or ItemKind.Armor or ItemKind.Accessory) && kinds.Distinct().Count() == kinds.Length
        && (fit.Families is null || fit.Families is { Length: > 0 and <= 20 } && fit.Families.All(f => AssetCatalogRules.Text(f, 100)))
        && (fit.Categories is null || fit.Categories is { Length: > 0 and <= 20 } && fit.Categories.All(f => AssetCatalogRules.Text(f, 100)))
        && (fit.Forms is null || fit.Forms is { Length: > 0 and <= 4 } && fit.Forms.All(Enum.IsDefined)) && fit.Hands is null or 1 or 2
        && (fit.Models is null || fit.Models is { Length: > 0 and <= 1000 } && fit.Models.All(m => AssetCatalogRules.Text(m, 100))) && (fit.Requires is null || AssetCatalogRules.Text(fit.Requires))
        && (p.Rule is not { } rule || Enum.IsDefined(rule.Effect) && rule.Value > 0 && rule.Secondary >= 0 && (!Fraction(rule.Effect) || rule.Value <= 1)
            && (rule.Effect is not (PerkEffect.KineticCharges or PerkEffect.CommittedAim or PerkEffect.StrikeAfterMove or PerkEffect.SteadySpin or PerkEffect.DynamicStance or PerkEffect.EmergencyDeflection or PerkEffect.DisciplinedAlternation) || rule.Secondary > 0)
            && (rule.Effect != PerkEffect.CommittedAim || rule.Secondary <= 1) && kinds.All(k => Holder(rule.Effect).Contains(k)));
    // O que retira uma parte não pode passar do inteiro.
    private static bool Fraction(PerkEffect effect) => effect is PerkEffect.MitigationPierce or PerkEffect.AimedPenalty or PerkEffect.DefensiveWear or PerkEffect.BluntPadding or PerkEffect.AdaptiveAbsorption
        or PerkEffect.EmergencyDeflection or PerkEffect.LayeredDefense or PerkEffect.SharedBlockWear or PerkEffect.PosturalRecovery or PerkEffect.BleedingCompression;
    private static ItemKind[] Holder(PerkEffect effect) => effect switch
    {
        <= PerkEffect.DisciplinedAlternation or PerkEffect.ContainmentStrike => [ItemKind.Weapon],
        PerkEffect.BluntPadding or PerkEffect.AdaptiveAbsorption or PerkEffect.BreakingPoint or PerkEffect.LayeredDefense => [ItemKind.Armor],
        PerkEffect.SafeAngle or PerkEffect.EmergencyDeflection or PerkEffect.SharedBlockWear or PerkEffect.JointGuard => [ItemKind.Shield],
        PerkEffect.DefensiveWear or PerkEffect.PenaltyRelief => [ItemKind.Armor, ItemKind.Shield],
        _ => [ItemKind.Weapon, ItemKind.Shield, ItemKind.Armor, ItemKind.Accessory]
    };
    // Um épico leva um perk épico; um lendário, um lendário. O perk não cabe por parecer que cabe: o modelo precisa declarar o que ele exige.
    public static bool Fits(PerkDefinition perk, ItemModel model) => perk.Blocked is null && perk.Rarity == model.Rarity && perk.Fit.Kinds.Contains(model.Kind)
        && (perk.Fit.Models is null ? perk.Fit.Requires is null : perk.Fit.Models.Contains(model.Id))
        && (perk.Fit.Families is null || model.Weapon is { } w && perk.Fit.Families.Contains(w.Family) || model.Kind != ItemKind.Weapon)
        && (perk.Fit.Hands is null || model.Kind != ItemKind.Weapon || model.Weapon?.Hands == perk.Fit.Hands)
        && (perk.Fit.Categories is null || model.Kind == ItemKind.Weapon || model.Defense is { } d && perk.Fit.Categories.Contains(d.Category))
        && (perk.Fit.Forms is null || model.Kind != ItemKind.Weapon || model.Mechanics?.Forms?.Intersect(perk.Fit.Forms).Any() == true);

    private static Worn? Resolve(CampaignState state, ItemInstance item) => (state.Assets?.Catalog?.Items ?? []).FirstOrDefault(m => m.Id == item.ModelId && m.Version == item.ModelVersion) is { Perk: { } pin, Verified: true } model
        && (state.Assets!.Catalog!.Perks ?? []).FirstOrDefault(p => p.Id == pin.Id && p.Version == pin.Version) is { Rule: not null } perk ? new(item.Id, model.Kind, perk) : null;
    // Só o que está vestido ou na mão, inteiro e com a pessoa. Duas peças com o mesmo perk contam uma vez.
    private static Worn[] Equipped(CampaignState state, Guid character, CombatProfile? profile = null)
    {
        if (state.Assets?.Catalog?.Perks is not { Length: > 0 }) return [];
        return (state.Assets.Items ?? []).Where(i => i.OwnerCharacterId == character).Select(i => Resolve(state, i)).OfType<Worn>()
            .Where(w => CombatValidation.Equipment(state, character, w.ItemId, w.Kind).IsSuccess && (profile is null || w.Kind switch
            {
                ItemKind.Armor => profile.ArmorId == w.ItemId,
                ItemKind.Shield => profile.ShieldId == w.ItemId,
                ItemKind.Weapon => profile.Attacks.Any(a => a.WeaponId == w.ItemId),
                _ => true
            })).Concat(Implanted(state, character)).DistinctBy(w => w.Perk.Id).ToArray();
    }
    // Peça do corpo conta como acessório enquanto o sistema a sustenta e ninguém calou os perks dela.
    private static IEnumerable<Worn> Implanted(CampaignState state, Guid character)
    {
        if (CyberneticsRules.Body(state, character) is not { } body) return [];
        var fight = CyberneticsRules.Fight(state, character);
        return CyberneticsRules.Units(body).Where(u => CyberneticsRules.UnitWorks(state, body, u, fight)
                && !(body.Effects ?? []).Any(x => x.Property.Kind == CyberPropertyKind.PerksSuppressed && x.UnitId == u.Id && CyberneticsRules.Now(x, fight)))
            .Select(u => (Unit: u, Perk: OfUnit(state, u))).Where(x => x.Perk is { Rule: not null }).Select(x => new Worn(CyberneticsCombat.UnitPrefix + x.Unit.Id, ItemKind.Accessory, x.Perk!));
    }
    public static PerkDefinition? OfUnit(CampaignState state, CyberUnit unit) => (CyberneticsRules.Model(state, unit).Perks ?? [])
        .Select(pin => (state.Assets?.Catalog?.Perks ?? []).FirstOrDefault(p => p.Id == pin.Id && p.Version == pin.Version)).FirstOrDefault(p => p is { Fit.Cybernetic: true, Blocked: null } && p.Rarity == unit.Rarity);
    // O pacote de cibernética só entra apontando perk que a campanha já conhece, da raridade de alguma cópia do modelo.
    public static bool FitsCybernetics(CampaignState state, CyberModel model) => (model.Perks ?? []).All(pin => (state.Assets?.Catalog?.Perks ?? [])
        .Any(p => p.Id == pin.Id && p.Version == pin.Version && p.Blocked is null && p.Fit.Cybernetic && model.Rarities.Contains(p.Rarity)));
    // Uma vez por rodada, na defesa contra a primeira operação que chegar.
    public static decimal Firmware(CombatSession s, Guid target)
    {
        var p = s.Participant(target);
        if (Find(s.State, p.Profile, PerkEffect.FirmwareGuard) is not { } w || !Fresh(s.Encounter, p, w.Perk.Id)) return 0;
        Use(s, target, w); return w.Rule.Value;
    }
    private static Worn? Find(CampaignState state, CombatProfile profile, PerkEffect effect) => Equipped(state, profile.CharacterId, profile).FirstOrDefault(w => w.Rule.Effect == effect);
    private static Worn? OfWeapon(CampaignState state, Guid character, string? weaponId) => weaponId is not null && (state.Assets?.Items ?? []).FirstOrDefault(i => i.Id == weaponId && i.OwnerCharacterId == character) is { } item
        && CombatValidation.Equipment(state, character, weaponId, ItemKind.Weapon).IsSuccess ? Resolve(state, item) : null;
    private static bool Fresh(Encounter e, Participant p, string perkId) => !(p.Perks?.Uses ?? []).Any(u => u.PerkId == perkId && u.Round >= e.Round);
    private static void Use(CombatSession s, Guid character, Worn worn)
    {
        var round = s.Encounter.Round;
        Update(s, character, k => k with { Uses = [.. (k.Uses ?? []).Where(u => u.PerkId != worn.Perk.Id), new(worn.Perk.Id, round)] });
        s.Event("perk_used", character, message: worn.Perk.Name);
    }
    private static void Update(CombatSession s, Guid character, Func<PerkCombatState, PerkCombatState> change) => s.SetParticipant(character, p => p with { Perks = change(p.Perks ?? new()) });
    private static bool AnyPerk(CombatSession s) => s.State.Assets?.Catalog?.Perks is { Length: > 0 } && s.Encounter.Participants.Any(p => Equipped(s.State, p.Profile.CharacterId, p.Profile).Length > 0);
    private static bool OwnTurn(Encounter e, ActionPlan plan) => e.Turn?.CharacterId == plan.ActorId && !plan.Counter && plan.OpportunityPosition is null && !plan.Interruption;
    private static PerkStrike[] ThisRound(Encounter e, Participant p) => (p.Perks?.Strikes ?? []).Where(x => x.Round == e.Round).ToArray();

    // Um benefício ativado vale até a hora dele. Os que duram dependem da peça continuar em uso.
    private static PerkBoost[] Boosts(CampaignState state, Encounter e, Participant p) => (p.Perks?.Boosts ?? []) is { Length: > 0 } boosts
        ? boosts.Where(b => (b.ThroughRound is null || b.ThroughRound >= e.Round) && (!b.Persistent || Equipped(state, p.Profile.CharacterId, p.Profile).Any(w => w.Perk.Id == b.PerkId))).ToArray() : [];
    private static void Give(CombatSession s, Guid character, PerkBoost boost) => Update(s, character, k => k with { Boosts = [.. (k.Boosts ?? []).Where(b => b.PerkId != boost.PerkId || b.Against != boost.Against), boost] });
    private static void Consume(CombatSession s, Guid character, IEnumerable<PerkBoost> spent)
    {
        var gone = spent.Where(b => !b.Persistent).ToArray();
        if (gone.Length > 0) Update(s, character, k => k with { Boosts = (k.Boosts ?? []).Where(b => !gone.Contains(b)).ToArray() });
    }

    // ---- Ataque

    private static bool Mode(PerkStrike strike, CombatAttack attack) => strike.Form == attack.Form && strike.TwoHanded == attack.TwoHanded;
    // Perks que a pessoa declara antes de rolar. O resto acontece sozinho.
    public static Result<bool> ValidateDeclared(CampaignState state, Encounter e, ActionPlan plan, CombatAttack attack, bool reaction)
    {
        if (!plan.UsePerk) return Result<bool>.Success(true);
        var refused = Result<bool>.Fail("perk_unavailable");
        var p = CombatValidation.Participant(e, plan.ActorId);
        if (reaction || !OwnTurn(e, plan) || OfWeapon(state, plan.ActorId, attack.WeaponId) is not { } w || !Fresh(e, p, w.Perk.Id)) return refused;
        var turn = e.Turn!; var target = CombatValidation.Participant(e, plan.TargetId!.Value);
        var bonus = (turn.BonusAvailable || turn.ExtraBonus > 0) && !CombatValidation.Restricted(CombatValidation.Participant(state, e, plan.ActorId), ActionRestriction.Bonus);
        return w.Rule.Effect switch
        {
            PerkEffect.FlankedCritical => CombatValidation.Sheet(state, plan.TargetId.Value) is { } sheet && sheet.CurrentHp < SheetRules.HpMaximum(sheet)
                && (target.Conditions ?? []).Any(c => c.DefinitionId == Flanked && (c.SourceCharacter is null || c.SourceCharacter == Guid.Empty || c.SourceCharacter == plan.ActorId)),
            PerkEffect.SecondTarget => bonus && attack.Melee && !(p.Profile.Team is { } team && team == target.Profile.Team)
                && ThisRound(e, p).Where(x => x.OwnTurn && x.WeaponId == attack.WeaponId).ToArray() is { Length: > 0 } own
                && own.Any(x => x.Normal && x.Damaged) && own.All(x => x.TargetId != plan.TargetId),
            PerkEffect.CommittedAim => bonus && attack.Cost != CombatCost.Bonus && turn is { MovementSpent: 0, MovementForfeited: false },
            _ => false
        } ? Result<bool>.Success(true) : refused;
    }
    private static bool Declared(CampaignState state, ActionPlan plan, CombatAttack attack, PerkEffect effect) => plan.UsePerk && OfWeapon(state, plan.ActorId, attack.WeaponId)?.Rule.Effect == effect;
    public static CombatCost Cost(CampaignState state, ActionPlan plan, CombatAttack attack) => FollowStrikes.Cost(plan.Follow, null) ?? (Declared(state, plan, attack, PerkEffect.SecondTarget) ? CombatCost.Bonus : attack.Cost);
    // Devolve verdadeiro quando o perk já pagou a ação no lugar do custo normal da arma.
    public static bool Pay(CombatSession s, ActionPlan plan, CombatAttack attack)
    {
        if (!plan.UsePerk || OfWeapon(s.State, plan.ActorId, attack.WeaponId) is not { } w) return false;
        if (w.Rule.Effect is not (PerkEffect.SecondTarget or PerkEffect.CommittedAim)) return false;
        s.Spend(CombatCost.Bonus); Use(s, plan.ActorId, w);
        if (w.Rule.Effect == PerkEffect.CommittedAim) s.Encounter = s.Encounter with { Turn = s.Encounter.Turn! with { MovementForfeited = true } };
        return w.Rule.Effect == PerkEffect.SecondTarget;
    }
    private static bool Normal(CampaignState state, Encounter e, ActionPlan plan, CombatAttack attack) => OwnTurn(e, plan) && plan.Follow == FollowStrike.None && !Declared(state, plan, attack, PerkEffect.SecondTarget);

    // Antes da rolagem. O uso é gasto na tentativa, mesmo que o golpe erre.
    public static PerkStrikeBonus Before(CombatSession s, ActionPlan plan, CombatAttack attack, bool opportunity)
    {
        var e = s.Encounter; var p = s.Participant(plan.ActorId); var result = new PerkStrikeBonus();
        var normal = !opportunity && Normal(s.State, e, plan, attack);
        if (normal)
        {
            var ready = Boosts(s.State, e, p).Where(b => b.Kind == PerkBoostKind.Accuracy && (b.Against is null || b.Against == plan.TargetId) && (b.WeaponId is null || attack.WeaponId is not null)).ToArray();
            result = result with { Accuracy = ready.Sum(b => b.Value) }; Consume(s, plan.ActorId, ready);
        }
        if (opportunity && !plan.Interruption && Find(s.State, p.Profile, PerkEffect.OpportunityAccuracy) is { } foothold && Fresh(e, p, foothold.Perk.Id)
            && (foothold.Kind != ItemKind.Weapon || foothold.ItemId == attack.WeaponId))
        { result = result with { Accuracy = result.Accuracy + foothold.Rule.Value }; Use(s, plan.ActorId, foothold); }
        if (OfWeapon(s.State, plan.ActorId, attack.WeaponId) is not { } w) return result;
        var rule = w.Rule; var fresh = Fresh(e, p, w.Perk.Id); var strikes = p.Perks?.Strikes ?? [];
        if (rule.Effect == PerkEffect.MitigationPierce) return attack.Type == DamageType.Physical ? result with { Pierce = rule.Value } : result;
        if (rule.Effect == PerkEffect.CommittedAim) return plan.UsePerk ? result with { Accuracy = result.Accuracy + rule.Value, AimedFactor = 1 - rule.Secondary } : result;
        if (!fresh) return result;
        var accuracy = 0m; var margin = 0; var aimed = 1m; var triggered = false;
        switch (rule.Effect)
        {
            case PerkEffect.StrikeAfterMove when normal && e.Turn!.MovementSpent >= rule.Secondary && !ThisRound(e, p).Any(x => x.OwnTurn): accuracy = rule.Value; triggered = true; break;
            case PerkEffect.AimedPenalty when plan.RegionId is not null: aimed = 1 - rule.Value; triggered = true; break;
            case PerkEffect.FlankedCritical when plan.UsePerk: margin = (int)rule.Value; triggered = true; break;
            case PerkEffect.VariableGeometry when normal && strikes.LastOrDefault(x => x.WeaponId == attack.WeaponId) is { } last && !Mode(last, attack): accuracy = rule.Value; triggered = true; break;
            case PerkEffect.OffhandAccuracy when normal && OtherWeapon(s.State, p.Profile, attack.WeaponId): accuracy = rule.Value; triggered = true; break;
            // O dano deste perk só vale se acertar, mas a troca de arma já aconteceu na tentativa.
            case PerkEffect.DisciplinedAlternation when normal && Alternates(e, p, attack): accuracy = rule.Value; break;
        }
        if (triggered) Use(s, plan.ActorId, w);
        return result with { Accuracy = result.Accuracy + accuracy, Margin = margin, AimedFactor = aimed };
    }
    private static bool OtherWeapon(CampaignState state, CombatProfile profile, string? weaponId) => profile.Attacks.Any(a => a.WeaponId is not null && a.WeaponId != weaponId
        && CombatValidation.Equipment(state, profile.CharacterId, a.WeaponId, ItemKind.Weapon).IsSuccess);
    private static bool Alternates(Encounter e, Participant p, CombatAttack attack) => (p.Perks?.Strikes ?? []).LastOrDefault(x => x.Round == e.Round - 1 && x.Normal && x.Hit) is { } last
        && (last.WeaponId != attack.WeaponId || !Mode(last, attack));

    // Parte somada ao dano físico da arma, depois que o golpe acertou. Raridade continua sendo outra etapa.
    public static decimal Damage(CombatSession s, ActionPlan plan, CombatAttack attack, bool critical, bool opportunity)
    {
        var e = s.Encounter; var p = s.Participant(plan.ActorId);
        if (attack.Type != DamageType.Physical || OfWeapon(s.State, plan.ActorId, attack.WeaponId) is not { } w || !Fresh(e, p, w.Perk.Id)) return 0;
        var normal = !opportunity && Normal(s.State, e, plan, attack); var rule = w.Rule; var strikes = ThisRound(e, p);
        var bonus = rule.Effect switch
        {
            PerkEffect.FreshImpact when !critical && !strikes.Any(x => x.WeaponId == attack.WeaponId && x.TargetId == plan.TargetId && x.Damaged) => rule.Value,
            PerkEffect.KineticCharges when p.Perks?.Charge is { } charge && charge.WeaponId == attack.WeaponId && charge.TargetId == plan.TargetId && charge.Count >= rule.Secondary => rule.Value,
            PerkEffect.DuelCounter when plan.Counter && !opportunity => rule.Value,
            PerkEffect.MartialAdaptation when attack.MasteryRank >= ConventionalMasteryRules.Expert => rule.Value,
            PerkEffect.CalibratedPair when normal && strikes.Any(x => x is { Normal: true, OwnTurn: true, Damaged: true } && x.WeaponId != attack.WeaponId && x.TargetId == plan.TargetId) => rule.Value,
            PerkEffect.DisciplinedAlternation when normal && Alternates(e, p, attack) => rule.Secondary,
            _ => 0
        };
        if (bonus == 0) return 0;
        Use(s, plan.ActorId, w);
        if (rule.Effect == PerkEffect.KineticCharges) Update(s, plan.ActorId, k => k with { Charge = k.Charge! with { Count = 0 } });
        return bonus;
    }

    // Depois do golpe: o que ele deixa registrado e o que ele abre.
    public static void After(CombatSession s, ActionPlan plan, CombatAttack attack, DefenseChoice defense, bool hit, decimal applied, bool blocked, bool opportunity)
    {
        if (!AnyPerk(s)) return;
        var e = s.Encounter; var target = plan.TargetId!.Value;
        if (attack.WeaponId is { } weapon)
        {
            var normal = !opportunity && Normal(s.State, e, plan, attack);
            if (OfWeapon(s.State, plan.ActorId, weapon) is { } w)
            {
                if (w.Rule.Effect == PerkEffect.DisciplinedAlternation && normal && Fresh(e, s.Participant(plan.ActorId), w.Perk.Id) && Alternates(e, s.Participant(plan.ActorId), attack)) Use(s, plan.ActorId, w);
                if (w.Rule.Effect == PerkEffect.KineticCharges)
                {
                    var old = s.Participant(plan.ActorId).Perks?.Charge is { } c && c.WeaponId == weapon && c.TargetId == target ? c : new PerkCharge(weapon, target, 0, 0);
                    if (applied > 0 && old.Round < e.Round) old = old with { Count = Math.Min((int)w.Rule.Secondary, old.Count + 1), Round = e.Round };
                    Update(s, plan.ActorId, k => k with { Charge = old });
                }
                if (w.Rule.Effect == PerkEffect.ContainmentStrike && applied > 0 && Fresh(e, s.Participant(plan.ActorId), w.Perk.Id))
                { Use(s, plan.ActorId, w); Give(s, target, new(w.Perk.Id, PerkBoostKind.NextTurnMovement, -w.Rule.Value)); }
            }
            Update(s, plan.ActorId, k =>
            {
                var all = (k.Strikes ?? []).Append(new(e.Round, weapon, target, normal, hit, applied > 0, OwnTurn(e, plan) && !opportunity, attack.Form, attack.TwoHanded)).ToArray();
                // Bastam a rodada atual, a anterior e o último golpe de cada arma.
                return k with { Strikes = all.Where((x, i) => x.Round >= e.Round - 1 || i == Array.FindLastIndex(all, y => y.WeaponId == x.WeaponId)).TakeLast(MaximumStrikes).ToArray() };
            });
        }
        var defender = s.Participant(target);
        if (blocked && CombatValidation.ShieldAvailable(s.State, defender.Profile))
        {
            Update(s, target, k => k with { Blocked = [.. (k.Blocked ?? []).Where(id => id != plan.ActorId), plan.ActorId] });
            if (Find(s.State, defender.Profile, PerkEffect.JointGuard) is { } guard && Fresh(e, defender, guard.Perk.Id) && OtherWeapon(s.State, defender.Profile, null))
            { Use(s, target, guard); Give(s, target, new(guard.Perk.Id, PerkBoostKind.Accuracy, guard.Rule.Value, OwnTurnEnds: 1, WeaponId: "")); }
        }
        if (applied > 0 && attack.Type == DamageType.Physical && attack.Form is { } form && Find(s.State, defender.Profile, PerkEffect.AdaptiveAbsorption) is { } adaptive
            && Fresh(e, s.Participant(target), adaptive.Perk.Id))
        { Use(s, target, adaptive); Update(s, target, k => k with { Absorption = new(form, e.Round) }); }
    }

    // ---- Defesa

    public static bool TracksMovement(CampaignState state, CombatProfile profile) => Find(state, profile, PerkEffect.SteadySpin) is not null;
    public static DefenseValues Defend(CombatSession s, Guid target, DefenseChoice defense, DefenseValues values)
    {
        if (defense is not (DefenseChoice.Dodge or DefenseChoice.Block or DefenseChoice.Parry)) return values;
        var e = s.Encounter; var p = s.Participant(target);
        var ready = Boosts(s.State, e, p).Where(b => b.Kind switch
        {
            PerkBoostKind.Reactive => b.Defense is null || b.Defense == defense,
            PerkBoostKind.Dodge => defense == DefenseChoice.Dodge,
            PerkBoostKind.DodgeOrBlock => defense is DefenseChoice.Dodge or DefenseChoice.Block,
            _ => false
        }).ToArray();
        var bonus = ready.Sum(b => b.Value); Consume(s, target, ready);
        if (defense == DefenseChoice.Block && Find(s.State, p.Profile, PerkEffect.SafeAngle) is { } angle && Fresh(e, p, angle.Perk.Id)) { bonus += angle.Rule.Value; Use(s, target, angle); }
        if (defense == DefenseChoice.Dodge && Find(s.State, p.Profile, PerkEffect.SteadySpin) is { } spin && p.LastTurnMovement >= spin.Rule.Secondary && Fresh(e, p, spin.Perk.Id)) { bonus += spin.Rule.Value; Use(s, target, spin); }
        return defense switch
        {
            DefenseChoice.Dodge => values with { Dodge = values.Dodge + bonus },
            DefenseChoice.Block => values with { Block = values.Block + bonus },
            _ => values with { Parry = values.Parry + bonus }
        };
    }
    // Entram depois de todas as defesas e multiplicam o que sobrou: nunca somam até a imunidade.
    public static MitigationPolicy[] Residual(CombatSession s, Guid target, CombatAttack attack, MitigationPolicy? armor, DefenseChoice defense, decimal total, decimal block)
    {
        if (attack.Type != DamageType.Physical) return [];
        var e = s.Encounter; var p = s.Participant(target); var policies = new List<MitigationPolicy>();
        var mitigated = armor is not null && (armor.ByForm is { } lines ? (lines.FirstOrDefault(r => r.Form is not null && r.Form == attack.Form) ?? lines.FirstOrDefault(r => r.Form is null))?.Fraction ?? 0 : armor.Reduction) > 0;
        foreach (var w in Equipped(s.State, target, p.Profile))
        {
            var fresh = Fresh(e, p, w.Perk.Id);
            var applies = w.Rule.Effect switch
            {
                PerkEffect.BluntPadding => fresh && mitigated && attack.Form == PhysicalForm.Blunt,
                PerkEffect.AdaptiveAbsorption => p.Perks?.Absorption is { } seen && seen.Form == attack.Form && e.Round <= seen.Round + 1,
                PerkEffect.EmergencyDeflection => fresh && defense == DefenseChoice.Block && total > block && total - block <= w.Rule.Secondary,
                PerkEffect.LayeredDefense => fresh && mitigated && defense == DefenseChoice.Block && total <= block && CombatValidation.ShieldAvailable(s.State, p.Profile),
                _ => false
            };
            if (!applies) continue;
            policies.Add(new("perk:" + w.Perk.Id, w.Perk.Source, w.Rule.Value, DamageType.Physical));
            if (w.Rule.Effect != PerkEffect.AdaptiveAbsorption) Use(s, target, w);
        }
        return policies.ToArray();
    }
    public static decimal Wear(CombatSession s, Guid owner, string itemId, decimal amount, bool blocked)
    {
        if ((s.State.Assets?.Items ?? []).FirstOrDefault(i => i.Id == itemId && i.OwnerCharacterId == owner) is not { } item || Resolve(s.State, item) is not { } w
            || !CombatValidation.Equipment(s.State, owner, itemId, w.Kind).IsSuccess) return amount;
        var p = s.Participant(owner);
        switch (w.Rule.Effect)
        {
            case PerkEffect.DefensiveWear: return amount * (1 - w.Rule.Value);
            case PerkEffect.SharedBlockWear when blocked && Fresh(s.Encounter, p, w.Perk.Id) && OtherWeapon(s.State, p.Profile, null):
                Use(s, owner, w); return amount * (1 - w.Rule.Value);
            case PerkEffect.BreakingPoint when !item.PerkSpent && InventoryRules.EffectiveIntegrity(item) is > 1 and var left && amount >= left:
                s.State = s.State with { Assets = s.State.Assets! with { Items = s.State.Assets.Items!.Select(i => i.Id == itemId ? i with { PerkSpent = true } : i).ToArray() } };
                s.Event("perk_used", owner, message: w.Perk.Name); return left - 1;
            default: return amount;
        }
    }

    // ---- Manobras

    public static Result<bool> ValidateManeuver(CampaignState state, Encounter e, CombatChange c)
    {
        if (!c.UsePerk) return Result<bool>.Success(true);
        var p = CombatValidation.Participant(e, c.ActorId!.Value);
        return c.Maneuver == ManeuverKind.Push && Find(state, p.Profile, PerkEffect.DistanceControl) is { } w && Fresh(e, p, w.Perk.Id)
            && (ThisRound(e, p).Any(x => x.OwnTurn && x.TargetId == c.TargetId && (w.Kind != ItemKind.Weapon || x.WeaponId == w.ItemId)) || (p.Perks?.Blocked ?? []).Contains(c.TargetId!.Value))
            ? Result<bool>.Success(true) : Result<bool>.Fail("perk_unavailable");
    }
    // Firmar os pés troca a reação por um teste melhor. Só existe onde já há teste contra empurrão ou queda.
    public static Result<bool> ValidateAnchor(CampaignState state, Encounter e, ActionPlan plan)
    {
        var p = CombatValidation.Participant(state, e, plan.TargetId!.Value);
        return plan.Maneuver is ManeuverKind.Push or ManeuverKind.Trip && CombatAttackResolution.CanReact(new(state, e, Guid.Empty, null), p)
            && Find(state, p.Profile, PerkEffect.ImpactAnchor) is { } w && Fresh(e, p, w.Perk.Id) ? Result<bool>.Success(true) : Result<bool>.Fail("perk_unavailable");
    }
    public static (decimal Attack, decimal Opposed) Maneuver(CombatSession s, ActionPlan plan, bool anchored, string? disarmed)
    {
        var e = s.Encounter; decimal attack = 0, opposed = 0; var maneuver = plan.Maneuver!.Value;
        var p = s.Participant(plan.ActorId); var target = s.Participant(plan.TargetId!.Value);
        foreach (var w in Equipped(s.State, plan.ActorId, p.Profile).Where(w => Fresh(e, p, w.Perk.Id)))
            if (w.Rule.Effect == PerkEffect.LeverageManeuver && maneuver is ManeuverKind.Push or ManeuverKind.Trip || w.Rule.Effect == PerkEffect.GrappleLock && maneuver is ManeuverKind.Grapple or ManeuverKind.Escape
                || w.Rule.Effect == PerkEffect.DistanceControl && plan.UsePerk)
            { attack += w.Rule.Value; Use(s, plan.ActorId, w); }
        foreach (var w in Equipped(s.State, plan.TargetId.Value, target.Profile))
            // Quem segura com esta arma dificulta a fuga enquanto a arma continuar em uso.
            if (w.Rule.Effect == PerkEffect.SecureGrip && maneuver == ManeuverKind.Disarm && (w.ItemId == disarmed || w.Kind == ItemKind.Accessory)
                || w.Rule.Effect == PerkEffect.ReversibleLink && maneuver == ManeuverKind.Escape) opposed += w.Rule.Value;
            else if (w.Rule.Effect == PerkEffect.ImpactAnchor && anchored)
            { opposed += w.Rule.Value; Use(s, plan.TargetId.Value, w); s.SetParticipant(plan.TargetId.Value, n => n with { ReactionsUsed = checked(n.ReactionsUsed + 1) }); }
        if (maneuver is ManeuverKind.Push or ManeuverKind.Pull or ManeuverKind.Throw) opposed += Boosts(s.State, e, target).Where(b => b.Kind == PerkBoostKind.Stability).Sum(b => b.Value);
        return (attack, opposed);
    }
    public static void ManeuverSucceeded(CombatSession s, ActionPlan plan)
    {
        var p = s.Participant(plan.ActorId);
        if (plan.Maneuver != ManeuverKind.Trip || s.Encounter.Turn is not { } turn || turn.CharacterId != plan.ActorId || CombatMovement.Remaining(s.State, s.Encounter) <= 0
            || Find(s.State, p.Profile, PerkEffect.PreservedInertia) is not { } w || !Fresh(s.Encounter, p, w.Perk.Id)) return;
        s.Encounter = s.Encounter with { Turn = turn with { PerkMovement = turn.PerkMovement + w.Rule.Value } }; Use(s, plan.ActorId, w);
    }

    // ---- Movimento, turno e recuperação

    public static decimal ExtraMovement(CampaignState state, Encounter e, Guid actor) => Find(state, CombatValidation.Participant(e, actor).Profile, PerkEffect.ExtraMovement)?.Rule.Value ?? 0;
    public static decimal PenaltyRelief(CampaignState state, CombatProfile profile, string? itemId) => itemId is null ? 0
        : Equipped(state, profile.CharacterId, profile).FirstOrDefault(w => w.Rule.Effect == PerkEffect.PenaltyRelief && w.ItemId == itemId)?.Rule.Value ?? 0;
    public static decimal StandUpFactor(CampaignState state, Encounter e, Guid actor) => CombatValidation.Participant(e, actor) is var p
        && Find(state, p.Profile, PerkEffect.PosturalRecovery) is { } w && Fresh(e, p, w.Perk.Id) ? 1 - w.Rule.Value : 1;
    public static void StoodUp(CombatSession s, Guid actor)
    {
        var p = s.Participant(actor);
        if (Find(s.State, p.Profile, PerkEffect.PosturalRecovery) is { } w && Fresh(s.Encounter, p, w.Perk.Id)) Use(s, actor, w);
    }
    public static decimal Initiative(CampaignState state, Participant p) => (p.Conditions ?? []).Any(c => c.DefinitionId == "unconscious") ? 0 : Find(state, p.Profile, PerkEffect.Initiative)?.Rule.Value ?? 0;
    public static void BeginNormalTurn(CombatSession s, Guid actor)
    {
        foreach (var p in s.Encounter.Participants.Where(p => (p.Perks?.Boosts ?? []).Any(b => b.UntilTurnOf == actor)).ToArray())
            Update(s, p.Profile.CharacterId, k => k with { Boosts = k.Boosts!.Where(b => b.UntilTurnOf != actor).ToArray() });
        var metres = (s.Participant(actor).Perks?.Boosts ?? []).Where(b => b.Kind == PerkBoostKind.NextTurnMovement).ToArray();
        if (metres.Length == 0) return;
        s.Encounter = s.Encounter with { Turn = s.Encounter.Turn! with { PerkMovement = metres.Sum(b => b.Value) } }; Consume(s, actor, metres);
    }
    // Adiar o turno não livra ninguém do que ainda ia valer nele.
    public static void Delayed(CombatSession s, Guid actor, decimal metres)
    {
        if (metres != 0) Give(s, actor, new("delayed-turn", PerkBoostKind.NextTurnMovement, metres));
    }
    public static void EndNormalTurn(CombatSession s, Guid actor)
    {
        if (s.Participant(actor).Perks is not { } state || state is { Boosts: null, Blocked: null }) return;
        Update(s, actor, k => k with { Blocked = null, Boosts = (k.Boosts ?? []).Where(b => b.OwnTurnEnds != 1).Select(b => b.OwnTurnEnds > 1 ? b with { OwnTurnEnds = b.OwnTurnEnds - 1 } : b).ToArray() is { Length: > 0 } left ? left : null });
    }
    public static decimal Treatment(CombatSession s, Guid target, CombatHeal heal)
    {
        if (heal.Method != HealingMethod.Cure || heal.EnergyPolicyIds is { Length: > 0 }) return heal.Amount;
        var p = s.Participant(target); var bonus = 0m;
        if (Find(s.State, p.Profile, PerkEffect.TreatmentBonus) is { } w && Fresh(s.Encounter, p, w.Perk.Id)) { bonus += w.Rule.Value; Use(s, target, w); }
        var ready = Boosts(s.State, s.Encounter, p).Where(b => b.Kind == PerkBoostKind.Treatment).ToArray(); Consume(s, target, ready);
        bonus += ready.Sum(b => b.Value);
        return bonus == 0 ? heal.Amount : Numbers.Floor(heal.Amount * (1 + bonus));
    }
    public static MitigationPolicy[] Bleeding(CombatSession s, Guid character, ConditionInstance condition)
    {
        var p = s.Participant(character);
        if (condition.DefinitionId != "bleeding" || condition.PeriodicType != DamageType.Physical || Find(s.State, p.Profile, PerkEffect.BleedingCompression) is not { } w || !Fresh(s.Encounter, p, w.Perk.Id)) return [];
        Use(s, character, w); return [new("perk:" + w.Perk.Id, w.Perk.Source, w.Rule.Value, DamageType.Physical, DirectOnly: false)];
    }
    public static decimal Awakening(CampaignState state, Participant p) => (p.Conditions ?? []).Any(c => c is { DefinitionId: "unconscious", Nature: ConditionNature.BodilyConsequence })
        ? Find(state, p.Profile, PerkEffect.AwakeningSupport)?.Rule.Value ?? 0 : 0;
    public static decimal Meditation(CampaignState state, Guid character, ActivityInterval interval) =>
        interval.Activity == ActivityKind.Meditation || interval.Activity == ActivityKind.Watch && interval.WatchAs == ActivityKind.Meditation
            ? 1 + (Equipped(state, character).FirstOrDefault(w => w.Rule.Effect == PerkEffect.MeditationRate)?.Rule.Value ?? 0) : 1;

    // ---- Ativação no próprio turno

    private static string CounterId(PerkDefinition perk) => "perk:" + perk.Id;
    private static CombatCost? ActivationCost(PerkEffect effect) => effect switch
    {
        PerkEffect.AssistedSprint or PerkEffect.DynamicStance or PerkEffect.CorridorBlock or PerkEffect.RecoveryCircuit or PerkEffect.CoverCoordination or PerkEffect.OpeningSignal => CombatCost.Bonus,
        PerkEffect.SelectiveTraction or PerkEffect.Contingency or PerkEffect.PreparedResponse => CombatCost.Free,
        PerkEffect.RetreatProtocol or PerkEffect.DefensivePriority => CombatCost.Main,
        _ => null
    };
    private static bool NeedsAlly(PerkEffect effect) => effect is PerkEffect.CoverCoordination or PerkEffect.OpeningSignal or PerkEffect.RetreatProtocol;
    private static bool Ally(CampaignState state, Encounter e, Participant p, Guid? target) => target is { } id && id != p.Profile.CharacterId && p.Profile.Team is { } team
        && e.Participants.FirstOrDefault(n => n.Profile.CharacterId == id) is { } ally && ally.Profile.Team == team && CombatValidation.Living(CombatValidation.Sheet(state, id))
        && !(ally.Conditions ?? []).Any(c => c.DefinitionId == "unconscious");
    private static Result<Worn> Activation(CampaignState state, Encounter e, Guid actor, string? itemId)
    {
        var refused = Result<Worn>.Fail("perk_unavailable");
        if (e.Turn is not { } turn || turn.CharacterId != actor) return refused;
        var p = CombatValidation.Participant(state, e, actor);
        if (Equipped(state, actor, p.Profile).FirstOrDefault(w => w.ItemId == itemId) is not { } worn || ActivationCost(worn.Rule.Effect) is not { } cost || !Fresh(e, p, worn.Perk.Id)) return refused;
        var paid = CombatValidation.Cost(turn, p, cost); if (!paid.IsSuccess) return Result<Worn>.Fail(paid.Error!);
        var opening = turn is { Acted: false, Extra: false };
        return worn.Rule.Effect switch
        {
            PerkEffect.AssistedSprint => turn is { MovementSpent: 0, MovementForfeited: false } && CombatMovement.Maximum(state, e, actor) > 0,
            PerkEffect.DynamicStance => turn.MovementSpent >= worn.Rule.Secondary,
            PerkEffect.SelectiveTraction => opening && turn.MovementSpent == 0 && CombatMovement.Maximum(state, e, actor) > 0,
            PerkEffect.PreparedResponse or PerkEffect.DefensivePriority => opening,
            PerkEffect.Contingency => e.Round == 1 && !(p.Perks?.Uses ?? []).Any(u => u.PerkId == worn.Perk.Id),
            PerkEffect.RecoveryCircuit => CombatValidation.Sheet(state, actor).Resources is { } r && ((r.Counters ?? []).FirstOrDefault(c => c.Id == CounterId(worn.Perk))?.Value ?? 1) > 0
                && (e.Events ?? []).Any(x => x.TargetId == actor && x.Damage is not null && x.Effective > 0),
            PerkEffect.OpeningSignal => ThisRound(e, p).Any(x => x is { OwnTurn: true, Hit: true }),
            _ => true
        } ? Result<Worn>.Success(worn) : refused;
    }
    public static Result<bool> ValidateActivation(CampaignState state, Encounter e, CombatChange c)
    {
        var ready = Activation(state, e, c.ActorId!.Value, c.ItemId); if (!ready.IsSuccess) return Result<bool>.Fail(ready.Error!);
        var effect = ready.Value!.Rule.Effect; var p = CombatValidation.Participant(e, c.ActorId.Value);
        if (NeedsAlly(effect) ? !Ally(state, e, p, c.TargetId) : c.TargetId is not null) return Result<bool>.Fail("invalid_combat_target");
        var choice = effect == PerkEffect.PreparedResponse ? c.Defense is DefenseChoice.Dodge or DefenseChoice.Block or DefenseChoice.Parry
            : c.Defense == DefenseChoice.None || effect == PerkEffect.Contingency && c.Defense is DefenseChoice.Dodge or DefenseChoice.Block or DefenseChoice.Parry;
        return choice ? Result<bool>.Success(true) : Result<bool>.Fail("invalid_combat_defense");
    }
    public static void Activate(CombatSession s, CombatChange c)
    {
        s.Require(ValidateActivation(s.State, s.Encounter, c));
        var actor = c.ActorId!.Value; var w = Activation(s.State, s.Encounter, actor, c.ItemId).Value!; var rule = w.Rule; var id = w.Perk.Id; var round = s.Encounter.Round;
        var receiver = c.TargetId ?? actor;
        s.Spend(ActivationCost(rule.Effect)!.Value); Use(s, actor, w);
        void Metres(decimal value) => s.Encounter = s.Encounter with { Turn = s.Encounter.Turn! with { PerkMovement = s.Encounter.Turn.PerkMovement + value } };
        switch (rule.Effect)
        {
            case PerkEffect.AssistedSprint: Metres(CombatMovement.Maximum(s.State, s.Encounter, actor) * rule.Value); break;
            case PerkEffect.SelectiveTraction: Metres(rule.Value); break;
            case PerkEffect.DynamicStance: Give(s, actor, new(id, PerkBoostKind.Dodge, rule.Value, UntilTurnOf: actor, Persistent: true)); break;
            case PerkEffect.CorridorBlock: Give(s, actor, new(id, PerkBoostKind.Stability, rule.Value, UntilTurnOf: actor, Persistent: true)); break;
            case PerkEffect.Contingency:
                Give(s, actor, c.Defense == DefenseChoice.None ? new(id, PerkBoostKind.Accuracy, rule.Value, ThroughRound: round) : new(id, PerkBoostKind.Reactive, rule.Value, ThroughRound: round)); break;
            case PerkEffect.PreparedResponse: Give(s, actor, new(id, PerkBoostKind.Reactive, rule.Value, Defense: c.Defense, ThroughRound: round)); break;
            case PerkEffect.DefensivePriority: Give(s, actor, new(id, PerkBoostKind.Reactive, rule.Value, UntilTurnOf: actor)); break;
            case PerkEffect.CoverCoordination: Give(s, receiver, new(id, PerkBoostKind.DodgeOrBlock, rule.Value, UntilTurnOf: actor)); break;
            case PerkEffect.RetreatProtocol: Give(s, receiver, new(id, PerkBoostKind.NextTurnMovement, rule.Value)); break;
            case PerkEffect.OpeningSignal:
                var struck = ThisRound(s.Encounter, s.Participant(actor)).Last(x => x is { OwnTurn: true, Hit: true }).TargetId;
                Give(s, receiver, new(id, PerkBoostKind.Accuracy, rule.Value, Against: struck, ThroughRound: round + 1)); break;
            case PerkEffect.RecoveryCircuit:
                var sheet = s.Sheet(actor); var counter = (sheet.Resources!.Counters ?? []).FirstOrDefault(n => n.Id == CounterId(w.Perk)) ?? new(CounterId(w.Perk), w.Perk.Name, 1, 1, RechargeKind.Short, KnownToController: true);
                s.SetSheet(actor, sheet with { Resources = sheet.Resources with { Counters = [.. (sheet.Resources.Counters ?? []).Where(n => n.Id != counter.Id), counter with { Value = counter.Value - 1 }] } });
                Give(s, actor, new(id, PerkBoostKind.Treatment, rule.Value, UntilTurnOf: actor)); break;
            default: throw new InvalidOperationException("perk_unavailable");
        }
        s.Event("perk_activated", actor, c.TargetId, w.Perk.Name);
    }
    public static PerkOption[] Options(CampaignState state, Encounter e, Guid actor) => e is { Started: true, Ended: false, Pending: null, Turn: { } turn } && turn.CharacterId == actor && CombatValidation.Living(CombatValidation.Sheet(state, actor))
        ? Equipped(state, actor, CombatValidation.Participant(e, actor).Profile).Where(w => Activation(state, e, actor, w.ItemId).IsSuccess).Select(w => new PerkOption(actor, w.ItemId, w.Perk.Id, w.Perk.Name, w.Perk.Effect,
            ActivationCost(w.Rule.Effect)!.Value, NeedsAlly(w.Rule.Effect), w.Rule.Effect == PerkEffect.PreparedResponse, w.Rule.Effect == PerkEffect.Contingency)).ToArray() : [];
    // Armas cujo perk é declarado antes do ataque. A tela só oferece a caixa; o servidor confere na hora.
    public static string[] Declarable(CampaignState state, CombatProfile profile) => profile.Attacks.Where(a => OfWeapon(state, profile.CharacterId, a.WeaponId)?.Rule.Effect
        is PerkEffect.FlankedCritical or PerkEffect.SecondTarget or PerkEffect.CommittedAim).Select(a => a.Id).ToArray();
}
