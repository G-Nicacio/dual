# D09-137: como cada valor foi definido

## Prévia rápida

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

## Ficha integral

Com as fichas integrais preparadas, o mestre clica em "Explicar as fichas". Para cada candidato, a tela diz de onde vieram os talentos, o HP, a Energy e o equipamento.

| Como foi definido | Quando aparece |
|---|---|
| Pedido do mestre | Talento obrigatório ou excluído, peça indicada diretamente, tudo que vai na mochila |
| Sem alternativa | Com as escolhas do mestre e o que o candidato pode ter, só havia um resultado: chance 0 ou 1 |
| Sorteado | Havia mais de um resultado. Mostra a chance que valia antes do sorteio |

- **A chance é a do sorteio que fez a ficha.** Sem preferência, todo pacote possível de talentos tem a mesma chance, e o servidor conta todos. Sem pesos por raridade, a chance do equipamento usa a redução padrão por raridade e a maestria do candidato.
- **Impossível não é desconhecido.** Chance 0 é de talento que o próprio sorteio deixa de fora para aquele candidato, com aquelas escolhas. A lista cobre os talentos que o gerador pode dar. Os outros do catálogo da campanha não aparecem e não são chamados de impossíveis.
- **Pré-requisito é fato, não motivo.** A tela diz que um talento é exigido por outro que está na ficha. Não diz que ele foi sorteado por causa disso.
- **HP:** parte do nível, 3 vezes a CON e o déficit digitado. **Energy:** estoque verdadeiro, parte protegida, parte que o personagem acessa e o déficit digitado.
- **Mesma ficha ou nada.** O servidor refaz a preparação e confere o selo; a tela confere talentos, recursos e peças antes de mostrar. Preparar de novo apaga a explicação anterior.
- **Só o mestre, só leitura.** Rota `POST /api/campaigns/{campanha}/generation/quick-drafts/{rascunho}/starter-explanation`. Nada é gravado, e a ficha, o selo e o sorteio não mudam.

## Limites

"Pesos sorteados" não garante que outro sorteio mudaria aquele valor. Na ficha integral, cada Vox diz se foi indicado pelo mestre ou saiu da lista, com a chance de entrar nela. Cada concessão (Inata, Relíquia, Profano, Avatar, Primeiro Eco, Imortalidade, natural extraordinário e Aceitação) aparece como escolha do mestre, com a fonte. A tela não mostra a conta da porcentagem de Energy acessível. Quando a política de maestrias da campanha impede a etapa, não há linha de maestria.
