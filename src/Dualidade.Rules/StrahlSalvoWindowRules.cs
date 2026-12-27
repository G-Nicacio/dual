using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dualidade.Domain;

namespace Dualidade.Rules;

// Escolhas defensivas persistem antes do compromisso. Não existe débito ou impacto intermediário.
// Declaração é arbitragem explícita do mestre neste recorte; autorização do transporte é separada.
public static class StrahlSalvoWindowRules
{
    public const string Kind = "strahl-salvo";
    private static readonly CombatAttack DefenseAttack = new("salvo", "Salva", "", "", AttributeKind.Will, [], Melee: false, ParryCompatible: false);
    private static string WindowId(Guid declaration, int index) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{declaration:N}:salvo:{index}")));
    private static string Approval(StrahlSalvoPrepared p) => JsonSerializer.Serialize(new
    {
        p.Salvo.Kind,
        p.Salvo.Targets,
        p.Salvo.ReferenceCost,
        p.Salvo.Amplified,
        p.Salvo.Payment.OwnCost,
        Uses = p.Salvo.Amplified ? p.Before.Talents.Select(t => new { t.DefinitionId, t.RemainingUses }).ToArray() : null
    });
    private static CampaignState Clear(CampaignState state, Encounter e) => state with
    {
        Encounters = state.Encounters!.Select(x => x.Id == e.Id ? x with { Pending = null } : x).ToArray()
    };
    public static Result<StrahlSalvoPrepared> Preview(CampaignState state, Encounter e, CombatChange c, bool controllerPreview = false, SpatialScene? perceivedScene = null)
    {
        if (c.ActorId is not { } actor || c.Salvo is not { Definition: not null, Targets: { Length: > 0 } } salvo
            || c.TargetId is not null || c.AttackId is not null || c.Defense != DefenseChoice.None || c.AuthorizeFirstEcho
            || c.SalvoWindowId is not null || c.RegionId is not null)
            return Result<StrahlSalvoPrepared>.Fail("invalid_strahl_salvo");
        if (!(e.Participants.FirstOrDefault(p => p.Profile.CharacterId == actor)?.Profile.StrahlSalvos ?? []).Contains(salvo.Definition))
            return Result<StrahlSalvoPrepared>.Fail("strahl_salvo_not_learned");
        return StrahlSalvoCombatRules.Prepare(state, state.Revision, e.Id, actor, salvo.Definition, salvo.Targets, c.StrahlAmplified, controllerPreview, perceivedScene);
    }
    private static bool ValidWindow(PendingResolution pending) => pending is { Kind: Kind, StrahlSalvo: { } salvo }
        && salvo.Declaration is { Definition: not null, Targets: { Length: > 0 } targets }
        && salvo.Choices is not null && salvo.Choices.Length == targets.Length && salvo.BeamIndex >= 0 && salvo.BeamIndex < targets.Length
        && targets[salvo.BeamIndex] == pending.ReactorId && pending.Plan.TargetId == pending.ReactorId
        && pending.Plan.Id == WindowId(salvo.DeclarationId, salvo.BeamIndex);
    private static int Reserved(PendingStrahlSalvo salvo, Guid reactor) => Enumerable.Range(0, salvo.BeamIndex)
        .Count(i => salvo.Declaration.Targets[i] == reactor && salvo.Choices[i] != DefenseChoice.None);
    public static Result<bool> ValidateChoice(CampaignState state, Encounter e, PendingResolution pending, DefenseChoice choice)
    {
        if (!ValidWindow(pending)) return Result<bool>.Fail("reaction_window_unavailable");
        if (choice != DefenseChoice.None)
        {
            var reactor = CombatValidation.Participant(e, pending.ReactorId);
            if (Reserved(pending.StrahlSalvo!, pending.ReactorId) >= reactor.ReactionLimit - reactor.ReactionsUsed)
                return Result<bool>.Fail("combat_reaction_unavailable");
        }
        return CombatAttackResolution.ValidateDefenseForAttack(state, e, pending, choice, DefenseAttack);
    }
    public static Result<bool> ValidateResponse(CampaignState state, Encounter e, CombatChange c)
    {
        if (e.Pending is not { } pending || pending.ReactorId != c.ActorId || pending.Plan.Id != c.SalvoWindowId
            || c.Salvo is not null || c.AttackId is not null || c.TargetId is not null || c.StrahlAmplified || c.AuthorizeFirstEcho)
            return Result<bool>.Fail("reaction_window_unavailable");
        return ValidateChoice(state, e, pending, c.Defense);
    }
    // O índice e os demais alvos nunca são enviados na janela do jogador; só um ID opaco.
    private static PendingResolution? Next(CampaignState state, Encounter e, Guid actor, PendingStrahlSalvo salvo)
    {
        for (var i = salvo.BeamIndex; i < salvo.Declaration.Targets.Length; i++)
        {
            var reactor = salvo.Declaration.Targets[i];
            var pending = new PendingResolution(new(WindowId(salvo.DeclarationId, i), actor, reactor, Unanswered: TalentManeuvers.Checkmated(e, actor, reactor)), reactor, Kind,
                StrahlSalvo: salvo with { BeamIndex = i });
            if (new[] { DefenseChoice.Dodge, DefenseChoice.Block, DefenseChoice.HalfBlock }.Any(d => ValidateChoice(state, e, pending, d).IsSuccess) || TrwanieCombatRules.CanReactivate(state, e, pending) || ReactionPriorityRules.HasThird(state, e, pending))
                return pending;
        }
        return null;
    }
    private static Result<CampaignState> Persist(CampaignState state, Encounter e, Guid command, PendingResolution pending, string kind, Guid actor)
    {
        var s = new CombatSession(state, e with { Pending = pending }, command, null);
        s.Event(kind, actor, message: "Escolha persistida antes do compromisso; nenhum recurso gasto.");
        return Result<CampaignState>.Success(s.Finish());
    }
    public static Result<CampaignState> Begin(CampaignState state, Encounter e, Guid command, CombatChange c)
    {
        if (command == Guid.Empty || (e.Events ?? []).Any(x => x.CommandId == command)) return Result<CampaignState>.Fail("combat_command_already_applied");
        var prepared = Preview(state, e, c);
        if (!prepared.IsSuccess) return Result<CampaignState>.Fail(prepared.Error!);
        var p = prepared.Value!;
        var actor = c.ActorId!.Value;
        var salvo = new PendingStrahlSalvo(command, new(c.Salvo!.Definition, p.Salvo.Targets.ToArray()), c.StrahlAmplified, Approval(p),
            new DefenseChoice[p.Salvo.Targets.Length], 0);
        var next = Next(state, e, actor, salvo);
        if (next is null)
            return StrahlSalvoCombatRules.Resolve(state, state.Revision, command, e.Id, actor, salvo.Declaration.Definition,
                salvo.Declaration.Targets, salvo.Choices, salvo.Amplified, c.PhysicalRolls);
        if (c.PhysicalRolls is not null) return Result<CampaignState>.Fail("invalid_physical_rolls");
        return Persist(state, e, command, next, "strahl_salvo_declared", actor);
    }
    public static Result<CampaignState> Respond(CampaignState state, Encounter e, Guid command, CombatChange c)
    {
        if (command == Guid.Empty || (e.Events ?? []).Any(x => x.CommandId == command)) return Result<CampaignState>.Fail("combat_command_already_applied");
        var valid = ValidateResponse(state, e, c);
        if (!valid.IsSuccess) return Result<CampaignState>.Fail(valid.Error!);
        var pending = e.Pending!;
        var salvo = pending.StrahlSalvo!;
        var actor = pending.Plan.ActorId;
        var clean = Clear(state, e);
        // Revalidação autoritativa sem a própria janela. Nada foi comprometido até aqui.
        var prepared = Preview(clean, e, new(CombatAction.DeclareStrahlSalvo, ActorId: actor, Salvo: salvo.Declaration, StrahlAmplified: salvo.Amplified));
        if (!prepared.IsSuccess || Approval(prepared.Value!) != salvo.PaymentApproval)
            return Result<CampaignState>.Fail("strahl_salvo_resolution_unavailable");
        var choices = salvo.Choices.ToArray();
        choices[salvo.BeamIndex] = c.Defense;
        var next = Next(clean, e, actor, salvo with { Choices = choices, BeamIndex = salvo.BeamIndex + 1 });
        if (next is not null)
        {
            if (c.PhysicalRolls is not null) return Result<CampaignState>.Fail("invalid_physical_rolls");
            return Persist(state, e, command, next, "strahl_salvo_defense_selected", pending.ReactorId);
        }
        var resolved = StrahlSalvoCombatRules.Resolve(clean, clean.Revision, command, e.Id, actor, salvo.Declaration.Definition,
            salvo.Declaration.Targets, choices, salvo.Amplified, c.PhysicalRolls);
        return resolved.IsSuccess || resolved.Error == "invalid_physical_rolls" ? resolved : Result<CampaignState>.Fail("strahl_salvo_resolution_unavailable");
    }
}
