# MEGA2 — QA energética complementar

Baseline 2321 testes / 350 caminhos. Seis novos PostgresFact, cada um com controle e perda de autoridade EN06. Nenhuma mudança de produção.

- Bastion e Przeskok Expert: pagamento depende de vazão integral; revogação não consome reação, energia, posição, janela ou RNG. Rozbicie: contato Expert em Klatka já criada, valor calculado pelo custo da estrutura, revogação preserva estado inteiro e agendamento.
- Regeneração automática, Expert e vital: snapshots sintéticos com janelas reais construídas pelo motor antes de persistir; resolução real pelo CampaignService após recarga. A primeira cobra 135/99 por 90/66 HP; Expert insuficiente rejeita sem mutar, vital insuficiente liquida exatamente um teste de sobrevivência sem pagamento parcial.
- Cada cenário cria campanha descartável, injeta a fixture apenas nela, revoga por UPDATE parametrizado em transação antes da reconexão, sem incremento da revisão. Não testa comando público de revogação, abertura transacional da janela nem revogação simultânea sob lock. Rejeição exige JSON idêntico e zero recibos/eventos; sucesso exige uma revisão, auditoria, recibo e evento mesmo com quatro replays concorrentes e novo serviço.
- Golden histórico formato 1 ainda pendente de execução na árvore pré-Prospective. Não se declara medido. Outros executores e contenção simultânea continuam fora deste recorte.

Sem promoção EN06–09 ou N7–10. SDK .NET e PostgreSQL aguardam DEV.
