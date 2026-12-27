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
// Cause: o que impede não é um limite, e sim o lugar nas maestrias (Vox pedido ou treino). Nesse caso nenhum limite é apontado.
public sealed record GenerationQuickLimitRow(decimal Potential, GenerationQuickOddsStatus Status, GenerationQuickLimitConflict[] Conflicts,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Level = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Cause = null);
// Limits: cada limite que, sozinho, já não cabe com os valores fixados deste grupo no candidato. Vazio: só não cabem em conjunto.
public sealed record GenerationQuickPinConflict(GenerationQuickLimitGroup Group, GenerationQuickLimitRef[] Limits);
public sealed record GenerationQuickPinRow(int Slot, GenerationQuickOddsStatus Status, GenerationQuickPinConflict[] Conflicts);
public sealed record GenerationQuickLimitCheckResult(long CampaignRevision, GenerationQuickLimitRow[] Potentials,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickPinRow[]? Pinned = null);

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

        if (request.SeedOverrides is { } overrides && (overrides.Any(item => item is null) || overrides.DistinctBy(item => item.Slot).Count() != overrides.Length))
            return Fail("invalid_generation_stage_seed");

        // A escolha inteligente só troca pontos dentro dos limites: não muda o que cabe, e a conferência monta muitas prévias.
        var unsearched = GenerationQuickOptimization.Unsearched(request.Optimization);
        if (!unsearched.IsSuccess)
            return Fail(unsearched.Error!);
        request = request with { Optimization = unsearched.Value };
        var planned = GenerationQuickOdds.HasPlans(request);
        var recipe = genetics.Value!.Recipe;
        var rows = new List<GenerationQuickLimitRow>();
        // Com nível sorteado, cada nível tem o próprio orçamento: a conferência é por par de nível e Potencial.
        if (GenerationQuickOdds.LevelError(request) is { } levelError)
            return Fail(levelError);
        foreach (var level in GenerationQuickOdds.Levels(request))
            foreach (var choice in recipe?.PotentialChoices ?? [new(request.Potential, 1)])
            {
                // Valores fixados num candidato ficam de fora desta parte: ela é da receita, igual para todos.
                var alone = request with
                {
                    Level = level,
                    LevelChoices = null,
                    SeedOverrides = null,
                    Quantity = planned ? request.Quantity : 1,
                    Genetics = recipe?.PotentialChoices is null ? recipe : recipe with { PotentialChoices = [choice] }
                };
                var row = Row(state, actor, alone, request, limits, choice.Potential, planned);
                if (!row.IsSuccess)
                    return Fail(row.Error!);
                rows.Add(row.Value! with { Level = request.LevelChoices is null ? null : level });
            }
        var pinned = new List<GenerationQuickPinRow>();
        foreach (var item in (request.SeedOverrides ?? []).Where(item => item.AttributePins is not null || item.SkillPins is not null).OrderBy(item => item.Slot))
        {
            var row = PinRow(state, actor, request, limits, item, planned);
            if (!row.IsSuccess)
                return Fail(row.Error!);
            pinned.Add(row.Value!);
        }
        return Result<GenerationQuickLimitCheckResult>.Success(new(state.Revision, rows.ToArray(), pinned.Count == 0 ? null : [.. pinned]));
    }

    // Valores fixados num candidato contra os limites da receita. Só há conflito entre os dois quando cada lado cabe sem o outro;
    // qualquer outra falha fica como desconhecida, sem apontar limite nem valor.
    private static Result<GenerationQuickPinRow> PinRow(CampaignState state, Guid actor, GenerationQuickRequest request,
        GenerationQuickLimits limits, GenerationQuickStageSeed item, bool planned)
    {
        var whole = Probe(limits, item);
        if (whole.IsSuccess)
            return Done(GenerationQuickOddsStatus.Feasible);
        // Vox, treino e trava de maestria deste candidato não são limites, e a receita já foi conferida antes.
        if (whole.Error != GenerationQuickPreview.LimitsInfeasible && !GenerationQuickOdds.DependsOnCandidate(whole.Error!)
            && whole.Error is not (GenerationQuickPreview.VoxOverBudget or GenerationQuickPreview.MasteryLimitsInfeasible or GenerationQuickPreview.TrainingSaturated or "generation_training_exceeds_pin"))
            return Result<GenerationQuickPinRow>.Fail(whole.Error!);
        if (planned || whole.Error != GenerationQuickPreview.LimitsInfeasible)
            return Done(GenerationQuickOddsStatus.Unknown);

        limits = WithoutMasteryCosts(limits);
        var conflicts = new List<GenerationQuickPinConflict>();
        foreach (var group in Enum.GetValues<GenerationQuickLimitGroup>())
        {
            var attributes = group == GenerationQuickLimitGroup.Attributes;
            var own = attributes ? limits with { Skills = null } : limits with { Attributes = null };
            var pins = attributes ? item with { SkillPins = null, MasteryPins = null }
                : item with { AttributesSeed = null, AttributePins = null, MasteryPins = null };
            if ((attributes ? pins.AttributePins is null : pins.SkillPins is null) || Probe(own, pins).IsSuccess)
                continue;
            var entries = Entries(own);
            if (!Probe(own, null).IsSuccess || !Probe(Without(own, entries), pins).IsSuccess)
                continue;
            conflicts.Add(new(group, entries.Where(entry => !Probe(Without(own, entries.Where(other => other != entry)), pins).IsSuccess)
                .Select(entry => entry.Limit).ToArray()));
        }
        return Done(conflicts.Count == 0 ? GenerationQuickOddsStatus.Unknown : GenerationQuickOddsStatus.Excluded, [.. conflicts]);

        // Os candidatos anteriores são refeitos junto porque a genética sai por posição; os seguintes não interferem.
        Result<GenerationQuickResult> Probe(GenerationQuickLimits probe, GenerationQuickStageSeed? pins) =>
            GenerationQuickPreview.Build(state, actor, request with
            {
                Limits = GenerationQuickPreview.CanonicalLimits(probe),
                SeedOverrides = pins is null ? null : [pins],
                Quantity = planned ? request.Quantity : Math.Clamp(item.Slot + 1, 1, request.Quantity)
            });
        Result<GenerationQuickPinRow> Done(GenerationQuickOddsStatus status, GenerationQuickPinConflict[]? found = null) =>
            Result<GenerationQuickPinRow>.Success(new(item.Slot, status, found ?? []));
    }

    private static Result<GenerationQuickLimitRow> Row(CampaignState state, Guid actor, GenerationQuickRequest request,
        GenerationQuickRequest recipe, GenerationQuickLimits limits, decimal potential, bool planned)
    {
        var whole = GenerationQuickPreview.Build(state, actor, request);
        if (whole.IsSuccess)
            return GenerationQuickOdds.TrainingSaturates(recipe, request.Level) == GenerationQuickOddsStatus.Feasible ? Done(GenerationQuickOddsStatus.Feasible)
                : Done(GenerationQuickOddsStatus.Unknown, cause: GenerationQuickPreview.TrainingSaturated);
        if (GenerationQuickOdds.DependsOnCandidate(whole.Error!))
            return Done(GenerationQuickOddsStatus.Unknown);
        if (GenerationQuickOdds.OutOfLevel(recipe, request.Level, whole.Error!) is { } apart)
            return Done(apart, cause: whole.Error);
        if (whole.Error != GenerationQuickPreview.LimitsInfeasible)
            return Result<GenerationQuickLimitRow>.Fail(whole.Error!); // Defeito da receita, não dos limites.
        // Com plano por candidato, a falha pode vir do plano de um deles: nenhum limite é apontado.
        if (planned)
            return Done(GenerationQuickOddsStatus.Unknown);

        limits = WithoutMasteryCosts(limits);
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
        Result<GenerationQuickLimitRow> Done(GenerationQuickOddsStatus status, GenerationQuickLimitConflict[]? found = null, string? cause = null) =>
            Result<GenerationQuickLimitRow>.Success(new(potential, status, found ?? [], Cause: cause));
    }

    // Um limite só pode levar a culpa do próprio grupo. Vox e treino gastam ou enchem maestrias, e fariam os testes abaixo falharem por outro motivo.
    private static GenerationQuickLimits WithoutMasteryCosts(GenerationQuickLimits limits) => limits with { VoxRank = null, Training = null, Role = null, Masteries = limits.Masteries?.Where(limit => !limit.Racial).Select(limit => limit with { Minimum = null, Maximum = null }).ToArray() };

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
            skills.Where(limit => limit.Excluded || (limit.Minimum ?? limit.Maximum ?? limit.Weight) is not null).ToArray(), limits.Masteries);
    }

    private static Result<GenerationQuickLimitCheckResult> Fail(string error) => Result<GenerationQuickLimitCheckResult>.Fail(error);
}
