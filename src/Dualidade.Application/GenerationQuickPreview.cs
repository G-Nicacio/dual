using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Dualidade.Domain;
using Dualidade.Rules;
using Dualidade.Rules.Generation;

namespace Dualidade.Application;

// A deliberately partial, read-only UI recipe. No trusted evidence or canonical confirmation input.
// Por que um valor está fixado (D09-191). Ausente em rascunhos anteriores: a origem não foi registrada e não é presumida.
// É só informação da prévia: não altera sorteio, orçamento nem confirmação.
public enum GenerationPinOrigin { Preserved = 1, Manual }
public sealed record GenerationQuickAttributePin(AttributeKind Kind, int Invested,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationPinOrigin? Origin = null);
public sealed record GenerationQuickSkillPin(string Id, int Points,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationPinOrigin? Origin = null);
public sealed record GenerationQuickMasteryPin(string Id, int Rank,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationPinOrigin? Origin = null);
public sealed record GenerationQuickStageSeed(int Slot, string? SkillsSeed = null, string? MasteriesSeed = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? AttributesSeed = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickAttributePin[]? AttributePins = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickSkillPin[]? SkillPins = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickMasteryPin[]? MasteryPins = null);
// Limites opcionais do mestre (D09-047 e D09-055), iguais para toda a população. Atributo conta natural mais investido;
// perícia conta os ranks comprados. São da receita de geração: não viram regra da ficha.
public sealed record GenerationQuickAttributeLimit(AttributeKind Kind,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Minimum = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Maximum = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Weight = null);
public sealed record GenerationQuickSkillLimit(string Id,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Minimum = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Maximum = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Excluded = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Weight = null);
// O peso orienta a divisão dos pontos de maestria. Minimum e Maximum são postos finais (D09-167): iguais, o posto é exatamente aquele, com a
// parte de treino que houver, ou a receita é recusada. Família racial só entra com o posto exato, porque quem a distribui é a especialização.
public sealed record GenerationQuickMasteryLimit(string Id, int Weight,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Minimum = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Maximum = null)
{
    internal bool Bounded => (Minimum ?? Maximum) is not null;
    internal bool Racial => RacialKnowledgeRules.ByMastery(Id) is not null;
}
// Grupo de perícias montado e nomeado pelo mestre (D09-049): multiplica o peso delas no sorteio e não vira categoria nem bônus na ficha.
public sealed record GenerationQuickSkillGroup(string Name, string[] Skills, int Weight);
// Treino anterior (D09-068): o mestre digita, por família, a chance de cada posto. Zero é "não treinou".
// Não gasta ponto e a ficha guarda separado do que foi comprado. Só entra quando a receita pede, e sai sempre da seed da receita.
public sealed record GenerationQuickTrainingRank(int Rank, int Weight);
public sealed record GenerationQuickTraining(string Id, GenerationQuickTrainingRank[] Ranks);
public sealed record GenerationQuickLimits(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickAttributeLimit[]? Attributes = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickSkillLimit[]? Skills = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickMasteryLimit[]? Masteries = null,
    // Competência fora do foco, ocasional (D09-058 e 065).
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SecondaryTrainingRecipe? Secondary = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickSkillGroup[]? SkillGroups = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickTraining[]? Training = null,
    // Posto de Vox pedido pelo mestre (D09-061): paga do mesmo orçamento das convencionais, só para quem pode ter Vox. Sem pedido, o gerador nunca compra.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? VoxRank = null,
    // Papel do arquétipo (diretriz de 27/12/2026, §2): liga a especialização racial, a escolha pelo papel e os benefícios de Expert e Mestre.
    // Receita de antes dele não o traz e continua reproduzindo o mesmo resultado.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SpecializationRole? Role = null);
// Atributo natural extraordinário (D09-027): concessão individual do mestre, com valor, custo no orçamento e fonte digitados por ele.
// Nunca é sorteada, não vai para template e não dá acesso, classe, raça, talento nem Potencial.
// Id é o ato de conceder: cada um vale para no máximo um NPC criado, por qualquer rascunho que a prévia passe.
public sealed record GenerationQuickNaturalGrant(Guid Id, int Slot, AttributeKind Kind, int Value, int BudgetCost, string Source);
public sealed record GenerationQuickFirstEchoChoice(InitialFirstEcho Acquisition, InitialCandidateRelic? Relic = null);
public sealed record GenerationQuickFirstEchoPlan(GenerationQuickFirstEchoChoice Choice, InitialCandidateRelicPlan? RelicPlan);
public sealed record GenerationQuickAvatarChoice(InitialAvatar Acquisition, InitialCandidateRelic? Relic = null);
public sealed record GenerationQuickAvatarPlan(GenerationQuickAvatarChoice Choice, InitialCandidateRelicPlan? RelicPlan);
public sealed record GenerationQuickProfanePlan(InitialProfane Choice, InitialCandidateRelicPlan RelicPlan);
// Peso de um nível no sorteio (D09-014), digitado pelo mestre. Não há distribuição padrão nem sugerida.
public sealed record GenerationQuickLevelChoice(int Level, int Weight);
// Variabilidade por categoria (D09-006, D09-143): sem valor próprio, a categoria herda a geral, e zero explícito vale zero.
// Receita sem este campo é anterior a ele e conserva o sorteio que tinha: perícias livres e maestrias fixas até uma regeneração.
public sealed record GenerationQuickVariability(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Attributes = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Skills = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Masteries = null)
{
    internal static bool Valid(GenerationQuickVariability? own) =>
        own is null || own.Attributes is not (< 0 or > 1) && own.Skills is not (< 0 or > 1) && own.Masteries is not (< 0 or > 1);
    internal static decimal ForAttributes(decimal general, GenerationQuickVariability? own) => own?.Attributes ?? general;
    internal static decimal ForSkills(decimal general, GenerationQuickVariability? own) => own is null ? 1 : own.Skills ?? general;
    // Nulo é a receita antiga, que não tinha variabilidade de maestria.
    internal static decimal? ForMasteries(decimal general, GenerationQuickVariability? own) => own is null ? null : own.Masteries ?? general;
}
// Escolha inteligente (D09-033, D09-034, D09-135 e D09-140), em porcentagem. Ausente, nada é redistribuído e o sorteio de antes vale inteiro.
// Coherence é quanto manter a divisão de atributos que a receita sorteou. Careful gasta mais contas, não dá mais qualidade por si.
public sealed record GenerationQuickOptimization([property: JsonRequired] int Quality, [property: JsonRequired] int Coherence,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Careful = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] OptimizationFocus? Focus = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AttributeKind? Attribute = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Mastery = null,
    // D09-033: quanto a combinação entre talentos pesa, de 1 a 100. Ausente, cada talento é avaliado sozinho, como nas receitas antigas.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Synergy = null)
{
    internal bool ValidSynergy => Synergy is null or >= 1 and <= 100;
    // Para conferir o que cabe sem pagar a busca: qualidade zero não troca ponto nenhum, e a receita continua passando por todas as recusas dela.
    internal static Result<GenerationQuickOptimization?> Unsearched(GenerationQuickOptimization? asked) => asked is not null && (!asked.ValidSynergy || !CandidateOptimization.Valid(asked.Recipe(0)))
        ? Result<GenerationQuickOptimization?>.Fail("invalid_generation_optimization") : Result<GenerationQuickOptimization?>.Success(asked is null ? null : asked with { Quality = 0 });

    internal OptimizationRecipe Recipe(decimal variability, SpecializationRole? role = null, bool firstEcho = false) =>
        new(Quality / 100m, Coherence / 100m, Careful, Focus ?? new(), Attribute, Mastery, variability, role, firstEcho ? .8m : 0);
}
public sealed record GenerationQuickRequest(long ExpectedRevision, string Seed, int Quantity, int Level,
    decimal Potential, decimal EnergyStock, decimal Variability, int Specialization = 0,
    AttributeKind[]? Primary = null, AttributeKind[]? Secondary = null, GenerationQuickStageSeed[]? SeedOverrides = null,
    string[]? SkillPriorities = null, string[]? MasteryPriorities = null, GenerationQuickGenetics? Genetics = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? OriginPreset = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InitialCandidateRelic[]? InitialRelics = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InitialProfane[]? InitialProfanes = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickAvatarChoice[]? InitialAvatars = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickFirstEchoChoice[]? InitialFirstEchoes = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InitialImmortal[]? InitialImmortals = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickLimits? Limits = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickNaturalGrant[]? InitialNaturals = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickLevelChoice[]? LevelChoices = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickVariability? VariabilityOverrides = null,
    // D09-048: chance em porcentagem, por candidato. Ausente, a receita não autoriza o evento.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? ExtremeChance = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickOptimization? Optimization = null);
public sealed record GenerationQuickAttribute(AttributeKind Kind, decimal Natural, int Cost, int Invested, decimal Base, decimal Modifier);
public sealed record GenerationQuickSkill(string Id, int Points);
public sealed record GenerationQuickMastery(string Id, string Name, int Rank, int PurchasedPoints, long Experience);
public sealed record GenerationQuickResources(decimal HpMaximum, decimal CurrentHp, decimal Reserve, decimal CurrentEnergy,
    decimal Protected, decimal Limit, decimal Control, decimal PassivePool);
public sealed record GenerationQuickRow(int Slot, GenerationQuickAttribute[] Attributes, GenerationQuickSkill[] Skills,
    GenerationQuickMastery[]? Masteries, GenerationQuickResources ProvisionalResources,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickIndividualGenetics? Genetics = null,
    // Só quando o nível foi sorteado: o nível e o orçamento deste candidato, não os da receita.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Level = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SheetBudget? Budget = null,
    // Só quando a especialização extrema saiu no sorteio deste candidato, cumprida ou não.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ExtremeSpecializationOutcome? Extreme = null,
    // Só quando a receita pede escolha inteligente: o que mudou em cada medida, contra o espelho de mesmo nível.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] OptimizationOutcome? Optimization = null,
    // Só quando a competência secundária saiu no sorteio deste candidato.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SecondaryTrainingOutcome? Secondary = null,
    // Só com papel na receita e natureza sobrenatural: o que sabe da própria raça, os postos e a janela em que pode usar.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] RacialSpecializationOutcome? Racial = null);
public sealed record GenerationQuickRelicFailure(int Slot, string Error);
public sealed record GenerationQuickResult(long CampaignRevision, string Seed, string RecipeVersion, int AlgorithmVersion,
    int Level, decimal Potential, decimal EnergyStock, decimal Variability, SheetBudget Budget, GenerationQuickRow[] Candidates,
    string[] Pending, int Specialization, AttributeKind[] Primary, AttributeKind[] Secondary, string MasteryStatus,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickStageSeed[]? SeedOverrides = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? SkillPriorities = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string[]? MasteryPriorities = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickGenetics? Genetics = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? OriginPreset = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InitialCandidateRelicPlan[]? RelicPlans = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickRelicFailure[]? RelicFailures = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickProfanePlan[]? ProfanePlans = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickAvatarPlan[]? AvatarPlans = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickFirstEchoPlan[]? FirstEchoPlans = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InitialImmortalPlan[]? ImmortalPlans = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? MasteryBudgetVersion = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickLimits? Limits = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickNaturalGrant[]? InitialNaturals = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickLevelChoice[]? LevelChoices = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickVariability? VariabilityOverrides = null,
    // D09-048: chance em porcentagem, por candidato. Ausente, a receita não autoriza o evento.
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? ExtremeChance = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] GenerationQuickOptimization? Optimization = null);

public static class GenerationQuickPreview
{
    public const string Version = "quick-human-martial-partial-v2";
    // Recusas da etapa de maestrias que dependem do nível ou do treino que saiu, e não só da receita.
    internal const string VoxOverBudget = "generation_vox_mastery_budget";
    internal const string TrainingSaturated = "generation_training_saturated";
    // Postos pedidos que não fecham com o orçamento, com o treino ou com a raça deste candidato: a receita para, em vez de baixar o posto.
    internal const string MasteryLimitsInfeasible = "generation_mastery_limits_infeasible";
    internal const string LimitsInfeasible = "generation_quick_limits_infeasible";
    internal const string NaturalLimitsInfeasible = "generation_natural_limits_infeasible";
    internal const string NaturalCostExceedsBudget = "candidate_natural_cost_exceeds_budget";

    private static bool KnownOrigin(GenerationPinOrigin? origin) => origin is null || Enum.IsDefined(origin.Value);
    public static Result<GenerationQuickResult> Build(CampaignState state, Guid actor, GenerationQuickRequest request)
        => BuildCore(state, actor, request, null);

    internal static Result<GenerationQuickResult> BuildCore(CampaignState state, Guid actor, GenerationQuickRequest request,
        Action<int, CandidateMasteries>? capture, GenerationQuickResult? historical = null, IReadOnlySet<string>? consumed = null,
        bool isolateRelicFailures = false)
    {
        if (!AccessPolicy.IsGameMaster(state, actor))
            return Fail("not_found");
        if (request.ExpectedRevision != state.Revision)
            return Fail("stale_revision");
        var origin = QuickOriginRules.Resolve(request.OriginPreset);
        if (origin is null)
            return Fail("invalid_generation_origin_preset");
        // The additive v2 recipe keeps old streams and JSON unchanged when no plan is supplied.
        // Every high-level ordinary candidate must have its own explicit Relic; no reservations.
        var immortal = request.InitialImmortals is not null;
        if (request.InitialImmortals is { } immortals && (request.InitialRelics is not null || request.InitialProfanes is not null
            || request.InitialAvatars is not null || request.InitialFirstEchoes is not null
            || !ValidImmortalChoices(immortals, request.Quantity, request.OriginPreset)))
            return Fail("generation_immortal_invalid_plan");
        var immortalChoices = request.InitialImmortals?.OrderBy(choice => choice.Slot).ToArray();
        var firstEcho = request.InitialFirstEchoes is not null;
        if (request.InitialFirstEchoes is { } echoes && (request.InitialRelics is not null || request.InitialProfanes is not null
            || request.InitialAvatars is not null || !ValidFirstEchoChoices(echoes, request.Quantity, request.OriginPreset)))
            return Fail("generation_first_echo_invalid_plan");
        var echoChoices = request.InitialFirstEchoes?.OrderBy(choice => choice.Acquisition.Slot).ToArray();
        var echoSupernatural = QuickOriginRules.NeedsNarrativeInnate(request.OriginPreset) || echoChoices?.FirstOrDefault()?.Relic is not null;
        var avatar = request.InitialAvatars is not null;
        if (request.InitialAvatars is { } avatars && (request.InitialRelics is not null || request.InitialProfanes is not null
            || !QuickOriginRules.SupportsInitialRelic(request.OriginPreset)
            || !ValidAvatarChoices(avatars, request.Quantity)))
            return Fail("generation_avatar_invalid_plan");
        var avatarChoices = request.InitialAvatars?.OrderBy(choice => choice.Acquisition.Slot).ToArray();
        var avatarSupernatural = avatarChoices?.FirstOrDefault()?.Relic is not null;
        var profane = origin.Origin == RacialOrigin.Profane;
        if (profane != (request.InitialProfanes is not null))
            return Fail("generation_profane_invalid_plan");
        if (request.InitialProfanes is { } profanes && (request.InitialRelics is not null
            || request.Quantity is < 1 or > 20 || profanes.Length != request.Quantity
            || profanes.Any(choice => !InitialProfaneRules.Valid(choice) || choice.Slot >= request.Quantity)
            || profanes.Select(choice => choice.Slot).Distinct().Count() != request.Quantity
            || profanes.Select(choice => choice.Relic.RelicId).Distinct(StringComparer.Ordinal).Count() != request.Quantity))
            return Fail("generation_profane_invalid_plan");
        var profaneChoices = request.InitialProfanes?.OrderBy(choice => choice.Slot).ToArray();
        var highRelic = request.InitialRelics is not null;
        if (request.InitialRelics is { } plans && (request.Level is < 5 or > 6 || request.Quantity is < 1 or > 20
            || !QuickOriginRules.SupportsInitialRelic(request.OriginPreset)
            || plans.Length != request.Quantity
            || plans.Any(choice => !InitialCandidateRelicRules.Valid(choice) || choice.Slot >= request.Quantity)
            || plans.Select(choice => choice.Slot).Distinct().Count() != request.Quantity
            || plans.Select(choice => choice.RelicId).Distinct(StringComparer.Ordinal).Count() != request.Quantity))
            return Fail("generation_relic_invalid_plan");
        var relicChoices = request.InitialRelics?.OrderBy(choice => choice.Slot).ToArray();
        // Operational bounds for this screen only, not new lore limits or global generator constraints.
        if (!ValidSeed(request.Seed) || !ulong.TryParse(request.Seed, NumberStyles.None, CultureInfo.InvariantCulture, out var rawSeed)
            || request.Quantity is < 1 or > 20 || !ValidLevel(request, origin)
            || request.Potential is < 0.1m or > 10m || request.EnergyStock is < 0 or > 1_000_000_000m
            || request.Variability is < 0 or > 1 || !GenerationQuickVariability.Valid(request.VariabilityOverrides)
            || request.ExtremeChance is <= 0 or > 100)
            return Fail("invalid_generation_quick_request");
        // Plano excepcional monta os atributos por regras próprias, e não há fonte dizendo como o evento entraria neles.
        if (request.ExtremeChance is not null && (highRelic || profane || avatar || firstEcho || immortal))
            return Fail("generation_extreme_plan_unsupported");
        if (request.Optimization is { } optimization)
        {
            if (!optimization.ValidSynergy || !CandidateOptimization.Valid(optimization.Recipe(0)) || optimization.Mastery is { } family
                && !SheetCatalog.Masteries.Any(group => group.Conventional && group.Id == family))
                return Fail("invalid_generation_optimization");
            // A Imortalidade histórica tem mínimos próprios de atributo que a busca ainda não conhece. Nos outros planos, o que existe é o piso de Controle.
            if (immortal)
                return Fail("generation_optimization_plan_unsupported");
        }
        var genetics = QuickGeneticsRules.Normalize(request.Genetics);
        if (!genetics.IsSuccess)
            return Fail(genetics.Error!);
        // Optional soft preferences; absent/empty lists preserve legacy replay and JSON shape.
        if (!ValidPriorities(request.SkillPriorities, SheetCatalog.Skills)
            || !ValidPriorities(request.MasteryPriorities, SheetCatalog.Masteries.Where(group => group.Conventional).Select(group => group.Id)))
            return Fail("invalid_generation_quick_priorities");
        var skillPriorities = CanonicalPriorities(request.SkillPriorities);
        var masteryPriorities = CanonicalPriorities(request.MasteryPriorities);
        if (!ValidLimits(request.Limits, skillPriorities, masteryPriorities, request.Specialization))
            return Fail("invalid_generation_quick_limits");
        var limits = CanonicalLimits(request.Limits);
        var naturals = request.InitialNaturals is { Length: > 0 } granted ? granted : null;
        if (naturals is not null)
        {
            if (!ValidNaturals(naturals, request.Quantity))
                return Fail("invalid_generation_natural_grant");
            naturals = naturals.OrderBy(grant => grant.Slot).ThenBy(grant => grant.Kind).ToArray();
            // O natural já concedido não é cortado para caber no máximo pedido, nem o máximo é afrouxado.
            if (naturals.Any(grant => limits?.Attributes?.Any(limit => limit.Kind == grant.Kind && limit.Maximum < grant.Value) == true))
                return Fail("generation_natural_exceeds_limit");
        }
        // Plano ou concessão é decisão sobre um indivíduo; sortear o nível dele junto não tem fonte.
        if (GenerationQuickOdds.LevelError(request) is { } levelError)
            return Fail(levelError);
        var levels = request.LevelChoices?.OrderBy(choice => choice.Level).ToArray();
        // Additive extensions of v2: recipes without the new pins keep their original streams and JSON shape.
        var overrides = new Dictionary<int, GenerationQuickStageSeed>();
        if (request.SeedOverrides is { Length: > 20 })
            return Fail("invalid_generation_stage_seed");
        foreach (var item in request.SeedOverrides ?? [])
        {
            if (item is null || item.Slot < 0 || item.Slot >= request.Quantity
                || (item.SkillsSeed is null && item.MasteriesSeed is null && item.AttributesSeed is null)
                || !ValidStageSeed(item.SkillsSeed) || !ValidStageSeed(item.MasteriesSeed) || !ValidStageSeed(item.AttributesSeed)
                || (item.AttributePins is not null && (item.AttributesSeed is null || item.AttributePins.Length is < 1 or > 6
                    || item.AttributePins.Any(pin => pin is null || !Enum.IsDefined(pin.Kind) || pin.Invested < 0 || !KnownOrigin(pin.Origin))
                    || item.AttributePins.Select(pin => pin.Kind).Distinct().Count() != item.AttributePins.Length))
                || (item.SkillPins is not null && (item.SkillsSeed is null || item.SkillPins.Length == 0 || item.SkillPins.Length > SheetCatalog.Skills.Length
                    || item.SkillPins.Any(pin => pin is null || !SheetCatalog.Skills.Contains(pin.Id, StringComparer.Ordinal) || pin.Points is < 0 or > 10 || !KnownOrigin(pin.Origin))
                    || item.SkillPins.Select(pin => pin.Id).Distinct(StringComparer.Ordinal).Count() != item.SkillPins.Length))
                || (item.MasteryPins is not null && (item.MasteriesSeed is null || item.MasteryPins.Length == 0 || item.MasteryPins.Length > SheetCatalog.Masteries.Length
                    || item.MasteryPins.Any(pin => pin is null || !SheetCatalog.Masteries.Any(group => group.Conventional && group.Id == pin.Id) || pin.Rank is < 0 or > 5 || !KnownOrigin(pin.Origin))
                    || item.MasteryPins.Select(pin => pin.Id).Distinct(StringComparer.Ordinal).Count() != item.MasteryPins.Length))
                || !overrides.TryAdd(item.Slot, new(item.Slot, Normalize(item.SkillsSeed), Normalize(item.MasteriesSeed), Normalize(item.AttributesSeed),
                    item.AttributePins?.OrderBy(pin => pin.Kind).ToArray(), item.SkillPins?.OrderBy(pin => pin.Id, StringComparer.Ordinal).ToArray(),
                    item.MasteryPins?.OrderBy(pin => pin.Id, StringComparer.Ordinal).ToArray())))
                return Fail("invalid_generation_stage_seed");
        }
        // Zero variance forbids a random reroll, not an exact manual redistribution.
        // Six distinct pins (validated above) fix every investment; the allocator enforces the budget.
        var attributeVariability = GenerationQuickVariability.ForAttributes(request.Variability, request.VariabilityOverrides);
        var skillVariability = GenerationQuickVariability.ForSkills(request.Variability, request.VariabilityOverrides);
        var masteryVariability = GenerationQuickVariability.ForMasteries(request.Variability, request.VariabilityOverrides);
        if (attributeVariability == 0 && overrides.Values.Any(item => item.AttributesSeed is not null && item.AttributePins is not { Length: 6 }))
            return Fail("generation_stage_attributes_no_variability");
        if (skillVariability == 0 && overrides.Values.Any(item => item.SkillsSeed is not null && item.SkillPins?.Length != SheetCatalog.Skills.Length))
            return Fail("generation_stage_skills_no_variability");
        if (masteryVariability == 0 && overrides.Values.Any(item => item.MasteriesSeed is not null
            && item.MasteryPins?.Length != SheetCatalog.Masteries.Count(group => group.Conventional)))
            return Fail("generation_stage_masteries_no_variability");
        IReadOnlyDictionary<AttributeKind, AttributePreference>? preferences = null;
        if (request.Specialization == 0)
        {
            if (request.Primary is { Length: > 0 } || request.Secondary is { Length: > 0 })
                return Fail("invalid_generation_specialization");
        }
        else
        {
            if (request.Specialization is not (25 or 50 or 75 or 100)
                || request.Primary is not { Length: 2 } || request.Secondary is not { Length: 2 }
                || request.Primary.Concat(request.Secondary).Distinct().Count() != 4
                || request.Primary.Concat(request.Secondary).Any(kind => !Enum.IsDefined(kind)))
                return Fail("invalid_generation_specialization");
            preferences = CandidateAttributeGeneration.Specialization(request.Primary, request.Secondary, request.Specialization);
        }
        if (limits?.Attributes is { } attributeLimits)
        {
            // O limite só restringe; sem peso próprio (D09-041), vale o da especialização ou 1.
            var limited = preferences?.ToDictionary(pair => pair.Key, pair => pair.Value) ?? [];
            foreach (var limit in attributeLimits)
                limited[limit.Kind] = (limited.GetValueOrDefault(limit.Kind) ?? new()) with
                { Minimum = limit.Minimum, Maximum = limit.Maximum, Weight = limit.Weight ?? limited.GetValueOrDefault(limit.Kind)?.Weight ?? 1 };
            preferences = limited;
        }
        // Use only the conventional built-in families. Vox enters by explicit rank, with the candidate's own racial evidence; custom groups stay out.
        var masteryStatus = state.MasteryRankCosts is { } costs && !costs.SequenceEqual(new[] { 0, 1, 1, 1, 1, 1 })
            ? "policy_conflict" : "conventional_only";
        if (masteryStatus == "policy_conflict" && (masteryPriorities is not null || limits?.Masteries is not null || limits?.Training is not null || limits?.VoxRank is not null || overrides.Values.Any(item => item.MasteriesSeed is not null)))
            return Fail("generation_stage_masteries_unavailable");
        if (masteryStatus == "policy_conflict" && request.Optimization is not null)
            return Fail("generation_optimization_masteries_unavailable");
        var groups = SheetCatalog.Masteries.Where(m => m.Conventional)
            .Select(m => new VerifiedMasteryGroup(m, m.Source, true, true)).ToArray();
        var seed = new GenerationSeed(rawSeed, GenerationSeed.CurrentAlgorithmVersion, SheetRules.GenerationSeedVersion, "not-used", Version);
        var candidates = new List<GenerationQuickRow>();
        var relicPlans = new List<InitialCandidateRelicPlan>();
        var profanePlans = new List<GenerationQuickProfanePlan>();
        var avatarPlans = new List<GenerationQuickAvatarPlan>();
        var echoPlans = new List<GenerationQuickFirstEchoPlan>();
        var immortalPlans = new List<InitialImmortalPlan>();
        var relicFailures = new List<GenerationQuickRelicFailure>();
        var validRelicSlots = 0;
        for (var slot = 0; slot < request.Quantity; slot++)
        {
            // Only server-owned replay supplies consumed IDs and a validated historical snapshot.
            // These rows are display history, never rebuilt or captured for confirmation.
            if (relicChoices is not null && consumed?.Contains($"quick-{slot}") == true)
            {
                var priorPlan = historical?.RelicPlans?.SingleOrDefault(plan => plan.Choice.Slot == slot);
                var priorRow = historical?.Candidates.SingleOrDefault(row => row.Slot == slot);
                if (priorPlan is null || priorRow is null || priorPlan.Choice != relicChoices[slot])
                    return Fail("generation_quick_draft_content_changed");
                relicPlans.Add(priorPlan);
                candidates.Add(priorRow);
                continue;
            }
            if (profaneChoices is not null && consumed?.Contains($"quick-{slot}") == true)
            {
                var priorPlan = historical?.ProfanePlans?.SingleOrDefault(plan => plan.Choice.Slot == slot);
                var priorRow = historical?.Candidates.SingleOrDefault(row => row.Slot == slot);
                if (priorPlan is null || priorRow is null || priorPlan.Choice != profaneChoices[slot])
                    return Fail("generation_quick_draft_content_changed");
                profanePlans.Add(priorPlan);
                candidates.Add(priorRow);
                continue;
            }
            if (avatarChoices is not null && consumed?.Contains($"quick-{slot}") == true)
            {
                var priorPlan = historical?.AvatarPlans?.SingleOrDefault(plan => plan.Choice.Acquisition.Slot == slot);
                var priorRow = historical?.Candidates.SingleOrDefault(row => row.Slot == slot);
                if (priorPlan is null || priorRow is null || priorPlan.Choice != avatarChoices[slot])
                    return Fail("generation_quick_draft_content_changed");
                avatarPlans.Add(priorPlan);
                candidates.Add(priorRow);
                continue;
            }
            if (echoChoices is not null && consumed?.Contains($"quick-{slot}") == true)
            {
                var priorPlan = historical?.FirstEchoPlans?.SingleOrDefault(plan => plan.Choice.Acquisition.Slot == slot);
                var priorRow = historical?.Candidates.SingleOrDefault(row => row.Slot == slot);
                if (priorPlan is null || priorRow is null || priorPlan.Choice != echoChoices[slot])
                    return Fail("generation_quick_draft_content_changed");
                echoPlans.Add(priorPlan);
                candidates.Add(priorRow);
                continue;
            }
            if (immortalChoices is not null && consumed?.Contains($"quick-{slot}") == true)
            {
                var priorPlan = historical?.ImmortalPlans?.SingleOrDefault(plan => plan.Choice.Slot == slot);
                var priorRow = historical?.Candidates.SingleOrDefault(row => row.Slot == slot);
                if (priorPlan is null || priorRow is null || priorPlan.Choice != immortalChoices[slot])
                    return Fail("generation_quick_draft_content_changed");
                immortalPlans.Add(priorPlan);
                candidates.Add(priorRow);
                continue;
            }
            var selected = overrides.GetValueOrDefault(slot);
            var attributesSeed = StageSeed(seed, selected?.AttributesSeed);
            // Draw genetics from the original root, never from a stage override.
            var individual = QuickGeneticsRules.Sample(genetics.Value!.Recipe, request.Potential, request.EnergyStock, seed, (ulong)slot);
            if (!individual.IsSuccess)
                return Fail(individual.Error!);
            var traits = individual.Value!;
            // Sequência própria, também da raiz: não desloca nenhuma outra, e regenerar uma etapa não muda o nível.
            int? drawnLevel;
            try { drawnLevel = SampleLevel(levels, seed, (ulong)slot); }
            catch (InvalidOperationException) { return Fail("generation_genetics_sampling_limit"); }
            var identity = origin.Request($"quick-{slot}", drawnLevel ?? request.Level);
            var individualRecipe = new CandidateGeneticsRecipe(traits.Potential, FixedEnergyStock: traits.EnergyStock,
                Attributes: preferences, Variability: attributeVariability);
            Result<CandidateAttributes> attributes;
            // Concessão do mestre e condição excepcional não se misturam: a condição decide classe, cap e acesso; a concessão, só o natural e o custo dela.
            var own = naturals?.Where(grant => grant.Slot == slot).ToDictionary(grant => grant.Kind,
                grant => new VerifiedNaturalAttribute(grant.Value, grant.BudgetCost, grant.Source));
            var authored = own is { Count: > 0 } ? new VerifiedNaturalAttributes($"quick-{slot}", own) : null;
            // Com concessão no candidato, a falha não prova que os limites, sozinhos, não caberiam.
            string Blamed(string failure) => LimitError(limits, failure) is var error && error == LimitsInfeasible && authored is not null
                ? NaturalLimitsInfeasible : error;
            if (immortalChoices is not null)
            {
                var choice = immortalChoices[slot];
                var plannedImmortal = InitialImmortalRules.BuildAttributes(identity with
                {
                    Class = CharacterClass.Supernatural,
                    Exceptions = CandidateIdentityException.Immortal
                }, choice, individualRecipe, attributesSeed, Version,
                    IdentitySelection.AuthorAssigned, origin.Evidence($"quick-{slot}"), authored);
                if (!plannedImmortal.IsSuccess)
                    return Fail(Blamed(plannedImmortal.Error!));
                var prepared = plannedImmortal.Value!;
                immortalPlans.Add(prepared.Plan);
                attributes = Result<CandidateAttributes>.Success(prepared.Attributes);
            }
            else if (echoChoices is not null)
            {
                var choice = echoChoices[slot];
                var plannedEcho = InitialFirstEchoRules.BuildAttributes(state.Assets, identity with
                {
                    Class = echoSupernatural ? CharacterClass.Supernatural : CharacterClass.Martial,
                    Exceptions = CandidateIdentityException.FirstEcho
                }, choice.Acquisition, individualRecipe, attributesSeed, Version,
                    IdentitySelection.AuthorAssigned, choice.Relic, origin.Evidence($"quick-{slot}"), authored);
                var priorPlan = historical?.FirstEchoPlans?.SingleOrDefault(plan => plan.Choice.Acquisition.Slot == slot);
                var priorRow = historical?.Candidates.SingleOrDefault(row => row.Slot == slot);
                if (isolateRelicFailures && choice.Relic is not null && priorPlan is not null && priorRow is not null && priorPlan.Choice == choice)
                {
                    var error = !plannedEcho.IsSuccess ? plannedEcho.Error : plannedEcho.Value!.RelicPlan != priorPlan.RelicPlan
                        ? "generation_quick_draft_content_changed" : null;
                    if (error is "generation_relic_unavailable" or "generation_relic_identity_unverified" or "generation_quick_draft_content_changed")
                    {
                        relicFailures.Add(new(slot, error));
                        echoPlans.Add(priorPlan);
                        candidates.Add(priorRow);
                        continue;
                    }
                }
                if (!plannedEcho.IsSuccess)
                    return Fail(Blamed(plannedEcho.Error!));
                validRelicSlots++;
                var prepared = plannedEcho.Value!;
                echoPlans.Add(new(choice, prepared.RelicPlan));
                attributes = Result<CandidateAttributes>.Success(prepared.Attributes);
            }
            else if (avatarChoices is not null)
            {
                var choice = avatarChoices[slot];
                // Correlation only; deterministic across campaign revisions, never an acquisition command.
                var previewId = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(
                    FormattableString.Invariant($"G09/avatar/{state.Id:D}/{rawSeed}/{slot}"))).AsSpan(0, 16));
                var plannedAvatar = InitialAvatarRules.BuildAttributes(state.Assets, identity with
                {
                    Class = avatarSupernatural ? CharacterClass.Supernatural : CharacterClass.Martial,
                    Exceptions = CandidateIdentityException.Avatar
                }, choice.Acquisition, previewId, individualRecipe, attributesSeed, Version,
                    IdentitySelection.AuthorAssigned, choice.Relic, origin.Evidence($"quick-{slot}"), authored);
                var priorPlan = historical?.AvatarPlans?.SingleOrDefault(plan => plan.Choice.Acquisition.Slot == slot);
                var priorRow = historical?.Candidates.SingleOrDefault(row => row.Slot == slot);
                if (isolateRelicFailures && choice.Relic is not null && priorPlan is not null && priorRow is not null && priorPlan.Choice == choice)
                {
                    var error = !plannedAvatar.IsSuccess ? plannedAvatar.Error : plannedAvatar.Value!.RelicPlan != priorPlan.RelicPlan
                        ? "generation_quick_draft_content_changed" : null;
                    if (error is "generation_relic_unavailable" or "generation_relic_identity_unverified" or "generation_quick_draft_content_changed")
                    {
                        relicFailures.Add(new(slot, error));
                        avatarPlans.Add(priorPlan);
                        candidates.Add(priorRow);
                        continue;
                    }
                }
                if (!plannedAvatar.IsSuccess)
                    return Fail(Blamed(plannedAvatar.Error!));
                validRelicSlots++;
                var prepared = plannedAvatar.Value!;
                avatarPlans.Add(new(choice, prepared.RelicPlan));
                attributes = Result<CandidateAttributes>.Success(prepared.Attributes);
            }
            else if (profaneChoices is not null)
            {
                var plannedProfane = InitialProfaneRules.BuildAttributes(state.Assets, identity, profaneChoices[slot],
                    individualRecipe, attributesSeed, Version, IdentitySelection.AuthorAssigned, authored);
                var priorPlan = historical?.ProfanePlans?.SingleOrDefault(plan => plan.Choice.Slot == slot);
                var priorRow = historical?.Candidates.SingleOrDefault(row => row.Slot == slot);
                if (isolateRelicFailures && priorPlan is not null && priorRow is not null && priorPlan.Choice == profaneChoices[slot])
                {
                    var error = !plannedProfane.IsSuccess ? plannedProfane.Error : plannedProfane.Value!.RelicPlan != priorPlan.RelicPlan
                        ? "generation_quick_draft_content_changed" : null;
                    if (error is "generation_relic_unavailable" or "generation_relic_identity_unverified" or "generation_quick_draft_content_changed")
                    {
                        relicFailures.Add(new(slot, error));
                        profanePlans.Add(priorPlan);
                        candidates.Add(priorRow);
                        continue;
                    }
                }
                if (!plannedProfane.IsSuccess)
                    return Fail(Blamed(plannedProfane.Error!));
                var preparedProfane = plannedProfane.Value!;
                validRelicSlots++;
                profanePlans.Add(new(preparedProfane.Choice, preparedProfane.RelicPlan));
                attributes = Result<CandidateAttributes>.Success(preparedProfane.Attributes);
            }
            else if (relicChoices is not null)
            {
                var planned = InitialCandidateRelicRules.BuildHighLevelAttributes(state.Assets,
                    identity with { Class = CharacterClass.Supernatural }, relicChoices[slot], individualRecipe,
                    attributesSeed, Version, origin.Evidence($"quick-{slot}"), authored);
                var priorPlan = historical?.RelicPlans?.SingleOrDefault(plan => plan.Choice.Slot == slot);
                var priorRow = historical?.Candidates.SingleOrDefault(row => row.Slot == slot);
                // Retain failed historical rows only for server-owned replay. No authority or
                // capture is produced for them, and a fresh preview remains strict.
                if (isolateRelicFailures && priorPlan is not null && priorRow is not null && priorPlan.Choice == relicChoices[slot])
                {
                    var error = !planned.IsSuccess ? planned.Error : planned.Value!.Plan != priorPlan
                        ? "generation_quick_draft_content_changed" : null;
                    if (error is "generation_relic_unavailable" or "generation_relic_identity_unverified" or "generation_quick_draft_content_changed")
                    {
                        relicFailures.Add(new(slot, error));
                        relicPlans.Add(priorPlan);
                        candidates.Add(priorRow);
                        continue;
                    }
                }
                if (!planned.IsSuccess)
                    return Fail(Blamed(planned.Error!));
                var prepared = planned.Value!;
                validRelicSlots++;
                relicPlans.Add(prepared.Plan);
                attributes = Result<CandidateAttributes>.Success(prepared.Attributes);
            }
            else
            {
                attributes = authored is null
                    ? CandidateAttributeGeneration.Build(identity, individualRecipe, attributesSeed, Version, (ulong)slot,
                        identityEvidence: origin.Evidence($"quick-{slot}"))
                    : CandidateAttributeGeneration.Build(identity, individualRecipe, attributesSeed, Version, (ulong)slot,
                        IdentitySelection.AuthorAssigned, origin.Evidence($"quick-{slot}"), authored);
            }
            if (!attributes.IsSuccess)
                return Fail(Blamed(attributes.Error!));
            var pins = selected?.AttributePins?.ToDictionary(pin => pin.Kind, pin => pin.Invested);
            ExtremeSpecializationOutcome? extreme = null;
            if (request.ExtremeChance is { } chance && ExtremeSpecialization.Occurs(chance, seed, Version, (ulong)slot))
            {
                var concentrated = ExtremeSpecialization.Apply(attributes.Value!, preferences, pins, seed, Version, (ulong)slot);
                if (!concentrated.IsSuccess)
                    return Fail(LimitError(limits, concentrated.Error!));
                attributes = Result<CandidateAttributes>.Success(concentrated.Value.Attributes);
                extreme = concentrated.Value.Outcome;
            }
            else if (pins is not null)
            {
                attributes = CandidateAttributeGeneration.PinInvestments(attributes.Value!, pins);
                if (!attributes.IsSuccess)
                    return Fail(LimitError(limits, attributes.Error!));
            }
            var skillsSeed = StageSeed(seed, selected?.SkillsSeed);
            var masteriesSeed = StageSeed(seed, selected?.MasteriesSeed);
            var skillPreferences = SkillPreferences(skillPriorities, limits);
            // A mesma leitura racial que decide quem aprende Vox. Quem não pode recusa o lote, em vez de receber outra coisa no lugar.
            var voxRank = limits?.VoxRank;
            if (voxRank is not null && attributes.Value!.Identity.RacialAccess.Vox != RacialEligibility.Eligible)
                return Fail("generation_vox_mastery_ineligible");
            RacialSpecializationPlan? racial = null;
            if (limits?.Role is { } part && masteryStatus == "conventional_only")
            {
                var held = (voxRank ?? 0) + (selected?.MasteryPins?.Sum(pin => pin.Rank) ?? 0) + (limits.Secondary?.MasteryRank ?? 0)
                    + (limits.Masteries ?? []).Where(limit => !limit.Racial && selected?.MasteryPins?.Any(pin => pin.Id == limit.Id) != true).Sum(limit => limit.Minimum ?? 0);
                racial = RacialSpecialization.Plan(attributes.Value!.Identity.RealIdentity, attributes.Value!.Identity.Level, part,
                    Math.Max(0, SheetRules.Budget(drawnLevel ?? request.Level, traits.Potential).Masteries - held), request.Optimization?.Quality / 100m ?? 0, seed, Version, (ulong)slot,
                    (limits.Masteries ?? []).Where(limit => limit.Racial).ToDictionary(limit => RacialKnowledgeRules.ByMastery(limit.Id)!.Value, limit => limit.Minimum!.Value));
                if (racial is null ? limits.Masteries?.Any(limit => limit.Racial) == true : racial.Refused)
                    return Fail(MasteryLimitsInfeasible);
            }
            VerifiedMasteryGroup[] owned = [.. groups, .. voxRank is null ? [] : new[] { new VerifiedMasteryGroup(VoxMastery, VoxMastery.Source, true, true) },
                .. RacialKnowledgeRules.Masteries.Where(own => racial?.Ranks.ContainsKey(own.Id) == true).Select(own => new VerifiedMasteryGroup(own, own.Source, true, true))];
            // Postos decididos antes do sorteio: o de Vox pelo mestre e os raciais pelo papel. A busca e o sorteio não mexem neles.
            var decided = new Dictionary<string, int>(racial?.Ranks ?? new Dictionary<string, int>(), StringComparer.Ordinal);
            if (voxRank is { } spells)
                decided[VoxMastery.Id] = spells;
            var training = masteryStatus == "conventional_only" ? Training(limits?.Training, seed, slot) : [];
            SecondaryTrainingOutcome? secondary = null;
            if (limits?.Secondary is { } side && SecondaryTraining.Occurs(side, seed, Version, (ulong)slot))
            {
                var available = SheetRules.Budget(drawnLevel ?? request.Level, traits.Potential);
                // O Vox pedido sai do mesmo orçamento e não tem treino que o abata.
                var purchases = available.Masteries - decided.Values.Sum();
                var trainedRanks = training.ToDictionary(item => item.GroupId, item => item.MaximumRank, StringComparer.Ordinal);
                secondary = new(side.SkillPoints is { } points ? SecondaryTraining.Skill(points, available.Skills, skillPreferences, skillPriorities ?? [], seed, Version, (ulong)slot) : null,
                    side.MasteryRank is { } rank && masteryStatus == "conventional_only"
                        ? SecondaryTraining.Mastery(rank, purchases, groups.Where(group => !(limits.Masteries?.Any(limit => limit.Id == group.Definition.Id && limit.Bounded) == true)), masteryPriorities ?? [], trainedRanks, seed, Version, (ulong)slot) : null);
                // O que o mestre fixou neste candidato vale mais: sem lugar ao lado das travas e dos mínimos das outras, a competência não entra.
                // Cada uma das outras conta uma vez só: o valor travado, ou o mínimo dela quando não há trava.
                static bool Fits(string? id, int amount, int budget, IReadOnlyDictionary<string, int> pins, IReadOnlyDictionary<string, int> minimums) => id is not null
                    && pins.GetValueOrDefault(id, amount) >= amount
                    && pins.GetValueOrDefault(id, amount) + pins.Where(pin => pin.Key != id).Sum(pin => pin.Value)
                        + minimums.Where(item => item.Key != id && !pins.ContainsKey(item.Key)).Sum(item => item.Value) <= budget;
                if (!Fits(secondary.SkillId, side.SkillPoints ?? 0, available.Skills, selected?.SkillPins?.ToDictionary(pin => pin.Id, pin => pin.Points) ?? [],
                    skillPreferences?.ToDictionary(pair => pair.Key, pair => pair.Value.Minimum) ?? []))
                    secondary = secondary with { SkillId = null };
                if (secondary.MasteryId is { } apart && !SecondaryTraining.MasteryFits(apart, side.MasteryRank!.Value, purchases,
                    // O mínimo pedido na receita ocupa lugar como a trava ocupa.
                    (limits.Masteries ?? []).Where(limit => !limit.Racial && limit.Minimum > 0 && selected?.MasteryPins?.Any(pin => pin.Id == limit.Id) != true)
                        .Select(limit => (limit.Id, Rank: limit.Minimum!.Value)).Concat((selected?.MasteryPins ?? []).Select(pin => (pin.Id, pin.Rank))).ToDictionary(item => item.Id, item => item.Rank), trainedRanks))
                    secondary = secondary with { MasteryId = null };
                if (secondary.SkillId is { } known)
                {
                    skillPreferences ??= new(StringComparer.Ordinal);
                    skillPreferences[known] = (skillPreferences.GetValueOrDefault(known) ?? new()) with { Minimum = side.SkillPoints!.Value };
                }
            }
            if (selected?.SkillPins is { } skillPins)
            {
                skillPreferences ??= new(StringComparer.Ordinal);
                foreach (var pin in skillPins)
                    skillPreferences[pin.Id] = (skillPreferences.GetValueOrDefault(pin.Id) ?? new()) with { Fixed = pin.Points, Locked = true };
            }
            var skills = CandidateSkillGeneration.Build(attributes.Value!, new(Skills: skillPreferences, IncrementalSampling: true, Variability: skillVariability), skillsSeed, Version, (ulong)slot);
            if (!skills.IsSuccess)
                return Fail(LimitError(limits, skills.Error!));
            GenerationQuickMastery[]? masteries = null;
            SheetState? learnedSheet = null;
            OptimizationOutcome? optimized = null;
            if (masteryStatus == "conventional_only")
            {
                // The legacy balanced recipe is deterministic regardless of seed. Explicit rerolls
                // draw positive weights per family, then use the existing exact rank allocator.
                // Com variabilidade por categoria, o peso varia como o dos atributos, em sequência própria.
                var masteryRecipe = masteryVariability is { } spread
                    ? new CandidateMasteryRecipe(groups.ToDictionary(group => group.Definition.Id, group =>
                        new MasteryRankPreference(Weight: spread == 0 ? 1 : 1 + spread * (2 * ((decimal)(masteriesSeed.CreateStream(Version, (ulong)slot,
                            $"quick-mastery-variability-v1/{group.Definition.Id}").NextUInt64() >> 12) / 4503599627370496m) - 1)), StringComparer.Ordinal))
                    : selected?.MasteriesSeed is null ? new CandidateMasteryRecipe()
                    : new CandidateMasteryRecipe(groups.ToDictionary(group => group.Definition.Id, group =>
                        new MasteryRankPreference(Weight: 1m + (decimal)(masteriesSeed.CreateStream(Version, (ulong)slot,
                            $"quick-mastery-weight/{group.Definition.Id}").NextUInt64() >> 60)), StringComparer.Ordinal));
                if (masteryPriorities is not null || limits?.Masteries is not null)
                {
                    var weighted = masteryRecipe.Groups?.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal)
                        ?? groups.ToDictionary(group => group.Definition.Id, _ => new MasteryRankPreference(), StringComparer.Ordinal);
                    foreach (var id in masteryPriorities ?? [])
                        weighted[id] = weighted[id] with { Weight = weighted[id].Weight * 4 };
                    foreach (var limit in (limits?.Masteries ?? []).Where(limit => !limit.Racial))
                        weighted[limit.Id] = weighted[limit.Id] with { Weight = weighted[limit.Id].Weight * limit.Weight, Minimum = limit.Minimum ?? 0, Maximum = limit.Maximum ?? 5 };
                    masteryRecipe = masteryRecipe with { Groups = weighted };
                }
                if (secondary?.MasteryId is { } family)
                {
                    var trained = masteryRecipe.Groups?.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal)
                        ?? groups.ToDictionary(group => group.Definition.Id, _ => new MasteryRankPreference(), StringComparer.Ordinal);
                    trained[family] = trained[family] with { Minimum = limits!.Secondary!.MasteryRank!.Value };
                    masteryRecipe = masteryRecipe with { Groups = trained };
                }
                if (selected?.MasteryPins is { } masteryPins)
                {
                    var masteryPreferences = masteryRecipe.Groups!.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
                    foreach (var pin in masteryPins)
                        masteryPreferences[pin.Id] = masteryPreferences[pin.Id] with { Fixed = pin.Rank, Locked = true };
                    masteryRecipe = masteryRecipe with { Groups = masteryPreferences };
                }
                if (decided.Count > 0)
                {
                    var settled = new Dictionary<string, MasteryRankPreference>(masteryRecipe.Groups ?? new Dictionary<string, MasteryRankPreference>(), StringComparer.Ordinal);
                    foreach (var (id, rank) in decided)
                        settled[id] = new(Fixed: rank, Locked: true);
                    masteryRecipe = masteryRecipe with { Groups = settled };
                }
                masteryRecipe = masteryRecipe with { PriorTraining = Decided(training) };
                var build = CandidateMasteryGeneration.Build(skills.Value!, masteryRecipe, new($"quick-{slot}", owned, Training: training, Racial: racial?.Learned), masteriesSeed, Version, (ulong)slot);
                if (!build.IsSuccess)
                    // Trava abaixo do treino que saiu no sorteio: recusa, sem tirar o treino nem mexer na trava.
                    // Posto pedido na receita que não fecha: diz isso, e nunca entrega um posto menor no lugar.
                    return Fail(limits?.Masteries?.Any(limit => limit.Bounded) == true && (build.Error == "candidate_allocation_infeasible" || build.Error!.StartsWith("candidate_mastery_rank_infeasible:", StringComparison.Ordinal)
                            || build.Error.StartsWith("invalid_candidate_mastery_preference:", StringComparison.Ordinal)) ? MasteryLimitsInfeasible
                        : training.Length > 0 && build.Error!.StartsWith("candidate_mastery_rank_infeasible:", StringComparison.Ordinal) ? "generation_training_exceeds_pin"
                        : build.Error != "candidate_allocation_infeasible" ? build.Error!
                        : training.Length > 0 && Room(owned, decided, training, selected?.MasteryPins) < SheetRules.Budget(drawnLevel ?? request.Level, traits.Potential).Masteries ? TrainingSaturated
                        : voxRank is not null ? VoxOverBudget : build.Error!);
                if (request.Optimization is { } smart)
                {
                    var improved = Optimize(build.Value!, skillPreferences, selected?.MasteryPins, secondary?.MasteryId is { } kept ? (kept, limits!.Secondary!.MasteryRank!.Value) : null, smart.Recipe(attributeVariability, limits?.Role, firstEcho), limits?.Masteries, limits?.Role is null ? null : masteryRecipe.Groups, owned, decided, racial?.Learned, training, seed, slot);
                    if (!improved.IsSuccess)
                        return Fail(improved.Error!);
                    build = Result<CandidateMasteries>.Success(improved.Value.Masteries);
                    skills = Result<CandidateSkills>.Success(build.Value!.Skills);
                    attributes = Result<CandidateAttributes>.Success(skills.Value!.Attributes);
                    optimized = improved.Value.Outcome;
                }
                capture?.Invoke(slot, build.Value!);
                learnedSheet = racial is null ? null : build.Value!.ProjectedSheet();
                masteries = build.Value!.Masteries.Select(m => new GenerationQuickMastery(m.Progress.GroupId,
                    owned.Single(g => g.Definition.Id == m.Progress.GroupId).Definition.Name, m.Progress.Rank,
                    m.Progress.PurchasedPoints, m.Progress.Experience)).ToArray();
            }
            // This snapshot deliberately excludes later talents, equipment and capabilities.
            var resources = CandidateResourceInitialization.Initialize(skills.Value!, new(), seed, Version, (ulong)slot);
            if (!resources.IsSuccess)
                return Fail(resources.Error!);
            var resource = resources.Value!;
            if (resource.Energy is not { } energy || resource.CurrentEnergy is not { } currentEnergy)
                return Fail("generation_quick_resource_missing");
            // Historical acquisition is a permanent floor, not a simulated combat event.
            if (firstEcho && (resource.ControlCategory is not (2 or 3 or 4) || energy.Control < .8m))
                return Fail("generation_first_echo_control_below_floor");
            candidates.Add(new(slot, attributes.Value!.Attributes.Select(a => new GenerationQuickAttribute(a.Allocation.Kind,
                a.Allocation.NaturalValue, a.Allocation.NaturalBudgetCost, a.Allocation.InvestedPoints, a.Derived.Base, a.Derived.Modifier)).ToArray(),
                skills.Value!.Skills.Select(s => new GenerationQuickSkill(s.Allocation.Id, s.Allocation.Points)).ToArray(), masteries,
                new(resource.HpMaximum, resource.CurrentHp, energy.Reserve, currentEnergy, energy.Protected, energy.Limit,
                    energy.Control, energy.PassivePool), genetics.Value!.Recipe is null ? null :
                new(traits.Potential, traits.EnergyStock, attributes.Value!.Budget),
                drawnLevel, drawnLevel is { } drawn ? SheetRules.Budget(drawn, traits.Potential) : null, extreme, optimized, secondary,
                racial is null || limits?.Role is not { } played ? null : RacialSpecialization.Describe(racial, played,
                    learnedSheet! with { CurrentHp = resource.CurrentHp, CurrentEnergy = currentEnergy, Resources = resource.InitialState })));
        }
        if (relicFailures.Count > 0 && validRelicSlots == 0)
            return Fail(relicFailures[0].Error);
        string[] pending = ["talents", "equipment", "capabilities", "final_resources", "power_index", "replay", "confirmation"];
        if (immortal)
            pending = ["immortal_materialization", .. pending];
        if (firstEcho)
            pending = ["first_echo_materialization", .. pending];
        if (avatar)
            pending = ["avatar_materialization", .. pending];
        if (profane)
            pending = ["profane_materialization", .. pending];
        if (highRelic)
            pending = ["relic_materialization", .. pending];
        if (!QuickOriginRules.CanConfirm(request.OriginPreset))
            pending = ["racial_materialization", .. pending];
        if (masteryStatus == "policy_conflict")
            pending = ["masteries", .. pending];
        return Result<GenerationQuickResult>.Success(new(state.Revision, rawSeed.ToString(CultureInfo.InvariantCulture), Version,
            seed.AlgorithmVersion, request.Level, request.Potential, request.EnergyStock, request.Variability,
            SheetRules.Budget(request.Level, request.Potential), candidates.ToArray(),
            pending, request.Specialization, request.Primary ?? [], request.Secondary ?? [], masteryStatus,
            overrides.Count == 0 ? null : overrides.Values.OrderBy(item => item.Slot).ToArray(), skillPriorities, masteryPriorities, genetics.Value!.Recipe, request.OriginPreset,
            highRelic ? relicPlans.ToArray() : null, relicFailures.Count == 0 ? null : relicFailures.ToArray(),
            profane ? profanePlans.ToArray() : null, avatar ? avatarPlans.ToArray() : null, firstEcho ? echoPlans.ToArray() : null,
            immortal ? immortalPlans.ToArray() : null, SheetRules.MasteryBudgetVersion, limits, naturals, levels, request.VariabilityOverrides, request.ExtremeChance, request.Optimization));
    }

    // Procura uma divisão melhor dos mesmos pontos e refaz as três etapas pelos geradores de sempre, que conferem orçamento e limites de novo.
    // Sempre pela seed da receita, para regenerar uma etapa não trocar as escolhas da busca por outro motivo que não o ponto de partida.
    private static Result<(CandidateMasteries Masteries, OptimizationOutcome Outcome)> Optimize(CandidateMasteries candidate,
        Dictionary<string, SkillPreference>? skillPreferences, GenerationQuickMasteryPin[]? pins, (string Id, int Rank)? kept, OptimizationRecipe recipe,
        GenerationQuickMasteryLimit[]? asked, IReadOnlyDictionary<string, MasteryRankPreference>? wanted, VerifiedMasteryGroup[] groups, IReadOnlyDictionary<string, int> decided, RacialAbility[]? racial, VerifiedMasteryTraining[] training, GenerationSeed seed, int slot)
    {
        var skills = SheetCatalog.Skills.ToDictionary(id => id, id =>
        {
            var preference = skillPreferences?.GetValueOrDefault(id) ?? new();
            return preference.Fixed is { } points ? new(points, points, preference.Weight)
                : preference.Excluded ? new OptimizationBound(0, 0, 0) : new(preference.Minimum, preference.Maximum, preference.Weight);
        }, StringComparer.Ordinal);
        var masteries = groups.ToDictionary(group => group.Definition.Id, group =>
            pins?.FirstOrDefault(pin => pin.Id == group.Definition.Id) is { } pin ? new OptimizationBound(pin.Rank, pin.Rank) : decided.TryGetValue(group.Definition.Id, out var settled) ? new(settled, settled) : new(Math.Max(Math.Max(kept is { } own && own.Id == group.Definition.Id ? own.Rank : 0, Asked(group)?.Minimum ?? 0),
                training.FirstOrDefault(item => item.GroupId == group.Definition.Id)?.MaximumRank ?? 0), Asked(group)?.Maximum ?? 5, wanted?.GetValueOrDefault(group.Definition.Id)?.Weight ?? 1), StringComparer.Ordinal);
        var improved = CandidateOptimization.Improve(candidate, CandidateAttributeGeneration.InvestmentBounds(candidate.Skills.Attributes), skills, masteries,
            recipe, seed, Version, (ulong)slot);
        if (!improved.IsSuccess)
            return Fail(improved.Error!);
        var chosen = improved.Value!;
        var attributes = CandidateAttributeGeneration.Redistribute(candidate.Skills.Attributes, chosen.Attributes);
        if (!attributes.IsSuccess)
            return Fail(attributes.Error!);
        var bought = CandidateSkillGeneration.Build(attributes.Value!, new(Skills: chosen.Skills.ToDictionary(pair => pair.Key,
            pair => new SkillPreference(Fixed: pair.Value), StringComparer.Ordinal)), seed, Version, (ulong)slot);
        if (!bought.IsSuccess)
            return Fail(bought.Error!);
        var trained = CandidateMasteryGeneration.Build(bought.Value!, new(chosen.Masteries.ToDictionary(pair => pair.Key,
            pair => new MasteryRankPreference(Fixed: pair.Value), StringComparer.Ordinal), Decided(training)), new($"quick-{slot}", groups, Training: training, Racial: racial), seed, Version, (ulong)slot);
        return trained.IsSuccess ? Result<(CandidateMasteries, OptimizationOutcome)>.Success((trained.Value!, chosen.Outcome)) : Fail(trained.Error!);

        GenerationQuickMasteryLimit? Asked(VerifiedMasteryGroup group) => asked?.FirstOrDefault(limit => limit.Id == group.Definition.Id);
        static Result<(CandidateMasteries, OptimizationOutcome)> Fail(string error) => Result<(CandidateMasteries, OptimizationOutcome)>.Fail(error);
    }

    // Quantos postos ainda dá para comprar depois do treino, até o 5 de cada família, a trava dela ou o posto de Vox pedido.
    private static int Room(VerifiedMasteryGroup[] groups, IReadOnlyDictionary<string, int> decided, VerifiedMasteryTraining[] training, GenerationQuickMasteryPin[]? pins) =>
        groups.Sum(group => Math.Max(0, (decided.TryGetValue(group.Definition.Id, out var settled) ? settled : pins?.FirstOrDefault(pin => pin.Id == group.Definition.Id)?.Rank ?? 5)
            - (training.FirstOrDefault(item => item.GroupId == group.Definition.Id)?.MaximumRank ?? 0)));

    // Regenerar uma etapa não refaz o treino, como não refaz a competência secundária.
    private static VerifiedMasteryTraining[] Training(GenerationQuickTraining[]? asked, GenerationSeed seed, int slot) => [.. (asked ?? []).Select(family =>
        new VerifiedMasteryTraining(family.Id, int.Parse(new CategoricalDistribution(family.Ranks.Select(option => new WeightedCategory(option.Rank.ToString(CultureInfo.InvariantCulture), option.Weight)))
            .Sample(seed.CreateStream(Version, (ulong)slot, $"quick-training-v1/{family.Id}")), CultureInfo.InvariantCulture), "recipe/prior-training")).Where(item => item.MaximumRank > 0)];
    private static Dictionary<string, IReadOnlyList<WeightedTrainingRank>>? Decided(VerifiedMasteryTraining[] training) => training.Length == 0 ? null
        : training.ToDictionary(item => item.GroupId, item => (IReadOnlyList<WeightedTrainingRank>)[new(item.MaximumRank, 1)], StringComparer.Ordinal);

    // O nível fixo da receita, com o teto da origem ou do plano. Vale também quando o nível é sorteado, como o Potencial fixo.
    internal static bool ValidLevel(GenerationQuickRequest request, QuickOriginRules.Preset origin) => request.Level >= 1
        && request.Level <= (request.InitialImmortals is not null ? 6
            : request.InitialFirstEchoes is { } echoes ? echoes.FirstOrDefault()?.Relic is not null || QuickOriginRules.NeedsNarrativeInnate(request.OriginPreset) ? 10 : 6
            : request.InitialAvatars is { } avatars ? avatars.FirstOrDefault()?.Relic is not null ? 10 : 6
            : origin.Class == CharacterClass.Martial && request.InitialRelics is null ? 4 : 6);

    // D09-014: o teto é o da própria origem, sem Relíquia nem outro plano: N4 para humano e híbrido, N6 para demônio e deusa puros.
    internal static int DrawnLevelCap(QuickOriginRules.Preset origin) => origin.Class == CharacterClass.Martial ? 4 : 6;

    // O teto do peso é operacional.
    internal static bool ValidLevels(GenerationQuickLevelChoice[] choices, int cap) =>
        choices.Length >= 1 && choices.Length <= cap && choices.All(choice => choice is { Level: >= 1, Weight: >= 1 and <= 1_000_000 } && choice.Level <= cap)
        && choices.DistinctBy(choice => choice.Level).Count() == choices.Length;

    internal static int? SampleLevel(GenerationQuickLevelChoice[]? choices, GenerationSeed seed, ulong slot) => choices is null ? null
        : int.Parse(new CategoricalDistribution(choices.Select(choice => new WeightedCategory(choice.Level.ToString(CultureInfo.InvariantCulture), choice.Weight)))
            .Sample(seed.CreateStream(Version, slot, "quick-level-v1")), CultureInfo.InvariantCulture);

    // Acima de 10 porque até 10 já é o natural comum. O teto é operacional desta tela, não regra do sistema.
    internal static bool ValidNaturals(GenerationQuickNaturalGrant[] grants, int quantity) =>
        grants.Length <= 120 && grants.All(grant => grant is not null && grant.Id != Guid.Empty && grant.Slot >= 0 && grant.Slot < quantity && Enum.IsDefined(grant.Kind)
            && grant.Value is > 10 and <= 1_000_000 && grant.BudgetCost is >= 0 and <= 1_000_000
            && grant.Source is { Length: > 0 and <= 300 } source && source == source.Trim() && !source.Any(char.IsControl))
        && grants.DistinctBy(grant => (grant.Slot, grant.Kind)).Count() == grants.Length
        && grants.DistinctBy(grant => grant.Id).Count() == grants.Length;

    internal static bool ValidImmortalChoices(InitialImmortal[] choices, int quantity, string? preset) =>
        quantity is >= 1 and <= 20 && choices.Length == quantity && QuickOriginRules.SupportsInitialRelic(preset)
        && choices.All(choice => InitialImmortalRules.Valid(choice) && choice.Slot < quantity)
        && choices.Select(choice => choice.Slot).Distinct().Count() == quantity;

    internal static bool ValidFirstEchoChoices(GenerationQuickFirstEchoChoice[] choices, int quantity, string? preset) =>
        quantity is >= 1 and <= 20 && choices.Length == quantity
        && (QuickOriginRules.SupportsInitialRelic(preset) || QuickOriginRules.NeedsNarrativeInnate(preset))
        && choices.All(choice => choice is not null && InitialFirstEchoRules.Valid(choice.Acquisition)
            && choice.Acquisition.Slot < quantity && (choice.Relic is null
                || InitialCandidateRelicRules.Valid(choice.Relic) && choice.Relic.Slot == choice.Acquisition.Slot))
        && choices.Select(choice => choice.Acquisition.Slot).Distinct().Count() == quantity
        && (choices.All(choice => choice.Relic is null) || QuickOriginRules.SupportsInitialRelic(preset)
            && choices.All(choice => choice.Relic is not null)
            && choices.Select(choice => choice.Relic!.RelicId).Distinct(StringComparer.Ordinal).Count() == quantity);

    internal static bool ValidAvatarChoices(GenerationQuickAvatarChoice[] choices, int quantity) =>
        quantity is >= 1 and <= 20 && choices.Length == quantity
        && choices.All(choice => choice is not null && InitialAvatarRules.Valid(choice.Acquisition)
            && choice.Acquisition.Slot < quantity && (choice.Relic is null
                || InitialCandidateRelicRules.Valid(choice.Relic) && choice.Relic.Slot == choice.Acquisition.Slot))
        && choices.Select(choice => choice.Acquisition.Slot).Distinct().Count() == quantity
        && (choices.All(choice => choice.Relic is null) || choices.All(choice => choice.Relic is not null)
            && choices.Select(choice => choice.Relic!.RelicId).Distinct(StringComparer.Ordinal).Count() == quantity);

    private static bool ValidPriorities(string[]? values, IEnumerable<string> allowed) => values is null
        || (values.Length <= 32 && values.All(id => id is not null && allowed.Contains(id, StringComparer.Ordinal))
            && values.Distinct(StringComparer.Ordinal).Count() == values.Length);

    private static bool ValidLimits(GenerationQuickLimits? limits, string[]? skillPriorities, string[]? masteryPriorities, int specialization)
    {
        if (limits is null)
            return true;
        var attributes = limits.Attributes ?? [];
        var skills = limits.Skills ?? [];
        var masteries = limits.Masteries ?? [];
        // Limite vazio, excluir e limitar ao mesmo tempo ou excluir o que é prioritário não têm leitura única: recusa.
        return (limits.Secondary is null || SecondaryTraining.Valid(limits.Secondary)) && attributes.Length <= 6 && skills.Length <= SheetCatalog.Skills.Length
            && attributes.All(limit => limit is not null && Enum.IsDefined(limit.Kind)
                && (limit.Minimum ?? limit.Maximum ?? limit.Weight) is not null && limit.Minimum is not < 1 && limit.Maximum is not < 1
                && !(limit.Minimum > limit.Maximum) && limit.Weight is not (< 1 or > 1_000_000)
                // A especialização já define os seis pesos: as duas formas juntas não têm leitura única.
                && !(limit.Weight is not null && specialization != 0))
            && attributes.Select(limit => limit.Kind).Distinct().Count() == attributes.Length
            && skills.All(limit => limit is not null && SheetCatalog.Skills.Contains(limit.Id, StringComparer.Ordinal)
                && limit.Excluded == ((limit.Minimum ?? limit.Maximum ?? limit.Weight) is null)
                && limit.Weight is not (< 1 or > 1_000_000)
                && limit.Minimum is not (< 0 or > 10) && limit.Maximum is not (< 0 or > 10) && !(limit.Minimum > limit.Maximum)
                // Prioridade já é um peso (4×): dois pesos na mesma perícia não têm leitura única.
                && !((limit.Excluded || limit.Weight is not null) && skillPriorities?.Contains(limit.Id, StringComparer.Ordinal) == true))
            && skills.Select(limit => limit.Id).Distinct(StringComparer.Ordinal).Count() == skills.Length
            && masteries.All(limit => limit is not null && limit.Weight is >= 1 and <= 1_000_000
                && (SheetCatalog.Masteries.Any(group => group.Conventional && group.Id == limit.Id)
                    || limit.Racial && limits.Role is not null && limit.Weight == 1 && limit.Minimum is not null && limit.Minimum == limit.Maximum)
                && limit.Minimum is not (< 0 or > 5) && limit.Maximum is not (< 0 or > 5) && !(limit.Minimum > limit.Maximum)
                && masteryPriorities?.Contains(limit.Id, StringComparer.Ordinal) != true)
            && masteries.Select(limit => limit.Id).Distinct(StringComparer.Ordinal).Count() == masteries.Length
            && ValidGroups(limits.SkillGroups ?? [], skills) && ValidTraining(limits.Training ?? []) && limits.VoxRank is not (< 1 or > 5) && (limits.Role is not { } role || Enum.IsDefined(role));
    }

    // Uma perícia pode estar em mais de um grupo, e os pesos multiplicam. Dentro de um grupo ela aparece uma vez, e excluída não entra em nenhum.
    private static bool ValidGroups(GenerationQuickSkillGroup[] groups, GenerationQuickSkillLimit[] skills) => groups.Length <= 3
        && groups.All(group => group is { Name: { Length: > 0 and <= 40 } name, Skills.Length: > 0, Weight: >= 2 and <= 100 } && name == name.Trim() && !name.Any(char.IsControl)
            && group.Skills.All(id => SheetCatalog.Skills.Contains(id, StringComparer.Ordinal) && !skills.Any(limit => limit.Excluded && limit.Id == id))
            && group.Skills.Distinct(StringComparer.Ordinal).Count() == group.Skills.Length)
        && groups.Select(group => group.Name).Distinct(StringComparer.Ordinal).Count() == groups.Length;

    internal static readonly MasteryDefinition VoxMastery = SheetCatalog.Masteries.Single(group => group.Id == "vox");
    private static bool ValidTraining(GenerationQuickTraining[] training) =>
        training.All(family => family is { Ranks.Length: > 0 and <= 6 } && SheetCatalog.Masteries.Any(group => group.Conventional && group.Id == family.Id)
            && family.Ranks.All(option => option is { Rank: >= 0 and <= 5, Weight: >= 1 and <= 1_000_000 }) && family.Ranks.Any(option => option.Rank > 0)
            && family.Ranks.DistinctBy(option => option.Rank).Count() == family.Ranks.Length)
        && training.Select(family => family.Id).Distinct(StringComparer.Ordinal).Count() == training.Length;

    internal static GenerationQuickLimits? CanonicalLimits(GenerationQuickLimits? limits)
    {
        var attributes = limits?.Attributes is { Length: > 0 } kinds ? kinds.OrderBy(limit => limit.Kind).ToArray() : null;
        var skills = limits?.Skills is { Length: > 0 } ids ? ids.OrderBy(limit => limit.Id, StringComparer.Ordinal).ToArray() : null;
        var masteries = limits?.Masteries is { Length: > 0 } groups ? groups.OrderBy(limit => limit.Id, StringComparer.Ordinal).ToArray() : null;
        var together = limits?.SkillGroups is { Length: > 0 } own ? own.OrderBy(group => group.Name, StringComparer.Ordinal)
            .Select(group => group with { Skills = [.. group.Skills.Order(StringComparer.Ordinal)] }).ToArray() : null;
        var training = limits?.Training is { Length: > 0 } families ? families.OrderBy(family => family.Id, StringComparer.Ordinal)
            .Select(family => family with { Ranks = [.. family.Ranks.OrderBy(option => option.Rank)] }).ToArray() : null;
        return attributes is null && skills is null && masteries is null && limits?.Secondary is null && together is null && training is null && limits?.VoxRank is null && limits?.Role is null ? null
            : new(attributes, skills, masteries, limits?.Secondary, together, training, limits?.VoxRank, limits?.Role);
    }

    // Só traduz falhas que os limites do mestre podem causar. Qualquer outra segue com o próprio nome.
    private static string LimitError(GenerationQuickLimits? limits, string error) => limits is not null
        && (error is "candidate_attribute_bounds_infeasible" or "candidate_attribute_fixed_infeasible" or "candidate_allocation_infeasible"
                or "invalid_candidate_attribute_preference" or "candidate_natural_minimum_exceeds_budget"
            || error.StartsWith("invalid_candidate_skill_preference:", StringComparison.Ordinal)
            || error.StartsWith("candidate_skill_requirement_ineligible:", StringComparison.Ordinal))
        ? LimitsInfeasible : error;

    // O peso de cada perícia na receita, para as escolhas que vêm depois dela. Excluída não pesa.
    internal static IReadOnlyDictionary<string, decimal> SkillWeights(string[]? priorities, GenerationQuickLimits? limits)
    {
        var weights = SkillPreferences(priorities, limits);
        return SheetCatalog.Skills.ToDictionary(id => id, id => weights?.GetValueOrDefault(id) is { } asked ? asked.Excluded ? 0 : asked.Weight : 1, StringComparer.Ordinal);
    }

    // A mesma leitura de prioridades e limites serve ao sorteio e à conta das chances.
    internal static Dictionary<string, SkillPreference>? SkillPreferences(string[]? priorities, GenerationQuickLimits? limits)
    {
        var preferences = priorities is { Length: > 0 }
            ? priorities.ToDictionary(id => id, _ => new SkillPreference(Weight: 4), StringComparer.Ordinal) : null;
        if (limits?.Skills is null && limits?.SkillGroups is null)
            return preferences;
        preferences ??= new(StringComparer.Ordinal);
        foreach (var limit in limits.Skills ?? [])
            preferences[limit.Id] = (preferences.GetValueOrDefault(limit.Id) ?? new()) with
            { Minimum = limit.Minimum ?? 0, Maximum = limit.Maximum ?? 10, Excluded = limit.Excluded, Weight = limit.Weight ?? preferences.GetValueOrDefault(limit.Id)?.Weight ?? 1 };
        foreach (var group in limits.SkillGroups ?? [])
            foreach (var id in group.Skills)
            {
                var preference = preferences.GetValueOrDefault(id) ?? new();
                preferences[id] = preference with { Weight = preference.Weight * group.Weight };
            }
        return preferences;
    }

    internal static string[]? CanonicalPriorities(string[]? values) => values is { Length: > 0 }
        ? values.Order(StringComparer.Ordinal).ToArray() : null;

    private static bool ValidStageSeed(string? value) => value is null || ValidSeed(value);
    internal static bool ValidSeed(string? value) => value is { Length: > 0 and <= 20 }
        && ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out _);

    private static string? Normalize(string? value) => value is null ? null
        : ulong.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);

    private static GenerationSeed StageSeed(GenerationSeed original, string? value) => value is null ? original
        : new(ulong.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture), original.AlgorithmVersion,
            original.RulesVersion, original.CatalogVersion, original.TemplateVersion);

    private static Result<GenerationQuickResult> Fail(string error) => Result<GenerationQuickResult>.Fail(error);
}
