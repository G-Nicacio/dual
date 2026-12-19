# L07-REG — candidato para auditoria

19/12/2026. Autorização do diretor Gustavo para implementação incremental de regeneração, incluindo decisões posteriores de vital/parcial/Moribundo/Expert/Mestre e opçãoB final. Base real `b7a587a`, branch `codex/l04-b`; havia32 arquivos SOL/COR modificados, preservados antes de editar. Sem stage, commit, push, deploy ou L08.

## Resultado

Motor puro de regeneração, automática paga ao fim do turno normal vivo, deliberada bônus com sobrecarga, reconstrução anatômica, Expert reativo persistente e desconto Mestre implementados. A janela vital é especial, persistente e anterior à sobrevivência: taxa40%Eref integral (desconto Mestre) mais HP positivo, sem bônus, lesão fictícia ou segunda automática. Recusa/insuficiência não cobra nem cura antes de seguir uma única sobrevivência normal. Turnos extras e morte verdadeira não oferecem janela.

Eref1000+700×(N−1), tabelas por rank, custos mistos, origem divina3× somente na parcela pertinente, Solar inelegível, seleção deliberada e prioridade automática por custo seguem as decisões definitivas. HP parcial respeita saldo, Controle, Limite e sobrecarga aplicável; reconstrução fixa não pode ser paga parcialmente. Mestre não implementa neurologia futura. A descrição pública termina na recuperação cerebral especializada.

[ADR0022](decisions/0022-l07-regeneracao.md) detalha candidatos, origem, anatomia, estado de decisão, histórico imutável e limites. Regras, catálogo, matriz, pendências e planejamento atualizados sem reabrir questões respondidas. L06/P07 e SOL/COR preservados.

## Preservação e rastreabilidade do diff

Antes de alterar, HEAD/branch/inventário/diff conferidos. Snapshot dos32 arquivos, patch e manifesto SHA-256 conservados em `.tools/l07-reg-baseline/`. O relatório SOL/COR e seu log de aceite anterior continuam preservados. Não foi criado commit para distinguir o trabalho: a comparação do candidato atual com esse snapshot separa REG de SOL/COR, inclusive nos arquivos compartilhados.

Candidato completo: **56 arquivos**, com20 arquivos compartilhados SOL/COR+REG,12 SOL/COR preservados e24 exclusivos de REG. A tabela distingue o snapshot anterior dos arquivos novos/compartilhados de REG.

| Arquivo | Camada |
| --- | --- |
| `Dualidade_Codex/01_REGRAS_NORMATIVAS.md` | SOL/COR + REG |
| `Dualidade_Codex/02_DECISOES_PENDENTES.md` | SOL/COR + REG |
| `Dualidade_Codex/03_MATRIZ_DE_TESTES.md` | SOL/COR + REG |
| `Dualidade_Codex/04_CATALOGO_E_IMPORTACAO.md` | SOL/COR + REG |
| `Dualidade_Codex/fases/08_sobrenatural.md` | SOL/COR + REG |
| `docs/decisions/0021-l07-sol-corrosao.md` | SOL/COR preservado |
| `docs/decisions/0022-l07-regeneracao.md` | REG |
| `docs/decisoes-remanescentes-reconciliacao.md` | SOL/COR + REG |
| `docs/handoff.md` | SOL/COR + REG |
| `docs/l07-regeneracao-relatorio.md` | REG |
| `docs/l07-sol-corrosao-relatorio.md` | SOL/COR preservado |
| `docs/planejamento-fase-08.md` | SOL/COR + REG |
| `docs/progress.md` | SOL/COR + REG |
| `src/Dualidade.Application/AssetProjection.cs` | REG |
| `src/Dualidade.Application/Campaigns.cs` | SOL/COR + REG |
| `src/Dualidade.Application/CombatProjection.cs` | REG |
| `src/Dualidade.Application/RegenerationAccess.cs` | REG |
| `src/Dualidade.Application/TableCommands.cs` | REG |
| `src/Dualidade.Domain/Assets.cs` | REG |
| `src/Dualidade.Domain/Combat.cs` | REG |
| `src/Dualidade.Domain/RacialEffects.cs` | SOL/COR preservado |
| `src/Dualidade.Domain/Regeneration.cs` | REG |
| `src/Dualidade.Domain/Resources.cs` | SOL/COR + REG |
| `src/Dualidade.Rules/AssetCatalogRules.cs` | REG |
| `src/Dualidade.Rules/AssetEngine.cs` | REG |
| `src/Dualidade.Rules/CombatAttackResolution.cs` | REG |
| `src/Dualidade.Rules/CombatEngine.cs` | SOL/COR + REG |
| `src/Dualidade.Rules/CombatImpactRules.cs` | SOL/COR + REG |
| `src/Dualidade.Rules/CombatTurns.cs` | SOL/COR + REG |
| `src/Dualidade.Rules/CombatValidation.cs` | REG |
| `src/Dualidade.Rules/CorrosionRules.cs` | SOL/COR preservado |
| `src/Dualidade.Rules/EnergyRules.cs` | SOL/COR + REG |
| `src/Dualidade.Rules/HealthRules.cs` | REG |
| `src/Dualidade.Rules/RacialBoundaryRules.cs` | SOL/COR preservado |
| `src/Dualidade.Rules/RegenerationCombatRules.cs` | REG |
| `src/Dualidade.Rules/RegenerationRules.cs` | REG |
| `src/Dualidade.Rules/ResourceEngine.cs` | SOL/COR + REG |
| `src/Dualidade.Rules/ResourceTime.cs` | SOL/COR preservado |
| `src/Dualidade.Rules/SolarExposureRules.cs` | SOL/COR preservado |
| `src/Dualidade.Rules/TableRules.cs` | REG |
| `src/Dualidade.Tests/CorrosionTests.cs` | SOL/COR preservado |
| `src/Dualidade.Tests/RacialBoundaryTests.cs` | SOL/COR preservado |
| `src/Dualidade.Tests/RacialEffectsTransactionTests.cs` | SOL/COR preservado |
| `src/Dualidade.Tests/RegenerationCombatTests.cs` | REG |
| `src/Dualidade.Tests/RegenerationTests.cs` | REG |
| `src/Dualidade.Tests/RegenerationTransactionTests.cs` | REG |
| `src/Dualidade.Tests/SolarExposureTests.cs` | SOL/COR preservado |
| `src/Dualidade.Web/src/CombatPanel.tsx` | REG |
| `src/Dualidade.Web/src/RacialEnvironment.tsx` | SOL/COR preservado |
| `src/Dualidade.Web/src/RegenerationEvidence.tsx` | REG |
| `src/Dualidade.Web/src/RegenerationForm.tsx` | REG |
| `src/Dualidade.Web/src/ResourceEditor.tsx` | SOL/COR + REG |
| `src/Dualidade.Web/src/api.ts` | SOL/COR + REG |
| `src/Dualidade.Web/src/combat.ts` | REG |
| `src/Dualidade.Web/src/resources.ts` | SOL/COR + REG |
| `src/Dualidade.Web/tests/resources.spec.ts` | SOL/COR + REG |

## Verificação

Dependências locais reaproveitadas, sem instalação. SDK .NET10.0.405, Node24.21.0/npm11.19.0, PostgreSQL18.7. Bancos UTF-8 descartáveis `dualidade_l07_reg_test` e `dualidade_l07_reg_e2e` em127.0.0.1:54339, dados/credenciais exclusivamente sintéticos; nenhuma campanha ou produção real. Formatar primeiro os C# alterados e depois verificar globalmente, conforme autorizado.

**970 .NET/PostgreSQL +10 Node +66 Chromium =1046 testes aprovados, zero falhas/pulos**. Build, formato global, seed sintético, lint e bundle aprovados (maior chunk307,41kB, teto500kB; total558,21kB). Homologação final exit0. As1006 verificações anteriores foram preservadas;39 casos .NET e1 Chromium novos. C# novos:29 em RegenerationTests,9 em RegenerationCombatTests e1 transacional.

A passagem integrada anterior (.tools/l07-reg-acceptance-final.log) também aprovou969 .NET+10 Node+66 Chromium. A versão final acrescentou a regressão de resto fracionário e repetiu a homologação completa. O erro de módulo dinâmico provocado pelo teste de recuperação e o aviso NO_COLOR/FORCE_COLOR são esperados; seus cenários passaram.

Equivalência com `scripts/verify.ps1 -RequireDatabase -EndToEnd`: runner local `.tools/verify-l07-reg-final.ps1` executa build solução, formato global, testes .NET/PostgreSQL reais, testes Node, seed fictício, lint, TypeScript/Vite/budget e Playwright completo, reutilizando restore/dependências instaladas. Não exclui testes nem converte falhas em skips. Docker e CI remoto não executados.

| Evidência local | Resultado/uso |
| --- | --- |
| `.tools/l07-reg-pure.log` | Primeiros19 casos puros, todos aprovados |
| `.tools/l07-reg-turns.log` | Primeiros27 casos de motor/turnos, todos aprovados |
| `.tools/l07-reg-transaction.log` | PostgreSQL: vital, deliberada, Expert, rollback, concorrência, novo serviço, descanso curto e revogação aprovados |
| `.tools/l07-reg-focused-final.log` |39 focados aprovados antes do teste de resto fracionário, incluindo um teste legado; versão final registrada abaixo |
| `.tools/l07-reg-chromium.log` | Cenário real de janela vital/Expert aprovado com API/PostgreSQL |
| `.tools/l07-reg-regression.log` | Regressão intermediária que detectou a serialização legada, preservada para auditoria |
| `.tools/l07-reg-format.log` | Formatação inicial dos C# alterados |
| `.tools/l07-reg-acceptance-release.log` | Homologação integrada final |

Logs e ferramentas ignorados permanecem locais; não são incluídos no pacote de fontes. O relatório registra as contagens e falhas relevantes.

### Cobertura

REG-A/P/L/D: resto fracionário terminal do ledger pago pelo HP efetivo sem overheal; todos os ranks/modalidades, Eref por nível, independência do estoque, Controle, Limite, custo efetivo, HP parcial, seis taxas anatômicas, divino/Mestre, HP cheio, Solar não lavável e Radiante sem origem. REG-B/V/V-N: automático complementar, extra, inconsciência positiva, morte, vital com taxa sem ferimento fictício, pausa antes de RNG e sobrevivência única. REG-E: cap deliberado, resultado positivo estrito, reação, contador curto e preservação do prefixo de eventos. REG-TX: prévia/cancelamento, revisão, outbox rollback, quatro replays concorrentes, novo serviço/reconexão, revogação e projeção. REG-X/R006: ledgers restritos, Trwanie/P07, SOL/COR e ausência de crédito futuro.

Um cenário Chromium adicional cobre UI vital e Expert persistentes, prévia cancelada, pagamento e cura únicos, regeneração deliberada, reconexão, HTTP/hub/exportação sem fontes privadas e revogação. Nenhum cenário anterior foi removido.

### Falhas intermediárias e correções

- Primeira compilação sem elevação no sandbox não concluiu o build; executada novamente com o SDK local autorizado. Compilações seguintes corrigiram apenas nulabilidade/assinatura em fixtures e tipo do limiar de sobrevivência.
- Regressão antiga de JSON encontrou `Recovery:null` numa parcela legada; adicionado `JsonIgnore.WhenWritingNull`, preservando o teste e a ausência de origem inferida.
- Build frontend detectou importação ausente do componente novo; corrigida. Nenhum teste enfraquecido.
- Primeiro Chromium tentou comando GM antes de a confirmação UI do fim do turno concluir e recebeu stale_revision; fixture passou a aguardar o novo turno observável.
- A checagem de sigilo detectou fonte privada no catálogo de regeneração. Corrigidos filtro por vínculo/conhecimento e redação de fonte/mecânica na projeção não GM; teste permaneceu exigente e passou.
- A primeira homologação Chromium passou65 casos e falhou no cenário existente de Ascensão (grupo não encontrado); o teste foi preservado, sem alteração, e passou junto com REG na reexecução focada (`.tools/l07-reg-chromium-final-focused.log`). A homologação final é registrada separadamente.
- Auditoria final substituiu atualização de evento anterior por evento de liquidação acrescentado ao histórico. Regressão exige preservar integralmente o prefixo anterior e não repetir RNG.

## Limitações e decisões restantes

Não há perguntas reabertas sobre tabelas, Eref, taxas, desconto, cura parcial, janela/economia vital, Expert ou descrição Mestre: todas foram encerradas pelo diretor. Evidência factual de origem/classe anatômica ausente requer registro explícito do mestre pela UI, sem classificação automática por texto ou tipo Radiante. Parcelas solares e desconhecidas não são consumidas automaticamente.

Permanecem isoladas as composições alheias ao contrato fechado: periódicos concorrentes no fim do turno, pagamento de cura descartada sob Trwanie, e continuação reativa de trajetórias/salvas/variantes com Expert. Essas últimas são lacuna técnica de integração conjunta: o candidato recusa antes de confirmar o comando, em vez de repetir golpe, ignorar reação ou escolher prioridade. Não se deve confundir essa limitação com nova decisão autoral necessária para a janela vital já fechada. Demais colisões de SOL/COR continuam conforme ADR0021.

Recuperação cerebral é reconhecida sem efeito neurológico automático; nenhuma Expansão, Ressurgimento, adaptação, Doskonałość, capacidade nova, Analytics ou importação canônica em massa foi implementada. Não há esquema/migração/dependência nova. O executor habilitado funciona no encontro com definição/pin explícitos; não foi inventado um turno fora do encontro.

## Exportação segura

Pacote completo não commitado: [ZIP](../.tools/exports/dualidade-l07-sol-cor-reg-b7a587a-candidato.zip). [Manifesto externo](../.tools/exports/dualidade-l07-sol-cor-reg-b7a587a-manifest.json), também incorporado como CANDIDATE-MANIFEST.json, lista SHA-256, tamanho e camada de cada arquivo; o ZIP possui sidecar .sha256.

Inclui fontes atuais versionadas/novas pertinentes, AGENTS normativo obrigatório, snapshot dos32 arquivos SOL/COR anteriores a REG e versões HEAD anteriores dos demais arquivos compartilhados com REG. Assim é possível comparar antes/depois sem criar commit. Exclui .git, ferramentas, dependências, bancos, logs, anexos/históricos privados e segredos não autorizados. Revisão de caminhos, arquivos regulares e padrões de credenciais realizada; dados e senhas encontrados em fixtures/modelos são sintéticos. O pacote é reaberto e cada entrada verificada contra o manifesto.

## Entrega e parada

Candidato local pronto para auditoria do Leonardo/QA e aceite do diretor, sem aprovação inferida. HEAD b7a587a, codex/l04-b, index sem stage. PostgreSQL descartável e helper próprios encerrados, porta54339 fechada e dados preservados. Não houve commit, push, deploy ou início de L08. [Handoff](handoff.md) e [progresso](progress.md) atualizados.
