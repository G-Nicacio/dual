## Revisão L11-QA FINAL

O [relatório QA atual](l11-qa-final-relatorio.md) substitui as limitações de histórico, gates e inventário do candidato recebido descrito abaixo. Os resultados abaixo são históricos; não representam o novo aceite.

# L11 — relatório técnico candidato

20/12/2026. **L11 — candidato homologado tecnicamente para auditoria final e aceite integrado da Fase 08.** Não é encerramento definitivo da Fase 08.

## 1. Integridade de entrada

Branch codex/l04-b, HEAD 06fcf8242edd9a3d8525635c3e0be29322a7b6ca5cec01ef6d5ae513edf1a5f2, 528 arquivos versionados, índice e árvore inicialmente limpos. ZIP base SHA256 4337cf4d179b8c46aecb9867dd2470578e627b56c7d91d8fbcdc7e2938097ee6; evidências L10 SHA256 5e2fb386f840697764f24f5abeba0e12bad80e3cfa3125db089cd98eb22448a8. Ambos conferidos localmente.

## 2. Fontes recuperadas

Histórico C recuperado do JSON do Arquivo do mestre local, sem releitura indiscriminada das exportações. A reconstrução exata LF/sem newline final tem o SHA256 exigido c0fc24eee0be70ecde9b68f14e2769c387b2254c6c5d76abc39ddf10e2c1a60a. Índice do catálogo do HEAD L10 utilizado. Histórico integral não entra no Git nem nos pacotes.

## 3–4. Contagens e classificação individual

195 talentos +107 Vox; 15 talentos têm requisitos não-ID. Os 302 têm ID/fonte/trecho/fingerprint/revisão e avaliação documental individual no JSON reservado. Oito gates separados; 302 fontes recuperadas, zero definições com seleção D01/baseline/DTO/executor/eligibilidade/habilitação individual comprovados; geração bloqueada. [Inventário e critérios](l11-inventario.md). Não confundir zero comprovações com rejeição das regras genéricas já aprovadas. Sete alertas específicos de precedência; nenhuma colisão nominal; equivalência semântica não foi decidida automaticamente.

## 5–6. Infraestrutura e dry-run

Reutilizados AssetCatalogRules, SheetCatalog, CatalogGateRules, CatalogEvidenceRules, AssetEngine, CampaignService, CampaignStore, identidade autenticada, revisão, recibos, transações/outbox e projeções. O relatório reservado em catalog-dry-run usa o mesmo importador, sem persistir. Mostra mudança por revisão, duplicatas/conflitos, origem documental, visibilidade, compatibilidade e erros de referências/ciclos/campos/tipos vindos dos validadores. UI em português; confirmação existente revalida o lote e autoridade. Não recebe evidência de aprovação como fato do cliente. [ADR0029](decisions/0029-l11-inventario-dry-run.md).

## 7–8. Conteúdo importado e preparado

**Nenhuma definição real importada ou habilitada.** O candidato autoral executável é vazio por ausência de seleção individual D01 comprovada. Inventário reservado preparado para revisão; fixtures sintéticas provam importação/execução/imutabilidade nos bancos descartáveis, sem cadastro em campanha real. A seleção adiada não bloqueou a engenharia nem exige nova pergunta agora.

## 9. Matriz R001–R027

[Matriz integrada](fase-08-matriz-integrada.md) com regra normativa, decisão vigente, executor, arquivo/método exatos, camada, resultado e limites. R006 e R011 receberam casos literais adicionais; não se promoveu teste de transporte a prova de todo o requisito. R027 preserva prevenido agregado; atribuição analítica futura permanece fora da fase.

## 10. Regressões X08

[Quinze dimensões](fase-08-regressoes-x08.md), com casos concretos de atomicidade, pausa, reconexão, correção, versões, sigilo, impacto, relógio, acesso, arena, limites, Eco e Avatar. Cobertura por composição é identificada; não há promessa universal sobre modalidades sem contrato.

## 11. Homologação

**1189 .NET/PostgreSQL +10 Node +85 Chromium =1284 aprovados. Zero falhas/pulos, exit0. Duração integral: 504.60s (8min24,60s).** Build e formatação global aprovados, seed sintético, lint, TypeScript e bundle aprovados; total JS587,64kB, maior chunk309,44kB, orçamento500kB. Os383 arquivos funcionais/testes capturados conservam SHA256 idêntico após a execução. Logs: .tools/l11-final/verify.log e verify-result.json. O erro de importação dinâmica exibido pelo teste shell é provocado intencionalmente pelo caso de recuperação, que passou.

Comando obrigatório: pwsh -NoProfile -ExecutionPolicy RemoteSigned -File ./scripts/verify.ps1 -RequireDatabase -EndToEnd. Cluster L11 dedicado em loopback54432, bancos dualidade_l11_test_utf8 e dualidade_l11_e2e_utf8, UTF8/template0. Dados exclusivamente sintéticos. Build, formato, .NET/PostgreSQL, Node, seed, lint, TypeScript, bundle e Chromium fazem parte do comando. Logs, comando/duração/exit e hashes da fonte constam do snapshot.

Tentativas preservadas separadamente: restrição inicial de pipes/rede do sandbox; execução focada no cluster autorizado (3 casos); rodada intermediária 1186 .NET +10 Node +83 Chromium aprovados e um novo caso Chromium falhou por formulário recolhido (exit1, não homologação). Build concorrente à API de testes falhou por arquivos DLL abertos; logs preservados. Casos focados finais R006/R011/importação passaram (5). O foco ampliado de talentos/gates passou em8 casos. As duas rodadas anteriores passaram com1188 .NET/10 Node/84 Chromium, mas precedem os ajustes finais e não são a fonte do aceite. Os dois casos Chromium focados de importação passaram. Tentativas não são somadas à contagem final.

## 12–13. Defeitos e decisões técnicas

Rejeição antecipada de blocos obrigatórios nulos no importador evita exceção; teste de regressão. Diagnóstico usa revisões normalizadas e evidencia integridade padrão sem conflito artificial. Não se acrescentou segundo catálogo/importador, gerador ou migração SQL. Aprovações genéricas não são transportadas para revisão documental/identidade sem evidência. Confirmar continua na mesma transação autoritativa; falha de outbox não deixa snapshot/recibo parcial. Prévia nova não altera os contratos históricos de aquisição de talento.

## 14. Limitações

Inventário é uma avaliação documental conservadora; não é adaptação tipada dos 302 efeitos nem revisão semântica exaustiva de todas as equivalências históricas. Unknown e texto recuperado são preservados. Adaptadores L03/L08 continuam delimitados: reações numéricas, composições arbitrárias, cadências independentes e efeitos conceituais não ganham executor nesta operação. Conteúdo particular e exceções sem contrato permanecem indisponíveis; Maelgrave/Apagar/Escrever/Liberação selada e Cronos/Thalya em discussão preservados. Não se concluiu todo game design do universo.

## 15–16. Pendências autorais e backlog

D01 permanece adiada; não cobrar aprovação em massa. [Backlog consolidado](l11-inventario.md) e próximas ações/campos por registro no JSON reservado. Polifônico requer definição própria publicada; contratos já aprovados de DM03/DM04, Mestre Vox, Doskonałość, Hartowanie/Trwanie, regeneração, arsenal e arbitragem não são novas perguntas. Definições com transformação/topologia/composição sem contrato continuam pendentes apenas na modalidade afetada.

## 17. Git

Sem stage/commit/push/deploy. HEAD e branch preservados. Manifesto final relaciona arquivos alterados e novos, arquivos de transporte e reconstrução. Fonte anterior e testes preservados; seis novos casos .NET e dois Chromium, nenhuma expectativa anterior alterada.

## 18. ZIP candidato e SHA256

Snapshot transportável em .tools/l11-final. Exportação comum: Dualidade_L11_Candidato_06fcf82.zip; SHA256 no sidecar externo homônimo .sha256, para evitar circularidade. Inventário reservado vigente: Dualidade_L11_Inventario_Reservado_HF1_06fcf82.zip, SHA256 0a971ff31b6e60a493a0591e4c2362d39058e4ccfb88c4ec3cf995adbc0b3e19. Edição privada anterior preservada, substituída pela HF1 que diferencia revisão documental e revisão autoral. Reconstrução conferida:537 arquivos SHA256 idênticos,23 caminhos lógicos candidatos e cinco representações exclusivamente de transporte CRLF/LF, explicitadas no manifesto. Base L10 reproduzida por git archive HEAD com o SHA256 original. Patch passou em git apply --check sem índice. Padrões reconhecidos de credenciais ausentes na árvore candidata.

Base L10, manifesto/hash de cada arquivo, candidatos, patch e logs em .tools/l11-final. Exportação comum e inventário reservado separados. SHA256 é externo para evitar circularidade. Auditoria de reconstrução não inclui credenciais, bancos/dumps/SDK/dependências nem históricos privados integrais.

## Frase pro Gustavo entender

O catálogo agora mostra o que uma importação faria antes de confirmar. As fontes dos 302 registros estão organizadas para revisão, mas isso não libera automaticamente os poderes nem encerra todo o conteúdo autoral. A Fase 08 continua candidata ao seu aceite.

Talentos também usam catalog-dry-run, com CampaignAction.ImportTalents e talentCatalog. SheetCatalog.PrepareImport é compartilhado pela prévia e confirmação; o editor exige confirmação com a revisão avaliada. O lote continua substituindo a edição atual, mostra remoções e protege aquisições fixadas. O contrato existente não permite duas revisões simultâneas do mesmo ID de talento; uma troca incompatível com aquisição legítima é recusada. A coexistência v1/v2 com instâncias antigas é demonstrada para manifestações, sem atribuir essa capacidade ao catálogo de talentos. Essa limitação técnica não é pendência autoral nem foi contornada por identidade inventada.
