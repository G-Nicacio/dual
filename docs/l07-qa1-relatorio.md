# L07-QA1 — ajustes localizados

Candidato para QA, 19/12/2026. Base: candidato SOL/COR/REG de56 arquivos sobre `b7a587a`, branch `codex/l04-b`. ZIP e manifesto anteriores preservados; suas426 fontes foram conferidas por SHA-256 antes das alterações. Os1046 testes são a homologação anterior, não uma execução desta revisão.

## Alterações

- Recuperação vital aceita o d20 físico somente se a escolha efetivamente seguir para sobrevivência: recusa ou insuficiência, Moribundo abaixo do limiar de morte. Requer uma face válida de d20; não permite antecipação ao abrir a janela, faces ausentes/excedentes ou dados físicos na recuperação bem-sucedida/Expert. A autorização existente continua exclusiva do mestre. O painel GM encaminha os dados nessa janela vital; continua sem encaminhá-los ao Expert. Confirmação, consumo de RNG, cancelamento e transação usam os mecanismos existentes.
- `attack_awaits_regeneration` continua intacto no histórico autoritativo. Para quem não possui conhecimento autorizado da capacidade no alvo, a projeção apresenta `attack_pending_resolution`/“Ataque acertou; resolução pendente.”, com rótulo neutro na UI. Atacante conserva ator, alvo, acerto, crítico e seus dados/total autorizados. Mestre e controlador com capacidade conhecida conservam o evento específico. Fontes reservadas não são acrescentadas à projeção.

## Arquivos do incremento

| Arquivo | Ajuste |
| --- | --- |
| `src/Dualidade.Rules/RegenerationCombatRules.cs` | Formato estrito e validação dos dados físicos de sobrevivência |
| `src/Dualidade.Application/CombatProjection.cs` | Alias neutro somente na projeção não autorizada |
| `src/Dualidade.Web/src/CombatPanel.tsx` | Encaminhamento dos dados físicos GM na decisão vital |
| `src/Dualidade.Web/src/combat.ts` | Rótulo neutro do ataque pendente |
| `src/Dualidade.Tests/RegenerationTransactionTests.cs` | Prévia GM sem mutação e recusa de dados físicos do jogador |
| `src/Dualidade.Tests/L07Qa1Tests.cs` |10 regressões de consumo, atomicidade, Expert e projeção |
| `docs/l07-qa1-relatorio.md` | Este relatório |

## Validação executada

- Formatação somente dos quatro C# acima: `.tools/l07-qa1-format.log`.
- Build `Dualidade.sln --no-restore`: aprovado, zero avisos/erros; `.tools/l07-qa1-build.log`.
- **78 testes .NET focados aprovados, zero falhas/pulos**, usando PostgreSQL descartável UTF-8 existente para o caso transacional. Log: `.tools/l07-qa1-focused.log`. Filtro: L07Qa1Tests, RegenerationTests, RegenerationCombatTests, RegenerationTransactionTests, CombatRegressionTests, ManifestationParcelTraceTests, CombatAwakeningTests e os testes existentes de projeção privada de Trwanie/Hartowanie.
- `npx tsc --noEmit`: aprovado; `.tools/l07-qa1-typescript.log`.
- `git diff --check`: aprovado.

As regressões verificam recusa/insuficiência com um único d20 após reconexão, sucesso sem sobrevivência, abertura sem antecipar RNG, dados excedentes/inválidos sem mutação, Expert sem dados físicos e autorização GM/jogador. O teste PostgreSQL existente preserva prévia cancelada, rollback outbox e replay concorrente. A projeção conserva o ataque observável e o prefixo autoritativo sem expor a capacidade privada.

Não houve falhas nas verificações deste incremento. Não foram executados Chromium, homologação integrada, bundle, Docker ou CI remoto. Validação completa e aceite permanecem para o DEV. Serviços PostgreSQL/helper próprios foram encerrados após os testes, com dados preservados.

## Patch e limites

[Patch incremental](../.tools/exports/l07-qa1-incremental.patch) relativo ao candidato exportado, acompanhado de [manifesto](../.tools/exports/l07-qa1-incremental-manifest.json) com hashes antes/depois, hash do patch e identificação do ZIP-base. Aplicação verificada em cópia isolada dos arquivos anteriores, sem tocar no índice Git; os arquivos resultantes conferem com os hashes finais.

Somente estes sete arquivos diferem do candidato-base; as demais fontes e o ZIP/manifesto originais permanecem intactos. Nenhuma regra normativa, catálogo, migração ou outra colisão foi alterada. Expert em salvas/variantes/trajetórias permanece isolado; L08 não foi iniciado. Sem stage, commit, push ou deploy. Parado para QA e aceite.
