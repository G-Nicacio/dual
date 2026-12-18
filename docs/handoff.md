# Handoff — Dualidade

L04-B aprovado pelo prompt de C1, após revisão localizada e correção do caminho manual genérico que aceitava política Strahl fora do executor conjunto. Nova regressão/composições:60 testes focados passaram,0 falhas/pulos. Diff recebido23 arquivos; B final24. Evidências anteriores350.NET/10Node/3Chromium aceitas, sem repetição formal. Autorizado commit/ZIP de B e implementação exclusiva de C1 nesta mesma branch; C1 deve aguardar novo aceite antes de commit. Sem C2, merge, mudança de branch, push/deploy.

## Estado e autorização

- Branch `codex/l04-b`, HEAD `3b691b8f0e81084af4b4df310112ab26ca0c3c3463902921f7cbfb4275a33da0`.
- Aprovados antes deste candidato: L00, L01 genérico, L02, infraestrutura L03, WEB-PERF-01, L04-A/A.1, L03-HF e ADR0016/alinhamento. Consolidado apenas esse checkpoint em commit “Consolida checkpoint aprovado L03-HF e L04-A.1 e autoriza L04-B” (20 arquivos).
- ZIP aprovado: `C:\Users\Gustavo\Downloads\Dualidade\Checkpoints\Dualidade-3b691b8.zip`, via git archive; SHA256 `69D97E0E38CEA471422190D3257ACE05A27483CA8921B50C2CC40BC8C4291AEB`,340 entradas. Auditoria de caminhos/assinaturas versionadas identificou somente credenciais de fixtures documentadas; sem dependências/.tools/dumps no ZIP.
- Diff L04-B:23 arquivos,18 edições e5 novos, sem stage/commit. Não incluir automaticamente material reservado ignorado. AGENTS interno continua local/ignorado; instruções operacionais estão neste handoff e no AGENTS raiz.

## Resultado e arquitetura

[Relatório detalhado](l04-b-relatorio.md) e [progresso](progress.md) trazem arquivos, comandos e evidências. Ler ADR0016, normas D04/§11 e plano L04/R001–R003 somente nas seções necessárias.

Strahl convencional usa CombatAction.Attack e reação defensiva existentes, também ArenaAction.MoveAndAttack. Não há segundo motor, dependência ou migração SQL. `CombatAttack.Strahl` é DefinitionPin explícita selecionada pelo mestre no perfil; definição verificada/racial/Eligible/Known e política individual vinculada à mesma identidade são obrigatórias, além da forma/natureza racial atuais. Sem ID canônico, importação ou aprendizagem automática. Backend reconstrói principal/60m/ref5.000/800 maldito/VON no acerto, maestria atual, sem escala de dano por VON/Eco/investimento/especialização. Selo e Trwanie revalidados.

`StrahlRules` compartilha constantes e liquidação com StrahlFixtureRules. EnergyRules mantém candidato de débito diferido **interno**, somente para executores conjuntos; ResourceEngine continua recusando pagamento avulso que zera HP. Acesso racial convencional efetivo prova aptidão vital sem conceder o flag legado VitalPaymentEligible. Nada habilita Ressurgimento automaticamente.

Prévia/declaração não cobram nem rolam. Reação persistida ocorre antes do compromisso. Resposta revalida tudo e impressão vital aprovada; em uma transação: **Energy/sobrecarga/principal/reação → disparo e evento attack, mesmo se errar → VitalCost e estado Alive/Dying/Dead**. Menor/igual/maior HP têm resultados distintos. Recibos/outbox/snapshot atômicos; não há janela persistida pós-compromisso abandonável. Perigo na aproximação não autoriza silenciosamente novo custo letal; confirmação vital fica fixada na trajetória. Movimento/perigos já executados conservam a regra prévia da arena.

UI existente de combate e arena apresenta custo/aviso de sobrevivência ou morte; histórico vital privado só ao pagador/mestre. Projeções, exportação e hub filtrados. Fora da arena geometria segue aprovação manual anterior; dentro usa volumes/linha de efeito/cobertura. Aparo segue restrição antiga a corpo a corpo compatível/Postura. Expert/Mestre, variantes, DM01–DM04, aprendizagem, importação autoral em massa, Hartowanie, novo Trwanie, Corrosão/regeneração e exceções narrativas permanecem fora deste pacote.

## Verificação desta sessão

- SDK .NET10.0.405, Node24.21.0/npm11.19.0, dependências existentes. Sem reinstalação desnecessária.
- PostgreSQL isolado próprio em127.0.0.1:54339, dados `.tools/pg-l04b-disposable-20261218`; somente `dualidade_l04b_test` e `dualidade_l04b_e2e`, host/porta conferidos. Não apontar testes para campanhas reais.
- Cluster/helper próprios encerrados após validação; dados preservados. Reexecução local requer iniciar `.tools/run-pg-l04b.mjs` e usar as conexões descartáveis do relatório. API/Vite de teste encerrados pelo Playwright.
- Format/verify-format da solução/build: exit0; build zero warnings/erros.
- **350 .NET/PostgreSQL**, **10 Node**, **3 Chromium**, zero falhas/pulos; lint, TypeScript e build frontend exit0; maior chunk **302.662 bytes** (<500.000). Não é suíte integrada completa de fechamento da Fase08.
-13 métodos .NET novos/20 casos e2 cenários Chromium novos, incluídos nos totais finais. A execução focada intermediária de33 não deve ser somada novamente. Tentativas de compilação/fixtures corrigidas estão descritas no relatório.
- Logs/exit codes ignorados: `.tools/l04-b-{format,format-verify,build,dotnet,node,web-lint,web-build,seed,chromium}.{log,exit}`; filtro exato `.tools/l04-b-dotnet-filter.txt`. Chromium: Strahl com morte no combate e igualdade na arena, reação reconectada/replay/sigilo, mais regressão convencional.
- Baseline histórico675.NET/10Node/51Chromium e aceites DEV anteriores são históricos, não esta execução. Docker/CI remoto não verificados.

## Protocolo e parada

Trabalhar um pacote delimitado. **L04-B recebeu aprovação condicionada; revisão e correção concluídas.** Consolidar B e gerar ZIP; após isso C1 fica sem commit até nova aprovação. Após cada aceite: selecionar somente arquivos correspondentes, commit local em português, revisar sensíveis versionados e gerar ZIP do commit em `C:\Users\Gustavo\Downloads\Dualidade\Checkpoints`. Não gerar checkpoint aprovado do candidato antes do aceite. Manter evidências reais, limitações e pendências; sem push/deploy/destruição.

Próximo pacote possível: L04-C1 (benefícios especializados), **somente após QA e nova autorização**. L04 ainda não encerrado. Nenhuma decisão ficcional nova bloqueou o convencional; pendências de conteúdo/lotes futuros permanecem abertas.
