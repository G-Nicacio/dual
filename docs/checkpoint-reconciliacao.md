# Checkpoint de reconciliação — concluído, aguardando QA

Pedido autorizado no anexo de 15/12/2026: corrigir classe histórica/acesso/teto, sobrecarga por manifestação, consentimento de Relíquias e contradições documentais de Vox; reconciliar normas/pendências e planejamento. Não implementar Fase 08, importar catálogos ou fazer push/deploy.

Base: branch `codex/fase-07`, HEAD inicial `afa7efe`; plano histórico `3a2bb8a`. Working tree inicial sem alterações rastreadas; pacote `Dualidade_Codex/` preexistente não rastreado, preservado. Cópias das normas/fases anteriores às edições em `.tools/reconciliation-baseline/` (ignorado). Nunca adicionar indiscriminadamente o pacote/referências de lore.

## Blocos

- A: persistir classe histórica e separar acesso/teto; regressões focadas e compatibilidade sem inferir passado desconhecido.
- B: identidade estável por manifestação, sobrecarga individual, dissipação, custo/prévia/Eco, projeções/UI e legado ambíguo.
- C: registrar uso comum por vínculo/portador/Relíquia, preservar consentimento de Liberação e acesso vigente.
- D: normas, matriz, P01–P25, Q08-01–22, D01–D13 e plano L00–L11 com classes A/B/C; Vox somente documentação/contratos existentes.
- Integração: migrar apenas o necessário, verificar segurança/checkpoints/concorrência e executar testes focados; no fim rodar `./scripts/verify.ps1` e `./scripts/verify.ps1 -RequireDatabase -EndToEnd` com ambiente descartável.

Fontes: relatório `docs/revisao-documental-historicos-recuperados.md`, fontes C específicas nele, diretório de continuidade recuperado e normas atuais. A documentação do anexo contém a confirmação autoral explícita das quatro correções. Não repetir auditoria inteira.

## Progresso e próximo passo

Blocos A–D implementados e documentados. Commits `6cdd553`, `9e4c022`, `9924627`, `969c609`; HEAD de código testado969c609. SQL novo não necessário: defaults JSON opcionais, legado ambíguo explicitamente bloqueado e resolução pelo mestre, sem backfill inventado.

O log da rodada final registra202 .NET/PostgreSQL e36 Chromium aprovados, sem falhas/pulos, além de build/lints/migração/seed concluídos. Sessão63979 não estava disponível na retomada para recuperar o código de saída. Verificação padrão exit0; duas rodadas E2E anteriores tiveram35/36, primeiro por espera prematura do teste novo (corrigido e focado passou), depois navegação transitória do diagnóstico (focado passou sem alterar código). Logs em `.tools/reconciliation-*` e tabela detalhada em `docs/reconciliacao-normativa-relatorio.md`.

Na retomada de16/12, o helper e o PID de PostgreSQL registrados já não estavam ativos; nenhuma escuta foi encontrada em54329/5080/5173. Cluster de teste preservado, sem exclusão. Não houve encerramento de processo alheio.

**Próximo passo:** auditoria da Dot e do Leozão sobre o relatório, ADR0010 e plano revisado. Aguardar novo pedido; não iniciar qualquer lote da08. Para localizar o commit de fechamento documental, consultar o HEAD entregue no chat.

Commits em português por bloco, somente arquivos deliberadamente alterados. Relatório consolidado e rastro atualizados. Parado para QA, sem push/deploy.
