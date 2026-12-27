# D09-014: nível sorteado com pesos do mestre

25/12/2026. Implementada em cópia isolada; aguarda auditoria da Dot. Fonte: D09-014, "distribuições de nível personalizáveis e aleatórias, dentro de combinações legais".

- Na prévia rápida, o mestre escreve um nível e um peso por linha. Cada candidato recebe um desses níveis. Campo vazio é o nível fixo de sempre.
- **Nenhum peso vem sugerido.** Não há distribuição padrão, exemplo numérico na tela nem percentual. A proporção é decisão do mestre.
- Valem níveis distintos de N1 até o teto da origem escolhida: N4 para humano e híbrido, N6 para demônio e deusa puros. O peso é inteiro, de 1 a 1.000.000. Fora disso, a receita é recusada, e nada é ajustado. O teto do peso é operacional.
- O candidato que sai no N3 é exatamente o que a mesma receita daria naquela posição com nível fixo 3: o sorteio de nível tem sequência própria e não desloca nenhuma outra.
- Cada candidato mostra o próprio nível e o próprio orçamento. A confirmação usa os dois, inclusive para os pontos de talento.
- Regenerar atributos, perícias ou maestrias, comparar alternativas e transferir pontos não muda o nível.
- Pesos e níveis vão para o rascunho, a revalidação, a cópia de revisão, o template e a exportação. O CSV traz o nível de cada candidato.
- Receita sem sorteio fica idêntica, sem campo novo na prévia, no rascunho nem no recibo.

## Recusas

O nível fixo continua sendo um dado da receita, como o Potencial fixo: mesmo sem uso no sorteio, precisa caber no teto da origem. A prévia, a consulta de probabilidades e a de limites usam a mesma verificação e recusam com o mesmo erro.

O nível não é sorteado junto de Relíquia planejada, Profano, Avatar, Primeiro Eco, Imortalidade ou atributo extraordinário. Essas são decisões sobre um indivíduo, e nenhuma fonte diz como combiná-las com um nível aleatório. A recusa tem nome próprio (`generation_level_plan_unsupported`).

A Relíquia opcional, escolhida só na confirmação, continua permitida: ali o nível de cada ficha já é conhecido, e a regra é a mesma do nível fixo de N1 a N4. O vínculo não muda nível, gastos, recursos nem talentos.

## Probabilidades e limites

- As consultas de probabilidade ganham uma tabela de nível, com pedida, efetiva e observada, no mesmo sentido do [Potencial](mega3-probabilidades-188-193.md).
- O motor testa cada par de nível e Potencial, porque um limite pode caber num par e não em outro. A efetiva só aparece quando os pares que cabem são todas as combinações entre os níveis e os Potenciais possíveis. Se houver mistura, as duas tabelas dizem "não calculada".
- "Conferir limites sem gerar" responde por par de nível e Potencial.
- A chance das perícias não é calculada com nível sorteado, porque cada nível tem outro número de pontos. A tela diz isso, em vez de mostrar a conta de um nível só.
- O sorteio não desvia de um nível que não cabe nos limites. Se ele sair para qualquer candidato, a geração inteira é recusada, e a tela avisa.

**Limites.** Acima do teto da própria origem, o nível depende de Relíquia ou de outro plano individual, e por isso não é sorteado. A chance das perícias com nível sorteado sai pela [estimativa por amostra](mega3-probabilidades-188-193.md#estimativa-por-amostra).
