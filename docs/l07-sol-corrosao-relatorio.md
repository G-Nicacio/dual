# L07-SOL/COR — candidato para QA

19/12/2026. Autorização exclusiva do diretor Gustavo para fraqueza solar ambiental e Corrosão Maldita, incluindo as três decisões autorais posteriores. Base real `b7a587a`, branch `codex/l04-b`, working tree inicialmente limpa. L00–L06 e P07 preservados. Sem stage, commit, push, deploy, regeneração ou L08. Parar para auditoria do Leonardo e aceite do diretor.

## Resultado e decisões implementadas

1. Três ticks independentes com `floor(base × 0,15)` para deusa pura ou `floor(base × 0,075)` para híbrido divino ascendido. Não há transporte de frações. Base100 no híbrido produz7+7+7=21.
2. O tick solar considera exclusivamente a incidência autoritativa no fim da rodada global. Mudar sombra→sol antes da fronteira aplica o tick inteiro; sol→sombra não aplica. Nenhuma média ou proporção temporal.
3. Drenagem solar ocorre antes das cobranças de manutenção. Com R10000 e Energy1200, o sol deixa200 e a manutenção400 não pode cobrar; após decisão persistida e saldo corrigido para500, a retomada cobra400, deixa100 e não drena novamente.

Regras, catálogo, fase, planejamento, pendências e matriz foram reconciliados com estas decisões. Q08-10/Q08-11 e P08/P09 mantêm apenas os resíduos realmente abertos. [ADR0021](decisions/0021-l07-sol-corrosao.md) registra representação, proveniência e fronteira.

## Escopo funcional

- Motor solar puro com incidência direta/nublada/ausente explícita; fraqueza racial via evidência já existente, saldo positivo sem excedente em HP, dano em Moribundo e origem solar não regenerável. Estoque verdadeiro/reserva protegida preservados; sem Eco, ação ou sobrecarga.
- Mestre administra incidência e fonte pelo comando de Recursos17, com prévia/cancelamento/confirmação e revisão. Painel e metadados completos são privados do mestre. HTTP, hub e exportação seguem as projeções autorizadas existentes.
- Corrosão é capturada no impacto maldito direto já mitigado, antes do clamp por HP. Base600 gera90 por tick mesmo com apenas100HP. Hartowanie atua apenas no original. Zero ou residual não cria instância. Instâncias guardam impacto, componentes, fontes e agenda própria; o alvo é a ficha proprietária.
- Moribundo não recebe corrosão convencional, mas a duração avança sem backlog. Encerramento de Ascensão divina purga e bloqueia reentrada até o fim original. Trwanie guarda impacto e ticks, depois liquida sem nova mitigação/corrosão. P07 e seus ledgers permanecem intactos.
- Relógio global, pausa, turno extra, reconexão, replay e retomada usam marcadores persistidos. Falha no outbox reverte a transação inteira; quatro confirmações concorrentes produzem uma aplicação. Sem migração, dependência nova ou importação canônica.

## Verificação local

SDK .NET10.0.405, Node24.21.0/npm11.19.0 e PostgreSQL18.7 locais. Dependências existentes reaproveitadas; nenhuma instalação. Bancos descartáveis UTF-8 `dualidade_l07_test` e `dualidade_l07_e2e` em127.0.0.1:54339, com dados/credenciais exclusivamente sintéticos. Nenhum banco de produção foi usado.

Primeiro foram formatados apenas os arquivos C# alterados. Em seguida, a homologação equivalente a `scripts/verify.ps1 -RequireDatabase -EndToEnd` foi executada por `.tools/verify-l07-final.ps1`: build, formato global, .NET/PostgreSQL reais, Node, seed fictício, lint, build/budget frontend e Playwright Chromium completo. O runner usa `--no-restore`/dependências instaladas; não omite os critérios funcionais.

**931 .NET/PostgreSQL +10 Node +65 Chromium =1006 testes aprovados, zero falhas e zero pulos. Execução final exit0. Build .NET sem avisos/erros, formato global, seed, lint, TypeScript/Vite e orçamento do bundle aprovados (maior chunk305,88kB, teto500kB; total550,13kB). Chromium completo:65 aprovados em5,6min.**

O log contém o aviso de ambiente NO_COLOR/FORCE_COLOR e o erro de importação intencional exercitado pelo teste de recuperação de módulo; o cenário passou e não representa falha da homologação.

Evidências locais (ignoradas pelo Git, disponíveis neste workspace):

| Evidência | Conteúdo |
| --- | --- |
| `.tools/l07-format.log` | Formatação inicial dos C# alterados |
| `.tools/l07-isolated-focused.log` | Primeira passagem dos motores isolados:17 casos aprovados |
| `.tools/l07-boundary-focused.log` | Primeira integração de fronteira:6 casos aprovados |
| `.tools/l07-transaction-focused.log` | Fluxo PostgreSQL transacional aprovado |
| `.tools/l07-regression-dev.log` | Regressão intermediária:927 .NET aprovados |
| `.tools/l07-focused-final.log` | Recorte final L07:27 .NET/PostgreSQL aprovados, zero falhas/pulos |
| `.tools/l07-chromium-focused.log` | Cenário Chromium L07 aprovado |
| `.tools/l07-acceptance.log` | Homologação integrada final, saídas por etapa |
| `.tools/verify-l07-final.ps1` | Comandos exatos da homologação |

Os logs locais não integram um futuro checkpoint via `git archive`; este relatório registra as contagens e resultados. Docker e CI remoto não foram executados.

### Cobertura nova e rastreabilidade

| Testes | Casos .NET novos | Matriz/aceite |
| --- | ---: | --- |
| `SolarExposureTests` |12| R008, L07-SOL-FIM: incidência, saldo, forma, Assimilação, reserva protegida, Moribundo, Trwanie e HP não registrado |
| `CorrosionTests` |7| R009/R010/R021/R022: floor, base pré-clamp, zero, residual, instâncias, backlog, saída/reentrada e queda simultânea sem prioridade |
| `RacialBoundaryTests` |7| L07-SOL-FIM/MAN, R005/R007/R024: snapshot, manutenção pós-sol, pausa/retomada, turno extra, Hartowanie, Trwanie pago e guards |
| `RacialEffectsTransactionTests` |1| Autorização, prévia pura, rollback outbox, concorrência/replay, nova instância de serviço, retomada e projeção privada |

Um cenário Chromium adicional passa por UI de exposição, prévia cancelada/confirmada, reconexão, Trwanie solar, três rodadas de corrosão e sigilo HTTP/hub/exportação. Os64 cenários anteriores foram preservados; ajuste no helper apenas permite estoque sintético explícito, mantendo seu default anterior.

### Falhas intermediárias e correções

- Fixture de Assimilação inicialmente carregava orçamento de Ascensão incompatível; corrigida para estado legitimamente assimilado, sem alterar elegibilidade de produção.
- Fixture PostgreSQL não preenchia o motivo obrigatório de comando do mestre; corrigida para seguir o contrato vigente, sem enfraquecer a validação.
- Chromium tentava Escape antes de o diálogo estar visível e consultava o alvo após trocar somente o hash sem carregar sua ficha; adicionadas esperas observáveis e reload da rota. Nenhuma validação de produto removida.
- Um script auxiliar de edição teve declaração JavaScript duplicada e foi corrigido antes de aplicar a edição. As falhas intermediárias não foram convertidas em skips.

## Limites e perguntas remanescentes

As três questões respondidas pelo diretor estão encerradas; não precisam de nova confirmação. Permanecem agrupadas somente as combinações sem contrato:

1. **Outras fronteiras simultâneas:** qual ordem aplicar entre recuperação, expiração de efeito/forma, periódicos, término de Trwanie e efeitos raciais quando a ordem muda o resultado? A prioridade sol→manutenção não responde essas outras combinações. Guards recusam a confirmação antes de alterar o estado nessas situações. Trwanie com manutenção viável recebe e conserva os ticks normalmente.
2. **Fontes concorrentes:** qual regra de ordem/atribuição usar quando duas corrosões na mesma fronteira poderiam derrubar o alvo? Não foi escolhido um vencedor por ID nem rateio de analytics. Instâncias independentes com resultado comutativo funcionam; múltiplas fontes solares seguem sem contrato.
3. **Alinhamento temporal e exceções:** como alinhar encontro iniciado fora da grade global de10s ao cruzar estes efeitos? Quais identidades excepcionais e danos manuais possuem prova suficiente de elegibilidade/origem direta? Não há conversão automática por aparência, nome ou texto livre. Identidade desconhecida conserva impacto pendente sem presumir fraqueza/imunidade ou dano retroativo; exposição solar desconhecida exige arbitragem.

O dano solar usa percentuais decimais dos motores atuais; nenhuma política adicional de arredondamento solar foi criada. Apenas a corrosão recebeu o floor autoral. Com HP não registrado, Energy positivo ainda pode ser drenado; dano com saldo zero exige saúde registrada.

Dano manual genérico sem componentes diretos tipados não gera corrosão automaticamente. Não há astronomia, sombra geométrica, regeneração demoníaca completa, tabela/Eref novo, Doskonałość, Ressurgimento, Relíquias, Expansão, Analytics ou L08. Pendências de regeneração e novas reduções cumulativas de HPmax continuam fora do escopo.

## Inventário exato

32 arquivos do candidato; nenhum arquivo preexistente estava alterado no início. Os auxiliares/logs ignorados em .tools não fazem parte deste inventário versionável.

- `Dualidade_Codex/01_REGRAS_NORMATIVAS.md`
- `Dualidade_Codex/02_DECISOES_PENDENTES.md`
- `Dualidade_Codex/03_MATRIZ_DE_TESTES.md`
- `Dualidade_Codex/04_CATALOGO_E_IMPORTACAO.md`
- `Dualidade_Codex/fases/08_sobrenatural.md`
- `docs/decisions/0021-l07-sol-corrosao.md`
- `docs/decisoes-remanescentes-reconciliacao.md`
- `docs/handoff.md`
- `docs/l07-sol-corrosao-relatorio.md`
- `docs/planejamento-fase-08.md`
- `docs/progress.md`
- `src/Dualidade.Application/Campaigns.cs`
- `src/Dualidade.Domain/RacialEffects.cs`
- `src/Dualidade.Domain/Resources.cs`
- `src/Dualidade.Rules/CombatEngine.cs`
- `src/Dualidade.Rules/CombatImpactRules.cs`
- `src/Dualidade.Rules/CombatTurns.cs`
- `src/Dualidade.Rules/CorrosionRules.cs`
- `src/Dualidade.Rules/EnergyRules.cs`
- `src/Dualidade.Rules/RacialBoundaryRules.cs`
- `src/Dualidade.Rules/ResourceEngine.cs`
- `src/Dualidade.Rules/ResourceTime.cs`
- `src/Dualidade.Rules/SolarExposureRules.cs`
- `src/Dualidade.Tests/CorrosionTests.cs`
- `src/Dualidade.Tests/RacialBoundaryTests.cs`
- `src/Dualidade.Tests/RacialEffectsTransactionTests.cs`
- `src/Dualidade.Tests/SolarExposureTests.cs`
- `src/Dualidade.Web/src/RacialEnvironment.tsx`
- `src/Dualidade.Web/src/ResourceEditor.tsx`
- `src/Dualidade.Web/src/api.ts`
- `src/Dualidade.Web/src/resources.ts`
- `src/Dualidade.Web/tests/resources.spec.ts`

## Entrega e parada

Homologação integrada aprovada localmente, candidato ainda não aceito pelo QA/diretor. PostgreSQL descartável e helper L07 encerrados após conferência dos processos e diretório; porta54339 fechada, dados preservados. HEAD permanece `b7a587a`, branch `codex/l04-b`; alterações locais sem stage/commit. Nenhum push, deploy, ZIP/checkpoint novo ou avanço de lote. [Handoff](handoff.md) e [progresso](progress.md) atualizados.
