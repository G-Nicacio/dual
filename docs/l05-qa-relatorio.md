# L05-QA - Hartowanie

D2b aprovado no QA focado pelo diretor. Suite integrada executada no DEV com scripts/verify.ps1 -RequireDatabase -EndToEnd, exit 0, sem falhas ou skips reportados.

- .NET/PostgreSQL: 847; Node: 10; Chromium: 61; total: 918.
- Build .NET, verificacao de formato C#, lint TypeScript, build frontend e orcamento de bundle aprovados pela suite.
- PostgreSQL descartavel local: dois bancos distintos com identidade e UTF8 verificados antes da suite.
- Baseline anterior ao D2b: d5114547d4e97bbd1c1008d6e85d07c142de4ae02376b1ff4ee2e10ca1f56962. Log local: .tools/leo-logs/l05-qa-integrado.log.

Escopo: ativacao, mitigacao, manutencao e encerramento gratuito apenas no proprio turno, com guardas convencionais, persistencia e autorizacao. Nao altera regras de RPG.

Pendencias: Doskonalosc, acesso excepcional, interacoes com Trwanie e atribuicao de dano prevenido por fonte; do L04, desenho grafico do cilindro e classificacao definitiva da cura do Lebensraub. L06 aguarda avaliacao/aceite do diretor. Sem push/deploy.
