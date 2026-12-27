using Dualidade.Domain;
using System.Text.Json;
namespace Dualidade.Rules;

public static class RacialMundaneRules
{
    public static SpatialEntity? Find(CampaignState state, string id) => state.Arena?.Instance?.DynamicEntities.SingleOrDefault(en => en.Id == id && SpatialService.Enabled(en) && en.Integrity is > 0 && (en.Properties ?? []).Contains("mundane") && en.Rupture is { Consumed: false } && CurrentItem(state, en));
    public static Result<SpatialEntity> BindItemApproval(CampaignState state, Encounter e, SpatialEntity entity, string itemId)
    {
        var item = (state.Assets?.Items ?? []).SingleOrDefault(i => i.Id == itemId && i.Quantity == 1 && !InventoryRules.IsDestroyed(i));
        var owner = item is null ? null : e.Participants.SingleOrDefault(p => p.Profile.CharacterId == item.OwnerCharacterId);
        var navigation = owner is null ? null : state.Arena?.Instance?.Profiles.SingleOrDefault(p => p.CharacterId == item!.OwnerCharacterId);
        if (item is null || owner is null || navigation is null || RacialCapabilityRules.Materialized(state, itemId) is not null
            || InventoryRules.EffectiveIntegrity(item) is not { } integrity || integrity <= 0 || entity.Rupture!.MaximumIntegrity < integrity
            || SpatialService.Distance(owner.Profile.Position, navigation.Body, entity.Position, entity.Body) > state.Arena!.Instance!.Definition.Settings.Tolerance)
            return Result<SpatialEntity>.Fail("mundane_item_requires_approval");
        return Result<SpatialEntity>.Success(entity with
        {
            Integrity = integrity,
            Rupture = entity.Rupture with
            { ItemFingerprint = JsonSerializer.Serialize(item), OwnerPosition = owner.Profile.Position }
        });
    }
    private static bool CurrentItem(CampaignState state, SpatialEntity entity)
    {
        if (entity.Rupture?.ItemId is not { } id) return true;
        var item = (state.Assets?.Items ?? []).SingleOrDefault(i => i.Id == id);
        var e = state.Arena?.Instance is { } map ? CombatEngine.Find(state, map.EncounterId) : null;
        return item is not null && JsonSerializer.Serialize(item) == entity.Rupture.ItemFingerprint
            && InventoryRules.EffectiveIntegrity(item) == entity.Integrity
            && e?.Participants.SingleOrDefault(p => p.Profile.CharacterId == item.OwnerCharacterId)?.Profile.Position == entity.Rupture.OwnerPosition;
    }
    public static Result<RacialCapabilityQuote> Prepare(CampaignState state, Encounter e, CombatChange c, ManifestationDefinition d, decimal cost)
    {
        var r = c.Racial!; var sheet = CombatValidation.Sheet(state, c.ActorId!.Value);
        var target = r.EntityId is { } id ? Find(state, id) : null;
        if (r != new RacialCapabilityRequest(r.Definition, EntityId: r.EntityId) || c.TargetId is not null || target is null || !ArenaRules.Attached(state, e)
            || CombatMath.Mastery(sheet, d.Access.MasteryId) < 5 || !ArenaRules.EntityValid(target)) return Result<RacialCapabilityQuote>.Fail("racial_structure_unavailable");
        var scene = PerceptionService.Scene(state, e); var actor = scene.Tokens.Single(t => t.CharacterId == c.ActorId);
        if (SpatialService.Distance(actor.Position, actor.Body, target.Position, target.Body) > scene.Settings.Tolerance) return Result<RacialCapabilityQuote>.Fail("racial_structure_unavailable");
        return Result<RacialCapabilityQuote>.Success(new(state, d, CombatCost.Main, cost, 0));
    }
    public static void Resolve(CombatSession s, CombatChange c, ManifestationDefinition d)
    {
        var target = Find(s.State, c.Racial!.EntityId!)!; var approval = target.Rupture!; var actor = c.ActorId!.Value;
        var natural = s.Dice.Draw(20); var total = natural + CombatMath.Mod(s.Sheet(actor), AttributeKind.Will) + CombatMath.Mastery(s.Sheet(actor), d.Access.MasteryId) + RacialCapabilityRules.TestBonus(s.Sheet(actor), RacialCapabilityKind.Rozbicie) + RacialTalents.Value(s.State, s.Sheet(actor), TalentEffectKind.RuptureBonus);
        var success = total >= approval.Difficulty;
        var integrity = success ? 0 : Math.Max(0, target.Integrity!.Value - approval.MaximumIntegrity * .25m);
        if (approval.ItemId is { } itemId)
        {
            var amount = target.Integrity!.Value - integrity;
            if (amount > 0) s.ApplyAsset(new(AssetAction.WearItem, Id: itemId, Amount: amount, Reason: "Rozbicie: arbitragem mundana " + approval.Id));
        }
        var map = s.State.Arena!.Instance!;
        s.State = s.State with
        {
            Arena = s.State.Arena with
            {
                Instance = map with
                {
                    GeometryRevision = checked(map.GeometryRevision + 1),
                    DynamicEntities = map.DynamicEntities.Select(en => en.Id == target.Id ? en with { Integrity = integrity, Active = integrity > 0, Rupture = approval with { Consumed = true } } : en).ToArray()
                }
            }
        };
        s.Event("racial_mundane_rupture", actor, message: "Tentativa mundana arbitrada resolvida; fonte e motivo preservados no registro reservado.", details: new(0, s.CommandId, s.Time, "racial_mundane_rupture", Natural: natural, AttackTotal: total, Hit: success));
    }
}
