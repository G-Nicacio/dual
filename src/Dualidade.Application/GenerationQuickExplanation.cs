using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

// Como cada valor da prévia foi definido (D09-137). Só o que a receita e as regras do motor demonstram.
public enum GenerationQuickFactOrigin
{
    Recipe,        // Fixo na receita.
    Manual,        // Fixado neste candidato pelo mestre.
    Preserved,     // Fixado neste candidato a partir da versão anterior.
    Pinned,        // Fixado neste candidato, sem registro de quem fixou.
    Granted,       // Concessão do mestre.
    Determined,    // Com o que já está definido para o candidato, só este resultado é possível.
    WeightsDrawn,  // Os pesos foram sorteados e a divisão foi calculada. Outro sorteio pode dar o mesmo resultado.
    Drawn,         // Sorteado, com mais de um resultado possível.
    Unknown,
    ExtremeEvent,  // Especialização extrema sorteada: o atributo e a parte dele vieram do evento.
    // O sorteio deu o ponto de partida e a busca da escolha inteligente decidiu a divisão, tenha mudado este valor ou não.
    Optimized
}
public enum GenerationQuickFactParameter
{
    Weight, Priority, Primary, Secondary, Unprioritized, Minimum, Maximum, Excluded, Conventional, Mode, Group, Training,
    CurveNormal, CurveLognormal, MixtureWeight, OtherMinimum, OtherMaximum
}
public sealed record GenerationQuickFactDetail(GenerationQuickFactParameter Kind,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Value = null);
public sealed record GenerationQuickFact(string Property, decimal Value, GenerationQuickFactOrigin Origin, GenerationQuickFactDetail[] Parameters);
public sealed record GenerationQuickExplanationRow(int Slot, GenerationQuickFact[] Facts);
public sealed record GenerationQuickExplanationResult(long CampaignRevision, GenerationQuickExplanationRow[] Candidates);

// Consulta privada, só leitura: refaz a prévia da mesma receita e descreve. Não muda o sorteio nem entra na prévia ou no rascunho.
// Os parâmetros são o que a receita pedia para o valor, não a causa dele: nada aqui diz qual foi decisivo nem com que chance.
public static class GenerationQuickExplanation
{
    public static Result<GenerationQuickExplanationResult> Build(CampaignState state, Guid actor, GenerationQuickRequest request)
    {
        var built = GenerationQuickPreview.Build(state, actor, request);
        return built.IsSuccess
            ? Result<GenerationQuickExplanationResult>.Success(new(state.Revision, built.Value!.Candidates.Select(row => Explain(request, built.Value, row)).ToArray()))
            : Result<GenerationQuickExplanationResult>.Fail(built.Error!);
    }

    private static GenerationQuickExplanationRow Explain(GenerationQuickRequest request, GenerationQuickResult preview, GenerationQuickRow row)
    {
        var stage = preview.SeedOverrides?.SingleOrDefault(item => item.Slot == row.Slot);
        var facts = new List<GenerationQuickFact>();

        var levels = preview.LevelChoices;
        var level = row.Level ?? preview.Level;
        facts.Add(new("level", level, levels is null ? GenerationQuickFactOrigin.Recipe : One(levels.Length),
            levels is null ? [] : [new(GenerationQuickFactParameter.Weight, levels.Single(choice => choice.Level == level).Weight)]));
        var choices = preview.Genetics?.PotentialChoices;
        var potential = row.Genetics?.Potential ?? preview.Potential;
        facts.Add(new("potential", potential, choices is null ? GenerationQuickFactOrigin.Recipe : One(choices.Length),
            choices is null ? [] : [new(GenerationQuickFactParameter.Weight, choices.Single(choice => choice.Potential == potential).Weight)]));
        var range = preview.Genetics?.StockRange;
        facts.Add(new("stock", row.Genetics?.EnergyStock ?? preview.EnergyStock,
            range is null ? GenerationQuickFactOrigin.Recipe : One(range.Lowest == range.Highest ? 1 : 2),
            range is null ? [] : [new(GenerationQuickFactParameter.Minimum, range.Minimum), .. range.Mode is { } mode ? [new(GenerationQuickFactParameter.Mode, mode)] : Array.Empty<GenerationQuickFactDetail>(),
                new(GenerationQuickFactParameter.Maximum, range.Maximum),
                .. range.Curve is { } curve ? [new(curve == GenerationStockCurve.Normal ? GenerationQuickFactParameter.CurveNormal : GenerationQuickFactParameter.CurveLognormal, range.Spread)] : Array.Empty<GenerationQuickFactDetail>(),
                .. range.Mixture is { } mixture ? [new(GenerationQuickFactParameter.MixtureWeight, mixture.Weight), .. mixture.Others.SelectMany(part => new GenerationQuickFactDetail[] {
                    new(GenerationQuickFactParameter.OtherMinimum, part.Minimum), new(GenerationQuickFactParameter.OtherMaximum, part.Maximum), new(GenerationQuickFactParameter.MixtureWeight, part.Weight) })] : Array.Empty<GenerationQuickFactDetail>()]));

        Attributes(request, preview, row, stage, facts);
        Skills(preview, row, stage, facts);
        Masteries(preview, row, stage, facts);
        return new(row.Slot, [.. facts]);

        static GenerationQuickFactOrigin One(int options) => options == 1 ? GenerationQuickFactOrigin.Determined : GenerationQuickFactOrigin.Drawn;
    }

    private static void Attributes(GenerationQuickRequest request, GenerationQuickResult preview, GenerationQuickRow row,
        GenerationQuickStageSeed? stage, List<GenerationQuickFact> facts)
    {
        // Plano excepcional monta naturais e investimentos por regras próprias, que esta consulta não descreve.
        var planned = GenerationQuickOdds.HasPlans(request with { InitialNaturals = null });
        var weights = preview.Specialization == 0 ? null
            : CandidateAttributeGeneration.Specialization(preview.Primary, preview.Secondary, preview.Specialization);
        var pool = row.Attributes.Sum(item => item.Invested);
        var bounds = row.Attributes.Select(item =>
        {
            var limit = Limit(item.Kind);
            if (Pin(item.Kind) is { } pin)
                return new Room(pin.Invested, pin.Invested);
            if (Extreme(item.Kind))
                return new Room(item.Invested, item.Invested);
            var minimum = (int)decimal.Max(0, decimal.Ceiling((limit?.Minimum ?? item.Natural) - item.Natural));
            return new Room(minimum, limit?.Maximum is { } maximum ? (int)decimal.Min(pool, decimal.Floor(maximum - item.Natural)) : pool);
        }).ToArray();
        var searched = Searched(preview);
        var open = !searched && GenerationQuickVariability.ForAttributes(preview.Variability, preview.VariabilityOverrides) == 0 ? [] : Open(pool, bounds);
        for (var index = 0; index < row.Attributes.Length; index++)
        {
            var item = row.Attributes[index];
            var granted = preview.InitialNaturals?.Any(grant => grant.Slot == row.Slot && grant.Kind == item.Kind) == true;
            facts.Add(new($"natural:{(int)item.Kind}", item.Natural, granted ? GenerationQuickFactOrigin.Granted
                : planned ? GenerationQuickFactOrigin.Unknown : GenerationQuickFactOrigin.Determined,
                granted || planned ? [] : [new(GenerationQuickFactParameter.Conventional, SheetRules.Create().Attributes.Single(entry => entry.Kind == item.Kind).NaturalValue)]));
            var limit = Limit(item.Kind);
            var details = new List<GenerationQuickFactDetail>();
            if (limit?.Weight is { } own)
                details.Add(new(GenerationQuickFactParameter.Weight, own));
            else if (weights is not null)
                details.Add(new(preview.Primary.Contains(item.Kind) ? GenerationQuickFactParameter.Primary : preview.Secondary.Contains(item.Kind)
                    ? GenerationQuickFactParameter.Secondary : GenerationQuickFactParameter.Unprioritized, weights[item.Kind].Weight));
            Bounds(details, limit?.Minimum, limit?.Maximum);
            facts.Add(new($"attribute:{(int)item.Kind}", item.Invested, Pin(item.Kind) is { } pin ? Pinned(pin.Origin)
                : planned ? GenerationQuickFactOrigin.Unknown : Extreme(item.Kind) ? GenerationQuickFactOrigin.ExtremeEvent
                : open.Contains(index) ? searched ? GenerationQuickFactOrigin.Optimized : GenerationQuickFactOrigin.WeightsDrawn
                : GenerationQuickFactOrigin.Determined, [.. details]));
        }

        bool Extreme(AttributeKind kind) => row.Extreme is { Problem: null } extreme && extreme.Kind == kind;
        GenerationQuickAttributePin? Pin(AttributeKind kind) => stage?.AttributePins?.SingleOrDefault(item => item.Kind == kind);
        GenerationQuickAttributeLimit? Limit(AttributeKind kind) => preview.Limits?.Attributes?.SingleOrDefault(item => item.Kind == kind);
    }

    private static void Skills(GenerationQuickResult preview, GenerationQuickRow row, GenerationQuickStageSeed? stage, List<GenerationQuickFact> facts)
    {
        var preferences = GenerationQuickPreview.SkillPreferences(preview.SkillPriorities, preview.Limits);
        var bounds = row.Skills.Select(item =>
        {
            var preference = preferences?.GetValueOrDefault(item.Id) ?? new();
            return Pin(item.Id) is { } pin ? new Room(pin.Points, pin.Points)
                : preference.Excluded ? new(0, 0) : new(preference.Minimum, preference.Maximum);
        }).ToArray();
        // A parte que a variabilidade não sorteia já saiu dividida pelos pesos; só a outra pode terminar diferente.
        var budget = row.Skills.Sum(item => item.Points);
        var settled = CandidateSkillGeneration.Settled(budget, row.Skills.Select((item, index) => (item.Id, bounds[index].Minimum, bounds[index].Maximum,
            preferences?.GetValueOrDefault(item.Id)?.Weight ?? 1)).ToArray(), GenerationQuickVariability.ForSkills(preview.Variability, preview.VariabilityOverrides));
        var searched = Searched(preview);
        var open = Open(budget, searched ? bounds : bounds.Select((room, index) => room with { Minimum = settled[index] }).ToArray());
        for (var index = 0; index < row.Skills.Length; index++)
        {
            var item = row.Skills[index];
            var limit = preview.Limits?.Skills?.SingleOrDefault(entry => entry.Id == item.Id);
            var details = new List<GenerationQuickFactDetail>();
            if (preview.SkillPriorities?.Contains(item.Id, StringComparer.Ordinal) == true)
                details.Add(new(GenerationQuickFactParameter.Priority, 4));
            foreach (var group in preview.Limits?.SkillGroups?.Where(group => group.Skills.Contains(item.Id, StringComparer.Ordinal)) ?? [])
                details.Add(new(GenerationQuickFactParameter.Group, group.Weight));
            if (limit?.Weight is { } own)
                details.Add(new(GenerationQuickFactParameter.Weight, own));
            Bounds(details, limit?.Minimum, limit?.Maximum);
            if (limit?.Excluded == true)
                details.Add(new(GenerationQuickFactParameter.Excluded));
            facts.Add(new($"skill:{item.Id}", item.Points, Pin(item.Id) is { } pin ? Pinned(pin.Origin)
                : open.Contains(index) ? searched ? GenerationQuickFactOrigin.Optimized : GenerationQuickFactOrigin.Drawn
                : GenerationQuickFactOrigin.Determined, [.. details]));
        }

        GenerationQuickSkillPin? Pin(string id) => stage?.SkillPins?.SingleOrDefault(item => item.Id == id);
    }

    private static void Masteries(GenerationQuickResult preview, GenerationQuickRow row, GenerationQuickStageSeed? stage, List<GenerationQuickFact> facts)
    {
        // Sem lista não há o que explicar: a política da campanha impede a etapa. Lista presente sem a família é rank zero.
        if (row.Masteries is null)
            return;
        var ranks = SheetCatalog.Masteries.Where(group => group.Conventional).Select(group => (group.Id,
            Rank: row.Masteries.SingleOrDefault(item => item.Id == group.Id) is { } known ? known.Rank : 0,
            // O treino anterior já está posto antes de os pontos serem divididos.
            Training: row.Masteries.SingleOrDefault(item => item.Id == group.Id) is { } trained ? trained.Rank - trained.PurchasedPoints : 0)).ToArray();
        var variability = GenerationQuickVariability.ForMasteries(preview.Variability, preview.VariabilityOverrides);
        var searched = Searched(preview);
        var open = !searched && (variability == 0 || variability is null && stage?.MasteriesSeed is null) ? [] : Open(ranks.Sum(item => item.Rank), ranks.Select(item => Pin(item.Id) is { } pin
            ? new Room(pin.Rank, pin.Rank) : new(Math.Max(item.Training, Limit(item.Id)?.Minimum ?? 0), Limit(item.Id)?.Maximum ?? 5)).ToArray());
        for (var index = 0; index < ranks.Length; index++)
            facts.Add(new($"mastery:{ranks[index].Id}", ranks[index].Rank, Pin(ranks[index].Id) is { } pin ? Pinned(pin.Origin)
                : open.Contains(index) ? searched ? GenerationQuickFactOrigin.Optimized : GenerationQuickFactOrigin.WeightsDrawn : GenerationQuickFactOrigin.Determined,
                [.. preview.MasteryPriorities?.Contains(ranks[index].Id, StringComparer.Ordinal) == true ? [new(GenerationQuickFactParameter.Priority, 4)]
                    : Limit(ranks[index].Id) is { } limit ? new GenerationQuickFactDetail?[] { limit.Weight == 1 && limit.Bounded ? null : new(GenerationQuickFactParameter.Weight, limit.Weight),
                        limit.Minimum is { } minimum ? new(GenerationQuickFactParameter.Minimum, minimum) : null, limit.Maximum is { } maximum ? new(GenerationQuickFactParameter.Maximum, maximum) : null }.OfType<GenerationQuickFactDetail>() : [],
                    .. ranks[index].Training > 0 ? new GenerationQuickFactDetail[] { new(GenerationQuickFactParameter.Training, ranks[index].Training) } : []]));

        GenerationQuickMasteryLimit? Limit(string id) => preview.Limits?.Masteries?.SingleOrDefault(limit => limit.Id == id);
        GenerationQuickMasteryPin? Pin(string id) => stage?.MasteryPins?.SingleOrDefault(item => item.Id == id);
    }

    private static bool Searched(GenerationQuickResult preview) => preview.Optimization is { Quality: > 0 };

    // Quem ainda pode terminar com valores diferentes. Os mínimos saem primeiro; só há mais de um resultado com dois ou mais
    // abertos dividindo uma sobra que não os enche. Todo peso desta receita é positivo, então ninguém aberto fica de fora.
    private static HashSet<int> Open(int total, Room[] bounds)
    {
        var left = total - bounds.Sum(item => item.Minimum);
        var open = Enumerable.Range(0, bounds.Length).Where(index => bounds[index].Minimum < bounds[index].Maximum).ToArray();
        return left > 0 && open.Length > 1 && left < open.Sum(index => (long)bounds[index].Maximum - bounds[index].Minimum) ? [.. open] : [];
    }

    private sealed record Room(int Minimum, int Maximum);

    private static void Bounds(List<GenerationQuickFactDetail> details, decimal? minimum, decimal? maximum)
    {
        if (minimum is not null)
            details.Add(new(GenerationQuickFactParameter.Minimum, minimum));
        if (maximum is not null)
            details.Add(new(GenerationQuickFactParameter.Maximum, maximum));
    }

    private static GenerationQuickFactOrigin Pinned(GenerationPinOrigin? origin) => origin switch
    {
        GenerationPinOrigin.Manual => GenerationQuickFactOrigin.Manual,
        null => GenerationQuickFactOrigin.Pinned,
        _ => GenerationQuickFactOrigin.Preserved
    };
}
