using Dualidade.Domain;

namespace Dualidade.Rules;

// Fecha num lugar só os bônus de atributo que o sistema refaz sozinho: peça vestida, depois implante, depois o HP que veio com a CON.
// O HP segue o contrato de sempre da CON temporária: o déficit fica o mesmo, ninguém ressuscita e a Trwanie continua congelando o HP.
public static class AttributeBonusRules
{
    public static CampaignState Settle(CampaignState before, CampaignState state)
    {
        var next = CyberneticsRules.Settle(before, EquipmentAttributeRules.Settle(state)); List<CharacterRecord>? characters = null;
        for (var i = 0; i < next.Characters.Count; i++)
        {
            if (next.Characters[i].Sheet is not { } sheet || state.Characters.FirstOrDefault(c => c.Id == next.Characters[i].Id)?.Sheet is not { } old || ReferenceEquals(old, sheet)) continue;
            // Peça e implante mudam juntos e o HP é conferido uma vez, no total: a ordem das contas não derruba ninguém.
            var settled = Vitality(old, sheet); if (ReferenceEquals(settled, sheet)) continue;
            characters ??= [.. next.Characters]; characters[i] = characters[i] with { Sheet = settled };
        }
        return characters is null ? next : SurvivalRules.Settle(state, next with { Characters = characters });
    }

    // Com o HP congelado pela Trwanie só o máximo muda, na hora. A técnica acerta o teto antes da dívida quando termina (§28, D07).
    public static SheetState Vitality(SheetState before, SheetState after)
    {
        var old = after.Resources?.Health?.LastMaximum ?? SheetRules.HpMaximum(before); var maximum = SheetRules.HpMaximum(after);
        if (after.Resources is not null)
        {
            // A soma pode mudar e o máximo não, quando a neutralização cobre a diferença: o vínculo ainda precisa ser conferido.
            if (old == maximum && TrwanieMaximumRules.Links(after).Length == 0) return after;
            var settled = EnergyRules.Reconcile(before, after, temporaryConstitution: true);
            return settled.IsSuccess ? settled.Value! : throw new InvalidOperationException(settled.Error);
        }
        return old != maximum && after.CurrentHp is > 0 and var hp ? after with { CurrentHp = Math.Max(0, Math.Min(maximum, hp + maximum - old)) } : after;
    }

    // O que o encontro encerrado leva embora, como um implante ligado, sai do teto de quem está congelado antes de a dívida entrar.
    public static CampaignState BeforeEncounterEnd(CampaignState state, Encounter e)
    {
        var over = state with { Encounters = [.. state.Encounters!.Select(x => x.Id == e.Id ? e with { Ended = true } : x)] }; var settled = CyberneticsRules.Settle(over, EquipmentAttributeRules.Settle(over));
        // O corpo sai limpo junto: recalcular com o implante ainda ligado desfaria o acerto e cobraria tudo de novo depois.
        return state with
        {
            Cybernetics = settled.Cybernetics,
            Characters = [.. state.Characters.Select((c, i) => c.Sheet is { Resources.Health.Frozen: true } old && settled.Characters[i].Sheet is { } next && !ReferenceEquals(old, next)
                ? c with { Sheet = Vitality(old, next) } : c)]
        };
    }
}
