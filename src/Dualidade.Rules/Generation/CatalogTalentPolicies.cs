using Dualidade.Domain;

namespace Dualidade.Rules.Generation;

// Diretriz CEO/CCO de 27/12/2026: o gerador compra no catálogo inteiro da campanha, e não só nos 24 talentos iniciais.
// Cadastro, elegibilidade, autorização de uso e disponibilidade continuam conferidos um a um; aqui só some a lista fechada.
public static class CatalogTalentPolicies
{
    public const string Version = "g09-full-catalog-1";
    private const string Directive = "Diretriz final CEO/CCO de 27/12/2026";

    // Campanha que só tem os 24 iniciais continua no sorteio exato de sempre, com as mesmas sequências.
    public static bool Active(CampaignState state) => (state.TalentCatalog ?? []).Any(definition => !ReviewedStarterTalents.IsGeneratorTalent(definition.Id) && Offered(state, definition));

    public static ReviewedTalentGenerationPolicy[] Policies(CampaignState state) => !Active(state) ? ReviewedStarterTalents.Policies(state)
        : [.. (state.TalentCatalog ?? []).Where(definition => Offered(state, definition)).Select(definition =>
        {
            var key = new CatalogDefinitionKey(CatalogDefinitionKind.Talent, definition.Id, definition.Version, state.Id, TalentExecutorRules.Fingerprint(definition));
            CatalogGateEvidence Gate(CatalogGate gate, string reference) => new(key, gate, CatalogGateState.Confirmed, reference);
            var executed = TalentExecutorRules.NeedsAuthorization(definition);
            return new ReviewedTalentGenerationPolicy(key,
            [
                Gate(CatalogGate.RecoveredSource, definition.Source),
                Gate(CatalogGate.AuthorRule, $"{Directive}: catálogo integral adquirível e disponível ao gerador"),
                Gate(CatalogGate.PlaytestBaseline, "Valores do catálogo; balanceamento em campanha continua fora da geração"),
                Gate(CatalogGate.CompleteParameters, "Custo, nível, dependências e requisitos tipados do próprio cadastro"),
                Gate(CatalogGate.TestedExecutor, executed ? "Executor do efeito, conferido pelo conteúdo exato" : "Efeito narrativo arbitrado pelo mestre; a aquisição não depende de executor"),
                Gate(CatalogGate.AutomaticUse, executed ? "Autorização do mestre para o conteúdo exato" : "Nenhum uso automático: o mestre arbitra"),
                Gate(CatalogGate.AutomaticGeneration, $"{Directive}, §1")
            ], 1, 10, $"{Version}: nível, classe, capacidade aprendida e dependências conferidos na ficha do candidato",
                AllowInactiveHybrid: true, AllowAdvancedHybrid: true, AllowPureNarrativeInnate: true, AllowNarrativeUnawareness: true,
                AllowProspectiveRelic: true, AllowProspectiveProfane: true, AllowProspectiveAvatar: true, AllowProspectiveFirstEcho: true, AllowProspectiveImmortal: true,
                AllowTypedRequirements: true);
        })];

    // Talento que muda o orçamento de atributos mexeria nos pontos já distribuídos; nenhum do catálogo atual faz isso.
    private static bool Offered(CampaignState state, TalentDefinition definition) => definition.Verified && definition.Public && SheetCatalog.IsPublishedTalent(definition)
        && (definition.Effects ?? []).All(effect => effect.Kind != TalentEffectKind.AttributeBudgetPotential)
        && (!TalentExecutorRules.NeedsAuthorization(definition) || state.TalentExecutorAuthorizations is not null && TalentExecutorRules.Authorized(state, definition));

    public static Result<VerifiedTalentContext> Resolve(CampaignState state, CandidateMasteries candidate, InitialCandidateRelicPlan? relic = null, InitialProfanePlan? profane = null,
        InitialAvatarPlan? avatar = null, InitialFirstEchoPlan? echo = null, InitialImmortalPlan? immortal = null) => Active(state)
            ? CandidateTalentAuthority.ResolveCatalog(state, candidate, Policies(state), relic, profane, avatar, echo, immortal)
            : CandidateTalentAuthority.Resolve(state, candidate, ReviewedStarterTalents.Policies(state), relic, profane, avatar, echo, immortal);

    public static Result<StarterTalentPreference[]> CheckPreferences(CampaignState state, StarterTalentPreference[]? wanted, IReadOnlyCollection<ReviewedTalentGenerationPolicy> policies)
    {
        var read = ReviewedStarterTalents.CheckPreferences(wanted, policies);
        // Talento que está no catálogo da mesa, mas sem conteúdo publicado ou sem autorização, não é desconhecido.
        return read.IsSuccess || read.Error != StarterTalentPreferences.Invalid || !Active(state)
            || wanted?.Any(item => item?.Id is { } id && (state.TalentCatalog ?? []).Any(definition => definition.Id == id) && policies.All(policy => policy.Definition.Id != id)) != true
                ? read : Result<StarterTalentPreference[]>.Fail(StarterTalentPreferences.Withheld);
    }
}
