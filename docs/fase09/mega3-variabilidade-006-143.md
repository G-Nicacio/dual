# D09-006 e D09-143: variabilidade por categoria

26/12/2026. Implementada em cópia isolada; aguarda auditoria da Dot. Fonte: "Parecer CCO/CEO sobre o Gerador de NPCs", 25/12/2026, seção 8, com VERDE documental da Dot informado pelo Gustavo.

- **Uma geral e três próprias.** Atributos, perícias e maestrias podem ter valor próprio de 0 a 1. Em branco, a categoria usa a geral. Zero digitado vale zero, mesmo com a geral alta.
- **Uma categoria não mexe nas outras.** Cada uma tem a própria sequência de sorteio.
- **Zero não desliga sorteio pedido à parte.** Nível, Potencial e estoque sorteados continuam sorteados.
- **Receita antiga não muda.** Sem o campo novo, atributos seguem a geral, perícias saem todas do sorteio e maestrias saem fixas até uma regeneração, com os mesmos números e o mesmo formato de antes.

## O que o valor faz em cada categoria

- **Atributos:** nada mudou. O peso de cada um varia em até o valor, para mais ou para menos, antes da divisão dos pontos.
- **Maestrias:** a mesma conta dos atributos, em sequência própria.
- **Perícias:** o valor é a parte dos pontos livres que vai a sorteio. O resto é dividido pelos pesos, como na receita sem sorteio. Com 0,5, metade dos pontos é dividida e metade sorteada. Qualquer valor acima de zero sorteia pelo menos um ponto. Pontos livres são os que sobram depois dos mínimos e das travas.

As contas de maestrias e perícias são escolha técnica minha: o parecer definiu o controle e a herança, não a fórmula. Escolhi a parte sorteada nas perícias porque a tabela de probabilidades continua exata, sem estimativa.

## Tela

- O bloco "Variabilidade" mostra a geral, ainda em 0,25, o modo e os três valores próprios, sempre à vista.
- **Perícias começam preenchidas com 1 em receita nova.** É o que o gerador já fazia. Se começassem em branco, herdariam 0,25 e os NPCs passariam a sair com perícias parecidas sem ninguém pedir. Apagar o 1 faz a categoria herdar.
- **Maestrias começam em branco em receita nova** e herdam a geral. Antes, todos os NPCs do lote saíam com as mesmas maestrias; agora elas variam um pouco.
- **Template antigo não é convertido ao abrir.** Ele vai ao formulário no modo "Como nas receitas antigas", o pedido sai sem o campo novo, o resultado é o mesmo e as maestrias continuam podendo ser regeneradas.
- **A conversão é escolha do mestre.** Trocar o modo ou preencher uma categoria passa a receita para o modo por categoria, partindo do que ela já usava: perícias 1 e maestrias 0. Voltar ao modo antigo apaga os três valores.
- Categoria em zero não oferece regeneração, e a tela diz por quê. Transferência manual de pontos continua valendo.
- Template, lote composto, rascunho, cópia, revalidação e confirmação levam o campo. Na biblioteca ele faz parte de "Variabilidade".

## O que falta

As pendências de cenário de referência e Índice de Poder da mesma seção do parecer são outro recorte.
