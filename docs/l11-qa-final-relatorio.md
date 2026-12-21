## L11-QA-HF1 — candidato final ao encerramento técnico da Fase08

1203 .NET/PostgreSQL +20 Node +86 Chromium =1309 aprovados, zero falhas/pulos, exit0;510,79s. Dois testes PostgreSQL novos e uma regressão direta ampliada. Produção intacta em relação ao QA FINAL;388 hashes funcionais conferidos. [Relatório HF1](l11-qa-hf1-relatorio.md). Sem stage/commit/push/deploy/Fase09; aceite reservado ao diretor.

# L11-QA FINAL — candidato ao encerramento técnico da Fase08

**Homologação técnica final aprovada, candidata à auditoria e aceite do diretor.** Auditoria e aceite definitivo pertencem ao diretor. Sem stage, commit, push, deploy ou Fase09.

## Entrada e recepção independente

Branch codex/l04-b, HEAD06fcf8242edd9a3d8525635c3e0be29322a7b6ca5cec01ef6d5ae513edf1a5f2 preservados. Candidato recebido SHA2561b06cbc5b8ac6497db487ea0ea1c66c88367f9212854fea8d3295560902ef2c0. Cópia independente antes de editar em .tools/l11-qa-received;90 hashes de artefatos,537 arquivos reconstruídos e383 hashes da fonte recebida conferidos, zero divergências. Reproduções usam uma reconstrução separada do candidato recebido; o arquivo de teste de probe é adicional e não altera os537 originais.

Baseline recebida1284:1189 .NET/PostgreSQL,10 Node,85 Chromium; zero falhas/pulos, exit0. Nenhum teste foi excluído. Preparações sintéticas de Strahl agora fazem autorização operacional explícita, sem relaxar suas expectativas. O caso antigo que recusava qualquer v2 adquirida foi ajustado ao contrato solicitado: permite v2, conserva aquisição v1 e continua recusando v1 adulterada.

## Reproduções anteriores à correção

1. Publicar v1, substituí-la por v2 sem aquisição e reintroduzir v1 alterada: candidato antigo aceitava. Regressão vermelha em reproduction.log, depois verde no mesmo fluxo.
2. Dry-run sem motivo aceitava o lote; confirmação devolvia reason_required. Corrigidos também envelope de comando, tamanhos, revisão, autoridade, PauseGuard e validação exata de Assets; shared validator na confirmação.
3. No código reconstruído recebido, Public/Verified de uma definição sintética de potencial permitia aquisição sem autorização de executor. Gate probe vermelho confirma aceitação indevida, com fonte antiga preservada e logs próprios. Nova API recusa esse caminho e aceita somente após autorização operacional GM explícita.

## Solução de versionamento

[ADR0030](decisions/0030-l11-qa-talentos-historico-gates.md). Um catálogo no mesmo agregado: TalentCatalog é a seleção vigente explícita, uma revisão por ID; TalentRevisionHistory guarda revisões verificadas que saem dessa seleção. Imutabilidade compara ID+Version e conteúdo contra vigente e histórico. Não há seleção lexical, temporal ou por número interpretado.

Aquisições fixam versão/custo/efeitos permanentes/usos/recarga. V2 não migra personagens e não substitui o efeito da aquisição v1. Strahl e exceções Vox consultam a revisão exata autorizada; aquisição nova consulta somente a edição vigente. Duplicação por versões distintas do mesmo ID é recusada. Reimportação idêntica não duplica conteúdo. Dependências continuam por ID, sem nova regra de gameplay.

Histórico reservado só GM. Correção de gameplay preserva a edição/histórico e as autorizações atuais; grants revogados não retornam. Reconexão/projeções continuam autoritativas e sem expor revisão reservada ou metadados de aprovação ao jogador. Mudanças exclusivamente reservadas não criam mudança de projeção pela inicialização de metadados.

## Compatibilidade e limite legado concreto

Campos opcionais JSONB, sem migração SQL e sem alteração de aquisições existentes. Snapshot legado preserva usos legítimos anteriores. Na primeira importação ou autorização, o backend registra preservação das revisões já existentes; o payload novo não recebe esse privilégio.

Se o legado já perdeu revisões antes desta correção, o conteúdo apagado não é inventado. A barreira talent_revision_history_incomplete mantém revisão conhecida/utilização existente e recusa publicação verificada de identidade/revisão desconhecida até recuperação e reconciliação da fonte; um rascunho legado não serve como prova de publicação antiga. Não há flag de cliente para ignorar essa barreira. É uma limitação de evidência técnica, não pergunta de balanceamento nem bloqueio indiscriminado do uso legado.

## Gates, publicação e autorização operacional

Public/Verified publicam descrição e permitem aquisição manual descritiva válida; não ativam executor novo. Efeitos automáticos/identidades especiais exigem AuthorizeTalentExecutor do GM autenticado, pin e motivo. Backend valida o modelo, cria fingerprint/ator e auditoria transacional; payload não fornece aprovações como fatos confiáveis. Revogação operacional é separada e não recalcula concessões permanentes previamente legítimas.

Oito gates canônicos permanecem independentes, inclusive contexto individual. A autorização operacional GM é um override consciente, não confirmação automática de fonte/autoria/baseline/conhecimento ou seleção D01. Testes demonstram que a avaliação canônica continua sem HasAutomationEvidence/HasGenerationEvidence indevidas. V2 não herda autorização de v1. Nenhuma definição real foi habilitada; geração permanece indisponível.

API direta: Public/Verified sozinhos recusam aquisição automática; jogador não autoriza executor; campo de evidência/autorizações forjado é rejeitado; GM autoriza fixture e a aquisição funciona; publicação v2 conserva v1 adquirida. UI mostra fonte, visibilidade, compatibilidade e os oito gates sem JSON bruto, com confirmação, cancelamento, revisão fixada e retry.

## Inventário efetivamente informativo

195 talentos +107 Vox,15 com requisitos não-ID.20 testes Node no recorte preparado (incluindo os10 originais). Extração documental conservadora por marcadores/tabelas e revisão dirigida, sem interpretador universal e sem DTO executável. Source C SHA256c0fc24eee0be70ecde9b68f14e2769c387b2254c6c5d76abc39ddf10e2c1a60a mantido.

5436 campos em18 dimensões:4214 desconhecidos no recorte extraído;1212 recuperados exigindo adaptação tipada;1 ambíguo;6 em precedência dirigida;3 superados. São campos, não contagem de definições prontas.302 baselines históricas não selecionadas.1265 evidências com referência C e trecho literal conferidas, zero divergências. Sete referências posteriores não são aprovação dos respectivos302 registros.

Exemplos: D01 — Finta agora distingue ação, disputa, alvo, duração e magnitude recuperados; DM03 preserva o desconto antigo como superado; DM04 marca o limite antigo superado sem apagar a recarga recuperada. Exemplos completos e próximas ações específicas por registro no artefato reservado. A decisão D01 de seleção continua adiada e não é o talento D01.

Não há meta artificial de completude. Desconhecido não é zero/false/duração instantânea; inaplicável só com declaração explícita. Defaults Vox somente quando expressos na fonte histórica e ainda sem aprovação de produção. Identidade documental não inventa edição autoral. Nenhum lore foi transformado em código.

## Adendo de Ressurgimento

[ADR0031](decisions/0031-ressurgimento-voluntario-preparacao.md). AssessTrigger distingue instintivo de voluntário, consulta a mesma oportunidade única por personagem/campanha e nunca ativa uma forma. Morte verdadeira continua obrigatória no instintivo. Voluntário demoníaco exige solicitação deliberada/aprovação GM, sem limiar de HP ou aliados.

ActivationAvailable permanece falso; nenhum comando voluntário ou substituto de ficha ordinária foi criado. Faltam ficha temporária de ápice e bot, preservados os bloqueios do adaptador de combate. Controle, arsenal, integridade, retorno e despertar CD30 seguem ADR0014. Não houve implementação de gerador/bot.

Perguntas autorais novas realmente pendentes: restauração integral de HP/Energy na modalidade voluntária; disponibilidade equivalente a híbridos divinos; ação e janela exatas. Natureza divina retorna Unknown na modalidade proposta. Nenhuma dessas respostas foi presumida.

## Cobertura e homologação

[Integrada R001–R027](fase-08-matriz-integrada.md) e [X08](fase-08-regressoes-x08.md) preservadas, com extensões QA para histórico, gates, sigilo/correção e Ressurgimento bloqueado. Novos testes em L11QaCatalogTests, RacialResurgenceTests, l11-documentary-extraction.test.mjs e sheets.spec.ts.

**1201 .NET/PostgreSQL +20 Node +86 Chromium =1307 aprovados; zero falhas/pulos; exit0. Duração integral505,48s. Build e formato global, lint, TypeScript, seed sintético e bundle aprovados. Total JS590,26kB; maior chunk309,85kB, abaixo de500kB. Os387 hashes da fonte funcional/testes coincidem após a execução.**

Logs finais: .tools/l11-qa-final/verify.log e verify-result.json. O erro de módulo dinâmico no log pertence ao cenário negativo intencional de recuperação, que passou. Reproduções vermelhas e rodadas anteriores permanecem separadas; não compõem a contagem final.

Comando: pwsh -NoProfile -ExecutionPolicy RemoteSigned -File ./scripts/verify.ps1 -RequireDatabase -EndToEnd. Bancos dualidade_l11qa_test_utf8 e dualidade_l11qa_e2e_utf8, cluster descartável UTF8 em54433, somente fixtures. Exige build/formato/.NET/Node/lint/TypeScript/seed/bundle/Chromium, zero falhas/pulos. Tentativas e reproduções vermelhas preservadas e não somadas ao resultado final. Ajuste de paridade final exige nova execução sobre seus hashes próprios.

## Arquivos, decisões e limitações

Histórico, seleção e gates reutilizam SheetCatalog/CatalogGateRules/CatalogEvidenceRules/StrahlTalentRules/CampaignService e o mesmo store/transação/outbox. Sem segundo catálogo/importador/motor. Fonte funcional e testes capturados por hashes; documentos e artefatos têm manifesto separado. Nenhuma migração de personagens, custo retroativo ou regra de aquisição/dependência nova.

Inventário permanece documental e reservado; adaptação tipada e escolha de conteúdo real continuam futuras. Não afirmar revisão semântica universal. Históricos legados apagados exigem fonte comprovada. Operação GM não equivale a cânone. Reworks de Cronos/Thalya, Myrka/Sofia, Avatar da Agonia e Maelgrave permanecem nos estados anteriores. Sem fichas particulares, Fase09 ou conteúdo real habilitado.

## Git, snapshot e exportações

HEAD e branch preservados, índice vazio. Snapshot independente .tools/l11-qa-final: base L10, arquivos candidatos, patch, manifestos/hash, logs e auditoria de reconstrução. Exportação comum Dualidade_L11_QA_FINAL_Candidato_06fcf82.zip, SHA256 externo para evitar circularidade.

Inventário reservado: Dualidade_L11_QA_FINAL_Inventario_Reservado_06fcf82.zip, SHA256822e8e8551d4091a43e210a7d3cb824330261ff0088c63d460705ce2e2a21e43. Não inclui históricos integrais. Não incluir credenciais reais, bancos/dumps, SDKs ou dependências instaladas em nenhum pacote. Fonte e oito gates não são autorizados a partir do transporte.

Reconstrução auditada:544 arquivos SHA256 idênticos;56 caminhos lógicos e cinco representações exclusivamente CRLF/LF de transporte, explicitadas no manifesto. Patch aprovado por git apply --check sem índice. Base L10 por git archive HEAD mantém SHA2564337cf4d179b8c46aecb9867dd2470578e627b56c7d91d8fbcdc7e2938097ee6. Nenhum padrão reconhecido de credencial real na árvore candidata. Manifesto do ZIP e SHA256 externos evitam circularidade.

## Frase pro Gustavo entender

Uma versão nova do talento já não apaga a antiga nem muda quem a adquiriu. Publicar texto não libera automaticamente o executor. Os parâmetros recuperados aparecem como informação conhecida, sem virar poderes aprovados. O Ressurgimento voluntário está preparado para discussão e continua sem ativação incompleta.

**L11-QA FINAL — candidato ao encerramento técnico da Fase08, aguardando auditoria e aceite do diretor.**
