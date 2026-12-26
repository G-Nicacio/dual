# D09-024 e D09-116: faixas de estoque e presets de estado inicial

26/12/2026. Implementada em cópia isolada; aguarda auditoria da Dot. Fonte: "Parecer CCO/CEO sobre o Gerador de NPCs", 25/12/2026, seções 5, 6 e 7, com VERDE documental da Dot informado pelo Gustavo. Os valores são bases experimentais editáveis pelo mestre, não constantes da lore.

## Estoque verdadeiro (D09-024)

| Preset | Mínimo | Mais comum | Máximo |
| --- | ---: | ---: | ---: |
| Muito baixo | 1.000 | 3.000 | 5.000 |
| Baixo | 5.000 | 7.000 | 8.000 |
| Comum, padrão da tela | 8.000 | 10.000 | 12.000 |
| Alto | 12.000 | 14.000 | 20.000 |
| Fora da curva | 20.000 | 25.000 | 40.000 |
| Excepcional | 40.000 | 50.000 | 100.000 |

- O preset só preenche três campos. A receita guarda os números, nunca o nome, e a tela reconhece o preset por eles. Números diferentes aparecem como "Personalizado".
- Com o valor mais comum preenchido, o sorteio é triangular. Sem ele, continua uniforme. O valor fixo continua disponível.
- O sorteio triangular é contínuo e depois arredondado para inteiro, do meio para cima. Ele tem um fluxo próprio de números, então receitas, rascunhos e templates com faixa uniforme reproduzem os mesmos resultados de antes.
- Mínimo igual ao máximo devolve aquele número. Valor mais comum fora da faixa é recusado.
- O nível não muda nem seleciona a faixa, e regenerar partes do NPC não sorteia o estoque de novo. Não há mistura automática entre faixas nem peso de população.
- A tabela de probabilidades usa a área exata do triângulo em cada faixa de leitura, já contando o arredondamento.

## Estado inicial (D09-116)

| Preset | HP que resta | Energy que resta |
| --- | ---: | ---: |
| Descansado, padrão | 100% | 100% |
| Levemente cansado | 100% | 80% |
| Cansado | 100% | 60% |
| Exausto | 100% | 20% |
| Ferido | 65% | 100% |
| Ferido e cansado | 65% | 60% |
| Muito ferido | 30% | 50% |
| Crítico | 10% | 10% |

- A porcentagem vale sobre o HP máximo e a reserva acessível da ficha integral, que o motor já deriva. Estoque verdadeiro, parte protegida e máximos não mudam. O resultado é arredondado pela regra do motor, do meio para cima.
- São atalhos de HP e Energy. Não aplicam condição, lesão, evento, ativação ou descanso, e "Exausto" não é a condição de combate.
- O mestre pode digitar qualquer porcentagem, com até 2 casas, ou continuar usando o déficit em número. As duas formas no mesmo recurso são recusadas.
- 100% é sempre o máximo exato, mesmo quando a reserva tem fração, e o arredondamento nunca passa do máximo.
- Porcentagem ou fonte omitida no pedido é recusada na leitura, sem criar rascunho nem revisão. Zero só vale escrito.
- Energy pode começar em 0%. HP não: 0 é estado moribundo, que este fluxo não cria. Porcentagem que o arredondamento levaria a 0 HP também é recusada, sem subir para 1.
- Recurso cheio não vira registro. Nos outros, a ficha criada guarda o déficit resolvido e a fonte, por exemplo "Preset Ferido", na mesma consulta privada de D09-117.

## Situação

D09-116 fica pronta. D09-024 fica pronta para a escolha de uma faixa por receita; calibração por dados de jogo continua futura.
