using Dualidade.Domain;

namespace Dualidade.Rules;

// Portas, caixas, paredes e afins da arena: o material diz quão difícil é acertar em cheio e quanto aguentam.
// Tabela provisória do CTO, autorizada pelo CEO em 27/12/2026, a calibrar com o CCO.
public sealed record ObjectMaterial(string Id, decimal Difficulty, decimal Integrity);
public static class ObjectRules
{
    private const string Prefix = "material:";
    public static readonly ObjectMaterial[] Materials =
    [
        new("tecido", 11, 20), new("vidro", 13, 15), new("madeira", 15, 60), new("pedra", 17, 120), new("ferro", 19, 200), new("aço", 20, 300)
    ];
    public static ObjectMaterial? Material(SpatialEntity e) => (e.Properties ?? []).Select(p => p is not null && p.StartsWith(Prefix, StringComparison.Ordinal) ? Materials.FirstOrDefault(m => m.Id == p[Prefix.Length..]) : null).FirstOrDefault(m => m is not null);
    public static bool IsMaterial(string property) => Materials.Any(m => Prefix + m.Id == property);
    // Até 0,5 m de maior lado vale metade; até 2 m, a tabela; até 4 m, o dobro; acima, quatro vezes.
    public static decimal MaximumIntegrity(ObjectMaterial material, BodyDimensions body) => material.Integrity * (Math.Max(body.Height, Math.Max(body.Width, body.Depth)) switch { <= .5m => .5m, <= 2 => 1, <= 4 => 2, _ => 4 });
    internal static SpatialEntity Furnish(SpatialEntity e) => e.Integrity is null && Material(e) is { } material ? e with { Integrity = MaximumIntegrity(material, e.Body) } : e;

    private static SpatialEntity? Find(CampaignState state, string? id) => PerceptionService.Entities(state.Arena!.Instance!).SingleOrDefault(e => e.Id == id && e.Integrity is > 0 && SpatialService.Enabled(e) && Material(e) is not null && e.Rupture?.ItemId is null);
    internal static Result<bool> Validate(CampaignState state, Encounter e, CombatChange c)
    {
        var actor = c.ActorId!.Value; if (!ArenaRules.Attached(state, e) || Find(state, c.ObjectId) is not { } target) return Result<bool>.Fail("object_unavailable");
        var p = CombatValidation.Participant(e, actor); var sheet = CombatValidation.Sheet(state, actor); p = TrwanieRules.Effective(sheet, p);
        // Golpe comum: técnica paga em Energy contra objeto continua seguindo a regra da própria técnica.
        if (p.Profile.Attacks.FirstOrDefault(a => a.Id == c.AttackId) is not { Strahl: null } attack || attack.EnergyPolicyIds is { Length: > 0 }) return Result<bool>.Fail("combat_attack_unavailable");
        if (!CombatMath.Available(sheet, attack.Attribute) || attack.RequiresBody && CombatValidation.Restricted(p, ActionRestriction.Body) || attack.RequiresSpeech && CombatValidation.Restricted(p, ActionRestriction.Speech)
            || (attack.RequiredRegions ?? []).Any(id => !(p.Anatomy ?? []).Any(r => r.Id == id && r.Functional))) return Result<bool>.Fail("combat_action_impossible");
        var cost = CombatValidation.Cost(e.Turn!, p, CombatCost.Main, attack.RequiresBody); if (!cost.IsSuccess) return cost;
        var ready = CombatValidation.Weaponry(state, e, actor, attack); if (!ready.IsSuccess) return ready;
        var scene = PerceptionService.Scene(state, e); var token = scene.Tokens.Single(t => t.CharacterId == actor);
        if (SpatialService.Distance(token.Position, token.Body, target.Position, target.Body) > attack.ReachMetres) return Result<bool>.Fail("combat_target_out_of_range");
        // O próprio objeto não atrapalha a linha até ele.
        return SpatialService.Ray(scene with { Entities = [.. scene.Entities.Where(o => o.Id != target.Id)] }, token, new(Guid.Empty, target.Position, target.Body, null)) ? Result<bool>.Success(true) : Result<bool>.Fail("spatial_action_unavailable");
    }
    internal static void Strike(CombatSession s, Guid actor, CombatChange c)
    {
        var target = Find(s.State, c.ObjectId)!; var material = Material(target)!; var sheet = s.Sheet(actor);
        var attack = ItemMechanicsRules.Geared(s.State, actor, s.Participant(actor).Profile.Attacks.Single(a => a.Id == c.AttackId));
        CombatAttackResolution.Load(s, attack); s.Spend(CombatCost.Main); var natural = s.Dice.Draw(20);
        var total = CombatMath.AttackTotal(natural, CombatMath.Mod(sheet, attack.Attribute), attack.MasteryRank, attack.AccuracyBonus, 0, attack.Attribute <= AttributeKind.Precision ? (s.Participant(actor).Conditions ?? []).Sum(x => x.PhysicalPenalty) : 0, 0, 0, 0); var hit = natural == 20 || natural > 1 && total >= material.Difficulty;
        var damage = 0m;
        if (hit)
        {
            var weapon = attack.Dice.Length == 0 ? 0 : CombatMath.AttackDiceDamage(attack, DamageRerollRules.Roll(s, new(s.CommandId.ToString("N"), actor, null, attack.Id), attack, false), CombatMath.Attribute(sheet, attack.Attribute)).Amount;
            damage = Numbers.Floor((weapon + (attack.FixedDamage ?? []).Sum(d => d.Amount)) * (1 + TalentEffects.Value(s.State, sheet, TalentEffectKind.StructureDamage)));
        }
        var left = Math.Max(0, target.Integrity!.Value - damage);
        if (damage > 0)
        {
            var map = s.State.Arena!.Instance!; var updated = target with { Integrity = left, Active = left > 0 };
            s.State = s.State with { Arena = s.State.Arena with { Instance = map with { DynamicEntities = [.. map.DynamicEntities.Where(e => e.Id != target.Id), updated], GeometryRevision = checked(map.GeometryRevision + (left > 0 ? 0 : 1)) } } };
        }
        s.Event("object_struck", actor, message: !hit ? $"Não acertou {target.Name} em cheio." : left > 0 ? $"Atingiu {target.Name}." : $"{target.Name} foi destruído.", details: new(0, s.CommandId, s.Time, "object_struck", Natural: natural, AttackTotal: total, Hit: hit));
    }
}
