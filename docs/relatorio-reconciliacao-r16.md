# Reconciliação R16 — relatório de execução

16/12/2026, America/Sao_Paulo. Base real: `30683c8`, branch `codex/fase-07`. Autorização: diretor enviou `04_PROMPT_CODEX.md` do pacote de16/12. Leitura integral de00–03 antes de editar. **Reconciliação concluída e verificada localmente:229 .NET/PostgreSQL+38 Chromium, sem falhas ou pulos, exit0 observado. Parado para auditoria Dot/Leozão e aceite Gustavo. Nenhum lote da08, inclusiveL00/L01, iniciado.** Sem push/deploy, produção, importação geral ou Analytics.

## Decisões e fontes

A [matrizD01–D13](reconciliacao-r16.md) registra fonte, regra anterior, nova disposição, artefatos, estado A/E/P/? e ação R/F/B, incluindo hashes dos cinco arquivos de entrada. Fontes emDownloads e cópias não rastreadas preservadas; buscasC dirigidas pelo relatório de recuperação anterior. Não foi repetida a leitura integral dos históricos gigantes.

[P01–P25](../Dualidade_Codex/02_DECISOES_PENDENTES.md) e [Q08-01–22](planejamento-fase-08.md) foram revisadas individualmente. A [pauta residual](decisoes-remanescentes-reconciliacao.md) remove perguntas já respondidas: idioma/cronômetro/erro deVox, agenda global, sacrifício letal, base da corrosão, piso final e impacto agregado deTrwanie, ciclo básico deHartowanie, consentimento ativo, cura deCD e nível por marco.

D01 continua adiado. Recuperar195 talentos,107 descrições e20 respostas não habilita conteúdo. Persistem oito gates de catálogo, requisitos não-ID, composição, parâmetros, executor, elegibilidade/conhecimento e habilitação individual. As duas tabelas experimentais de regeneração permanecem conflitantes; nenhuma foi escolhida ou importada.

[ADR0011](decisions/0011-reconciliacao-r16.md) sucede os pontos modificados deADR0010, que permanece intacto. Relatórios anteriores são história, não novo aceite. [MatrizR/RC/REV](../Dualidade_Codex/03_MATRIZ_DE_TESTES.md), [planoL00–L11/X08-01–15](planejamento-fase-08.md) e [mapa de telemetria](telemetria-r16.md) distinguem fundação existente, lacuna técnica e design aberto. Sublote sintético não concede acesso racial; autonomia só após futuroGO nominal.

## Código e arquivos alterados

| Bloco | Diff lógico e arquivos |
|---|---|
| R1 — progressão | `Domain/Sheets.cs`; `Rules/SheetRules.cs`, `CombatEngine.cs`, `CombatTurns.cs`; `Application/Campaigns.cs`. `AdvanceLevel=13`, mestre/motivo/+1/teto; elimina requisito, award e avanço automático deXP. Campo obsoleto nãozero recusado inclusive na inicialização. Teto natural4/6 ou6/10 independe de perda de acesso; classe/desenvolvimento preservados. Maestria manual integral continua; nível não recarregaHP/Energy. |
| R1 — interface | `Web/src/SheetEditor.tsx`, `mesa.ts`, `CombatPanel.tsx`, `api.ts`. Marco→prévia→confirmação; removeXP ativo no cabeçalho/formulários/encerramento. Histórico explicitamente inativo. |
| R2 — controle | `Domain/Resources.cs`; `Rules/EnergyRules.cs`, `ResourceEngine.cs`, `CombatValidation.cs`, `CombatAttackResolution.cs`; `Web/src/resources.ts`, `ResourceEditor.tsx`, `api.ts`. Categoria permanente0–4; somente50/80/95/100 legados exatos comprovam1–4. Percentual0 também fica ambíguo, não prova categoria especial0. PrimeiroEco+1 único antes de registrar aquisição, refund apenas do golpe; Estado95 preserva100 legítimo. Sobrecarga por manifestação intacta. Dosk somente contrato futuro. |
| R3 — contratos e estados | `Rules/AssetEngine.cs`, `CombatTurns.cs`, `EnergyRules.cs`. Retirada unilateral preserva Liberação ativa e impede nova ativação; vínculos/destruição/expiração separados. Maestria própria persistente, sem cópia/prova automática no novo vínculo. Periódicos não danificam caído, duração corre sem backlog. Fundação de pagamentoStrahl já existente bloqueiaFrozen, excesso vital>HP causa morte direta; igualdade exata é bloqueio localizado por serP. Sem novo executor de disparo/óbito integrado ou exceção de importante. |
| Testes.NET | Novos `R16MilestoneTests.cs`, `R16ControlTests.cs`; adaptações em `SheetTests.cs`, `HistoricalClassTests.cs`, `SheetTransactionTests.cs`, `ResourceTests.cs`, `ResourceTransactionTests.cs`, `CombatRegressionTests.cs`, `RelicConsentReconciliationTests.cs`, `AssetTests.cs`. |
| Chromium | `Web/tests/sheets.spec.ts`, `resources.spec.ts`, `combat.spec.ts`: marcos/controle, prévia→confirmação→reconexão e visões autorizadas; encerramento semXP geral. Assertivas anteriores de recursos/permissão/rollback preservadas. |
| Documentação | Pacote normativo00–04, fases02/03/04/05/07/08; plano, pauta, matrizD, telemetria, ADR0011, checkpoint, este relatório eprogress. Fases futuras/AGENTS/fontes não rastreadas preservadas. |

## Persistência, legado e riscos de compatibilidade

Não houve migraçãoSQL nova. Estado de ficha/recursos éJSON; `ControlLevel` é opcional. Migrações001–008 e checksums preservados; `git diff30683c8 -- Migrations` vazio e banco registra versões1–8. Round-trip e checkpoints cobertos por testes. XP geral, eventos e snapshots antigos não foram reescritos ou convertidos. Restore não reativaXP, permissões antigas ou RNG consumido.

Percentual legado é evidência; categoria explícita confirmada prevalece sem apagar essa evidência. Só os quatro percentuais inequívocos são interpretados; zero percentual não vira categoria especial. Classe desconhecida e sobrecarga global sem atribuição continuam exigindo decisão explícita por registro. Não inferir ausência histórica nem rateio.

Cliente antigo com `LevelExperience !=0` recebe `general_experience_retired`; projeção ativa perde `Experience`, mestre recebe `HistoricalExperience`. Frontend coordenado entregue. Novos comandos de ficha/recursos usam `sheets-3-milestones` e `resources-3-control`; versões anteriores permanecem históricas. Contratos de encontro/arena continuam compatíveis com suas versões existentes; este trabalho não cria replay de motores antigos. O commit executávelR16 ancora a implementação auditada. Rollback para binário antigo reativaria regras obsoletas/ignoraria categoria: exige compatibilidade ou correção adiante em fronteira auditada, sem reset destrutivo.

Igualdade custo vital=HP, exceção importante, composição automática de aprendizagem e números conflitantes de regeneração não ganharam regra inventada. Não existe classificação comum/importante no modelo atual: todos continuam na sobrevivência existente; AN02 é lacuna futura, não motivo para inferirNPC=comum ou construirAnalytics.

## Ambiente e comandos

SDK.NET10.0.405, Node24.21.0, npm11.19.0, PostgreSQL18.7 portátil e Playwright1.56.1/Chromium. PostgreSQL sintético loopback54329, sem campanha real. Bancos de teste eE2E separados; seed somente fictício. Variáveis `DUALIDADE_TEST_DB`, `ConnectionStrings__Dualidade`, `Development__SeedPassword`; credenciais de teste não reproduzidas neste relatório.

Executados filtros via `.tools/dotnet/dotnet.exe test src/Dualidade.Tests/Dualidade.Tests.csproj --no-restore -m:1 --filter...`, `dotnet format`, `npm test -- --grep R16:` e ambas as verificações obrigatórias:

```powershell
./scripts/verify.ps1
./scripts/verify.ps1 -RequireDatabase -EndToEnd
```

Logs e arquivos `.exit` em `.tools` ignorado. O wrapper grava código observado antes de terminar; não repetir a limitação da sessão histórica sem código recuperável. Verificação padrão pulaE2E por configuração; integrada não deve pular.

## Execuções reais, falhas e correções

| Log em.tools (extensão.log e.exit) | Resultado observado |
|---|---|
| `r16-r1-red` |3 falhas esperadas antes da correção, exit1; reproduz autoXP/teto.|
| `r16-r1-focused` |34 passaram,1 falhou por adaptação indevida de expectativa marcial,1DB pulado; exit1. Corrigida expectativa para6.|
| `r16-r1-focused-final` |41 passaram,1DB pulado, exit0.|
| `r16-r2-focused` |48 passaram, sem falhas ou pulos, exit0.|
| `r16-r3-focused` |31 passaram,2 falharam por fixture semOrigin obrigatória, exit1.|
| `r16-r3-focused-final` |33 passaram, sem falhas ou pulos, exit0.|
| `r16-verify-standard` |228 passaram,1 falhou por expectativa de versão antigaresources-2; exit1. Atualizado para nova versão explícita.|
| `r16-verify-standard-final` |229 .NET/PG+5 Chromium,33 E2E pulados por escopo; exit0.|
| `r16-verify-full` |229 .NET/PG+36Chromium;2 falhas nos testes novosUI por seletor ambíguo/fixture consultando campanha negada; exit1. Corrigidos.|
| `r16-vital-focused` |18 passaram incluindo transação real, exit0.|
| `r16-browser-focused` |2 novos casosUI passaram, exit0.|
| `r16-verify-standard-acceptance` |229 .NET/PG+5 Chromium,33 E2E pulados; exit0.|
| `r16-verify-full-acceptance` |229 .NET/PG+38 Chromium, sem falhas ou pulos; exit0. Input anterior ao guard de inicialização.|
| `r16-verify-standard-head` |229 .NET/PG+5 Chromium,33 E2E pulados; exit0.|
| `r16-verify-full-head` |229 .NET/PG+37Chromium,1 timeout na reconexão da arena, exit1. Houve edição de texto daUI durante a rodada e recargasVite no log; rodada contaminada, não é aceite. Contexto preservado em `r16-arena-timeout-context.md`. Nenhum assert enfraquecido.|
| [r16-verify-standard-frozen](../.tools/r16-verify-standard-frozen.log) |HEAD executável2496ebd congelado:229 .NET/PG+5 Chromium,33 E2E pulados por escopo, exit0 observado em arquivo.exit.|
| [r16-verify-full-frozen](../.tools/r16-verify-full-frozen.log) |Mesmo input congelado:229 .NET/PG+38 Chromium, zero falhas/pulos, exit0 observado. Restore/build/lints/migração/seed sintético concluídos.|
| `r16-document-review` / `-final` |Primeira consultaPG no sandbox sofreuETIMEDOUT; mesma leitura com permissão adequada confirmouPG18.7/migrações1–8 e25P/22Q únicos, exit0. Falha original preservada.|

A inspeção final acrescentou guard da inicialização e separou percentual0 de categoria especial0. Ambas as verificações foram executadas novamente sobre o input congelado2496ebd, sem novas edições durante a rodada. Arquivo `.tools/r16-acceptance-head.txt` registra o hash completo. Logs de todas as falhas permanecem preservados; nenhum sucesso anterior foi atribuído às correções posteriores. Nenhum teste foi pulado no aceite integrado. Novos poderes continuam apenas critérios futuros.

## Limites, decisões restantes e retomada

Docker/Compose eCI remoto não executados. Produção/carga/portabilidade não validadas. AvisosNO_COLOR/FORCE_COLOR e proxy semAPI nos testes isolados registrados; nenhum erro tratado como sucesso. Sem serviço pago ou campanha real.

Restam somente os cenários da [pauta](decisoes-remanescentes-reconciliacao.md): primeira fração deAscensão; compromisso parcialVox; igualdade/exceção/composiçãoStrahl; tabela/Eref/cura mista; ambiente/frações/ordens; ciclo do pisoTrwanie; coeficientes/stackingHart/Dosk; tentativa frustrada deExpansão; composição de aprendizagem; conteúdo/visibilidade/causalidade particulares. D01 segue adiado.

Commits locais: `8d588fc` R1, `af568ce` R2, `23f25f1` R3, `d46c14b` complemento vital/UI, `d545620` normas/plano, `260b7e1` guard de inicialização, `a743dc4` texto da elegibilidade, `2496ebd` legado0. HEAD de implementação congelado em2496ebd. Fechamento documental posterior não muda input executável.

Estado final: helper16348 e PostgreSQL16540 foram conferidos porPID/porta/caminho e encerrados; bancos/artefatos sintéticos preservados em.tools. [Log de encerramento](../.tools/r16-cleanup.log), exit0. Nenhuma alteração executável depois do aceite; fechamento somente documental. Sem mudanças rastreadas pendentes após commit; pacotes autorais não rastreados anteriores preservados. HEAD de entrega e status exatos em [.tools/r16-final-state.json](../.tools/r16-final-state.json), gerado após o commit de fechamento e informado no chat. Ponto de retomada: auditoria Dot/Leozão do relatório, ADR, matriz e plano; incorporar correção com fonte se devolvida. **Nenhum lote08 autorizado, nemL00/L01. Não iniciar09, push ou deploy.**

Verificações documentais:25P/22Q únicos,links locais conferidos; hashes das fontes coincidem com leitura inicial. ADR0010, relatório anterior e migrações001–008 sem diff contra30683c8 (exit0); hashes locais em.tools/r16-migration-hashes.log. Finalizar documentos não exige repetir os testes de código sem alteração de input.
