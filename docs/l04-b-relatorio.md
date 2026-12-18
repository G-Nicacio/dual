# L04-B — Strahl convencional no combate real

## Aceite e revisão localizada antes do checkpoint

O prompt de L04-C1 autorizou o aceite condicionado à revisão final. O diff recebido correspondia exatamente aos23 arquivos reportados. Revisados compromisso, reação persistente, liquidação, autorização, rollback e projeções. Encontrado e corrigido um desvio: ManifestationPaymentRules aceitava políticas Strahl na ativação manual genérica, permitindo dano fora dos gates de combate. Agora a rota exige o executor conjunto; ativação e composição imediata recusam sem mutação. Pagamento avulso não letal de Recursos mantém somente a fundação expressamente preservada no ADR0012, sem disparo/efeito; letal/igual continuam bloqueados. Ataque/cura/teleporte genéricos já recusavam políticas Strahl.

Nova regressão e composições relacionadas: **60 testes focados passaram, zero falhas/pulos**, em `.tools/l04-b-review-focused.log/.exit`. Os350.NET/10Node/3Chromium abaixo são evidências anteriores aceitas pelo diretor, não repetidas por formalidade. O pacote final tem24 arquivos (um adicional: Rules/ManifestationPaymentRules.cs),14 métodos novos/21 casos.NET e2 cenários Chromium. Aceite local concluído; autorizado consolidar somente L04-B e depois implementar C1 na mesma branch, sem merge/push/deploy. Os registros de candidato abaixo documentam a entrega anterior.

18/12/2026. Candidato concluído para QA local, ainda sem aceite e **sem commit de L04-B**. Autorização exclusiva no prompt do diretor; ADR0016 prevalece. Não encerra L04 nem autoriza L04-C1.

## Entrega

Strahl convencional integrado ao comando de ataque, à reação defensiva e ao planejador da arena existentes. Principal, 60 m, referência 5.000, dano fixo 800 maldito, acerto d20 + MOD(VON) + maestria atual. Sem escala de dano por VON, investimento, Eco ou benefícios Expert/Mestre. Preserva mitigações, cobertura, condições, política de dados, proteção de estoque e sobrecarga por manifestação. Trwanie do conjurador bloqueia mesmo com saldo suficiente.

Reutiliza CombatEngine/CombatSession, CombatValidation, CombatMath, DiceTape, CombatImpactRules/HealthRules, EnergyRules, SpatialExecution, CampaignService, bloqueio transacional do CampaignStore, recibos, auditoria/outbox e projeções. Nenhum segundo motor, serviço, dependência ou migração SQL. Fixture sintética continua disponível; constantes e liquidação vital são compartilhadas em StrahlRules.

### Definição, conhecimento, acesso e execução

- O mestre vincula explicitamente um ataque do perfil a `strahl: { id, version }`, uma DefinitionPin da campanha. Não se identifica capacidade pelo nome, não se cria ID canônico nem se importa conteúdo automaticamente.
- A revisão deve estar verificada, ser racial, ativa/principal, ataque de VON a 60 m, com efeito único de sucesso de 800 maldito e maestria indicada. Dados incompatíveis, recursos adicionais, área, duração explícita, manutenção, limite de usos ou cooldown não são executados por este adaptador.
- Exige Access.Eligible/Known, perfil aprovado pelo mestre e política **individual da ficha** referenciada pela definição: Strahl, própria, ref5.000, ignora Limite, sobrecarga habilitada, vital habilitado, sem Eco/manutenção, identidade igual à definição. Aptidão racial sozinha não cria política, conhecimento nem ataque. Aprendizado e aquisição racial não foram automatizados.
- Em cada execução revalida revisão fixada no escopo do encontro, selo individual, forma/natureza racial atuais, vida, VON efetiva, turno, principal, corpo, alcance/linha de efeito, custos e condições. Usa a maestria numérica atual. Acesso demoníaco convencional confirmado autoriza sacrifício; o antigo VitalPaymentEligible do pagamento avulso não vira uma exigência de aquisição adicional nem é concedido/persistido pelo disparo. Formas excepcionais de Ressurgimento não recebem executor automático.
- O backend reconstrói os números convencionais; campos de dano, atributo, custo, alcance, arma, Eco ou bônus enviados no perfil não substituem a regra. Jogadores só selecionam ataque/alvo pelos comandos autorizados existentes. O catálogo/ficha/perfil são configurados explicitamente pelo mestre nos editores existentes; nenhuma campanha foi habilitada por seed autoral.

### Ordem transacional

1. Prévia e declaração validam sem cobrar e sem RNG. A declaração pode abrir a janela defensiva persistente existente, **antes do compromisso**. Mantém principal, HP, Energy e sobrecarga. O mestre ainda pode cancelar essa declaração não comprometida pelo fluxo existente.
2. Na resposta, revalida estado, acesso, geometria, defesa e impressão do custo aprovado. A impressão inclui revisão da capacidade, cobrança, custo vital, HP atual/máximo e consequência vital. Mudança exige revisão/novo consentimento; rejeição técnica não cobra recursos de ataque.
3. No candidato da mesma transação: compromete Energy disponível, registra sobrecarga uma vez, consome principal e a reação escolhida; registra `strahl_energy_committed`.
4. Usa o RNG de combate e resolve acerto/erro, crítico sem Eco e dano/mitigação do alvo. Registra `attack` **antes** da liquidação vital, inclusive no erro.
5. Liquida a parcela VitalCost diretamente via saúde, sem mitigação: custo menor que HP permanece vivo; igual entra em Dying/sobrevivência normal; superior marca Dead diretamente, sem exceção automática. Registra `strahl_vital_settled`. EndTurn continua funcionando para os três casos, com teste de sobrevivência apenas para Dying.
6. Snapshot, recibo, auditoria e outbox são persistidos juntos. Não existe uma janela persistida entre Energy comprometida e liquidação vital que possa ser abandonada para escapar do custo. Falha de dados ou persistência descarta o candidato inteiro. A repetição retorna recibo, sem novo disparo, RNG ou pagamento.

Arena conserva a impressão vital da confirmação durante a aproximação; um perigo no trajeto não autoriza silenciosamente um novo custo letal. Movimento/perigos já legitimamente executados seguem as regras anteriores da arena; sem disparo ou custo de ataque até nova confirmação. Nenhuma regra ficcional nova de cancelamento/interrupção foi criada.

R001: controle80%, referência5.000 e saldo4.000 geram demanda6.250, déficit2.250 e sacrifício45% HPmax. Testes usam HPmax1.000 e HP atuais500/450/400: dispara e termina50 Alive/0 Dying/0 Dead. Erro também cobra. Avulso que zera HP segue recusado no comando de Recursos.

### Interface e sigilo

Reutiliza seleção de ataque/alvo e confirmação do combate/arena. Exibe alcance na lista do combate; prévias autoritativas exibem Energy e eventual sacrifício, com aviso explícito de sobrevivência ou morte antes de confirmar. Erros de acesso têm mensagens em português. Histórico apresenta disparo e recibos vitais apenas ao pagador/mestre. O controlador do alvo conserva somente o histórico autorizado do ataque: não recebe custos vitais, estoque, natureza racial ou detalhes reservados. Testes Chromium conferem snapshot, exportação, WebSocket e reconexão. Code splitting preservado; maior chunk302.662 bytes (<500.000).

## Arquivos e quantidade

23 arquivos neste candidato: 18 edições e5 novos. 13 métodos novos de teste .NET, total20 casos, e2 cenários Chromium novos. Nenhuma dependência, tabela, migração SQL ou alteração normativa/catálogo autoral.

| Área | Arquivos |
| --- | --- |
| Domain | Combat.cs; Spatial.cs — vínculos/prévias opcionais e consentimento da trajetória |
| Rules | **StrahlRules.cs novo**; CombatValidation.cs; CombatAttackResolution.cs; EnergyRules.cs; StrahlFixtureRules.cs; SpatialExecution.cs |
| Application | Campaigns.cs; ArenaCommands.cs; CombatProjection.cs |
| Web/src | **CombatVitals.tsx novo**; CombatPanel.tsx; ArenaPanel.tsx; combat.ts; arena.ts; api.ts |
| Testes | **StrahlCombatTests.cs e StrahlCombatTransactionTests.cs novos**; Web/tests/combat.spec.ts |
| Documentação | este relatório novo; progress.md; handoff.md |

## Verificações realmente executadas

SDK local .NET10.0.405 e dependências existentes, sem restore/instalação desnecessária. Cluster isolado `.tools/pg-l04b-disposable-20261218`, host127.0.0.1/porta54339, bancos **dualidade_l04b_test** e **dualidade_l04b_e2e**; host/porta foram conferidos no servidor. Não se usou configuração de campanha real. Helpers/logs/DB ficam ignorados em `.tools/`.

Ao concluir, cluster e helper próprios foram encerrados, com caminho/PIDs conferidos; dados descartáveis preservados. API/Vite dos testes também encerrados pelo Playwright. Para repetir neste ambiente, iniciar o helper local `.tools/run-pg-l04b.mjs` e fornecer as mesmas conexões descartáveis; não reutilizar configuração real.

| Comando/recorte | Resultado final | Evidência local ignorada |
| --- | --- | --- |
| `dotnet format Dualidade.sln --no-restore --include <C# alterados/novos>` | exit0 | .tools/l04-b-format.log/.exit |
| `dotnet format Dualidade.sln --verify-no-changes --no-restore` | exit0 | .tools/l04-b-format-verify.log/.exit |
| `dotnet build Dualidade.sln --no-restore --nologo` | exit0;0 warnings/erros | .tools/l04-b-build.log/.exit |
| `dotnet test src/Dualidade.Tests --no-build --no-restore --filter <recorte abaixo>` | **350 passaram;0 falhas;0 pulos** | .tools/l04-b-dotnet.log/.exit; filtro exato em l04-b-dotnet-filter.txt |
| `node --test scripts/catalog-inventory.test.mjs` | **10 passaram;0 falhas/pulos**, exit0 | .tools/l04-b-node.log/.exit |
| `npm run lint` | exit0 | .tools/l04-b-web-lint.log/.exit |
| `npm run build` (tsc, Vite, check:bundle) | exit0; maior chunk302.662 bytes | .tools/l04-b-web-build.log/.exit |
| `dotnet run --project src/Dualidade.Api --no-restore -- --seed-dev` com conexão descartável | exit0, apenas fixture E2E | .tools/l04-b-seed.log/.exit |
| `npx playwright test tests/combat.spec.ts --grep 'Strahl L04-B\|combate: confirmação, reação persistida' --reporter=line` | **3 passaram;0 falhas/pulos**, exit0 | .tools/l04-b-chromium.log/.exit |
| `git diff --check` | exit0 | executado antes do checkpoint e na entrega |

Recorte .NET: Strahl, Combat (inclusive composições), Arena, ResourceTests/ResourceTransactionTests, RacialAccessTests/RacialAscension, ManifestationImpactTests/ManifestationOverloadTests, VoxInstantTests e TableRulesTests/TableTransactionTests. São regressões das áreas compartilhadas e de pausa/correção/transação, **não a suíte integrada completa de fechamento da Fase08**. Não somar os 33 testes intermediários filtrados por Strahl aos350 finais: eles estão incluídos.

Cobertura nova: três fronteiras vitais e ordem, erro/crit sem d4 de Eco, configuração manipulada, perda de conhecimento/política/aptidão/selo, principal/corpo/Trwanie/alcance, resistência maldita e Esquiva paga, prévia pura e sigilo, controle/Limite/protegida/maestria atual/sobrecarga individual, aptidão vital sem grant legado, arena0m e linha de efeito revalidada, cobertura sem Expert, perigo na aproximação, EndTurn e sobrevivência, comandos reais GM/jogador, persistência/reconexão, replay concorrente, rollback integral ao rejeitar outbox e recibo único. Chromium: morte no combate e igualdade na arena, revisão sem mutação, fechar confirmação, reação reconectada/Bloqueio pago/replay/sigilo; mais regressão convencional anterior.

Durante desenvolvimento houve ajustes de compilação/anotações de nulidade e de fixtures (motivo administrativo, visibilidade, configuração antes da inicialização do ledger e identidade própria de política); uma rodada local inicial sem conexão pulou a regressão PostgreSQL. Tudo corrigido e reexecutado com conexão descartável; somente os resultados finais acima compõem a entrega. Nenhuma falha final aberta. Histórico anterior de675.NET/10Node/51Chromium e aprovação DEV de L03-HF/A.1 são evidências históricas, não resultados desta sessão.

## Git e checkpoint anterior

Consolidado **somente o checkpoint anteriormente aprovado**, após diff/check e revisão de caminhos/assinaturas sensíveis versionadas (credenciais encontradas eram fixtures documentadas):

- Commit `3b691b8f0e81084af4b4df310112ab26ca0c3c3463902921f7cbfb4275a33da0`: “Consolida checkpoint aprovado L03-HF e L04-A.1 e autoriza L04-B”.20 arquivos, incluindo alinhamento operacional.
- ZIP via git archive: `C:\Users\Gustavo\Downloads\Dualidade\Checkpoints\Dualidade-3b691b8.zip`.
- SHA256 `69D97E0E38CEA471422190D3257ACE05A27483CA8921B50C2CC40BC8C4291AEB`;340 entradas, sem dependências, .tools, dumps ou caminhos sensíveis identificados. Auditoria por padrões não equivale a garantia universal de ausência de segredos.
- Branch atual `codex/l04-b`, HEAD3b691b8; diff novo **não staged/não commitado**, aguardando QA e aprovação explícita. Sem push/deploy; nenhum ZIP do candidato não aprovado.

## Limites e próximo checkpoint

Sem variantes, DM01–DM04, Expert/Mestre, aprendizado racial automático, importação autoral em massa, Hartowanie, novo Trwanie, Corrosão/regeneração ou exceções narrativas. Dados sem revisão e configuração suficientes ficam desabilitados. Aparo conserva a restrição prévia do motor a ataque corpo a corpo compatível/Postura; não foi criada defesa nova para o disparo à distância. Fora da arena a geometria é a aprovação manual já existente; dentro dela usa volumes, linha de efeito e cobertura reais. Não se automatiza exceção para personagem importante nem Ressurgimento Instintivo.

Docker/CI remoto e suíte integrada completa não executados. Configuração/autorização de conteúdo racial autoral continua com o diretor/mestre; nenhuma nova dúvida ficcional bloqueou este adaptador convencional. As pendências dos lotes seguintes permanecem abertas. Próximo passo: **QA de L04-B**, depois aprovação explícita para consolidar seu commit/ZIP. Somente com nova autorização avaliar L04-C1 (benefícios especializados), sem avanço automático.
