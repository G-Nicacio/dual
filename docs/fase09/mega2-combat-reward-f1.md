# F1 e F2: recompensa configurada antes da luta e paga no fim

25/12/2026. GO de QA local da Dot, ambiente oficial pendente. O tráfego exato do valor foi acrescentado depois e aguarda auditoria. A F1 guarda uma escolha do mestre. A F2, de 27/12/2026, paga no fim do combate e está descrita no fim deste documento.

Fonte: ML-P10 e a correção autoral da §136 do Caderno. A recompensa-base é definida pelo mestre ao criar o combate: XP bruto para boss, percentual para as demais lutas.

## Comportamento

- Ao criar o encontro, o mestre escolhe entre não configurar, percentual (luta comum) e XP bruto (boss), e informa o valor.
- A revisão mostra a escolha antes de confirmar. O encontro a mostra depois, com o aviso de que é paga no fim do combate.
- O valor é guardado como foi escrito, em `Encounter.Reward`, sem arredondar e sem teto autoral. Nenhuma fonte define teto.
- Ele trafega como texto entre tela, servidor e banco, porque o número do navegador perde algarismos. O limite é técnico: um valor que o `decimal` não representa por inteiro é recusado, nunca arredondado.
- Recibos da primeira F1, gravados quando o valor ainda era número JSON, continuam valendo. Só para a criação com recompensa, o hash antigo é refeito por inteiro com o mesmo comando; valor, unidade ou qualquer outro campo diferente continua em conflito. Nenhum recibo é migrado.
- O número antigo ainda é lido, inclusive com expoente (`1e-7`). A exceção é o que o `decimal` não guarda por inteiro: antes era arredondado em silêncio, agora é recusado também na repetição.
- Na tela, só algarismos e vírgula decimal. Ponto é recusado, porque `1.000` pode ser mil ou um.
- Zero e negativo são recusados. Ausente significa "não configurada", nunca zero. Lutas antigas ficam assim.
- Só a criação aceita recompensa; qualquer outro comando com esse campo é recusado. Para trocar, o mestre corrige para antes da criação.
- O jogador não recebe o valor. Nenhuma fonte manda mostrar.
- Repetir o comando devolve o recibo. O mesmo identificador com outro valor é conflito.

`MasteryLearningUnit` saiu do laboratório de matemática para o domínio, com os mesmos valores, para não existirem duas unidades.

## Provas

`CombatRewardTests`, `StabilityTests.RewardIsPrivateIdempotentCorrectableAndNeverPaid` e `StabilityTests.ReceiptFromTheNumericFormatStillAnswersAndNothingElsePasses` no PostgreSQL e o cenário F1 em `combat.spec.ts` no navegador.

## F2: pagamento no fim do combate (27/12/2026)

### O que a fonte diz

As linhas são da conversa "Continuar RPG Frederick Conquista", salvo quando outro lugar é citado. O texto delas não está neste repositório.

| Regra | Fonte |
| --- | --- |
| Cada participante relevante recebe a recompensa inteira, sem dividir pelo grupo | Linhas 18735 a 18770, decisão 3B.2, aceita pelo autor |
| Cada maestria relevante recebe a recompensa inteira | Linhas 14433 e 14434 |
| Uso conta para armas, manifestações e capacidades efetivamente usadas: ofensa, cura, defesa, controle, energia e amplificação | Mesma decisão 3B.2 |
| Não há contribuição mínima | D13.3, resposta do autor |
| XP bruto vira percentual por `R(N) = 1000 × 2^(N−1)`, com N igual ao nível do personagem que aprende | "Resposta ao chamado", exemplo do nível 6 com `R(6) = 32.000`, aprovado em D11.1 |
| Percentual por luta comum e XP bruto em boss, escritos pelo mestre | Caderno, §135 e §136 |
| O pagamento vem depois de liquidar a Trwanie | Caderno e ML-P10 |

### Contra farm

O aprendizado sai uma vez no fim do combate, não por número de usos. Só existe se o mestre escreveu a recompensa daquela luta. Golpe contra o próprio time, e defesa contra ele, não ensinam nada. A exclusão do fogo amigo veio da proposta do CCO de 23/12/2026, a que o autor respondeu "legal".

### Como o sistema reconhece o uso

- Ataque pago ensina a maestria da arma ou da técnica, acertando ou não. Efeito em área conta do mesmo jeito.
- Cura do combate ensina a maestria escrita nela ou, sem isso, a da manifestação ligada à política de Energy. Cura por Vox ensina Vox. Curativo sem técnica não ensina, porque não há maestria declarada.
- O Guardião que bloqueia pelo aliado treina o próprio escudo quando o golpe chega. Oferecer-se sem que haja bloqueio não ensina, e o aliado não ganha por isso.
- Bloqueio com escudo ensina Escudos. Aparo ensina a arma que aparou. Esquiva não usa maestria e não ensina.
- Vox, capacidade racial, técnica divina, regeneração deliberada e cibernética ensinam a maestria que cada definição declara.
- Quem morre ao pagar a dívida da Trwanie não aprende. Quem cai e tem sobrevivência aprende.

### Aptidão que ainda não foi registrada

Nada é presumido: o aprendizado fica esperando no encontro, visível só para o mestre. Fica guardado também o que valia naquela luta (Inteligência, talentos de aprendizagem e transferência). Quando a aptidão é registrada, cada luta é paga uma vez, com os fatores dela. Exemplo: 4%, 6% e 2% esperando viram 24 pontos percentuais para uma aptidão de 2×.

### O que fica de fora

Manobra corporal, como agarrar e derrubar, não ensina: nenhuma fonte diz qual maestria ela treina. O bônus de maestria que ela já usa continua igual.

O bônus de participação por estatística é desejo do autor, mas nenhuma fórmula, peso ou teto foi aprovado. Ele não existe no código, e a recompensa-base é paga inteira.

Provas: `MasteryLearningAwardsTests`, dentro de `CombatTalentsTests`.
