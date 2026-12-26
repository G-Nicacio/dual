# D09-198: nomes, idade, altura e peso

26/12/2026. Implementada em cópia isolada; aguarda auditoria da Dot. Fonte: "Parecer CCO/CEO sobre o Gerador de NPCs", 25/12/2026, com VERDE documental da Dot informado pelo Gustavo.

Fica na preparação das fichas e começa em branco. Em branco, nada é sorteado, e a preparação sai com os mesmos números e o mesmo formato de antes.

- **O sistema não traz lista nem tabela.** Nomes e faixas são digitados pelo mestre. Nenhum padrão por raça, idade ou população foi criado, e uma raça nunca ganha estereótipo automático.
- **Nome digitado fica.** Só quem está sem nome recebe um da lista. A opção "Não repetir" conta também os nomes que a campanha já usa. Ela vale só para o sorteio: nome digitado igual a outro digitado, ou a alguém da campanha, fica como o mestre escreveu. Lista curta demais é recusada inteira, sem repetir nome escondido nem inventar outro.
- **Idade por faixas.** De uma a dez, sem sobreposição. Cada ano permitido tem a mesma chance, então a faixa mais larga sai mais vezes. Várias faixas precisam ter os mesmos campos.
- **Altura e peso juntos pedem a relação entre os dois.** É o peso dividido pela altura ao quadrado, também digitado pelo mestre, para o sorteio não combinar valores incoerentes. Se nenhuma combinação servir, a receita é recusada.
- **Idade congelada de Imortal fica.** Ela só escolhe a faixa. Fora de todas as faixas, a preparação é recusada.
- **Nada disso vira número de regra.** Atributos, HP, Energy, talentos e equipamento não mudam.
- **Conjuntos reutilizáveis.** Listas e faixas podem ser salvas na campanha, só para o mestre, com versões. Usar um conjunto troca o que está na tela e não muda nenhum NPC.

Cada candidato tem a própria sequência de sorteio para altura, peso e idade, tirada da seed da receita: selecionar outro candidato não muda a dele. Com "Não repetir", o nome depende de quem mais está no lote, porque a lista é dividida.

## Escolhas técnicas minhas

O parecer definiu o controle do mestre e a coerência, não a conta. São técnicos, para conferência: chance igual por ano, por altura e por peso permitidos; idade em anos inteiros, altura em centímetros e peso em décimos de quilo; até 500 nomes por lista.

## O que falta

Catálogo pronto de nomes e tabelas de referência não existem. Se o autor quiser oferecer uma lista do cenário, ela entra depois como conjunto comum.
