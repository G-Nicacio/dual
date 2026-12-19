# L08-A2-QA — exclusividade transacional

A2 aprovado no DEV: build/formato, 46 testes .NET focados e 10 Node sem falhas/pulos, 22 caminhos pendentes, HEAD ae5ee16. Revisão da Dot: teste puro não comprova exclusividade sob confirmações simultâneas. Não foi observado bug de concorrência.

O caminho real já usa `CampaignStore.Begin` (`SELECT ... FOR UPDATE` sobre a linha de campanha) antes de validar revisão e chamar `AssetEngine.Apply`; snapshot, recibo, evento e outbox são confirmados na mesma transação. Não alterar produção nem adicionar índice/migração redundante sem evidência.

Dois testes PostgreSQL preparados: duas Relíquias para um portador e dois portadores para uma Relíquia. Cada caso abre duas prévias válidas na mesma revisão, bloqueia a linha por terceira transação e comprova ambas as confirmações aguardando lock real via `pg_stat_activity`/`pg_blocking_pids`. Ao liberar, só uma vence; a outra recebe `stale_revision`. Nova tentativa do perdedor com revisão atual deve falhar por `relic_bond_conflict`, inclusive na prévia, não apenas por revisão obsoleta. Replay vencedor idempotente; novo serviço/leitura persistida, um vínculo, uma revisão, um histórico, um recibo, um evento e um outbox; nenhuma mutação pelo perdedor.

Banco novo descartável UTF-8 no PostgreSQL local, sem usar campanha/dev, sem DROP. Filtro inclui as 46 regressões anteriores, 2 testes existentes de AssetTransactionTests e 2 novos: 50 casos .NET esperados, nenhum skip, 10 Node. Sem Chromium ou homologação completa por enquanto. Execução .NET/PG pendente DEV. A3 fica para depois deste resultado; sem alteração de regras, stage/commit/push/deploy.

## Resultado DEV

50 .NET/PostgreSQL e 10 Node aprovados, incluindo ambas as corridas observadas; 24 caminhos pendentes, HEAD preservado. Sem suite integrada. A3 autorizado em continuidade.
