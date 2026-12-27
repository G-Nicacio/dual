# Matriz das 233 decisões

Vigente para o código do commit `60e6c9e4` (pacote 0100), conferida em 27/12/2026. Primeira passagem em 25/12/2026; reavaliada em 26/12/2026 e revista em 27/12/2026, sobre o código desta data. Linha marcada "Reavaliada" mudou de situação por releitura, sem código novo. Linha marcada "Revista" foi relida contra o texto da decisão depois do parecer DOT-0057, e quatro voltaram a Parcial: D09-081, 157, 167 e 171. Linha com "no 0100" foi relida contra o código publicado. Substitui a matriz inicial, em que todas as linhas diziam "A implementar/verificar".

**Como ler.** A situação descreve o produto que o mestre usa, não a biblioteca de regras.

| Situação | Significado | Total |
|---|---|---|
| Pronta | Está no produto e há teste nomeado para o ponto central | 172 |
| Parcial | Uma parte está no produto; a coluna final diz o que falta ou precisa ser conferido | 19 |
| Núcleo | Há código com teste, mas o produto não chega até ele | 19 |
| Falta | Não existe | 1 |
| Autor | Depende de decisão do Gustavo | 0 |
| Fora | A própria decisão ou o plano coloca em F10, F11 ou extensão futura | 13 |
| Processo | Regra de trabalho ou arquitetura, sem teste próprio | 9 |

**Limites.** Esta passagem ligou decisão, arquivo e teste pelo código, pela tela e pelos nomes dos testes; não reexecutou cada caso isolado nem releu cada teste linha a linha. Os nomes de arquivos e testes foram conferidos por script. "Pronta" ainda depende da auditoria da Dot e do ambiente oficial. Teste com ficha sintética não homologa catálogo real.

**D1, F1 e D2 não mudam os totais.** Placar, recompensa configurada e leitura do mestre vêm de D13 e ML-P10 do Caderno, fora das 233 decisões. A situação de cada uma está em [CONTINUIDADE.md](CONTINUIDADE.md).

## Encerramento da F09: o que fechou, o que foi adiado e o que está aberto

Das 233 decisões, 172 estão prontas, 13 são de fases futuras e 9 são regras de trabalho. Sobram 39.

### Adiadas por decisão já registrada: 24

| Decisões | Para onde | Fonte |
|---|---|---|
| 067, 080, 093, 173 a 179, 182 a 185 | Ápice e Ressurgimento, depois da F10. O ápice existe no núcleo e continua bloqueado em jogo | D09-230; PEN-09 em [02-contratos.md](02-contratos.md) |
| 002 | A parte que falta é o ápice, F10 | D09-230 |
| 118, 122, 138, 205, 206 | Uso pelo bot e pelo laboratório, F10 e F11 | D09-230; PEN-12 |
| 132 | Calibração, F11 | PEN-06; parecer do CCO de 25/12 |
| 207, 209 | Métricas, cenário e bot, F10 e F11 | D09-230 |
| 232 | Repaginação do site, depois da F09. A conferência visual final continua sendo condição do aceite | Pedido do Gustavo |

### Abertas: 15

Nenhuma tem adiamento registrado. O Gustavo decide se faz agora ou se adia.

| Assunto | Decisões | O que falta |
|---|---|---|
| Talentos do gerador | 001, 073, 081, 231 | Liberar para geração mais que os 24 atuais, abrir N7 a N10, tirar talento inútil da otimização máxima e permitir a compra dos 22 raciais |
| Raças no gerador | 099, 100, 114 | Distribuir maestria racial conforme o arquétipo e considerar a Ascensão |
| Escolha de Vox e maestria | 062, 101 | Pesar função do Vox e benefícios de Expert e Mestre |
| Receita e edição | 167, 171 | Fixar maestria por posto; rebalancear talentos e postos, que precisa de regra nova |
| Medição e cobertura | 147, 157, 222, 227 | Medir o produto no Windows, decidir se 400 candidatos bastam e fechar os 9 grupos parciais de teste |

### Correções a registros anteriores

- **D09-099 tem fonte.** Os registros até o 0100 diziam que não.
- **Os 22 talentos raciais não ficam "com o mestre".** Os efeitos têm executor, mas a ficha não consegue adquiri-los.
- **"Falta catálogo" deixou de valer** para 037, 073 e 101. O catálogo existe; o que falta está escrito em cada linha.

### Medição dos limites

Produto, Linux de desenvolvimento, ficha humana N4, mediana de 3 execuções depois de aquecer. Memória é o total alocado na operação, não o pico.

| Operação | Tempo | Memória alocada |
|---|---|---|
| Prévia de 20 | 25 ms | 4 MB |
| Prévia de 20 com escolha inteligente a 100% | 3,0 s | 1,6 GB |
| Amostra de 400 | 0,5 s | 71 MB |
| Amostra de 100 com escolha inteligente a 100% | 15,3 s | 7,8 GB |

Não é medida oficial: falta repetir no Windows.

## Por bloco

| Bloco | Pronta | Parcial | Núcleo | Falta | Autor | Fora | Processo |
|---|---|---|---|---|---|---|---|
| P01 | 6 | 2 | 0 | 0 | 0 | 0 | 0 |
| P02 | 9 | 0 | 0 | 0 | 0 | 0 | 0 |
| P03 | 10 | 0 | 0 | 0 | 0 | 0 | 0 |
| P04 | 10 | 0 | 0 | 0 | 0 | 0 | 0 |
| P05 | 11 | 0 | 0 | 0 | 0 | 0 | 0 |
| P06 | 10 | 0 | 0 | 0 | 0 | 0 | 0 |
| P07 | 9 | 1 | 1 | 0 | 0 | 0 | 0 |
| P08 | 9 | 2 | 1 | 0 | 0 | 0 | 0 |
| P09 | 14 | 0 | 1 | 0 | 0 | 0 | 0 |
| P10 | 11 | 2 | 0 | 1 | 0 | 1 | 0 |
| P11 | 10 | 1 | 2 | 0 | 0 | 0 | 0 |
| P12 | 15 | 1 | 1 | 0 | 0 | 0 | 0 |
| P13 | 14 | 2 | 0 | 0 | 0 | 0 | 0 |
| P14 | 13 | 2 | 0 | 0 | 0 | 0 | 0 |
| P15 | 2 | 0 | 11 | 0 | 0 | 0 | 0 |
| P16 | 15 | 0 | 0 | 0 | 0 | 0 | 0 |
| P17 | 0 | 2 | 2 | 0 | 0 | 12 | 0 |
| P18 | 4 | 4 | 0 | 0 | 0 | 0 | 9 |

## Decisões

O texto de cada decisão está em [01-decisoes.md](01-decisoes.md).

| Decisão | Bloco | Situação | Código | Teste | Falta ou observação |
|---|---|---|---|---|---|
| D09-001 | P01 | Parcial | `GenerationStarterConfirmation` | `GenerationConfirmationTests.ConfirmationIsAtomicPrivateAndIdempotentAcrossConcurrentRetries` | Só NPC é criado, com confirmação atômica, até o nível 4 para Marcial e 6 para Sobrenatural. Aberto: níveis 7 a 10. Adiado: ápice (F10) e cópia de jogador para laboratório (F11). Revista em 27/12, no 0100. |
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
| D09-014 | P02 | Pronta | `GenerationQuickPreview` | `GenerationLevelDrawTests.EachCandidateIsExactlyTheOneOfTheFixedLevelItDrew` | De N1 ao teto da origem, com pesos do mestre. Acima do teto o nível depende de plano individual e não é sorteado. [Detalhes](mega3-nivel-sorteado-014.md) |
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
| D09-031 | P04 | Pronta | `CandidateOptimization`, `weaponAnchor` | `GenerationOptimizationTests.TheAnchorDefinesWhichAttackIsMeasured`, `optimization.test.mjs` | Âncora por atributo, maestria ou arma do catálogo. Técnica, capacidade e conjunto não têm conta de dano que a busca possa medir. [Detalhes](mega3-travas-e-arma-162-031-032-064.md) |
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
| D09-048 | P05 | Pronta | `ExtremeSpecialization`, `GenerationQuickPreview` | `GenerationExtremeSpecializationTests.TheFavoredAttributeReceivesNinetyToNinetyEightPercentAndTheBudgetIsKept`, `EqualWeightsPreferBalanceWithoutBlockingAnAuthorizedEvent` | Só com autorização na receita; pesos iguais do Generalista não impedem; 0,5% por candidato é experimental. Ver [mega3-especializacao-extrema-048.md](mega3-especializacao-extrema-048.md) |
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
| D09-062 | P07 | Parcial | `CandidateOptimization` | `GenerationPowerReadingTests.AttackCountsTheDiceTheEngineGivesToEachRank` | Os benefícios de Expert e Mestre das famílias convencionais já agem no combate (`ConventionalMasteryRules`). Aberto: a escolha inteligente ainda não pesa esses benefícios, só dados, acerto e espaços de Vox. Revista em 27/12, no 0100. |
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
| D09-073 | P08 | Parcial | `CandidateOptimization.TalentGains`, `ReviewedStarterTalents.Suggest` | `StarterTalentPreferencesTests.TheSmartChoiceFavorsUsefulTalentsWithoutTouchingWhatTheMasterDecided` | O ganho de cada talento em cada ficha pesa o sorteio, mas só entre os 24 que o gerador sorteia (231). Aberto: pesar os demais; efeito de cena conta só pela perícia ligada. [Detalhes](mega3-escolha-inteligente.md) Revista em 27/12, no 0100. |
| D09-074 | P08 | Pronta | `CandidateOptimization.TalentGains`, `CandidateOptimization.TalentPairGains` | `GenerationOptimizationTests.TalentPairsAreWorthWhatTheyAddBeyondEachOneAlone`, `StarterTalentPreferencesTests.PairsWeighWholePackagesAndTheChanceStaysExact` | O mesmo talento vale mais ou menos conforme a ficha e conforme o outro talento. [Detalhes](mega3-escolha-inteligente.md) |
| D09-075 | P08 | Pronta | `CandidateTalentEligibility` | `CandidateTalentEligibilityTests.TrueConflictBlocksATransitivePackageButDisfavorDoesNot` |  |
| D09-076 | P08 | Pronta | `CandidateTalentGeneration` | `CandidateTalentGenerationTests.ApprovedPotentialModificationRepairsTheExactBudgetWithNoGeneticReroll` |  |
| D09-077 | P08 | Pronta | `CandidateTalentGeneration`, `ReviewedStarterTalents` | `CandidateTalentGenerationTests.BacktrackingEscapesPreferredDeadEndAndSearchLimitStaysInconclusive`, `StarterTalentPreferencesTests.PairsWeighWholePackagesAndTheChanceStaysExact` | Combo legal pode sair por sorte; a sinergia só pesa quando o mestre pede. Reavaliada em 26/12 |
| D09-078 | P08 | Pronta | `StarterTalentPreferences` | `StarterTalentPreferencesTests.ChancesAndDrawsMatchEveryLegalPackageCountedByHand` | Cinco modos, por talento, para os 24 que o gerador distribui; guardada em conjunto e citada pelo template. Grupo de talentos não existe no catálogo autorizado |
| D09-079 | P08 | Pronta | `CandidateTalentGeneration` | `CandidateTalentGenerationTests.ProvesInsufficiencyAndRejectsRequiredExcludedDependency` |  |
| D09-080 | P08 | Núcleo | `ResurgencePeakPreview` | `ResurgencePeakGenerationTests.PreviewPreservesOriginalAcquisitionsNaturalsAndHistoryAsIndependentSnapshot` | Ápice não é acessível |
| D09-081 | P08 | Parcial | `ReviewedStarterTalents.Suggest` | `StarterTalentPreferencesTests.TheSmartChoiceFavorsUsefulTalentsWithoutTouchingWhatTheMasterDecided` | A escolha inteligente só pesa o sorteio, com teto de 10 vezes, e nunca insere um talento de propósito. Aberto: na otimização máxima, talento que não ajuda ainda pode sair pela chance que sobra. [Detalhes](mega3-escolha-inteligente.md) Revista em 27/12, no 0100. |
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
| D09-099 | P10 | Falta |  |  | **Correção:** a matriz dizia que não havia fonte, e há. O bloco P10, seção 10.3, aprovado pelo Gustavo, diz que o arquétipo direciona maestria, capacidades e talentos raciais, com exemplos de artilheiro, tanque, protetora e combatente ofensiva. Aberto: o gerador só distribui maestrias convencionais. Falta implementar e completar a tabela para os outros arquétipos. Revista em 27/12, no 0100. |
| D09-100 | P10 | Parcial | `CandidateIdentityRules` | `CandidateIdentityTests.AuthorizedHybridStagesReuseTheEngineWithoutStartingAForm` | Estágio e forma são respeitados. Aberto, junto da 099: a build ainda não considera o que o híbrido acessa durante a Ascensão nem a duração dela. Adiado: uso em combate pelo bot (F10). Revista em 27/12, no 0100. |
| D09-101 | P10 | Parcial | `ManualCandidateVox` | `ManualCandidateVoxTests.AssistedPoliciesPreferOrRequirePayableWithoutConfusingUnknownAndBlocked` | Considera INT, custo e viabilidade de pagamento. O catálogo dos 107 Vox já existe, então o cadastro deixou de ser o motivo. Aberto: a escolha não considera função nem utilidade; o que passa no filtro é sorteado por igual. Revista em 27/12, no 0100. |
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
| D09-114 | P11 | Parcial | `ManualCandidateVox` | `ManualCandidateVoxTests.InitialPaymentUsesActualControlAndDoesNotSpendOrBindPolicies` | Vox iniciais têm a viabilidade conferida pelo custo e pelo Controle reais da ficha. Aberto, junto da 099: capacidade racial central não é escolhida nem conferida pelo gerador. Revista em 27/12, no 0100. |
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
| D09-147 | P13 | Parcial | `GenerationQuickPreview` | `GenerationIntegratedScaleTests.FullSyntheticBuildsAtFourVolumesPreserveBudgetsReplayAndCampaign` | Limites no produto: 20 fichas por prévia, amostra de 400, ou de 100 com escolha inteligente. Medidos no Linux em 27/12 (tabela em [Medição dos limites](#medição-dos-limites)). O motor foi medido no Windows. Aberto: repetir a medida do produto no Windows. Revista em 27/12, no 0100. |
| D09-148 | P13 | Pronta | `GenerationSeed` | `GenerationRandomTests.CandidateAndCategoryStreamsCanBeProcessedInAnyOrder` |  |
| D09-149 | P13 | Pronta | `generationReview.ts` | `CandidateBatchReviewTests.ReviewKeepsAllRowsAndFilteringDoesNotChangeSelectionOrPopulation` |  |
| D09-150 | P13 | Pronta | `candidateComparison.ts`, `sheetComparison.ts` | `candidate-comparison.test.mjs`, `sheetComparison.test.mjs`, `generation-real.spec.ts` | De 2 a 6, na prévia e nas fichas integrais. O que está definido e o que é projeção ficam em tabelas separadas. Revista em 27/12. [Detalhes](mega3-comparacao-150.md) |
| D09-151 | P13 | Pronta | `generationStatistics.ts`, `CandidateBatchStatistics` | `CandidateBatchStatisticsTests.SummaryUsesMeasuredDenominatorAndDoesNotImputeUnknown` | A conta da tela tem testes próprios em Node |
| D09-152 | P13 | Pronta | `generationReview.ts`, `GenerationStarterConfirmation` | `CandidateBatchReviewTests.DiscardIsReversibleButDoesNotRestorePriorSelection` |  |
| D09-153 | P13 | Pronta | `GenerationStarterConfirmation.Check`, `StarterCheckPanel.tsx` | `GenerationConfirmationTests.InvalidSecondCandidateAndDatabaseFailureLeaveNoCanonicalWrites`, `GenerationSheetExplanationTests.TheCheckNamesOnlyWhoCannotCloseAndTheOthersStillPrepare`, `GenerationStarterCheckTests.ABadNameOrAnAlreadyConfirmedCandidateMarksOnlyItself`, `GenerationStarterCheckTests.ARelicTakenOrRefusedMarksOnlyItsOwner` | Cada candidato responde só pelo próprio problema; o que é do conjunto aparece à parte. Corrigida e revista em 27/12. [Detalhes](mega3-lote-parcial-153.md) |
| D09-154 | P13 | Pronta | `GenerationQuickPreview` | `GenerationQuickPreviewTests.QuickPreviewSpendsThreeBudgetsAndDoesNotMutateCampaign` |  |
| D09-155 | P13 | Pronta | `generationReview.ts`, `CandidateBatchStatistics` | `generation-review.test.mjs`, `CandidateBatchStatisticsTests.TopNPreservesUnselectedAndDoesNotRankPartialValues` | Critério é uma métrica da prévia por vez, até 20 candidatos; não usa Índice de Poder nem função |
| D09-156 | P13 | Pronta | `SheetPowerReading`, `sheetPower.ts` | `sheet-power.test.mjs` "a ordem é por uma área só" | Ordem por uma área de cada vez, escolhida pelo mestre, sem ordem geral. [Detalhes](mega3-indice-de-poder-169-170.md) |
| D09-157 | P13 | Parcial | `GenerationQuickSample`, `CandidateBatch` | `CandidateBatchTests.TenThousandLogicalSlotsDoNotDropOrDuplicateAddresses`, `GenerationQuickSampleTests.TheSampleCountsRealPreviewsAgreesWithTheExactOddsAndIgnoresTheSeedOfTheBatch` | A amostra gera 400 candidatos, ou 100 com escolha inteligente, e não grava nenhum. A decisão condiciona população grande a limites reais, agora medidos. Aberto: não há análise acima de 400; o teste de 10.000 prova só endereços no núcleo. Revista em 27/12, no 0100. |
| D09-158 | P14 | Pronta | `GenerationTemplates`, `TemplateKit.tsx` | `GenerationTemplateLibraryTests.ATemplateCitesSavedSetsByVersionWithoutCopyingInheritingOrChangingTheRecipe` | Receita, arquétipo, talentos e equipamento, por versão. [Detalhes](mega3-arquetipos-proprios-e-kit-035-158.md) |
| D09-159 | P14 | Pronta | `GenerationTemplates`, `starterTemplates.ts`, `TemplateLibraryPanel.tsx` | `StarterTemplateTests`, `GenerationTemplateLibraryTests.EveryFieldOfTheRecipeSurvivesTheDatabaseAndTheResolvedRecipeGeneratesTheSamePeople` | Aceite autoral no parecer nº 03, §2: [15 iniciais](mega3-templates-iniciais-159.md). Personalizados: [detalhes](mega3-biblioteca-templates-159-160-172.md) |
| D09-160 | P14 | Pronta | `GenerationTemplates` | `GenerationTemplateLibraryTests.PublishingANewRevisionNeverReachesOldRevisionsChildrenDraftsOrCharacters` | Versão de receita que o gerador não tem mais fica na lista com o motivo e não é usada |
| D09-161 | P14 | Pronta | `ManualEditor.tsx`, `generationReview.ts` | `generation-real.spec.ts` "editar todos os valores" | O que mudou fica marcado como manual; concessão acima do comum tem fonte própria (027). [Detalhes](mega3-edicao-e-parecidos-008-161-168.md) |
| D09-162 | P14 | Pronta | `GenerationQuickPreview`, `EquipmentLock` | `GenerationQuickPreviewTests.StageSeedsPreserveOtherSlotsAndLockedAttributesAndReplay`, `GenerationSheetExplanationTests.ALockedPieceSurvivesAnotherSeedAndIsTheMastersChoice` | Atributo, perícia, maestria, talento e peça por candidato. [Detalhes](mega3-travas-e-arma-162-031-032-064.md) |
| D09-163 | P14 | Pronta | `GenerationQuickPreview`, `generationReview.ts` | `GenerationDraftPersistenceTests.QuickRegenerationBranchPersistsAndRevalidatesWithoutReplacingOriginal` |  |
| D09-164 | P14 | Pronta | `GenerationQuickPreview`, `CharacterRebalance`, `RebalancePanel.tsx` | `GenerationAdministrativeEditTests.TheSuggestionKeepsWhatTheMasterLockedSpendsTheSamePointsAndFitsTheAdministrativeEdit` | [Detalhes](mega3-rebalanceamento-164-171.md) |
| D09-165 | P14 | Pronta | `GenerationAdministrativeEdit` | `GenerationAdministrativeEditTests.ReallocationPreservesAcquisitionsHistoryAndSpentResources` |  |
| D09-166 | P14 | Pronta | `generationReview.ts` | `GenerationDraftPersistenceTests.HistoricalRevisionCopyRebuildsWithoutWritingAndPreservesOriginalHistory` |  |
| D09-167 | P14 | Parcial | `characterRecipe.ts`, `CharacterRecipePanel.tsx` | `characterRecipe.test.mjs`, `generation-real.spec.ts` "receita a partir de um personagem existente" | O mestre escolhe o que fixar, sortear ou virar preferência em origem, nível, Potencial, estoque, atributos e perícias. Aberto: fixar maestria por posto; hoje ela só vira prioridade. Segredos não vão. [Detalhes](mega3-receita-da-ficha-167.md) Revista em 27/12, no 0100. |
| D09-168 | P14 | Pronta | `SimilarPanel.tsx`, `similarRecipe.ts`, `GenerationQuickDrafts` | `GenerationDraftPersistenceTests.HistoricalRevisionCopyRebuildsWithoutWritingAndPreservesOriginalHistory`, `generation-real.spec.ts` "gerar parecidos" | Copiar, gerar parecidos, alternativa e template são caminhos separados. [Detalhes](mega3-edicao-e-parecidos-008-161-168.md) |
| D09-169 | P14 | Pronta | `GenerationPowerReading`, `SheetPowerReading`, `SheetPower` | `SheetPowerReadingTests.TheIndexIsDeterministicAnswersEachChangeAndIgnoresNarrativeThreat` | Calculado na prévia, na ficha integral e no personagem criado; o nível de ameaça não entra. Complementar e calibrar é da F11. [Detalhes](mega3-indice-de-poder-169-170.md) |
| D09-170 | P14 | Pronta | `GenerationPowerReading`, `SheetPowerReading` | `SheetPowerReadingTests.WhatTheSheetHasAndTheMathCannotSeeIsWrittenAndNeverZero` | Várias dimensões, versão, cobertura e o que não foi medido por ficha. Autoridades fazem parte do vetor e aparecem sem conta até existir medida. [Detalhes](mega3-indice-de-poder-169-170.md) |
| D09-171 | P14 | Parcial | `CharacterRebalance`, `GenerationAdministrativeEdit` | `GenerationAdministrativeEditTests.TheSuggestionKeepsWhatTheMasterLockedSpendsTheSamePointsAndFitsTheAdministrativeEdit`, `generation-real.spec.ts` "rebalanceamento de um NPC" | Pronto para atributos e perícias. Aberto: talentos e postos de maestria. Precisa antes de uma regra do Gustavo, porque desfazer uma aquisição não tem regra aprovada. [Detalhes](mega3-rebalanceamento-164-171.md) Revista em 27/12, no 0100. |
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
| D09-222 | P18 | Parcial | suíte .NET | `GenerationInvariantTests.EveryRandomRecipeIsEitherWhollyLegalOrRefusedExactlyWhenItCannotFit` | Q09-01 a Q09-20 ligados a testes lidos em [mega3-mapa-testes-222.md](mega3-mapa-testes-222.md): 11 cobertos e 9 parciais. A bateria oficial no Windows fechou o Q09-20. Os 9 dependem de itens abertos ou adiados desta matriz. Revista em 27/12, no 0100. |
| D09-223 | P18 | Pronta | `GenerationNumericDistribution` | `GenerationNumericDistributionTests.UniformHasExpectedMeanVarianceAndQuarterFrequency` |  |
| D09-224 | P18 | Processo |  |  | Nenhum teste usa taxa de vitória como meta |
| D09-225 | P18 | Pronta | `SheetPowerReading`, `SheetPower` | `SheetPowerReadingTests` | Determinismo, cobertura, sensibilidade, explicação, sigilo, versão, contexto e separação do nível de ameaça, cada um com teste. [Detalhes](mega3-indice-de-poder-169-170.md) |
| D09-226 | P18 | Pronta | `GenerationConfirmation` | `GenerationConfirmationTests.ConfirmationIsAtomicPrivateAndIdempotentAcrossConcurrentRetries` |  |
| D09-227 | P18 | Parcial | `GenerationQuickPreview` | `GenerationIntegratedScaleTests.FullSyntheticBuildsAtFourVolumesPreserveBudgetsReplayAndCampaign` | Latência, memória, candidatos e determinismo medidos no motor, no Windows; o produto foi medido no Linux em 27/12. Aberto: repetir a medida do produto no Windows. Ver [Medição dos limites](#medição-dos-limites). Revista em 27/12, no 0100. |
| D09-228 | P18 | Processo |  |  | GO por lote |
| D09-229 | P18 | Processo |  |  | Catálogo real continua insuficiente e bloqueado |
| D09-230 | P18 | Processo |  |  | F10 e F11 não iniciadas |
| D09-231 | P18 | Parcial | `CatalogGateTests` |  | Os 195 talentos e os 107 Vox importam pela tela, e 173 talentos são autorizados de uma vez para uso. Aberto: **o gerador sorteia só 24 dos 195**, porque a liberação para geração é separada da de uso. **Os 22 talentos raciais ainda não podem ser adquiridos por nenhuma ficha:** falta ligar a compra à capacidade racial aprendida. A homologação item a item não foi feita. Revista em 27/12, no 0100. |
| D09-232 | P18 | Parcial | `GenerationPanel.tsx` | `generation-real.spec.ts` "os atalhos levam o foco" | Medida com axe, teclado e 390 e 320 px, e corrigida; a tela específica teve aceite visual do Gustavo em 26/12. Falta a conferência visual final dele. Adiado por decisão do Gustavo: a repaginação do site, depois da F09. [Detalhes](mega3-usabilidade-232.md) Revista em 27/12, no 0100. |
| D09-233 | P18 | Processo |  |  | Planejamento aprovado em 21/12/2026 |
