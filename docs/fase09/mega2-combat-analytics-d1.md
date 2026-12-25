# D1: placar acumulado do combate

25/12/2026, revisão 2. GO de QA local da Dot, ambiente oficial pendente. A revisão 1 foi reprovada porque um golpe em personagem já a 0 HP sumia do placar. Parte do [inventário D0](mega2-combat-analytics-d0.md). Não cria regra, não paga recompensa e só aparece na [leitura do mestre](mega2-combat-analytics-d2.md).

## O que faz

Cada encontro guarda, em `Encounter.Score`, quanto cada personagem causou, curou, preveniu e pagou. O número é somado quando o HP muda, na mesma transação do comando, e não depende dos eventos que a retenção corta.

1. Toda função que muda HP anota um fato na ficha: causa, diferença de HP, autores, excesso e prevenção por etapa (`HealthState.Journal`).
2. O fato acompanha a ficha. Prévia ou candidato descartado leva o fato embora junto.
3. Ao confirmar o comando, `CombatScoreRules.Commit` soma os fatos no encontro e apaga o rascunho. O fato nunca é gravado.

O placar tem uma linha por categoria, autor e alvo. Ele não cresce com a duração da luta; quedas e mortes acrescentam um marco cada.

## Quem recebe o crédito

| Situação | Linha |
|---|---|
| Dano com autor conhecido | Autor, com efetivo e excesso separados |
| Dano refletido | Quem refletiu; quem atirou fica em `OriginatorId` |
| Dano sem autor conhecido (queda, sol, corrosão, arbitragem) | Dano com autor vazio. Vazio nunca vira zero, alvo ou último atacante |
| Prevenção por barreira | Quem a ergueu |
| Prevenção por resistência, bloqueio, armadura e outras mitigações | O alvo, uma linha por etapa e por política |
| Vulnerabilidade | Não desconta a prevenção de ninguém |
| Regeneração, dreno e recuperação do Carmim | O próprio |
| Custo vital | Linha de custo do próprio; nunca dano recebido |
| Golpe em quem já está a 0 HP | Autor do golpe, com efetivo zero e todo o dano em excesso |
| HP máximo alterado | Linha própria, com sinal e sem autor. `Detail` guarda quais modificadores de CON mudaram, só como origem |
| Ajuste do mestre, retorno no teste de morte, Ressurgimento | Linhas próprias, com sinal, sem autor |
| Mudança de HP sem fato | `Unexplained`, sem autor, e o placar fica marcado como incompleto |

**Adiado não conta.** Trwanie entra uma única vez, ao encerrar, com o rateio de AN05. A regeneração de último instante entra quando o golpe é liquidado, com o atacante original. Com o HP congelado, alterar CON não gera linha. A prevenção de um golpe recebido em Trwanie é registrada na hora, com `Frozen`, porque a proteção já agiu.

**Prevenção é dado bruto.** Cada linha diz quanto a etapa retirou, quem protegeu, de quem veio o golpe (`AgainstId`) e se o HP estava congelado. Golpe com mais de uma origem, ou sem origem conhecida, fica sem atacante. O valor inclui a parte que passaria do HP restante. Não é crédito nem peso: nenhuma recompensa pode somá-lo antes de o autor decidir como.

**Queda e morte** guardam as contribuições do impacto e o dano acumulado até ali. O registro não escolhe vencedor.

Quem derruba e quem executa ficam separados: a queda guarda o golpe que levou a 0 HP, e a morte guarda o golpe que a causou, mesmo sem mudar o HP. Um golpe em moribundo não cria outra queda. Morte por falha no teste ou por decisão do mestre tem causa própria e nenhum golpe associado. Se as falhas chegam ao limite por dano aplicado fora do motor de ataque, a morte só é declarada no fim do turno do alvo e fica sem causa; o autor do dano continua na lista acumulada.

## Desfazer, repetir e lutas antigas

- A correção do mestre devolve o placar salvo com o encontro. A volta do HP não conta como cura.
- Comando repetido devolve o recibo antes do motor e não soma de novo.
- Luta iniciada antes desta versão começa a contar no próximo comando, marcada como incompleta.
- Encontro encerrado não recebe mais nada.

## Provas

- Numa cópia instrumentada, a suíte .NET inteira, com PostgreSQL, comparou HP e fatos em cada comando dos motores de combate, recursos e capacidades: nenhuma diferença. Na D0 eram 91.
- AN01, AN05, reflexão, barreira de terceiro, vulnerabilidade, regeneração Expert aceita e recusada, HP máximo com e sem congelamento, custo vital, ajuste, morte e HP adulterado: `CombatScoreTests`, `RegenerationCombatTests`, `RacialArsenalTests`.
- Golpe fatal e não fatal a 0 HP, armadura e defesa total a 0 HP, morte sem golpe, reflexão e golpe de origem múltipla: `CombatScoreTests`. Execução com repetição, reabertura e correção no PostgreSQL: `StabilityTests.BlowThatKillsSomeoneAlreadyDownSurvivesReplayReopenAndUndo`.
- Luta acima da retenção, reabertura, comando repetido, correção para o ponto mais antigo, sigilo do jogador e luta antiga no PostgreSQL: `StabilityTests.ScoreSurvivesRetentionUndoReplayAndReopenAndStaysPrivate`.

## O que não faz

- Não declara abate nem assistência: janela, empate e frações seguem sem fonte (P17). O dano acumulado em cada marco não guarda horários individuais; uma janela por tempo exigirá registro adicional quando for decidida.
- Não converte nada em XP. Pesos, teto e regra contra farm seguem sem fonte (E e F2).
- Não mostra nada ao jogador. A leitura do mestre é a [D2](mega2-combat-analytics-d2.md).
- Usos, acertos, erros e gasto de Energy não entram no placar.
