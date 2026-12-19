# L07 — aceite integrado DEV

19/12/2026. Diretor aprovou o recorte implementado de L07 sobre b7a587a, branch codex/l04-b. Inclui SOL/COR/REG e QA1, sem alteracao de mecanica nesta consolidacao.

**980 .NET/PostgreSQL + 10 Node + 66 Chromium = 1056 testes aprovados, zero falhas/pulos.** Exit 0, build sem avisos/erros, formato global, seed ficticio, lint e bundle aprovados (maior chunk 307,41 kB / teto 500 kB; total JS 558,31 kB). Chromium 5,6 min. Baseline L06: 978; incremento L07: 78 testes. Verificador `scripts/verify.ps1 -RequireDatabase -EndToEnd` em bancos novos descartaveis UTF-8.

Evidencia local: `.tools/leo-logs/l07-qa2-integrado.log`; SHA-256 `738a464bba2f213f4eab0b2372c10c9a55ea64bed6a5cc42abf6fe86dd724e0d`. Recibo e exit locais conferidos. 428 fontes conferidas (incluindo AGENTS autoral local ignorado), 58 caminhos pendentes antes do aceite. Consolidacao acrescenta somente registro documental; nao reexecuta suites.

- [Sol e corrosao](l07-sol-corrosao-relatorio.md) / [ADR0021](decisions/0021-l07-sol-corrosao.md).
- [Regeneracao](l07-regeneracao-relatorio.md) / [ADR0022](decisions/0022-l07-regeneracao.md).
- [QA1](l07-qa1-relatorio.md): dados fisicos na sobrevivencia apos decisao vital e projecao neutra do ataque pendente.

Aceite delimitado: ordem de outras fronteiras simultaneas, fontes concorrentes, alinhamento temporal, evidencias excepcionais, Expert em salvas/variantes/trajetorias e efeitos neurologicos especializados continuam pendentes, sem habilitacao presumida. Docker/CI remoto nao verificados. L08 exige autorizacao separada. Sem push/deploy.
