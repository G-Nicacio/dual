# Matriz das 233 decisões

Vigente para o pacote de encerramento da F09, sobre o commit `60e6c9e4`, em 27/12/2026. Linha marcada "Encerramento de 27/12" foi implementada ou relida neste pacote. "Reavaliada", "Revista" e "no 0100" são passagens anteriores. Substitui a matriz inicial, em que todas as linhas diziam "A implementar/verificar".

**Como ler.** A situação descreve o produto que o mestre usa, não a biblioteca de regras.

| Situação | Significado | Total |
|---|---|---|
| Pronta | Está no produto e há teste nomeado para o ponto central | 187 |
| Parcial | Uma parte está no produto; a coluna final diz o que falta ou precisa ser conferido | 5 |
| Núcleo | Há código com teste, mas o produto não chega até ele | 19 |
| Falta | Não existe | 0 |
| Autor | Depende de decisão do Gustavo | 0 |
| Fora | A própria decisão ou o plano coloca em F10, F11 ou extensão futura | 13 |
| Processo | Regra de trabalho ou arquitetura, sem teste próprio | 9 |

**Limites.** Esta passagem ligou decisão, arquivo e teste pelo código, pela tela e pelos nomes dos testes; não reexecutou cada caso isolado nem releu cada teste linha a linha. Os nomes de arquivos e testes foram conferidos por script. "Pronta" ainda depende da auditoria da Dot e do ambiente oficial. Teste com ficha sintética não homologa catálogo real.

**D1, F1 e D2 não mudam os totais.** Placar, recompensa configurada e leitura do mestre vêm de D13 e ML-P10 do Caderno, fora das 233 decisões. A situação de cada uma está em [CONTINUIDADE.md](CONTINUIDADE.md).

## Encerramento da F09: o que fechou, o que foi adiado e o que falta

Das 233 decisões, 187 estão prontas, 13 são de fases futuras e 9 são regras de trabalho. Sobram 24, todas adiadas por decisão. Não há decisão autoral pendente. Uma releitura de 27/12, depois da primeira bateria, achou quatro lacunas que esta matriz dizia prontas (031, 099, 164 e 171); estão fechadas neste pacote e descritas em [encerramento-15-decisoes.md](encerramento-15-decisoes.md#releitura-depois-da-bateria). O alcance de cada uma está na linha dela.

### Adiadas por decisão já registrada: 24

| Decisões | Para onde | Fonte |
|---|---|---|
| 067, 080, 093, 173 a 179, 182 a 185 | Ápice e Ressurgimento, depois da F10. O ápice existe no núcleo e continua bloqueado em jogo | D09-230; PEN-09 em [02-contratos.md](02-contratos.md) |
| 002 | A parte que falta é o ápice, F10 | D09-230 |
| 118, 122, 138, 205, 206 | Uso pelo bot e pelo laboratório, F10 e F11 | D09-230; PEN-12 |
| 132 | Calibração, F11 | PEN-06; parecer do CCO de 25/12 |
| 207, 209 | Métricas, cenário e bot, F10 e F11 | D09-230 |
| 232 | Repaginação do site, depois da F09. A conferência visual final continua sendo condição do aceite | Pedido do Gustavo |

### As 15 que estavam abertas

A diretriz final de 27/12/2026 respondeu todas. O que foi feito está em [encerramento-15-decisoes.md](encerramento-15-decisoes.md).

| Situação | Decisões |
|---|---|
| Prontas | 001, 062, 073, 081, 099, 100, 101, 114, 147, 157, 167, 171, 222, 227, 231 |

### Correções a registros anteriores

- **D09-099 tem fonte.** Os registros até o 0100 diziam que não.
- **Os 22 talentos raciais** podem ser adquiridos desde este pacote, pela capacidade racial aprendida ou intrínseca.
- **"Falta catálogo" deixou de valer** para 037, 073 e 101. O catálogo existe; o que falta está escrito em cada linha.

### Medição dos limites

Produto, Linux de desenvolvimento com 4 processadores, mediana de 3 execuções. **Alocado** soma tudo o que a operação pediu ao longo do tempo; **pico** é o máximo ocupado ao mesmo tempo.

| Operação | Tempo | Alocado | Pico |
|---|---|---|---|
| Prévia de 20, humano N4 | 17 ms | 6 MB | 6 MB |
| Prévia de 20 com escolha inteligente a 100%, humano N4 | 2,9 s | 1,6 GB | 145 MB |
| Prévia de 20 com escolha inteligente a 100%, demônio puro N6 | 3,8 s | 1,7 GB | 147 MB |
| Amostra de 400, humano N4 | 0,13 s | 72 MB | 72 MB |
| Amostra de 100 com escolha inteligente a 100%, humano N4 | 14,3 s | 8,0 GB | 172 MB |

Medida oficial, no Windows do CEO, 32 processadores lógicos, commit `71ab53f9`, mediana de 3 execuções, todas determinísticas:

| Operação | Tempo | Alocado | Pico |
|---|---|---|---|
| Prévia de 20, humano N4 | 8 ms | 6 MB | 5 MB |
| Prévia de 20 com escolha inteligente a 100%, humano N4 | 1,3 s | 1,6 GB | 62 MB |
| Prévia de 20 com escolha inteligente a 100%, demônio puro N6 | 1,3 s | 1,7 GB | 64 MB |
| Amostra de 400, humano N4 | 0,09 s | 72 MB | 42 MB |
| Amostra de 100 com escolha inteligente a 100%, humano N4 | 6,3 s | 8,0 GB | 86 MB |

## Por bloco

| Bloco | Pronta | Parcial | Núcleo | Falta | Autor | Fora | Processo |
|---|---|---|---|---|---|---|---|
| P01 | 7 | 1 | 0 | 0 | 0 | 0 | 0 |
| P02 | 9 | 0 | 0 | 0 | 0 | 0 | 0 |
| P03 | 10 | 0 | 0 | 0 | 0 | 0 | 0 |
| P04 | 10 | 0 | 0 | 0 | 0 | 0 | 0 |
| P05 | 11 | 0 | 0 | 0 | 0 | 0 | 0 |
| P06 | 10 | 0 | 0 | 0 | 0 | 0 | 0 |
| P07 | 10 | 0 | 1 | 0 | 0 | 0 | 0 |
| P08 | 11 | 0 | 1 | 0 | 0 | 0 | 0 |
| P09 | 14 | 0 | 1 | 0 | 0 | 0 | 0 |
| P10 | 14 | 0 | 0 | 0 | 0 | 1 | 0 |
| P11 | 11 | 0 | 2 | 0 | 0 | 0 | 0 |
| P12 | 15 | 1 | 1 | 0 | 0 | 0 | 0 |
| P13 | 16 | 0 | 0 | 0 | 0 | 0 | 0 |
| P14 | 15 | 0 | 0 | 0 | 0 | 0 | 0 |
| P15 | 2 | 0 | 11 | 0 | 0 | 0 | 0 |
| P16 | 15 | 0 | 0 | 0 | 0 | 0 | 0 |
| P17 | 0 | 2 | 2 | 0 | 0 | 12 | 0 |
| P18 | 7 | 1 | 0 | 0 | 0 | 0 | 9 |

## Decisões

O texto de cada decisão está em [01-decisoes.md](01-decisoes.md).

| Decisão | Bloco | Situação | Código | Teste | Falta ou observação |
|---|---|---|---|---|---|
| D09-001 | P01 | Pronta | `GenerationStarterConfirmation`, `CatalogTalentPolicies` | `WholeCatalogGenerationTests`, `whole-catalog.spec.ts` | Só NPC é criado, com confirmação atômica, do nível 1 ao teto natural de cada origem, até 10 para Avatar e Primeiro Eco Sobrenaturais. Ápice (F10) e cópia de jogador para laboratório (F11) seguem adiados. Encerramento de 27/12. |
| D09-002 | P01 | Parcial | `GenerationQuickPreview` | `GenerationQuickPreviewTests.SameSeedAndRecipeReproduceExistingSlotsWhenQuantityChanges` | Automática e regeneração assistida na tela. Ápice só no núcleo |
| D09-003 | P01 | Pronta | `GenerationQuickPreview`, `CandidateAttributeGeneration` | `CandidateAttributeGenerationTests.LocksCapsAndExtremeSpecializationArePreserved`, `generation-real.spec.ts` "editar todos os valores" | Cada campo da receita é fixo, em faixa, sorteado ou travado; valor derivado não é editável nem sorteado |
| D09-004 | P01 | Pronta | `CandidateOptimization`, `CandidateAttributeGeneration` | `GenerationOptimizationTests.MoreQualityNeverMeansLessUtilityAndTheReportedNumbersProveTheGain` | Qualidade, coerência e especialização na tela. [Detalhes](mega3-escolha-inteligente.md) |
| D09-005 | P01 | Pronta | `archetypes.ts` | `archetypes.test.mjs` "usar um arquétipo troca só as preferências" | O arquétipo só mexe em atributos, perícias e maestrias; o gerador não tem campo de comportamento |
| D09-006 | P01 | Pronta | `GenerationQuickPreview`, `CandidateSkillGeneration` | `GenerationVariabilityTests.BlankInheritsTheGeneralAndExplicitZeroIsZero` | Lotes e variabilidade geral, com valor próprio para atributos, perícias e maestrias |
| D09-007 | P01 | Pronta | `CandidateIdentityRules` | `CandidateIdentityTests.ProfileAndNaDoNotCreateAccessOrChangeWithLevel` |  |
| D09-008 | P01 | Pronta | `ManualEditor.tsx`, `GenerationAdministrativeEdit` | `GenerationConfirmationTests.AdministrativeRebalanceOfConfirmedNpcPreservesIdentityAndAppendsHistoryOnce`, `generation-real.spec.ts` "editar todos os valores" | Todos os valores da prévia são editáveis dentro do orçamento; a ficha criada usa a edição administrativa. [Detalhes](mega3-edicao-e-parecidos-008-161-168.md) |
| D09-009 | P02 | Pronta | `GenerationComposites`, `CompositePanel.tsx`, `CandidateIdentityConditioning` | `GenerationCompositeTests.ExactOriginsHoldWhileWeightedOriginsFollowTheTypedWeights` | Potencial, nível, estoque, perícias, maestrias, talentos, equipamento e, no lote composto, origem. Classe decorre da origem. Reavaliada em 26/12. [Detalhes](mega3-lote-composto-010-011-146.md) |
| D09-010 | P02 | Pronta | `GenerationComposites`, `CompositePanel.tsx` | `GenerationCompositeTests.ExactCountsAlwaysHoldWhileWeightsOnlyInfluenceTheDraw` | Recorte simples: contagem por nível, Potencial ou origem, uma divisão por grupo. Percentual é recusado; cota conjunta em vários eixos segue só no núcleo. [Detalhes](mega3-lote-composto-010-011-146.md) |
| D09-011 | P02 | Pronta | `GenerationComposites` | `GenerationCompositeTests.OrderAdditionsRemovalsAndFailuresOfOtherGroupsNeverMoveAGroup` | Cada parte é confirmada separadamente |
| D09-012 | P02 | Pronta | `CandidateIdentityRules` | `CandidateIdentityTests.HumanSupernaturalRequiresLegitimateRelicOrVerifiedLoss` |  |
| D09-013 | P02 | Pronta | `GenerationQuickPreview` | `GenerationQuickPreviewTests.RacialPresetsReplayAndRespectConventionalCaps` | N7–10 ordinários continuam fechados |
| D09-014 | P02 | Pronta | `GenerationQuickPreview` | `GenerationLevelDrawTests.EachCandidateIsExactlyTheOneOfTheFixedLevelItDrew` | De N1 ao teto da origem, com pesos do mestre. Acima do teto o nível depende de plano individual e não é sorteado: comportamento desejado, confirmado pelo CEO em 27/12/2026. [Detalhes](mega3-nivel-sorteado-014.md) |
| D09-015 | P02 | Pronta | `CandidateIdentityRules` | `CandidateIdentityTests.HybridStagesAndAcceptanceChoicesRequireLegitimateEvidence` |  |
| D09-016 | P02 | Pronta | `generationReview.ts`, `GenerationQuickDrafts` | `GenerationDraftPersistenceTests.QuickDraftRebuildsOnServerPersistsReviewAndProtectsCampaign` |  |
| D09-017 | P02 | Pronta | `CandidateIdentityRules` | `CandidateIdentityTests.ExceptionalStatesAreUnavailableToOrdinarySelectionEvenWithEvidence` |  |
| D09-018 | P03 | Pronta | `QuickGeneticsRules` | `GenerationQuickPreviewTests.GeneticsAreIndependentOfStageSeedsAndEachOther` |  |
| D09-019 | P03 | Pronta | `CandidateAttributeGeneration` | `CandidateAttributeGenerationTests.LowerNaturalFundsAnotherAttributeAndBothLocksAreMet` |  |
| D09-020 | P03 | Pronta | `CandidateOptimization` | `GenerationOptimizationTests.AHigherNaturalMovesTheInvestmentElsewhere` | O natural entra no orçamento e no valor medido, e a mesma receita investe em outro lugar quando ele é maior |
| D09-021 | P03 | Pronta | `QuickGeneticsRules` | `GenerationQuickPreviewTests.GeneticChoicesAndIntegerStockUseIndividualBudgetsAndReplay` |  |
| D09-022 | P03 | Pronta | `GenerationNumericDistribution`, `StockFields.tsx` | `GenerationStockPresetTests.NormalLognormalAndMixtureDrawTheShapeTheyDescribe` | Fixo, discreto, uniforme, triangular, normal, lognormal e mistura no estoque. [Detalhes](mega3-curvas-estoque-022.md) |
| D09-023 | P03 | Pronta | `GenerationDistribution` | `GenerationDistributionTests.ObservedFrequenciesMatchExactWeights` |  |
| D09-024 | P03 | Pronta | `QuickGeneticsRules`, `TriangularDistribution` | `GenerationStockPresetTests.EveryApprovedRangeStaysInsideAndFollowsTheTriangle` | Seis faixas aprovadas e editáveis, com sorteio triangular. Números experimentais; calibração por jogo é futura |
| D09-025 | P03 | Pronta | `CandidateResourceInitialization` | `CandidateResourceInitializationTests.NewCandidateStartsWithFullHpAndAccessibleEnergyOnly` |  |
| D09-026 | P03 | Pronta | `QuickGeneticsRules` | `GenerationQuickPreviewTests.InvalidGeneticInputsFailClosedAndDoNotLeakToPlayers` |  |
| D09-027 | P03 | Pronta | `CandidateAttributeGeneration`, `GenerationQuickNaturalGrant`, `GenerationInitialNaturals` | `GenerationQuickNaturalGrantTests.GrantSurvivesDraftAndConfirmationWithItsSourceAndWithoutExtraAccess`, `GenerationInitialNaturalOriginTests.OnlyTheGameMasterReadsItAndLaterChangesOrCorrectionsNeverRewriteIt`, `GenerationQuickNaturalGrantTests.GrantAndExceptionalConditionEachKeepOnlyWhatIsTheirs` | Concessão individual com fonte, também junto de Relíquia, Profano, Avatar, Primeiro Eco e Imortalidade. [Detalhes](mega3-natural-extraordinario-027.md) |
| D09-028 | P04 | Pronta | `CandidateAttributeGeneration`, `archetypes.ts` | `generation-real.spec.ts`, "quinze arquétipos e uma mistura" | Só preenche preferências; não concede nem garante |
| D09-029 | P04 | Pronta | `archetypes.ts`, `GenerationQuickMasteryLimit` | `archetypes.test.mjs`, "os quinze presets são os da tabela aprovada" | Quinze presets aprovados e o formulário como personalizado. Pesos experimentais |
| D09-030 | P04 | Pronta | `archetypes.ts` | `archetypes.test.mjs`, "a mistura soma preferências em um orçamento só" | Até três, com peso |
| D09-031 | P04 | Pronta | `CandidateOptimization`, `weaponAnchor`, `setAnchor`, `capabilityAnchors` | `GenerationOptimizationTests.TheAnchorDefinesWhichAttackIsMeasured`, `optimization.test.mjs` | Âncora por atributo, maestria, arma, conjunto guardado, capacidade racial, Vox ou técnica registrada. Preenche o atributo e a maestria do ataque medido; não ensina a capacidade nem simula o efeito dela. [Detalhes](mega3-travas-e-arma-162-031-032-064.md) |
| D09-032 | P04 | Pronta | `CandidateOptimization`, `AssistedCandidateEquipment`, `weaponAnchor` | `CandidateBuildPreviewTests.ExclusionAndNarrativeCoverageAreInformativeWhileUnsupportedRequiredUseBlocks`, `GenerationSheetExplanationTests.ALockedPieceSurvivesAnotherSeedAndIsTheMastersChoice` | A arma escolhida orienta a ficha, e a ficha pesa armas, armaduras e escudos. [Detalhes](mega3-travas-e-arma-162-031-032-064.md) |
| D09-033 | P04 | Pronta | `CandidateOptimization`, `CandidateAttributeGeneration`, `ReviewedStarterTalents.SuggestPairs` | `GenerationOptimizationTests.CoherenceKeepsTheDivisionTheRecipeDrew`, `StarterTalentPreferencesTests.SynergyPushesApartReviewedTalentsThatShareTheSameGain` | Coerência, especialização, variabilidade, focos, esforço e sinergia separados. [Detalhes](mega3-escolha-inteligente.md) |
| D09-034 | P04 | Pronta | `CandidateOptimization`, `CandidateUtility` | `GenerationOptimizationTests.EveryPointIsSpentOnceAndTheSameSeedGivesTheSamePeople` | Softmax entre trocas legais que melhoram. [Detalhes](mega3-escolha-inteligente.md) |
| D09-035 | P04 | Pronta | `GenerationArchetypes`, `OwnArchetypePanel.tsx` | `GenerationArchetypesTests.AnOwnArchetypeKeepsItsVersionsPrivatelyAndNeverTouchesTheCampaign`, `generation-real.spec.ts` "arquétipo próprio" | [Detalhes](mega3-arquetipos-proprios-e-kit-035-158.md) |
| D09-036 | P04 | Pronta | `GenerationQuickPreview` | `GenerationQuickPreviewTests.QuickPreviewSpendsThreeBudgetsAndDoesNotMutateCampaign` |  |
| D09-037 | P04 | Pronta | `CandidateTalentGeneration`, `GenerationStarterConfirmation` | `GenerationIntegratedScaleTests.FullSyntheticBuildsAtFourVolumesPreserveBudgetsReplayAndCampaign` | Os quatro orçamentos fecham de verdade. Conferido em 27/12 com o catálogo dos 195 talentos importado e autorizado: 10 fichas por caso em humano e híbrido (N1 e N4) e em demônio e deusa puros (N1, N4, N5 e N6). Nível fora do aceito é recusado. A variedade de talentos é da 231. Revista em 27/12, no 0100. |
| D09-038 | P05 | Pronta | `CandidateAttributeGeneration` | `CandidateAttributeGenerationTests.SpendsEveryAttributeBudgetAtPotentialOne` |  |
| D09-039 | P05 | Pronta | `CandidateAttributeGeneration` | `GenerationQuickPreviewTests.SpecializationUsesExplicitDisjointPairsAndPreservesBudgets` |  |
| D09-040 | P05 | Pronta | `CandidateAttributeGeneration` | `CandidateAttributeGenerationTests.ApprovedSpecializationReferenceActsOnPreferencesOnly` |  |
| D09-041 | P05 | Pronta | `CandidateAttributeGeneration`, `GenerationQuickPreview` | `GenerationQuickPreviewTests.AttributeWeightsAreFreePerAttributeAndNeverMixWithSpecialization` | Peso livre por atributo, sem número fixo de prioritários; alternativa à especialização, não soma a ela |
| D09-042 | P05 | Pronta | `CandidateOptimization` | `GenerationOptimizationTests.MoreQualityNeverMeansLessUtilityAndTheReportedNumbersProveTheGain`, `ManualCandidateEquipmentTests.ArmorAndShieldAreWeighedByWhatTheySaveInThisBodyAndOnlyWithTypedNumbers` | Modificador real por faixa, dano, defesa, HP, Energy, movimento, talentos e peças; requisito de talento e de peça é conferido antes de pesar. [Detalhes](mega3-escolha-inteligente.md) |
| D09-043 | P05 | Pronta | `CandidateOptimization` | `GenerationOptimizationTests.MoreQualityNeverMeansLessUtilityAndTheReportedNumbersProveTheGain` | A busca testa o que falta para cada próximo modificador, conforme a qualidade |
| D09-044 | P05 | Pronta | `CandidateOptimization` | `GenerationOptimizationTests.AHigherNaturalMovesTheInvestmentElsewhere` | O natural concedido entra inteiro no retorno marginal |
| D09-045 | P05 | Pronta | `CandidateAttributeGeneration`, `CandidateOptimization` | `GenerationOptimizationTests.EveryPointIsSpentOnceAndTheSameSeedGivesTheSamePeople` | Distribuição exata e refinamento limitado na prévia |
| D09-046 | P05 | Pronta | `CandidateAttributeGeneration` | `CandidateAttributeGenerationTests.RequestedVariationWorksWithImplicitBalancedPreferencesUnlessProfileIsRigid` |  |
| D09-047 | P05 | Pronta | `CandidateAttributeGeneration`, `GenerationQuickPreview` | `GenerationQuickPreviewTests.LimitsBoundEveryCandidateSpendTheWholeBudgetAndKeepTheOldShape` | Opcionais e recolhidos na tela; valem para a população inteira |
| D09-048 | P05 | Pronta | `ExtremeSpecialization`, `GenerationQuickPreview` | `GenerationExtremeSpecializationTests.TheFavoredAttributeReceivesNinetyToNinetyEightPercentAndTheBudgetIsKept`, `EqualWeightsPreferBalanceWithoutBlockingAnAuthorizedEvent` | Só com autorização na receita; não se combina com Relíquia, Profano, Avatar, Primeiro Eco nem Imortalidade (desejado, confirmado pelo CEO em 27/12/2026); pesos iguais do Generalista não impedem; 0,5% por candidato é experimental. Ver [mega3-especializacao-extrema-048.md](mega3-especializacao-extrema-048.md) |
| D09-049 | P06 | Pronta | `GenerationQuickPreview`, `groupsAndTraining.ts` | `GenerationGroupsAndTrainingTests.ASkillGroupIsTheSameAsWeighingEachSkillAndLeavesNoMarkOnTheSheet` | O mestre monta e nomeia; não há grupo pronto, porque nenhuma fonte os define. [Detalhes](mega3-grupos-e-treino-049-068.md) |
| D09-050 | P06 | Pronta | `CandidateSkillGeneration` | `CandidateSkillGenerationTests.BalancedBuysSpendExactlyTheBudgetUsingRealSkills` |  |
| D09-051 | P06 | Pronta | `CandidateOptimization` | `GenerationOptimizationTests.FocusDecidesWhereThePointsGo` | Instinto, Reflexos e Manipulação contam em defesa, iniciativa e Energy; as outras contam no teste oposto, que é onde o motor as usa |
| D09-052 | P06 | Pronta | `CandidateSkillGeneration` | `CandidateSkillGenerationTests.BoundExternalBonusIsIndependentOfThePurchaseBudget` |  |
| D09-053 | P06 | Pronta | `CandidateSkillGeneration` | `CandidateSkillGenerationTests.LegalExtremeAllowsInstinctTenAndReflexesEightAndAllOtherSkillsZero` |  |
| D09-054 | P06 | Pronta | `CandidateOptimization`, `GenerationQuickVariability`, `GenerationQuickPreview` | `GenerationOptimizationTests.CoherenceKeepsTheDivisionTheRecipeDrew`, `GenerationVariabilityTests.BlankInheritsTheGeneralAndExplicitZeroIsZero` | Coerência, qualidade, variabilidade própria, prioridade e grupos agem em perícias; o nível de especialização de 25 a 100% continua sendo só de atributos |
| D09-055 | P06 | Pronta | `CandidateSkillGeneration`, `GenerationQuickPreview` | `GenerationQuickPreviewTests.SkillWeightGuidesTheDrawWithoutGuaranteeingRanksOrBreakingLimits` | Peso, valor exato, mínimo, máximo e exclusão, todos opcionais |
| D09-056 | P06 | Pronta | `CandidateSkillGeneration`, `CandidateOptimization` | `GenerationOptimizationTests.EveryPointIsSpentOnceAndTheSameSeedGivesTheSamePeople` | Compra incremental e refinamento conjunto com atributos e maestrias |
| D09-057 | P06 | Pronta | `CandidateSkillGeneration` | `CandidateSkillGenerationTests.LegalExtremeAllowsInstinctTenAndReflexesEightAndAllOtherSkillsZero` |  |
| D09-058 | P06 | Pronta | `SecondaryTraining`, `CandidateSkillGeneration` | `SecondaryTrainingTests.TheDrawnCompetenceIsOutsideTheFocusAndSpendsTheSameBudget` | Chance e quantidade digitadas; sem limiar de Inteligência, como a decisão pede. [Detalhes](mega3-competencia-secundaria-058-065.md) |
| D09-059 | P07 | Pronta | `CandidateMasteryGeneration` | `CandidateMasteryGenerationTests.BuysRankPackagesAtUnitCostAndKeepsArchivedXp` | C2 mantém o XP antigo arquivado em vez de zerar |
| D09-060 | P07 | Pronta | `CandidateMasteryGeneration` | `GenerationQuickPreviewTests.ConventionalMasteriesExcludeVoxAndCustomFamilies` |  |
| D09-061 | P07 | Pronta | `CandidateMasteryGeneration`, `GenerationQuickPreview` | `CandidateMasteryGenerationTests.CanBuyASingleRankAndEarmarkRemainingPointsForAnotherGroup`, `GenerationGroupsAndTrainingTests.VoxIsPaidFromTheSameBudgetAndOnlyWhenAskedAndEligible`, `GenerationMasteryBudgetTests.ALevelThatCannotPayVoxIsExcludedAndTheOthersKeepTheirOdds` | Vox, única sobrenatural do catálogo base, só com pedido e acesso racial. [Detalhes](mega3-resumo-da-ficha-e-vox-190-061.md) |
| D09-062 | P07 | Pronta | `MasteryBenefitUtility`, `CandidateOptimization` | `MasteryAndVoxFunctionTests` | A escolha dos postos pesa os benefícios de Expert e Mestre que já agem no combate. Acerto e crítico pela conta do motor; o resto, aproximação declarada. Encerramento de 27/12. |
| D09-063 | P07 | Pronta | `CandidateOptimization` | `GenerationOptimizationTests.TheSearchReachesTheBestRankPackageAmongAllOfThem` | O valor é o da ficha com o pacote inteiro, não o do próximo posto. [Detalhes](mega3-escolha-inteligente.md) |
| D09-064 | P07 | Pronta | `AssistedCandidateEquipment`, `CandidateOptimization`, `weaponAnchor` | `CandidateEquipmentGenerationTests.MasteryAndAttributesAreCheckedAgainstTheActualStartingBuild` | Arma, atributo e maestria puxam para o mesmo lado; maestria sem arma carregada continua legítima. [Detalhes](mega3-travas-e-arma-162-031-032-064.md) |
| D09-065 | P07 | Pronta | `SecondaryTraining`, `CandidateMasteryGeneration` | `SecondaryTrainingTests.TheDrawnCompetenceIsOutsideTheFocusAndSpendsTheSameBudget`, `GenerationMasteryBudgetTests.TrainingInOneFamilyNeverPaysForAnother` | Só maestrias convencionais que o candidato pode ter. [Detalhes](mega3-competencia-secundaria-058-065.md) |
| D09-066 | P07 | Pronta | `CandidateMasteryGeneration` | `CandidateMasteryGenerationTests.ApprovedTrainingIsIndependentOfPurchasesAndHasCanonicalReplay` |  |
| D09-067 | P07 | Núcleo | `ResurgencePeakPreview` | `ResurgencePeakGenerationTests.PreviewPreservesOriginalAcquisitionsNaturalsAndHistoryAsIndependentSnapshot` | Ápice não é acessível |
| D09-068 | P07 | Pronta | `CandidateMasteryGeneration`, `GenerationQuickPreview`, `groupsAndTraining.ts` | `GenerationGroupsAndTrainingTests.PriorTrainingComesFromTheRecipeAndNeverFromTheBudget`, `GenerationGroupsAndTrainingTests.PriorTrainingReachesTheConfirmedSheetApartFromPurchases`, `GenerationMasteryBudgetTests.TrainingInOneFamilyNeverPaysForAnother` | Zero por padrão; o mestre digita a chance de cada posto, só em famílias convencionais. [Detalhes](mega3-grupos-e-treino-049-068.md) |
| D09-069 | P07 | Pronta | `SheetRules` | `MasteryArchiveTests.NoCommandAwardsProgressBeforeTheCombatIntegration` | Regra nova do progresso fica em D, E e F |
| D09-070 | P08 | Pronta | `CandidateTalentEligibility` | `CandidateTalentEligibilityTests.EveryGateSeparatelyBlocksAutomaticSelection` |  |
| D09-071 | P08 | Pronta | `CandidateTalentGeneration` | `CandidateTalentGenerationTests.SharedTransitivePrerequisiteIsPurchasedOnceAndExactBudgetIsFilled` |  |
| D09-072 | P08 | Pronta | `StarterTalentPreferences.Draw`, `TalentPreferencePanel.tsx` | `StarterTalentPreferencesTests.DepthWeighsTalentsThatContinueOthersAndBreadthTheLooseOnes` | Peso de -100 a 100 na ficha integral, sem cota; vale para os talentos que o gerador distribui. [Detalhes](mega3-preferencia-de-talento-078.md) |
| D09-073 | P08 | Pronta | `CatalogTalentChoice`, `CatalogTalentUtility` | `WholeCatalogGenerationTests`, `CatalogInventoryTests` | Todos os elegíveis do catálogo são avaliados na ficha do candidato. O que depende da cena é avaliado pelo contexto, nunca zero por falta de número. Encerramento de 27/12. |
| D09-074 | P08 | Pronta | `CandidateOptimization.TalentGains`, `CandidateOptimization.TalentPairGains` | `GenerationOptimizationTests.TalentPairsAreWorthWhatTheyAddBeyondEachOneAlone`, `StarterTalentPreferencesTests.PairsWeighWholePackagesAndTheChanceStaysExact` | O mesmo talento vale mais ou menos conforme a ficha e conforme o outro talento. [Detalhes](mega3-escolha-inteligente.md) |
| D09-075 | P08 | Pronta | `CandidateTalentEligibility` | `CandidateTalentEligibilityTests.TrueConflictBlocksATransitivePackageButDisfavorDoesNot` |  |
| D09-076 | P08 | Pronta | `CandidateTalentGeneration` | `CandidateTalentGenerationTests.ApprovedPotentialModificationRepairsTheExactBudgetWithNoGeneticReroll` |  |
| D09-077 | P08 | Pronta | `CandidateTalentGeneration`, `ReviewedStarterTalents` | `CandidateTalentGenerationTests.BacktrackingEscapesPreferredDeadEndAndSearchLimitStaysInconclusive`, `StarterTalentPreferencesTests.PairsWeighWholePackagesAndTheChanceStaysExact` | Combo legal pode sair por sorte; a sinergia só pesa quando o mestre pede. Reavaliada em 26/12 |
| D09-078 | P08 | Pronta | `StarterTalentPreferences` | `StarterTalentPreferencesTests.ChancesAndDrawsMatchEveryLegalPackageCountedByHand` | Cinco modos, por talento, para todos os do catálogo que o gerador oferece, com "Todos de {categoria}"; guardada em conjunto e citada pelo template |
| D09-079 | P08 | Pronta | `CandidateTalentGeneration` | `CandidateTalentGenerationTests.ProvesInsufficiencyAndRejectsRequiredExcludedDependency` |  |
| D09-080 | P08 | Núcleo | `ResurgencePeakPreview` | `ResurgencePeakGenerationTests.PreviewPreservesOriginalAcquisitionsNaturalsAndHistoryAsIndependentSnapshot` | Ápice não é acessível |
| D09-081 | P08 | Pronta | `CatalogTalentChoice` | `WholeCatalogGenerationTests` | Em 100%, talento sem uso na ficha só entra se o mestre obrigar, se for pré-requisito ou se não houver pacote legal melhor. Busca local, sem prova de ótimo. Encerramento de 27/12. |
| D09-082 | P09 | Pronta | `AssistedCandidateEquipment` | `ManualCandidateEquipmentTests.ChancesDoNotDependOnLevelOrPotentialOnlyOnTheTypedWeightsAndTheRelevantMastery` | Sem dependência direta de nível, Potencial, NA ou riqueza; a chance varia por candidato com a maestria e a carga dele |
| D09-083 | P09 | Pronta | `AssistedCandidateEquipment` | `ManualCandidateEquipmentTests.TypedRarityWeightsReplaceTheDefaultReductionAndTheReportedChancesMatchTheDraw` | Pesos só os digitados; nenhum preset |
| D09-084 | P09 | Pronta | `CandidateEquipmentGeneration`, `AssistedCandidateEquipment.Advise` | `ManualCandidateEquipmentTests.TheSmartChoiceMovesWeightBetweenWeaponsAndLeavesTheEmptyHandAlone`, `ManualCandidateEquipmentTests.ArmorAndShieldAreWeighedByWhatTheySaveInThisBodyAndOnlyWithTypedNumbers` | Arma, armadura e escudo pesam pelo efeito nas mãos e no corpo de cada ficha, com atributos, perícias, maestrias e talentos dela; cada peça é comparada com as da mesma posição e raridade. [Detalhes](mega3-escolha-inteligente.md) |
| D09-085 | P09 | Pronta | `CandidateMechanicalEvaluation`, `AssistedCandidateEquipment.Advise` | `ManualCandidateEquipmentTests.ArmorAndShieldAreWeighedByWhatTheySaveInThisBodyAndOnlyWithTypedNumbers` | A mesma dupla de armaduras tem vencedora diferente conforme o corpo. Depende dos números do perfil, digitados pelo mestre na peça. [Detalhes](mega3-escolha-inteligente.md) |
| D09-086 | P09 | Pronta | `GenerationEquipmentSets` | `GenerationEquipmentSetTests.ASetKeepsEveryRevisionAndNeverTouchesTheCampaign` | A ficha não registra de qual conjunto veio |
| D09-087 | P09 | Pronta | `CandidateEquipmentGeneration` | `CandidateEquipmentGenerationTests.UnarmedEmptyLoadoutIsValidButNeverSatisfiesAPrimaryWeaponRequirement` |  |
| D09-088 | P09 | Pronta | `ManualCandidateEquipment` | `ManualCandidateEquipmentTests.DistinguishesComfortableFromImpossibleLoadAndKeepsModelFingerprint` |  |
| D09-089 | P09 | Pronta | `CandidateEquipmentGeneration` | `CandidateEquipmentGenerationTests.AmmunitionAndConsumablesAreBoundToCatalogPinsAndCanStack` |  |
| D09-090 | P09 | Pronta | `StarterPurchases`, `PurchasePanel.tsx` | `CandidateCyberneticsTests.Compra_tira_do_estoque_mais_barato_paga_com_o_dinheiro_inicial_e_entrega_a_peca_no_lugar`, `CandidateCyberneticsTests.Compra_impossivel_diz_o_motivo`, `CandidateEquipmentGenerationTests.UnknownPriceIsRetainedAndCannotSatisfyAnEconomicBudget` | A receita aceita dinheiro inicial e mercados: a compra sai do estoque, paga com a carteira, e é recusada com motivo se faltar dinheiro ou peça. Sem o pedido, nada é comprado. Preço desconhecido não vira zero. Revista em 27/12, no 0100. |
| D09-091 | P09 | Pronta | `ManualCandidateEquipment`, `CandidateEquipmentGeneration` | `ManualCandidateEquipmentTests.CopiesInTheBackpackAreIndependentPieces` | Integridade digitada por linha, e cada linha da mochila é uma peça própria. [Detalhes](mega3-integridade-inicial-091.md) |
| D09-092 | P09 | Pronta | `InitialCandidateRelic`, `CandidateEquipmentGeneration` | `CandidateEquipmentGenerationTests.ExclusiveOfferCannotBeDuplicatedAndRelicNeverEntersOrdinaryLoadout` |  |
| D09-093 | P09 | Núcleo | `ResurgencePeakPreview` | `ResurgencePeakGenerationTests.PreviewPreservesOriginalAcquisitionsNaturalsAndHistoryAsIndependentSnapshot` | Ápice não é acessível |
| D09-094 | P09 | Pronta | `AssistedCandidateEquipment` | `LegendaryEquipmentTests.TheChanceIsPerCandidateAndMorePositionsDoNotRaiseIt` | Só entre as peças indicadas pelo mestre; 0,2% por NPC é experimental. Ver [mega3-raros-094-123.md](mega3-raros-094-123.md) |
| D09-095 | P09 | Pronta | `ManualCandidateEquipment.AddOccasional` | `ManualCandidateEquipmentTests.OccasionalPiecesComeByChanceAndNeverHurtTheLoad` | Chance por peça da mochila, só se a carga continuar confortável. [Detalhes](mega3-ocasionais-095-108.md) |
| D09-096 | P09 | Pronta | `CandidateEquipmentGeneration` | `CandidateEquipmentGenerationTests.UnarmedEmptyLoadoutIsValidButNeverSatisfiesAPrimaryWeaponRequirement` |  |
| D09-097 | P10 | Pronta | `CandidateCapabilityGeneration` | `CandidateCapabilityGenerationTests.KnownVoxCanRemainInKnowledgeWhenSpeechOrRecitationIsUnavailable` |  |
| D09-098 | P10 | Pronta | `CandidateCapabilityGeneration` | `CandidateCapabilityGenerationTests.AssimilationPreservesNativeAccessAndNoAutomaticActivation` |  |
| D09-099 | P10 | Pronta | `RacialSpecialization`, `RacialCapabilityPackage` | `WholeCatalogGenerationTests`, `RacialCapabilityPackageTests`, `whole-catalog.spec.ts` | O papel do arquétipo direciona capacidades, postos e talentos raciais, sem orçamento novo; Voo conta no combatente móvel. O mestre prepara as capacidades conhecidas para o combate com um comando. Pesos iniciais. Encerramento de 27/12. |
| D09-100 | P10 | Pronta | `RacialSpecialization` | `WholeCatalogGenerationTests` | A construção pesa a duração da Ascensão por estágio; nada é ativado. Uso em combate pelo bot segue na F10. Encerramento de 27/12. |
| D09-101 | P10 | Pronta | `VoxFunctionRules`, `ManualCandidateVox` | `MasteryAndVoxFunctionTests`, `CatalogInventoryTests` | Escolha por função, papel, perícias, INT, pagamento e repertório, no catálogo inteiro. Encerramento de 27/12. |
| D09-102 | P10 | Pronta | `ManualCandidateVox` | `ManualCandidateVoxTests.InvalidAccessIntelligenceDuplicatesAndExcessSlotsAreRejected` |  |
| D09-103 | P10 | Pronta | `ManualCandidateVox` | `ManualCandidateVoxTests.AssistedLearningCapsSlotsAndAllowsExplicitEmptyKnowledge` |  |
| D09-104 | P10 | Pronta | `InitialNarrativeInnate` | `InitialNarrativeInnateTests.RegistrationCreatesIndependentPrivateOwnershipWithoutManifestations` |  |
| D09-105 | P10 | Pronta | `TechniqueReading`, `AssetPanel.tsx` | `TechniqueReadingTests.TheReadingIsKeptApartFromTheTechniqueAndEverythingTheEngineReads`, `l08.spec.ts` "D09-105" | [Detalhes](mega3-tecnica-particular-105.md) |
| D09-106 | P10 | Pronta | `CandidateCapabilityGeneration` | `CandidateCapabilityGenerationTests.GradeZeroStaleRevisionAndManualOnlyAreNeverAutomaticallySelected` |  |
| D09-107 | P10 | Pronta | `ManualCandidateVox` | `ManualCandidateVoxTests.MissingAdapterOrResourcesIsUnknownNotZeroOrImpossible` |  |
| D09-108 | P10 | Pronta | `ManualCandidateVox.Occurs` | `GenerationDraftPersistenceTests.ConfirmWithExplicitVoxKnowledgePreservesBudgetsAndPrivacy` | Chance por NPC de saber os Vox indicados, com a mesma conferência de acesso. [Detalhes](mega3-ocasionais-095-108.md) |
| D09-109 | P10 | Pronta | `CandidateCapabilityGeneration` | `CandidateCapabilityGenerationTests.IntelligenceAndSlotsAreEnforcedSeparatelyAndUnusedSlotsAreAllowed` |  |
| D09-110 | P10 | Pronta | `InitialNarrativeInnate` | `CandidateIdentityTests.PureOriginIsSupernaturalWithoutInventingAMechanicalTechnique` |  |
| D09-111 | P10 | Fora |  |  | Extensão futura, por decisão |
| D09-112 | P11 | Pronta | `CandidateResourceInitialization` | `CandidateResourceInitializationTests.UnknownLegacyResourcesAndUnavailableEnergyAreNotInterpretedAsZero` |  |
| D09-113 | P11 | Pronta | `CandidateOptimization` | `GenerationOptimizationTests.FocusDecidesWhereThePointsGo` | Reserva e Vazão reais orientam a troca de pontos quando o foco em Energy pesa. [Detalhes](mega3-escolha-inteligente.md) |
| D09-114 | P11 | Pronta | `RacialSpecialization`, `RacialPaymentCheck`, `ManualCandidateVox` | `WholeCatalogGenerationTests.CentralAbilitiesArePaidByTheEngineAndNotByAGuess`, `ManualCandidateVoxTests.InitialPaymentUsesActualControlAndDoesNotSpendOrBindPolicies` | Capacidade racial central é escolhida pelo papel e conferida pelo pagamento do motor: possível, impossível ou ainda não verificável, na tela. Encerramento de 27/12. |
| D09-115 | P11 | Pronta | `CandidateResourceInitialization` | `CandidateResourceInitializationTests.NewCandidateStartsWithFullHpAndAccessibleEnergyOnly` |  |
| D09-116 | P11 | Pronta | `CandidateResourceInitialization`, `GenerationQuickInitialState` | `GenerationDraftPersistenceTests.InitialDeficitsSurviveTheDraftAndConfirmationWithoutInventingAnEvent` | Oito presets aprovados, porcentagem ou déficit digitados. Números experimentais |
| D09-117 | P11 | Pronta | `CandidateResourceInitialization`, `GenerationStarterConfirmation`, `GenerationInitialDeficits`, `GenerationInitialInjuries` | `GenerationInitialInjuryTests.TheDeclaredInjuryReachesTheSheetWithoutTakingHpOrInventingAnything`, `GenerationDraftPersistenceTests.InitialDeficitsSurviveTheDraftAndConfirmationWithoutInventingAnEvent`, `GenerationInitialDeficitOriginTests.OnlyTheGameMasterReadsItAndItOutlivesTheRecentHistoryWithoutTouchingTheSheet` | Déficit, lesão digitada e lesão antiga sorteada guardam a fonte; HP reduzido não vira lesão. Recuperação segue o combate |
| D09-118 | P11 | Núcleo | `CandidateResourceInitialization` | `CandidateResourceInitializationTests.ConditionsCountersAndPassivePreferencesAreVerifiedAndRemainInactive` | Uso é da F10 |
| D09-119 | P11 | Pronta | `CandidateCapabilityGeneration` | `CandidateCapabilityGenerationTests.AssimilationPreservesNativeAccessAndNoAutomaticActivation` |  |
| D09-120 | P11 | Pronta | `GenerationStarterConfirmation`, `CandidateResourceInitialization` | `CandidateResourceInitializationTests.ConditionsCountersAndPassivePreferencesAreVerifiedAndRemainInactive`, `GenerationSheetExplanationTests.TheSummaryIsTheSheetThatEntersTheCampaignWithFreshCounters` | Conferido na confirmação real: usos cheios, nenhum contador inventado |
| D09-121 | P11 | Pronta | `GenerationPlacement` | `GenerationPlacementTests.PlacementPreservesEncounterHistoryResourcesAndDynamicMap` |  |
| D09-122 | P11 | Núcleo | `CandidateResourceInitialization` | `CandidateResourceInitializationTests.ConditionsCountersAndPassivePreferencesAreVerifiedAndRemainInactive` | Preferência passiva é usada em combate; sem mecânica de geração que a leia antes da F10 |
| D09-123 | P11 | Pronta | `PriorInjury` | `PriorInjuryTests.TheDrawnInjuryIsDescriptionInTheSheetAndKeepsItsSource` | Dez condições com os pesos aprovados em 26/12, 0,5% por NPC; o corpo é que decide a compatibilidade. Ver [mega3-raros-094-123.md](mega3-raros-094-123.md) |
| D09-124 | P11 | Pronta | `CandidateResourceInitialization` | `CandidateResourceInitializationTests.LegitimateAssimilationStaysPermanentWithoutCreatingAscensionOrEffects` |  |
| D09-125 | P12 | Pronta | `CandidateTalentEligibility`, `CandidateIdentityRules` | `CandidateIdentityTests.IdentityConditioningNeverRepairsAnInvalidLockAndPropagatesTheLimit` |  |
| D09-126 | P12 | Pronta | `SheetPowerReading`, `ScenarioReading` | `SheetPowerReadingTests.EachSourceShowsItsShareAndTheSharesAddUpToTheIndex` | Sete medidas separadas da ficha inteira, com a parte dos talentos; nenhuma pontuação única de talento. [Detalhes](mega3-indice-de-poder-169-170.md) |
| D09-127 | P12 | Pronta | `CandidateUtility`, `CandidateOptimization`, `OptimizationFields.tsx` | `GenerationOptimizationTests.TheAnchorDefinesWhichAttackIsMeasured`, `archetypes.test.mjs` | Focos, qualidade, coerência e variabilidade digitados pelo mestre ou vindos de um arquétipo orientam a escolha inteligente. [Detalhes](mega3-escolha-inteligente.md) |
| D09-128 | P12 | Pronta | `ScenarioReading`, `CandidateMechanicalEvaluation` | `ScenarioReadingTests.HitAndDamageMatchEveryFaceAndEveryDiceSumCountedByHand` | Acerto, crítico e dano médio pelas regras do motor, sem rolar. Armas equipadas, armadura e escudo com os números do perfil; Vox e técnica aparecem como sem conta |
| D09-129 | P12 | Pronta | `ScenarioReading`, `CandidateOptimization` | `GenerationPowerReadingTests.TheReferenceOpponentIsAnEvenlySpentSheetAndNothingElse` | Cenário digitado ou a partir de um oponente de referência por nível e Potencial, sem simulação. Calibrar com partidas é da F11. [Detalhes](mega3-indice-de-poder-169-170.md) |
| D09-130 | P12 | Pronta | `ScenarioReading`, `ScenarioPanel.tsx` | `ScenarioReadingTests.SeveralTurnsMatchEverySequenceCountedByHand`, `ScenarioReadingTests.EnergyByTurnIsPaidByTheRealEngineWithLimitControlAndOverload` | De 1 a 20 turnos do mesmo golpe ou capacidade. Alternar capacidades é tática, da F10. [Detalhes](mega3-contas-de-combate-128.md) |
| D09-131 | P12 | Pronta | `CandidateUtility`, `CandidateOptimization` | `CandidateUtilityTests.CounterfactualShowsIndirectDamageGainWithoutCountingPrecisionTwice` | Cada troca é comparada refazendo a ficha inteira |
| D09-132 | P12 | Parcial | `CandidateUtility`, `CandidateOptimization` | `CandidateUtilityTests.UnknownMetricLowersCoverageWhereasMeasuredZeroIsARealValue` | Medidas normalizadas pelo espelho e em uso; calibração é da F11 |
| D09-133 | P12 | Pronta | `CandidateOptimization` | `GenerationOptimizationTests.CarefulSearchIsEffortAndNeverEndsWorse` | Retorno marginal e pares entre categorias em atributos, perícias e maestrias; talentos, pares, armas, armaduras e escudos pesam depois, pelo ganho em cada ficha |
| D09-134 | P12 | Pronta | `CandidateOptimization`, `CandidateTalentGeneration` | `GenerationOptimizationTests.CarefulSearchIsEffortAndNeverEndsWorse` | Proporcional, probabilístico, pacotes, busca de pacotes de talento com retorno e busca local. Reavaliada em 26/12 |
| D09-135 | P12 | Pronta | `CandidateOptimization`, `OptimizationFields.tsx` | `GenerationOptimizationTests.EveryPointIsSpentOnceAndTheSameSeedGivesTheSamePeople` | Perfil Otimizado na tela, sem bônus e sem promessa de ótimo: soma busca, pares de talentos e equipamento, e o sorteio continua tendo voz |
| D09-136 | P12 | Pronta | `GenerationRandom`, `GenerationSeed` | `GenerationRandomTests.EachAddressAndVersionFieldChangesTheStream` |  |
| D09-137 | P12 | Pronta | `GenerationQuickExplanation`, `candidateFacts.ts`, `GenerationSheetExplanation`, `sheetFacts.ts` | `GenerationQuickExplanationTests.WhatIsCalledDefinedNeverVariesAndWhatIsCalledDrawnReallyDoes`, `GenerationSheetExplanationTests.TalentChancesAreThoseOfTheDrawThatMadeTheSheet`, `GenerationSheetExplanationTests.EachVoxSaysWhetherTheMasterChoseItOrTheListWasDrawn` | Prévia e ficha integral, inclusive talentos, recursos, equipamento, Vox e concessões. [Detalhes](mega3-explicacao-137.md) |
| D09-138 | P12 | Núcleo | `CandidateMechanicalEvaluation` | `CandidateMechanicalEvaluationTests.DistanceAndActionConstraintsAreDistinctFromZeroDamage` | Reuso é da F10 e F11 |
| D09-139 | P12 | Pronta | `OptimizationFields.tsx` | `generation-real.spec.ts` "a escolha inteligente rearruma os mesmos pontos" | Atalhos simples, rótulo Otimizada e ajustes recolhidos |
| D09-140 | P12 | Pronta | `CandidateOptimization` | `GenerationOptimizationTests.CarefulSearchIsEffortAndNeverEndsWorse` | Rápido ou cuidadoso, separado da qualidade |
| D09-141 | P12 | Pronta | `generationAlternatives.ts`, `CandidateBatch`, `GenerationDraftReplay` | `generation-alternatives.test.mjs`, `GenerationDraftReplayTests.SelectingTwoAlternativesOfOnePersonOrUnknownEntryIsRejectedBeforeRebuild` | De 2 a 4 versões do mesmo indivíduo na prévia, com genética, origem e travas iguais, e sem criar vínculo. Talentos e equipamento são escolhidos depois, sobre a versão eleita. Com plano autoral salvo no rascunho, fica indisponível. Revista em 27/12. [Detalhes](mega3-alternativas-192.md) |
| D09-142 | P13 | Pronta | `CandidateBatch` | `CandidateBatchTests.FullSyntheticPipelineBindsFourBudgetsAndPreservesIndividualIds` | Os três modos da decisão estão na tela: indivíduo, população e alternativas do mesmo indivíduo. Revista em 27/12 |
| D09-143 | P13 | Pronta | `GenerationQuickPreview` | `GenerationVariabilityTests.OneCategoryNeverTouchesTheOthers` | Zero não desliga nível, Potencial ou estoque sorteado |
| D09-144 | P13 | Pronta | `FiniteConditioning`, `GenerationComposites` | `GenerationCompositeTests.AnImpossibleOriginLeavesTheDrawInTheOpenAndIsNeverSwappedInAnExactCount`, `GenerationMasteryBudgetTests.ALevelThatCannotPayVoxIsExcludedAndTheOthersKeepTheirOdds` | Pedida e efetiva à vista para Potencial, nível, estoque, perícias e origem. Nível que não paga o Vox pedido sai com o motivo. Onde não há conta exata, a tela diz que não calculou ou estima por amostra. Revista em 27/12 |
| D09-145 | P13 | Pronta | `QuickGeneticsRules` | `GenerationDistributionTests.TwoCategoryStreamsHaveTheExpectedJointFrequencies` |  |
| D09-146 | P13 | Pronta | `GenerationComposites` | `GenerationCompositeTests.AnImpossiblePartStaysEmptyWithItsReasonAndIsNeverReplaced` | Recorte simples: receitas da biblioteca, sem planos de um indivíduo |
| D09-147 | P13 | Pronta | `GenerationQuickPreview`, `GenerationQuickSample` | `ProductMeasurementTests` | Limites oficiais de 20, 400 e 100 na tela e no servidor, medidos no Windows do CEO em 27/12 no commit `71ab53f9`. Encerramento de 27/12. |
| D09-148 | P13 | Pronta | `GenerationSeed` | `GenerationRandomTests.CandidateAndCategoryStreamsCanBeProcessedInAnyOrder` |  |
| D09-149 | P13 | Pronta | `generationReview.ts` | `CandidateBatchReviewTests.ReviewKeepsAllRowsAndFilteringDoesNotChangeSelectionOrPopulation` |  |
| D09-150 | P13 | Pronta | `candidateComparison.ts`, `sheetComparison.ts` | `candidate-comparison.test.mjs`, `sheetComparison.test.mjs`, `generation-real.spec.ts` | De 2 a 6, na prévia e nas fichas integrais. O que está definido e o que é projeção ficam em tabelas separadas. Revista em 27/12. [Detalhes](mega3-comparacao-150.md) |
| D09-151 | P13 | Pronta | `generationStatistics.ts`, `CandidateBatchStatistics` | `CandidateBatchStatisticsTests.SummaryUsesMeasuredDenominatorAndDoesNotImputeUnknown` | A conta da tela tem testes próprios em Node |
| D09-152 | P13 | Pronta | `generationReview.ts`, `GenerationStarterConfirmation` | `CandidateBatchReviewTests.DiscardIsReversibleButDoesNotRestorePriorSelection` |  |
| D09-153 | P13 | Pronta | `GenerationStarterConfirmation.Check`, `StarterCheckPanel.tsx` | `GenerationConfirmationTests.InvalidSecondCandidateAndDatabaseFailureLeaveNoCanonicalWrites`, `GenerationSheetExplanationTests.TheCheckNamesOnlyWhoCannotCloseAndTheOthersStillPrepare`, `GenerationStarterCheckTests.ABadNameOrAnAlreadyConfirmedCandidateMarksOnlyItself`, `GenerationStarterCheckTests.ARelicTakenOrRefusedMarksOnlyItsOwner` | Cada candidato responde só pelo próprio problema; o que é do conjunto aparece à parte. Corrigida e revista em 27/12. [Detalhes](mega3-lote-parcial-153.md) |
| D09-154 | P13 | Pronta | `GenerationQuickPreview` | `GenerationQuickPreviewTests.QuickPreviewSpendsThreeBudgetsAndDoesNotMutateCampaign` |  |
| D09-155 | P13 | Pronta | `generationReview.ts`, `CandidateBatchStatistics` | `generation-review.test.mjs`, `CandidateBatchStatisticsTests.TopNPreservesUnselectedAndDoesNotRankPartialValues` | Critério é uma métrica da prévia por vez, até 20 candidatos; não usa Índice de Poder nem função |
| D09-156 | P13 | Pronta | `SheetPowerReading`, `sheetPower.ts` | `sheet-power.test.mjs` "a ordem é por uma área só" | Ordem por uma área de cada vez, escolhida pelo mestre, sem ordem geral. [Detalhes](mega3-indice-de-poder-169-170.md) |
| D09-157 | P13 | Pronta | `GenerationQuickSample`, `CandidateBatch` | `ProductMeasurementTests`, `GenerationQuickSampleTests.TheSampleCountsRealPreviewsAgreesWithTheExactOddsAndIgnoresTheSeedOfTheBatch` | Amostra de 400, ou de 100 com escolha inteligente, confirmada como limite oficial em 27/12 e medida no Windows no commit `71ab53f9`. Encerramento de 27/12. |
| D09-158 | P14 | Pronta | `GenerationTemplates`, `TemplateKit.tsx` | `GenerationTemplateLibraryTests.ATemplateCitesSavedSetsByVersionWithoutCopyingInheritingOrChangingTheRecipe` | Receita, arquétipo, talentos e equipamento, por versão. [Detalhes](mega3-arquetipos-proprios-e-kit-035-158.md) |
| D09-159 | P14 | Pronta | `GenerationTemplates`, `starterTemplates.ts`, `TemplateLibraryPanel.tsx` | `StarterTemplateTests`, `GenerationTemplateLibraryTests.EveryFieldOfTheRecipeSurvivesTheDatabaseAndTheResolvedRecipeGeneratesTheSamePeople` | Aceite autoral no parecer nº 03, §2: [15 iniciais](mega3-templates-iniciais-159.md). Personalizados: [detalhes](mega3-biblioteca-templates-159-160-172.md) |
| D09-160 | P14 | Pronta | `GenerationTemplates` | `GenerationTemplateLibraryTests.PublishingANewRevisionNeverReachesOldRevisionsChildrenDraftsOrCharacters` | Versão de receita que o gerador não tem mais fica na lista com o motivo e não é usada |
| D09-161 | P14 | Pronta | `ManualEditor.tsx`, `generationReview.ts` | `generation-real.spec.ts` "editar todos os valores" | O que mudou fica marcado como manual; concessão acima do comum tem fonte própria (027). [Detalhes](mega3-edicao-e-parecidos-008-161-168.md) |
| D09-162 | P14 | Pronta | `GenerationQuickPreview`, `EquipmentLock` | `GenerationQuickPreviewTests.StageSeedsPreserveOtherSlotsAndLockedAttributesAndReplay`, `GenerationSheetExplanationTests.ALockedPieceSurvivesAnotherSeedAndIsTheMastersChoice` | Atributo, perícia, maestria, talento e peça por candidato. [Detalhes](mega3-travas-e-arma-162-031-032-064.md) |
| D09-163 | P14 | Pronta | `GenerationQuickPreview`, `generationReview.ts` | `GenerationDraftPersistenceTests.QuickRegenerationBranchPersistsAndRevalidatesWithoutReplacingOriginal` |  |
| D09-164 | P14 | Pronta | `GenerationQuickPreview`, `CharacterRebalance`, `RebalancePanel.tsx` | `GenerationAdministrativeEditTests.TheSuggestionKeepsWhatTheMasterLockedSpendsTheSamePointsAndFitsTheAdministrativeEdit` | Qualquer origem, com equipamento, Vox ou Relíquia; recusa o que tiraria do NPC uma peça, um Vox ou a carga que já aguentava. [Detalhes](mega3-rebalanceamento-164-171.md) |
| D09-165 | P14 | Pronta | `GenerationAdministrativeEdit` | `GenerationAdministrativeEditTests.ReallocationPreservesAcquisitionsHistoryAndSpentResources` |  |
| D09-166 | P14 | Pronta | `generationReview.ts` | `GenerationDraftPersistenceTests.HistoricalRevisionCopyRebuildsWithoutWritingAndPreservesOriginalHistory` |  |
| D09-167 | P14 | Pronta | `characterRecipe.ts`, `CharacterRecipePanel.tsx` | `characterRecipe.test.mjs`, `whole-catalog.spec.ts` | Cada maestria fixa, por faixa, preferida ou sorteada. O que não cabe é recusado com motivo. [Detalhes](mega3-receita-da-ficha-167.md) Encerramento de 27/12. |
| D09-168 | P14 | Pronta | `SimilarPanel.tsx`, `similarRecipe.ts`, `GenerationQuickDrafts` | `GenerationDraftPersistenceTests.HistoricalRevisionCopyRebuildsWithoutWritingAndPreservesOriginalHistory`, `generation-real.spec.ts` "gerar parecidos" | Copiar, gerar parecidos, alternativa e template são caminhos separados. [Detalhes](mega3-edicao-e-parecidos-008-161-168.md) |
| D09-169 | P14 | Pronta | `GenerationPowerReading`, `SheetPowerReading`, `SheetPower` | `SheetPowerReadingTests.TheIndexIsDeterministicAnswersEachChangeAndIgnoresNarrativeThreat` | Calculado na prévia, na ficha integral e no personagem criado; o nível de ameaça não entra. Complementar e calibrar é da F11. [Detalhes](mega3-indice-de-poder-169-170.md) |
| D09-170 | P14 | Pronta | `GenerationPowerReading`, `SheetPowerReading` | `SheetPowerReadingTests.WhatTheSheetHasAndTheMathCannotSeeIsWrittenAndNeverZero` | Várias dimensões, versão, cobertura e o que não foi medido por ficha. Autoridades fazem parte do vetor e aparecem sem conta até existir medida. [Detalhes](mega3-indice-de-poder-169-170.md) |
| D09-171 | P14 | Pronta | `CharacterRebalance`, `CatalogTalentRebalance`, `RebalanceProvenance` | `CharacterRankAndTalentRebalanceTests`, `whole-catalog.spec.ts` | Atributos, perícias, postos (convencionais, raciais e de Vox) e talentos comprados, com pacote de dependentes na prévia. Concedido, treinado e registro sem prova de compra ficam protegidos. [Detalhes](mega3-rebalanceamento-164-171.md) Encerramento de 27/12. |
| D09-172 | P14 | Pronta | `TemplateInheritance`, `GenerationTemplates` | `GenerationTemplateLibraryTests.CyclesMissingRevisionsAndTemplatesFromAnotherCampaignAreRefusedWithoutWriting` | Base nova só entra quando o mestre aceita |
| D09-173 | P15 | Núcleo | `ResurgencePeakPreview` | `ResurgencePeakGenerationTests.EligibilityAndHistoryFailClosedWithoutConsumingOpportunity` | Ativação espera a F10 |
| D09-174 | P15 | Núcleo | `ResurgencePeakEvaluation` | `ResurgencePeakGenerationTests.PeakSearchRedistributesOnlyInvestmentsAndIsRepeatable` | Ativação espera a F10 |
| D09-175 | P15 | Núcleo | `ResurgencePeakPreview` | `ResurgencePeakGenerationTests.PeakHasItsOwnBudgetAndFullUnprotectedStock` | Ativação espera a F10 |
| D09-176 | P15 | Núcleo | `ImpositionRules`, `RelicReleaseRules`, `ResurgencePeakPreview` | `TechniqueOriginTests.ResurgenceNeverOpensImposition`, `ResurgenceNeverOpensRelicRelease` | Proibições e selo com teste próprio; arsenal permitido e ativação esperam a F10 |
| D09-177 | P15 | Núcleo | `ResurgencePeakPreview` | `ResurgencePeakGenerationTests.PreviewPreservesOriginalAcquisitionsNaturalsAndHistoryAsIndependentSnapshot` | Ativação espera a F10 |
| D09-178 | P15 | Núcleo | `ResurgencePeakReturn` | `ResurgencePeakGenerationTests.PeakReturnClampsRemainingBalancesWithoutRestoringOriginalOrPeakResources` | Ativação espera a F10 |
| D09-179 | P15 | Núcleo | `ResurgencePeakEvaluation` | `ResurgencePeakGenerationTests.PeakIndexKeepsContextAndProvenanceSeparateFromConventionalIndex` | Ativação espera a F10 |
| D09-180 | P15 | Pronta | `ResurgencePeakReading`, `ResurgencePeakPreview` | `ResurgencePeakReadingTests.ReadsThePeakWithoutChangingAnythingAndIsRepeatable`, `ResurgencePeakGenerationTests.EligibilityAndHistoryFailClosedWithoutConsumingOpportunity` | Leitura do mestre na ficha, com pesos digitados; busca pelo arsenal (174) e índice do ápice (179) seguem no núcleo |
| D09-181 | P15 | Pronta | `CombatResurgenceRules` | `ResurgencePeakGenerationTests.LivingEligibleHybridCanBePreviewedButNotGrantedAnActivation` | Continua bloqueada de propósito |
| D09-182 | P15 | Núcleo | `ResurgencePeakPreview` | `ResurgencePeakGenerationTests.VoluntaryWindowRequiresExplicitExceptionOwnTurnAndFullMovementAction` | Ativação espera a F10; restauração integral precisa de teste próprio |
| D09-183 | P15 | Núcleo | `ResurgencePeakPreview` | `ResurgencePeakGenerationTests.LivingEligibleHybridCanBePreviewedButNotGrantedAnActivation` | Ativação espera a F10 |
| D09-184 | P15 | Núcleo | `ResurgencePeakPreview` | `ResurgencePeakGenerationTests.VoluntaryWindowDoesNotResetActionsOrAuthorizeActivation` | Uso pelo bot é da F10 |
| D09-185 | P15 | Núcleo | `ResurgenceIntegrityRules`, `CombatImpactRules` | `ResurgenceImpactTests.TheBreakPrevailsOverTheSameBlowsDeathOnlyOnce`, `ResurgenceIntegrityTests` | O combate já desgasta quem tem a forma ativa, com as respostas de 26/12 e do parecer nº 03; a ativação continua bloqueada até a F10. Ver [mega3-mascara-aureola-185.md](mega3-mascara-aureola-185.md) |
| D09-186 | P16 | Pronta | `GenerationPanel.tsx` | `GenerationQuickPreviewTests.AuthorizationPrecedesRevisionAndRecipeDiagnostics` |  |
| D09-187 | P16 | Pronta | `GenerationPanel.tsx`, `starterTemplates.ts`, `archetypes.ts` | `generation-real.spec.ts` "os atalhos levam o foco", `starterTemplates.test.mjs` | Opções avançadas recolhidas; templates e arquétipos iniciais aprovados servem de preset |
| D09-188 | P16 | Pronta | `GenerationQuickPreview`, `GenerationQuickOdds`, `GenerationQuickLimitCheck`, `GenerationQuickSample` | `GenerationQuickLimitCheckTests.NamesOnlyTheLimitsWhoseRemovalReallyMakesThePreviewPass`, `GenerationQuickSampleTests.TheSampleCountsRealPreviewsAgreesWithTheExactOddsAndIgnoresTheSeedOfTheBatch`, `GenerationMasteryBudgetTests.ALevelThatCannotPayVoxIsExcludedAndTheOthersKeepTheirOdds`, `GenerationMasteryBudgetTests.TheLimitCheckNeverBlamesALimitForWhatVoxCosts` | Chance exata onde existe conta e estimativa por amostra no resto; limite, Vox ou treino que não cabe é nomeado. Corrigida e revista em 27/12. [Detalhes](mega3-probabilidades-188-193.md) |
| D09-189 | P16 | Pronta | `GenerationPanel.tsx` | `GenerationDraftPersistenceTests.QuickDraftRebuildsOnServerPersistsReviewAndProtectsCampaign` | Coberto também no Chromium |
| D09-190 | P16 | Pronta | `SheetSummary.tsx`, `GenerationPanel.tsx` | `GenerationSheetExplanationTests.TheSummaryIsTheSheetThatEntersTheCampaignWithFreshCounters` | O mesmo resumo na ficha do personagem e na preparada. [Detalhes](mega3-resumo-da-ficha-e-vox-190-061.md) |
| D09-191 | P16 | Pronta | `GenerationQuickPreview`, `generationReview.ts`, `GenerationSheetExplanation` | `GenerationQuickPreviewTests.PinOriginIsKeptSortedAndNeverChangesTheDraw`, `GenerationSheetExplanationTests.WhatTheMasterAskedIsNeverCalledADraw` | Prévia, travas, talentos, equipamento, Vox e concessões. A marca de manual é declarada pela tela do mestre, não é fato auditado. [Detalhes](mega3-explicacao-137.md) |
| D09-192 | P16 | Pronta | `GenerationAlternatives.tsx`, `generationAlternatives.ts` | `generation-alternatives.test.mjs`, `generation-real.spec.ts` | Lado a lado, sem somar, ordenar nem indicar vencedora. Compara a prévia, não a ficha integral. Revista em 27/12. [Detalhes](mega3-alternativas-192.md) |
| D09-193 | P16 | Pronta | `GenerationStatisticsPanel.tsx`, `GenerationOddsTable.tsx`, `GenerationQuickSample` | `GenerationQuickOddsTests.ExclusionMatchesExactlyWhatTheRealDrawRefuses`, `GenerationQuickSampleTests.TheSampleCountsRealPreviewsAgreesWithTheExactOddsAndIgnoresTheSeedOfTheBatch`, `GenerationMasteryBudgetTests.ALevelThatCannotPayVoxIsExcludedAndTheOthersKeepTheirOdds` | Correlação e gráficos na população gerada; pedida, efetiva, observada e estimada separadas, e a amostra diz quantas gerações foram recusadas e por quê. Corrigida e revista em 27/12. [Detalhes](mega3-probabilidades-188-193.md) |
| D09-194 | P16 | Pronta | `generationReview.ts` | `CandidateBatchReviewTests.ExportUsesRestrictedProjectionAndEscapesFormulaAndCsvDelimiters` | CSV e JSON na tela; a versão da tela tem testes em Node e Chromium |
| D09-195 | P16 | Pronta | `SheetPowerPanel.tsx`, `PowerReadingPanel.tsx` | `SheetPowerReadingTests.EachSourceShowsItsShareAndTheSharesAddUpToTheIndex`, `generation-real.spec.ts` "índice da ficha completa" | Índice por área e a parte de cada fonte. Nota agregada não existe, por decisão do parecer, até a calibração. [Detalhes](mega3-indice-de-poder-169-170.md) |
| D09-196 | P16 | Pronta | `GenerationPlacement` | `GenerationConfirmationTests.OptionalPlacementIsAtomicAndIdempotentWithConfirmation` |  |
| D09-197 | P16 | Pronta | `GenerationQuickDrafts` | `GenerationDraftPersistenceTests.QuickDraftListIsPrivatePagedLatestOnlyAndDoesNotChangeCampaign` |  |
| D09-198 | P16 | Pronta | `NarrativeTraits`, `GenerationNarrativeSets`, `nameSuggestions.ts` | `NarrativeTraitsTests.TheSheetReceivesTheTraitsAndWithoutThemNothingChanges`, `name-suggestions.test.mjs` | Lista, faixas e sugestão local por som. Catálogo do cenário e inspiração cultural são conteúdo opcional do autor. [Detalhes](mega3-nomes-idade-altura-peso-198.md) |
| D09-199 | P16 | Pronta | `GenerationQuickDrafts` | `GenerationDraftPersistenceTests.PrivateDraftRevisionReplayConcurrencyAndStalenessDoNotMutateCampaign` |  |
| D09-200 | P16 | Pronta | `SheetPower`, `GenerationPowerIndexDisclosures`, `SheetPowerPanel.tsx` | `SheetPowerReadingTests.ThePlayerSeesOnlyTheirOwnIndexAndOnlyAfterTheMasterAllowsIt`, `generation-real.spec.ts` "o jogador só vê o próprio" | Liberação por personagem, jogador, versão e régua; só o número por área sai do servidor. [Detalhes](mega3-indice-de-poder-169-170.md) |
| D09-201 | P17 | Fora |  |  | F10 |
| D09-202 | P17 | Fora |  |  | F10 |
| D09-203 | P17 | Fora |  |  | F10 |
| D09-204 | P17 | Fora |  |  | F10 |
| D09-205 | P17 | Núcleo | `CandidateMechanicalEvaluation` | `CandidateMechanicalEvaluationTests.DistanceAndActionConstraintsAreDistinctFromZeroDamage` | Contrato pronto; consumo na F10 e F11 |
| D09-206 | P17 | Núcleo | `CandidatePowerIndex` | `CandidatePowerIndexTests.ScoreIsParametricAndCanCompareOnlyTheSameExperimentalMechanism` | Nada tático entra no índice; revisar na F10 |
| D09-207 | P17 | Parcial | `CandidateReplaySeal`, `GenerationDraftReplay` | `GenerationDraftReplayTests.SealIsRepeatableButRejectsTamperingAndWrongScope` | Seeds e versões prontos; métricas são da F11 |
| D09-208 | P17 | Fora |  |  | F11 |
| D09-209 | P17 | Parcial | `GenerationRandom` | `GenerationNumericDistributionTests.IndependentStreamsReproduceContinuousSamplesInEitherOrder` | Geração e combate separados; cenário e bot são da F10 e F11 |
| D09-210 | P17 | Fora |  |  | F11 |
| D09-211 | P17 | Fora |  |  | F11 |
| D09-212 | P17 | Fora |  |  | F10 |
| D09-213 | P17 | Fora |  |  | F11 |
| D09-214 | P17 | Fora |  |  | F11 |
| D09-215 | P17 | Fora |  |  | F11 |
| D09-216 | P17 | Fora |  |  | F11 |
| D09-217 | P18 | Processo |  |  | Monólito e motor únicos preservados |
| D09-218 | P18 | Processo |  |  | Responsabilidades separadas em Rules/Generation |
| D09-219 | P18 | Pronta | `CandidateTalentEligibility` | `CandidateTalentEligibilityTests.EveryGateSeparatelyBlocksAutomaticSelection` |  |
| D09-220 | P18 | Processo |  |  | Lotes registrados na continuidade |
| D09-221 | P18 | Processo |  |  | Registro das 233 decisões |
| D09-222 | P18 | Pronta | suíte .NET | `GenerationInvariantTests`, [mapa](mega3-mapa-testes-222.md) | Os 20 grupos têm teste no que é da F09. O que depende do Ressurgimento, da F10, da F11 ou da conferência visual está identificado como adiado no mapa. Encerramento de 27/12. |
| D09-223 | P18 | Pronta | `GenerationNumericDistribution` | `GenerationNumericDistributionTests.UniformHasExpectedMeanVarianceAndQuarterFrequency` |  |
| D09-224 | P18 | Processo |  |  | Nenhum teste usa taxa de vitória como meta |
| D09-225 | P18 | Pronta | `SheetPowerReading`, `SheetPower` | `SheetPowerReadingTests` | Determinismo, cobertura, sensibilidade, explicação, sigilo, versão, contexto e separação do nível de ameaça, cada um com teste. [Detalhes](mega3-indice-de-poder-169-170.md) |
| D09-226 | P18 | Pronta | `GenerationConfirmation` | `GenerationConfirmationTests.ConfirmationIsAtomicPrivateAndIdempotentAcrossConcurrentRetries` |  |
| D09-227 | P18 | Pronta | `GenerationQuickPreview` | `ProductMeasurementTests`, `GenerationIntegratedScaleTests.FullSyntheticBuildsAtFourVolumesPreserveBudgetsReplayAndCampaign` | Tempo, alocação, pico, candidatos, configuração e determinismo do produto, medidos no Windows no commit `71ab53f9`. Encerramento de 27/12. |
| D09-228 | P18 | Processo |  |  | GO por lote |
| D09-229 | P18 | Processo |  |  | Catálogo real passou item por item no Windows em 27/12 (195 talentos, 107 Vox). Balanceamento em mesa não foi medido e é da F11 |
| D09-230 | P18 | Processo |  |  | F10 e F11 não iniciadas |
| D09-231 | P18 | Pronta | `CatalogTalentPolicies`, `RacialKnowledgeRules` | `CatalogInventoryTests`, `CatalogGateTests` | 195 talentos e 107 Vox conferidos um a um com o catálogo real: cadastro, aquisição, geração e execução. [Inventário](encerramento-15-decisoes.md#inventário). Balanceamento em mesa não foi medido. Encerramento de 27/12. |
| D09-232 | P18 | Parcial | `GenerationPanel.tsx` | `generation-real.spec.ts` "os atalhos levam o foco" | Medida com axe, teclado e 390 e 320 px, e corrigida; a tela específica teve aceite visual do Gustavo em 26/12. Falta a conferência visual final dele. Adiado por decisão do Gustavo: a repaginação do site, depois da F09. [Detalhes](mega3-usabilidade-232.md) Revista em 27/12, no 0100. |
| D09-233 | P18 | Processo |  |  | Planejamento aprovado em 21/12/2026 |
