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
    internal static Result<SheetState> Settle(SheetState before, SheetState after, decimal body, decimal time, decimal structure = 0)
    {
        if (before.Resurgence is not { RemainingIntegrity: > 0 } use || before.Resources?.Health is not { } prior || prior.Life == LifeState.Dead
            || body <= 0 && structure <= 0)
            return Result<SheetState>.Success(after);
        // Dano adiado conta inteiro no recebimento; o pagamento não passa por aqui.
        var worn = Damage(after, use.EncounterId, body, structure, prior.Frozen ? body : before.CurrentHp ?? 0);
        return !worn.IsSuccess || !worn.Value!.Resurgence!.AwaitingAwakening ? worn : Result<SheetState>.Success(Return(worn.Value, time, prior.Journal?.Length ?? 0));
    }

    // Parecer 03, 3.2 e 3.3: a quebra devolve a pessoa viva e inconsciente. Com HP restante e sem Trwanie, ela fica com o que tem.
    // Se o golpe a deixou sem HP, morta ou não, ou se Trwanie estava ativo, fica com exatamente 1. Quem morreu antes do golpe não chega aqui.
    // recorded é quantos fatos já existiam antes deste golpe. Eles são história e nunca mudam; quem quebra sem golpe passa todos.
    internal static SheetState Return(SheetState broken, decimal time, int recorded)
    {
        var health = broken.Resources!.Health!;
        if (!health.Frozen && broken.CurrentHp > 0) return broken;
        if (health.Frozen)
        {
            // Trwanie acaba junto e a dívida dele some. O registro fica, para ninguém cobrar depois nem repetir o mesmo impacto.
            var impacts = health.Trwanie?.Impacts ?? [];
            health = health with
            {
                Frozen = false,
                Trwanie = null,
                LastMaximum = SheetRules.HpMaximum(broken),
                TrwanieSettlements = [.. health.TrwanieSettlements ?? [], new("resurgence-break:" + broken.Resurgence!.CommandId.ToString("N"), time, health.Trwanie?.FrozenHp ?? broken.CurrentHp ?? 0,
                    impacts.Sum(i => i.Components.Sum(c => c.Amount)), 0, 0, SheetRules.HpMaximum(broken), impacts, false, health.Parcels, health.UnattributedDeficit, Discarded: true)]
            };
        }
        // O HP que falta para o máximo e não tem ferida registrada fica sem origem: nenhuma parcela é inventada.
        var owed = (health.Parcels ?? []).Sum(p => p.Remaining) + health.UnattributedDeficit;
        var missing = SheetRules.HpMaximum(broken) - 1;
        // Só o fato deste mesmo golpe deixa de contar como queda, porque a quebra veio antes dela. Queda de golpe anterior aconteceu e fica.
        var journal = health.Journal?.Select((fact, index) => index >= recorded && fact.Life is (LifeState.Dying or LifeState.Dead)
            ? fact with { Life = LifeState.Alive } : fact).ToArray();
        return VitalJournal.Add(broken with
        {
            CurrentHp = 1,
            Resources = broken.Resources with
            {
                Health = health with
                {
                    Life = LifeState.Alive,
                    DeathFailures = 0,
                    UnattributedDeficit = health.UnattributedDeficit + Math.Max(0, missing - owed),
                    RequiresArbitration = health.RequiresArbitration || owed > missing,
                    Journal = journal
                }
            }
        }, new("resurgence-break", VitalCause.Resurgence, (broken.CurrentHp ?? 0) - 1, LifeState.Alive));
    }
}
