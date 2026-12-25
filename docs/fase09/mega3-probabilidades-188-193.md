# D09-188 e D09-193: probabilidade pedida, efetiva e observada

25/12/2026. Implementada em cópia isolada; aguarda auditoria da Dot. Fontes: D09-188, "explicar exclusões, probabilidades efetivas e incompatibilidades"; D09-193, "probabilidades solicitadas/efetivas/observadas"; QA-01 e a seção correspondente dos [contratos](02-contratos.md).

O mestre escreve pesos para o Potencial, os atributos e as perícias ([limites e pesos](mega3-limites-047-055.md)). Só os dois sorteios da genética têm as probabilidades calculadas aqui: o Potencial, nesta seção, e o [estoque verdadeiro](#sorteio-do-estoque).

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

## Sorteio do estoque

O sorteio do estoque verdadeiro já existia: cada número inteiro da faixa escrita pelo mestre tem a mesma chance, num sorteio separado do Potencial. Esta parte só mostra essa conta.

- **Pedida** é a contagem exata: quantos inteiros a faixa da tabela tem, sobre todos os inteiros pedidos. Não há estimativa nem simulação.
- A tabela divide a faixa em até quatro partes contíguas, só para leitura. Elas não são categorias do sistema, e nenhuma faixa padrão é sugerida.
- **Efetiva** é igual à pedida quando o motor monta a receita e também os dois extremos da faixa. O estoque só entra nos recursos, depois de atributos e perícias prontos, e esta receita não tem limite de estoque.
- Um Potencial excluído não muda a chance do estoque dos outros. Se todos forem excluídos, ou se algum resultado for desconhecido, a efetiva fica "não calculada", nunca 0%.
- **Observada** conta o estoque registrado nos candidatos gerados, inclusive descartados. Candidato sem registro fica fora da conta e é informado.
- Funciona com o Potencial fixo. Sem faixa de estoque, a resposta não ganha campo novo.
- Sorteio, sementes, limites e fichas não mudaram.

## Qual limite não coube

"Conferir limites sem gerar" responde, para cada Potencial pedido ou para o fixo, se os limites cabem. Quando não cabem, atributos e perícias são conferidos em separado, e os dois podem aparecer.

- O motor testa de novo a mesma receita com um limite a menos. São apontados todos os mínimos, máximos e exclusões que, retirados sozinhos, fazem o grupo caber. A lista não escolhe culpado nem sugere valor.
- Se nenhum resolve sozinho, a tela diz isso e informa se o grupo caberia sem nenhum mínimo, ou sem nenhum máximo e nenhuma exclusão.
- Com plano por candidato, uma falha é "não dá para dizer": nenhum limite é apontado.
- Valores fixados num candidato ficam de fora desta conferência, e a tela avisa. Peso nunca impede e é mantido nos testes.
- Nenhum limite é afrouxado, a prévia continua recusando a receita, e a consulta é do mestre e não grava nada.

## Valor fixado contra limite

Quando uma transferência manual é recusada pelos limites, a tela mostra quais limites recusam os valores daquele candidato.

- São apontados os limites que, sozinhos, já não cabem com os valores fixados do grupo. Se o próprio valor está fixado, os dois números aparecem lado a lado.
- Só há conflito provado quando os valores cabem sem os limites e os limites cabem sem os valores. Em qualquer outro caso, inclusive com plano por candidato, a resposta é "não dá para dizer".
- Se cada limite cabe sozinho e só o conjunto não cabe, a tela diz isso e não escolhe nenhum.
- Nenhum valor, trava ou limite é mudado, e nada é sugerido. A transferência continua recusada.
- A consulta aceita também valores fixados enviados direto à API. Maestrias não têm limites nesta receita e ficam de fora.

**Fora desta fatia.** Probabilidades da variabilidade de atributos e dos pesos e prioridades de atributos, perícias e maestrias. Por isso as duas decisões seguem Parciais.
