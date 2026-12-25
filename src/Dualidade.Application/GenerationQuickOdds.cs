using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Application;

public enum GenerationQuickOddsStatus { Feasible, Excluded, Unknown }
public sealed record GenerationQuickPotentialOdds(decimal Potential, int Weight, GenerationQuickOddsStatus Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Cause = null);
public sealed record GenerationQuickOddsResult(long CampaignRevision, GenerationQuickPotentialOdds[] Potentials);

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
        if (genetics.Value!.Recipe is not { PotentialChoices: { } choices } recipe)
            return Fail("generation_quick_odds_nothing_drawn");
        if (request.Quantity is < 1 or > 20)
            return Fail("invalid_generation_quick_request");

        // Sem plano por candidato, todos seguem a mesma receita e um basta. Com plano, cada um tem o próprio, e só vale "cabe" se couber em todos.
        var planned = HasPlans(request);
        var rows = new List<GenerationQuickPotentialOdds>();
        foreach (var choice in choices)
        {
            // A genética é sorteada antes das regenerações e não muda com elas.
            var probe = GenerationQuickPreview.Build(state, actor, request with
            {
                SeedOverrides = null,
                Quantity = planned ? request.Quantity : 1,
                Genetics = recipe with { PotentialChoices = [choice] }
            });
            GenerationQuickOddsStatus status;
            if (probe.IsSuccess)
                status = GenerationQuickOddsStatus.Feasible;
            else if (probe.Error == GenerationQuickPreview.LimitsInfeasible)
                status = planned ? GenerationQuickOddsStatus.Unknown : GenerationQuickOddsStatus.Excluded;
            else if (DependsOnCandidate(probe.Error!))
                status = GenerationQuickOddsStatus.Unknown;
            else
                return Fail(probe.Error!); // Defeito da receita inteira, não deste Potencial.
            rows.Add(new(choice.Potential, choice.Weight, status, probe.Error));
        }
        return Result<GenerationQuickOddsResult>.Success(new(state.Revision, rows.ToArray()));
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
