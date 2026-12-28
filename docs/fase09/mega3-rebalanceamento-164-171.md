# D09-164 e D09-171: rebalanceamento sugerido

26/12/2026. Fontes: D09-164, "rebalanceamento automático para orçamento integral, respeitando travas e dependências"; D09-171, "após edição autoral, sem violar travas".

Na ficha de um NPC que já existe, o mestre pede outra divisão dos pontos de atributo e perícia **já gastos**.

- O mestre dá os focos, escolhe o que não pode mudar e, se quiser, o ataque a medir. A busca é a mesma da [escolha inteligente](mega3-escolha-inteligente.md).
- O gasto total de cada categoria fica igual. Sem pedir a troca deles, talento e maestria não mudam. Natural, HP, Energy e histórico nunca mudam. Nenhuma exigência de talento do catálogo é de atributo ou perícia: elas são de nível, classe, capacidade ou outro talento, então esta troca não quebra nenhuma.
- O pedido só devolve uma sugestão, com antes e depois. Aplicar passa pela edição administrativa de sempre, com prévia, confirmação e registro. O que essa edição recusa, a sugestão também recusa.
- Se nada melhora, a resposta diz isso. Jogador não acessa.

## Quais NPCs, desde 27/12/2026

Qualquer origem e classe registradas, com equipamento, Vox ou Relíquia. A troca é recusada, e a sugestão já nasce dentro do limite, quando tiraria do NPC algo que ele tinha:

- o requisito de FOR de uma peça dele, ou a faixa de carga em que ele estava. Requisito escrito que o sistema não lê segura a queda de qualquer atributo;
- a INT que um Vox aprendido pede, ou as vagas que ele já ocupa.

Requisito que já não era cumprido não impede a troca. O bônus de atributo de peça e implante é refeito a partir da base nova. Continuam fora: ficha sem origem ou classe registrada, NPC controlado por jogador, em combate, ou com efeito, forma ou estado excepcional valendo.

Na prévia do gerador, o orçamento integral já é refeito a cada regeneração, respeitando travas.

## Postos e talentos, desde 27/12/2026

- **Redistribuir postos** e **trocar talentos** são opções separadas, e o papel do NPC orienta a escolha. A soma dos pontos comprados não muda.
- **Só volta o que foi comprado.** O posto precisa ter ponto comprado registrado; o talento precisa ter custado exatamente o preço do cadastro que a ficha guarda. Concessão, aprendizado natural, treino e XP ficam. Registro antigo sem essa prova é protegido, e a tela diz.
- **Raciais e Vox entram.** O posto da capacidade preferida do papel vale um terço de ataque na busca; forma de janela curta vale menos, e o que não combina com o papel vale pouco, mas não zero. São pesos iniciais, em `RacialSpecialization.RankWorth`.
- **Dependentes saem juntos.** Tirar um talento mostra, antes da confirmação, todos os que dependem dele. Talento protegido que se apoia num comprado prende o comprado.
- **O mestre manda:** manter, tirar ou deixar a busca decidir, item a item.
- **Aplicar** é a edição administrativa: atômica, idempotente, com revisão conferida. HP, Energy, cargas, usos e recargas não são restaurados.

**Limites.** As áreas são estimativas contra uma ficha de referência, sem calibração, que é da F11. É busca, não prova da melhor ficha.