# Handoff — Dualidade

L05-QA: suite integrada DEV concluida com sucesso. .NET/PostgreSQL: 847; Node: 10; Chromium: 61; total: 918. Consulte docs/l05-qa-relatorio.md para escopo e pendencias. L06 aguarda aceite do diretor.

**Checkpoint DEV `6e23fe7` (branch `codex/l04-b`):** proprietário informou sucesso do L04-QA após HF1; ZIP real formatado recebido e verificado. Contagem final não recebida; último log antes de HF1 tinha 808/808 .NET, 10/10 Node e 57/60 Chromium. HF1 presente no ZIP. Desenho do cilindro e classificação definitiva da cura do Lebensraub pendentes. L05-A aprovado pelo diretor sem contagens; o ZIP HEAD ainda é 6e23fe7. L05-B aprovado no DEV pelo diretor, sem contagens; reconstruído A+B para preparar [L05-C](l05-c-hartowanie-combate.md). Consolidar B aprovado antes de aplicar C; o estado reservado integra proteção e fronteira global; comandos, UI e homologação pendentes. Sem push/deploy. L05-C aprovado pelo diretor, sem contagens. L05-D1 preparado: ativação autorizada e UI, D2 aguarda decisão do encerramento voluntário; ainda sem QA multiplayer. D1 + HF1 aprovados pelo diretor sem contagens; D2a preparado apenas para testes multiplayer da ativação, incluindo manutenção e reconexão. D2a aprovado pelo diretor sem contagens. D2b preparado: diretor escolheu próprio turno e gratuito; validação/execução de encerramento, UI e testes. [Contrato](l05-d2b-hartowanie-encerramento.md). QA integrado pendente. Registros abaixo são históricos e não descrevem HEAD atual.

## Git e checkpoint

- Branch real: `codex/l04-b`; HEAD `af898f2c1655c77174972846709d38b45c9429046b4d779792aa3618f8e42eea`.
- Esse commit consolida somente L04-B aprovado, mensagem “Integra Strahl convencional ao combate e fecha desvio da ativação genérica”. Diff recebido23 arquivos confirmado; revisão localizada corrigiu política Strahl na ativação manual genérica, que podia aplicar efeito sem os gates de combate. B final24 arquivos;60 regressões afetadas passaram. Não repetidos os363 testes anteriores por formalidade do aceite.
- ZIP aprovado via git archive: `C:\Users\Gustavo\Downloads\Dualidade\Checkpoints\Dualidade-af898f2.zip`; SHA256 `7EAB55AF03A940935D7A06C25017B2ACECDC4BEADF6057B77F8B55BD5EA9BB53`,345 entradas.326 caminhos versionados/candidatos e assinaturas sensíveis revisados; sem padrões privados identificados, dependências/.tools/dumps excluídos. Metadados em `.tools/l04-b-approved-checkpoint-final.json`.
- Diff C1:32 arquivos,27 edições/5 novos;13 métodos.NET/33 casos novos e2 cenários Chromium. Nenhuma migração SQL/dependência/importação autoral. Não misturar arquivos reservados ignorados. AGENTS interno segue local/ignorado; AGENTS raiz atualizado ao escopo atual.

## Fontes e decisões atuais

Ler AGENTS aplicáveis, [relatório C1](l04-c1-relatorio.md), [progresso](progress.md), ADR0016 e [ADR0017](decisions/0017-l04-c1-especializacoes.md). Consultar normas/catálogo apenas nas seções pertinentes. As propostas antigas de DM03/desconto vital e composição pendente não substituem as decisões recentes.

O prompt atual aprovou composição multiplicativa DM02×DM03×DM04 antes de crítico/mitigação, precisão intermediária, floor final de dano e ceil final de Energy. Diretor confirmou no chat: Mestre dispara convencional ao entrar em **2m fixos**, **sem nova defesa ativa**, seguindo oportunidade existente. Movimento forçado, teleporte e Desengajar conservam exclusões do motor anterior. Não restou decisão autoral bloqueante de C1; pendências de outros lotes permanecem abertas.

## Implementação

- StrahlRules continua sendo a ligação entre DefinitionPin verificada/racial/Eligible/Known, perfil aprovado, política individual e acesso racial atual. Não inventa IDs canônicos ou aquisição. Generic Combat/Manifestation/Resource mantêm seus guards; avulso que zera HP continua bloqueado. Fixture compartilha constantes/liquidação com executor real.
- StrahlTalentRules identifica efeitos tipados somente em revisões publicadas/verificadas realmente adquiridas, com versão/custo/requisitos/limites compatíveis. DM01 +2 acerto; DM02 ×1,15 dano convencional; DM03 por distância atual(≤1,5m×1,50;≤3m×1,25;≤6m×1,10;demais×1), nunca desconto vital. Arena usa volumes; fora, coordenadas aprovadas manualmente.
- DM04 é escolha explícita: ×1,50 dano/ref, ref7.500 e denominador vital7.500.2 usos/curto, restaurados também por longo via contador/descanso de talento existente. Só o candidato comprometido consome uso, inclusive erro. Sem cooldown paralelo. Composição:800/920/1.200/1.380/2.070, crítico3.105. Controle80%/saldo4.000:demanda9.375, déficit5.375, HPmax1.000→717HP.
- Expert4+ ignora só cobertura2/5; preserva paredes/linha de efeito/total/percepção/defesas. Mestre5 reutiliza crossing/janelas/IDs elegíveis de oportunidade na arena e geometria manual. Revalida acesso, reação, vida/condições, controle/pagamento e percepção/visibilidade antes de oferecer; não revela mover oculto.
- Reação Mestre sem principal/defesa extra/cadeias. Compromisso Energy/sobrecarga/reação → disparo → liquidação vital Alive/Dying/Dead em uma transação. Fronteiras e comandos persistidos impedem repetir oportunidade. Se mover cair, interrompe; caso contrário, arena pede revisão de continuação. Mesmo que quem reage morra, a cobrança e o disparo ficam registrados juntos.
- Consentimento de DM04/custo/usos/HP fixado na declaração e trajetória; fingerprint de plano distingue normal/amplificado. Prévia não altera estado. Alteração de custo vital exige novo consentimento; nenhuma janela pós-compromisso pode ser abandonada para escapar do custo.
- Controle compartilhado não transfere conhecimento: janela Mestre e permissão de resposta verificam o alvo por espectador. Um controlador que não o vê/localiza não recebe janela nem consegue disparar por conhecer seu ID.
- UI existente mostra benefícios, proximidade/dano, opção DM04/usos, Energy/vital/aviso de queda ou morte e Strahl entre respostas elegíveis. Metadados só ao controlador/mestre; exportação/hub/projeções preservados. Uso esgotado desmarca visualmente a opção e permite disparo normal.

## Verificação real desta sessão

- SDK10.0.405/Node24.21.0/npm11.19.0 e dependências já presentes. Sem reinstalação ou suíte integrada completa.
- Reutilizado cluster descartável `.tools/pg-l04b-disposable-20261218`,127.0.0.1:54339, somente dualidade_l04b_test/e2e. Porta livre antes de iniciar e host/porta conferidos no log do servidor; sem conexão de campanha real.
- Format/verify-format/build:exit0; build0 warnings/erros. **395.NET/PostgreSQL +10 Node +4 Chromium**,0 falhas/pulos. Lint/TypeScript/build:exit0; maior chunk **302.986bytes**(<500.000).
- Novos testes cobrem composição/limites, aquisição/versão, distância após movimento,0/1/2 usos/descanso/erro/rejeição/cancelamento, Expert0/2/5/total, Mestre indisponível/entrada/percepção/três fronteiras vitais/retomada/interrupção, snapshot/reconexão/replay concorrente e rollback ao falhar outbox. Chromium inclui DM04/Mestre reconectado/avisos/replay/sigilo e2 regressões B sem talentos.
- Os3 casos de retomada foram reforçados com uma segunda reação disponível e passaram novamente; não reabrem a mesma fronteira. Não somar aos395. Cluster/helper próprios encerrados depois da validação; dados preservados. Reexecução local requer iniciar `.tools/run-pg-l04b.mjs` e fornecer as mesmas conexões descartáveis, sem usar banco real.
- Evidências: `.tools/l04-c1-{format,format-verify,build,dotnet,node,web-lint,web-build,chromium}.{log,exit}`; filtro exato em `.tools/l04-c1-dotnet-filter.txt`. Ver relatório para tentativas intermediárias corrigidas. Não somar execuções intermediárias aos395 finais.
- Evidências anteriores350.NET/10Node/3Chromium são do aceite B; baseline675.NET/10Node/51Chromium é histórico ainda anterior. Docker/CI remoto não verificados.

## Limites e protocolo

Sem variantes, aprendizagem automática/importação autoral em massa, Hartowanie, Trwanie completo, novas Corrosão/regeneração ou exceções de Ressurgimento. Catálogos incompletos/requisitos não resolvidos não recebem benefícios automaticamente. Não finalizar L04.

Aguardar QA e aprovação explícita antes de consolidar C1. Só depois: selecionar arquivos correspondentes, commit local em português, auditoria de sensíveis e ZIP identificado pelo commit em `C:\Users\Gustavo\Downloads\Dualidade\Checkpoints`. C2 exige nova autorização. Manter branch atual e preservar pendências; sem push/deploy/destruição.
