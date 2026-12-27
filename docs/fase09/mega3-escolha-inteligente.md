# Escolha inteligente

D09-004, 031, 033, 034, 042, 043, 045, 051, 054, 056, 131 a 135, 139 e 140. 26/12/2026. Implementada em cópia isolada; aguarda auditoria da Dot. Fonte: parecer CCO/CEO de 25/12/2026 e parecer de 26/12/2026, seções 5.1, 5.3 e 5.4.

Depois do sorteio, o gerador pode trocar pontos de atributo, perícia e maestria de lugar para a ficha render mais. Vem desligada: receita sem o campo dá os mesmos números e o mesmo formato de antes.

## O que ela garante

- **Não cria nada.** Mesmo orçamento, mesmos naturais, mesmos talentos. Só muda onde os pontos já concedidos são gastos.
- **Respeita o mestre.** Mínimos, máximos, exclusões, travas e pontos já fixados valem antes da busca. Se nada pode mudar, a tela diz isso.
- **É reproduzível.** Mesma receita e mesma semente dão a mesma pessoa.
- **Não promete a melhor ficha possível**, não simula combate, não usa LLM e não dá nota ao personagem. A utilidade só ordena trocas do mesmo candidato e não aparece como número.
- **Âncora é opcional.** Nenhum dos 15 arquétipos traz uma. O mestre pode fixar com qual atributo e com qual maestria o ataque é medido. Isso não concede arma, técnica nem rank.

## O que é medido

Tudo sai das regras do motor. O oponente é um espelho: mesmo nível e Potencial, os mesmos orçamentos divididos por igual, sem naturais especiais nem equipamento. Assim nenhum número de inimigo foi inventado.

| Medida | Conta | Unidade |
|---|---|---|
| Dano esperado por ataque | média das 20 faces, com crítico do nível, contra a melhor reação do espelho, vezes atributo efetivo ÷ 100, vezes os dados: 1 da arma e mais 1 por posto da maestria, até o terceiro | arma de um dado, em médias desse dado |
| Resistência | HP ÷ fração do golpe do espelho que passa pela melhor reação do candidato | HP |
| Reserva e limite de Energy | valores reais da ficha | Energy |
| Deslocamento | valor real da ficha | metros |
| Iniciativa | chance de d20 + modificador de VEL + maior entre Instinto e Reflexos vencer o espelho; empate vale meio | 0 a 1 |
| Perícias | média, pelos pesos da receita, da chance de vencer um teste oposto contra a perícia média do espelho | 0 a 1 |
| Coerência | 1 − média das distâncias entre as participações do sorteio e as atuais, em atributos e perícias | 0 a 1 |

As reações consideradas são nenhuma, esquiva e bloqueio. Aparo fica fora porque exige postura ativa e contra-ataque definido no perfil. Do bloqueio conta só a metade certa, porque o desconto fixo depende do dano da arma. Sem âncora, o ataque é o melhor entre FOR, VEL e PRE com a maior maestria.

## Como as medidas viram uma decisão

- Cada medida vira **valor ÷ (valor + espelho)**. Igualar o espelho vale 0,5 e cada ganho seguinte vale menos que o anterior. A coerência entra direto, de 0 a 1.
- A utilidade é a média ponderada pelos **focos**, de 0 a 10: Ataque, Resistência, Energy, Mobilidade e Perícias. Energy e Mobilidade são divididas entre as suas duas medidas. A coerência pesa *coerência ÷ 3 × soma dos focos*.
- Todos os focos em zero não descrevem objetivo nenhum, e o pedido é recusado.

## A busca

1. Mede o ganho de cada entrada e a perda de cada saída, uma por vez. É o retorno marginal.
2. Avalia de verdade as trocas entre as 4 melhores entradas e as 4 melhores saídas de cada categoria.
3. Tamanhos de troca em atributos: 1 ponto, 1%, 5% e 20% do orçamento, e o que falta para cada próximo aumento de modificador, até o que a ficha tem. Em perícias, 1 e 3. Em maestrias, 1.
4. Entre as trocas que melhoram, sorteia com softmax de temperatura *variabilidade geral × ganho da melhor ÷ 2*. Variabilidade zero escolhe sempre a melhor.
5. Repete até nada melhorar ou acabar o limite de contas.
6. No esforço cuidadoso, quando nenhuma troca sozinha melhora, tenta pares entre as 8 mais promissoras, inclusive de categorias diferentes.

**Qualidade** é até que parte do ganho o caminho é seguido: para no primeiro passo com *utilidade inicial + qualidade × ganho total*. Com a mesma semente, mais qualidade nunca dá utilidade menor. Zero não muda nada.

**Esforço** é só o limite de contas: 2.000 no rápido e 6.000 no cuidadoso. O limite é conferido **antes de cada conta**, também dentro da lista de melhores entradas e saídas, então nunca é ultrapassado; parada no meio de um passo, vale o último passo concluído, e as trocas medidas só naquele passo são descartadas. Não é "a melhor ficha já medida". (Correção após auditoria da Dot, dot-0051.) A tela avisa quando a busca parou no limite.

## Na tela

Um atalho (Desligada, Leve, Boa, Otimizada ou própria) e, recolhidos, qualidade, coerência, esforço, focos e âncoras. Cada candidato mostra o antes e o depois de cada medida e o valor do espelho. Mover um ponto à mão ou regenerar uma etapa mantém as outras etapas como estavam.

Template, lote composto, rascunho, cópia, revalidação e confirmação levam o campo. Na biblioteca ele faz parte de "Variabilidade".

## Talentos

**Campanha com o catálogo completo:** desde 27/12/2026 a escolha é entre todos os elegíveis, por pacote, como está em [encerramento-15-decisoes.md](encerramento-15-decisoes.md). O texto abaixo descreve a campanha que só tem os 24 iniciais.

Os talentos continuam sorteados na ficha integral. Com a escolha ligada, cada talento permitido recebe um peso pelo que faz por aquela ficha:

- *ganho* é a utilidade da ficha com o efeito menos a utilidade sem ele, com os mesmos focos e o mesmo espelho. Tem número para esquiva, bloqueio, movimento, Observador e Eloquência.
- *afinidade* é o peso da perícia ligada ao talento dividido pela média dos pesos, até 10. É como contam os talentos que dependem da cena, porque inventar um número para a cena seria adivinhar.
- *peso = arredonda(1 + qualidade × maior entre 9 × ganho ÷ maior ganho e afinidade − 1)*. Vai de 1 a 10, e peso 1 não muda nada.

Regras: o que o mestre marcou fica como ele marcou, inclusive excluído e desfavorecido; nada passa a ser obrigatório; requisito e orçamento continuam valendo; o sorteio segue com chance exata para cada talento. A ficha diz "Escolha inteligente" onde o peso veio daqui e "Seu pedido" onde veio do mestre. Qualidade zero, ou a escolha desligada, reproduz a ficha de antes, com o mesmo selo.

## Sinergia entre talentos

Controle opcional, de 0 a 100% (`Synergy`). Zero não grava o campo e reproduz as receitas e os selos antigos.

- *ganho do par* é a utilidade da ficha com os dois menos a soma do que cada um vale sozinho. Só entra talento que tem número e muda a ficha sozinho.
- *peso do par = arredonda(1 + qualidade × sinergia × 9 × |ganho do par| ÷ maior ganho individual)*, de 1 a 10.
- Par que rende mais junto multiplica os pacotes que trazem os dois. Par que se atrapalha multiplica os pacotes que **não** juntam os dois. Nada fica obrigatório nem proibido, e nenhuma combinação é procurada por ser a mais forte.
- O obrigatório do mestre conta como parceiro, porque estará na ficha. O que ele excluiu, preferiu ou desfavoreceu fica como está.
- As chances mostradas continuam exatas: os dois talentos passam a ser contados no mesmo grupo.

Com o catálogo revisado de hoje, o caso real é um só: numa ficha resistente e de poucos reflexos, esquiva e bloqueio disputam o mesmo golpe, e os dois juntos valem menos que a soma. Nas outras fichas a tela diz que mediu e nenhum par mudou nada.

## Armas

No modo de propostas individuais, as armas que o mestre indicou são comparadas pelo dano esperado nas mãos de cada ficha, contra a defesa do espelho, com o melhor atributo que a arma aceita ou o que o mestre fixou.

- A comparação é só entre armas da **mesma raridade e posição**. Ser melhor não torna uma peça rara mais comum, e a chance de a mão ficar vazia não é mexida pelo peso.
- *peso = arredonda(1 + qualidade × 9 × (dano − pior) ÷ (melhor − pior))*, de 1 a 10.
- Se alguma arma do grupo não tem conta, ninguém do grupo recebe peso. Desconhecida não é ruim.
- Foco zero em ataque desliga esta parte. Peso por raridade digitado pelo mestre continua valendo, e zero continua impossível.
- As chances aparecem na ficha preparada, com o peso ao lado.

O peso entra **depois** de mãos, carga, carga confortável e lendária: primeiro ficam só os conjuntos possíveis, depois a preferência redistribui a chance entre conjuntos com as mesmas raridades nas mesmas posições. Assim a chance real de cada raridade é a mesma com ou sem a escolha. Antes a conta vinha antes dos filtros e podia mudá-la (dot-0051).

## Armadura e escudo

O combate lê a defesa no perfil que o mestre preenche, não no item. Então, ao indicar uma armadura ou um escudo, o mestre pode digitar **os números que vai usar no perfil**: tipo da armadura, bônus de defesa e bônus de bloqueio. São opcionais e não preenchem o perfil por ele.

- Com os números, as peças da mesma raridade e posição são comparadas por quanto do golpe do espelho passa pela melhor reação daquela ficha, com o corpo, as perícias e os talentos dela. A fração de dano da armadura conta, como no combate.
- Por isso a mesma dupla tem vencedora diferente: a pesada protege mais um corpo lento, e a leve protege mais um corpo muito veloz.
- *peso = arredonda(1 + qualidade × 9 × (proteção − pior) ÷ (melhor − pior))*, de 1 a 10, com as mesmas regras das armas: raridade e posição vazia mantêm a chance.
- Uma peça sem números no grupo, foco zero em resistência ou qualidade zero: ninguém recebe peso.
- As contas de combate da ficha passam a incluir a peça com números. Sem eles, continuam dizendo que não há conta.

## O que fica de fora, e aparece como falta na matriz

- **Talento com arma, armadura ou escudo** não forma par, porque o equipamento é escolhido depois dos talentos.
- **Armadura ou escudo sem os números do perfil** não entram na comparação.
- **Planos de Relíquia, Profano, Avatar, Primeiro Eco e Imortal** são recusados com motivo: eles acrescentam poder que a conta não mede.
- **Horizontes longos**, reservas durante a luta, técnicas e alcance não são medidos.
- Com a escolha ligada, a tabela de chances por perícia fica "desconhecida": ela vale para o sorteio, não para o resultado depois das trocas.

## Escolhas técnicas minhas, para conferência

O teto de 10 vezes no peso dos talentos, dos pares e das armas, o espelho, a forma *valor ÷ (valor + espelho)*, a temperatura, os tamanhos de troca, os limites de contas e o peso máximo de um terço para a coerência. A maestria fica fora da coerência: juntar os poucos ranks numa família é a própria ideia de uma construção.
