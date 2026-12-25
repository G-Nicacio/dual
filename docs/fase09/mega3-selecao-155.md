# D09-155: seleção por métrica

25/12/2026. Implementada em cópia isolada; aguarda auditoria da Dot. Fonte: D09-155, "seleção automática por critério (ex. top 5 Energy de 100), mantendo acesso a resultados restantes; sem aprovação automática".

- Na comparação da prévia rápida, o mestre escolhe uma métrica, a ordem (maiores ou menores) e quantos quer. Um botão troca a seleção atual por esses candidatos.
- Concorrem todos os ativos, inclusive os ocultos pelo filtro. Descartados nunca concorrem.
- Quem não tem a medida não concorre e é listado. Ausente não vale zero.
- Empate no corte é resolvido pela posição do candidato, como no núcleo, e a tela lista quem empatou e ficou de fora.
- Se houver menos candidatos medidos do que o pedido, só os medidos são selecionados, e a tela informa o pedido e o número efetivo.
- Nada é aprovado, descartado ou reordenado. Favoritos, nomes e déficits não mudam, e a troca é uma única ação para desfazer.

**Limites.** Usa uma métrica por vez, sem nota combinada, função ou Índice de Poder. Vale para o lote da tela, de até 20 candidatos.
