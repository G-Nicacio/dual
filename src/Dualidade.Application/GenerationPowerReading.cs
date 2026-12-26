using Dualidade.Domain;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

// Reference em branco usa o nível, o Potencial e o estoque fixos da receita.
public sealed record GenerationPowerRequest(GenerationQuickRequest Recipe, PowerReference? Reference = null);
// Partial: o candidato tem Relíquia, Avatar, Eco, Imortalidade ou natureza especial que estas contas não medem. O valor é o piso do que ele mostra.
public sealed record GenerationPowerRow(int Slot, bool Partial, PowerReading Reading);
public sealed record GenerationPowerResult(long CampaignRevision, string Version, PowerReference Reference, ReferenceOpponent Opponent,
    EvaluationDimension[] Measured, EvaluationDimension[] Unmeasured, GenerationPowerRow[] Candidates);

// D09-169 e D09-170: índice por dimensão, com contexto e cobertura à vista. Não há nota somada, nem ligação com o nível de ameaça narrativo.
// Consulta privada, só leitura: refaz a prévia da mesma receita e mede. Não entra na prévia, no rascunho nem na confirmação.
public static class GenerationPowerReading
{
    public const string Version = "power-reading-v1";
    public const string MasteriesUnavailable = "generation_power_masteries_unavailable";
    private static readonly EvaluationDimension[] Measured = [EvaluationDimension.Offense, EvaluationDimension.Defense, EvaluationDimension.Sustainability,
        EvaluationDimension.Movement, EvaluationDimension.ActionEconomy, EvaluationDimension.Versatility];

    public static Result<GenerationPowerResult> Build(CampaignState state, Guid actor, GenerationPowerRequest request)
    {
        if (request?.Recipe is not { } recipe)
            return Result<GenerationPowerResult>.Fail("invalid_generation_quick_request");
        var reference = request.Reference ?? new(recipe.Level, recipe.Potential, recipe.EnergyStock);
        var candidates = new SortedDictionary<int, CandidateMasteries>();
        var built = GenerationQuickPreview.BuildCore(state, actor, recipe, (slot, candidate) => candidates[slot] = candidate);
        if (!built.IsSuccess)
            return Result<GenerationPowerResult>.Fail(built.Error!);
        var opponent = CandidateOptimization.Opponent(reference);
        if (!opponent.IsSuccess)
            return Result<GenerationPowerResult>.Fail(opponent.Error!);
        if (candidates.Count != built.Value!.Candidates.Length)
            return Result<GenerationPowerResult>.Fail(MasteriesUnavailable);
        var partial = GenerationQuickOdds.HasPlans(recipe with { InitialNaturals = null }) || recipe.OriginPreset is not null;
        var rows = new List<GenerationPowerRow>();
        foreach (var (slot, candidate) in candidates)
        {
            var reading = CandidateOptimization.Read(candidate, reference);
            if (!reading.IsSuccess)
                return Result<GenerationPowerResult>.Fail(reading.Error!);
            rows.Add(new(slot, partial, reading.Value!));
        }
        return Result<GenerationPowerResult>.Success(new(state.Revision, Version, reference, opponent.Value!, Measured,
            [.. Enum.GetValues<EvaluationDimension>().Except(Measured)], [.. rows]));
    }
}
