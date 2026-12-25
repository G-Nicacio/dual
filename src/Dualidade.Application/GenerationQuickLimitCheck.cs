using System.Text.Json.Serialization;
using Dualidade.Domain;

namespace Dualidade.Application;

public enum GenerationQuickLimitGroup { Attributes, Skills }
public enum GenerationQuickLimitSide { Minimum, Maximum, Excluded }
public sealed record GenerationQuickLimitRef(GenerationQuickLimitSide Side,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AttributeKind? Attribute = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Skill = null);
// Um grupo que não cabe nem sozinho. Singles: cada limite que, retirado sozinho, faz o grupo caber.
// Os dois últimos: o grupo caberia sem nenhum mínimo, ou sem nenhum máximo e nenhuma exclusão.
public sealed record GenerationQuickLimitConflict(GenerationQuickLimitGroup Group, GenerationQuickLimitRef[] Singles,
    bool FitsWithoutMinimums, bool FitsWithoutCeilings);
public sealed record GenerationQuickLimitRow(decimal Potential, GenerationQuickOddsStatus Status, GenerationQuickLimitConflict[] Conflicts);
public sealed record GenerationQuickLimitCheckResult(long CampaignRevision, GenerationQuickLimitRow[] Potentials);

// Qual limite não coube (D09-188). Consulta privada, só leitura. Cada resposta é um teste no próprio motor com um limite a menos;
// nenhuma conta de orçamento é refeita aqui, e a prévia continua recusando a receita como foi pedida.
public static class GenerationQuickLimitCheck
{
    private sealed record Entry(GenerationQuickLimitRef Limit, int Index);

    public static Result<GenerationQuickLimitCheckResult> Build(CampaignState state, Guid actor, GenerationQuickRequest request)
    {
        if (!AccessPolicy.IsGameMaster(state, actor))
            return Fail("not_found");
        if (request.ExpectedRevision != state.Revision)
            return Fail("stale_revision");
        var genetics = QuickGeneticsRules.Normalize(request.Genetics);
        if (!genetics.IsSuccess)
            return Fail(genetics.Error!);
        if (request.Limits is not { } limits || limits.Attributes is not { Length: > 0 } && limits.Skills is not { Length: > 0 })
            return Fail("generation_quick_limits_nothing_set");
        if (request.Quantity is < 1 or > 20)
            return Fail("invalid_generation_quick_request");

        var planned = GenerationQuickOdds.HasPlans(request);
        var recipe = genetics.Value!.Recipe;
        var rows = new List<GenerationQuickLimitRow>();
        foreach (var choice in recipe?.PotentialChoices ?? [new(request.Potential, 1)])
        {
            // Valores fixados num candidato ficam de fora: a conferência é da receita, igual para todos.
            var alone = request with
            {
                SeedOverrides = null,
                Quantity = planned ? request.Quantity : 1,
                Genetics = recipe?.PotentialChoices is null ? recipe : recipe with { PotentialChoices = [choice] }
            };
            var row = Row(state, actor, alone, limits, choice.Potential, planned);
            if (!row.IsSuccess)
                return Fail(row.Error!);
            rows.Add(row.Value!);
        }
        return Result<GenerationQuickLimitCheckResult>.Success(new(state.Revision, rows.ToArray()));
    }

    private static Result<GenerationQuickLimitRow> Row(CampaignState state, Guid actor, GenerationQuickRequest request,
        GenerationQuickLimits limits, decimal potential, bool planned)
    {
        var whole = GenerationQuickPreview.Build(state, actor, request);
        if (whole.IsSuccess)
            return Done(GenerationQuickOddsStatus.Feasible);
        if (GenerationQuickOdds.DependsOnCandidate(whole.Error!))
            return Done(GenerationQuickOddsStatus.Unknown);
        if (whole.Error != GenerationQuickPreview.LimitsInfeasible)
            return Result<GenerationQuickLimitRow>.Fail(whole.Error!); // Defeito da receita, não dos limites.
        // Com plano por candidato, a falha pode vir do plano de um deles: nenhum limite é apontado.
        if (planned)
            return Done(GenerationQuickOddsStatus.Unknown);

        // O orçamento de perícias não depende dos atributos: cada grupo é conferido sem o outro, e os dois podem aparecer.
        var conflicts = new List<GenerationQuickLimitConflict>();
        foreach (var group in Enum.GetValues<GenerationQuickLimitGroup>())
        {
            var own = group == GenerationQuickLimitGroup.Attributes ? limits with { Skills = null } : limits with { Attributes = null };
            if (Fits(own))
                continue;
            var entries = Entries(own);
            conflicts.Add(new(group, entries.Where(entry => Fits(Without(own, [entry]))).Select(entry => entry.Limit).ToArray(),
                Fits(Without(own, entries.Where(entry => entry.Limit.Side == GenerationQuickLimitSide.Minimum))),
                Fits(Without(own, entries.Where(entry => entry.Limit.Side != GenerationQuickLimitSide.Minimum)))));
        }
        return Done(conflicts.Count == 0 ? GenerationQuickOddsStatus.Unknown : GenerationQuickOddsStatus.Excluded, [.. conflicts]);

        bool Fits(GenerationQuickLimits probe) => GenerationQuickPreview.Build(state, actor, request with { Limits = probe }).IsSuccess;
        Result<GenerationQuickLimitRow> Done(GenerationQuickOddsStatus status, GenerationQuickLimitConflict[]? found = null) =>
            Result<GenerationQuickLimitRow>.Success(new(potential, status, found ?? []));
    }

    private static Entry[] Entries(GenerationQuickLimits limits)
    {
        var entries = new List<Entry>();
        foreach (var (limit, index) in (limits.Attributes ?? []).Select((limit, index) => (limit, index)))
        {
            if (limit.Minimum is not null)
                entries.Add(new(new(GenerationQuickLimitSide.Minimum, limit.Kind), index));
            if (limit.Maximum is not null)
                entries.Add(new(new(GenerationQuickLimitSide.Maximum, limit.Kind), index));
        }
        foreach (var (limit, index) in (limits.Skills ?? []).Select((limit, index) => (limit, index)))
        {
            if (limit.Minimum is not null)
                entries.Add(new(new(GenerationQuickLimitSide.Minimum, Skill: limit.Id), index));
            if (limit.Maximum is not null)
                entries.Add(new(new(GenerationQuickLimitSide.Maximum, Skill: limit.Id), index));
            if (limit.Excluded)
                entries.Add(new(new(GenerationQuickLimitSide.Excluded, Skill: limit.Id), index));
        }
        return [.. entries];
    }

    // Só tira limites; o peso fica. Um limite que ficou vazio sai da lista, porque a prévia o recusaria.
    private static GenerationQuickLimits Without(GenerationQuickLimits limits, IEnumerable<Entry> removed)
    {
        var attributes = limits.Attributes?.ToArray() ?? [];
        var skills = limits.Skills?.ToArray() ?? [];
        foreach (var (limit, index) in removed)
        {
            if (limit.Attribute is not null)
                attributes[index] = limit.Side == GenerationQuickLimitSide.Minimum
                    ? attributes[index] with { Minimum = null } : attributes[index] with { Maximum = null };
            else
                skills[index] = limit.Side switch
                {
                    GenerationQuickLimitSide.Minimum => skills[index] with { Minimum = null },
                    GenerationQuickLimitSide.Maximum => skills[index] with { Maximum = null },
                    _ => skills[index] with { Excluded = false }
                };
        }
        return new(attributes.Where(limit => (limit.Minimum ?? limit.Maximum ?? limit.Weight) is not null).ToArray(),
            skills.Where(limit => limit.Excluded || (limit.Minimum ?? limit.Maximum ?? limit.Weight) is not null).ToArray());
    }

    private static Result<GenerationQuickLimitCheckResult> Fail(string error) => Result<GenerationQuickLimitCheckResult>.Fail(error);
}
