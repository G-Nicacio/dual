using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

public enum GenerationQuickOddsStatus { Feasible, Excluded, Unknown }
public sealed record GenerationQuickPotentialOdds(decimal Potential, int Weight, GenerationQuickOddsStatus Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Cause = null);
// Cause: por que o nível não cabe ou não dá para dizer, com o mesmo nome da recusa da prévia.
public sealed record GenerationQuickLevelOdds(int Level, int Weight, GenerationQuickOddsStatus Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Cause = null);
// Faixa pedida para o estoque verdadeiro: sem moda, cada inteiro dela tem o mesmo peso no sorteio.
public sealed record GenerationQuickStockOdds(long Minimum, long Maximum, GenerationQuickOddsStatus Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? Mode = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationStockCurve? Curve = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? Spread = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickStockMixture? Mixture = null);
// Chance pedida para a especialização extrema, em porcentagem. Status diz se o evento, saindo, cabe na receita: em todo nível e
// Potencial possíveis, em nenhum, ou depende de qual sair. Trava posta depois num candidato não entra nesta conta.
public sealed record GenerationQuickExtremeOdds(decimal Percent, GenerationQuickOddsStatus Status);
// Resultado final de uma perícia, em pontos comprados. FirstPoint é só o peso dela entre as que ainda podem receber;
// nulo quando ela não entra no sorteio, por já estar no máximo ou porque os mínimos gastam o orçamento inteiro.
public sealed record GenerationQuickSkillChance(string Id, decimal Weight, double? FirstPoint, int Maximum, double Mean, double AtLeastOne, double AtMaximum);
public sealed record GenerationQuickSkillOdds(GenerationQuickOddsStatus Status, int DrawnPoints, GenerationQuickSkillChance[] Skills);
public sealed record GenerationQuickOddsResult(long CampaignRevision, GenerationQuickPotentialOdds[] Potentials,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickStockOdds? Stock, GenerationQuickSkillOdds Skills,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickLevelOdds[]? Levels = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickExtremeOdds? Extreme = null);

// Quais Potenciais pedidos cabem na receita (D09-188, D09-193, QA-01). Consulta privada, só leitura: não sorteia por fora,
// não muda o sorteio nem entra na prévia ou no rascunho. Cada valor é testado sozinho pelo próprio motor.
public static class GenerationQuickOdds
{
    public static Result<GenerationQuickOddsResult> Build(CampaignState state, Guid actor, GenerationQuickRequest request)
    {
        if (!AccessPolicy.IsGameMaster(state, actor))
            return Fail("not_found");
        if (request.ExpectedRevision != state.Revision)
            return Fail("stale_revision");
        var genetics = QuickGeneticsRules.Normalize(request.Genetics);
        if (!genetics.IsSuccess)
            return Fail(genetics.Error!);
        var recipe = genetics.Value!.Recipe;
        if (request.Quantity is < 1 or > 20)
            return Fail("invalid_generation_quick_request");

        if (LevelError(request) is { } levelError)
            return Fail(levelError);
        var unsearched = GenerationQuickOptimization.Unsearched(request.Optimization);
        if (!unsearched.IsSuccess)
            return Fail(unsearched.Error!);

        // Sem plano por candidato, todos seguem a mesma receita e um basta. Com plano, cada um tem o próprio, e só vale "cabe" se couber em todos.
        var planned = HasPlans(request);
        var potentials = recipe?.PotentialChoices ?? [new(request.Potential, 1)];
        var levels = Levels(request);
        // Um teste por par de nível e Potencial: o nível muda o orçamento, e um limite pode caber num par e não em outro.
        var statuses = new GenerationQuickOddsStatus[levels.Length, potentials.Length];
        var causes = new string?[potentials.Length];
        var levelCauses = new string?[levels.Length];
        var stock = new List<GenerationQuickOddsStatus>();
        var extreme = new List<GenerationQuickOddsStatus>();
        GenerationQuickResult? built = null;
        for (var row = 0; row < levels.Length; row++)
            for (var column = 0; column < potentials.Length; column++)
            {
                var alone = recipe?.PotentialChoices is null ? recipe : recipe with { PotentialChoices = [potentials[column]] };
                // A genética é sorteada antes das regenerações e não muda com elas.
                var probe = Probe(levels[row], alone);
                GenerationQuickOddsStatus status;
                if (probe.IsSuccess)
                    status = GenerationQuickOddsStatus.Feasible;
                else if (probe.Error == GenerationQuickPreview.LimitsInfeasible)
                    status = planned ? GenerationQuickOddsStatus.Unknown : GenerationQuickOddsStatus.Excluded;
                else if (DependsOnCandidate(probe.Error!))
                    status = GenerationQuickOddsStatus.Unknown;
                else if (OutOfLevel(request, levels[row], probe.Error!) is { } known)
                    status = known;
                else
                    return Fail(probe.Error!); // Defeito da receita inteira, não deste par.
                var cause = probe.Error;
                // O teste sorteou um treino só. Se outro treino da receita encheria as maestrias, "coube" não vale para todos.
                if (status == GenerationQuickOddsStatus.Feasible && TrainingSaturates(request, levels[row]) != GenerationQuickOddsStatus.Feasible)
                    (status, cause) = (GenerationQuickOddsStatus.Unknown, GenerationQuickPreview.TrainingSaturated);
                statuses[row, column] = status;
                causes[column] ??= cause;
                levelCauses[row] ??= cause;
                built ??= probe.Value;
                if (request.ExtremeChance is not null && probe.IsSuccess)
                    extreme.AddRange(probe.Value!.Candidates.Select(row => row.Extreme is { Problem: null } ? GenerationQuickOddsStatus.Feasible : GenerationQuickOddsStatus.Excluded));
                // O estoque só entra nos recursos, depois de atributos e perícias prontos, e nenhum limite desta receita o restringe.
                // Os dois extremos da faixa são montados pelo motor; se um deles não couber, a chance efetiva fica desconhecida.
                // Isso vale só enquanto limite, custo e escolha não dependerem do estoque; conferir extremos não é prova universal.
                if (recipe?.StockRange is { } range)
                    stock.Add(status == GenerationQuickOddsStatus.Feasible
                        && !(Probe(levels[row], alone! with { StockRange = new(range.Lowest, range.Lowest) }).IsSuccess
                            && Probe(levels[row], alone! with { StockRange = new(range.Highest, range.Highest) }).IsSuccess)
                        ? GenerationQuickOddsStatus.Unknown : status);
            }
        var (levelStatuses, potentialStatuses) = Margins(statuses);
        var overall = Overall(levelStatuses);
        var rows = recipe?.PotentialChoices is null ? [] : potentials.Select((choice, column) => new GenerationQuickPotentialOdds(choice.Potential,
            choice.Weight, potentialStatuses[column], potentialStatuses[column] == GenerationQuickOddsStatus.Feasible ? null : causes[column])).ToArray();
        // O sorteio de perícias tem sequência própria, e nenhuma etapa seguinte recusa a ficha por causa dele. O orçamento de
        // perícias depende só do nível, não do Potencial. Com plano por candidato isso não foi demonstrado: fica desconhecido.
        // Com nível sorteado seria preciso misturar um orçamento por nível, conta que ainda não existe aqui: também desconhecido.
        // A escolha inteligente troca pontos depois do sorteio, e a chance do resultado final não tem conta fechada.
        // Com competência secundária, os mínimos mudam de candidato para candidato.
        var skillStatus = overall == GenerationQuickOddsStatus.Excluded ? overall
            : planned || request.LevelChoices is not null || request.Optimization is { Quality: > 0 }
            || request.Limits?.Secondary?.SkillPoints is not null ? GenerationQuickOddsStatus.Unknown : overall;
        var drawnPoints = 0;
        GenerationQuickSkillChance[] skills = [];
        if (skillStatus == GenerationQuickOddsStatus.Feasible)
        {
            var odds = CandidateSkillGeneration.Odds(request.Level, GenerationQuickPreview.SkillPreferences(built!.SkillPriorities, built.Limits),
                GenerationQuickVariability.ForSkills(built.Variability, built.VariabilityOverrides));
            if (!odds.IsSuccess)
                return Fail(odds.Error!);
            drawnPoints = built.Budget.Skills - odds.Value!.Sum(row => row.Minimum);
            var open = odds.Value!.Where(row => row.Minimum < row.Maximum).ToArray();
            var weights = open.Sum(row => row.Weight);
            skills = odds.Value!.Select(row => new GenerationQuickSkillChance(row.Id, row.Weight,
                drawnPoints == 0 || row.Minimum == row.Maximum ? null : weights == 0 ? 1.0 / open.Length : (double)(row.Weight / weights),
                row.Maximum, row.Mean, row.AtLeast.FirstOrDefault(), row.Maximum == 0 ? 1 : row.AtLeast[^1])).ToArray();
        }
        return Result<GenerationQuickOddsResult>.Success(new(state.Revision, rows,
            recipe?.StockRange is { } asked ? new(asked.Minimum, asked.Maximum, Overall(stock), asked.Mode, asked.Curve, asked.Spread, asked.Mixture) : null, new(skillStatus, drawnPoints, skills),
            request.LevelChoices?.OrderBy(choice => choice.Level).Select((choice, row) => new GenerationQuickLevelOdds(choice.Level, choice.Weight, levelStatuses[row],
                levelStatuses[row] == GenerationQuickOddsStatus.Feasible ? null : levelCauses[row])).ToArray(),
            request.ExtremeChance is { } percent ? new(percent, extreme.Distinct().Count() switch
            {
                0 => overall,
                1 when overall != GenerationQuickOddsStatus.Unknown => extreme[0],
                _ => GenerationQuickOddsStatus.Unknown
            }) : null));

        static GenerationQuickOddsStatus Overall(IReadOnlyCollection<GenerationQuickOddsStatus> all) => all.Contains(GenerationQuickOddsStatus.Unknown)
            ? GenerationQuickOddsStatus.Unknown : all.Contains(GenerationQuickOddsStatus.Feasible)
            ? GenerationQuickOddsStatus.Feasible : GenerationQuickOddsStatus.Excluded;

        Result<GenerationQuickResult> Probe(int level, GenerationQuickGenetics? drawn) => GenerationQuickPreview.Build(state, actor, request with
        {
            Level = level,
            LevelChoices = null,
            SeedOverrides = null,
            // Ela só troca pontos dentro dos mesmos limites: não muda o que cabe, e o teste fica mais barato sem ela.
            Optimization = unsearched.Value,
            // Evento sempre presente no teste: mostra se ele cabe, e ele nunca recusa a ficha.
            ExtremeChance = request.ExtremeChance is null ? null : 100,
            Quantity = planned ? request.Quantity : 1,
            Genetics = drawn
        });
    }

    // Nível e Potencial saem em separado. Quem dá o mesmo resultado em todos os pares fica com ele. Os mistos só têm chance efetiva
    // própria quando os pares que cabem são todas as combinações entre o que cabe em alguma; fora disso, fica desconhecido.
    private static (GenerationQuickOddsStatus[] Levels, GenerationQuickOddsStatus[] Potentials) Margins(GenerationQuickOddsStatus[,] pairs)
    {
        var rows = Enumerable.Range(0, pairs.GetLength(0)).Select(row => Enumerable.Range(0, pairs.GetLength(1)).Select(column => pairs[row, column]).ToArray()).ToArray();
        var columns = Enumerable.Range(0, pairs.GetLength(1)).Select(column => rows.Select(row => row[column]).ToArray()).ToArray();
        static bool Out(GenerationQuickOddsStatus[] line) => line.All(status => status == GenerationQuickOddsStatus.Excluded);
        var closed = rows.Where(row => !Out(row)).All(row => row.Where((_, column) => !Out(columns[column])).All(status => status == GenerationQuickOddsStatus.Feasible));
        GenerationQuickOddsStatus Read(GenerationQuickOddsStatus[] line) => line.Distinct().Count() == 1 ? line[0]
            : closed ? GenerationQuickOddsStatus.Feasible : GenerationQuickOddsStatus.Unknown;
        return (rows.Select(Read).ToArray(), columns.Select(Read).ToArray());
    }

    // As mesmas recusas da prévia, com o mesmo nome: os testes abaixo trocam o sorteio por um nível fixo e não as fariam.
    internal static string? LevelError(GenerationQuickRequest request) => request.LevelChoices is null ? null
        : QuickOriginRules.Resolve(request.OriginPreset) is { } origin && !GenerationQuickPreview.ValidLevel(request, origin) ? "invalid_generation_quick_request"
        : HasPlans(request) ? "generation_level_plan_unsupported"
        : QuickOriginRules.Resolve(request.OriginPreset) is not { } known || GenerationQuickPreview.ValidLevels(request.LevelChoices, GenerationQuickPreview.DrawnLevelCap(known)) ? null : "invalid_generation_quick_levels";

    internal static int[] Levels(GenerationQuickRequest request) => request.LevelChoices is null ? [request.Level]
        : request.LevelChoices.Select(choice => choice.Level).Order().ToArray();

    internal static bool HasPlans(GenerationQuickRequest request) => request.InitialRelics is not null || request.InitialProfanes is not null
        || request.InitialAvatars is not null || request.InitialFirstEchoes is not null || request.InitialImmortals is not null
        || request.InitialNaturals is { Length: > 0 };

    // Falta de lugar nas maestrias que não é defeito da receita inteira. O Vox pedido cabe ou não conforme o nível: com nível sorteado, só
    // aquele nível sai. Treino que enche as maestrias depende do que cada candidato tirou; se nenhum sorteio couber, vale a regra do Vox.
    // Nulo: não é este o caso, ou o nível é fixo e ninguém caberia.
    internal static GenerationQuickOddsStatus? OutOfLevel(GenerationQuickRequest request, int level, string error)
    {
        GenerationQuickOddsStatus? excluded = request.LevelChoices is null ? null : GenerationQuickOddsStatus.Excluded;
        // Posto pedido na receita: sem treino sorteado, caber ou não depende só do nível; com ele, depende do que cada candidato tirou.
        if (error == GenerationQuickPreview.MasteryLimitsInfeasible)
            return request.Limits?.Training is { Length: > 0 } ? GenerationQuickOddsStatus.Unknown : excluded;
        return error == GenerationQuickPreview.VoxOverBudget ? excluded : error != GenerationQuickPreview.TrainingSaturated ? null
            : TrainingSaturates(request, level) == GenerationQuickOddsStatus.Excluded ? excluded : GenerationQuickOddsStatus.Unknown;
    }

    // Com o menor e com o maior treino que a receita pode sortear: sempre sobra lugar para o orçamento, nunca sobra, ou depende do sorteio.
    internal static GenerationQuickOddsStatus TrainingSaturates(GenerationQuickRequest request, int level)
    {
        if (request.Limits?.Training is not { Length: > 0 } training)
            return GenerationQuickOddsStatus.Feasible;
        var free = 5 * SheetCatalog.Masteries.Count(group => group.Conventional) + (request.Limits.VoxRank ?? 0) - SheetRules.Budget(level).Masteries;
        return training.Sum(item => item.Ranks.Max(option => option.Rank)) <= free ? GenerationQuickOddsStatus.Feasible
            : training.Sum(item => item.Ranks.Min(option => option.Rank)) > free ? GenerationQuickOddsStatus.Excluded : GenerationQuickOddsStatus.Unknown;
    }

    // Falhas do sorteio, do plano ou da concessão de um candidato: não dizem se os limites cabem.
    internal static bool DependsOnCandidate(string error) =>
        error is "generation_first_echo_control_below_floor" or "generation_genetics_sampling_limit"
            or GenerationQuickPreview.NaturalLimitsInfeasible or GenerationQuickPreview.NaturalCostExceedsBudget;

    private static Result<GenerationQuickOddsResult> Fail(string error) => Result<GenerationQuickOddsResult>.Fail(error);
}
