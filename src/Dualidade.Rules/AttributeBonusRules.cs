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

    // Com o HP congelado pela Trwanie, a CON das peças espera o fim dela: mudar o máximo no meio mudaria o que foi congelado.
    // O mesmo vale quando a mudança pede decisão do mestre, como numa neutralização ativa. Os outros atributos seguem normais.
    public static SheetState Vitality(SheetState before, SheetState after)
    {
        var old = after.Resources?.Health?.LastMaximum ?? SheetRules.HpMaximum(before); var maximum = SheetRules.HpMaximum(after);
        if (old == maximum) return after;
        if (after.Resources is not { } resources) return after.CurrentHp is > 0 and var hp ? after with { CurrentHp = Math.Max(0, Math.Min(maximum, hp + maximum - old)) } : after;
        if (resources.Health?.Frozen == true) return KeepConstitution(before, after);
        var settled = EnergyRules.Reconcile(before, after, temporaryConstitution: true);
        return settled.IsSuccess ? settled.Value! : KeepConstitution(before, after);
    }
    private static SheetState KeepConstitution(SheetState before, SheetState after)
    {
        static bool Ours(AttributeModifier m) => m.Attribute == AttributeKind.Constitution
            && (m.Id.StartsWith(EquipmentAttributeRules.ModifierPrefix, StringComparison.Ordinal) || m.Id.StartsWith(CyberneticsRules.ModifierPrefix, StringComparison.Ordinal));
        AttributeModifier[] kept = [.. after.Modifiers.Where(m => !Ours(m)), .. before.Modifiers.Where(Ours)];
        // Igual ao que já estava: devolve a lista de antes, para a ficha não parecer editada a cada comando.
        if (kept.Length == before.Modifiers.Length && kept.All(before.Modifiers.Contains)) kept = before.Modifiers;
        return after with { Modifiers = kept };
    }
}
