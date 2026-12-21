# Fase 08 — encerramento definitivo aprovado

Gustavo (diretor/CEO) aprovou expressamente L11-QA-HF1 após auditoria independente de Leonardo (CTO), sem defeito bloqueante ou necessidade de HF2. **Fase08 tecnicamente encerrada:1203 .NET/PostgreSQL +20 Node +86 Chromium =1309 aprovados, zero falhas/pulos, exit0,510,79s.** Os388 hashes funcionais homologados permanecem preservados. Consolidação local, push da branch de desenvolvimento, integração e push da main e checkpoint definitivo autorizados; sem deploy manual, force push, exclusão de branches ou implementação da Fase09.

[Encerramento e pendências](fase-08-encerramento.md) é a referência atual. Os registros abaixo são históricos; suas restrições operacionais incompatíveis foram superadas por este aceite. Conteúdo reservado continua excluído. Fase09 aguarda GO de implementação do diretor; sua preparação documental está autorizada após a consolidação integral da08.

## Registros históricos preservados

# L11-QA-HF1 — candidato final ao encerramento técnico da Fase08

Homologação integral aprovada; candidato à auditoria e aceite definitivo do diretor. Sem stage, commit, push, deploy ou Fase09.

## Entrada e recorte

HEAD e branch preservados: 06fcf8242edd9a3d8525635c3e0be29322a7b6ca5cec01ef6d5ae513edf1a5f2, codex/l04-b. Entrada Dualidade_L11_QA_FINAL_Candidato_06fcf82.zip, SHA256 2a3a48d8514ec9f2408ea0cf22a5340ef72baa61ea464795d0f1a5b3c2dd4e43. SHA e127 hashes dos artefatos recebidos conferidos novamente, zero divergências; cópia de referência em .tools/l11-hf1-received. Baseline recebida:1201 .NET/PostgreSQL +20 Node +86 Chromium =1307 aprovados, sem falhas/pulos.

HF1 altera exclusivamente regressões e documentação em relação à entrada. Comparação dos387 hashes funcionais recebidos: apenas L11QaCatalogTests.cs alterado; L11Hf1CheckpointTests.cs acrescentado, total388 arquivos funcionais/testes. Nenhuma alteração de produção, dependências, migração, autorização, catálogo ou política de correção. A fonte de produção do candidato QA permanece intacta; o patch acumulado sobre L10 naturalmente inclui as alterações L11 previamente auditadas.

## Provas acrescentadas

Os dois testes PostgreSQL usam CampaignService, CampaignStore e transações reais, somente fixtures sintéticas. Checkpoints são criados pelo caminho normal de ChangeSheet em fronteira segura; não há inserção artificial de checkpoint ou mudança de Undoable.

| Prova | Teste e resultado esperado |
|---|---|
| Barreira administrativa | PublishedRevisionIsAnAdministrativeBarrierEvenWhenEarlierCheckpointExists publica v1, autoriza sua revisão, cria checkpoint por gameplay e depois publica v2. ReadCheckpoint prova existência, revisão e v1 do snapshot. Mesa pausada e SafeBoundary comprovadas. A listagem GM exclui o checkpoint; jogador recebe forbidden. Prévia e confirmação recusam exatamente correction_barrier. Entre checkpoint e tentativa há ImportTalents; nenhuma autorização administrativa adicional foi introduzida após o checkpoint para mascarar essa barreira. |
| Ausência de mutação na recusa | Comparação serializada do agregado integral antes/depois, inclusive auditoria, catálogo, histórico e autorizações; não há recibo da correção rejeitada. V2 adulterada recebe catalog_revision_conflict, também sem mutação/recibo; reimportação idêntica funciona e conserva as três estruturas. |
| Restauração direta | SnapshotCorrectionKeepsCurrentHistoryAuthorizationsAndRevokedPermissions foi ampliado: após Restore, PrepareImport de v2 adulterada recebe catalog_revision_conflict, com estado integral intacto, conteúdo original v2, histórico v1, autorização operacional não vazia e flag de incompletude conservados. Grant revogado continua revogado. |
| Correção permitida | PermittedCorrectionPreservesPublishedRevisionsAndArchivedConflictAfterReconnect publica v1/v2 e autoriza v2 antes do checkpoint; AddModifier é a alteração legítima de gameplay. Checkpoint aparece na listagem. Prévia autorizada é sem mutação; prévia de jogador é forbidden. Confirmação real restaura a ficha completa ao checkpoint. |
| Atomicidade, recibos e auditoria | Falha sintética de outbox durante a correção permitida reverte o agregado integral e não deixa recibo; constraint removida em finally. A mesma correção então funciona. Após recarregar em nova fonte Npgsql e novo CampaignService, auditoria anterior é preservada e acrescida de Table.Correct; correção referencia o CommandId de gameplay invalidado. Recibos de gameplay e correção continuam presentes. Retry da correção não muda estado/revisão. |
| Histórico após reconexão | A correção conserva conteúdo publicado, histórico, autorizações e flag de incompletude. Pelo serviço reconectado, publicar v3 arquiva v2 integralmente. Reintroduzir v2 adulterada recebe catalog_revision_conflict, sem mutação nem recibo. Projeção do jogador não contém a fonte reservada sintética. |

Testes exatos em [L11Hf1CheckpointTests.cs](../src/Dualidade.Tests/L11Hf1CheckpointTests.cs) e [L11QaCatalogTests.cs](../src/Dualidade.Tests/L11QaCatalogTests.cs). A barreira administrativa e a preservação por Restore são complementares; não se afirma que uma correção administrativa proibida foi executada.

## Verificação

Testes focados finais:7 aprovados, zero falhas/pulos, exit0, com PostgreSQL. Formatação executada antes de congelar os388 hashes funcionais. Um build intermediário apontou uso de Length em List de auditoria no teste novo; corrigido para Count antes das rodadas verdes, sem alteração de produção. Logs intermediários não compõem o aceite final.

Homologação integral: **1203 .NET/PostgreSQL +20 Node +86 Chromium =1309 aprovados, zero falhas/pulos, exit0;510,79s**. Os1307 testes recebidos foram preservados, com dois testes PostgreSQL novos. Build, formato global, lint, TypeScript, seed sintético e bundle aprovados; total JS590,26kB, maior chunk309,85kB, abaixo de500kB. Os388 hashes funcionais/testes permaneceram iguais após a execução. O erro de carregamento dinâmico do log pertence ao cenário negativo intencional de recuperação que passou. Comando exigido: pwsh -NoProfile -ExecutionPolicy RemoteSigned -File ./scripts/verify.ps1 -RequireDatabase -EndToEnd. Cluster descartável UTF8 em54434, bancos dualidade_l11hf1_test_utf8 e dualidade_l11hf1_e2e_utf8; somente fixtures, sem banco ou campanha real. Evidências em .tools/l11-qa-hf1/verify.log, verify-result.json, focused-final.log, tested-source.json e hf1-functional-delta.json.

## Entrega e limites

Snapshot independente .tools/l11-qa-hf1/. Exportação candidata Dualidade_L11_QA_HF1_Candidato_06fcf82.zip no diretório de checkpoints, com SHA256 externo para evitar autorreferência, manifesto de artefatos, patch acumulado sobre HEAD, arquivos candidatos e auditoria da reconstrução completa. O snapshot separa logs de preparação do resultado final; exclui bancos, dependências, inventário reservado e históricos autorais integrais.

Inventário reservado anterior preservado, sem reexportação: Dualidade_L11_QA_FINAL_Inventario_Reservado_06fcf82.zip, SHA256 822e8e8551d4091a43e210a7d3cb824330261ff0088c63d460705ce2e2a21e43. Os302 registros e gates permanecem inalterados; nenhuma definição real habilitada. Mantidos os limites de legado sem memória, aquisição fixada, autorização explícita por revisão, sigilo e requisitos autorais anteriores.

Ressurgimento Voluntário continua somente preparado e bloqueado: oportunidade única compartilhada, solicitação deliberada e aprovação explícita GM; sem ápice temporário e bot, não há ativação nem substituição pela ficha ordinária. Morte verdadeira continua obrigatória na modalidade instintiva. Permanecem pendentes HP/Energy integrais no voluntário, equivalência divina e ação/janela voluntárias. Nenhum gerador ou bot implementado.

[ADR0030](decisions/0030-l11-qa-talentos-historico-gates.md), [matriz integrada](fase-08-matriz-integrada.md), [X08-04/X08-05](fase-08-regressoes-x08.md). Ponto de parada: **L11-QA-HF1 — candidato final ao encerramento técnico da Fase08**. Aguardar auditoria e aceite do diretor antes de qualquer consolidação.

Reconstrução integral conferida:546 arquivos de fonte sobre base git archive HEAD, zero divergências. Sobreposição de63 caminhos:58 alterados/novos e5 exclusivamente de transporte por fim de linha, com equivalência textual demonstrada. Patch conferido sobre uma segunda extração limpa, sem usar índice. O ZIP passa por conferência membro a membro contra o manifesto; SHA e resumo ficam nos arquivos externos .zip.sha256 e .zip.manifest.json.
