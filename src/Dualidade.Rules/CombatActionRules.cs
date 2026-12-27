using Dualidade.Domain;

namespace Dualidade.Rules;

// Candidato puro para adaptadores de manifestação que já possuem custo de ação aprovado.
// Não interpreta ActionCost de texto livre, não autoriza atores nem confirma comandos.
public static class CombatActionRules
{
    public static Result<CampaignState> PrepareTurnAction(CampaignState original, long expectedRevision,
        string encounterId, Guid actorId, CombatCost cost, bool requiresBody = true, bool requiresSpeech = false)
    {
        if (original.Revision != expectedRevision) return Result<CampaignState>.Fail("stale_revision");
        if (!Enum.IsDefined(cost)) return Result<CampaignState>.Fail("invalid_combat_command");
        if (original.Table?.Paused == true) return Result<CampaignState>.Fail("session_paused");
        var matches = (original.Encounters ?? []).Where(e => e.Id == encounterId).ToArray();
        if (matches.Length != 1 || matches[0].Ended || !matches[0].Started || matches[0].RuleVersion != CombatEngine.Version)
            return Result<CampaignState>.Fail("encounter_unavailable");
        var encounter = matches[0];
        if (encounter.Pending is not null || encounter.DamageReroll is not null || encounter.RoundDue || original.Timeline?.Decision is not null
            || original.Timeline?.ActiveRestId is not null || original.Arena?.Instance?.Trajectory is not null)
            return Result<CampaignState>.Fail("combat_resolution_pending");
        if (encounter.Turn is not { } turn || turn.CharacterId != actorId)
            return Result<CampaignState>.Fail("not_your_turn");
        var participants = encounter.Participants.Where(p => p.Profile.CharacterId == actorId).ToArray();
        var characters = original.Characters.Where(c => c.Id == actorId).ToArray();
        if (participants.Length != 1 || characters.Length != 1 || characters[0].Sheet is not { } sheet || !CombatValidation.Living(sheet))
            return Result<CampaignState>.Fail("combat_action_impossible");
        var participant = TrwanieRules.Effective(sheet, participants[0]);
        if (requiresSpeech && CombatValidation.Restricted(participant, ActionRestriction.Speech))
            return Result<CampaignState>.Fail("combat_action_impossible");
        var valid = CombatValidation.Cost(turn, participant, cost, requiresBody);
        if (!valid.IsSuccess) return Result<CampaignState>.Fail(valid.Error!);
        var spent = Spend(turn, sheet, cost);
        return Result<CampaignState>.Success(original with
        {
            Characters = original.Characters.Select(c => c.Id == actorId ? c with { Sheet = spent.Sheet } : c).ToList(),
            Encounters = original.Encounters!.Select(e => e.Id == encounterId ? TalentManeuvers.Interleaved(e with { Turn = spent.Turn }, actorId) : e).ToArray()
        });
    }

    // Mesma mutação já usada por CombatSession após validação. Não realiza RNG ou pagamento.
    internal static (TurnState Turn, SheetState Sheet) Spend(TurnState turn, SheetState sheet, CombatCost cost) =>
        (turn with
        {
            MainAvailable = turn.MainAvailable && cost != CombatCost.Main,
            BonusAvailable = turn.BonusAvailable && cost != CombatCost.Bonus,
            // A ação normal sai primeiro; a somada pela cibernética só depois dela.
            ExtraMain = cost == CombatCost.Main && !turn.MainAvailable ? Math.Max(0, turn.ExtraMain - 1) : turn.ExtraMain,
            ExtraBonus = cost == CombatCost.Bonus && !turn.BonusAvailable ? Math.Max(0, turn.ExtraBonus - 1) : turn.ExtraBonus,
            Acted = true
        },
            sheet with { Resources = sheet.Resources! with { ActedThisRound = true, PassiveWindowRound = null } });
}
