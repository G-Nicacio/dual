# D1: placar acumulado do combate

25/12/2026. Implementada em cópia isolada; aguarda auditoria da Dot. Parte do [inventário D0](mega2-combat-analytics-d0.md). Não cria regra, não paga recompensa e não aparece em nenhuma tela.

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
| Barreira | Quem a ergueu |
| Resistência, bloqueio, armadura e outras mitigações | O alvo, uma linha por etapa e por política |
| Vulnerabilidade | Não desconta a prevenção de ninguém |
| Regeneração, dreno e recuperação do Carmim | O próprio |
| Custo vital | Linha de custo do próprio; nunca dano recebido |
| HP máximo alterado, ajuste do mestre, retorno no teste de morte, Ressurgimento | Linhas próprias, com sinal, sem autor |
| Mudança de HP sem fato | `Unexplained`, sem autor, e o placar fica marcado como incompleto |

**Adiado não conta.** Trwanie entra uma única vez, ao encerrar, com o rateio de AN05. A regeneração de último instante entra quando o golpe é liquidado, com o atacante original. Com o HP congelado, alterar CON não gera linha. A prevenção de um golpe recebido em Trwanie conta na hora, porque a proteção já agiu.

**Queda e morte** guardam as contribuições do impacto e o dano acumulado até ali. O registro não escolhe vencedor.

## Desfazer, repetir e lutas antigas

- A correção do mestre devolve o placar salvo com o encontro. A volta do HP não conta como cura.
- Comando repetido devolve o recibo antes do motor e não soma de novo.
- Luta iniciada antes desta versão começa a contar no próximo comando, marcada como incompleta.
- Encontro encerrado não recebe mais nada.

## Provas

- Numa cópia instrumentada, a suíte .NET inteira, com PostgreSQL, comparou HP e fatos em cada comando dos motores de combate, recursos e capacidades: nenhuma diferença. Na D0 eram 91.
- AN01, AN05, reflexão, barreira de terceiro, vulnerabilidade, regeneração Expert aceita e recusada, HP máximo com e sem congelamento, custo vital, ajuste, morte e HP adulterado: `CombatScoreTests`, `RegenerationCombatTests`, `RacialArsenalTests`.
- Luta acima da retenção, reabertura, comando repetido, correção para o ponto mais antigo, sigilo do jogador e luta antiga no PostgreSQL: `StabilityTests.ScoreSurvivesRetentionUndoReplayAndReopenAndStaysPrivate`.

## O que não faz

- Não declara abate nem assistência: janela, empate e frações seguem sem fonte (P17). O dano acumulado em cada marco não guarda horários individuais; uma janela por tempo exigirá registro adicional quando for decidida.
- Não converte nada em XP. Pesos, teto e regra contra farm seguem sem fonte (E e F2).
- Não mostra o placar ao mestre. A tela é uma etapa própria.
- Usos, acertos, erros e gasto de Energy não entram no placar.
