using Dualidade.Domain;
using Dualidade.Rules.Generation;

namespace Dualidade.Rules;

// Reviewed experimental content, exact original roots. A different revision/fingerprint cannot inherit this policy.
public static class ReviewedStarterTalents
{
    public const string Version = "g09-starter-1";
    public const string ExpansionVersion = "g09-starter-2";
    public const string ContextVersion = "g09-starter-3";
    public const string ExtendedContextVersion = "g09-starter-4";
    public const string SourceHash = "c0fc24eee0be70ecde9b68f14e2769c387b2254c6c5d76abc39ddf10e2c1a60a";
    private static TalentDefinition Node(string id, string name, string category, string text, int line, TalentEffectKind kind) =>
        new(id, name, category, 1, 1, [], text, $"C{line} SHA256:{SourceHash}", Version, true, true,
            Effects: [new(kind, text, 2)]);

    private static TalentDefinition Expansion(string id, string name, string category, string text, int line, TalentEffectKind kind, decimal value, string[] prerequisites) =>
        new(id, name, category, 1, 1, prerequisites, text, $"C{line} SHA256:{SourceHash}", ExpansionVersion, true, true,
            Effects: [new(kind, text, value)]);

    private static TalentDefinition ContextNode(string id, string name, string category, string text, int line, decimal value, string[] prerequisites) =>
        new(id, name, category, 1, 1, prerequisites, text, $"C{line} SHA256:{SourceHash}", ContextVersion, true, true,
            Effects: [new(TalentEffectKind.ReviewedContextualCheck, text, value)]);

    private static TalentDefinition ExtendedContextNode(string id, string name, string category, string text, int line, decimal value, string[] prerequisites) =>
        new(id, name, category, 1, 1, prerequisites, text, $"C{line} SHA256:{SourceHash}", ExtendedContextVersion, true, true,
            Effects: [new(TalentEffectKind.ReviewedContextualCheck, text, value)]);

    public static TalentDefinition[] Definitions() =>
    [
        Node("DF01", "Reflexo Defensivo", "Defesa", "+2 na CA de Esquiva.", 47897, TalentEffectKind.PassiveDodge),
        Node("DF06", "Guarda Sólida", "Defesa", "+2 na CA de Bloqueio.", 47902, TalentEffectKind.PassiveBlock),
        Node("DF11", "Guarda Técnica", "Defesa", "+2 na CA de Aparo.", 47907, TalentEffectKind.PassiveParry),
        Node("MB01", "Passadas Longas", "Mobilidade", "+2 m de movimentação máxima.", 47953, TalentEffectKind.PassiveMovement),
        Expansion("MB02", "Corredor", "Mobilidade", "Corrida concede 2,5× o deslocamento, em vez de 2×.", 47954, TalentEffectKind.StarterDash, 2.5m, ["MB01"]),
        Expansion("MB03", "Arrancada", "Mobilidade", "+2 m no primeiro turno de cada combate.", 47955, TalentEffectKind.StarterFirstTurnMovement, 2, ["MB01"]),
        Expansion("MT11", "Observador", "Mental", "+2 em Percepção e Investigação.", 48108, TalentEffectKind.StarterObservation, 2, []),
        Expansion("MT16", "Eloquência", "Mental", "+2 em Persuasão e Atuação.", 48113, TalentEffectKind.StarterEloquence, 2, []),
        ContextNode("EN01", "Sensibilidade", "Energética", "+2 nos testes de Manipulação relacionados à análise energética.", 47997, 2, []),
        ContextNode("EN03", "Leitura Refinada", "Energética", "+3 nos testes de Percepção para localizar presenças energéticas detectáveis.", 47999, 3, ["EN01"]),
        ContextNode("CJ15", "Ocultista", "Conjuração", "+3 nos testes de Conhecimento sobre rituais demoníacos.", 48068, 3, []),
        ContextNode("MT12", "Dedução", "Mental", "+3 em testes para estabelecer relações entre evidências já descobertas.", 48109, 3, ["MT11"]),
        ContextNode("MT13", "Leitura Comportamental", "Mental", "+2 em Intuição contra Enganação.", 48110, 2, ["MT11"]),
        ContextNode("MT14", "Diagnóstico", "Mental", "+3 em testes de Medicina para identificar condições e ferimentos.", 48111, 3, ["MT12"]),
        ContextNode("MT17", "Impostor", "Mental", "+3 em testes de Enganação para sustentar identidades falsas.", 48114, 3, ["MT16"]),
        ContextNode("MT18", "Presença Dominante", "Mental", "+3 em Intimidação durante interações diretas.", 48115, 3, ["MT16"]),
        ExtendedContextNode("DF03", "Evasão", "Defesa", "+3 em testes de Reflexos contra ataques em área.", 47899, 3, ["DF01"]),
        ExtendedContextNode("DF16", "Constituição Resiliente", "Defesa", "+3 em testes contra condições físicas.", 47912, 3, []),
        ExtendedContextNode("MB16", "Equilíbrio", "Mobilidade", "+3 em testes contra quedas e deslocamentos involuntários.", 47968, 3, []),
        ExtendedContextNode("CJ16", "Decifrador", "Conjuração", "+3 nos testes de Investigação para interpretar símbolos e registros ritualísticos.", 48069, 3, ["CJ15"]),
        ExtendedContextNode("MT06", "Disciplina Mental", "Mental", "+2 em testes contra condições mentais.", 48103, 2, []),
        ExtendedContextNode("MT07", "Mente Fria", "Mental", "+3 adicionais em testes contra medo e intimidação sobrenatural.", 48104, 3, ["MT06"]),
        ExtendedContextNode("MT08", "Identidade Sólida", "Mental", "+3 em testes contra tentativas de manipulação mental.", 48105, 3, ["MT06"]),
        ExtendedContextNode("MT09", "Recuperação Psicológica", "Mental", "Quando uma condição mental permite novos testes para encerrá-la, recebe +3 nesses testes.", 48106, 3, ["MT08"])
    ];

    private static readonly IReadOnlyDictionary<string, string> Fingerprints = Definitions()
        .ToDictionary(d => d.Id, TalentExecutorRules.Fingerprint, StringComparer.Ordinal);

    private static bool IsStarterExact(TalentDefinition definition) => Fingerprints.TryGetValue(definition.Id, out var expected) && expected == TalentExecutorRules.Fingerprint(definition);

    public static bool IsExact(TalentDefinition definition) => IsStarterExact(definition) || ReviewedDefensiveWear.IsExact(definition) || ReviewedRiposte.IsExact(definition) || ReviewedObstinacy.IsExact(definition) || ReviewedVoxStudy.IsExact(definition) || ReviewedReposeRecovery.IsExact(definition) || ReviewedItinerant.IsExact(definition) || ReviewedMobility.IsExact(definition);

    public static bool RequiresExactDefinition(TalentDefinition definition) => ReviewedItinerant.ReservedRevision(definition) || ReviewedMobility.ReservedRevision(definition) || ReviewedEnergyFlow.ReservedRevision(definition) || ReviewedMasteryLearning.ReservedRevision(definition) || (definition.Effects ?? []).Any(e => e is not null && e.Kind is
        TalentEffectKind.PassiveDodge or TalentEffectKind.PassiveBlock or TalentEffectKind.PassiveParry or TalentEffectKind.PassiveMovement
        or TalentEffectKind.StarterDash or TalentEffectKind.StarterFirstTurnMovement or TalentEffectKind.StarterObservation or TalentEffectKind.StarterEloquence
        or TalentEffectKind.ReviewedContextualCheck or TalentEffectKind.ReviewedDefensiveWear or TalentEffectKind.ReviewedRiposte or TalentEffectKind.ReviewedObstinacy or TalentEffectKind.ReviewedVoxLearningSlots or TalentEffectKind.ReviewedReposeRecovery or TalentEffectKind.ReviewedItinerantRecitation or TalentEffectKind.ReviewedDifficultTerrain or TalentEffectKind.ReviewedFallDamage or TalentEffectKind.ReviewedEnergyFlow);

    // Energy executors use their own transitive authority, not the generic starter resolver.
    public static bool ValidDefinition(TalentDefinition definition) => !RequiresExactDefinition(definition)
        || IsExact(definition) || ReviewedEnergyFlow.IsExact(definition);

    private static bool Authorized(CampaignState state, TalentDefinition definition) => IsExact(definition)
        && state.TalentExecutorAuthorizations is not null && TalentExecutorRules.Authorized(state, definition);

    private static TalentDefinition[] Acquired(CampaignState state, SheetState sheet)
    {
        if (sheet.Talents.Length == 0 || state.TalentExecutorAuthorizations is null)
            return [];
        var definitions = SheetCatalog.Revisions(state).Where(d => sheet.Talents.Any(t => t.DefinitionId == d.Id && t.Version == d.Version)
            && IsExact(d) && d.MinimumLevel <= sheet.Level).ToArray();
        bool Own(TalentDefinition d) => sheet.Talents.Count(t => t.DefinitionId == d.Id) == 1
            && sheet.Talents.Contains(new TalentAcquisition(d.Id, d.Version, d.Cost));
        bool OwnClosure(TalentDefinition d) => Own(d)
            && d.Prerequisites.All(id => definitions.Any(required => required.Id == id && OwnClosure(required)));
        return definitions.Where(d => Authorized(state, d) && OwnClosure(d)).ToArray();
    }

    internal static bool HasAcquired(CampaignState state, SheetState sheet, string id) => Acquired(state, sheet).Any(d => d.Id == id);

    private static decimal Effect(TalentDefinition[] definitions, TalentEffectKind kind) =>
        definitions.Where(d => d.Effects!.Single().Kind == kind).Select(d => d.Effects!.Single().Value ?? 0).DefaultIfEmpty(0).Max();

    public static PassiveCombatBonuses Bonuses(CampaignState state, SheetState sheet)
    {
        var acquired = Acquired(state, sheet);
        return new(Effect(acquired, TalentEffectKind.PassiveDodge), Effect(acquired, TalentEffectKind.PassiveBlock),
            Effect(acquired, TalentEffectKind.PassiveParry), Effect(acquired, TalentEffectKind.PassiveMovement));
    }

    // Talentos cujo efeito inteiro já está nos bônus acima e nas perícias. Os outros existem na ficha, mas dependem de cena.
    internal static HashSet<string> CountedInCombatMath(CampaignState state, SheetState sheet) => [.. Acquired(state, sheet)
        .Where(definition => definition.Effects!.Single().Kind is TalentEffectKind.PassiveDodge or TalentEffectKind.PassiveBlock or TalentEffectKind.PassiveMovement
            or TalentEffectKind.StarterObservation or TalentEffectKind.StarterEloquence).Select(definition => definition.Id)];

    public static decimal DashGrant(CampaignState state, SheetState sheet) =>
        Math.Max(1, Effect(Acquired(state, sheet), TalentEffectKind.StarterDash) - 1);

    public static decimal FirstTurnMovement(CampaignState state, SheetState sheet) =>
        Effect(Acquired(state, sheet), TalentEffectKind.StarterFirstTurnMovement);

    public static Dictionary<string, int>? SkillBonuses(CampaignState state, SheetState sheet)
    {
        var acquired = Acquired(state, sheet);
        var result = new Dictionary<string, int>(StringComparer.Ordinal);
        var observation = (int)Effect(acquired, TalentEffectKind.StarterObservation);
        var eloquence = (int)Effect(acquired, TalentEffectKind.StarterEloquence);
        if (observation != 0)
        {
            result.Add("perception", observation);
            result.Add("investigation", observation);
        }
        if (eloquence != 0)
        {
            result.Add("persuasion", eloquence);
            result.Add("performance", eloquence);
        }
        return result.Count == 0 ? null : result;
    }

    // Explicitly scoped manual tests: the GM determines the context and whether a test exists.
    // No unconditional skill, detection, ritual access or action grant is created.
    private static (ReviewedCheckContext Context, string? SkillId, string Label)? CheckScope(string id) => id switch
    {
        "EN01" => (ReviewedCheckContext.EnergyAnalysis, "manipulation", "Análise energética"),
        "EN03" => (ReviewedCheckContext.DetectableEnergy, "perception", "Localizar presença energética detectável"),
        "CJ15" => (ReviewedCheckContext.DemonicRitualKnowledge, "knowledge", "Conhecimento sobre rituais demoníacos"),
        "MT12" => (ReviewedCheckContext.EvidenceConnection, null, "Relacionar evidências já descobertas"),
        "MT13" => (ReviewedCheckContext.InsightAgainstDeception, "insight", "Intuição contra Enganação"),
        "MT14" => (ReviewedCheckContext.MedicalDiagnosis, "medicine", "Identificar condições e ferimentos"),
        "MT17" => (ReviewedCheckContext.FalseIdentity, "deception", "Sustentar identidade falsa"),
        "MT18" => (ReviewedCheckContext.DirectIntimidation, "intimidation", "Intimidação em interação direta"),
        "DF03" => (ReviewedCheckContext.AreaAttackReflex, "reflexes", "Reflexos contra ataques em área"),
        "DF16" => (ReviewedCheckContext.PhysicalCondition, null, "Testes contra condições físicas"),
        "MB07" => (ReviewedCheckContext.MovementAcrobatics, "acrobatics", "Acrobacia relacionada à movimentação"),
        "MB16" => (ReviewedCheckContext.FallOrForcedMovement, null, "Testes contra quedas ou deslocamentos involuntários"),
        "CJ16" => (ReviewedCheckContext.RitualRecords, "investigation", "Interpretar símbolos e registros ritualísticos"),
        "CJ03" => (ReviewedCheckContext.VoxResearch, "knowledge", "Conhecimento relacionado aos Vox"),
        "MT06" => (ReviewedCheckContext.MentalCondition, null, "Testes contra condições mentais"),
        "MT07" => (ReviewedCheckContext.SupernaturalFear, null, "Medo e intimidação sobrenatural (bônus total)"),
        "MT08" => (ReviewedCheckContext.MentalManipulation, null, "Tentativas de manipulação mental"),
        "MT09" => (ReviewedCheckContext.MentalConditionRecovery, null, "Novo teste permitido para encerrar condição mental (bônus total)"),
        _ => null
    };

    private static TalentDefinition[] ContextualAcquired(CampaignState state, SheetState sheet)
    {
        var acquired = Acquired(state, sheet);
        return acquired.Where(d => (d.Id != "CJ03" || acquired.Any(root => root.Id == "CJ01")
            && RacialAccessRules.Inspect(sheet).Vox == RacialEligibility.Eligible)
            && (d.Id != "MB07" || acquired.Any(root => root.Id == "MB06"))).ToArray();
    }

    public static int ContextBonus(CampaignState state, SheetState sheet, ReviewedCheckContext context, string? skillId) =>
        ContextualAcquired(state, sheet).Where(d => CheckScope(d.Id) is { } scope && (scope.Context == context
                || scope.Context == ReviewedCheckContext.MentalCondition && context is
                    ReviewedCheckContext.SupernaturalFear or ReviewedCheckContext.MentalConditionRecovery)
            && (scope.SkillId is null || scope.SkillId == skillId))
            .Sum(d => (int)d.Effects!.Single().Value!.Value)
        + ReviewedEnergyFlow.ResistanceBonus(state, sheet, context);

    public static ReviewedCheckBonus[]? ContextualBonuses(CampaignState state, SheetState sheet)
    {
        var rows = new List<ReviewedCheckBonus>();
        foreach (var definition in ContextualAcquired(state, sheet))
        {
            if (CheckScope(definition.Id) is not { } scope) continue;
            var bonus = ContextBonus(state, sheet, scope.Context, scope.SkillId);
            rows.Add(new(definition.Id, scope.Context, scope.SkillId, scope.Label, bonus,
                scope.SkillId is { } skill ? CombatMath.Skill(sheet, skill, state, scope.Context) : null));
        }
        // EN08 uses the stricter energy-flow authority, including current authorization of EN06.
        // It is a bonus to an existing test, not a permanent skill contribution.
        var resistance = ReviewedEnergyFlow.ResistanceBonus(state, sheet, ReviewedCheckContext.EnergyInterferenceResistance);
        if (resistance != 0)
            rows.Add(new("EN08", ReviewedCheckContext.EnergyInterferenceResistance, null,
                "Resistência contra interferência externa na própria energia", resistance, null));
        return rows.Count == 0 ? null : rows.OrderBy(row => row.TalentId, StringComparer.Ordinal).ToArray();
    }

    // As perícias que o próprio efeito muda ou testa.
    internal static string[] LinkedSkills(TalentDefinition definition) => (definition.Effects ?? []).FirstOrDefault()?.Kind switch
    {
        TalentEffectKind.StarterObservation => ["perception", "investigation"],
        TalentEffectKind.StarterEloquence => ["persuasion", "performance"],
        TalentEffectKind.ReviewedContextualCheck when CheckScope(definition.Id)?.SkillId is { } skill => [skill],
        _ => []
    };

    public static bool IsGeneratorTalent(string id) => Fingerprints.ContainsKey(id);

    // A mesma conferência para preparar fichas e para guardar preferências.
    public static Result<StarterTalentPreference[]> CheckPreferences(StarterTalentPreference[]? wanted, IReadOnlyCollection<ReviewedTalentGenerationPolicy> policies) =>
        StarterTalentPreferences.Canonical(wanted, policies.Select(policy => policy.Definition.Id).ToArray()) is { } preferences
            ? Result<StarterTalentPreference[]>.Success(preferences)
            // Talento do gerador que está no catálogo com conteúdo alterado ou sem autorização não é "desconhecido": o mestre precisa saber.
            : Result<StarterTalentPreference[]>.Fail(wanted?.Any(item => item?.Id is { } id && IsGeneratorTalent(id) && policies.All(policy => policy.Definition.Id != id)) == true
                ? StarterTalentPreferences.Withheld : StarterTalentPreferences.Invalid);

    // Teto técnico do empurrão da escolha inteligente: o sorteio continua sorteio e não vira busca de combo (D09-077).
    public const int MaximumSuggestion = 10;

    // Escolha inteligente (D09-073, 074, 081, 133 e 135): pesa mais o talento que melhora esta ficha, ou o que serve à perícia que a receita prefere.
    // Talento que o mestre já marcou fica como ele marcou. Efeito que depende da cena não tem número e só conta pela perícia ligada a ele.
    public static Result<StarterTalentPreference[]> Suggest(CandidateMasteries mastery, IReadOnlyCollection<string> offered, IReadOnlyCollection<StarterTalentPreference> own,
        OptimizationRecipe recipe, IReadOnlyDictionary<string, decimal> skillWeights)
    {
        var free = Definitions().Where(definition => offered.Contains(definition.Id, StringComparer.Ordinal) && own.All(item => item.Id != definition.Id)).ToArray();
        var gains = CandidateOptimization.TalentGains(mastery, recipe, skillWeights, Measured(free));
        if (!gains.IsSuccess)
            return Result<StarterTalentPreference[]>.Fail(gains.Error!);
        var best = gains.Value!.Values.DefaultIfEmpty(0).Max();
        var mean = SheetCatalog.Skills.Average(id => skillWeights.GetValueOrDefault(id, 1));
        return Result<StarterTalentPreference[]>.Success(free.Select(definition =>
        {
            var gain = best > 0 ? Math.Max(0, gains.Value[definition.Id]) / best * (MaximumSuggestion - 1) : 0;
            var affinity = mean > 0 && CheckScope(definition.Id)?.SkillId is { } skill ? Math.Min(MaximumSuggestion, skillWeights.GetValueOrDefault(skill, 1) / mean) - 1 : 0;
            return new StarterTalentPreference(definition.Id, CandidateTalentPreference.Favored, (int)Numbers.RoundAway(1 + recipe.Quality * Math.Max(gain, affinity)));
        }).Where(item => item.Factor >= 2).ToArray());
    }

    // D09-033 e 074: sinergia de 0 a 1. Pares que valem mais juntos ganham peso, e pares que se atrapalham são evitados, com o mesmo teto de 10 vezes.
    // Talento que o mestre obrigou entra na conta, porque a ficha vai tê-lo; excluído, preferido e desfavorecido ficam só como ele marcou.
    public static Result<StarterTalentPair[]> SuggestPairs(CandidateMasteries mastery, IReadOnlyCollection<string> offered, IReadOnlyCollection<StarterTalentPreference> own,
        OptimizationRecipe recipe, IReadOnlyDictionary<string, decimal> skillWeights, decimal synergy)
    {
        if (synergy is < 0 or > 1)
            return Result<StarterTalentPair[]>.Fail("invalid_candidate_optimization");
        var counted = Measured(Definitions().Where(definition => offered.Contains(definition.Id, StringComparer.Ordinal)
            && own.All(item => item.Id != definition.Id || item.Mode == CandidateTalentPreference.Required)));
        var alone = CandidateOptimization.TalentGains(mastery, recipe, skillWeights, counted);
        if (!alone.IsSuccess)
            return Result<StarterTalentPair[]>.Fail(alone.Error!);
        var joint = CandidateOptimization.TalentPairGains(mastery, recipe, skillWeights, counted, alone.Value!);
        if (!joint.IsSuccess)
            return Result<StarterTalentPair[]>.Fail(joint.Error!);
        // A régua é a mesma dos talentos sozinhos: o melhor deles vale o teto.
        var best = alone.Value!.Values.DefaultIfEmpty(0).Max();
        return Result<StarterTalentPair[]>.Success(best <= 0 ? [] : [.. joint.Value!.Select(pair => new StarterTalentPair(pair.First, pair.Second,
                (int)Numbers.RoundAway(1 + recipe.Quality * synergy * Math.Min(1, Math.Abs(pair.Gain) / best) * (MaximumSuggestion - 1)), pair.Gain > 0))
            .Where(pair => pair.Factor >= 2).OrderBy(pair => pair.First, StringComparer.Ordinal).ThenBy(pair => pair.Second, StringComparer.Ordinal)]);
    }

    internal static (string Id, PassiveCombatBonuses Bonuses, IReadOnlyDictionary<string, int> Skills)[] Measured(IEnumerable<TalentDefinition> definitions) =>
        [.. definitions.Select(definition =>
        {
            var effect = definition.Effects!.Single();
            var value = effect.Value ?? 0;
            return (definition.Id, new PassiveCombatBonuses(Dodge: effect.Kind == TalentEffectKind.PassiveDodge ? value : 0, Block: effect.Kind == TalentEffectKind.PassiveBlock ? value : 0,
                    MovementBeforeConditionMultiplier: effect.Kind == TalentEffectKind.PassiveMovement ? value : 0),
                (IReadOnlyDictionary<string, int>)(effect.Kind switch
                {
                    TalentEffectKind.StarterObservation => new Dictionary<string, int> { ["perception"] = (int)value, ["investigation"] = (int)value },
                    TalentEffectKind.StarterEloquence => new Dictionary<string, int> { ["persuasion"] = (int)value, ["performance"] = (int)value },
                    _ => []
                }));
        })];

    public static Result<StarterTalentDraw> ChoosePreferred(CandidateMasteries mastery, VerifiedTalentContext context,
        StarterTalentPreference[] preferences, GenerationSeed seed, ulong slot, int? depth = null, IReadOnlyCollection<StarterTalentPair>? pairs = null)
    {
        var inspected = CandidateTalentEligibility.Inspect(mastery, new(), context);
        if (!inspected.IsSuccess)
            return Result<StarterTalentDraw>.Fail(inspected.Error!);
        if (inspected.Value!.Diagnostics.Count != 0)
            return Result<StarterTalentDraw>.Fail("starter_catalog_not_ready");
        var sheet = mastery.Project();
        return StarterTalentPreferences.Draw(inspected.Value!.Talents.Where(t => t.Eligible && Fingerprints.ContainsKey(t.Pin.Id))
            .OrderBy(t => t.Pin.Id, StringComparer.Ordinal).ToArray(), preferences, SheetRules.Budget(sheet.Level, SheetRules.Potential(sheet)).Talents, seed, slot, depth, pairs);
    }

    // Bounded bitmask enumeration, no per-mask allocations. Preserve the original
    // order and random stream for the legacy four/eight/sixteen-node catalogs.
    public static Result<CandidateTalentRecipe> ChooseRecipe(CandidateMasteries mastery, VerifiedTalentContext context, GenerationSeed seed, ulong slot)
    {
        var inspected = CandidateTalentEligibility.Inspect(mastery, new(), context);
        if (!inspected.IsSuccess)
            return Result<CandidateTalentRecipe>.Fail(inspected.Error!);
        var report = inspected.Value!;
        if (report.Diagnostics.Count != 0)
            return Result<CandidateTalentRecipe>.Fail("starter_catalog_not_ready");
        var options = report.Talents.Where(t => t.Eligible && Fingerprints.ContainsKey(t.Pin.Id))
            .OrderBy(t => t.Pin.Id, StringComparer.Ordinal).ToArray();
        var sheet = mastery.Project();
        var budget = SheetRules.Budget(sheet.Level, SheetRules.Potential(sheet)).Talents;
        if (options.Length > 63)
            return Result<CandidateTalentRecipe>.Fail("starter_catalog_not_ready");
        if (budget > options.Length)
            return Result<CandidateTalentRecipe>.Fail("starter_talent_budget_unavailable");
        var indices = options.Select((option, index) => (option.Pin.Id, index)).ToDictionary(x => x.Id, x => x.index, StringComparer.Ordinal);
        if (options.Length > 24)
        {
            var wideRequirements = options.Select(option => option.PrerequisitePackage.Aggregate(0UL,
                (mask, id) => mask | (indices.TryGetValue(id, out var index) ? 1UL << index : 1UL << 63))).ToArray();
            var wide = ReviewedTalentPackages.DrawWide(wideRequirements, budget, seed, slot);
            if (wide is not { } wideMask)
                return Result<CandidateTalentRecipe>.Fail("starter_talent_budget_unavailable");
            return Result<CandidateTalentRecipe>.Success(new(options.Where((_, i) => (wideMask & (1UL << i)) != 0)
                .ToDictionary(t => t.Pin.Id, t => new TalentPreference(CandidateTalentPreference.Required, t.Pin.Version), StringComparer.Ordinal)));
        }
        var requirements = options.Select(option => option.PrerequisitePackage.Aggregate(0,
            (mask, id) => mask | (indices.TryGetValue(id, out var index) ? 1 << index : 1 << 24))).ToArray();
        if (options.Length > 16)
        {
            var sampled = ReviewedTalentPackages.Draw(requirements, budget, seed, slot);
            if (sampled is not { } selectedMask)
                return Result<CandidateTalentRecipe>.Fail("starter_talent_budget_unavailable");
            return Result<CandidateTalentRecipe>.Success(new(options.Where((_, i) => (selectedMask & (1 << i)) != 0)
                .ToDictionary(t => t.Pin.Id, t => new TalentPreference(CandidateTalentPreference.Required, t.Pin.Version), StringComparer.Ordinal)));
        }
        var packages = new List<int>();
        for (var mask = 1; mask < (1 << options.Length); mask++)
        {
            if (System.Numerics.BitOperations.PopCount((uint)mask) != budget)
                continue;
            var legal = true;
            for (var i = 0; i < options.Length; i++)
                if ((mask & (1 << i)) != 0 && (mask & requirements[i]) != requirements[i])
                {
                    legal = false;
                    break;
                }
            if (legal) packages.Add(mask);
        }
        if (packages.Count == 0)
            return Result<CandidateTalentRecipe>.Fail("starter_talent_budget_unavailable");
        var rng = seed.CreateStream("starter", slot, "reviewed-talent-package-v2");
        var bound = (ulong)packages.Count;
        var threshold = unchecked(0UL - bound) % bound;
        ulong draw;
        do { draw = rng.NextUInt64(); } while (draw < threshold);
        var chosenMask = packages[(int)(draw % bound)];
        var chosen = options.Where((_, i) => (chosenMask & (1 << i)) != 0);
        return Result<CandidateTalentRecipe>.Success(new(chosen.ToDictionary(t => t.Pin.Id,
            t => new TalentPreference(CandidateTalentPreference.Required, t.Pin.Version), StringComparer.Ordinal)));
    }

    // Explicit GM action only. No replacement, no silent reauthorization, no changes to unrelated definitions.
    public static Result<CampaignState> Install(CampaignState state, Guid actor, string reason)
    {
        if (!state.Members.Any(m => m.UserId == actor && m.Role == CampaignRole.GameMaster))
            return Result<CampaignState>.Fail("not_found");
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 1000 || state.Revision == long.MaxValue
            || state.Table?.Paused == true || !TableRules.SafeBoundary(state)
            || (state.Encounters ?? []).Any(e => e.Started && !e.Ended))
            return Result<CampaignState>.Fail("starter_catalog_unsafe_boundary");
        var additions = Definitions();
        if ((state.TalentCatalog ?? []).Any(d => additions.Any(a => a.Id == d.Id) && !IsExact(d))
            || SheetCatalog.Revisions(state).Any(d => additions.Any(a => a.Id == d.Id && a.Version == d.Version) && !IsExact(d)))
            return Result<CampaignState>.Fail("starter_catalog_conflict");
        // A previous explicit revocation is not undone by reinstalling the pack.
        if ((state.TalentCatalog ?? []).Any(d => IsStarterExact(d) && !Authorized(state, d)))
            return Result<CampaignState>.Fail("starter_catalog_existing_authorization_required");
        var incoming = (state.TalentCatalog ?? []).Concat(additions.Where(a => !(state.TalentCatalog ?? []).Any(d => d.Id == a.Id))).ToArray();
        var validated = SheetCatalog.PrepareImport(state, incoming);
        if (!validated.IsSuccess)
            return Result<CampaignState>.Fail(validated.Error!);
        var next = state with
        {
            TalentRevisionHistoryIncomplete = SheetCatalog.HistoryIncomplete(state),
            TalentRevisionHistory = SheetCatalog.HistoryAfterImport(state, incoming),
            TalentExecutorAuthorizations = TalentExecutorRules.PreserveLegacy(state),
            TalentCatalog = incoming
        };
        foreach (var definition in additions.Where(a => !(state.TalentCatalog ?? []).Any(d => d.Id == a.Id)))
        {
            // Historical revoked revisions must not regain permission through the pack installer either.
            if (SheetCatalog.Revisions(state).Any(d => d.Id == definition.Id && d.Version == definition.Version)
                && !Authorized(state, definition))
                return Result<CampaignState>.Fail("starter_catalog_existing_authorization_required");
            var authorized = TalentExecutorRules.SetAuthorization(next, new(definition.Id, definition.Version), actor, reason, true);
            if (!authorized.IsSuccess)
                return authorized;
            next = authorized.Value!;
        }
        return Result<CampaignState>.Success(next);
    }

    public static ReviewedTalentGenerationPolicy[] Policies(CampaignState state) => (state.TalentCatalog ?? [])
        .Where(d => IsStarterExact(d) && Authorized(state, d)).Select(d =>
        {
            var key = new CatalogDefinitionKey(CatalogDefinitionKind.Talent, d.Id, d.Version, state.Id, TalentExecutorRules.Fingerprint(d));
            CatalogGateEvidence Gate(CatalogGate gate, string reference) => new(key, gate, CatalogGateState.Confirmed, reference);
            return new ReviewedTalentGenerationPolicy(key,
            [
                Gate(CatalogGate.RecoveredSource, d.Source),
                Gate(CatalogGate.AuthorRule, "2026-12-22: quatro raízes autorizadas e homologação adicional delegada por Gustavo"),
                Gate(CatalogGate.PlaytestBaseline, "G09-MEGA1: baseline experimental, não balanceamento em campanha"),
                Gate(CatalogGate.CompleteParameters, "Fonte original, custo 1, grafo de requisitos explícito, sem consumo"),
                Gate(CatalogGate.TestedExecutor, "ReviewedStarterTalentTests, ReviewedExpansionTests, ReviewedContextualTests e ReviewedTalentPackagesTests; instalar somente após suíte verde"),
                Gate(CatalogGate.AutomaticUse, "Autorização operacional GM para fingerprint exato; testes contextuais calculados sob arbitragem explícita"),
                Gate(CatalogGate.AutomaticGeneration, "2026-12-22: delegação autoral; N1-N6 ordinário (cap racial respeitado); humano, híbrido de estágio validado, puro com Inata narrativa sem executor ou portador prospectivo de Relíquia N5-N6 revalidada; Profano autoral N1-N6 com ambos os acessos prospectivos revalidados; Avatar autoral N1-N6 com aquisição e eventual Relíquia prospectivas revalidadas; Primeiro Eco autoral histórico N1-N6 com declaração e eventual Relíquia revalidadas; Imortal convencional autoral N1-N6 com declaração histórica revalidada")
            ], 1, 6, "G09-MEGA2: N1-N6 ordinário (cap racial respeitado); humano, híbrido convencional ou assimilado, puro com Inata ainda não definida ou portador prospectivo de Relíquia revalidada; dependências verificadas no grafo",
                AllowInactiveHybrid: true, AllowAdvancedHybrid: true, AllowPureNarrativeInnate: true, AllowNarrativeUnawareness: true,
                AllowProspectiveRelic: true, AllowProspectiveProfane: true, AllowProspectiveAvatar: true, AllowProspectiveFirstEcho: true, AllowProspectiveImmortal: true);
        }).ToArray();
}
