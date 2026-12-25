# D2: leitura do registro da luta pelo mestre

25/12/2026. Implementada em cópia isolada; aguarda auditoria da Dot. Mostra o que a [D1](mega2-combat-analytics-d1.md) guardou. Não cria regra, comando, rota nem campo no servidor. Não pontua, não declara abate ou assistência e não paga nada.

## O que o mestre vê

No painel de combate, "Registro da luta (só mestre)" traz os totais por participante, as quedas e mortes e, sob demanda, cada linha registrada. Funciona durante a luta e depois de encerrada, enquanto ela for a última do painel.

| Situação | Texto |
|---|---|
| Registro completo, nada aconteceu | `0` |
| Registro incompleto, nada visto | `desconhecido` |
| Registro incompleto, algo visto | `pelo menos N` |
| Luta iniciada sem registro | "Isso não significa zero: nada foi contado" |
| Dano ou cura sem autor | Aviso separado; não entra no total de ninguém |
| Morte sem golpe conhecido | "causa e autoria desconhecidas" |
| Falha no teste ou decisão do mestre | A causa, "sem golpe associado" |
| Vários golpes na mesma queda | Todos citados, nenhum escolhido |
| Trwanie ativo ou regeneração pendente | Aviso de que o golpe adiado ainda não entrou |

Morte por dano arbitrado fora do motor de ataque continua sem causa, como a D1 registra. A tela não sugere quem mais bateu, e a regra de sobrevivência não mudou. **F2 não pode tratar a atribuição como completa nem distribuir abate ou assistência enquanto esse caso não tiver fonte ou decisão do árbitro.**

"Dano causado a outros" exclui dano em si mesmo, que aparece nas linhas. Prevenção é bruta, por etapa, com atacante e contexto de Trwanie quando conhecidos.

## Sigilo

O registro já chegava só ao mestre, dentro de `private`. Jogador, exportação do jogador e histórico não o recebem; a tela não existe para eles.

## Provas

- `scripts/combat-score.test.mjs`: zero, mínimo e desconhecido; autoria ausente; categorias separadas; morte sem causa mesmo com dano acumulado; reflexão; golpe múltiplo.
- `combat.spec.ts`, cenário D2: ataque real, dano arbitrado, morte sem causa, recarga, tela de celular e ausência no jogador e na exportação dele.
- Sigilo no servidor: `StabilityTests.ScoreSurvivesRetentionUndoReplayAndReopenAndStaysPrivate`, da D1.

## O que não faz

- Não mede acertos, erros, Energy, abates ou assistências, e a tela diz isso.
- Não compara lutas nem abre o registro de lutas antigas que saíram do painel.
