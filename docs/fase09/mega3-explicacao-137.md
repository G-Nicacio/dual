# D09-137: como cada valor da prévia foi definido

Na prévia rápida, o mestre clica em "Explicar os valores" e escolhe um candidato. Para nível, Potencial, estoque verdadeiro, naturais, investimentos, perícias e maestrias, a tela mostra três coisas separadas: o valor, como ele foi definido e os parâmetros que valiam para ele.

| Como foi definido | Quando aparece |
|---|---|
| Fixo na receita | Nível, Potencial ou estoque iguais para todos |
| Manual, Preservado ou Fixado, sem registro | Valor fixado neste candidato, com a origem que o rascunho guardou |
| Concedido | Atributo extraordinário |
| Calculado, sem sorteio | Só um resultado é possível com o nível, o Potencial e os valores já fixados do candidato |
| Pesos sorteados | O sorteio foi dos pesos e a divisão foi calculada: atributos com variabilidade e maestrias regeneradas |
| Sorteado | Havia mais de um resultado possível |
| Não demonstrado | Naturais e investimentos de candidato com plano excepcional |

## O que não é chamado de sorteio

Maestrias da primeira geração. Atributos com variabilidade zero. Mínimo igual ao máximo, exclusão, mínimos que gastam o orçamento inteiro, máximos que só cabem cheios e um único valor aberto. Opção única de nível ou Potencial, e faixa de estoque com um valor só.

## Garantias

- **Fatos, não causas.** Os parâmetros são os da receita (peso, prioridade, especialização, mínimo, máximo ou exclusão) e o natural convencional do motor. A tela não diz qual foi decisivo nem com que chance.
- **O servidor refaz a receita.** A consulta monta a mesma prévia e descreve o resultado. A tela só mostra a resposta se todos os valores baterem com a prévia aberta.
- **Conferido contra o motor.** O teste repete cada receita com 80 seeds: o que é chamado de definido não pode variar, e o que é chamado de sorteado precisa variar.
- **Só o mestre, só leitura.** Rota `POST /api/campaigns/{campanha}/generation/quick-explanation`. Não grava, não muda sorteio, prévia ou rascunho, e a fonte da concessão não sai nela.

## Limites

"Pesos sorteados" não garante que outro sorteio mudaria aquele valor. Talentos, equipamento, recursos e ficha integral não são explicados. Quando a política de maestrias da campanha impede a etapa, não há linha de maestria.
