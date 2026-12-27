# D09-022: curvas e mistura no sorteio de estoque

26/12/2026. Fonte: D09-022, "fixo, uniforme, normal limitada, lognormal, triangular, discreta ponderada, mistura; parametrização e domínio explícitos".

Antes, a tela só tinha pesos discretos, faixa uniforme e faixa com valor mais comum. Agora o estoque verdadeiro também aceita normal, lognormal e mistura de até três faixas.

- **Normal:** valor mais comum e desvio, em pontos de estoque. **Lognormal:** espalhamento em porcentagem do valor mais comum, e mínimo de pelo menos 1. As duas param nas pontas da faixa: o que passaria da ponta não vira a ponta, é redistribuído dentro dela.
- **Mistura:** cada NPC sorteia de qual faixa vem, pelo peso, e depois o valor dentro dela.
- As chances mostradas são as do sorteio, somam 1 e saem da mesma conta. Faixa incompleta é recusada, sem supor o que falta.
- Receita antiga, uniforme ou com valor mais comum, sorteia os mesmos números de antes.

**Limites.** Só o estoque usa as curvas. Nenhum número de frequência no mundo foi sugerido: os valores são do mestre.
