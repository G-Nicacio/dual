using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules;

// Declaração autorizada pelo transporte. A lista autoritativa do cilindro
// nunca vem do cliente. Escolhas são registradas antes de qualquer compromisso.
public static class StrahlVariantWindowRules
{
    public const string Kind = "strahl-variant";
    private static readonly CombatAttack DefenseAttack = new("variant", "Strahl", "", "", AttributeKind.Will, [], Melee: false, ParryCompatible: false);
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private static string WindowId(Guid declaration, int index) => Hash($"{declaration:N}:variant:{index}");
    private static string Approval(CampaignState state, StrahlVariantPrepared p, Guid actor) => Hash(JsonSerializer.Serialize(new
    {
        p.Variant.Kind,
        p.Variant.ReferenceCost,
        p.Variant.Amplified,
        p.Variant.Payment.OwnCost,
        p.Variant.Damage,
        p.Variant.AccuracyBonus,
        p.Variant.Proximity,
        p.Attack.MasteryRank,
        p.Targets,
        p.Before,
        Distances = p.Targets.Select(id => StrahlTalentRules.Distance(state, p.Encounter, actor, id)).ToArray()
    }));
    private static CampaignState Clear(CampaignState state, Encounter e) => state with
    {
        Encounters = state.Encounters!.Select(x => x.Id == e.Id ? x with { Pending = null } : x).ToArray()
    };
    private static Result<bool> ValidateDrain(StrahlVariantPrepared p, string[]? parcels)
    {
        if (p.Attack.Area) return parcels is null ? Result<bool>.Success(true) : Result<bool>.Fail("healing_allocation_required");
        var health = p.Before.Resources!.Health!;
        var eligible = (health.Parcels ?? []).Where(x => x.Remaining > 0 && (x.Restrictions & (HealingRestriction.NoCure | HealingRestriction.MasterDecision)) == 0).Select(x => x.Id).ToArray();
        if (p.Before.CurrentHp < SheetRules.HpMaximum(p.Before) && health.RequiresArbitration) return Result<bool>.Fail("ledger_policy_pending");
        if (parcels is null)
            return p.Before.CurrentHp < SheetRules.HpMaximum(p.Before) && eligible.Length > 0
                ? Result<bool>.Fail("healing_allocation_required") : Result<bool>.Success(true);
        return parcels.Length > 0 && parcels.Distinct().Count() == parcels.Length && parcels.All(eligible.Contains)
            ? Result<bool>.Success(true) : Result<bool>.Fail("healing_allocation_required");
    }
    public static Result<StrahlVariantPrepared> Preview(CampaignState state, Encounter e, CombatChange c, bool controllerPreview = false, SpatialScene? perceivedScene = null)
    {
        if (c.ActorId is not { } actor || c.Variant is not { Definition: not null } declaration || c.TargetId is not null
            || c.AttackId is not null || c.Defense != DefenseChoice.None || c.AuthorizeFirstEcho || c.Salvo is not null
            || c.SalvoWindowId is not null || c.VariantWindowId is not null || c.RegionId is not null || c.ParcelIds is not null)
            return Result<StrahlVariantPrepared>.Fail("invalid_strahl_variant");
        if (!(e.Participants.FirstOrDefault(p => p.Profile.CharacterId == actor)?.Profile.StrahlVariants ?? []).Contains(declaration.Definition))
            return Result<StrahlVariantPrepared>.Fail("strahl_variant_not_learned");
        var bound = StrahlVariantCombatRules.Bind(state, actor, declaration.Definition);
        if (!bound.IsSuccess) return Result<StrahlVariantPrepared>.Fail(bound.Error!);
        var prepared = StrahlVariantCombatRules.Prepare(state, state.Revision, e.Id, actor, declaration.Definition, declaration.TargetId, declaration.Aim, c.StrahlAmplified, controllerPreview, perceivedScene);
        if (!prepared.IsSuccess) return prepared;
        var drain = ValidateDrain(prepared.Value!, declaration.DrainParcels);
        return drain.IsSuccess ? prepared : Result<StrahlVariantPrepared>.Fail(drain.Error!);
    }
    private static bool ValidWindow(PendingResolution pending) => pending is { Kind: Kind, StrahlVariant: { } v }
        && v.Declaration is { Definition: not null } && v.Targets is not null && v.Choices is not null
        && v.Targets.Length == v.Choices.Length && v.Targets.Distinct().Count() == v.Targets.Length
        && v.TargetIndex >= 0 && v.TargetIndex < v.Targets.Length && v.Targets[v.TargetIndex] == pending.ReactorId
        && pending.Plan.TargetId == pending.ReactorId && pending.Plan.Id == WindowId(v.DeclarationId, v.TargetIndex);
    public static Result<bool> ValidateChoice(CampaignState state, Encounter e, PendingResolution pending, DefenseChoice choice)
    {
        if (!ValidWindow(pending)) return Result<bool>.Fail("reaction_window_unavailable");
        return CombatAttackResolution.ValidateDefenseForAttack(state, e, pending, choice, DefenseAttack);
    }
    public static Result<bool> ValidateResponse(CampaignState state, Encounter e, CombatChange c)
    {
        if (e.Pending is not { } pending || pending.ReactorId != c.ActorId || pending.Plan.Id != c.VariantWindowId
            || c.Variant is not null || c.Salvo is not null || c.SalvoWindowId is not null || c.TargetId is not null
            || c.AttackId is not null || c.StrahlAmplified || c.AuthorizeFirstEcho || c.ParcelIds is not null)
            return Result<bool>.Fail("reaction_window_unavailable");
        return ValidateChoice(state, e, pending, c.Defense);
    }
    private static PendingResolution? Next(CampaignState state, Encounter e, Guid actor, PendingStrahlVariant v)
    {
        for (var i = v.TargetIndex; i < v.Targets.Length; i++)
        {
            var target = v.Targets[i];
            var pending = new PendingResolution(new(WindowId(v.DeclarationId, i), actor, target, Unanswered: TalentManeuvers.Checkmated(e, actor, target)), target, Kind,
                StrahlVariant: v with { TargetIndex = i });
            if (new[] { DefenseChoice.Dodge, DefenseChoice.Block, DefenseChoice.HalfBlock }.Any(d => ValidateChoice(state, e, pending, d).IsSuccess) || TrwanieCombatRules.CanReactivate(state, e, pending) || ReactionPriorityRules.HasThird(state, e, pending))
                return pending;
        }
        return null;
    }
    private static Result<CampaignState> Persist(CampaignState state, Encounter e, Guid command, PendingResolution pending, string kind, Guid actor)
    {
        var session = new CombatSession(state, e with { Pending = pending }, command, null);
        session.Event(kind, actor, message: "Escolha persistida antes do compromisso; nenhum recurso gasto.");
        return Result<CampaignState>.Success(session.Finish());
    }
    private static Result<CampaignState> Resolve(CampaignState state, Encounter e, Guid command, Guid actor, PendingStrahlVariant v, DiceRoll[]? physical)
        => StrahlVariantCombatRules.Resolve(state, state.Revision, command, e.Id, actor, v.Declaration.Definition, v.Declaration.TargetId,
            v.Declaration.Aim, v.Targets.Select((id, i) => (id, i)).ToDictionary(pair => pair.id, pair => v.Choices[pair.i]),
            v.Amplified, v.Declaration.DrainParcels, physical);
    public static Result<CampaignState> Begin(CampaignState state, Encounter e, Guid command, CombatChange c)
    {
        if (command == Guid.Empty || (e.Events ?? []).Any(x => x.CommandId == command)) return Result<CampaignState>.Fail("combat_command_already_applied");
        var prepared = Preview(state, e, c);
        if (!prepared.IsSuccess) return Result<CampaignState>.Fail(prepared.Error!);
        var p = prepared.Value!;
        var actor = c.ActorId!.Value;
        var declaration = c.Variant! with { DrainParcels = c.Variant!.DrainParcels?.ToArray() };
        var v = new PendingStrahlVariant(command, declaration, c.StrahlAmplified, Approval(state, p, actor), p.Targets.ToArray(), new DefenseChoice[p.Targets.Length], 0);
        var next = Next(state, e, actor, v);
        if (next is null) return Resolve(state, e, command, actor, v, c.PhysicalRolls);
        if (c.PhysicalRolls is not null) return Result<CampaignState>.Fail("invalid_physical_rolls");
        return Persist(state, e, command, next, "strahl_variant_declared", actor);
    }
    public static Result<CampaignState> Respond(CampaignState state, Encounter e, Guid command, CombatChange c)
    {
        if (command == Guid.Empty || (e.Events ?? []).Any(x => x.CommandId == command)) return Result<CampaignState>.Fail("combat_command_already_applied");
        var valid = ValidateResponse(state, e, c);
        if (!valid.IsSuccess) return Result<CampaignState>.Fail(valid.Error!);
        var pending = e.Pending!;
        var v = pending.StrahlVariant!;
        var actor = pending.Plan.ActorId;
        var clean = Clear(state, e);
        var prepared = Preview(clean, e, new(CombatAction.DeclareStrahlVariant, ActorId: actor, Variant: v.Declaration, StrahlAmplified: v.Amplified));
        if (!prepared.IsSuccess || Approval(clean, prepared.Value!, actor) != v.Approval)
            return Result<CampaignState>.Fail("strahl_variant_resolution_unavailable");
        var choices = v.Choices.ToArray();
        choices[v.TargetIndex] = c.Defense;
        v = v with { Choices = choices, TargetIndex = v.TargetIndex + 1 };
        var next = Next(clean, e, actor, v);
        if (next is not null)
        {
            if (c.PhysicalRolls is not null) return Result<CampaignState>.Fail("invalid_physical_rolls");
            return Persist(state, e, command, next, "strahl_variant_defense_selected", pending.ReactorId);
        }
        var resolved = Resolve(clean, e, command, actor, v, c.PhysicalRolls);
        return resolved.IsSuccess || resolved.Error == "invalid_physical_rolls" ? resolved : Result<CampaignState>.Fail("strahl_variant_resolution_unavailable");
    }
}
