# L06-QA.3 - Homologacao final de Trwanie

Aceite integrado DEV em 19/12/2026 (America/Sao_Paulo), base anterior `d833dfa`, branch `codex/l04-b`. A consolidacao e exclusivamente local, autorizada pelo diretor ao executar o script com `-AprovarL06`.

| Verificacao | Resultado |
| --- | --- |
| .NET/PostgreSQL | 904/904 |
| Node | 10/10 |
| Chromium | 64/64 (5,6 min) |
| Total | 978/978, zero falhas/pulos |
| Build .NET | zero warnings e erros |
| C# format, ESLint, TypeScript e build web | aprovados |
| Maior chunk JS | 305,12 kB (limite 500 kB) |

Verificador padrao `scripts/verify.ps1 -RequireDatabase -EndToEnd`, exit 0. Bancos novos descartaveis UTF8, sem dados reais. Log local `.tools/leo-logs/l06-qa2b3-integrado.log`; SHA256 do log: 436EA384B9287AC97BBD9DC762800BCD9237CE7BD0FAD3A88049295FFB8F36F5. A suite foi executada antes deste fechamento documental e nao repetida aqui. 89 caminhos pendentes homologados; este fechamento acrescenta apenas documentacao. Docker e CI remoto nao executados.

Escopo: nucleo A/B/C, P07, ativacao/ciclo D/E, Expert, Mestre, integracao com Hartowanie e as quatro decisoes posteriores (QA2a/QA2b). Fim do encontro liquida imediatamente; Expert nao reage a oportunidades/contra-ataques; membros reconstruidos nao podem ser destruidos enquanto ativos, dano continua diferido; quando nao e possivel pagar as duas manutencoes simultaneas, controlador escolhe uma viavel, com janela privada persistente, revalidacao, custo e liquidacao unicos. Ambas pagas se conjunto viavel; ambas encerradas se nenhuma viavel. Cobertura real de rollback, replay, revogacao, retomada e reconexao nos testes PostgreSQL/Chromium de QA2b.3.

Rastreabilidade: [relatorio D/E e nucleo](l06-trwanie-relatorio.md), [QA2a](l06-qa2a.md), [QA2b.1](l06-qa2b1.md), [QA2b.2](l06-qa2b2.md), [QA2b.3](l06-qa2b3.md), [ADR0019](decisions/0019-l06-trwanie-proveniencia.md), [ADR0020](decisions/0020-l06-trwanie-ciclo-expert-mestre.md).

Limites preservados: outras colisoes simultaneas, novas reducoes cumulativas de maximo e alteracoes de CON/nivel sem contrato, redutores independentes sem adaptador, orgaos/anatomias extraordinarias sem semantica tipada, Doskonalosc, acesso excepcional, Ressurgimento, rateio de overkill e importacao canonica. L07 nao iniciado; requer nova autorizacao. Sem push/deploy.
