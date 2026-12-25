# D09-222: mapa de testes Q09-01 a Q09-20

Liga cada caso mínimo de [03-entregas-e-qa.md](03-entregas-e-qa.md) ao teste que o verifica. Os testes principais de cada linha foram lidos, não só localizados pelo nome. O mapa mede prova, não produto: a situação de cada decisão continua em [06-matriz-decisoes.md](06-matriz-decisoes.md).

**Como ler.** Coberto: todo o caso mínimo tem teste lido. Parcial: uma parte tem, e a coluna final diz qual não tem. Nenhum grupo parcial conta como pronto. "Só no núcleo" quer dizer que a regra está provada, mas o mestre não chega até ela pela tela.

| QA | Situação | Testes que provam | O que não está provado |
|---|---|---|---|
| Q09-01 | Coberto | `GenerationAdministrativeEditTests.RejectsPlayerAccessAndPlayerControlledCharacter`, `CandidateIdentityTests.ProfileAndNaDoNotCreateAccessOrChangeWithLevel`, `ResurgencePeakGenerationTests.PeakIndexKeepsContextAndProvenanceSeparateFromConventionalIndex`, `GenerationInvariantTests.EveryRandomRecipeIsEitherWhollyLegalOrRefusedExactlyWhenItCannotFit` (novo) |  |
| Q09-02 | Coberto | `GenerationDistributionTests.InvalidWeightsIdentifyTheCategory`, `GenerationDistributionTests.EmptyZeroOnlyAndDuplicateCategoriesAreRejected`, `FiniteConditioningTests.Qa01KeepsRequestedWeightsAndExplainsDemonExclusion`, `ExactCompositionTests.Qa01DoesNotSilentlyReplaceTheThreeDemons`, `GenerationSkillOddsTests.TheRealGeneratorFollowsTheTheory` | Cotas exatas só no núcleo |
| Q09-03 | Coberto | `CandidateIdentityTests.HumanSupernaturalRequiresLegitimateRelicOrVerifiedLoss`, `CandidateIdentityTests.PureOriginIsSupernaturalWithoutInventingAMechanicalTechnique`, `CandidateIdentityTests.NarrativeUnawarenessRequiresExplicitOptInWithoutResolvingRacialAccess`, `GenerationQuickPreviewTests.RacialPresetsReplayAndRespectConventionalCaps`, `CandidateIdentityTests.ProspectiveProfaneRequiresExplicitAuthorAttributionAndBothLegitimateLinks`, `CandidateIdentityTests.HybridLegitimateTechniqueAccessCanEstablishSupernaturalClassIndependentlyOfStage`, `CandidateCapabilityGenerationTests.NarrativeTechniqueHasNoFictitiousEffectOrExecutor`, `CandidateResourceInitializationTests.LegitimateAssimilationStaysPermanentWithoutCreatingAscensionOrEffects` |  |
| Q09-04 | Parcial | `CandidateAttributeGenerationTests.SpendsEveryAttributeBudgetAtPotentialOne`, `CandidateAttributeGenerationTests.BreakpointsUseTheAuthoritativeDerivedValues`, `CandidateAttributeGenerationTests.ExtraordinaryNaturalNeedsIndividualEvidenceAndNeverComesFromRandomRecipe`, `CandidateAttributeGenerationTests.PotentialAndEnergyUseIndependentStreamsUnlessDependencyIsConfigured`, `CandidateAttributeGenerationTests.NumericFailuresAreDiagnosedWithoutInventingFreeNaturals` | A raridade dos extremos não tem número aprovado para testar |
| Q09-05 | Parcial | `CandidateSkillGenerationTests.LegalExtremeAllowsInstinctTenAndReflexesEightAndAllOtherSkillsZero`, `CandidateSkillGenerationTests.CognitivelyIneligibleSkillCannotBeBoughtAndCannotHideARequiredPurchase`, `CandidateSkillGenerationTests.BoundExternalBonusIsIndependentOfThePurchaseBudget`, `GenerationInvariantTests.EveryLevelBuysExactlyItsSkillsAndMasteriesAndNeverPassesMaster` (novo) | Variabilidade de perícias não existe |
| Q09-06 | Parcial | `CandidateMasteryGenerationTests.BuysRankPackagesAtUnitCostAndKeepsArchivedXp`, `CandidateMasteryGenerationTests.ApprovedTrainingIsIndependentOfPurchasesAndHasCanonicalReplay`, `MasteryArchiveTests.NoCommandAwardsProgressBeforeTheCombatIntegration`, `GenerationInvariantTests.EveryLevelBuysExactlyItsSkillsAndMasteriesAndNeverPassesMaster` (novo), `GenerationInvariantTests.TrainingAtMasterLeavesNoRankToBuyInThatGroup` (novo) | Relação entre famílias sem decisão continua desconhecida (`MasteryRelationsTests.UndecidedGroupsStayUnknown`) |
| Q09-07 | Parcial | Cada cláusula na seção [Q09-07](#q09-07-por-cláusula) | "0 real habilitados" vale para campanha sem instalação, não para o catálogo como um todo |
| Q09-08 | Parcial | `CandidateEquipmentGenerationTests.TwoHandedPrimaryAndShieldCannotBeEquippedTogether`, `CandidateEquipmentGenerationTests.AmmunitionAndConsumablesAreBoundToCatalogPinsAndCanStack`, `CandidateEquipmentGenerationTests.UnknownPriceIsRetainedAndCannotSatisfyAnEconomicBudget`, `CandidateEquipmentGenerationTests.ExclusiveOfferCannotBeDuplicatedAndRelicNeverEntersOrdinaryLoadout`, `GenerationInvariantTests.LoadIsAcceptedAtTheExactLimitAndRefusedJustAboveIt` (novo) | Raridade ponderada só no núcleo; estado inicial do item não é escolhido na tela |
| Q09-09 | Parcial | `CandidateCapabilityGenerationTests.IntelligenceAndSlotsAreEnforcedSeparatelyAndUnusedSlotsAreAllowed`, `CandidateCapabilityGenerationTests.GradeZeroStaleRevisionAndManualOnlyAreNeverAutomaticallySelected`, `CandidateCapabilityGenerationTests.PureDemonCannotLearnConventionalVoxEvenIfApparentIdentityIsHuman`, `CandidateIdentityTests.ExceptionalStatesAreUnavailableToOrdinarySelectionEvenWithEvidence`, `CandidateCapabilityGenerationTests.LearnedVoxDistinguishesUnknownCostInsufficientBalanceAndInsufficientVazao`, `CandidateCapabilityGenerationTests.KnownVoxCanRemainInKnowledgeWhenSpeechOrRecitationIsUnavailable`, `GenerationDraftPersistenceTests.HumanRelicBondIsSealedExclusiveAndAtomic` (vínculo nasce sem Liberação), `GenerationDraftPersistenceTests.OrdinaryConfirmedSheetsAreBornWithoutImpositionEvenWhenTheCampaignHasOne` (ficha comum confirmada nasce sem Imposição) | Tudo com catálogo sintético ou piloto; "técnicas desconhecidas sem executor" e "nenhum Eco" não foram relidos cláusula a cláusula. Por isso continua parcial |
| Q09-10 | Parcial | `CandidateResourceInitializationTests.NewCandidateStartsWithFullHpAndAccessibleEnergyOnly`, `CandidateResourceInitializationTests.DeficitsKeepProvenanceWithoutInventingAnatomicalDamageOrEvents`, `CandidateResourceInitializationTests.InjuryDrawRequiresAnAuthorizedPoolAndAnExplicitRecipe`, `GenerationAdministrativeEditTests.IncreasingCapacityNeverRefillsOrResurrects`, `GenerationPlacementTests.PlacementPreservesEncounterHistoryResourcesAndDynamicMap` | Presets de estado ferido não existem: faltam os números |
| Q09-11 | Parcial | `CandidateMechanicalEvaluationTests.EnumeratesNaturalOneTwentyAndCriticalDamageWithRealFloor`, `CandidateUtilityTests.CounterfactualShowsIndirectDamageGainWithoutCountingPrecisionTwice`, `CandidateRefinementTests.ExhaustionIsNotAnImpossibilityAndPreservesTheBestFound`, `GenerationInvariantTests.SoftmaxStaysFiniteAtExtremeTemperaturesAndNeverKeepsAWorseBuild` (novo) | Tudo só no núcleo. O perfil otimizado e o retorno marginal entre categorias não existem |
| Q09-12 | Coberto | `GenerationRandomTests.EachAddressAndVersionFieldChangesTheStream`, `GenerationRandomTests.CandidateAndCategoryStreamsCanBeProcessedInAnyOrder`, `GenerationIntegratedScaleTests.FullSyntheticBuildsAtFourVolumesPreserveBudgetsReplayAndCampaign`, `CandidateBatchTests.CompositeRecipesKeepStableSlotsDespiteReorderingAndPartialFailure`, `CandidateBatchStatisticsTests.TopNPreservesUnselectedAndDoesNotRankPartialValues`, `GenerationInvariantTests.OpenEncounterItsDiceAndTheClockNeverChangeAPreview` (novo) | Os 50 completos usam fichas sintéticas |
| Q09-13 | Coberto | `GenerationNumericDistributionTests.TruncatedNormalHasConditionalMomentsInsteadOfClampedEndpoints`, `GenerationDistributionTests.TwoCategoryStreamsHaveTheExpectedJointFrequencies`, `FiniteConditioningTests.ObservedJointFrequenciesMatchConditionedMasses`, `CandidateBatchStatisticsTests.SummaryUsesMeasuredDenominatorAndDoesNotImputeUnknown`, `CandidateBatchReviewTests.ExportUsesRestrictedProjectionAndEscapesFormulaAndCsvDelimiters`, `GenerationInvariantTests.ARareChoiceHasNoHiddenQuotaInsideABatch` (novo) |  |
| Q09-14 | Parcial | `GenerationTemplateLibraryTests.PublishingANewRevisionNeverReachesOldRevisionsChildrenDraftsOrCharacters`, `GenerationTemplateLibraryTests.CyclesMissingRevisionsAndTemplatesFromAnotherCampaignAreRefusedWithoutWriting`, `CandidateTemplateTests.ChildPinsOldRevisionEvenWhenNewRevisionIsAvailable`, `CandidateTemplateTests.CycleMissingRevisionAndLimitHaveSeparateDiagnostics`, `CandidateDraftTests.AssistedModeNeedsExactApprovalAndNeverMutatesOriginal`, `CandidateDraftTests.UndoRedoRestoreOriginalAndBranchDoNotMutateOtherDrafts` | Regeneração assistida e desfazer têm teste no núcleo e na tela, mas trava de talento e arma ainda não existe. Não existe duplicar personagem, então a recusa de Relíquia duplicada por esse caminho não tem o que testar; o template não tem campo para Relíquia |
| Q09-15 | Parcial | `CandidatePowerIndexTests.ScoreIsParametricAndCanCompareOnlyTheSameExperimentalMechanism`, `CandidatePowerIndexTests.MissingCoverageIsSeparateFromZeroAndBlocksRanking`, `GenerationPowerIndexProjectionTests.ExactGrantReleasesOnlyAllowlistedAggregate`, `GenerationPowerIndexProjectionTests.VisibilityAndForgedScopeNeverAuthorizeAnotherCharacter`, `GenerationInvariantTests.ResistanceWithoutATradeOffNeverLowersAnyDefenseMetric` (novo) | Tudo só no núcleo. Autoridade sobre regras é contrato, sem conta aprovada; pesos do IP não foram calibrados |
| Q09-16 | Parcial | Cada cláusula na seção [Q09-16](#q09-16-por-cláusula) | O log é provado só para erros |
| Q09-17 | Parcial | `ResurgencePeakGenerationTests.PeakHasItsOwnBudgetAndFullUnprotectedStock`, `ResurgencePeakGenerationTests.PreviewPreservesOriginalAcquisitionsNaturalsAndHistoryAsIndependentSnapshot`, `ResurgencePeakGenerationTests.VoluntaryWindowRequiresExplicitExceptionOwnTurnAndFullMovementAction`, `RacialResurgenceCombatTests.GrantRequiresConfirmedHistoryTrueDeathAndPeakBotIntegration` | Só no núcleo; o decremento de integridade depende da fórmula de dano estrutural |
| Q09-18 | Parcial | `generation.spec.ts` (teclado, sessão, reconexão, duas larguras), `generation-real.spec.ts` (da prévia à ficha criada e biblioteca de templates) | O fluxo só com presets não existe. Falta a revisão visual humana |
| Q09-19 | Parcial | `GenerationInvariantTests.RulesNeverReachDatabaseWebOrTheLayersAboveThem` (novo), `GenerationInvariantTests.OpenEncounterItsDiceAndTheClockNeverChangeAPreview` (novo), `CandidatePowerIndexTests.KnowledgeAndTacticsAreNotDimensionsAndLearnedVoxDoesNotMoveTheScore`, `GenerationDraftReplayTests.SealIsRepeatableButRejectsTamperingAndWrongScope` | Tática ainda não existe no código: o que está provado é que não há dimensão para ela nem para conhecimento. Cenários condicionais são da F11 |
| Q09-20 | Parcial | `GenerationIntegratedScaleTests.FullSyntheticBuildsAtFourVolumesPreserveBudgetsReplayAndCampaign`, suíte completa | Falta o ambiente oficial, com o SDK 10.0.405 e PostgreSQL 18 no Windows, e a regressão integral do navegador depois do patch 21 |

Total: 5 cobertos e 15 parciais.

### Q09-07, por cláusula

| Cláusula | Situação | Prova |
|---|---|---|
| Cada gate isolado, desconhecido ou bloqueado, rejeita | Provada com ficha sintética | `CandidateTalentEligibilityTests.EveryGateSeparatelyBlocksAutomaticSelection` |
| Revisão fixada | Provada | `CandidateTalentEligibilityTests.UnknownAndRevisedEvidenceCannotBeBorrowedFromAFormerContext`, `ReviewedStarterTalentTests.AcquiredExactRevisionsApplyOnlyTheirOwnBonusesAndRevocationIsRespected` |
| Dependência em diamante sem custo duplicado, ciclo | Provada | `CandidateTalentGenerationTests.SharedTransitivePrerequisiteIsPurchasedOnceAndExactBudgetIsFilled`, `CandidateTalentEligibilityTests.MissingDependenciesAndCyclesHaveSeparateStableDiagnostics` |
| Insuficiência separada de busca inconclusiva | Provada | `CandidateTalentGenerationTests.ProvesInsufficiencyAndRejectsRequiredExcludedDependency`, `CandidateTalentGenerationTests.BacktrackingEscapesPreferredDeadEndAndSearchLimitStaysInconclusive` |
| Potencial altera o orçamento | Provada | `CandidateTalentGenerationTests.ApprovedPotentialModificationRepairsTheExactBudgetWithNoGeneticReroll` |
| 0 real habilitados | Provada só para campanha sem instalação | `GenerationDraftPersistenceTests.ConfirmationReadinessRebuildsSavedSelectionAndNeverCreatesCharacters`, `CandidateTalentAuthorityTests.PublishedDefinitionWithoutTrustedPolicyCannotFillBudget` |

"0 real habilitados" mistura quatro fatos que precisam ficar separados:

1. **Linha de base histórica: zero.** [02-contratos.md](02-contratos.md) registra 195 talentos e 107 Vox documentais, 0 habilitados. É o retrato do planejamento, e esse texto não foi alterado aqui.
2. **Políticas revisadas no código: 24 talentos, em quatro revisões.** `g09-starter-1` tem DF01, DF06, DF11 e MB01, com autorização autoral nominal de 22/12/2026 ([45-mega1-confirmacao-n1.md](45-mega1-confirmacao-n1.md)). As outras 20 (4, 8 e 8) citam a delegação autoral do mesmo dia ([mega1-expansao-n2.md](mega1-expansao-n2.md), [mega1-n4-contextos.md](mega1-n4-contextos.md), [mega2-puros-n6-talentos.md](mega2-puros-n6-talentos.md)). Todas são experimentais. Este mapa repete o que esses documentos registram; não acrescenta autorização. Outros talentos têm pilotos próprios e ficam fora desta conta.
3. **Instalação e uso: não inferidos.** Nada é instalado sozinho. O mestre instala por ação explícita, e a política só existe depois disso, por campanha (`ReviewedStarterTalentTests.ExactRootsInstallWithoutReplacingOtherContentAndRequireAuthority`). O código não diz se alguma campanha real instalou.
4. **Homologação do catálogo: não concluída.** Os demais talentos e os 107 Vox continuam sem todos os gates, o balanceamento em jogo não foi feito e D09-231 segue Parcial.

### Q09-16, por cláusula

| Cláusula | Situação | Prova |
|---|---|---|
| Confirmação idempotente | Provada | `GenerationConfirmationTests.ConfirmationIsAtomicPrivateAndIdempotentAcrossConcurrentRetries` |
| Revisão antiga recusada, da campanha e do rascunho | Provada | `GenerationDraftReplayTests.UnauthorizedStaleAndCorruptRequestsNeverReachResolver`, `GenerationDraftPersistenceTests.PrivateDraftRevisionReplayConcurrencyAndStalenessDoNotMutateCampaign` |
| Volta atrás com falha forçada na outbox | Provada | `GenerationConfirmationTests.OutboxFailureDuringConfirmationRollsBackEveryWriteAndTheSameCommandCanRetry` força a falha na última escrita; `GenerationConfirmationTests.InvalidSecondCandidateAndDatabaseFailureLeaveNoCanonicalWrites` força no evento, antes dela |
| Relíquia que ficou ocupada | Provada | `GenerationDraftPersistenceTests.HighRelicBatchIsolatesOccupiedUnconsumedSlot` |
| Autorização e campanha | Provada | `GenerationDraftPersistenceTests.PrivateDraftRevisionReplayConcurrencyAndStalenessDoNotMutateCampaign`, `GenerationDraftReplayTests.StoredEnvelopeFromAnotherCampaignCannotBeRelabeled` |
| Rascunho não é NPC | Provada | `GenerationDraftPersistenceTests.ConfirmationReadinessRebuildsSavedSelectionAndNeverCreatesCharacters` |
| Posicionamento sem colisão | Provada | `GenerationPlacementTests.OccupiedBlockedOutOfBoundsAndStalePlacementFailWithoutMutation`, `GenerationConfirmationTests.OptionalPlacementIsAtomicAndIdempotentWithConfirmation` |
| RNG e relógio intactos | Provada | `GenerationConfirmationTests.OptionalPlacementIsAtomicAndIdempotentWithConfirmation` |
| Segredo não vaza pela prévia | Provada | `GenerationQuickPreviewTests.AuthorizationPrecedesRevisionAndRecipeDiagnostics`, `GenerationQuickPreviewTests.InvalidGeneticInputsFailClosedAndDoNotLeakToPlayers` |
| Segredo não vaza pela exportação | Provada no recorte | `CandidateBatchReviewTests.ExportUsesRestrictedProjectionAndEscapesFormulaAndCsvDelimiters` exporta só seis campos. A exportação da tela é outra: só o mestre a alcança (`generation.spec.ts`) e o arquivo leva dados dele, como o estoque verdadeiro. Não é arquivo para jogador |
| Segredo não vaza pela pontuação | Provada, só no núcleo | `GenerationPowerIndexProjectionTests.ExactGrantReleasesOnlyAllowlistedAggregate`, `GenerationPowerIndexProjectionTests.PartialScoreRemainsPrivateEvenWithGrant`, `GenerationPowerIndexProjectionTests.RevocationAndStaleGrantAreDeniedBeforeEvaluation`, `GenerationPowerIndexDisclosureTests.PersistedPolicyBindsCurrentSnapshotWithoutExposingPrivateFields` |
| Segredo não vaza pelo log | Provada para erros | `StabilityTests.FailureCauseHasTypeAndStackButNeverFreeText`. Não há teste que leia o log de um fluxo inteiro do gerador |

## Testes novos desta passagem

Todos em `GenerationInvariantTests.cs`, sobre regra já fechada e sem mudança no produto.

- **Propriedade.** 1.500 receitas aleatórias com seed fixa. Uma conta independente diz se a receita cabe; o gerador precisa aceitar exatamente essas, gastar cada orçamento por inteiro e respeitar todo limite.
- **Fronteira.** Perícias e maestrias de N1 a N10 no motor real. Com dois grupos, N9 fecha os dois em Mestre e N10 é recusado em vez de perder um ponto. Treino em Mestre não deixa rank para comprar. 50 kg com FOR 10 entra, 50,001 kg não.
- **Invariante.** Combate aberto, dado consumido e relógio não mudam a prévia. Regras não alcançam banco nem web. Resistência sem contrapartida não piora nenhuma medida de defesa. Escolha rara não tem cota escondida no lote. A seleção por softmax continua estável em temperaturas extremas.

São amostras com seed fixa, não prova universal.

## O que falta, separado por natureza

**Faltava teste, com regra já fechada: as três lacunas têm teste agora**
- Falha forçada na outbox durante a confirmação do gerador (Q09-16).
- Ficha comum confirmada sem Imposição (Q09-09).
- Conhecimento e tática fora do Índice de Poder (Q09-19).

Isso não muda a contagem: os três grupos seguem parciais pelos outros motivos da tabela.

**Falta programar, com regra já fechada**
- Conjunto de equipamento reutilizável (D09-086).
- Lote composto e cotas exatas na tela (D09-010, 011, 146). O núcleo está pronto.
- Raridade ponderada de equipamento na tela (D09-082, 083, 094), com pesos digitados pelo mestre.
- Prévia do ápice para o mestre, somente leitura (D09-180), sem ativação.

**Falta decisão ou número do Gustavo ou do Leo**
- Arquétipos iniciais e seus pesos (D09-029 a 031, 035, 099). Sem eles não há perfil otimizado (D09-135) nem presets simples (D09-139, 187).
- Variabilidade por categoria além de atributos (D09-006, 143).
- Presets de estoque e de estado ferido (D09-024, 116).
- Pesos e referências do Índice de Poder (D09-169, 170, 195, 225).
- Raridade dos extremos (D09-048).
- Dano estrutural do Ressurgimento (D09-185).
- Catálogo de nomes, idade, altura e peso (D09-198).

**Falta ambiente ou pessoa**
- Suíte no Windows com PostgreSQL 18 e SDK oficial, com autorização do Gustavo.
- Regressão integral do navegador.
- Revisão visual e de usabilidade (D09-232).
- Homologação dos 195 talentos e 107 Vox (D09-231).
