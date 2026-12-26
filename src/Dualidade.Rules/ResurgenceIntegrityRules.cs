using Dualidade.Domain;

namespace Dualidade.Rules;

public enum ResurgenceDamageTarget
{
    Body,     // HP efetivamente perdido, depois do acerto e da mitigação.
    Structure // Dano efetivo resolvido contra a Máscara ou a Auréola, ainda não convertido em integridade.
}

// D09-185, pareceres de 25 e 26/12/2026. A ativação do Ressurgimento continua bloqueada em jogo.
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

    // Corpo e estrutura atingidos pelo mesmo golpe somam. HP não muda aqui, e curar HP não devolve integridade.
    public static Result<SheetState> Damage(SheetState sheet, string encounterId, decimal body, decimal structure, decimal hpBefore)
    {
        if (sheet.Resurgence is not { RemainingIntegrity: > 0 } use || use.EncounterId != encounterId)
            return Result<SheetState>.Fail("resurgence_not_active");
        // O HP máximo atual não serve de substituto: ele pode ter mudado depois da ativação.
        if (use.HpReference is not { } reference)
            return Result<SheetState>.Fail("resurgence_reference_missing");
        var corporal = Loss(ResurgenceDamageTarget.Body, body, hpBefore, reference, use.InitialIntegrity, use.Wear);
        if (!corporal.IsSuccess) return Result<SheetState>.Fail(corporal.Error!);
        var directed = Loss(ResurgenceDamageTarget.Structure, structure, hpBefore, reference, use.InitialIntegrity, use.Wear);
        if (!directed.IsSuccess) return Result<SheetState>.Fail(directed.Error!);
        // Cada parcela é limitada antes da soma, que assim não estoura; o que passa do que resta não muda nada.
        var loss = Math.Min(corporal.Value, use.RemainingIntegrity) + Math.Min(directed.Value, use.RemainingIntegrity);
        if (loss == 0) return Result<SheetState>.Success(sheet);
        var remaining = use.RemainingIntegrity - loss < Residue(use.InitialIntegrity) ? 0 : use.RemainingIntegrity - loss;
        return Result<SheetState>.Success(sheet with { Resurgence = use with { RemainingIntegrity = remaining, AwaitingAwakening = remaining == 0 } });
    }

    // Fecha o golpe já resolvido na mesma transação: before é a ficha antes dele, after já traz a perda de HP.
    // body é o HP perdido ou, sob Trwanie, o dano adiado. Custo e autoinfligido não entram.
    internal static Result<SheetState> Settle(SheetState before, SheetState after, decimal body, decimal structure = 0)
    {
        if (before.Resurgence is not { RemainingIntegrity: > 0 } use || before.Resources?.Health is not { } prior || prior.Life == LifeState.Dead
            || body <= 0 && structure <= 0)
            return Result<SheetState>.Success(after);
        // Dano adiado conta inteiro no recebimento; o pagamento não passa por aqui.
        var worn = Damage(after, use.EncounterId, body, structure, prior.Frozen ? body : before.CurrentHp ?? 0);
        if (!worn.IsSuccess || !worn.Value!.Resurgence!.AwaitingAwakening) return worn;
        // Ninguém decidiu ainda para onde vai a dívida de Trwanie quando a forma acaba. Recusar o golpe não perde nem inventa nada.
        if (after.Resources!.Health!.Frozen) return Result<SheetState>.Fail("resurgence_break_under_trwanie_requires_decision");
        var health = after.Resources.Health;
        // A quebra prevalece sobre a morte pelo mesmo golpe. Quem já estava caído e não morreu agora segue o retorno comum.
        if (health.Life != LifeState.Dead && !(health.Life == LifeState.Dying && prior.Life == LifeState.Alive)) return worn;
        var journal = health.Journal is { Length: > 0 } facts ? [.. facts[..^1], facts[^1] with { Life = LifeState.Alive }] : health.Journal;
        return Result<SheetState>.Success(VitalJournal.Add(worn.Value with
        {
            CurrentHp = 1,
            Resources = after.Resources with { Health = health with { Life = LifeState.Alive, DeathFailures = 0, RequiresArbitration = true, Journal = journal } }
        }, new("resurgence-break", VitalCause.Resurgence, -1, LifeState.Alive)));
    }
}
