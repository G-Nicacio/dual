# Usabilidade do gerador

Decisão D09-232. 26/12/2026. Aguarda auditoria da Dot. **Aceite visual da tela específica dado pelo Gustavo** no parecer CCO/CEO nº 03, §4. É aceite qualitativo daquela tela, não homologação do site nem da fase. A versão que ele tinha para ver era a demonstração `130f54eb`; as mudanças posteriores, como os templates iniciais, ele ainda não viu. A repaginação visual do site fica para depois da fase, por decisão do Gustavo.

## Como foi medido

Site real com PostgreSQL, no Chromium, com a tela do gerador fechada, com prévia e com todos os blocos abertos:

- axe-core 4.14.1, regras WCAG 2.0, 2.1 e 2.2 (A e AA) e boas práticas;
- larguras de 1280, 390 e 320 px;
- só com teclado, do campo Nível até o botão de gerar.

O axe acha só uma parte dos problemas de acesso. Não houve teste com leitor de tela de verdade nem com pessoas.

## O que apareceu

| Achado | Situação |
|---|---|
| Nenhum erro de WCAG A ou AA. Uma recomendação: tabelas de atributos com o mesmo nome em todos os candidatos | Corrigido: cada tabela diz de qual candidato é |
| Nenhum corte nem rolagem lateral em 390 e 320 px | Nada a fazer |
| 21 paradas de Tab até gerar, todas com foco visível | Atalho leva direto à receita |
| A receita ficava depois do catálogo, dos rascunhos e da biblioteca, e os candidatos ficavam no fim de uma tela muito longa | Atalhos no topo levam à receita, aos rascunhos, à biblioteca, às fichas integrais e aos candidatos. O foco vai junto |
| O texto de abertura listava regras de origem numa frase só | Virou o passo a passo e uma linha com os limites |
| Botões e títulos grudados, texto de apoio em 12 px | Espaço entre blocos e botões, texto em 13 px |

## O que fica para a repaginação

A tela continua longa e com muitas opções. Dividir em etapas ou abas é mudança de desenho, não conserto.
