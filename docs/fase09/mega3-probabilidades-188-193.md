# D09-188 e D09-193: probabilidade pedida, efetiva e observada

25/12/2026. Implementada em cópia isolada; aguarda auditoria da Dot. Fontes: D09-188, "explicar exclusões, probabilidades efetivas e incompatibilidades"; D09-193, "probabilidades solicitadas/efetivas/observadas"; QA-01 e a seção correspondente dos [contratos](02-contratos.md).

O mestre escreve pesos para o Potencial, os atributos e as perícias ([limites e pesos](mega3-limites-047-055.md)). Só o Potencial tem as probabilidades calculadas aqui.

| Coluna | O que é | Denominador |
|---|---|---|
| Pedida | Peso informado | Soma de todos os pesos |
| Efetiva | Peso entre os Potenciais que cabem nos limites | Soma dos pesos que cabem |
| Observada | Quantos candidatos saíram com aquele Potencial | Candidatos gerados com Potencial registrado, inclusive descartados |

- "Conferir probabilidades sem gerar" responde antes da geração. "Comparar probabilidades" acrescenta a observada na população aberta.
- **Excluído pelos limites**, **não calculada**, **sem dado** e **0 observado** são textos diferentes. Nenhum dos três primeiros vira 0%.
- O próprio motor testa cada Potencial sozinho, com a mesma receita. Nada é estimado, e nenhuma probabilidade é multiplicada.
- O sorteio não mudou. Se sair um Potencial excluído para qualquer candidato, a geração inteira continua recusada, e a tela avisa. Por isso a efetiva descreve as gerações aceitas.
- Com plano por candidato (Relíquia, Avatar, Primeiro Eco, Profano, Imortalidade), uma falha pode vir do plano ou do sorteio de um deles. Nesse caso a situação é "desconhecida", e um único desconhecido impede calcular todas as efetivas.
- Defeito da receita é erro da receita, não Potencial excluído.
- A consulta é do mestre, não grava nada e não entra na prévia, no rascunho, no template nem na exportação. Prévias e rascunhos antigos ficam idênticos.

## Qual limite não coube

"Conferir limites sem gerar" responde, para cada Potencial pedido ou para o fixo, se os limites cabem. Quando não cabem, atributos e perícias são conferidos em separado, e os dois podem aparecer.

- O motor testa de novo a mesma receita com um limite a menos. São apontados todos os mínimos, máximos e exclusões que, retirados sozinhos, fazem o grupo caber. A lista não escolhe culpado nem sugere valor.
- Se nenhum resolve sozinho, a tela diz isso e informa se o grupo caberia sem nenhum mínimo, ou sem nenhum máximo e nenhuma exclusão.
- Com plano por candidato, uma falha é "não dá para dizer": nenhum limite é apontado.
- Valores fixados num candidato ficam de fora, e a tela avisa. Peso nunca impede e é mantido nos testes.
- Nenhum limite é afrouxado, a prévia continua recusando a receita, e a consulta é do mestre e não grava nada.

**Fora desta fatia.** Probabilidades do estoque uniforme, da variabilidade de atributos e dos pesos e prioridades de atributos, perícias e maestrias; conflito com valor fixado num candidato. Por isso as duas decisões seguem Parciais.
