# L01 — Checkpoint técnico de execução genérica

16/12/2026. O diretor informou sucesso da verificação integrada de L01.6i. Proposta de aceite do recorte genérico delimitado, conforme `planejamento-fase-08.md`, linha do lote L01. Não constitui GO L02 nem aceite de capacidade sobrenatural concreta.

## Evidências e retificações

- Baseline original reproduzida: 232 .NET/PostgreSQL e 38 Chromium, zero falhas/pulos, exit 0. L00 aceito pelo diretor; 10 testes Node adicionados ao verificador.
- L01.6a: log focado recebido com 26 aprovados, zero falhas/pulos; execução integrada inicialmente parou no lint de `ManifestationScheduleTests.cs`. Diretor informou sucesso após formatação geral.
- L01.6g: diretor informou sucesso da verificação integrada com cenário adicional de transporte. Contagem detalhada não recebida.
- L01.6h original: xUnit2031 no lint, corrigido; depois 149 aprovados, 1 falha, zero pulos. A teoria de HP fracionário revelou perda de precisão antes do floor. Ajuste do analyzer e hotfix preservam o teste, sem reduzir a expectativa. A simulação Python inicial foi retificada; não serve como evidência de milhares de defeitos reais em C#.
- L01.6i: diretor informou sucesso integrado após correção do bloqueio efetivo e da fronteira de correção. Previsão cumulativa: 351 .NET/PostgreSQL, 39 Chromium, 10 Node (400). Conferir `.tools/leo-logs/l01-06i-integrado.log` e `.exit` para registrar contagens reais, zero falhas/pulos e exit 0; não transformar previsão em resultado medido. O teste que falhou em L01.6h permanece na suíte.
- Revisão deste checkpoint: inspeção do código e dos testes da base reconstruída; aplicação do patch documental em checkout descartável e testes Node. Sem SDK .NET, PowerShell, PostgreSQL ou Chromium E2E disponível para verificação independente aqui. Formatação final do Windows não sincronizada integralmente.

## Matriz de aceite e limites do recorte

| Critério L01 | Implementação e regressões | Fronteira |
|---|---|---|
| Ciclo persistido, fonte, revisão, causalidade | `ManifestationActivationTrace`, `ManifestationLifecycleRules`, `ManifestationParcelTraceTests` | Sem inventar origem de legado; versão e política fixadas |
| Prévia e confirmação inválida sem mutação/RNG | `ManifestationTransactionTests`, `ManifestationActionTests`, `ManifestationCombatCompositionTests` | Arbitragem manual real; candidato de combate sem RNG, não fluxo completo de ataque |
| Dez reenvios/concorrência, atomicidade | `ManifestationTransactionTests`, `ManifestationScheduleCommandTests`, `ManifestationReceiptCompatibilityTests` | Recibos históricos, custo/efeito/outbox indivisíveis nas operações expostas |
| Instância, efeitos e manutenção | `ManifestationCommitRules`, `ManifestationScheduleRules`, `ResourceTime`, testes de agenda | Agenda em segundos, até uma manutenção, sem dependências/efeitos no mesmo agendamento; não define ciclo racial por rodada |
| Contratos de ação e dano | `CombatActionRules`, `CombatImpactRules`, `ManifestationCombatRules`, `CombatMathTests`, `ManifestationImpactTests` | Composição interna restrita a impacto resolvido, sem reação/rolagem, custo vital, Eco ou gate automático |
| Correção, sigilo, reconexão | `ManifestationCorrectionTests`, `AssetTests`, `assets.spec.ts` (L01.6g) | Cenário de transporte real com dados sintéticos; preservar pendências, sem cronômetro de recitação ou expiração por desconexão |
| Autorização e habilitação | Operações administrativas GM, validação de revisão, escopo e projeções; `CatalogGateRules`/`CatalogEvidenceRules` | Gates não são fornecedor persistido de evidência; nenhum adaptador racial fica habilitado por este aceite |

A avaliação técnica recomenda encerrar o núcleo L01 **apenas nesse recorte**, após conferir o resumo integrado. Agenda por rodada/turno, ligação do candidato de combate à autoridade e ao resultado de defesa, evidência de gates, manutenção com efeitos/dependências e outras combinações exigem testes de integração no adaptador pertinente antes de uso real. Não declarar execução automática universal pronta. Se um adaptador exigir extensão do núcleo, registrar escopo, regressões e decisão pendente antes de habilitá-lo. Não contornar restrições usando arbitragem administrativa como se fosse autorização de jogador.

## Próximo lote proposto — sem GO

L02 conforme plano: primeiro auditar ficha, acesso histórico e segredo existentes (`Sheets.cs`, `SheetRules`, projeções); separar identidade real/aparente, natureza e estágio racial, sem migrar dados ambíguos por suposição. Depois regras puras de elegibilidade e transições confirmadas, saldo único e invariantes; em seguida orçamento global de ascensão, extra turnos, inconsciência e descanso, com integração persistida e testes de correção/reconexão. Avatar permanece aquisição distinta de raça/classe/aspecto, sem bônus ou revelação implícita. Ressurgimento exige morte verdadeira e arbitragem reservada. A primeira fração de rodada, colisões de agenda e concessões/visibilidade não fechadas (Q08-05/06/22) ficam bloqueadas; consultar o diretor quando necessárias. Sem ataques ou importação de poderes.

Sete arestas de talentos propostas em `l00-ramos-talentos.md` ainda não autorizadas; D01/P01 e demais decisões residuais preservadas. Nenhuma regra normativa, catálogo, código de produção ou permissão alterada por este checkpoint. Solicitar aceite explícito do recorte e GO nominal L02; não avançar a outros lotes. Sem push/deploy.

## Continuidade autorizada

16/12/2026. Diretor respondeu “bora, next” à solicitação de GO L02. Autorização limitada a L02 e ao recorte de L01 descrito acima; contagens detalhadas do verificador ainda não recebidas. Não implica aprovação de adaptadores, concessões, mudanças normativas ou outros lotes.

## Evidência recebida na continuidade L02

Dot informou verificador integrado L01 com exit 0, 351 .NET/PostgreSQL e 39 Chromium no log e checkpoint local `16b9656`. O verificador inclui os dez casos Node e interrompe em erro; o resumo Node e os detalhes de falhas/pulos do log Windows completo não foram encaminhados nesta mensagem. Registrar o resultado reportado, não alegar inspeção independente do log. Recorte aceito para continuidade L02, sem habilitar adaptadores.
