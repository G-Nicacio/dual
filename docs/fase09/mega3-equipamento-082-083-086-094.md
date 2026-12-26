# Raridade com pesos do mestre e conjunto de equipamento reutilizável

Decisões D09-082, D09-083, D09-086 e D09-094. Complementa [mega2-equipamento-assistido.md](mega2-equipamento-assistido.md).

## Pesos por raridade

No modo de propostas individuais, o mestre pode digitar um peso inteiro, de 0 a 1.000.000, para cada raridade entre os modelos que indicou.

- O peso vale **para cada modelo indicado** daquela raridade. Ele ocupa o lugar da redução padrão `1 / (1 + raridade)²`. O fator `1 + maestria relevante` continua, assim como o peso da posição vazia: 1, ou `1 + Artes Marciais` na mão principal.
- **Nenhum peso é suposto.** Falta de peso para uma raridade sorteável recusa a preparação. Pedido com raridade ou peso ausente também é recusado; só o zero escrito vale zero. Não há valor padrão nem preset.
- **Peso não é garantia nem cota.** Cada ficha preparada mostra a chance real de cada alternativa para aquele candidato, já com maestria, mãos e carga.
- Zero tira a raridade do sorteio. Se tudo for zero, a posição fica vazia.
- Nível, Potencial e riqueza não entram na conta (D09-082). A dependência que existe é indireta: a maestria que a peça usa, as mãos e a carga daquele candidato mudam a chance dele, e elas podem acompanhar o nível.
- Só entram modelos e versões que o mestre indicou e que estão verificados no catálogo. Nada é criado para preencher uma raridade (D09-083).
- Uma peça lendária só pode sair se o mestre indicar o modelo e, ao digitar pesos, der a ela peso maior que zero (D09-094). A frequência rara por NPC foi aprovada depois e está em [mega3-raros-094-123.md](mega3-raros-094-123.md); sem ela, a redução experimental padrão não mudou.
- A mochila é obrigatória e não usa peso.

Mãos, carga, munição, requisitos e restrições continuam conferidos do mesmo jeito. Peça que não cabe com o resto tem chance zero, por maior que seja o peso. Carga confortável continua tendo preferência. Preço desconhecido continua desconhecido.

Sem pesos digitados, sorteio, resposta e selo são os mesmos de antes.

## Conjunto reutilizável

Uma escolha de equipamento pode ser guardada na campanha com nome e versões: modo, modelos com versão, posição, quantidade, [integridade inicial](mega3-integridade-inicial-091.md) e pesos.

- **Não é item nem entrega.** O conjunto não tem dono, cópia, preço, estoque ou Relíquia, e um campo desses recusa o pedido. Usar um conjunto só preenche a escolha da preparação. Itens nascem na confirmação das fichas, uma cópia por NPC.
- Salvar cria uma versão nova e guarda as anteriores, que podem ser abertas pelo número, desde a primeira, e usadas. NPCs existentes não mudam.
- O que a preparação recusaria sem olhar a ficha é recusado ao salvar: modelo ausente ou não verificado, mais de duas mãos no modo manual, arma que exige munição, peso faltando. Modo, modelo, versão e posição são obrigatórios no pedido; só a quantidade tem padrão, 1, e integridade ausente é a máxima do modelo. A **carga** só é conferida na preparação, porque depende de quem usa.
- Se um modelo citado não estiver mais disponível, o conjunto aparece com o motivo e não pode ser usado. Conteúdo ilegível também aparece, e não aceita versão nova por cima.
- Só o mestre da campanha lê e grava. O conjunto não atravessa campanhas.

Rotas: `GET` e `POST /api/campaigns/{id}/generation/equipment-sets`, e `GET …/equipment-sets/{conjunto}/revisions/{versão}`. Usa a tabela de revisões privadas com o formato 1002, **sem migração**. Rascunhos, templates e conjuntos continuam separados.

## Limites

- Na edição, a escolha atual do painel não fica no rascunho. Recarregar a página perde o que não foi guardado como conjunto.
- A ficha confirmada não registra de qual conjunto veio.
- Não há economia, avaliação do conjunto como estratégia (D09-084) nem escolha pela defesa real (D09-085). A escolha inteligente pesa só as armas: [contas](mega3-escolha-inteligente.md).
- Limites de 12 linhas e de 1.000.000 são da tela, não regras de RPG.
