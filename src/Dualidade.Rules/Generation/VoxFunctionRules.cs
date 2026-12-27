using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

public enum VoxFunction { Damage, Area, Control, Protection, Healing, Mobility, Investigation, Utility }

// Structured: tudo veio dos campos do catálogo. Falso, a função foi lida do texto da mecânica: aproximação contextual, só para ordenar a escolha.
public sealed record VoxFunctionReading(VoxFunction[] Functions, decimal AverageDice, bool Structured);

// Diretriz de 27/12/2026, §3: escolher Vox pela função, e não só por INT e pagamento. Não executa nada nem muda o que o Vox faz.
public static partial class VoxFunctionRules
{
    [GeneratedRegex(@"(\d+)d(\d+)")] private static partial Regex Dice();
    [GeneratedRegex(@"recupera (\d+d\d+|hp|\S+ de hp)|restaura \S*\s*o hp|cura: |reconstroi estruturas anatomicas|testes de sobrevivencia|remove uma? (condicao|maldicao)|remove condicoes")] private static partial Regex Healing();
    [GeneratedRegex(@"raio( de)? \d|\bcone\b|linha de|frente de|area: |ate \d+ areas|comprimento|ate outros|distribuiveis entre")] private static partial Regex Area();
    [GeneratedRegex(@"paralis|imobiliz|aprision|selamento|desorienta|amedronta|terreno dificil|reduz.{0,20}movimenta|perde \d+% de sua movimenta|desloca (os|o)|deslocamento de ate|sentidos para suprimir|suprime|interromper um vox|encerrar um efeito|propagacao convencional de sons|impede visao|prejudica a visao|inverte a gravidade|move criaturas|nao podem mentir|impoe.{0,6}\d.{0,20}(acerto)|modificar? o ambiente onirico|suprimir uma memoria|transforma complet")] private static partial Regex Control();
    [GeneratedRegex(@"concede (reducao|resistencia)|\+\d+ na ca|recebem \+\d|\+\d+ nos testes (contra|de resistencia)|(cria|gera|ergue) uma barreira|muralha solida|integridade de \d|mantem o alvo com|reduz em \d+% o dano|visualmente invisivel|intangibilidade|deteccao energetica contra")] private static partial Regex Protection();
    [GeneratedRegex(@"teletransport|transporta o|permite voar|travessia|aumenta a movimentacao|deslocamento vertical|abre uma passagem|circulo permanente|movimentar-se sobre|atravessar materia")] private static partial Regex Mobility();
    [GeneratedRegex(@"permite (observar|perceber|enxergar|compreender)|identifica a|notifica mentalmente|escutar uma regiao")] private static partial Regex Investigation();

    private static string Plain(string? text) => string.Concat((text ?? "").Normalize(NormalizationForm.FormD)
        .Where(letter => CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark)).ToLowerInvariant();

    public static VoxFunctionReading Read(ManifestationDefinition definition)
    {
        var text = Plain(string.IsNullOrWhiteSpace(definition.Mechanics) ? definition.PublicDescription : definition.Mechanics);
        var average = Dice().Matches(text).Select(match => decimal.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) * (decimal.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) + 1) / 2).DefaultIfEmpty(0).Max();
        var structuredDamage = definition.Effects.Any(effect => effect.VoxDamageType is not null);
        var structuredHealing = VoxHealingRules.Supported(definition) || VoxHealingRules.SupportedReaction(definition);
        var structuredCondition = definition.Effects.Any(effect => effect.VoxCondition is not null);
        var found = new List<VoxFunction>();
        void Add(VoxFunction function, bool present) { if (present) found.Add(function); }
        var heals = structuredHealing || Healing().IsMatch(text);
        Add(VoxFunction.Damage, structuredDamage || !heals && average > 0 && (text.Contains("dano", StringComparison.Ordinal) || text.Contains("projet", StringComparison.Ordinal)));
        Add(VoxFunction.Control, structuredCondition || Control().IsMatch(text));
        Add(VoxFunction.Protection, Protection().IsMatch(text));
        Add(VoxFunction.Healing, heals);
        // Área só qualifica o que alcança gente: o raio de uma busca não é ataque em área.
        Add(VoxFunction.Area, Area().IsMatch(text) && found.Count > 0);
        Add(VoxFunction.Mobility, Mobility().IsMatch(text));
        Add(VoxFunction.Investigation, Investigation().IsMatch(text));
        Add(VoxFunction.Utility, found.Count == 0);
        return new([.. found.Order()], average, structuredDamage || structuredHealing || structuredCondition);
    }

    // Dano, área, controle, proteção, cura, mobilidade, investigação e utilidade narrativa.
    private static decimal[] Weights(SpecializationRole role) => role switch
    {
        SpecializationRole.Artillery => [10, 7, 4, 2.5m, 1, 3, 1.5m, 1],
        SpecializationRole.Tank => [3, 2, 5, 10, 5, 3, 1, 1],
        SpecializationRole.Protector => [2, 2, 5, 10, 8, 3, 1.5m, 1],
        SpecializationRole.Controller => [4, 5, 10, 4, 1.5m, 3, 2, 1.5m],
        SpecializationRole.Duelist => [7, 2, 5, 6, 2, 6, 1.5m, 1],
        SpecializationRole.Skirmisher => [5, 2, 4, 4, 1.5m, 10, 3, 1],
        SpecializationRole.Support => [1.5m, 2, 4, 9, 10, 4, 3, 2.5m],
        _ => [5, 3, 5, 5, 5, 5, 4, 3]
    };

    // A utilidade de um Vox para o papel. As perícias que o mestre pesou acima da média puxam investigação e utilidade narrativa.
    public static decimal Value(VoxFunctionReading reading, int grade, SpecializationRole role, IReadOnlyDictionary<string, decimal> skillWeights)
    {
        var weights = Weights(role);
        var mean = SheetCatalog.Skills.Average(id => skillWeights.GetValueOrDefault(id, 1));
        decimal Pull(params string[] skills) => mean <= 0 ? 1 : Math.Clamp(skills.Max(id => skillWeights.GetValueOrDefault(id, 1)) / mean, .5m, 4);
        weights[(int)VoxFunction.Investigation] *= Pull("investigation", "perception", "insight");
        weights[(int)VoxFunction.Utility] *= Pull("persuasion", "deception", "performance", "stealth", "knowledge");
        weights[(int)VoxFunction.Healing] *= Pull("medicine");
        var ordered = reading.Functions.Select(function => weights[(int)function]).OrderDescending().ToArray();
        // A função principal vale inteira; as outras completam. Grau e dados só desempatam força dentro da mesma função.
        return (ordered[0] + ordered.Skip(1).Sum() * .3m) * (1 + .12m * grade) * (1 + Math.Min(reading.AverageDice, 100) / 400);
    }

    // Quanto vale mais um Vox da mesma função principal depois de já ter outros: repertório variado antes de repetição.
    public static decimal Repeated(int already) => already switch { 0 => 1, 1 => .6m, 2 => .4m, _ => .3m };
}
