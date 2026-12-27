# D09-153: dizer quem impede o lote

26/12/2026. Fonte: D09-153, "preservar candidatos válidos em batch com falhas parciais; confirmação da seleção inteira é atômica".

A confirmação continua sendo de todos ou de nenhum. Quando a preparação é recusada, a tela oferece "Conferir um por um".

- Cada candidato selecionado passa sozinho pela mesma preparação. A resposta diz quem fecha e, de quem não fecha, o motivo.
- **O problema de um não pesa sobre os outros.** Nome inválido, candidato já confirmado, atributo extraordinário já usado, Relíquia recusada ou ocupada e talentos que faltam para o nível marcam só quem os tem.
- O que é do pedido inteiro continua valendo para todos: rascunho, campanha, planos salvos, equipamento e Vox malformados, posição que não está na seleção.
- "Tirar da seleção quem não fecha" só desmarca. Os candidatos continuam na prévia e no rascunho, e o mestre salva e prepara de novo.
- Quem fecha sozinho é conferido também junto dos outros que fecham. Se o conjunto não fecha, a tela dá o motivo à parte, sem culpar ninguém. Exemplo: duas fichas com a mesma Relíquia, ou menos nomes na lista do que fichas em branco.
- Nada é gravado, trocado ou confirmado pela conferência. Rascunho ou campanha que mudou no meio é avisado como tal, e não como defeito de um candidato.

**Correção de 27/12/2026 (DOT-0057).** Antes, a preparação de um só candidato ainda validava nome, uso anterior e Relíquia da seleção inteira, e um erro marcava todos. Testes: `GenerationStarterCheckTests`.
