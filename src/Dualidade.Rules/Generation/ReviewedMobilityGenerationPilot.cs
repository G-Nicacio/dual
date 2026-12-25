using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Separate, explicit experimental generation profile. The installed starter pool and its streams stay unchanged.
// The caller must resolve these policies against a real candidate and explicitly authorize each exact revision.
public static class ReviewedMobilityGenerationPilot
{
    public const string Version = "g09-mobility-generation-pilot-1";

    // MB08 and MB10 remain blocked by the unapproved universal jump rule.
    public static TalentDefinition[] Definitions() => ReviewedMobility.Definitions();

    private static bool Exact(TalentDefinition definition) => ReviewedMobility.IsExact(definition);

    private static bool Authorized(CampaignState state, TalentDefinition definition) =>
        state.TalentExecutorAuthorizations is not null && TalentExecutorRules.Authorized(state, definition);

    // No import, automatic authorization, new endpoint or default production caller.
    public static ReviewedTalentGenerationPolicy[] Policies(CampaignState state)
    {
        var additional = (state.TalentCatalog ?? []).Where(d => Exact(d) && Authorized(state, d)).Select(d =>
        {
            var key = new CatalogDefinitionKey(CatalogDefinitionKind.Talent, d.Id, d.Version, state.Id, TalentExecutorRules.Fingerprint(d));
            CatalogGateEvidence Gate(CatalogGate gate, string reference) => new(key, gate, CatalogGateState.Confirmed, reference);
            return new ReviewedTalentGenerationPolicy(key,
            [
                Gate(CatalogGate.RecoveredSource, d.Source),
                Gate(CatalogGate.AuthorRule, "2026-12-23: revisão e balanceamento experimental delegados pelo autor, sujeitos a playtest"),
                Gate(CatalogGate.PlaytestBaseline, "Piloto experimental isolado; não é balanceamento validado em campanha"),
                Gate(CatalogGate.CompleteParameters, "Custo unitário; terreno convencional atestado, Acrobacia contextual e queda causal racial"),
                Gate(CatalogGate.TestedExecutor, "ReviewedMobilityTests; 16 regressões homologadas no DEV"),
                Gate(CatalogGate.AutomaticUse, "Autorização GM atual da revisão exata; nenhum salto ou teste automático"),
                Gate(CatalogGate.AutomaticGeneration, "Somente perfil experimental explícito, N1-N6, humano convencional ou Avatar humano prospectivo revalidado")
            ], 1, 6, "Piloto de mobilidade: nível, origem, pré-requisitos e executor contextual", AllowProspectiveAvatar: true);
        });
        return ReviewedStudyGenerationPilot.Policies(state).Concat(additional).ToArray();
    }

    // No fallback into an unreviewed graph or implicit reallocation of historical talents.
    // This entrypoint is deliberately independent from the installed starter sampler.
    public static Result<CandidateTalentRecipe> ChooseRecipe(CandidateMasteries mastery, VerifiedTalentContext context, GenerationSeed seed, ulong slot)
    {
        var identity = mastery.Skills.Attributes.Identity;
        if (identity.RealIdentity.Origin != RacialOrigin.Human || identity.Level is < 1 or > 6
            || identity.Exceptions is not (CandidateIdentityException.None or CandidateIdentityException.Avatar)
            || context.ResolvedSheetFingerprint is null || context.History?.Count > 0 || context.Conflicts?.Count > 0)
            return Result<CandidateTalentRecipe>.Fail("mobility_pilot_context_unavailable");
        var inspected = CandidateTalentEligibility.Inspect(mastery, new(), context);
        if (!inspected.IsSuccess)
            return Result<CandidateTalentRecipe>.Fail(inspected.Error!);
        var report = inspected.Value!;
        if (report.Diagnostics.Count != 0)
            return Result<CandidateTalentRecipe>.Fail("starter_catalog_not_ready");
        var approved = Policies(context.Campaign).Select(p => (p.Definition.Id, p.Definition.Version)).ToHashSet();
        var options = report.Talents.Where(t => t.Eligible && approved.Contains((t.Pin.Id, t.Pin.Version)))
            .OrderBy(t => t.Pin.Id, StringComparer.Ordinal).ToArray();
        var sheet = mastery.Project();
        var budget = SheetRules.Budget(sheet.Level, SheetRules.Potential(sheet)).Talents;
        if (options.Length > 63 || budget > options.Length)
            return Result<CandidateTalentRecipe>.Fail("starter_talent_budget_unavailable");
        var indices = options.Select((option, index) => (option.Pin.Id, index)).ToDictionary(x => x.Id, x => x.index, StringComparer.Ordinal);
        var requirements = options.Select(option => option.PrerequisitePackage.Aggregate(0UL,
            (mask, id) => mask | (indices.TryGetValue(id, out var index) ? 1UL << index : 1UL << 63))).ToArray();
        var pilotSeed = new GenerationSeed(seed.BatchSeed, seed.AlgorithmVersion, seed.RulesVersion,
            $"{seed.CatalogVersion}/{Version}", seed.TemplateVersion);
        var chosen = ReviewedTalentPackages.DrawWide(requirements, budget, pilotSeed, slot);
        if (chosen is not { } mask)
            return Result<CandidateTalentRecipe>.Fail("starter_talent_budget_unavailable");
        return Result<CandidateTalentRecipe>.Success(new(options.Where((_, i) => (mask & (1UL << i)) != 0)
            .ToDictionary(t => t.Pin.Id, t => new TalentPreference(CandidateTalentPreference.Required, t.Pin.Version), StringComparer.Ordinal)));
    }
}
