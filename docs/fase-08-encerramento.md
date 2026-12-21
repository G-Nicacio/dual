# Fase 08 — encerramento definitivo

Gustavo, diretor e CEO, aprovou expressamente L11-QA-HF1 após auditoria independente de Leonardo, CTO. Não há defeito bloqueante nem recomendação de HF2. A Fase08 está **tecnicamente encerrada no recorte homologado L00–L11**, com as limitações autorais preservadas. O aceite autoriza stage, commit local, push da branch codex/l04-b, integração convencional à main, push da main e checkpoints por git archive. Não autoriza deploy manual, force push, reescrita destrutiva, exclusão de branches, inclusão de conteúdo reservado ou implementação da09.

## Baseline e evidência aceita

HEAD anterior à consolidação:06fcf8242edd9a3d8525635c3e0be29322a7b6ca5cec01ef6d5ae513edf1a5f2. Candidato aprovado:Dualidade_L11_QA_HF1_Candidato_06fcf82.zip, SHA256 67095d61bc964cf8715d33116d8343c5bcdbab4b5e9749285c2c4439389b1e32.

**1203 .NET/PostgreSQL +20 Node +86 Chromium =1309 aprovados, zero falhas/pulos, exit0;510,79s.** Build, formato global, ESLint, TypeScript, seed sintético e bundle aprovados. Comando:pwsh -NoProfile -ExecutionPolicy RemoteSigned -File ./scripts/verify.ps1 -RequireDatabase -EndToEnd. Bancos descartáveis UTF8, somente fixtures. [Relatório HF1](l11-qa-hf1-relatorio.md), [R001–R027](fase-08-matriz-integrada.md), [X08-01–X08-15](fase-08-regressoes-x08.md).

A auditoria do CTO conferiu89/89 hashes de artefatos,546/546 arquivos reconstruídos e388/388 hashes funcionais; validou patch acumulado e cinco diferenças CRLF/LF equivalentes, reexecutou20/20 testes Node e conferiu oito documentos avulsos contra o ZIP. A revisão das barreiras administrativas, correção legítima, histórico imutável, atomicidade, autorização, recibos e reconexão foi aprovada. Esta operação reconferiu o candidato e a árvore antes de editar documentação:zero divergências. A homologação é preservada por identidade da fonte funcional; não se repetem1309 testes por formalidade de documentação/fast-forward. Qualquer integração com fonte funcional diferente exige nova homologação integral antes da publicação.

## Entregas L00–L11

| Lote | Entrega aceita e referência |
|---|---|
| L00 | Inventário, gates, evidências e requisitos tipados, separando recuperação documental de habilitação. [Checkpoint](l00-checkpoint.md). |
| L01 | Infraestrutura comum de composição, compromisso, custos, consequências, agenda e proveniência; transação, correção e projeção. [Auditoria](l01-auditoria-final.md). |
| L02 | Identidade e elegibilidade racial, evolução, orçamento de Ascensão, Avatar e contratos excepcionais; concessão não inferida de fixture. [Auditoria](l02-auditoria-final.md). |
| L03 | Vox convencional e suas agendas, custos e interrupções nos adaptadores aprovados; exceções incompletas seguem bloqueadas. [Auditoria](l03-auditoria.md). |
| L04 | Strahl convencional, maestrias/talentos, salvas e variantes, com janelas persistentes e autorização multiplayer. [Entrega final](l04-c3b3-variantes-jogador.md). |
| L05 | Hartowanie:fixture, ciclo sustentado, combate e ativação/encerramento autorizado. [QA](l05-qa-relatorio.md). |
| L06 | Trwanie:congelamento absoluto, danos diferidos com proveniência, manutenção e liquidação sem segunda mitigação. [QA](l06-qa-relatorio.md). |
| L07 | Exposição solar, corrosão e regeneração, incluindo janelas vitais, cadência e custos aprovados. [QA](l07-qa-relatorio.md). |
| L08 | Técnicas/Relíquias, vínculo exclusivo, consentimento, revelação, Liberação, Imposição e recuperação cerebral especializada. [QA](l08-qa-relatorio.md). |
| L09 | Arsenais raciais suficientemente definidos e suas integrações, incluindo correções de Bastion/Fortaleza, Klatka, queda e prioridade de Kotwica. [QA HF2](l09-qa-hf2-relatorio.md). |
| L10 | Exceções sobrenaturais, Energy ambiental, uso único e arbitragem auditável/reservada, sem simulação causal inventada. [QA HF1](l10-qa-hf1-relatorio.md). |
| L11 | Inventário/dry-run e aceite integrado; histórico imutável e seleção explícita de talentos, autorização operacional por revisão, correção, gates e preparação bloqueada do Ressurgimento voluntário. [QA HF1](l11-qa-hf1-relatorio.md). |

## Decisões de arquitetura preservadas

Monólito modular, motor puro e backend autoritativo. Ficha, arena, combate, recursos, catálogo e manifestações reutilizam os mesmos validadores. Uma reserva de Energy, relógio narrativo e RNG controlados pelo servidor, prévia sem mutação, confirmação com revisão/autoridade revalidadas, idempotência e persistência transacional de estado/recibo/outbox. Clientes e futuros bots usam os mesmos comandos; projeções por destinatário preservam sigilo.

Definições e aquisições permanecem fixadas por revisão. TalentCatalog é seleção explícita vigente; TalentRevisionHistory conserva revisões publicadas fora da seleção no mesmo agregado. Nenhuma revisão desaparecida é reconstruída de hash ou suposição. AuthorizeTalentExecutor exige mestre autenticado, revisão específica e motivo; não substitui gate canônico. ImportTalents continua barreira administrativa, e Restore conserva catálogo, histórico, autorizações e acesso revogado. Correção legítima não apaga auditoria/recibos nem reabre concessões irreversíveis. [ADR0030](decisions/0030-l11-qa-talentos-historico-gates.md).

## Limitações e pendências obrigatórias

- 195 talentos e107 Vox foram recuperados documentalmente; os302 registros continuam sem habilitação como conteúdo real. Inventário reservado e históricos integrais permanecem fora de Git, frontend e checkpoint comum.
- Os oito gates são independentes:fonte evidenciada, regra aprovada, baseline selecionada, parâmetros completos, executor compatível, elegibilidade contextual, uso autorizado e geração autorizada. Recuperação, verificação, completude, autorização operacional e execução são estados distintos. Unknown não vira aprovação; D01 de seleção autoral permanece pendente.
- Revisões legadas desaparecidas exigem recuperação comprovada e reconciliação própria. Revisões imutáveis, aquisições fixadas e autorizações operacionais por revisão não são migradas por conveniência.
- Adaptadores e colisões sem contrato suficiente continuam dependentes de decisão autoral; o fechamento não certifica toda combinação possível. Reworks de Cronos, Thalya, Myrka e Sofia, particularidades de Maelgrave, Apagar/Escrever e Liberação selada conservam seus limites. Nenhum conteúdo particular foi cadastrado por este aceite.
- Balanceamento depende de playtest e seleção autoral. [Pendências de reconciliação](decisoes-remanescentes-reconciliacao.md) e relatórios dos lotes preservam lacunas específicas; registros históricos não são apagados nem promovidos a regras vigentes.

### Ressurgimento

Instintivo e voluntário permanecem exatamente no estado homologado. Instintivo exige morte verdadeira. Voluntário prepara solicitação deliberada e aprovação explícita do mestre em circunstância narrativa excepcional, sem limiares numéricos inventados. Ambos compartilham uma única oportunidade persistente por personagem/campanha; nenhum segundo contador ou reserva. Uso desconhecido não significa disponível.

Ativação efetiva segue bloqueada até existir ficha temporária de ápice e bot suficientes. A ficha ordinária não substitui o ápice. Preservados perda total de controle, comportamento descontrolado, arsenal, integridade, recuperação e despertar CD30. Nenhum gerador ou bot implementado. Pendências autorais:HP/Energy integrais no voluntário; equivalência para híbridos divinos; ação e janela exatas voluntárias. [ADR0031](decisions/0031-ressurgimento-voluntario-preparacao.md).

## Consolidação e rastreabilidade operacional

A revisão prévia confirmou branch/HEAD, índice vazio, ausência de operação Git pendente, todos os caminhos candidatos e git diff --check sem erros. Origin é o remote oficial G-Nicacio/dual. Fetch confirmou origin/main ancestral da branch de desenvolvimento e main local também ancestral, permitindo fast-forward sem conflito ou código funcional adicional.

CI/CD revisado:o único workflow, Fundação, executa verificações em push/pull_request, sem tarefa de deploy. Consulta autenticada mostrou zero webhooks, zero ambientes e zero deployments; Pages não configurado e main sem proteção no momento da consulta. Não foi identificada publicação automática em produção decorrente da consolidação. Pushes podem executar CI, que é verificação remota separada da homologação local aceita.

O commit de consolidação e os HEADs efetivos, confirmação dos pushes, estratégia de merge, contagens, SHA256 e auditorias dos checkpoints são registrados no relatório externo de encerramento ao lado dos ZIPs em Downloads/Dualidade/Checkpoints. Não se escreve o hash do próprio commit em um de seus arquivos. Cada checkpoint definitivo usa exclusivamente git archive do HEAD da main correspondente, conferido membro a membro contra os blobs Git e por extração independente. Candidatos/evidências anteriores permanecem preservados; não integram indiscriminadamente a árvore versionada.

## Condições para a Fase09

Preparação documental do Gerador Automático de Fichas autorizada somente após concluir a consolidação integral da08. Implementação exige novo GO do diretor e lotes delimitados, reutilizando os contratos existentes e respeitando os oito gates, definições verificadas, elegibilidade e autorização de geração. Não cadastrar fichas particulares, habilitar talentos/Vox reais nem implementar bots. A09 depende de02–04 e08; o ápice do Ressurgimento depende também do futuro controlador da10. A aprovação da08 não resolve essas dependências automaticamente.

Estado técnico definitivo:**FASE08 ENCERRADA**. Após a confirmação operacional, o ponto de parada é **FASE08 ENCERRADA, CONSOLIDADA E INTEGRADA À MAIN — FASE09 AGUARDANDO GO DE IMPLEMENTAÇÃO DO DIRETOR**.

## Integração e checkpoint principal confirmados

Consolidação3d061fb publicada na branch codex/l04-b e integrada à main por fast-forward, sem conflitos; novo fetch confirmou ambas as referências remotas. Checkpoint principal Dualidade_Fase08_FINAL_3d061fb.zip:547 arquivos conferidos membro a membro e por extração independente, SHA256 e092672e10c4874adbc58e2a0ec89bd3849900d19f17c1a3d05e49b880ad02af. A fonte funcional não recebeu alteração; representação Git conserva os dois casos CRLF/LF já auditados como equivalentes.

Após esse checkpoint, [planejamento da09](planejamento-fase-09.md) preparado apenas como documentação em commit separado; um novo checkpoint corresponde à main mais recente. Nenhum gerador ou bot foi implementado. Relatório externo identifica ambos os checkpoints e confirma os HEADs efetivos, evitando hash autorreferente neste arquivo. **FASE08 ENCERRADA, CONSOLIDADA E INTEGRADA À MAIN — FASE09 AGUARDANDO GO DE IMPLEMENTAÇÃO DO DIRETOR**.

## Correção da infraestrutura de checkout da CI

[Relatório específico](ci-checkout-relatorio.md):formato SHA-256 explícito na inicialização do checkout e conferência de formato/HEAD do evento. Reprodução isolada confirmou a incompatibilidade anterior; fonte homologada preservada, sem implementação da09. O resultado efetivo no GitHub e o novo checkpoint da main são registrados no relatório externo atualizado, sem transformar a homologação local em alegação de CI verde.
