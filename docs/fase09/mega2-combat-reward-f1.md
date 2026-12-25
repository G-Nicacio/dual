# F1: recompensa configurada antes da luta

25/12/2026. Implementada em cópia isolada, sem depender da D1; aguarda auditoria da Dot. Guarda uma escolha do mestre. **Nenhum comando paga, calcula ou reserva a recompensa.**

Fonte: ML-P10 e a correção autoral da §136 do Caderno. A recompensa-base é definida pelo mestre ao criar o combate: XP bruto para boss, percentual para as demais lutas.

## Comportamento

- Ao criar o encontro, o mestre escolhe entre não configurar, percentual (luta comum) e XP bruto (boss), e informa o valor.
- A revisão mostra a escolha antes de confirmar. O encontro a mostra depois, com o aviso de que ainda não é paga.
- O valor é guardado como foi escrito, em `Encounter.Reward`, sem arredondar e sem teto. Nenhuma fonte define teto.
- Zero e negativo são recusados. Ausente significa "não configurada", nunca zero. Lutas antigas ficam assim.
- Só a criação aceita recompensa; qualquer outro comando com esse campo é recusado. Para trocar, o mestre corrige para antes da criação.
- O jogador não recebe o valor. Nenhuma fonte manda mostrar.
- Repetir o comando devolve o recibo. O mesmo identificador com outro valor é conflito.

`MasteryLearningUnit` saiu do laboratório de matemática para o domínio, com os mesmos valores, para não existirem duas unidades.

## Provas

`CombatRewardTests`, `StabilityTests.RewardIsPrivateIdempotentCorrectableAndNeverPaid` no PostgreSQL e o cenário F1 em `combat.spec.ts` no navegador.

## O que falta para pagar (F2), sem fonte ou sem decisão

- Fórmula, pesos e teto do bônus de participação, e a regra contra farm.
- Qual nível N usar para normalizar o XP bruto: `R(N) = 1000 × 2^(N−1)` está aprovada; antes de pagar é preciso confirmar na fonte se N é o nível do personagem ou outro.
- Como o sistema reconhece "maestria relevante utilizada" e "participante relevante".
- O pagamento vem depois de liquidar Trwanie.
