using Dualidade.Domain;

namespace Dualidade.Rules;

public enum ResurgenceDamageTarget
{
    Body,     // HP efetivamente perdido, depois do acerto e da mitigação.
    Structure // Dano efetivo resolvido contra a Máscara ou a Auréola, ainda não convertido em integridade.
}

// D09-185, parecer de 25/12/2026. Só a conta e a transição da ficha: nenhum golpe do combate chama isto ainda,
// porque a ativação do Ressurgimento continua bloqueada e há perguntas de regra em aberto na documentação.
public static class ResurgenceIntegrityRules
{
    public static readonly ResurgenceWear Default = new(.25m, 10);
    public const decimal IntegrityPerLevel = 100;
    // Limites técnicos do ajuste, não balanceamento.
    public const decimal MaximumBodyFraction = 100, MaximumDirectedMultiplier = 1_000;
    // Sobra de divisão não exata, como um terço, não pode segurar a estrutura de pé depois de tudo consumido.
    // A tolerância acompanha a integridade inicial e fica perto do limite do decimal: integridade pequena, mas real, continua valendo.
    public static decimal Residue(decimal initialIntegrity) =>
        Math.Min(initialIntegrity * .000001m, initialIntegrity * .000000000000000000000001m + .0000000000000000000000001m);

    public static bool Valid(ResurgenceWear? wear) => wear is
    { BodyFraction: > 0 and <= MaximumBodyFraction, DirectedMultiplier: > 0 and <= MaximumDirectedMultiplier };

    // O nível é o original do personagem, nunca o do ápice.
    public static decimal Maximum(int originalLevel) => IntegrityPerLevel * originalLevel;

    // Perda teórica, antes de limitar ao que resta. hpBefore é o HP disponível antes do golpe e só conta para o corpo.
    public static Result<decimal> Loss(ResurgenceDamageTarget target, decimal damage, decimal hpBefore, decimal hpMaximum,
        decimal integrityMaximum, ResurgenceWear? wear = null)
    {
        var used = wear ?? Default;
        if (!Enum.IsDefined(target) || damage < 0 || hpMaximum <= 0 || integrityMaximum <= 0 || !Valid(used))
            return Result<decimal>.Fail("invalid_resurgence_integrity_damage");
        try
        {
            // A divisão fica por último: a fração não perde precisão antes da hora, e nada é arredondado por golpe.
            return Result<decimal>.Success(target == ResurgenceDamageTarget.Body
                ? used.BodyFraction * integrityMaximum * Math.Min(damage, Math.Max(0, hpBefore)) / hpMaximum
                : used.BodyFraction * used.DirectedMultiplier * integrityMaximum * damage / hpMaximum);
        }
        catch (OverflowException) { return Result<decimal>.Fail("numeric_overflow"); }
    }

    // hpMaximum é o da ficha de ápice, informado por quem resolveu o golpe. HP não muda aqui, e curar HP não devolve integridade.
    public static Result<SheetState> Damage(SheetState sheet, string encounterId, ResurgenceDamageTarget target, decimal damage,
        decimal hpBefore, decimal hpMaximum, MasteryDefinition[]? definitions = null)
    {
        if (sheet.Resurgence is not { RemainingIntegrity: > 0 } use || use.EncounterId != encounterId)
            return Result<SheetState>.Fail("resurgence_not_active");
        var loss = Loss(target, damage, hpBefore, hpMaximum, use.InitialIntegrity, use.Wear);
        if (!loss.IsSuccess) return Result<SheetState>.Fail(loss.Error!);
        if (loss.Value == 0)
            return Result<SheetState>.Success(sheet);
        return RacialResurgenceRules.DamageIntegrity(sheet, encounterId,
            use.RemainingIntegrity - loss.Value < Residue(use.InitialIntegrity) ? use.RemainingIntegrity : loss.Value, definitions);
    }
}
