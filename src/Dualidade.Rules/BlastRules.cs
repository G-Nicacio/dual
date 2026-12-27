using Dualidade.Domain;

namespace Dualidade.Rules;

// Granada, lançador e arma de supressão: um ponto, um raio e um teste para cada pessoa dentro dele. Sem crítico.
public static class BlastRules
{
    // Alcance do arremesso à mão, como em D&D (60 pés).
    public const decimal ThrowRange = 18;
    private static readonly BodyDimensions Point = new(.1m, .1m, .1m);

    public static bool Valid(BlastRule b) => b is { Radius: > 0 and <= 30, Rounds: >= 0 and <= 100, AttackPenalty: >= 0 and <= 20, ZoneRounds: >= 0 and <= 100 } && Enum.IsDefined(b.Save) && Enum.IsDefined(b.Type)
        && (b.Form is null || b.Type == DamageType.Physical && Enum.IsDefined(b.Form.Value)) && (b.Dice is null || !b.WeaponDamage && b.Dice.Length is 1 or 2 && b.Dice.All(d => d is { Count: > 0 and <= 40, Sides: > 1 and <= 100 }))
        && (b.ConditionId is null ? b.Rounds == 0 : b.Rounds > 0 && b.ConditionId is "blind" or "disoriented" or "dazzled" or "stunned" or "slowed" or "exhausted" or "pain" or "immobilized")
        && (b.Dice is not null || b.WeaponDamage || b.ConditionId is not null || b.AttackPenalty > 0 || b.Obscures && b.ZoneRounds > 0) && (b.ZoneRounds == 0 || b.Dice is not null || b.Obscures);

    private static ItemModel? Model(CampaignState state, string? id) => (state.Assets?.Items ?? []).FirstOrDefault(i => i.Id == id) is { } item ? (state.Assets!.Catalog?.Items ?? []).FirstOrDefault(m => m.Id == item.ModelId && m.Version == item.ModelVersion) : null;
    internal static bool AreaOnly(CampaignState state, CombatAttack attack) => attack.WeaponId is not null && Model(state, attack.WeaponId)?.Mechanics?.Blast is { WeaponDamage: true };

    internal static Result<bool> Validate(CampaignState state, Encounter e, CombatChange c)
    {
        var actor = c.ActorId!.Value; if (c.Destination is not { } centre || (c.AttackId is null) == (c.ItemId is null) || c.TargetId is not null) return Result<bool>.Fail("invalid_combat_command");
        var p = CombatValidation.Participant(state, e, actor); var sheet = CombatValidation.Sheet(state, actor); decimal range;
        if (c.AttackId is not null)
        {
            if (p.Profile.Attacks.FirstOrDefault(a => a.Id == c.AttackId) is not { } attack || Model(state, attack.WeaponId)?.Mechanics?.Blast is null) return Result<bool>.Fail("combat_attack_unavailable");
            if (!CombatMath.Available(sheet, attack.Attribute) || (attack.RequiredRegions ?? []).Any(id => !(p.Anatomy ?? []).Any(r => r.Id == id && r.Functional))) return Result<bool>.Fail("combat_action_impossible");
            var ready = CombatValidation.Weaponry(state, e, actor, attack); if (!ready.IsSuccess) return ready; range = attack.ReachMetres;
        }
        else
        {
            var item = (state.Assets?.Items ?? []).FirstOrDefault(i => i.Id == c.ItemId && i.OwnerCharacterId == actor); if (item is null || item.Quantity <= 0 || InventoryRules.EffectiveIntegrity(item) is not > 0 || Model(state, item.Id) is not { Kind: ItemKind.Consumable, Mechanics.Blast: not null }) return Result<bool>.Fail("combat_equipment_unavailable");
            if (!CombatMath.Available(sheet, AttributeKind.Precision)) return Result<bool>.Fail("combat_action_impossible"); range = ThrowRange;
        }
        var cost = CombatValidation.Cost(e.Turn!, p, CombatCost.Main, true); if (!cost.IsSuccess) return cost;
        if (!ArenaRules.Attached(state, e)) return CombatMath.Distance(p.Profile.Position, centre) <= range ? Result<bool>.Success(true) : Result<bool>.Fail("combat_target_out_of_range");
        var scene = PerceptionService.Scene(state, e); var token = scene.Tokens.Single(t => t.CharacterId == actor); if (!SpatialService.Within(scene.Bounds, SpatialService.Box(centre, Point), Point.Width)) return Result<bool>.Fail("combat_target_out_of_range");
        return SpatialService.Distance(token.Position, token.Body, centre, Point) > range ? Result<bool>.Fail("combat_target_out_of_range")
            : SpatialService.Ray(scene, token, new(Guid.Empty, centre, Point, null)) ? Result<bool>.Success(true) : Result<bool>.Fail("spatial_action_unavailable");
    }
    // Quem está no raio e sem parede entre ele e o centro. Vale para aliado e para quem atirou.
    public static Guid[] Caught(CampaignState state, Encounter e, Position3 centre, decimal radius)
    {
        bool There(Participant p) => CombatValidation.Sheet(state, p.Profile.CharacterId).Resources?.Health?.Life is not (LifeState.Dead or LifeState.Unrecorded);
        if (!ArenaRules.Attached(state, e)) return [.. e.Participants.Where(p => There(p) && CombatMath.Distance(p.Profile.Position, centre) <= radius).Select(p => p.Profile.CharacterId)];
        var scene = PerceptionService.Scene(state, e); var origin = new SpatialToken(Guid.Empty, centre, Point, null);
        return [.. e.Participants.Where(There).Select(p => scene.Tokens.Single(t => t.CharacterId == p.Profile.CharacterId)).Where(t => SpatialService.Distance(t.Position, t.Body, centre, Point) <= radius && SpatialService.Ray(scene, origin, t)).Select(t => t.CharacterId)];
    }

    internal static void Resolve(CombatSession s, Guid actor, CombatChange c)
    {
        var centre = c.Destination!; var sheet = s.Sheet(actor); CombatAttack? attack = null; BlastRule rule; string name; decimal difficulty; decimal amount = 0; decimal penetration = 0;
        if (c.AttackId is not null)
        {
            attack = ItemMechanicsRules.Chamber(s.State, s.Participant(actor).Profile.Attacks.Single(a => a.Id == c.AttackId)); var model = Model(s.State, attack.WeaponId)!; (rule, name) = (model.Mechanics!.Blast!, model.Name);
            CombatAttackResolution.Load(s, attack); difficulty = 10 + CombatMath.Mod(sheet, attack.Attribute) + attack.MasteryRank; penetration = attack.ArmorPenetration;
        }
        else
        {
            var model = Model(s.State, c.ItemId)!; (rule, name) = (model.Mechanics!.Blast!, model.Name); s.ApplyAsset(new(AssetAction.ConsumeItem, Id: c.ItemId, Quantity: 1, Reason: "Arremesso confirmado em combate")); difficulty = 10 + CombatMath.Mod(sheet, AttributeKind.Precision);
        }
        s.Spend(CombatCost.Main); List<DamageComponent> source = [];
        if (rule.WeaponDamage) source = CombatAttackResolution.Burn([CombatMath.AttackDiceDamage(attack!, DamageRerollRules.Roll(s, new(s.CommandId.ToString("N"), actor, null, attack!.Id), attack, false), CombatMath.Attribute(sheet, attack.Attribute))], attack);
        else if (rule.Dice is { } dice) { for (var d = 0; d < dice.Length; d++) for (var i = 0; i < dice[d].Count; i++) amount += s.Dice.Draw(dice[d].Sides); source = [new(rule.Type, amount, Form: rule.Form)]; }
        s.Event("blast", actor, message: $"{name}: efeito em área de {rule.Radius} m."); var caught = Caught(s.State, s.Encounter, centre, rule.Radius);
        if (caught.Any(id => id != actor && !GuardTalents.Allies(s.Participant(actor), s.Participant(id)))) MasteryLearningAwards.Practise(s, actor, attack?.MasteryId);
        // Todos testam antes de o efeito cair em alguém.
        var saves = caught.Select(id => (Id: id, Save: Save(s, id, rule.Save, difficulty, centre))).ToArray();
        foreach (var (id, save) in saves) Hit(s, actor, id, rule, source, save, name, penetration, attack?.Round == AmmunitionEffect.NonLethal);
        if (attack is not null) CombatAttackResolution.Wear(s, actor, attack.WeaponId, sheet.Level);
        EnergySense.Attacked(s, actor, false, false, actor); if (rule.ZoneRounds > 0) Leave(s, centre, rule, source, name);
    }
    private static (int Natural, decimal Total, bool Passed) Save(CombatSession s, Guid id, BlastSave save, decimal difficulty, Position3 centre)
    {
        if (save == BlastSave.None) return (0, 0, false); var sheet = s.Sheet(id); var natural = s.Dice.Draw(20);
        var bonus = save switch { BlastSave.Reflexes => CheckRules.Bonus(s.State, sheet, "reflexes", AttributeKind.Speed, ReviewedCheckContext.AreaAttackReflex) + Cover(s, centre, id), BlastSave.Constitution => CheckRules.Bonus(s.State, sheet, null, AttributeKind.Constitution, ReviewedCheckContext.PhysicalCondition), _ => CombatMath.Mod(sheet, AttributeKind.Will) };
        if (save == BlastSave.Reflexes) natural = GuardTalents.Retry(s, id, natural, natural + bonus >= difficulty, TalentEffectKind.ReflexRetry, "Corpo fantasma: o teste de Reflexos foi rolado de novo.");
        return (natural, natural + bonus, natural + bonus >= difficulty);
    }
    // Cobertura entre o centro e a pessoa ajuda a escapar.
    private static int Cover(CombatSession s, Position3 centre, Guid id)
    {
        if (!ArenaRules.Attached(s.State, s.Encounter)) return 0; var scene = PerceptionService.Scene(s.State, s.Encounter); return SpatialService.Cover(scene, new(Guid.Empty, centre, Point, null), scene.Tokens.Single(t => t.CharacterId == id));
    }
    private static void Hit(CombatSession s, Guid actor, Guid target, BlastRule rule, List<DamageComponent> source, (int Natural, decimal Total, bool Passed) save, string name, decimal penetration, bool spare)
    {
        DamageResolution? damage = null; var applied = 0m;
        if (source.Count > 0)
        {
            var components = source.Select(d => save.Passed ? d with { Amount = d.Amount * .5m } : d).ToArray(); var profile = s.Participant(target).Profile;
            var mitigations = HartowanieCombatRules.RequireMitigations(s, target, true).ToList(); if (ItemMechanicsRules.Armor(s.State, target, profile.ArmorId, penetration) is { } armor) mitigations.Add(armor);
            var resolved = BastionImpactRules.Resolve(s, target, components, profile.Traits ?? [], mitigations.ToArray(), SheetRules.HpMaximum(s.Sheet(target))); if (!resolved.IsSuccess) throw new InvalidOperationException(resolved.Error); damage = resolved.Value!;
            applied = CombatAttackResolution.ApplyDamage(s, target, damage, $"{s.CommandId:N}:blast:{target:N}", source: new(CharacterId: actor), spare: spare).Applied;
        }
        if (!save.Passed && CombatValidation.Living(s.Sheet(target)))
        {
            // Dura até o fim da próxima vez de quem foi atingido.
            if (rule.ConditionId is { } condition) s.AddCondition(target, new($"{s.CommandId:N}:{condition}", condition, name, actor, Remaining: rule.Rounds, KnownToController: true));
            if (rule.AttackPenalty > 0) CombatTalents.Give(s, target, new(TalentOpeningKind.Suppressed, actor, -rule.AttackPenalty));
        }
        s.Event("blast_hit", actor, target, save.Passed ? "Resistiu à área." : "Atingido em cheio pela área.", new(0, s.CommandId, s.Time, "blast_hit", Natural: save.Natural, AttackTotal: save.Total, Hit: !save.Passed, Damage: damage, Effective: applied));
    }

    // ---- O que fica no chão. Só existe com mapa.

    private static void Leave(CombatSession s, Position3 centre, BlastRule rule, List<DamageComponent> source, string name)
    {
        if (!ArenaRules.Attached(s.State, s.Encounter)) return; var map = s.State.Arena!.Instance!; var id = "zone:" + s.CommandId.ToString("N");
        var zone = new SpatialEntity(id, name, centre, new(rule.Radius * 2, rule.Radius * 2, rule.Radius), false, rule.Obscures, false, Source: "Efeito em área", Public: true, UntilRound: s.Encounter.Round + rule.ZoneRounds,
            Trigger: source.Count == 0 ? null : new(id, name, Damage: [.. source], Once: false, Known: true));
        s.State = s.State with { Arena = s.State.Arena with { Instance = map with { DynamicEntities = [.. map.DynamicEntities, zone], GeometryRevision = checked(map.GeometryRevision + 1) } } };
    }
    // Quem começa a vez dentro do fogo se queima.
    internal static void Linger(CombatSession s, Guid actor)
    {
        if (!ArenaRules.Attached(s.State, s.Encounter)) return;
        foreach (var zone in s.State.Arena!.Instance!.DynamicEntities.Where(z => z is { UntilRound: not null, Trigger.Damage.Length: > 0 } && SpatialService.Enabled(z)).ToArray())
        {
            var scene = PerceptionService.Scene(s.State, s.Encounter); var token = scene.Tokens.Single(t => t.CharacterId == actor);
            if (CombatValidation.Living(s.Sheet(actor)) && s.Encounter.RegenerationWindow is null && SpatialService.Overlap(SpatialService.Box(token.Position, token.Body), SpatialService.Box(zone.Position, zone.Body), scene.Settings.Tolerance)) SpatialExecution.ApplyHazard(s, actor, zone);
        }
    }
    internal static void Fade(CombatSession s)
    {
        if (!ArenaRules.Attached(s.State, s.Encounter)) return; var map = s.State.Arena!.Instance!; var left = map.DynamicEntities.Where(z => z.UntilRound is not { } until || until > s.Encounter.Round).ToArray();
        if (left.Length != map.DynamicEntities.Length) s.State = s.State with { Arena = s.State.Arena with { Instance = map with { DynamicEntities = left, GeometryRevision = checked(map.GeometryRevision + 1) } } };
    }
}
