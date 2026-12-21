# 0030 — L11-QA: histórico imutável e fronteira operacional

A auditoria do candidato recebido reproduziu: v1 publicada era esquecida após v2 e podia reaparecer alterada; dry-run ignorava motivo obrigatório; Public/Verified concediam automaticamente efeito tipado novo. Logs em .tools/l11-qa-final, recepção independente em .tools/l11-qa-received.

## Um catálogo, seleção explícita e histórico

TalentCatalog continua sendo a edição vigente explicitamente enviada pelo mestre, uma revisão por ID. TalentRevisionHistory conserva revisões verificadas que deixam essa seleção. O par ID+Version é imutável na união de vigente e histórico. Não se escolhe versão por ordem, data ou número interpretado. Reimportação idêntica não duplica; drafts ainda não verificados seguem o contrato anterior de edição.

Aquisição nova consulta somente a edição vigente. Uma aquisição v1 conserva Version/Cost/BudgetPotential/MaxUses/RemainingUses/RestRecharge; v2 não a migra. Executor de Strahl e exceções de Vox consultam a revisão exata na união autorizada, sem usar v2 para a aquisição v1. Dependências continuam por ID e uma segunda revisão não permite comprar o talento novamente. Descanso conserva os contadores e recargas fixados na aquisição.

Histórico é parte do mesmo agregado, não outro importador ou catálogo. Campos opcionais em JSONB, sem migração SQL. Projeção do histórico é exclusiva GM. Correção de gameplay parte do estado atual e não restaura histórico antigo, autorizações operacionais ou grants revogados.

## Legados que já perderam versões

Não é possível reconstruir uma definição apagada apenas de um hash de recibo ou evento de auditoria. TalentRevisionHistoryIncomplete distingue esse caso: quando o legado já teve catálogo/importação mas não possui arquivo de revisões confiável, preserva a definição conhecida e os usos existentes; recusa introduzir ID/revisão não comprovado com talent_revision_history_incomplete. Não existe flag de cliente para desligar essa barreira. A fonte histórica deverá ser recuperada e reconciliada em operação própria. Não se afirma recuperação retroativa de versões que não estão no snapshot.

## Publicação não é autorização de executor

Public/Verified continuam controlando descrição publicada e aquisição manual de nós descritivos válidos. Novas revisões com efeitos tipados automáticos ou identidades especiais de recitação precisam de autorização operacional explícita pelo GM autenticado. AuthorizeTalentExecutor/RevokeTalentExecutor usam pin e motivo; o servidor busca e valida a definição, produz fingerprint, ator e registro auditado. Não aceita um objeto de evidência/autorizações do cliente. Essa autorização é um override operacional consciente, não prova dos oito gates canônicos, de seleção D01 ou de geração.

Snapshot legado sem o novo registro preserva os usos anteriormente legítimos. Na primeira importação/autorização, o backend fixa a preservação das revisões já existentes; o conteúdo recebido não ganha autorização por esse fallback. V2 não herda a autorização de v1. Revogação impede novas execuções/aquisições dependentes, sem recalcular concessões permanentes, atributos, custos ou usos que já foram legitimamente fixados.

Os oito gates permanecem independentes. A aprovação operacional não transforma Unknown em confirmação autoral, baseline ou conhecimento contextual. Geração continua bloqueada. Nenhuma definição real dos302 foi autorizada nesta operação.

## Diagnóstico

Os dois caminhos usam os mesmos validadores da confirmação, motivo, autoridade, revisão e PauseGuard. O relatório de talentos mostra fonte, visibilidade, compatibilidade, gates e arquivamento. Previews são sem persistência/RNG; confirmação conserva idempotência, transação/outbox e revalidação. Erros e limitações de dados legados são concretos, sem falso canImport para o mesmo comando e estado.

## L11-QA-HF1 — independência do checkpoint

ImportTalents permanece fora de Undoable. Um checkpoint real anterior à publicação não pode atravessar a barreira administrativa: a listagem GM o exclui e prévia/confirmação recusam correction_barrier mesmo com mesa pausada e fronteira segura. A imutabilidade não depende apenas dessa barreira: TableRules.Restore parte de current e conserva edição vigente, histórico, autorizações operacionais e flag de incompletude; grants revogados não retornam. PrepareImport após restauração direta continua recusando v2 adulterada.

A correção permitida após a publicação reverte somente gameplay; persistência, outbox, auditoria, recibos, retry e reconexão conservam as definições publicadas. Selecionar v3 arquiva v2 sem torná-la editável. Duas regressões PostgreSQL em L11Hf1CheckpointTests.cs e extensão da regressão direta em L11QaCatalogTests.cs comprovam o contrato com fixtures. HF1 não altera produção. [Relatório HF1](../l11-qa-hf1-relatorio.md).

## Encerramento definitivo da Fase08

Contrato homologado em L11-QA-HF1 e aceito expressamente por Gustavo após auditoria independente de Leonardo:1309 aprovados, sem falhas/pulos. Estado técnico final aprovado, sem ampliação funcional neste encerramento. Pendências e bloqueios descritos acima continuam válidos. [Encerramento](../fase-08-encerramento.md). Fase09 apenas documental, implementação depende de novo GO.
