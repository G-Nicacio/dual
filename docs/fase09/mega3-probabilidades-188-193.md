# D09-188 e D09-193: probabilidade pedida, efetiva e observada

25/12/2026. Implementada em cópia isolada; aguarda auditoria da Dot. Fontes: D09-188, "explicar exclusões, probabilidades efetivas e incompatibilidades"; D09-193, "probabilidades solicitadas/efetivas/observadas"; QA-01 e a seção correspondente dos [contratos](02-contratos.md).

O único sorteio da prévia rápida com pesos escritos pelo mestre é o do Potencial. Esta fatia cobre só ele.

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

**Fora desta fatia.** Estoque uniforme, variabilidade de atributos, prioridade de perícias e maestrias, e a causa exata da exclusão (qual atributo ou perícia não coube). Por isso as duas decisões seguem Parciais.
