# G09-10a.1 — armazenamento privado de rascunhos

Base DEV: HF1 G09-09, `evidencias-20261221-221733808.zip`: 263 cumulativos e 143 regressões aprovados, zero avisos/erros, formato/diff/índice exit 0. Os 79 hashes e tamanhos do overlay foram reproduzidos no ambiente Leo. Este recorte é candidato até a execução local.

## Fronteira de confiança e revisão

`GenerationDraftService` (Application) usa `IGenerationDraftStore`; `CampaignStore` (Infrastructure) reutiliza o lock `SELECT ... FOR UPDATE` da mesma campanha. GM autenticado é verificado antes de leitura, validação ou gravação; jogadores e externos recebem `not_found`, sem revelar existência de rascunho. A chave inclui campanha, rascunho e revisão própria. A gravação exige a revisão do rascunho e a revisão de campanha usadas pelo chamador confiável. Revisão zero cria, alterações acrescentam uma revisão; retry exato da última gravação pelo mesmo autor/contexto retorna o mesmo documento. Escritores concorrentes divergentes não sobrescrevem a versão vencedora. Leitura de contexto antigo marca `RequiresRevalidation`.

O documento v1 é um envelope privado de JSON objeto produzido por adaptador servidor, com SHA-256 dos bytes UTF-8 exatos, limite técnico provisório de 1 MiB e revisão de campanha. O hash detecta divergência acidental; não é assinatura, prova autoral ou substituto de revalidação. JSON bem formado não significa candidato legal. O formato interno do conteúdo ainda precisa de codec versionado de receita, pins, evidências e histórico; não serializar/rehidratar `CandidateBuildPreview` como se suas marcas de origem fossem persistíveis. `RequiresRevalidation=false` indica apenas igualdade de revisão, **não** aprovação de pins, elegibilidade ou segurança. O adaptador deve fornecer contexto efetivamente utilizado, nunca relabelar um snapshot antigo para ocultar staleness. Nenhum DTO/rota HTTP recebe ou retorna esse envelope; não é um formato de exportação. `ToString` não imprime o payload; não logar o documento serializado.

## Banco

Migration aditiva 009 cria `generation_draft_revisions`, fora de `CampaignState`, sem escrever personagens, relógio, RNG, recibos, eventos ou outbox canônicos. Registro de migração e readiness incluem a versão 9. O store oferece append e leitura da última versão; não há API de alteração de revisão antiga nem limpeza. Uma exceção SQL antes do commit deixa a transação ser descartada. O lock da campanha também serializa a verificação de permissões e mudanças de revisão. Não aplicar migration em banco real nesta operação.

## Aceite parcial e pendências

Dois testes PostgreSQL novos: migração repetida, controle de acesso por campanha, revisão, retry, concorrência, igualdade da campanha e projeção, eventos/outbox, staleness; falha de INSERT, rollback e hash corrompido. Não contam como aprovados até execução sem skips no DEV. O armazenamento não possui endpoint ou consumidor de UI; a gravação explícita é interna, e a geração pura continua sem persistir. O limite de bytes não limita o total de revisões; política de retenção, quotas, listagem e recuperação de histórico ficam pendentes.

Próximo recorte G09-10a.2: codec e revalidação de candidato confiáveis, mapeamento para estado canônico pelos contratos existentes, recibo de confirmação distinto da gravação de rascunho, confirmação atômica da seleção inteira sob lock, exclusividade e rollback de outbox. Não inventar materialização de identidade/capacidades cuja evidência ainda não tenha adaptador. G09-10b (edição de existente, posicionamento e projeções IP/sigilo) permanece pendente. Sem UI, deploy ou homologação global.
