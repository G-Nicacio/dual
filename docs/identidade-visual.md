# Identidade visual do site

Pedido do CEO em 27/12/2026: branco, bege, vermelho carmesim, preto, cinza-escuro e o dourado que o site já tinha.

## Ideia

A marca é o nome do jogo: um disco partido ao meio, com um pedaço de cada metade dentro da outra. A tela repete a mesma divisão. O trilho da esquerda é sempre preto; a página ao lado é bege no tema claro e cinza-escuro no tema escuro.

## Cores

| Papel | Claro | Escuro |
|---|---|---|
| Trilho | `#151314` | `#151314` |
| Página | `#f3ecdf` | `#1e1c1d` |
| Painel | `#fffefb` | `#2a2728` |
| Texto | `#1d1a1b` | `#f5eee2` |
| Ação principal e seção aberta | `#a5152c` | `#a5152c` |
| Links, foco e destaque | `#a5152c` | `#dec18b` |

Todas ficam no começo de `src/Dualidade.Web/src/styles.css`. A arena usa as variáveis `--map-*`; nenhum componente guarda cor própria.

## Letras

Bodoni Moda nos títulos e Archivo no resto, servidas pelo próprio site (`@fontsource-variable`, licença OFL-1.1). As duas cobrem os acentos do português e do polonês.

## Uso

- O tema claro é o inicial. A escolha fica guardada só no navegador (`dualidade-tema`).
- As seções da campanha moram no trilho, em três grupos: Jogar, Consultar e Conduzir (este só para o mestre). Enquanto a mesa ressincroniza, elas somem junto com a página.
- No celular, o trilho vira uma faixa no topo com rolagem lateral.
- A busca só aparece onde filtra alguma coisa: Fichas, Registros e Ajuda.
- Campos curtos ficam lado a lado; textos longos, blocos e botões usam a linha inteira.
- A barra de HP é decorativa. O número escrito ao lado é a informação, e ela não aparece quando o HP não é conhecido.
- O tutorial (`tutorial-steps.ts`) tem uma versão para o mestre e outra para o jogador. Ele abre a seção de cada passo e aponta trechos pelo texto escrito na tela; `tests/tutorial.spec.ts` falha se um trecho apontado mudar de nome.

Nada aqui muda regra, permissão, comando ou o que cada pessoa pode ver.
