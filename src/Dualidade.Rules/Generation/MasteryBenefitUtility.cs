using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public enum MasteryBenefitArea { Offense, Economy, Defense, Mobility, Control }

// Accuracy e CriticalMargin são números do motor, e a conta deles é exata; Share é a parte da luta em que a condição costuma valer.
// Flat é o benefício que não tem número por golpe (rerrolagem, reação, recarga, manobra): aproximação contextual, em fração de um ataque.
public sealed record MasteryBenefit(int Rank, MasteryBenefitArea Area, decimal Share, decimal Accuracy = 0, int CriticalMargin = 0, decimal Flat = 0);

// Diretriz de 27/12/2026, §3: o que Expert e Mestre das famílias convencionais acrescentam à escolha dos postos, além do bônus de acerto.
// Só ordena trocas do mesmo candidato. Os efeitos de verdade continuam em ConventionalMasteryRules; aqui nada é executado nem prometido.
public static class MasteryBenefitUtility
{
    private static readonly IReadOnlyDictionary<string, MasteryBenefit[]> Families = new Dictionary<string, MasteryBenefit[]>(StringComparer.Ordinal)
    {
        // Pelas costas, +3; Mestre alarga o crítico em 2.
        ["short-blades"] = [new(4, MasteryBenefitArea.Offense, .5m, Accuracy: 3), new(5, MasteryBenefitArea.Offense, .5m, CriticalMargin: 2)],
        // Duas rerrolagens de dano por descanso curto; Mestre entra na frente de um aliado.
        ["long-blades"] = [new(4, MasteryBenefitArea.Offense, 1, Flat: .12m), new(5, MasteryBenefitArea.Defense, 1, Flat: .2m)],
        // +3 na oportunidade; Mestre ganha a oportunidade também na entrada.
        ["polearms"] = [new(4, MasteryBenefitArea.Offense, .25m, Accuracy: 3), new(5, MasteryBenefitArea.Economy, 1, Flat: .2m)],
        // +3 fora do corpo a corpo; Mestre não pode ser aparado.
        ["flexible"] = [new(4, MasteryBenefitArea.Offense, .5m, Accuracy: 3), new(5, MasteryBenefitArea.Offense, 1, Flat: .1m)],
        // Golpe forte deixa lento; Mestre emenda uma manobra livre.
        ["blunt"] = [new(4, MasteryBenefitArea.Control, 1, Flat: .12m), new(5, MasteryBenefitArea.Economy, 1, Flat: .2m)],
        // Parado, crítico maior em 1; Mestre paga metade da penalidade ao mirar.
        ["bows"] = [new(4, MasteryBenefitArea.Offense, .5m, CriticalMargin: 1), new(5, MasteryBenefitArea.Offense, 1, Flat: .15m)],
        // Difícil de pegar na saída; Mestre troca a reação por outro disparo depois de se mover.
        ["crossbows"] = [new(4, MasteryBenefitArea.Mobility, 1, Flat: .1m), new(5, MasteryBenefitArea.Economy, 1, Flat: .3m)],
        // Recarga livre; Mestre atira em quem o ataca antes de o golpe sair.
        ["firearms"] = [new(4, MasteryBenefitArea.Economy, 1, Flat: .15m), new(5, MasteryBenefitArea.Defense, 1, Flat: .2m)],
        // Bloqueio melhor com o escudo; Mestre reduz mais.
        ["shields"] = [new(4, MasteryBenefitArea.Defense, 1, Flat: .15m), new(5, MasteryBenefitArea.Defense, 1, Flat: .2m)],
        // +3 nas manobras; Mestre contra-ataca ao esquivar.
        ["martial-arts"] = [new(4, MasteryBenefitArea.Control, 1, Flat: .15m), new(5, MasteryBenefitArea.Economy, 1, Flat: .25m)]
    };

    public static IReadOnlyList<MasteryBenefit> Of(string family) => Families.GetValueOrDefault(family) ?? [];

    // Ofensiva, economia, defesa, mobilidade e controle.
    private static decimal[] Areas(SpecializationRole role) => role switch
    {
        SpecializationRole.Artillery => [1.3m, 1.2m, .6m, .9m, .8m],
        SpecializationRole.Tank => [.7m, .9m, 1.5m, .7m, 1],
        SpecializationRole.Protector => [.7m, .9m, 1.5m, .8m, 1.1m],
        SpecializationRole.Controller => [.7m, 1, .8m, .8m, 1.5m],
        SpecializationRole.Duelist => [1.4m, 1.1m, .9m, 1, .8m],
        SpecializationRole.Skirmisher => [1, 1.1m, .8m, 1.5m, .8m],
        SpecializationRole.Support => [.6m, 1.1m, 1.3m, 1, 1],
        _ => [1, 1, 1, 1, 1]
    };

    // A família que combina com o papel. Preferência de pontuação: a prioridade e os limites do mestre continuam mandando.
    private static decimal Fit(SpecializationRole role, string family) => role switch
    {
        SpecializationRole.Artillery => family is "firearms" or "bows" or "crossbows" ? 1.5m : .5m,
        SpecializationRole.Tank => family is "shields" ? 1.6m : family is "blunt" or "polearms" ? 1.2m : .8m,
        SpecializationRole.Protector => family is "shields" ? 1.5m : family is "polearms" or "long-blades" ? 1.3m : .8m,
        SpecializationRole.Controller => family is "flexible" or "blunt" or "polearms" or "martial-arts" ? 1.3m : .9m,
        SpecializationRole.Duelist => family is "long-blades" or "short-blades" or "martial-arts" or "blunt" or "polearms" ? 1.3m : .7m,
        SpecializationRole.Skirmisher => family is "short-blades" or "bows" or "crossbows" or "flexible" ? 1.3m : .9m,
        _ => 1
    };

    // Abaixo de Expert só conta o caminho até lá, para a busca enxergar que juntar postos leva a algum lugar.
    // hit(3) e critical são contas do combate feitas por quem chama: ganho relativo do +3 no acerto e de um ponto a mais na margem crítica.
    public static decimal Value(SpecializationRole role, string family, int rank, decimal accuracyGain, decimal criticalGain)
    {
        if (rank <= 0 || Of(family) is not { Count: > 0 } benefits)
            return 0;
        var areas = Areas(role);
        decimal Worth(MasteryBenefit benefit) => areas[(int)benefit.Area] * benefit.Share
            * (benefit.Accuracy / 3 * accuracyGain + benefit.CriticalMargin * criticalGain + benefit.Flat);
        var first = benefits.Min(benefit => benefit.Rank);
        var reached = benefits.Where(benefit => benefit.Rank <= rank).Sum(Worth);
        var path = rank < first ? benefits.Where(benefit => benefit.Rank == first).Sum(Worth) * .5m * rank / first : 0;
        return Fit(role, family) * (reached + path);
    }
}
