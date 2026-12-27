using System.Globalization;
using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

// Contagens, não porcentagens: quem lê faz a conta e a margem. Values e Ranks trazem só o que apareceu, em ordem.
public sealed record GenerationSampleCount(int Value, int Count);
public sealed record GenerationSampleAttribute(AttributeKind Kind, GenerationSampleCount[] Values);
public sealed record GenerationSampleTrait(string Id, GenerationSampleCount[] Values);
// Refused: quantas gerações foram recusadas por motivo, com o nome da recusa da prévia. Ausente quando todas couberam.
public sealed record GenerationSampleRefusal(string Error, int Count);
public sealed record GenerationQuickSampleResult(long CampaignRevision, string Version, int Asked, int Accepted, GenerationSampleAttribute[] Attributes,
    GenerationSampleTrait[] Skills, GenerationSampleTrait[] Masteries,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationSampleRefusal[]? Refused = null);

// D09-188 e D09-193: atributos com variabilidade, maestrias e qualquer resultado depois da escolha inteligente não têm fórmula fechada.
// Aqui a própria prévia é gerada muitas vezes com a mesma receita e seeds próprias, e o que saiu é contado. É estimativa, e a tela diz isso.
// As seeds são fixas e não têm relação com a da receita: a mesma pergunta dá a mesma resposta, e ela não adianta o lote que o mestre vai gerar.
public static class GenerationQuickSample
{
    public const string Version = "quick-sample-v1";
    public const int Size = 400;
    // A escolha inteligente custa milhares de contas por candidato; com ela a amostra é menor, e a margem, maior.
    public const int SearchedSize = 100;

    public static Result<GenerationQuickSampleResult> Build(CampaignState state, Guid actor, GenerationQuickRequest request, CancellationToken ct = default)
    {
        static Result<GenerationQuickSampleResult> Fail(string error) => Result<GenerationQuickSampleResult>.Fail(error);
        if (!AccessPolicy.IsGameMaster(state, actor))
            return Fail("not_found");
        if (request.ExpectedRevision != state.Revision)
            return Fail("stale_revision");
        // Plano e concessão são de um candidato só: não há população dele para amostrar.
        if (GenerationQuickOdds.HasPlans(request))
            return Fail("generation_sample_plan_unsupported");
        // A seed e a quantidade da receita não entram na amostra, mas valores inválidos são recusados com o nome de sempre.
        if (!GenerationQuickPreview.ValidSeed(request.Seed) || request.Quantity is < 1 or > 20)
            return Fail("invalid_generation_quick_request");
        var asked = request.Optimization is { Quality: > 0 } ? SearchedSize : Size;
        var rows = new List<GenerationQuickRow>();
        var refused = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var seed = new GenerationSeed(0, GenerationSeed.CurrentAlgorithmVersion, Version, Version, Version);
        for (var draw = 0; draw < asked; draw++)
        {
            ct.ThrowIfCancellationRequested();
            var one = GenerationQuickPreview.Build(state, actor, request with
            {
                SeedOverrides = null,
                Quantity = 1,
                Seed = seed.DeriveSubSeed(Version, (ulong)draw, "seed").ToString(CultureInfo.InvariantCulture)
            });
            if (one.IsSuccess)
                rows.Add(one.Value!.Candidates[0]);
            // O que só este sorteio não coube é resposta, e entra na contagem. Qualquer outra recusa é defeito da receita, com o nome de sempre.
            else if (one.Error == GenerationQuickPreview.LimitsInfeasible || GenerationQuickOdds.DependsOnCandidate(one.Error!)
                || GenerationQuickOdds.OutOfLevel(request, request.Level, one.Error!) is not null)
                refused[one.Error!] = refused.GetValueOrDefault(one.Error!) + 1;
            else
                return Fail(one.Error!);
        }
        static GenerationSampleCount[] Count(IEnumerable<int> values) => [.. values.GroupBy(value => value).OrderBy(group => group.Key).Select(group => new GenerationSampleCount(group.Key, group.Count()))];
        return Result<GenerationQuickSampleResult>.Success(new(state.Revision, Version, asked, rows.Count,
            [.. Enum.GetValues<AttributeKind>().Select(kind => new GenerationSampleAttribute(kind, Count(rows.Select(row => (int)row.Attributes.Single(entry => entry.Kind == kind).Base))))],
            [.. SheetCatalog.Skills.Select(id => new GenerationSampleTrait(id, Count(rows.Select(row => row.Skills.Single(entry => entry.Id == id).Points))))],
            // Vox só aparece quando a receita pede um posto, e aí todos os aceitos têm exatamente esse posto.
            [.. SheetCatalog.Masteries.Where(group => group.Conventional || request.Limits?.VoxRank is not null && group.Id == GenerationQuickPreview.VoxMastery.Id)
                .Select(group => new GenerationSampleTrait(group.Id, Count(rows.Select(row => row.Masteries?.SingleOrDefault(entry => entry.Id == group.Id)?.Rank ?? 0))))],
            refused.Count == 0 ? null : [.. refused.Select(pair => new GenerationSampleRefusal(pair.Key, pair.Value))]));
    }
}
