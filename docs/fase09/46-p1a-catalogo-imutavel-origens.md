# P1-A — Catálogo imutável e proveniência de origens

**Estado:** HOMOLOGADA — P1-A REV1, após HF4 REV2 TESTS ONLY e execução integral do escopo de aceite desta fase.
**Baseline final:** HEAD `9f12a43e8a805dfb5c1e74c8d81d88bb532af1d795089b2c8219b3249c0abc06`; 394 arquivos de overlay verificados por SHA-256/tamanho após HF4 REV2.
**Escopo:** somente correção de catálogo de ativos e regressões correspondentes.

## 1. Autoridade e problema reproduzido

A reprodução PostgreSQL P1-A confirmou que `TableRules.Restore` restaurava `Assets` integralmente do checkpoint. Uma importação publicada depois do checkpoint desaparecia, permitindo reutilizar a mesma identidade/revisão com conteúdo adulterado.

Evidência da reprodução REV2:
- 2.364 testes .NET/PG executados.
- 2.363 aprovados, 1 falha intencional P1-A, zero skips.
- Falhas agregadas para `ItemModel`, `ManifestationDefinition` e `PropertyDefinition`.
- V1/A desapareceu; V1/B adulterada foi aceita; a reimportação de V1/A passou a conflitar.
- V0, pins/instâncias anteriores, recibo, auditoria, reconexão e V2 passaram.

Evidência ZIP: `evidencias-20261224-005135113.zip`, SHA-256 `ccc8052594ef7e99a92155fa6032060d33760db20efd58670df38ea19daf8b5c`.

Fontes normativas:
- `Dualidade_Codex/04_CATALOGO_E_IMPORTACAO.md:43-45`: recuperação de fonte histórica não concede acesso, uso ou consentimento; revisões importadas são imutáveis.
- `Dualidade_Codex/00_CONTRATO_E_ROADMAP.md:55`: revisões imutáveis por encontro, mudanças ordinárias com efeito futuro e proibição de reescrever dados passados.
- `docs/catalog-format.md:9-11`: `Assets/ImportCatalog`, validação e conflito de revisão; `:122`: instâncias antigas permanecem fixadas à revisão usada.
- `docs/decisions/0028-l10-excecoes-arbitragem.md:17`: correção restaura `Assets.History` do snapshot, mas preserva a auditoria append-only atual.
- `AssetEngine.SaveSoul` já fixa `CharacterId` e `FrederickException`; `SaveRelic` já fixa `OriginalSoulId` e `MaximumIntegrity`. O arquivo de origens estende a sobrevivência desses mesmos campos à correção, sem criar identidade nova.

## 2. Decisão arquitetural implementada

Separar **catálogo publicado/proveniência** de **fontes ativas e estado de gameplay**.

### Sobrevive à correção
- União exata de `Assets.Catalog` do checkpoint e do estado atual.
- `AssetState.CatalogOrigins`: arquivo privado de referências históricas de origem.
- Identidade de origem de Relic/Soul necessária para manter os pins já existentes.

### Volta ao checkpoint
- `Souls`, `Techniques`, `Ownership`, `Relics`, `Bonds`.
- `Items`, `Entities`, `Properties`.
- `Instances`, `Scopes` e pins de gameplay.
- `Conquests` e `Assets.History`.

`CampaignState.Audit`, recibos e `invalidatedCommands` continuam sob o fluxo transacional existente; não são apagados nem reescritos.

### Proveniência não é autorização

`CatalogOrigins` não contém Technique ativa, Relic ativa, ownership, bond, consentimento ou permissão. Não é aceito no payload público `AssetCatalog`. É gerado pelo servidor e fica dentro do estado privado do GM.

- Técnica: arquiva somente o ID, pois a implementação existente não fixa os demais campos de `Technique` como identidade.
- Relíquia: arquiva ID, `OriginalSoulId` e `MaximumIntegrity`, exatamente os campos já fixados por `SaveRelic`.
- Alma original de Relic: arquiva ID e `FrederickException`; `CharacterId` deve continuar nulo, conforme o contrato existente de Relic.

`TechniqueOriginRules.CanUse`, `TechniqueAccess`, `RelicBindingRules`, ownership, bonds, consentimento e `AssetProjection` continuam consultando apenas fontes ativas. O arquivo histórico não torna a definição utilizável.

### Importação

- Mesma chave `(Id, Version)` e conteúdo idêntico já publicado: idempotente, mesmo se a fonte ativa foi removida por correção.
- Mesma chave com conteúdo diferente: `catalog_revision_conflict`.
- Nova versão: exige a fonte ativa; técnica exige também ownership válido.
- Referência histórica arquivada não basta para publicar uma nova versão.

### Restauração sem normalização

`AssetCatalogRules.MergePublished` une revisões já publicadas por chave e compara o conteúdo serializado exato. Não chama `Import`, não recalcula integridade default, não re-resolve herança e não normaliza payload histórico. Divergência na mesma revisão falha fechada.

### Identidades após correção

- `SaveSoul` continua permitindo alterações de campos mutáveis, mas impede reutilizar a identidade arquivada com `CharacterId`/`FrederickException` incompatíveis.
- `SaveRelic` continua permitindo campos mutáveis, mas impede reutilizar o ID com `OriginalSoulId`/`MaximumIntegrity` incompatíveis.
- Técnica pode ser reconstituída pelo GM com o mesmo ID; isso não restaura ownership. Ownership precisa ser concedido explicitamente.

### Legado sem metadados recuperáveis

Se uma campanha anterior já contém uma definição histórica cujo Technique/Relic de origem foi perdido antes deste arquivo existir, o sistema preserva a referência por ID. Quando não há dados suficientes para provar a identidade antiga de Relic/Soul, a referência fica incompleta e a reativação com o mesmo ID falha fechada. Um novo ID de origem e uma nova revisão podem ser usados após decisão/ação legítima do GM. Não se inventa conteúdo ausente.

## 3. Mudanças de código

- `src/Dualidade.Domain/Assets.cs`: records opcionais de proveniência em `AssetState`; campo omitido quando nulo para compatibilidade JSON.
- `src/Dualidade.Rules/AssetCatalogOriginRules.cs`: captura, união, preservação e validação de referências históricas.
- `src/Dualidade.Rules/AssetCatalogRules.cs`: `MergePublished`, união exata sem normalização.
- `src/Dualidade.Rules/TableRules.cs`: preserva catálogo/proveniência e restaura o restante de `Assets` do checkpoint; versão `table-2`.
- `src/Dualidade.Rules/AssetEngine.cs`: valida fontes somente para novas revisões; grava arquivo de origens; mantém pins de identidade de Soul/Relic; versão `assets-4`.
- `src/Dualidade.Application/TableCommands.cs`: traduz conflitos de restauração em erro de domínio, sem mutação parcial.
- Testes: regressão PostgreSQL P1-A, origens post-checkpoint, projeção sem acesso, reimportação, V1/B, V2, identidade de Soul/Relic, pins, recibos/auditoria e preservação de payload histórico.

## 4. Testes de aceite e cobertura

1. Regressão genérica REV2: V1/A item/manifestação/propriedade permanece; V1/B conflita; V2 legítima é aceita.
2. SaveSoul/SaveTechnique/AssignTechnique e SaveSoul/SaveRelic depois do checkpoint; catálogo importa V1.
3. Correção e reconexão: catálogo e referências de origem permanecem; fontes ativas, ownership, relics, souls, bonds, scopes, pins e instâncias pós-checkpoint voltam ao snapshot.
4. Arquivo de técnica/relic/soul presente, sem fontes ativas e sem acesso do jogador.
5. Reimportação idêntica V1/A idempotente; V1/B conflita sem receipt/mutação.
6. V2 com fonte ausente é recusada; V2 com fonte reconstituída legitimamente é aceita.
7. Reativação de Soul/Relic com identidade divergente é recusada; identidade igual pode ser reconstituída por comando explícito.
8. Relic não pode ser usada sem bond/consentimento explícito.
9. Scope V1 permanece fixado em V1 após publicar V2; novo scope fixa V2; instâncias V1/V2 coexistem com versões corretas.
10. Recibos, audit append-only e `invalidatedCommands` preservados; replay do comando original devolve recibo original sem nova mutação.
11. `AssetState` antigo sem `CatalogOrigins` continua desserializável e o campo nulo não é serializado.
12. `MergePublished` preserva payload histórico exato e recusa conteúdo divergente na mesma revisão.
13. Referência legada incompleta não permite reativar Soul/Relic por identidade presumida; uma fonte já ativa continua sujeita aos pins existentes.

## 5. Compatibilidade e limites

- Nenhuma migration SQL.
- Nenhuma alteração de schema PostgreSQL.
- Campo JSON opcional omitido quando nulo.
- Migrações 001–008 e checksums não são tocados.
- Nenhuma mudança de ownership, consentimento, acesso, uso, combate ou regra de origem.
- Nenhuma alteração em C2, B, P1-B, P1-C ou P2.
- `Assets.History` continua restaurável conforme ADR0028; auditoria e recibos permanecem append-only/transacionais.
- `Apply-And-Verify.ps1`, `Audit-Candidate.ps1` e `Probe-Postgres.mjs` permanecem byte-idênticos ao HF4 homologado.
- A execução oficial HF4 REV2 cobriu 54/54 testes Chromium headless em três specs (`sheets`, `generation`, `generation-real`). Naquele checkpoint, a rodada integral dos 16 specs ainda estava pendente; ela foi concluída posteriormente na HF1 Kotwica, com 124/124 em todos os 16 specs (ver §8.2–8.3).

## 6. Segurança operacional

- A rodada HF4 REV2 executou .NET/PG no banco descartável `dualidade_test_g09qa_utf8`, UTF8, validado pelo probe. Nenhuma campanha real foi alterada.
- Campanha descartável criada pelo teste com ID aleatório.
- Nenhuma alteração de campanha real.
- Não fechar o PowerShell do PostgreSQL.
- Sem SQL manual de autoridade; o teste usa `CampaignService`/`CampaignStore` e fixture transacional descartável.
- Sem stage, commit, push, deploy ou migration.
- Na homologação HF4 REV2: pré-auditoria do ZIP, SHA, manifesto 7/7 e BASE394/394; conferência independente dos 394 hashes finais.
- Rodada HF4 REV2 executada somente após `Audit-Candidate` PASS; aplicação e verificação terminaram em EXIT0.
- Parar na primeira falha inesperada; não corrigir manualmente nem rerodar sem novo pacote.


## 7. Homologação formal — HF4 REV2 (24/12/2026)

**P1-A REV1 está HOMOLOGADA.** A Dot executou o pacote `Dualidade_G09_P1A_AssetCatalogCorrection_REV1_HF4_REV2_PublicCheckpoint_TESTS_ONLY.zip`, SHA-256 `5c589da12440cdb6a12e96dbbee3fcd8e3796f53600f208e5e53b2d59152bb09`, com BASE pós-HF3 REV2 de 394/394 overlays e alteração estritamente de teste em `TableTransactionTests.cs`.

Evidência final: `evidencias-HF4-REV2-20261224-040409545.zip`, 1.578.405 bytes, SHA-256 `6054b9737d4e414171b86dacd791dec29e4651c2b1383fbbeec55839364dedd5`.

Resultados:
- .NET/PG: 2.367/2.367 aprovados, zero falhas e zero skips.
- Testes documentais Node: 28/28 aprovados.
- Web/Node: 76/76 aprovados.
- Chromium headless: 54/54 aprovados em três specs.
- Total agregado: 2.525/2.525 aprovados, zero falhas e zero skips.
- Build: 8,16 s, zero warnings e zero errors.
- Formatter, lint, build web, `git diff --check` e índice Git vazio: PASS.
- Benchmark sintético de 1.000: 444,117 ms (medição de benchmark, não SLO ou pico de memória).
- Os 394 hashes/tamanhos finais foram comparados independentemente com BASE+overlay HF4 REV2, sem divergências.
- Banco selecionado: `dualidade_test_g09qa_utf8`, encoding UTF8.
- HEAD preservado; nenhum stage, commit, push, deploy ou migration.

Os quatro testes P1-A específicos aparecem como `Passed` no TRX:
1. `P1A_AssetCatalogRevisionsSurviveGameplayCorrectionAndReconnect`.
2. `P1A_IncompleteLegacyOriginCannotBeReactivatedByGuessingIdentity`.
3. `P1A_MergePublishedPreservesHistoricalPayloadWithoutReNormalization`.
4. `P1A_CatalogOriginsRemainHistoricalAcrossSafeCorrectionWithoutGrantingAccess`.

### 7.1. Ciclo público do checkpoint e barreira L08

Não existe checkpoint automático para cada revisão. O teste prova que a revisão de origem ainda não está listada imediatamente após `SaveRelic`. O comando público reversível `SaveTechnique`, executado depois, materializa o snapshot do estado anterior. `TableCheckpoints` lista exatamente a revisão, ação `Assets` e ator GM; `ReadCheckpoint` retorna a mesma revisão e snapshot contendo as fontes protegidas originais (`Souls`, `Technique`, `Ownership`, `Relic`), sem catálogo V1, bond ou scope posterior.

A tentativa negativa de `TableAction.Correct` para checkpoint 0 depois de criar fontes continua falhando com `relic_access_correction_barrier`, sem mutação ou recibo. O fluxo legítimo de correção continua restrito a um checkpoint que contém os fatos protegidos. Nenhum código de checkpoint ou barreira L08 foi alterado no HF4 REV2.

### 7.2. Limite exato da fixture `archiveOnly`

`archiveOnly` é somente uma fixture sintética de QA, seedada em campanha PostgreSQL descartável para representar um estado legado com catálogo e `CatalogOrigins`, mas sem fontes ativas. Não é fluxo de restauração, não é comando de remoção de fontes e não prova uma rota lícita para apagar Souls, Ownership, Techniques ou Relics.

Antes de qualquer reconstituição, a fixture prova:
- V1/A idêntica pode ser reimportada idempotentemente, sem recriar fontes.
- V1/B divergente conflita (`catalog_revision_conflict`), sem mutação ou recibo.
- Um `ItemModel` independente pode ser importado; o histórico não bloqueia conteúdo não relacionado.
- Tentativas reais de `RecordManifestation` para Técnica V1 e Relíquia V1 são recusadas com `manifestation_access_denied`, atomicamente e sem recibo.
- A publicação V2 sem fonte continua recusada; reconstituição explícita e consentimento continuam necessários.

`CatalogOrigins` é somente proveniência histórica privada. Nunca concede existência de fonte ativa, ownership, bond, consentimento, conhecimento ou autorização de uso. A barreira L08 permanece íntegra.

## 8. Documentação relacionada e etapas seguintes

Este documento permanece a referência de homologação de P1-A. C1 (orçamento N+1) possui homologação independente anterior, registrada no checkpoint Fase 09 e no Caderno §143; não confundir seu HF4 TESTS ONLY (2.521/2.521, 386/386) com a HF4 REV2 de P1-A descrita neste documento. Os resultados posteriores de P1-B/P1-C são registrados aqui apenas para manter a trilha transversal; não alteram o escopo, as conclusões ou as barreiras de P1-A/L08.

### 8.1. P1-B — correção de empate nas manobras e Kotwica

**Execução verde; aguardando homologação formal.** O fix de produção já aplicado na baseline é `src/Dualidade.Rules/CombatManeuvers.cs`, SHA-256 `8142a057ce40704c8e9dd2d78eae1e375b89b022dbd8685bd90267e6022408f1` / 9.489 bytes. A regra é restrita às disputas reais dado×dado das manobras: em empate de totais, ambos rerrolam até que um lado vença. Não estender para CD fixa, Bloqueio, iniciativa ou proteção anatômica.

A HF1 Kotwica é exclusivamente TESTS ONLY e altera `src/Dualidade.Tests/RacialArsenalHf1AdditionalTests.cs`, SHA-256 `09248677b6226a4642f0991d1a489432f490eae504620c0ab866d2410eb8711a` / 4.071 bytes. O teste mantém a escolha defensiva Strength após o compromisso, força Strength diferente de Speed, usa empate 10/10 seguido de vitória do defensor 10/11, registra os quatro dados, confirma ausência de deslocamento, uma reação, ação principal consumida uma vez e nenhuma cobrança adicional de Energy. O teste anterior das nove manobras permanece em `src/Dualidade.Tests/CombatManeuverTieTests.cs`, SHA `25c27b8ba68184b3ff274920ecd6494ad7ea10f27a2e22fb324e8686e23bda12` / 14.005 bytes.

### 8.2. P1-C — Chromium integral

**Execução verde; aguardando homologação formal.** Todos os 16 spec files Chromium headless passaram: 124/124, zero falhas, skips ou flakes. A execução ocorreu no mesmo checkpoint HF1, sem filtrar specs.

### 8.3. Evidência final conjunta P1-B/P1-C — 24/12/2026

- Pacote HF1: `Dualidade_G09_P1B_KotwicaTieFixture_HF1_TESTS_ONLY.zip`, 42,111 bytes, SHA-256 `17b4e88581267c000167231774f0185ed1198a6631a4ad45224968591b749192`; CRC e manifesto 9/9.
- Evidência: `evidencias-P1B-KOTWICA-HF1-20261224-062825264.zip`, 1,565,194 bytes, SHA-256 `6f7e08967098a0871acb56091b20e8198c08614412cf3d6a4f210cb3853fe318`; CRC e 28 entradas conferidos.
- .NET/PG 2.381/2.381; Node documental 28/28; Node web 76/76; Chromium 124/124 em 16 specs. Total oficial **2.609/2.609 únicos**, zero falhas/skips/flakes. O teste direcionado Kotwica 1/1 foi adicional e não foi contado novamente.
- Build 5,41 s, zero warnings/errors; formatter, web build/lint e `git diff --check` PASS; índice vazio; HEAD preservado. Banco QA `dualidade_test_g09qa_utf8`, UTF8; PostgreSQL original PID1724/porta54329 preservado; benchmark sintético de 1.000 = 441,338 ms.
- Overlay HF1 naquele checkpoint: 396/396 hashes/tamanhos e pins/guards 14/14 conferidos independentemente. Sem stage, commit, push ou deploy.

**Status de aceite:** P1-A e C1 continuam formalmente homologadas. P1-B/P1-C estão tecnicamente verdes e aguardam homologação formal explícita; este registro não antecipa a aprovação do diretor. P2-B permanece a primeira reprodução TESTS ONLY posterior; P2-A tem contrato normativo recuperado na ADR 0004 linha 15 e aguarda somente reprodução técnica, sem decisão autoral pendente. C2 permanece pendente e o grafo B permanece bloqueado.

### 8.4. C1 — homologação independente já concluída

**C1 — orçamento N+1 — está FORMALMENTE HOMOLOGADA.** HF4 TESTS ONLY `Dualidade_G09-MEGA2_MasteryBudgetC1_HF4_TESTS_ONLY.zip`, 54.032 bytes, SHA-256 `bfc3f06a2b22366aafe45b3e6266fa8576f5041c0f28d587405299e2f77c1d26`; evidência `evidencias-20261223-232652608.zip`, 1.572.357 bytes, SHA-256 `e4325f2ea1ff2ce1d94120b2a54441ce0ba2c23570f261c3a71b50cf643c8d25`.

.NET/PG 2.363/2.363 + Node documental 28/28 + Node web 76/76 + Chromium 54/54 = **2.521/2.521**, zero falhas/skips; overlay 386/386. Este é um recorte separado de P1-A/HF4 REV2 (2.525/2.525, 394/394) e de P1-C/HF1 (124/124 em 16 specs). C1 não deve ser reaplicada ou reaberta.

### 8.5. P2 — continuidade de reprodução

P2-B permanece a próxima reprodução TESTS ONLY após a homologação formal P1-B/P1-C e aplicação documental. P2-A tem fonte normativa recuperada em `docs/decisions/0004-resources-rest-health.md:15`; sua reprodução técnica V1 idêntica/divergente, V2 legítima, lock de encontro e visibilidade está planejada separadamente. Nenhuma delas autoriza alteração de produção neste pacote documental.

### 8.6. Sincronização documental REV2 — Codex tracked e overlay final

A evidência HF1 P1-B/P1-C acima registra o checkpoint histórico BASE396/396. A sincronização documental REV2 preserva esses 396 caminhos e acrescenta `Dualidade_Codex/01_REGRAS_NORMATIVAS.md`, tracked no HEAD e limpo antes da aplicação, como caminho adicional. O gate exige mode `100644`, stage `0`, blob Git SHA-256 `adf5903281dbefc81f3cb25f30d65b81f4f5f52ced78ef32c42f827339b1aa2b`, preimage SHA-256 `a9aeb2e11a8ffabb80177b1b54df164b4b624577f81af651d394fa5952e101f7` / 54.147 bytes e status pré-aplicação limpo. O arquivo não é ignorado.

Depois da aplicação dos quatro documentos pertencentes à BASE396 e do Codex, o overlay/status esperado é **397/397 = 396 BASE + 1 Codex**. O diff do Codex permanece restrito à linha 156; §§154/162 e Block/Bloqueio linhas 109/118/120 permanecem byte-idênticos. O índice stage 0 não é alterado: nenhum `git add`, staging, commit, push ou deploy.
