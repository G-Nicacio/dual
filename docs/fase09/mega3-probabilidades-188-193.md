# D09-188 e D09-193: probabilidade pedida, efetiva e observada

25/12/2026. Implementada em cópia isolada; aguarda auditoria da Dot. Fontes: D09-188, "explicar exclusões, probabilidades efetivas e incompatibilidades"; D09-193, "probabilidades solicitadas/efetivas/observadas"; QA-01 e a seção correspondente dos [contratos](02-contratos.md).

O mestre escreve pesos para o Potencial, os atributos e as perícias ([limites e pesos](mega3-limites-047-055.md)). Têm probabilidade calculada o Potencial, nesta seção, o [estoque verdadeiro](#sorteio-do-estoque) e as [perícias](#sorteio-das-perícias). Atributos e maestrias não têm conta exata; a tela oferece uma [estimativa por amostra](#estimativa-por-amostra). Com [nível sorteado](mega3-nivel-sorteado-014.md), o nível também tem, e a das perícias deixa de ser calculada.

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
- Conferir os dois extremos não é prova universal: os valores do meio são cobertos pela leitura do código. Não se conhece receita em que um extremo falhe, e esse ramo não tem teste próprio.
- A conclusão vale só para esta receita. Se limite, custo, déficit ou escolha de build passar a depender do estoque, ela precisa ser refeita.
- Sorteio, sementes, limites e fichas não mudaram.

## Sorteio das perícias

Os pontos de perícia já eram sorteados um a um, na proporção dos pesos. Quem chega ao máximo sai do sorteio. A quantidade de pontos depende só do nível. Esta parte mostra o que isso dá no fim da ficha.

| Coluna | O que é |
|---|---|
| Peso · chance no 1º ponto sorteado | O peso pedido, sobre a soma dos pesos das perícias que podem receber pontos |
| 1 ponto ou mais, No máximo | Chance teórica de a ficha terminar assim |
| Média teórica | Pontos esperados; a soma das 16 é sempre o orçamento |
| Observadas | O que saiu nos candidatos gerados, inclusive descartados e regenerados |

- **Peso não é chance final.** Peso 4 não dá quatro vezes a média de peso 1 quando há máximo ou mínimo no caminho.
- As chances são teóricas e **aproximadas**: fórmula com cálculo numérico, sem simulação. Nas oito receitas pequenas dos testes, a maior diferença para a enumeração exata do mesmo sorteio em frações foi de 0,0000000000012. É o que se observou nelas, não uma garantia para toda receita.
- Se os mínimos pedidos gastam o orçamento inteiro, nada é sorteado: não existe chance no primeiro ponto, e a tela diz "sem sorteio". O resultado final continua aparecendo, porque é certo. Perícia que já começa no máximo aparece como "já no máximo".
- Perícia com mínimo mostra a chance de o resultado final ter ao menos 1 ponto, e não de sortear um ponto.
- 0% e 100% só aparecem quando a receita prova impossibilidade ou certeza. Todo o resto entre 0 e 0,01% vira "menos de 0,01%", e acima de 99,99%, "mais de 99,99%", por menor que seja a diferença. Perícia excluída aparece como excluída.
- Candidato com perícia fixada à mão fica fora da observada, e a tela informa quantos. Regenerar perícias ou escolher uma alternativa é seleção do mestre: a tela avisa que a observada não é amostra neutra nem estimativa da chance, e diz quantos candidatos passaram por isso.
- Com plano por candidato (Relíquia, Avatar, Primeiro Eco, Profano, Imortalidade ou atributo extraordinário), a tela diz que não calculou.
- "Conferir probabilidades sem gerar" passa a valer também com Potencial e estoque fixos, porque as perícias são sempre sorteadas.

## Atributos e maestrias

- **Atributos, variabilidade zero:** nada é sorteado. A mesma receita, o mesmo nível e o mesmo Potencial dão a mesma divisão.
- **Atributos com variabilidade, maestrias e tudo que passa pela escolha inteligente** não têm conta exata. Para esses, a tela estima por amostra.

### Estimativa por amostra

"Estimar por amostra" gera 400 candidatos com a mesma receita, ou 100 quando há escolha inteligente, conta o que saiu e joga fora. Nada é gravado.

- É a própria prévia rodando, não uma fórmula parecida. As seeds são fixas e separadas da seed da receita: a mesma pergunta dá a mesma resposta, e ela não adianta o lote que vai sair.
- Atributo mostra média, metade e a faixa onde ficam 8 em cada 10. Maestria e perícia mostram chance com margem de erro. **A amostra nunca vira 0% nem 100%** por falta de caso.
- Geração recusada é contada à parte, com o motivo: limites, Vox que não coube no nível sorteado ou treino que encheu as maestrias. Se todas forem recusadas, não há número.
- A seed do mestre não muda a resposta, nem quando a receita dele sortearia um nível que não cabe.
- Com posto de Vox pedido, a tabela de maestrias traz a linha "Vox (posto pedido)". Sem pedido, Vox não aparece, porque o gerador nunca o compra por conta própria.
- Com plano ou concessão por candidato, a amostra é recusada pelo nome: são decisões sobre uma pessoa, não uma população.

## Nível que não paga o Vox pedido

O orçamento de maestrias é nível mais um. Com nível sorteado, um posto de Vox pode caber no N3 e não no N1.

- O nível que não cabe aparece como excluído, com esse motivo, e a chance efetiva fica com os outros. O sorteio não desvia dele: se sair, a geração inteira é recusada, e a tela avisa.
- Com nível fixo, ou raça sem acesso a Vox, ninguém caberia. A consulta é recusada com o nome do problema.
- **Treino que enche as maestrias.** Só acontece com treino altíssimo em quase todas as famílias. Se vale para todo sorteio daquele nível, ele é excluído. Se depende do treino que cada um tirar, a chance fica "não calculada", mesmo que um teste tenha passado.
- "Conferir limites sem gerar" segue a mesma regra e não culpa nenhum limite pelo que é do Vox ou do treino.

**Correção de 27/12/2026 (DOT-0057).** Antes, um nível sem lugar para o Vox derrubava a consulta inteira, e a amostra falhava conforme a seed. Testes: `GenerationMasteryBudgetTests`.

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

**Limites.** A amostra é estimativa. Chance conjunta de dois campos não é mostrada.
