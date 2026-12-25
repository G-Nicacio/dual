using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

public enum GenerationQuickOddsStatus { Feasible, Excluded, Unknown }
public sealed record GenerationQuickPotentialOdds(decimal Potential, int Weight, GenerationQuickOddsStatus Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Cause = null);
// Faixa pedida para o estoque verdadeiro: cada inteiro dela tem o mesmo peso no sorteio.
public sealed record GenerationQuickStockOdds(long Minimum, long Maximum, GenerationQuickOddsStatus Status);
// Resultado final de uma perícia, em pontos comprados. FirstPoint é só o peso dela entre as que ainda podem receber;
// nulo quando ela não entra no sorteio, por já estar no máximo ou porque os mínimos gastam o orçamento inteiro.
public sealed record GenerationQuickSkillChance(string Id, decimal Weight, double? FirstPoint, int Maximum, double Mean, double AtLeastOne, double AtMaximum);
public sealed record GenerationQuickSkillOdds(GenerationQuickOddsStatus Status, int DrawnPoints, GenerationQuickSkillChance[] Skills);
public sealed record GenerationQuickOddsResult(long CampaignRevision, GenerationQuickPotentialOdds[] Potentials,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickStockOdds? Stock, GenerationQuickSkillOdds Skills);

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

        // Sem plano por candidato, todos seguem a mesma receita e um basta. Com plano, cada um tem o próprio, e só vale "cabe" se couber em todos.
        var planned = HasPlans(request);
        var rows = new List<GenerationQuickPotentialOdds>();
        var stock = new List<GenerationQuickOddsStatus>();
        var statuses = new List<GenerationQuickOddsStatus>();
        GenerationQuickResult? built = null;
        foreach (var choice in recipe?.PotentialChoices ?? [new(request.Potential, 1)])
        {
            var alone = recipe?.PotentialChoices is null ? recipe : recipe with { PotentialChoices = [choice] };
            // A genética é sorteada antes das regenerações e não muda com elas.
            var probe = Probe(alone);
            GenerationQuickOddsStatus status;
            if (probe.IsSuccess)
                status = GenerationQuickOddsStatus.Feasible;
            else if (probe.Error == GenerationQuickPreview.LimitsInfeasible)
                status = planned ? GenerationQuickOddsStatus.Unknown : GenerationQuickOddsStatus.Excluded;
            else if (DependsOnCandidate(probe.Error!))
                status = GenerationQuickOddsStatus.Unknown;
            else
                return Fail(probe.Error!); // Defeito da receita inteira, não deste Potencial.
            statuses.Add(status);
            built ??= probe.Value;
            if (recipe?.PotentialChoices is not null)
                rows.Add(new(choice.Potential, choice.Weight, status, probe.Error));
            // O estoque só entra nos recursos, depois de atributos e perícias prontos, e nenhum limite desta receita o restringe.
            // Os dois extremos da faixa são montados pelo motor; se um deles não couber, a chance efetiva fica desconhecida.
            // Isso vale só enquanto limite, custo e escolha não dependerem do estoque; conferir extremos não é prova universal.
            if (recipe?.StockRange is { } range)
                stock.Add(status == GenerationQuickOddsStatus.Feasible
                    && !(Probe(alone! with { StockRange = new(range.Minimum, range.Minimum) }).IsSuccess
                        && Probe(alone! with { StockRange = new(range.Maximum, range.Maximum) }).IsSuccess)
                    ? GenerationQuickOddsStatus.Unknown : status);
        }
        // O sorteio de perícias tem sequência própria, e nenhuma etapa seguinte recusa a ficha por causa dele. O orçamento de
        // perícias depende só do nível, não do Potencial. Com plano por candidato isso não foi demonstrado: fica desconhecido.
        var skillStatus = planned ? GenerationQuickOddsStatus.Unknown : Overall(statuses);
        var drawnPoints = 0;
        GenerationQuickSkillChance[] skills = [];
        if (skillStatus == GenerationQuickOddsStatus.Feasible)
        {
            var odds = CandidateSkillGeneration.Odds(request.Level, GenerationQuickPreview.SkillPreferences(built!.SkillPriorities, built.Limits));
            if (!odds.IsSuccess)
                return Fail(odds.Error!);
            drawnPoints = built.Budget.Skills - odds.Value!.Sum(row => row.Minimum);
            var open = odds.Value!.Where(row => row.Minimum < row.Maximum).ToArray();
            var weights = open.Sum(row => row.Weight);
            skills = odds.Value!.Select(row => new GenerationQuickSkillChance(row.Id, row.Weight,
                drawnPoints == 0 || row.Minimum == row.Maximum ? null : weights == 0 ? 1.0 / open.Length : (double)(row.Weight / weights),
                row.Maximum, row.Mean, row.AtLeast.FirstOrDefault(), row.Maximum == 0 ? 1 : row.AtLeast[^1])).ToArray();
        }
        return Result<GenerationQuickOddsResult>.Success(new(state.Revision, rows.ToArray(),
            recipe?.StockRange is { } asked ? new(asked.Minimum, asked.Maximum, Overall(stock)) : null, new(skillStatus, drawnPoints, skills)));

        static GenerationQuickOddsStatus Overall(List<GenerationQuickOddsStatus> all) => all.Contains(GenerationQuickOddsStatus.Unknown)
            ? GenerationQuickOddsStatus.Unknown : all.Contains(GenerationQuickOddsStatus.Feasible)
            ? GenerationQuickOddsStatus.Feasible : GenerationQuickOddsStatus.Excluded;

        Result<GenerationQuickResult> Probe(GenerationQuickGenetics? drawn) => GenerationQuickPreview.Build(state, actor, request with
        {
            SeedOverrides = null,
            Quantity = planned ? request.Quantity : 1,
            Genetics = drawn
        });
    }

    internal static bool HasPlans(GenerationQuickRequest request) => request.InitialRelics is not null || request.InitialProfanes is not null
        || request.InitialAvatars is not null || request.InitialFirstEchoes is not null || request.InitialImmortals is not null
        || request.InitialNaturals is { Length: > 0 };

    // Falhas do sorteio, do plano ou da concessão de um candidato: não dizem se os limites cabem.
    internal static bool DependsOnCandidate(string error) =>
        error is "generation_first_echo_control_below_floor" or "generation_genetics_sampling_limit"
            or GenerationQuickPreview.NaturalLimitsInfeasible or GenerationQuickPreview.NaturalCostExceedsBudget;

    private static Result<GenerationQuickOddsResult> Fail(string error) => Result<GenerationQuickOddsResult>.Fail(error);
}
