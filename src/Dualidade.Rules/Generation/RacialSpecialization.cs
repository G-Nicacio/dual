using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Share é quanto do que a raça pode dar esta forma alcança: 1 para quem a tem sempre, menos para quem depende de uma janela curta de Ascensão.
public sealed record RacialSpecializationRow(RacialAbility Ability, string Name, bool Intrinsic, int Rank, bool Central);
public sealed record RacialSpecializationOutcome(SpecializationRole Role, RacialSpecializationRow[] Abilities, decimal Availability,
    // Rodadas da janela; ausente quando não há limite ou quando o mestre arbitra.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? WindowRounds = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Arbitrated = false,
    // Uma linha por capacidade central, com a Energy, a vazão, o Controle e o HP desta ficha.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] RacialPayment[]? Payments = null);
public sealed record RacialSpecializationPlan(RacialAbility[] Learned, IReadOnlyDictionary<string, int> Ranks, RacialAbility[] Central, decimal Availability, int? WindowRounds, bool Arbitrated,
    // O mestre fixou o posto de uma capacidade que esta raça ou este estágio não alcança.
    bool Refused = false);

// D09-099, 100 e 114 com a diretriz de 27/12/2026, §2. Pesos iniciais do CTO: mudam aqui, sem mexer em regra.
// Não cria orçamento: os postos saem dos pontos de maestria de sempre. Capacidade aprendida não custa ponto de talento e nenhuma raça recebe tudo que poderia ter.
public static class RacialSpecialization
{
    private const decimal MasteryShare = .4m;

    // Afinidade de 0 a 10. Zero não entra pelo papel; o Generalista gosta de tudo por igual.
    private static int Affinity(SpecializationRole role, RacialAbility ability) => (role, ability) switch
    {
        (SpecializationRole.Generalist, _) => 5,
        (SpecializationRole.Artillery, RacialAbility.Strahl) => 10,
        (SpecializationRole.Artillery, RacialAbility.Doskonalosc) => 7,
        (SpecializationRole.Artillery, RacialAbility.Rozbicie) => 6,
        (SpecializationRole.Artillery, RacialAbility.Zbrojownia) => 5,
        (SpecializationRole.Artillery, RacialAbility.Przeskok or RacialAbility.Blutspur) => 2,
        (SpecializationRole.Tank, RacialAbility.Regeneration or RacialAbility.Hartowanie) => 10,
        (SpecializationRole.Tank, RacialAbility.Trwanie) => 7,
        (SpecializationRole.Tank, RacialAbility.Hollenschrei or RacialAbility.Odbicie) => 5,
        (SpecializationRole.Tank, RacialAbility.Bastion) => 4,
        (SpecializationRole.Protector, RacialAbility.Bastion) => 10,
        (SpecializationRole.Protector, RacialAbility.Kotwica) => 9,
        (SpecializationRole.Protector, RacialAbility.Trwanie) => 8,
        (SpecializationRole.Protector, RacialAbility.Regeneration) => 6,
        (SpecializationRole.Protector, RacialAbility.Hollenschrei or RacialAbility.Odbicie or RacialAbility.Hartowanie) => 4,
        (SpecializationRole.Controller, RacialAbility.Klatka or RacialAbility.Hollenschrei) => 10,
        (SpecializationRole.Controller, RacialAbility.Cisza) => 9,
        (SpecializationRole.Controller, RacialAbility.Kotwica) => 4,
        (SpecializationRole.Controller, RacialAbility.Strahl or RacialAbility.Blutspur) => 3,
        (SpecializationRole.Duelist, RacialAbility.Zbrojownia) => 10,
        (SpecializationRole.Duelist, RacialAbility.Doskonalosc or RacialAbility.Blutspur) => 8,
        (SpecializationRole.Duelist, RacialAbility.Rozbicie or RacialAbility.Przeskok) => 6,
        (SpecializationRole.Duelist, RacialAbility.Strahl) => 5,
        (SpecializationRole.Skirmisher, RacialAbility.Przeskok or RacialAbility.Flight) => 10,
        (SpecializationRole.Skirmisher, RacialAbility.Blutspur) => 7,
        (SpecializationRole.Skirmisher, RacialAbility.Zbrojownia) => 5,
        (SpecializationRole.Skirmisher, RacialAbility.Strahl or RacialAbility.Doskonalosc) => 4,
        (SpecializationRole.Support, RacialAbility.Trwanie) => 10,
        (SpecializationRole.Support, RacialAbility.Bastion) => 9,
        (SpecializationRole.Support, RacialAbility.Kotwica) => 7,
        (SpecializationRole.Support, RacialAbility.Hollenschrei or RacialAbility.Cisza or RacialAbility.Regeneration) => 5,
        _ => 0
    };

    // Conflito 3 rodadas, Coexistência 6, Aceitação 10 com até duas capacidades fora da forma, Assimilação sem limite. No Desconhecimento quem decide é o mestre.
    private static (decimal Share, int? Rounds, bool Arbitrated) Window(RacialIdentity identity) => (identity.Origin, identity.Stage) switch
    {
        (RacialOrigin.Hybrid, HybridStage.Conflict) => (.3m, 3, false),
        (RacialOrigin.Hybrid, HybridStage.Coexistence) => (.6m, 6, false),
        (RacialOrigin.Hybrid, HybridStage.Acceptance) => (.85m, 10, false),
        (RacialOrigin.Hybrid, HybridStage.Unawareness or null) => (0, null, true),
        _ => (1, null, false)
    };

    // available é o que sobra dos pontos de maestria depois do que o mestre fixou. Nulo é quem não tem natureza sobrenatural.
    public static RacialSpecializationPlan? Plan(RacialIdentity identity, int level, SpecializationRole role, int available, decimal quality, GenerationSeed seed, string recipeId, ulong slot,
        IReadOnlyDictionary<RacialAbility, int>? settled = null)
    {
        settled ??= new Dictionary<RacialAbility, int>();
        if (RacialKnowledgeRules.NatureOf(identity) is not { } nature)
            return null;
        var (share, rounds, arbitrated) = Window(identity);
        var own = Enum.GetValues<RacialAbility>().Where(ability => RacialKnowledgeRules.Nature(ability) == nature).ToArray();
        if (share == 0 || settled.Keys.Any(ability => !own.Contains(ability)))
            return new([], new Dictionary<string, int>(), [], share, rounds, arbitrated, settled.Count > 0);
        var random = seed.CreateStream(recipeId, slot, "racial-specialization-v1");
        decimal Noise() => (decimal)(random.NextUInt64() >> 12) / 4503599627370496m;
        // Com qualidade cheia manda a afinidade; o resto do peso é acaso, para dois candidatos do mesmo papel não saírem iguais.
        var scored = own.Where(ability => Affinity(role, ability) > 0).Select(ability => (Ability: ability, Score: Affinity(role, ability) * (1 - .5m * (1 - quality) * Noise()) + Noise() * .01m)).ToArray();
        // Quem tem a forma por pouco tempo aprende menos coisas para usar nela.
        var count = Math.Max(1, (int)decimal.Floor(share * (1 + level / 2m)));
        var learned = scored
            .Where(item => !RacialKnowledgeRules.Intrinsic(item.Ability) && !settled.ContainsKey(item.Ability)).OrderByDescending(item => item.Score).Take(Math.Min(count, 5))
            // Posto fixado pelo mestre supõe a capacidade aprendida.
            .Concat(settled.Where(pair => pair.Value > 0 && !RacialKnowledgeRules.Intrinsic(pair.Key)).Select(pair => (Ability: pair.Key, Score: (decimal)Affinity(role, pair.Key)))).ToArray();
        var usable = scored.Where(item => RacialKnowledgeRules.Intrinsic(item.Ability)).Concat(learned).OrderByDescending(item => item.Score).ToArray();
        var trained = usable.Where(item => RacialKnowledgeRules.Mastery(item.Ability) is not null && !settled.ContainsKey(item.Ability)).ToArray();
        var fixedRanks = settled.Values.Sum();
        // Sempre fica ao menos um ponto para a arma ou o foco convencional.
        var points = Math.Clamp((int)Numbers.RoundAway(available * MasteryShare * share), 0, Math.Max(0, available - 1));
        points = Math.Max(0, points - fixedRanks);
        var ranks = trained.ToDictionary(item => item.Ability, _ => 0);
        for (; points > 0 && ranks.Any(pair => pair.Value < 5); points--)
        {
            // Cada posto vai para quem tem mais afinidade por posto já comprado: aprofunda a principal antes de espalhar.
            var next = trained.Where(item => ranks[item.Ability] < 5).MaxBy(item => (item.Score * item.Score / (ranks[item.Ability] + 1), -(int)item.Ability)).Ability;
            ranks[next]++;
        }
        foreach (var (ability, rank) in settled)
            ranks[ability] = rank;
        return new([.. learned.Select(item => item.Ability).Order()], ranks.Where(pair => pair.Value > 0).ToDictionary(pair => RacialKnowledgeRules.Mastery(pair.Key)!, pair => pair.Value, StringComparer.Ordinal),
            [.. usable.Take(2).Select(item => item.Ability).Order()], share, rounds, arbitrated);
    }

    // sheet já tem HP, Energy e Controle iniciais. O papel não muda por falta de recurso: a ficha diz o que acontece com cada capacidade central.
    public static RacialSpecializationOutcome Describe(RacialSpecializationPlan plan, SpecializationRole role, SheetState sheet) =>
        new(role, [.. RacialKnowledgeRules.Known(sheet).Select(ability => new RacialSpecializationRow(ability, RacialKnowledgeRules.Name(ability), RacialKnowledgeRules.Intrinsic(ability),
                RacialKnowledgeRules.Mastery(ability) is { } mastery ? sheet.Masteries.FirstOrDefault(item => item.GroupId == mastery)?.Rank ?? 0 : 0, plan.Central.Contains(ability)))],
            plan.Availability, plan.WindowRounds, plan.Arbitrated, plan.Central.Length == 0 ? null : [.. plan.Central.Select(ability => RacialPaymentCheck.Of(sheet, ability))]);

    // D09-171: quanto vale um posto racial ou de Vox comprado, na escala dos benefícios de maestria. Um posto da capacidade preferida do papel
    // vale um terço de ataque; a forma de janela curta vale menos. Fora do papel vale pouco, e nunca zero: não foi medido, o que não é inútil.
    public static IReadOnlyDictionary<string, decimal> RankWorth(SheetState sheet, SpecializationRole role)
    {
        const decimal Preferred = .3m;
        var share = sheet.RacialIdentity is { } identity ? Math.Max(.3m, Window(identity).Share) : 1;
        var worth = RacialKnowledgeRules.Known(sheet).Where(ability => RacialKnowledgeRules.Mastery(ability) is not null)
            .ToDictionary(ability => RacialKnowledgeRules.Mastery(ability)!, ability => Preferred * share * Math.Max(1, Affinity(role, ability)) / 10, StringComparer.Ordinal);
        // Sem Vox aprendido, o posto não tem o que melhorar hoje.
        worth["vox"] = Preferred * (sheet.VoxKnowledge is { } vox && (vox.Learned.Length > 0 || vox.Original is not null) ? .5m : .1m);
        return worth;
    }
}
