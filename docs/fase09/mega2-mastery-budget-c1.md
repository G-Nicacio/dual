# C1 — Orçamento N+1 de maestria e versionamento de geração

**Status: candidato para revisão; ainda não aplicado nem homologado.** Baseline: etapa A ContinuityCorrections, 2.490 testes / 381 caminhos, HEAD `9f12a43e8a805dfb5c1e74c8d81d88bb532af1d795089b2c8219b3249c0abc06`. Fonte autoral: Caderno §§136–137 e aprovação de ML-P11; histórico anterior §135 não é regra vigente.

## 1. Decisões autorais que este pacote implementa

- Orçamento natural de maestria: `N+1`; nível 1 tem 2 pontos e cada nível acrescenta 1 (nível 10 tem 11).
- Somente `PurchasedPoints` consome orçamento. Rank adquirido por aprendizado natural e rank concedido pelo GM não consomem pontos.
- Investimento histórico acima do novo teto permanece válido e não é removido, mas somente até o máximo historicamente possível no nível atual pela regra anterior: `3 + 2*(N-1)` (equivalente a `2N+1`). Esse valor é apenas um teto de compatibilidade/validação, não o orçamento atual nem permissão para gastar novamente. `PurchasedPoints` acima desse máximo é estado impossível sob a regra anterior e deve ser rejeitado.
- Compra nova custa exatamente um ponto por rank. Uma campanha cujo vetor histórico de custos não seja `[0,1,1,1,1,1]` mantém esse vetor e todos os `PurchasedPoints` já registrados sem migração; porém, qualquer compra nova é bloqueada com `mastery_cost_policy_incompatible`, mesmo que o degrau solicitado custe 1 ou o custo configurado caiba no orçamento. O GM pode adotar explicitamente o vetor unitário pela ação de configuração de custos da campanha, com motivo; o sistema nunca altera a configuração automaticamente.
- Não exigir `PurchasedPoints == Rank`: custos históricos podem ser não unitários e ranks podem ter origem em concessão ou aprendizado.
- Os outros três orçamentos (atributos, perícias e talentos) permanecem com as regras atuais; C1 não os afrouxa.

## 2. Contrato de ficha histórica

`SheetRules.Spent(sheet).Masteries` continua sendo a soma de `MasteryProgress.PurchasedPoints`. Esse campo persistido é a evidência de investimento pago; nunca derivar gasto de `Rank`, `Experience`, treino ou concessão GM.

`SheetRules.Validate` deve aceitar uma ficha existente com `Spent.Masteries > Budget.Masteries`, desde que o excesso esteja registrado em `PurchasedPoints` e não ultrapasse o teto histórico anterior `3 + 2*(N-1)`. O teto antigo é derivado da implementação anterior (`3+2(N−1)`), usado exclusivamente para distinguir legado plausível de um estado impossível; não é o orçamento vigente. Acima dele, retornar `budget_exceeded`. Não reembolsar, reclassificar, truncar, resetar rank ou alterar custos históricos. Os orçamentos de atributos/perícias/talentos continuam não excedíveis.

`FinishAllocation` mantém igualdade exata para atributos, perícias e talentos. Para maestria, gasto registrado `>=` orçamento satisfaz a alocação, incluindo o excesso legado. A ficha acima do teto não fica presa para sempre em alocação pendente após subir de nível.

`BuyMastery` primeiro valida o vetor configurado. Vetor malformado continua retornando `invalid_mastery_policy`. Se qualquer custo de rank 1–5 for diferente de 1, retorna `mastery_cost_policy_incompatible` para toda compra nova, sem alterar rank, XP, `PurchasedPoints`, estado, evento ou recibo. Isso vale mesmo quando o degrau solicitado individualmente custa 1 ou quando o custo não unitário caberia no saldo. O vetor histórico permanece intacto. A adoção de `[0,1,1,1,1,1]` exige ação explícita do GM na configuração da campanha, com motivo; só então compras novas são permitidas. Sob vetor unitário, a compra só pode ser confirmada se `spent + quantidade de ranks comprados <= N+1`; caso não caiba, retorna `budget_exceeded` sem mutação. Não inferir pontos pelo rank nem migrar os ledgers existentes.

Concessão GM (`GrantMastery`) e aprendizado não aumentam `PurchasedPoints`. Uma ficha pode ter rank maior que pontos comprados; isso é válido e não deve ser “corrigido”.

## 3. Geração nova permanece estrita

`CandidateMasteryGeneration` continua rejeitando histórico acima do novo orçamento; `CandidateFoundation.Bind` e `CandidateCanonicalSheet` continuam exigindo gasto exatamente igual ao orçamento para candidatos novos. Não converter uma ficha real histórica acima do teto em orçamento grátis de geração. Não alterar sampler, importação, promoção MT ou N7–10.

`GenerationAdministrativeEdit` pode editar atributos/perícias de uma ficha legada se passar seus gates, mas preserva integralmente os quatro gastos e não transforma o excedente em investimento novo.

## 4. Versionamento sem alterar seeds alheias

`SheetRules.Version` identifica a regra de ficha/evento para auditoria e muda para `sheets-4-mastery-budget-n-plus-one`. Para não alterar a sequência determinística de atributos, raças, perícias, talentos ou outras categorias, os geradores continuam usando `SheetRules.GenerationSeedVersion = sheets-3-milestones`. A versão específica do orçamento é `MasteryBudgetVersion = mastery-budget-n-plus-one-v1`.

Prévia nova, rascunho quick e replay novo carregam a versão específica. O `GenerationQuickDraftRequest` precisa apresentar a versão atual para salvar. Rascunhos antigos sem esse campo continuam legíveis e aparecem como `mastery_budget_version_changed`, mas são somente leitura: não podem ser salvos, revalidados, copiados como revisão, regenerados ou confirmados com conteúdo inferido. A UI deve exibir o snapshot histórico, desabilitar seus controles e orientar uma nova prévia; nomes, favoritos e pins não são herdados automaticamente.

`GenerationReplaySnapshot` aceita decode de snapshots históricos sem a versão, mas não permite encode/rebuild sem a versão atual; a falha deve ser explícita `generation_replay_mastery_budget_version_invalid`. O fingerprint do candidato continua incluindo o orçamento numérico, de modo que um replay antigo não passa como conteúdo atual.

Não alterar `GenerationQuickPreview.Version`, `GenerationSeed.CurrentAlgorithmVersion` ou a seed global de geração por causa do orçamento. Não fazer mutação on-read nem migrar snapshots históricos.

## 5. UI da ficha

A linha de maestrias mostra disponível como `max(0, budget−spent)`. Se `spent > budget`, exibe o excedente legado baseado em `PurchasedPoints`. A compra de maestria fica desabilitada quando não há saldo ou quando o vetor de custos da campanha não é unitário. Neste segundo caso, a UI exibe a configuração histórica preservada e orienta o GM a registrar explicitamente `[0,1,1,1,1,1]` no editor de dados da campanha para adotar a regra vigente; nenhuma política ou ledger é alterado automaticamente. Isso não desabilita alocação de atributos, perícias ou talentos.

## 6. Fora do escopo (C2 e etapas posteriores)

C1 não altera `MasteryProgress.Experience`, `GrantXP`, `BuyMastery`/`GrantMastery` quanto ao reset de XP, `CombatTurns.End`, `CombatPanel`, Analytics, estatísticas de combate, participação ou recompensa de luta. O XP inteiro legado ainda não foi arquivado pelo código candidato; essa é a entrega C2. Nenhum percentual é concedido operacionalmente nesta fase.

C2 tem decisão autoral aprovada: arquivar o inteiro legado sem conversão, iniciar novo progresso em 0,00%, preservar ranks e PurchasedPoints, e impedir compra/concessão de apagar o arquivo. A implementação C2 é separada e pendente.

## 7. Arquivos/contratos esperados no candidato

- Regras: `SheetRules.cs` (budget, validação, compra, FinishAllocation e versão de evento/seed).
- Geração/replay: `GenerationQuickPreview.cs`, `GenerationQuickDrafts.cs`, `GenerationQuickConfirmationReadiness.cs`, `GenerationStarterConfirmation.cs`, `GenerationDraftReplay.cs`; `CandidateMasteryGeneration`, `CandidateFoundation` e `CandidateCanonicalSheet` mantêm gates estritos.
- UI: `SheetEditor.tsx`, `GenerationPanel.tsx`, `generationReview.ts`.
- Testes: `SheetTests`, `SheetTransactionTests` (PostgreSQL descartável/reabertura/replay), `GenerationAdministrativeEditTests`, `CandidateMasteryGenerationTests`, `GenerationQuickPreviewTests`, `GenerationDraftPersistenceTests`, `GenerationDraftReplayTests`, `GenerationConfirmationTests`, `ReviewedExpansionTests`, `ReviewedTalentPackagesTests`, Playwright `sheets.spec.ts` e `generation.spec.ts`.
- Documentação: README raiz, índice F09 e `CONTINUIDADE.md`, além deste contrato.

## 8. Critérios de aceite

1. Orçamento N1=2 e N10=11; `SheetRules.Version` muda para auditoria, mas seed das demais categorias permanece byte a byte estável.
2. Compra nova só prossegue sob vetor exatamente unitário `[0,1,1,1,1,1]`; política não unitária permanece intacta e bloqueia qualquer compra com `mastery_cost_policy_incompatible`, sem estado/evento/recibo. Adoção unitária exige comando GM explícito. Sob vetor unitário, compra que excede N+1 falha atomicamente; compra exatamente no teto funciona; compra seguinte fica bloqueada.
3. Ficha histórica acima de N+1 mas até `2N+1` valida, reabre no PostgreSQL, conclui FinishAllocation quando os outros três orçamentos estão exatos, sobrevive a edição não relacionada e subida de nível sem perder rank/PurchasedPoints/Experience; `2N+2` é rejeitado em N1/N2/N10 e não pode concluir alocação.
4. Grant GM não consome PurchasedPoints; não existe igualdade imposta entre rank e pontos comprados.
5. Nova geração usa N+1 e rejeita histórico acima do novo orçamento; foundation/materialização continuam exatas.
6. Snapshot quick/replay antigo permanece legível e read-only; tentativa de salvar/revalidar/copiar/confirmar/rebuild falha com diagnóstico específico e sem mutação, recibo ou mudança de pins/favoritos.
7. UI mostra disponível não negativo/excedente legado, bloqueia compra sem saldo ou sob política não unitária, orienta adoção explícita do vetor unitário e mantém outras alocações utilizáveis.
8. Suite completa .NET/PG, documentais, web, Chromium headless, build, format, lint, diff e verificação independente de SHA/manifesto passam no Windows. Nenhuma campanha real, sem commit/push/deploy.

**Atenção:** este documento descreve o contrato do candidato, não comprova execução. O ZIP deve ser auditado arquivo por arquivo antes de aplicação; a Dot deve parar na homologação C1.
