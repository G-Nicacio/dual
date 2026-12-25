# G09-MEGA2 — EnergyFlowFoundation (experimental, não habilitado)

Baseline MobilityGenerationPilot: 2253 testes, 318 caminhos. A fonte `Continuar RPG Frederick Conquista(4).txt` (SHA-256 `c0fc24eee0be70ecde9b68f14e2769c387b2254c6c5d76abc39ddf10e2c1a60a`), linhas 48002–48005, define EN06 (10%, raiz), EN07 (+10% original, EN06), EN08 (+3 contextual em resistência a interferência externa na própria energia, EN06), EN09 (+15% original, EN07). Custo 1. Revisão experimental `g09-energy-flow-1`, sujeita a playtest nos termos da delegação de 23/12/2026. Não é promoção para geração nem validação de balanceamento em campanha.

## Cálculo e autoridade prospectivos

`L0` é o Limite convencional inteiro já calculado por EnergyRules, incluindo a fórmula e o arredondamento vigentes de reserva, atributos e LimitAdjustment, antes de Doskonalosc. EN06/07/09 incrementam respectivamente 0,10/0,10/0,15 de L0; não capitalizam sobre o resultado anterior. EN08 não aumenta vazão. Escolha experimental de composição: `floor(L0 * (1 + soma) * D)`, D=1,5 apenas quando Doskonalosc está efetivamente ativo segundo a regra já vigente; caso contrário D=1. O floor convencional de L0 é preservado; o arredondamento final ocorre após a composição. Exemplo L0=1000: 1100, 1200, 1350, 2025 com os três incrementos e Doskonalosc. Sem talentos, inclusive Doskonalosc, cálculo legado idêntico. Não existe cap novo no Limite; o saldo próprio efetivo continua sendo exigido pelo pagamento.

A fração é resolvida somente a partir de revisões exatas, aquisições pinadas, custo, nível e autorização operacional explícita no snapshot, inclusive cada ancestral. Revogação de EN06 suprime a cadeia inteira; revogar EN07 suprime EN07/09, não EN08. EN08 exige um teste existente contextualizado pelo mestre: não concede rolagem automática, perícia global, acesso, imunidade ou mitigação. Não modifica estoque, reserva, energia protegida, pool passivo, saldo, controle, multiplicador de custo de Doskonalosc ou sobrecarga. Não concede Inata, Relíquia ou Vox. `ReviewedEnergyFlow.Derive/Pay` são adaptadores explícitos isolados e reutilizam o núcleo de EnergyRules, não modificam o snapshot original.

## Bloqueio deliberado antes da ativação

`ReviewedStarterTalents.RequiresExactDefinition` reserva a revisão e a nova espécie de efeito, mas `IsExact` global ainda não aceita essas definições. `SheetCatalog.ValidateTalents/ValidateStandaloneTalent` e `TalentExecutorRules.SetAuthorization` rejeitam inclusive as revisões preparadas. As fixtures prospectivas montam evidências sintéticas em memória para testar a resolução da cadeia e o pagamento; não são testes de aquisição válida nem registro em campanha. Nenhuma chamada de produção consome o adaptador. Não se deve instalar esses nós manualmente, editar `LimitAdjustment` para simular talentos, persistir a fração ou habilitar a revisão antes da propagação completa. Os enums foram apenas acrescidos ao final, preservando valores anteriores.

## Próxima entrega: ativação operacional e consistência

Inventário inicial (não declarar exaustivo sem nova busca):

- `EnergyRules` e `SheetRules.Project`, `CombatProjection`, projeções de custo/recursos; manter um único valor efetivo de Limite.
- `ResourceEngine.Pay`, `ResourceTime.ProcessEffect` (inclusive grupo simultâneo), `CombatValidation.Payment` e `PaymentFingerprint`, `CombatAttackResolution`, `CombatTurns`, `ArenaRules`, `SpatialExecution`, `Campaigns`, `ArenaCommands`: levar autoridade atual e revalidar no commit, sem gravar fração derivada.
- `ManifestationPaymentRules`, `AssetEngine`, `VoxInstantRules`, `VoxOriginalAutomaticRules`, `VoxReactionRules`, `ManualCandidateVox` e geradores de recursos: distinguir prévia prospectiva de execução persistida; não conceder acesso, conhecimento ou autorização de manifestação.
- `RegenerationRules`/`RegenerationCombatRules`, `HartowanieLifecycleRules`, `TrwanieCombatRules`, `DivineMaintenanceRules`/`DivineMaintenanceBoundary`, `RacialBoundaryRules`, `RacialArsenalCommands/Execution/Reactions/Structures`, `RacialBastionRules`, `RacialInterruptionRules`, `RacialReflectionRules`: preservar fronteiras de manutenção, recuperação e decisão, pagar Doskonalosc antes de aplicar seu benefício.
- `StrahlRules`, `StrahlSalvoRules`, `StrahlVariantRules` e seus adaptadores: preservar `IgnoreLimit`, pagamento vital, ambientais, ordem de liquidação, políticas, controle e multiplicadores. Não converter esses bypasses em consumo limitado.
- `CandidateResourceInitialization`, `CandidateTalentGeneration`, `CandidateCanonicalSheet`, `GenerationStarterConfirmation`: quando houver piloto de geração, calcular recursos após autoridade de talentos, revalidar no selo, manter rascunhos e streams legados. N7–N10 seguem bloqueados.
- EN08: conectar ao mecanismo existente de checks contextuais com filtro transitivo da autoridade, sem escolher perícia ou inventar teste universal de resistência. Revisar se uma manifestação já contém o contexto explícito antes de aplicar.

Conferir todos os chamadores `Derive/Pay/PayRegeneration/PrepareJointStrahl/Project/KnownCost` e adaptadores indiretos; distingui-los dos helpers que usam apenas reserva/controle e dos fixtures isolados. Só ativar revisão exata após testes de preview/execução/revogação em campanha, simultâneo/seqüencial, manutenção, Doskonalosc, reconexão e ausência de promoção. Sem migração SQL, sem mudanças de regras de acesso; MB08/10 e CJ05 continuam pendentes.

19 casos C# escritos (fixture prospectiva): matriz aditiva, revogação transitiva, fingerprints/pins/custos duplicados ou alterados, EN08 contextual, pagamento individual/simultâneo, saldo/ambiente, Doskonalosc e controle zero, arredondamento, sobrecarga e bloqueio operacional. C# e formatação ainda dependem do DEV.
