# Fase 08 — encerramento definitivo aprovado

Gustavo (diretor/CEO) aprovou expressamente L11-QA-HF1 após auditoria independente de Leonardo (CTO), sem defeito bloqueante ou necessidade de HF2. **Fase08 tecnicamente encerrada:1203 .NET/PostgreSQL +20 Node +86 Chromium =1309 aprovados, zero falhas/pulos, exit0,510,79s.** Os388 hashes funcionais homologados permanecem preservados. Consolidação local, push da branch de desenvolvimento, integração e push da main e checkpoint definitivo autorizados; sem deploy manual, force push, exclusão de branches ou implementação da Fase09.

[Encerramento e pendências](fase-08-encerramento.md) é a referência atual. Os registros abaixo são históricos; suas restrições operacionais incompatíveis foram superadas por este aceite. Conteúdo reservado continua excluído. Fase09 aguarda GO de implementação do diretor; sua preparação documental está autorizada após a consolidação integral da08.

## Registros históricos preservados

## L11-QA-HF1 — candidato final ao encerramento técnico da Fase08

1203 .NET/PostgreSQL +20 Node +86 Chromium =1309 aprovados, zero falhas/pulos, exit0;510,79s. Dois testes PostgreSQL novos e uma regressão direta ampliada. Produção intacta em relação ao QA FINAL;388 hashes funcionais conferidos. [Relatório HF1](l11-qa-hf1-relatorio.md). Sem stage/commit/push/deploy/Fase09; aceite reservado ao diretor.

## Extensão L11-QA FINAL

Regressões novas: L11QaCatalogTests (histórico imutável, seleção explícita, autorização operacional, legado sem memória, correção/grants, concorrência/outbox e paridade do comando); RacialResurgenceTests (gatilhos distintos, oportunidade compartilhada e ativação bloqueada); sheets.spec.ts (API direta de gates e diagnóstico sem JSON). Resultado final QA:1201 .NET/PostgreSQL +20 Node +86 Chromium =1307 aprovados, zero falhas/pulos, exit0; cobertura numérica anterior preservada, sem substituir casos isolados por testes genéricos.

# Fase 08 — regressões X08 candidatas

Contrato: docs/planejamento-fase-08.md, X08-01 a X08-15. Cobertura por composição é explicitada; nenhuma linha representa teste universal de todos os adaptadores. Resultado observado: suíte final L11 aprovada,1201 .NET/PostgreSQL,20 Node e86 Chromium; zero falhas/pulos, exit0.

| Caso | Dimensão | Teste exato | Camada / limite |
|---|---|---|---|
| X08-01 | atomicidade | [L11CatalogImportTests.cs](../src/Dualidade.Tests/L11CatalogImportTests.cs): DryRunAndConfirmationRevalidateAuthorityRevisionConcurrencyAndOutbox | PostgreSQL; dez reenvios, outbox e prévia |
| X08-02 | pausa | [TableRulesTests.cs](../src/Dualidade.Tests/TableRulesTests.cs): PausePreservesPendingAttackAndBlocksCostsClockAndNavigationUntilResume | unitária composta |
| X08-03 | reconexão | [TrwanieTransactionTests.cs](../src/Dualidade.Tests/TrwanieTransactionTests.cs): TrwaniePreviewRollbackConcurrentReplayReconnectAndP07SourceRemovalAreAtomic | PostgreSQL |
| X08-04 | correção | [TableTransactionTests.cs](../src/Dualidade.Tests/TableTransactionTests.cs): M006_CorrectionPreviewDependenciesConcurrencyReplayAndPermissionBarrierAreTransactional | PostgreSQL; HF1 acrescenta barreira administrativa com checkpoint existente e correção permitida em L11Hf1CheckpointTests.cs (nomes e alcance abaixo) |
| X08-05 | revisões | [AssetTests.cs](../src/Dualidade.Tests/AssetTests.cs): P008_CatalogRevisionsStayPinnedForActiveAndNextInstancesInScope | unitária, v2 e instâncias v1; HF1 acrescenta imutabilidade de talentos após Restore/correção/reconexão (abaixo) |
| X08-06 | visão autorizada | [CatalogIntegrationTests.cs](../src/Dualidade.Tests/CatalogIntegrationTests.cs): DraftImportEvidenceProjectionAndAcquisitionRemainSeparateAcrossTransactions | PostgreSQL |
| X08-07 | impacto/origem | [TrwanieTests.cs](../src/Dualidade.Tests/TrwanieTests.cs): D07_Aggregate750OncePreservesIndividualImpactAndAnatomyWithoutAttributingOverkill | unitária composta |
| X08-08 | relógio | [HartowanieCombatTests.cs](../src/Dualidade.Tests/HartowanieCombatTests.cs): StoredHartowanieRoundTripsAndChargesOnRealGlobalBoundaryNotExtraTurn | unitária composta |
| X08-09 | acesso dinâmico | [AssetTests.cs](../src/Dualidade.Tests/AssetTests.cs): ConsentWithdrawalDoesNotEndActiveDependentManifestation | unitária; demais fins dependem da definição |
| X08-10 | arena/equipamento | [ArenaExecutionTests.cs](../src/Dualidade.Tests/ArenaExecutionTests.cs): N009_TargetMovedDuringReactionNeedsNewConsentAndNeverSpendsInvalidAttack | unitária e arena.spec.ts; casos de ocupação separados |
| X08-11 | limites numéricos | [HartowanieFixtureTests.cs](../src/Dualidade.Tests/HartowanieFixtureTests.cs): R016_R018_MasterThresholdIsStrict | isolado parametrizado; demais limites em suites Energy/Numbers |
| X08-12 | Eco | [L10ExceptionTests.cs](../src/Dualidade.Tests/L10ExceptionTests.cs): R004PureAmbientCriticalCannotGenerateEchoOrCreditPersonalEnergy | isolado com combate; Vox/Strahl em casos próprios |
| X08-13 | Avatar/teto | [AvatarAcquisitionTests.cs](../src/Dualidade.Tests/AvatarAcquisitionTests.cs): ExplicitAcquisitionUnlocksOnlyTheExistingClassCap | unitária parametrizada |
| X08-14 | Avatar sem bônus | [AvatarAcquisitionTests.cs](../src/Dualidade.Tests/AvatarAcquisitionTests.cs): MortalHybridKeepsOriginStageAndExplicitLaterMoment | unitária; exclusões em UnknownAndExcludedOriginsCannotAcquireCondition |
| X08-15 | identidade/sigilo | [AvatarAcquisitionTests.cs](../src/Dualidade.Tests/AvatarAcquisitionTests.cs): AvatarAcquisitionIsPrivateAtomicIrreversibleAndIdempotent | PostgreSQL; aquisição e projeção |

## Extensão L11-QA-HF1 — X08-04/X08-05

- X08-04: [L11Hf1CheckpointTests.cs](../src/Dualidade.Tests/L11Hf1CheckpointTests.cs), PublishedRevisionIsAnAdministrativeBarrierEvenWhenEarlierCheckpointExists, comprova checkpoint real, pausa segura, exclusão da listagem e correction_barrier na prévia/confirmação, sem mutação/recibo. PermittedCorrectionPreservesPublishedRevisionsAndArchivedConflictAfterReconnect comprova correção permitida, falha de outbox atômica, auditoria/recibos/retry e reload por serviço reconectado.
- X08-05: os mesmos casos preservam catálogo/histórico/autorizações; v2 adulterada é recusada tanto vigente quanto arquivada após v3. [L11QaCatalogTests.cs](../src/Dualidade.Tests/L11QaCatalogTests.cs), SnapshotCorrectionKeepsCurrentHistoryAuthorizationsAndRevokedPermissions, agora exige catalog_revision_conflict após Restore e preserva conteúdo original, histórico, autorização não vazia, flag e revogação de acesso.

Sete testes focados aprovados, sem falhas/pulos; 1203 .NET/PostgreSQL +20 Node +86 Chromium =1309 aprovados, zero falhas/pulos, exit0. Limite: fixtures sintéticas de talentos, sem habilitar conteúdo real ou atravessar barreiras administrativas. [Relatório HF1](l11-qa-hf1-relatorio.md).
