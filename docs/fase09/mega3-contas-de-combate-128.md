# D09-126, 128 e 129: contas de combate na ficha integral

Depois de preparar as fichas integrais, o mestre pode digitar a defesa de um alvo, o HP dele e o bônus de quem ataca o NPC. O servidor devolve, para cada ficha, o que aconteceria em **um golpe**, com as mesmas contas do combate.

É só leitura. Não rola dado, não grava, não muda o que será criado, não dá nota e não ordena ninguém.

## O que o mestre digita

| Campo | Para quê |
|---|---|
| Defesa do alvo | Contas de ataque do NPC. Vale para a defesa que o alvo estiver usando |
| HP atual do alvo, opcional | Mostra também a média sem passar desse HP |
| Bônus total de quem ataca o NPC | Chance de o NPC escapar parado, com esquiva e com aparo |

Precisa de pelo menos a defesa ou o bônus. Nada tem valor padrão: campo vazio fica fora da conta, e texto inválido segura o pedido inteiro. O teto de 1.000.000 é técnico.

## O que aparece

- **Ataque**, um resultado por arma nas mãos e por atributo que ela permite: chance de acertar, chance de crítico, menor e maior dano dos dados e média por golpe, já contando os erros. O servidor soma as 20 faces e todas as combinações de dados, e arredonda cada resultado como o combate faz.
- **Defesa:** valores parado, com esquiva, com aparo e com bloqueio, já com os talentos da ficha.
- **HP máximo e movimento**, este antes da carga.

## O que fica sem conta, com motivo

- **Defesa com armadura vestida.** O combate lê o tipo da armadura no perfil que o mestre preenche, não no item. Sem esse perfil, qualquer número seria chute.
- **Bloqueio com escudo.** O bônus do escudo também mora no perfil.
- **Arma que pede arbitragem.** Vale a mesma recusa do combate.

Também não entram: Crimson (o crítico é o comum), condição, Eco, Vox, resistência, armadura do alvo, cobertura, alcance e bônus do perfil de combate. Arma de munição é calculada com o aviso de que a munição não foi conferida.

## Sigilo e consistência

Só o mestre lê; jogador recebe 404. O pedido leva o selo da ficha integral, e o servidor refaz a preparação e confere o selo antes de calcular. Se algo mudou, recusa.

## Limites

- **Sem nota e sem comparação automática (D09-127, 131 e 132).** Pesos por arquétipo e escalas de comparação são decisão de autor e continuam sem fonte.
- **Oponente de referência.** O mestre pode partir de uma ficha do nível pedido com os pontos divididos por igual, e ajustar. É régua, não inimigo típico, e não foi calibrada.
- **Vários turnos (D09-130).** De 1 a 20, repetindo o mesmo golpe ou a mesma capacidade. O dano acumulado sai da distribuição exata do golpe, e o custo passa pelo motor de Energy da ficha, com Vazão, Controle, manutenção e sobrecarga. Quando a conta exata seria grande demais, a tela recusa em vez de aproximar.
- **O alvo não reage.** Nos vários turnos, ele não se cura, não muda de defesa e não contra-ataca. Alternar capacidades é decisão tática, da F10.
- O Índice de Poder não usa estas contas.

## Testes

- `ScenarioReadingTests`: acerto, crítico e média conferidos contra todas as faces e somas de dados contadas por fora; atributos por arma; defesas com talentos; armadura e escudo sem conta; formato do pedido; integração com selo, sigilo, nada gravado e ficha criada igual à lida.
- `scenarioReading.test.mjs`: leitura dos campos e conferência da resposta.
- `generation-real.spec.ts`, "contas de combate": tela, recusas, resultado, sigilo e confirmação depois da leitura.
