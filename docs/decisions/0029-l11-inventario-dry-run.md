## Revisão L11-QA FINAL

Este documento de recepção é histórico. [ADR0030](0030-l11-qa-talentos-historico-gates.md) substitui as limitações de memória de revisões e autorização operacional aqui descritas. Nenhum aceite definitivo da Fase08 está implícito.

# 0029 — L11: diagnóstico do importador existente e inventário reservado

A operação de 20/12/2026 autoriza L11 após o HEAD L10 conferido, sem stage/commit/push/deploy. D01 não foi convertido em autorização de importação em massa.

AssetCatalogRules.Import e AssetEngine.Apply continuam sendo o caminho único de validação. CatalogImportReports executa esse caminho em memória e informa revisão corrente, registros novos, revisões novas, idênticos, duplicatas, conflitos, fonte, visibilidade, compatibilidade e diagnósticos. O serviço expõe POST catalog-dry-run somente ao mestre autenticado, sob transação de leitura/lock existente e revisão corrente. Não recebe evidências autorais/executor do cliente. Os oito gates são diagnósticos independentes; Verified legado não os confirma. Ausência de evidência é Unknown; automação e geração ficam Blocked neste diagnóstico.

O relatório não é recibo nem autorização. A confirmação continua pelo comando Assets/ImportCatalog existente, revalida autoridade, versão, lote, idempotência e transação/outbox. Publicação/visibilidade do DTO têm as consequências legadas mostradas ao GM; não se introduziu segundo catálogo ou migração SQL. Talentos preservam o contrato próprio de aquisição/revisão do SheetCatalog.

Defeito reproduzido: bloco obrigatório de manifestação ausente podia ser dereferenciado antes da validação. Import agora recusa origin/access/requirements/activation/targeting/duration/effects ausentes antes de resolver herança; teste específico conserva a recusa sem exceção. Não altera regras de gameplay.

O relatório documental reutiliza catalog-inventory.mjs e recusa qualquer hash diferente da edição original. Saída individual somente em .tools ignorado; trecho recuperado nunca é executado. Nada desse relatório é carregado pela aplicação. JSON reservado separado do checkpoint comum; históricos integrais não são transportados.

Riscos/limites: gates não são cadastro novo de aprovações; importador legado não passa a ser gerador. Diagnóstico não realiza seleção autoral nem prova elegibilidade de ficha. Inventário conserva desconhecidos e não afirma adaptação semântica exaustiva. Matriz registra casos isolados e composições com seus limites, sem certificado universal de todas as modalidades.


Talentos também usam catalog-dry-run, com CampaignAction.ImportTalents e talentCatalog. SheetCatalog.PrepareImport é compartilhado pela prévia e confirmação; o editor exige confirmação com a revisão avaliada. O lote continua substituindo a edição atual, mostra remoções e protege aquisições fixadas. O contrato existente não permite duas revisões simultâneas do mesmo ID de talento; uma troca incompatível com aquisição legítima é recusada. A coexistência v1/v2 com instâncias antigas é demonstrada para manifestações, sem atribuir essa capacidade ao catálogo de talentos. Essa limitação técnica não é pendência autoral nem foi contornada por identidade inventada.
