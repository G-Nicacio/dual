# D09-198: nomes, idade, altura e peso

26/12/2026. Implementada em cópia isolada; aguarda auditoria da Dot. Fonte: "Parecer CCO/CEO sobre o Gerador de NPCs", 25/12/2026, com VERDE documental da Dot informado pelo Gustavo.

Fica na preparação das fichas e começa em branco. Em branco, nada é sorteado, e a preparação sai com os mesmos números e o mesmo formato de antes.

- **O sistema não traz tabela.** Faixas são digitadas pelo mestre. Nomes podem ser digitados ou sugeridos por som. Nenhum padrão por raça, idade ou população foi criado, e uma raça nunca ganha estereótipo automático.
- **Nome digitado fica.** Só quem está sem nome recebe um da lista. A opção "Não repetir" conta também os nomes que a campanha já usa. Ela vale só para o sorteio: nome digitado igual a outro digitado, ou a alguém da campanha, fica como o mestre escreveu. Lista curta demais é recusada inteira, sem repetir nome escondido nem inventar outro.
- **Idade por faixas.** De uma a dez, sem sobreposição. Cada ano permitido tem a mesma chance, então a faixa mais larga sai mais vezes. Várias faixas precisam ter os mesmos campos.
- **Altura e peso juntos pedem a relação entre os dois.** É o peso dividido pela altura ao quadrado, também digitado pelo mestre, para o sorteio não combinar valores incoerentes. Se nenhuma combinação servir, a receita é recusada.
- **Idade congelada de Imortal fica.** Ela só escolhe a faixa. Fora de todas as faixas, a preparação é recusada.
- **Nada disso vira número de regra.** Atributos, HP, Energy, talentos e equipamento não mudam.
- **Conjuntos reutilizáveis.** Listas e faixas podem ser salvas na campanha, só para o mestre, com versões. Usar um conjunto troca o que está na tela e não muda nenhum NPC.

Cada candidato tem a própria sequência de sorteio para altura, peso e idade, tirada da seed da receita: selecionar outro candidato não muda a dele. Com "Não repetir", o nome depende de quem mais está no lote, porque a lista é dividida.

## Escolhas técnicas minhas

O parecer definiu o controle do mestre e a coerência, não a conta. São técnicos, para conferência: chance igual por ano, por altura e por peso permitidos; idade em anos inteiros, altura em centímetros e peso em décimos de quilo; até 500 nomes por lista.

## Sugestão de nomes

Pedida na seção 6.1 do parecer de 26/12/2026: local, sem API externa e reproduzível.

- **Como funciona.** O mestre escolhe um som (Suave, Firme, Cortante ou Solene), a quantidade e uma semente. Os nomes entram no fim da lista, à vista, e podem ser apagados ou trocados antes de gerar.
- **De onde vêm.** Início, meio opcional e fim sorteados entre sílabas escritas para o projeto. Não há dependência nova, licença de terceiros, custo nem dado enviado para fora.
- **A receita não muda.** O servidor continua recebendo a lista de nomes, como antes. A semente dos nomes é só da tela.
- **Som não é cultura.** Nenhum estilo pertence a raça ou povo, e nenhum é associado a um NPC.
- **Repetição.** Nome que já está na lista não volta. Com a mesma semente, pedir mais conserva os primeiros.
- **Cuidado com o acaso.** Um teste percorre todas as combinações atrás de palavrão ou termo ofensivo conhecido.

## O que falta

- Catálogo extenso do cenário e inspiração cultural opcional são conteúdo do autor. Se vierem, entram como conjunto reutilizável, que já existe.
- Tabelas de idade, altura e peso por raça não existem, de propósito.
