using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Unverified: o motor não fixa o preço, que vem da política aprovada na campanha ou depende da cena. Não é o mesmo que possível nem impossível.
public enum RacialPaymentStatus { Possible, Impossible, Unverified }
// HpCost só aparece quando a Energy não basta e o próprio motor completa com vida; Lethal é o disparo que custa a vida de quem o faz.
public sealed record RacialPayment(RacialAbility Ability, string Name, RacialPaymentStatus Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? EnergyCost = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] decimal HpCost = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Lethal = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Reason = null);

// D09-114: pergunta ao pagamento do motor se a ficha consegue ativar a capacidade uma vez. Só lê, e não substitui forma, definição nem perfil de combate.
public static class RacialPaymentCheck
{
    public static RacialPayment Of(SheetState sheet, RacialAbility ability)
    {
        var name = RacialKnowledgeRules.Name(ability);
        // Passivas: não há o que pagar.
        if (ability is RacialAbility.Instinct or RacialAbility.Flight)
            return new(ability, name, RacialPaymentStatus.Possible, 0);
        EnergyPolicy? policy = ability switch
        {
            RacialAbility.Strahl => StrahlRules.ReferencePolicy,
            RacialAbility.Trwanie => TrwanieCombatRules.ReferencePolicy,
            RacialAbility.Hartowanie => HartowanieFixtureRules.Prepare(0).Value!.Activation,
            _ => null
        };
        if (policy is null || sheet.Resources is null || sheet.CurrentEnergy is null)
            return new(ability, name, RacialPaymentStatus.Unverified);
        var paid = ability == RacialAbility.Strahl ? StrahlRules.Payment(sheet, policy, 0) : EnergyRules.Pay(sheet, [policy], false, 0);
        var cost = EnergyRules.KnownCost(sheet, policy);
        // Só falta de Energy ou de vazão prova que não dá; qualquer outra recusa pede resolução antes de afirmar.
        return !paid.IsSuccess ? new(ability, name, paid.Error is "insufficient_energy" or "energy_limit_exceeded" ? RacialPaymentStatus.Impossible : RacialPaymentStatus.Unverified, cost, Reason: paid.Error)
            : new(ability, name, RacialPaymentStatus.Possible, cost, paid.Value!.VitalCost, paid.Value.VitalCost > 0 && paid.Value.VitalCost >= sheet.CurrentHp);
    }
}
