# Fórmulas do gerador

26/12/2026. Atende à seção 5.3 do parecer CCO/CEO de 26/12/2026, que delegou as fórmulas e pediu todas no relatório. Aguarda auditoria da Dot.

Convenções: *v* é a variabilidade da categoria, de 0 a 1. *u* é um sorteio de 52 bits, de 0 até antes de 1. Cada etapa de cada candidato tem a própria sequência, tirada da semente. "Arredonda" é meio para longe do zero.

## Orçamentos, que nenhuma variabilidade altera

| Categoria | Conta | Limite por item |
|---|---|---|
| Atributos | arredonda(arredonda(120 × 1,5^(nível − 1)) × Potencial) | mínimos e máximos do mestre |
| Perícias | 18 + 3 × (nível − 1) | 10 |
| Maestrias | nível + 1 | 5 |
| Talentos | 4 × nível | uma vez cada |

Modificador de atributo: arredonda(3 × log2(valor ÷ 10)).

## Variabilidade

Atributos, perícias e maestrias podem ter valor próprio. Em branco, herdam o geral; zero digitado vale zero. Receita antiga, sem o campo, usa o geral em atributos, 1 em perícias e nada em maestrias.

**Atributos e maestrias:** peso final = peso × (1 + v × (2u − 1)). Em 100%, cada peso vai de 0 a 2 vezes o original. O orçamento é então dividido na proporção exata: mínimos primeiro, recálculo quando alguém chega ao máximo, sobra para o maior resto e desempate pela ordem fixa.

**Perícias:** parte dividida = piso((1 − v) × pontos livres), pelos pesos. O resto é comprado ponto a ponto por sorteio ponderado entre as que ainda cabem. Qualquer *v* acima de zero sorteia ao menos um ponto. Pontos livres são o orçamento menos mínimos e travas.

A diferença é proposital. Em perícias o orçamento é pequeno e a tabela de chances continua exata.

## Preferências

| O quê | Peso |
|---|---|
| Especialização 0, 25, 50, 75, 100 | grupos principal, secundário e restante em 1:1:1, 45:32:23, 55:29:16, 65:25:10, 80:15:5, divididos dentro do grupo |
| Perícia ou maestria preferida, menor, comum | 4, 2, 1; o peso digitado pelo mestre multiplica |
| Mistura de até 3 arquétipos | soma de participação × peso do arquétipo, reduzida aos menores inteiros |

## O que se observa em 0, 25, 50, 75 e 100%

Receita de Duelista, nível 4, Potencial 1, especialização 50, cinco lotes de 20 NPCs (sementes 1 a 5). O teste `GenerationVariabilityReferenceTests` refaz a tabela e falha se um número mudar. "Diferentes" conta fichas distintas entre 100. "Mudou" é a parte dos pontos fora do lugar que teriam em 0%. "No preferido" é a parte gasta no que a receita prefere: os dois atributos principais, as três perícias e as duas maestrias.

| v | Atributos: diferentes, mudou, no preferido | Perícias | Maestrias |
|---|---|---|---|
| 0% | 1; 0%; 55,1% | 1; 0%; 51,9% | 1; 0%; 40,0% |
| 25% | 100; 5,8%; 55,0% | 99; 14,6%; 45,4% | 64; 40,2%; 52,0% |
| 50% | 100; 11,7%; 54,9% | 100; 21,6%; 47,4% | 64; 41,0%; 53,8% |
| 75% | 100; 17,9%; 54,5% | 100; 25,1%; 48,7% | 69; 42,6%; 52,8% |
| 100% | 100; 24,7%; 53,9% | 100; 25,9%; 49,0% | 75; 46,4%; 48,8% |

Leitura honesta:

- Nos atributos, a mudança cresce quase em linha reta e a identidade da receita se mantém.
- Nas perícias, quase toda a diferença aparece até 50%. A parte no preferido não cai em linha: com a divisão exata, o teto e o arredondamento favorecem as preferidas em 0%.
- Nas maestrias, 5 pontos entre 10 famílias são poucos. Em 0% o desempate é sempre igual, então 25% já muda muito. Isso é arredondamento, não erro do sorteio.
- **Não há promessa de que mais variabilidade sempre dê mais diferença** em todo número, receita ou semente.

## Escolha inteligente

As contas estão em [mega3-escolha-inteligente.md](mega3-escolha-inteligente.md). Ganho médio de cada medida, em relação ao que o sorteio dava, na mesma receita com variabilidade 25%, coerência 50%, esforço rápido e 10 NPCs:

| Qualidade | Ataque | Resistência | Reserva | Limite | Deslocamento | Iniciativa | Perícias |
|---|---|---|---|---|---|---|---|
| 0% | 0,0% | 0,0% | 0,0% | 0,0% | 0,0% | 0,0% | 0,0% |
| 25% | 45,6% | 77,1% | -0,4% | -0,4% | 5,7% | 10,6% | 0,0% |
| 50% | 81,8% | 142,7% | -0,4% | -0,4% | 8,8% | 14,0% | -0,1% |
| 75% | 114,5% | 166,7% | -0,4% | -0,4% | 9,8% | 16,3% | 0,1% |
| 100% | 179,0% | 211,0% | 0,3% | 5,4% | 10,8% | 16,9% | 0,1% |

São 10 Duelistas de nível 4: é evidência exploratória, não calibração, prova de melhor ficha possível nem garantia de vitória.

Ataque e resistência partem de valores baixos, porque o sorteio espalha maestrias e modificadores, e cada ponto de vantagem muda a chance de acertar ou de ser acertado; por isso as porcentagens são altas. A média das perícias quase não muda porque trocar pontos entre perícias de mesmo valor quase não muda a média.

Nos talentos ela pesa o sorteio em vez de escolher: *peso = arredonda(1 + qualidade × maior entre 9 × ganho ÷ maior ganho e afinidade − 1)*, de 1 a 10, só para o que o mestre não marcou. Nas armas, entre iguais em raridade e posição: *peso = arredonda(1 + qualidade × 9 × (dano esperado − pior) ÷ (melhor − pior))*. Na profundidade dos talentos: *peso = arredonda(1 + 9 × |valor| ÷ 100)*, para quem tem pré-requisito (valor positivo) ou para quem não tem (negativo).

## Outros sorteios

- **Nível e Potencial:** categoria com os pesos inteiros do mestre, de 1 a 1.000.000.
- **Estoque verdadeiro:** inteiro uniforme na faixa. Com moda, triangular entre mínimo, moda e máximo, arredondado.
- **Especialização extrema:** só com autorização; sugestão de 0,5% por NPC. O atributo sai pelos pesos da receita e recebe de 90% a 98% dos pontos livres, inteiro uniforme na faixa. Limite ou trava que impeça deixa a ficha comum e registra o motivo.
- **Lesão antiga:** só com autorização; sugestão de 0,5% por NPC. A chance é um evento só; os pesos (70, 10, 4, 7, 3, 2, 1, 1, 1, 1) dividem o evento que já saiu. A tela separa a chance pedida da que vale depois das restrições de anatomia e regeneração.
- **Talentos:** sorteio entre todos os pacotes legais do orçamento. Peso do pacote = produto dos fatores dos favorecidos presentes e dos desfavorecidos ausentes, de 2 a 1.000. A chance mostrada é a contagem exata.
- **Equipamento:** peso do conjunto = produto dos pesos de cada peça. Sem pesos do mestre, (1 + rank) ÷ (1 + raridade)². Com eles, (1 + rank) × peso da raridade. Mão vazia vale 1 + rank de Artes Marciais. Conjuntos dentro da carga confortável têm preferência.
- **Peça lendária:** só com autorização, no máximo uma por NPC; sugestão de 0,2% por NPC elegível.
- **Nome, idade, altura e peso:** chance igual entre os nomes livres, os anos, as alturas e os pesos permitidos. A sugestão de nomes está em [mega3-nomes-idade-altura-peso-198.md](mega3-nomes-idade-altura-peso-198.md).
