# L04-C1 — candidato para QA

Escopo exclusivo: Expert/Mestre de Strahl convencional e DM01–DM04 adquiridos legitimamente. Concluído localmente, **sem aceite/commit de C1**, sem avanço a C2 ou encerramento de L04. Não houve importação autoral, dependência ou migração SQL.

## Checkpoint anterior e revisão de B

Diff recebido correspondia aos23 arquivos de L04-B. Revisão localizada confirmou ordem Energy→disparo→vital, janela anterior ao compromisso, autorização, recibos, rollback e projeções. Corrigido desvio real: ativação manual de manifestação aceitava política Strahl sem passar pelo acesso/executor conjunto. ManifestationPaymentRules agora recusa essa rota; composição imediata também. **60 regressões afetadas passaram**,0 falhas/pulos (`.tools/l04-b-review-focused.log/.exit`). Evidências anteriores350.NET/10Node/3Chromium foram aceitas pelo diretor e não repetidas como formalidade do checkpoint.

B final24 arquivos consolidado em `af898f2c1655c77174972846709d38b45c9429046b4d779792aa3618f8e42eea`, mensagem “Integra Strahl convencional ao combate e fecha desvio da ativação genérica”. Branch conservada **codex/l04-b**, sem merge/troca/push. ZIP aprovado: `C:\Users\Gustavo\Downloads\Dualidade\Checkpoints\Dualidade-af898f2.zip`; SHA256 `7EAB55AF03A940935D7A06C25017B2ACECDC4BEADF6057B77F8B55BD5EA9BB53`,345 entradas. Auditoria de326 caminhos versionados/candidatos e assinaturas de chaves/tokens não identificou padrões privados; caminhos de dependências/.tools/dumps excluídos. Isso não é garantia universal de ausência de segredos. Metadados locais em `.tools/l04-b-approved-checkpoint-final.json`.

## Decisões e comportamento

[ADR0017](decisions/0017-l04-c1-especializacoes.md) registra a composição multiplicativa aprovada pelo prompt e as respostas explícitas do diretor: **gatilho Mestre em2m fixos**, **oportunidade sem nova defesa ativa**. Complementa ADR0016; propostas antigas de desconto vital de DM03 e composição pendente não prevalecem neste recorte.

- Expert(rank4+) retira somente o bônus de cobertura2/5. Alcance, paredes/linha de efeito, cobertura total, percepção e demais defesas continuam obrigatórios. Prévia informa o benefício sem revelar geometria reservada.
- Mestre(rank5) entra nas fronteiras/janelas existentes de oportunidade da arena e da geometria manual aprovada. Exige entrada efetiva, acesso atual, reação, vida/condições e pagamento. Não usa principal nem abre defesa/encadeamento novo. Desengajar, movimento forçado e teleporte conservam exclusões do pipeline anterior. Percepção/localização e visibilidade dos controladores são verificadas antes de oferecer a capacidade, inclusive contra mover oculto. No controle compartilhado, a janela e o comando são filtrados por espectador: o conhecimento de um controlador não autoriza o outro a ver ou atacar esse alvo.
- A reação usa o mesmo candidato conjunto: Energy/sobrecarga/reação → disparo → liquidação vital. Quem reage pode ficar Alive/Dying/Dead; não se cancela cobrança já comprometida. Se o mover cair, interrompe o trajeto; se continuar apto, exige confirmação de continuação. Fronteiras e IDs elegíveis persistem; reconexão/retomada/replay não duplicam oportunidade.
- Talentos usam efeitos tipados **StrahlProjection, StrahlConcentratedDamage, StrahlProximity e StrahlDevastation**. O executor confere aquisição, versão/custo, revisão publicada/verificada, requisitos e limites. Nome textual, raça e maestria não concedem talento. Conteúdo recuperado não foi promovido/importado; revisões sem requisitos resolvidos continuam desabilitadas. Os exemplos dos testes são fixtures sintéticas, adquiridas pelo fluxo de ficha existente.
- DM01 soma2 ao acerto; DM02 multiplica dano convencional por1,15 sem mudar custo; DM03 aplica1,50/1,25/1,10/1 nos limites autorais, pela distância vigente entre volumes corporais da arena ou coordenadas manuais aprovadas fora dela. Não desconta HP. Função por par atacante/alvo permite reaproveitamento futuro, sem implementar feixes/variantes.
- DM04 é opção explícita, ×1,50 dano/ref. Ref7.500 entra no denominador vital; controle80% resulta9.375, déficit5.375 com saldo4.000; HPmax1.000 cobra ceil(716,66…)=717. Consome uso somente no candidato comprometido, inclusive erro; rejeição/cancelamento/replay não gastam. Usa RemainingUses/MaxUses/RechargeKind.Short do talento e a recuperação de descanso existente; longo também restaura os2 usos curtos. Escolha/usos/custo vital entram no consentimento e fingerprint de plano/declaração/trajetória.
- Bônus ofensivos se multiplicam antes de crítico/mitigações, preservando precisão intermediária e floor final já existente. Regressões:800/920/1.200/1.380/2.070 e crítico3.105. Nenhum bônus permite Eco ou saldo protegido.

UI existente ganhou escolha DM04 com usos restantes, prévia de maestria/proximidade/dano/custo/sacrifício e aviso vital. A reação Mestre aparece entre ataques realmente elegíveis; confirmação permite revisar/cancelar antes de gastar. Usos esgotados não deixam uma seleção antiga impedir disparo normal. Detalhes da ficha/talento/custo são restritos ao controlador/mestre; o alvo conserva só projeção autorizada do impacto. Metadados e flags opcionais preservam snapshots antigos.

## Arquivos e quantidade

32 arquivos:27 edições e5 novos. Novos: Rules/StrahlTalentRules.cs, StrahlMasterRules.cs; Tests/StrahlSpecializationTests.cs; ADR0017; este relatório. **13 métodos.NET novos/33 casos**,2 cenários Chromium novos; um teste anterior de Expert atualizado para a regra agora autorizada. Helpers e montagem PostgreSQL reaproveitados.

| Área | Edições |
| --- | --- |
| Operacional | AGENTS.md; docs/progress.md; docs/handoff.md |
| Domain | Combat.cs, Sheets.cs, Spatial.cs |
| Rules | StrahlRules, CombatAttackResolution, CombatValidation, CombatEngine, CombatMovement, SpatialExecution, ArenaRules, SheetCatalog |
| Application | Campaigns, CombatProjection, ArenaCommands, ArenaProjection |
| Tests | StrahlCombatTests, StrahlCombatTransactionTests; Web/tests/combat.spec.ts |
| Web/src | CombatVitals, CombatPanel, ArenaPanel, api.ts, combat.ts, arena.ts |

## Validação real

Reutilizado cluster **descartável** `.tools/pg-l04b-disposable-20261218`,127.0.0.1:54339, bancos dualidade_l04b_test/e2e. Porta foi conferida antes de iniciar; log do servidor confirmou host/porta. Sem configuração de campanha real, reinstalação de dependências ou suíte integrada completa. SDK10.0.405/Node24.21.0/npm11.19.0 existentes.

| Comando/recorte | Resultado final |
| --- | --- |
| `dotnet format Dualidade.sln --no-restore --include <C# alterados/novos>` | exit0 |
| `dotnet format Dualidade.sln --verify-no-changes --no-restore` | exit0 |
| `dotnet build Dualidade.sln --no-restore --nologo` | exit0;0 warnings/erros |
| `dotnet test src/Dualidade.Tests --no-build --no-restore --filter <recorte relacionado>` | **395 passaram;0 falhas/pulos**, exit0 |
| `node --test scripts/catalog-inventory.test.mjs` | **10 passaram;0 falhas/pulos**, exit0 |
| `npm run lint`; `npm run build` (tsc/Vite/check:bundle) | exit0; maior chunk **302.986 bytes** (<500.000) |
| `npx playwright test tests/combat.spec.ts --grep 'Strahl C1\|Strahl L04-B' --reporter=line` | **4 passaram;0 falhas/pulos**, exit0 |
| `git diff --check` | exit0 |

Evidências ignoradas: `.tools/l04-c1-{format,format-verify,build,dotnet,node,web-lint,web-build,chromium}.{log,exit}`. Filtro exato em `.tools/l04-c1-dotnet-filter.txt`: Strahl/Combat/Arena/Resources/RacialAccess/RacialAscension/ManifestationImpact/Overload/VoxInstant/Table e TalentRequirement. A repetição de regressões compartilhadas se justifica pelas alterações C1 nesses componentes; não é reaceite formal de B nem fechamento da Fase08. Não somar execuções intermediárias aos395 finais.

Cobertura nova inclui aquisição real/versão inválida, valores e limites exatos, movimentação/volumes, custo normal/amplificado, crítico/mitigação/sem d4 de Eco,0/1/2 usos, erro/cancelamento/rejeição, fingerprints distintos, curto/longo autorizados, Expert0/2/5/total, Mestre indisponível/entrada efetiva/sem principal/sem defesa extra, três fronteiras vitais/continuação/interrupção, ocultação, snapshot/reconexão, comandos reais PostgreSQL, falha no outbox e replay concorrente. Chromium cobre opção inicialmente desligada, avisos/fechar confirmação, composição, Mestre reconectado, replay e sigilo, mais dois cenários sem talentos.

Verificação complementar: a fixture dos três casos de retomada foi fortalecida para deixar uma segunda reação disponível: **3 passaram novamente**, sem reabertura da mesma fronteira,0 falhas/pulos (`.tools/l04-c1-extra-reaction-capacity.log/.exit`). Não somar aos395: são os mesmos casos. O recorte final foi reexecutado depois de fechar também o controle compartilhado e inclui as fixtures reforçadas. Cluster/helper próprios encerrados após testes, com caminho/processos conferidos e dados descartáveis preservados; API/Vite encerrados pelo Playwright.

Tentativas intermediárias corrigidas: parâmetros/nulidade de fixtures, maestria sintética não marcada Public, expectativa de saldo anterior à reconciliação de reserva e montagem de controle compartilhado sem o mestre que planejava o movimento. O teste transacional com RNG real agora verifica a trajetória conforme acerto/erro, sem presumir acerto: ambos cobram vital/uso, só o dano que derruba o mover interrompe. Uma escrita de teste usou caminho relativo errado e foi refeita no repositório. Sem falha final aberta; nenhuma regra foi ajustada para satisfazer fixture errada.

## Parada

C1 permanece em diff **sem stage/commit** sobre HEADaf898f2, na mesma branch codex/l04-b. Próxima ação: QA/aceite explícito; somente depois consolidar C1/gerar ZIP. Sem C2, variantes, aprendizado automático/importação em massa, Hartowanie, novo Trwanie/Corrosão/regeneração ou exceções de Ressurgimento. Nenhuma dúvida autoral bloqueante restante neste recorte; pendências dos lotes futuros preservadas. Docker/CI remoto e suíte completa não executados. Sem push/deploy.
