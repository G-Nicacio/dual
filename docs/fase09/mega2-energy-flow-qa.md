# MEGA2 — QA energética (primeira fatia)

Baseline 2314 testes / 348 caminhos. Sem alterações de produção. Sete casos novos: dois PostgreSQL, dois de regeneração automática, um Expert, um vital e um candidato prospectivo sem EN.

- PostgreSQL: fixture de autoridade experimental em campanha descartável; declaração e resolução por CampaignService real, perda de autoridade persistida em transação SQL antes de reconectar, sem incremento artificial da revisão. Não é teste do comando público de revogação, que continua bloqueado. Controle sem perda de autoridade, pagamento convencional recusado sem mutação/recibo/evento e Strahl com IgnoreLimit comparado ao controle; replay concorrente deve gravar uma única resolução.
- Regeneração automática: executor real EndTurn, com e sem EN06, HP e Energy, recibo e evento. Expert e vital exercitam a janela real após recarga JSON: Expert insuficiente não paga nem consome reação; vital insuficiente segue para um único teste de sobrevivência sem pagamento parcial. Reações e estruturas permanecem pendentes, assim como PostgreSQL específico para regeneração.
- Candidato experimental sem qualquer EN selecionado: orçamento real preenchido por talento sintético convencional, selo exige autoridade e materialização continua vetada.
- Golden do formato 1 anterior ao Prospective não calculado: o ambiente do Leo não tem SDK .NET. Não substituir por hash inventado. Planejar execução contra a árvore pré-Prospective isolada; teste atual continua comparando chamadas da mesma versão.

Nenhuma promoção EN06–EN09, nenhuma abertura N7–N10, nenhuma mudança de cânone.
