# L06 — Trwanie: candidato completo D/E para QA

## L06-QA.3 - aceite integrado

L06 (Trwanie) homologado no DEV e aprovado para consolidacao local pelo diretor. Base anterior `d833dfa`, branch `codex/l04-b`. **904 .NET/PostgreSQL + 10 Node + 64 Chromium = 978 testes aprovados, zero falhas/pulos**. Build, formato global, lint, seed sintetico e bundle aprovados. [Relatorio final](l06-qa-relatorio.md) registra as quatro decisoes finais, escopo e limites. Os registros anteriores sao historicos. L07 exige autorizacao separada; sem push/deploy.

18/12/2026. Branch `codex/l04-b`, HEAD `d833dfa` preservado. Diretor aceitou A/B/C como base e autorizou D/E e homologação. **Homologação local: 955 aprovados (882 .NET/PostgreSQL +10 Node +63 Chromium), zero falhas/pulados.** Todas as alterações continuam locais: **sem commit, push ou deploy**. Não iniciados L07/L08 ou lotes posteriores.

## Funcionalmente entregue nesta continuidade

- Definição Trwanie tipada e verificada, identidade estável, maestria individual e revisão fixada ao perfil/escopo. Conhecimento, raça/forma divina legítima, estado, bônus/reação, reserva e Limite Energético são revalidados.
- Ativação bônus ref3000; manutenção ref400. Controle50/80/95/100% usa motor existente; custo contextual Carmesim preservado, sem copiar desconto de Hartowanie ou compor Doskonałość. Congelamento e Mestre só após pagamento confirmado, sem reiniciar estado ativo.
- Duração2/3/4/5/5/5 para ranks0–5, relógio global e nenhuma manutenção na expiração. Falha de manutenção liquida uma vez. Fim voluntário gratuito somente no próprio turno, sem alterar os recursos de ação. Extra-turno, leitura e reconexão não avançam duração.
- Expert rank4/5 usa a janela defensiva persistente original. Paga e consome uma reação antes de RNG/acerto; nenhuma ação bônus, segunda defesa ou reembolso em erro. A escolha persiste na janela até resolver. Suporte às janelas existentes de ataque, salva e variante; reserva de reações de feixes anteriores respeitada.
- Mestre rank5 usa sobreposição funcional sobre os membros/órgãos legítimos registrados; não cria região, equipamento, HP ou ações. Anatomia e ferimentos brutos preservados. Requisitos regionais de ataques e proteção usam estado efetivo; movimento/manobras conservam o caminho de condições existente. Não inventar novas regras de mãos, órgãos ou penalidade anatômica onde ainda não existem.
- UI de combate para mestre/controlador: custo previsto, maestria, benefícios, disponibilidade, duração restante, próxima manutenção, ativação, Expert e encerramento. Reconstrução aparece na anatomia projetada. Fila/dano acumulado continuam restritos ao mestre, conforme A/B/C. Catálogo, hub e exportação filtram definição pelo vínculo conhecido, sem mudar a publicação intencional de maestrias.
- P07, cura descartada, fontes/restrições individuais e liquidação agregada continuam no núcleo A/B/C. Perda comprovada de acesso e fim de encontro são tratados apenas pelo contrato explícito. Registro arbitrado de Recursos não contorna o ciclo de uma instância paga.

## Regras e decisões

[ADR0020](decisions/0020-l06-trwanie-ciclo-expert-mestre.md) detalha o contrato e o relógio: ativaçãoT, duraçãoN, expira emT+10N; primeira manutençãoT+20, somente se anterior à expiração. Rank0 expira em+20 sem cobrar upkeep; rank1 cobra+20 e expira+30; rank2 cobra+20/+30 e expira+40; ranks3–5 cobram+20/+30/+40 e expiram+50. É a composição da duração confirmada, relógio atual e primeira cobrança de Hartowanie, sem cobrar tempo que não é concedido.

Norma, catálogo, fase, matriz e planejamento atualizados para os valores recentes. Custos1200 e duração sem teto são históricos superados. P07 não foi reaberta. Sem importação canônica, migração ou dependência nova.

## Testes e homologação

Foco de desenvolvimento: **22/22 .NET/PostgreSQL** (21 casos puros +1 fluxo transacional ampliado), `.tools/l06-de-focused-final.log`. Chromium novo: **1/1**, `.tools/l06-de-chromium-focus.log`. Build, lint/TypeScript, orçamento e formato focados passaram. Execução integrada final concluída, exit0: **882 .NET/PostgreSQL +10 Node +63 Chromium =955**, sem falhas/pulados; `.tools/l06-de-acceptance-final.log`. Build completo sem erros/avisos, formato global, ESLint/TypeScript e orçamento passaram; maior chunk304,93kB, limite500kB. A leitura de inventário e sua asserção final também passaram no foco `.tools/l06-de-inventory-focused.log` e na repetição .NET882/882 `.tools/l06-de-dotnet-post-audit.log`, com formato global `.tools/l06-de-format-final.log`. Usa runner equivalente aos componentes de `scripts/verify.ps1 -RequireDatabase -EndToEnd`, sem reinstalar dependências disponíveis.

Cobertura: seis ranks, controles, insuficiência/limite sem débito parcial, recusa de duplicação, upkeep/expiração e falha, turno extra, encerramento dentro/fora do turno, Expert disponível somente4+, antes de RNG e com acerto/erro, sem segunda defesa, reconexão e seleção tardia recusada; Mestre e requisito corporal, anatomia real preservada, neuro não restaurado, contexto Carmesim e proteção de revisões. PostgreSQL real: autorização, prévia pura, rollback de outbox, concorrência e replay de ativação normal/Expert, reconstrução do serviço, manutenção, fim gratuito e sigilo. Chromium real: confirmação/cancelamento, custo3750, reconstrução e retirada ao fim, Expert antes do cursor RNG avançar, reconexão, dano diferido e liquidação595/1000, catálogo/hub/exportação reservados.

Falhas intermediárias relevantes: fixture PG foi ajustada para reserva suficiente e rolagem de acerto efetivo; nulabilidade corrigida sem suprimir avisos. Chromium detectou filtro ausente no catálogo geral, corrigido no produto e coberto pela projeção completa. Maestria de fixture permanece pública porque esse é o contrato de importação anterior, com nome genérico sem divulgar o vínculo. Uma leitura precoce após clicar confirmação foi corrigida aguardando o estado persistido, sem relaxar asserções. A auditoria de consumidores físicos também corrigiu manobras, cura em combate, encerramento de Hartowanie e interação com inventário para lerem o participante efetivo. Duas regressões adicionais e uma asserção de inventário cobrem esses caminhos, sem suprimir o estado bruto ou duplicar equipamentos. A primeira rodada completa também terminou verde (880 .NET +10 Node +63 Chromium), mas a auditoria final motivou as correções de consumidores e nova homologação. O ajuste final de leitura do inventário recebeu foco próprio e repetição da suíte .NET/formato global, sem necessidade de reinstalar ou repetir cenários de navegador não afetados. Nenhum teste anterior foi enfraquecido.

Ambiente reutilizado: .NET10.0.405, Node24.21.0, npm11.19.0, PostgreSQL18.7 local descartável54339; bancos `dualidade_l06_test` e `dualidade_l06_e2e` UTF8, exclusivamente sintéticos. Logs e helpers ignorados em `.tools/`. Docker/CI remoto não verificados.

PostgreSQL e helper desta homologação foram encerrados ao fim; dados sintéticos e logs preservados. HEAD permanece `d833dfa`, sem commit ou publicação.

## Limites e questões agrupadas para o diretor

1. Prioridade de Trwanie com outra manutenção/Hartowanie/expiração simultânea no mesmo ator: continua aberta, a fronteira é recusada antes de avançar/cobrar. Nada de escolher vencedor pelo saldo.
2. Expert em ataques que hoje não abrem janela defensiva (oportunidade/contra-ataque): sem inventar nova janela ou exceção à decisão anterior; permanece fora do executor. É necessária decisão para ampliar esse fluxo.
3. Construção energética destruída durante Trwanie, órgãos especiais, anatomias extraordinárias e distinções neurológicas não tipadas: sem regra nova. Membro ausente deve constar na anatomia legítima; Mestre não deduz ou acrescenta regiões.
4. Fim de encontro sem contrato expresso: com `duration.termination="encounter"` o término liquida; com `"manual"` bloqueia o fechamento enquanto ativo. Não escolher default autoral novo. Combinações de bloqueio de ativação que precisem exceção corporal/neurológica permanecem sob o gate convencional existente.

Novas reduções cumulativas do máximo, modificações de CON/nível sob neutralização e redutores independentes de CON seguem os limites técnicos do núcleo anterior. Não atribuir cura/overkill sem decisão. Não ampliar L07, regeneração/corrosão/sol completos, Doskonałość, talentos, Ressurgimento ou analytics.

Aguardar QA do Leonardo e aceite do diretor. Esta entrega não equivale a homologar toda interação possível de Trwanie.

## Arquivos

Domínio: `Trwanie.cs`, contratos de combate/saúde/Manifestation. Regras: `TrwanieCombatRules` e expansão de `TrwanieRules`; integrações em combate, fronteiras, janelas, validação e bloqueio do executor genérico. Aplicação: `TrwanieAccess`, autorização/prévia/transação, projeção de combate e catálogo. Web: painel/tipos/erros e fixture/cenário. Testes novos: `TrwanieLifecycleTests` e `TrwanieActivationTransactionTests`. Documentos normativos, ADR0020, planejamento, progresso, handoff e este relatório. Diff final:76 arquivos no candidato completo A/B/C/D/E, todos UTF8 sem BOM/LF, sem caracteres de substituição e `git diff --check` limpo. Inventário completo do candidato no diff local; o inventário A/B/C abaixo é histórico.

---

## Histórico — relatório A/B/C aceito como base

Data: 18/12/2026. Base `d833dfa`, branch `codex/l04-b`. Escopo L06-A/B e núcleo C, com as duas decisões posteriores de P07. **Validação integrada local: 932 aprovados (860 .NET/PostgreSQL + 10 Node + 62 Chromium), zero falhas/pulados.** Aguardando QA; sem commit, push ou deploy. L07 não iniciada.

## Entrega

HP atual permanece absoluto durante Trwanie, inclusive acima do máximo. Dano de combate/Recursos e efeitos genéricos entram em fila após mitigação, com componentes, tempo, origem, restrições e anatomia individual. Encerramento reconcilia o máximo e aplica todo o total uma vez para HP/sobrevivência. Sem remitigação ou nova corrosão; overkill não vira rateio inventado. Cura é descartada e não cria crédito para depois. Tempo e manutenção continuam.

Supressão física usa classificação explícita; não remove o estado bruto nem cura a lesão. Bloqueios neurológicos e restrições externas continuam. Strahl permanece proibido ao usuário congelado; alvo congelado recebe impactos normalmente, diferidos. Hartowanie real opera antes do armazenamento com limiar estrito por impacto, nunca sobre o agregado. Ataques comuns e Vox compatíveis continuam disponíveis, sujeitos aos demais gates existentes.

P07 está encerrada na norma: 600/1000→maldição→600/400→dano200→fim400/600→cura500→600/600. Rodadas, dano, cura e reconexão preservam o máximo. Remoção da maldição encerra sua parcela neutralizada e restaura máximo1000, nunca1200. Outros modificadores legítimos existentes são preservados. Reaplicação não revive neutralização encerrada. Novas reduções cumulativas/interações sem regra não são arbitradas pelo código.

Déficit anterior que reaparece ao remover a origem é reservado uma única vez, sem recriar parcelas já consumidas, conceder cura ou inventar uma distribuição entre fontes. O recibo conserva o ledger anterior; o mestre pode atribuir o déficit pelo fluxo existente.

UI em Recursos apresenta congelamento sem clamp e registro arbitrado do mestre com prévia/cancelamento/confirmação. Fila, fontes e liquidação ficam na projeção privada; controlador recebe estado de congelamento e seus valores autorizados. Sem cadastro canônico, números raciais experimentais, migração ou dependências novas.

Decisões de representação e limites: [ADR 0019](decisions/0019-l06-trwanie-proveniencia.md).

## Testes e evidências locais

Ambiente: .NET SDK 10.0.405 local do repositório, Node 24.21.0, npm 11.19.0, PostgreSQL 18.7 descartável em 127.0.0.1:54339. Bancos separados `dualidade_l06_test` e `dualidade_l06_e2e`, ambos UTF8. Dados e credenciais exclusivamente sintéticos. Sem uso de produção. Logs ignorados em `.tools/`.

Execução integrada final, exit0: `.tools/l06-acceptance.log`, produzida pelo runner local `.tools/verify-l06-final.ps1`. Esse log consolida todos os componentes abaixo na versão final, inclusive a reserva do déficit reaberto na remoção de origem. Logs separados são evidências auxiliares das rodadas de desenvolvimento. Diff final conferido; 54 arquivos, UTF8 sem BOM e LF, sem caracteres de substituição ou erros de whitespace.

PostgreSQL descartável e seu helper encerrados após a execução; diretório, bancos sintéticos e logs preservados para reprodução. Nenhum serviço externo utilizado.

| Verificação | Resultado |
| --- | --- |
| Foco inicial Trwanie/Hartowanie/impactos/Vox/Recursos | 184/184; `.tools/l06-focused.log` |
| Regressão P07 + PostgreSQL | 9/9; `.tools/l06-trwanie-db.log` |
| Build completo .NET | Zero erros e avisos; `.tools/l06-build.log` |
| Suíte .NET/PostgreSQL completa final | 860/860, zero falhas/pulados; `.tools/l06-dotnet-final.log` |
| Node inventário documental | 10/10; `.tools/l06-node.log` |
| Frontend ESLint, TypeScript, build e orçamento | Passaram; maior chunk304,49kB, limite500kB |
| C# format solução inteira, sem alterações | Passou, exit0; `.tools/l06-format-verify.log`. Formatação aplicada apenas aos C# alterados antes da verificação global |
| Chromium com API/PostgreSQL final | 62/62, zero falhas/pulados, 5,6min; `.tools/l06-acceptance.log` |

Comandos: `.tools/dotnet/dotnet.exe build Dualidade.sln --no-restore`; `.tools/dotnet/dotnet.exe test Dualidade.sln --no-restore`; `dotnet format Dualidade.sln --verify-no-changes --no-restore`; `node --test scripts/catalog-inventory.test.mjs`; `npm run lint`; `npm run build`; seed-dev com banco E2E descartável; `DUALIDADE_E2E=1 npx playwright test`. São os componentes do `scripts/verify.ps1 -RequireDatabase -EndToEnd`, usando dependências já instaladas; não foi necessário reinstalá-las.

Rastreabilidade: `TrwanieTests` cobre R005/R007, P07 persistente/remoção/reaplicação, outros modificadores, fila750 e fontes/anatomia. `HartowanieTrwanieTests` cobre R024 com estado real, manutenção, limiar por impacto, ataque com lesão diferida, relógio, bloqueio neurológico e Eco sem cura. `TrwanieTransactionTests` exercita Recursos via serviço, prévia pura, autorização, rollback por falha real de outbox, replay concorrente, snapshots relidos do banco, passagem de rodadas, cura e remoção de origem. Chromium adiciona prévia cancelada com foco, confirmação, mestre/controlador simultâneos, HP600/400, reconexão, liquidação400/600, cura600/600, remoção para máximo1000 e ausência de dados privados no hub/exportação.

Quatro expectativas antigas usavam `Frozen` como rejeição provisória de recebimento. As de impactos agora conferem diferimento; os testes de rollback de área Vox usam alvo definitivamente morto, mantendo cobertura de falha tardia real. Nenhuma asserção de autorização ou atomicidade foi enfraquecida. Houve falhas iniciais de fixture .NET (ataque sem compatibilidade anatômica e configuração sem Secrets), corrigidas antes dos resultados verdes. A primeira rodada Chromium teve61 aprovados e1 falha: o novo cenário tentava definir snapshot de HP depois de inicializar Recursos (`resource_admin_required`). Corrigida somente a ordem da fixture, o cenário passou isoladamente (1/1, `.tools/l06-chromium-focused.log`); suíte completa final registrada na tabela. Sem falha de produto ocultada.

## Limitações e parada

- Ativação racial/custo/duração/maestria automáticos, nível Mestre, reconstrução de membros, Doskonałość, corrosão e demais capacidades permanecem fora do recorte. Registro manual exige arbitragem explícita; não concede acesso racial.
- Estado legado sem proveniência suficiente, múltiplas reduções na reconciliação, novas mudanças de CON/nível sob neutralização e colisões sem contrato exigem arbitragem. O erro preserva integralmente o estado anterior. A restrição conservadora é técnica, não nova regra de RPG.
- Rateio das parcelas após overkill e redução parcial de dívida antiga continua P06/Fase11; a liquidação de HP já é única e final, sem segunda cobrança.
- Condições sem natureza declarada não são automaticamente consideradas físicas; apenas classificação explícita ativa a supressão. Sem alteração retroativa dos dados autorais.
- Os casos de redução de máximo usam os mecanismos existentes de CON (modificador, base ou escrita). A maldição dos testes é sintética: isso não define que uma maldição autoral reduza CON nem importa seu conteúdo. Redutores independentes de máximo exigirão um adaptador com origem tipada própria quando houver contrato.
- Docker e CI remoto não executados. Aprovação local não substitui aceite do diretor. Parar no fim deste pacote para QA, sem L07, commit ou publicação.

## Arquivos

Norma, pendências, matriz e Fase08 atualizadas para P07; planejamento/pauta/R16 reconciliados sem reabrir decisões. Domínio recebe estado opcional de fila/recibo/proveniência e natureza de condições. Regras incluem `TrwanieRules`/`TrwanieMaximumRules`, saúde/máximo, adaptadores de combate/arena/mitigação/Strahl/Vox. Frontend recebe `TrwanieStatus` e integração em Recursos/prévia/tipos/erros. Três arquivos de testes novos e regressões existentes ajustados; um cenário Chromium novo. Progresso, handoff e ADR registram escopo e limites. Inventário exato disponível no diff local; nenhuma mudança em banco canônico ou catálogo.

<!-- inventario-l06 -->

- `Dualidade_Codex/01_REGRAS_NORMATIVAS.md`
- `Dualidade_Codex/02_DECISOES_PENDENTES.md`
- `Dualidade_Codex/03_MATRIZ_DE_TESTES.md`
- `Dualidade_Codex/fases/08_sobrenatural.md`
- `docs/decisions/0019-l06-trwanie-proveniencia.md`
- `docs/decisoes-remanescentes-reconciliacao.md`
- `docs/handoff.md`
- `docs/l06-trwanie-relatorio.md`
- `docs/planejamento-fase-08.md`
- `docs/progress.md`
- `docs/reconciliacao-normativa-relatorio.md`
- `docs/reconciliacao-r16.md`
- `src/Dualidade.Domain/Combat.cs`
- `src/Dualidade.Domain/Resources.cs`
- `src/Dualidade.Rules/ArenaRules.cs`
- `src/Dualidade.Rules/CombatActionRules.cs`
- `src/Dualidade.Rules/CombatAttackResolution.cs`
- `src/Dualidade.Rules/CombatEngine.cs`
- `src/Dualidade.Rules/CombatImpactRules.cs`
- `src/Dualidade.Rules/CombatMath.cs`
- `src/Dualidade.Rules/CombatMovement.cs`
- `src/Dualidade.Rules/CombatValidation.cs`
- `src/Dualidade.Rules/EnergyRules.cs`
- `src/Dualidade.Rules/HartowanieFixtureRules.cs`
- `src/Dualidade.Rules/HartowanieLifecycleRules.cs`
- `src/Dualidade.Rules/HealthRules.cs`
- `src/Dualidade.Rules/ManifestationEffects.cs`
- `src/Dualidade.Rules/ResourceEngine.cs`
- `src/Dualidade.Rules/SheetRules.cs`
- `src/Dualidade.Rules/StrahlFixtureRules.cs`
- `src/Dualidade.Rules/StrahlSalvoCombatRules.cs`
- `src/Dualidade.Rules/StrahlVariantCombatRules.cs`
- `src/Dualidade.Rules/TrwanieMaximumRules.cs`
- `src/Dualidade.Rules/TrwanieRules.cs`
- `src/Dualidade.Rules/VoxConditionRules.cs`
- `src/Dualidade.Rules/VoxInstantRules.cs`
- `src/Dualidade.Rules/VoxOriginalAutomaticRules.cs`
- `src/Dualidade.Rules/VoxOriginalExecutionRules.cs`
- `src/Dualidade.Rules/VoxOriginalPassiveRules.cs`
- `src/Dualidade.Rules/VoxOriginalSustainedRules.cs`
- `src/Dualidade.Rules/VoxReactionRules.cs`
- `src/Dualidade.Rules/VoxRecitationRules.cs`
- `src/Dualidade.Tests/HartowanieTrwanieTests.cs`
- `src/Dualidade.Tests/ManifestationCombatCompositionTests.cs`
- `src/Dualidade.Tests/ManifestationImpactTests.cs`
- `src/Dualidade.Tests/TrwanieTests.cs`
- `src/Dualidade.Tests/TrwanieTransactionTests.cs`
- `src/Dualidade.Tests/VoxInstantTests.cs`
- `src/Dualidade.Web/src/ResourceEditor.tsx`
- `src/Dualidade.Web/src/ResourcePreview.tsx`
- `src/Dualidade.Web/src/TrwanieStatus.tsx`
- `src/Dualidade.Web/src/api.ts`
- `src/Dualidade.Web/src/resources.ts`
- `src/Dualidade.Web/tests/resources.spec.ts`
