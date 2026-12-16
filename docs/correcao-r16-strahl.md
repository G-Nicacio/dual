# Correção da devolutiva R16 — Strahl letal avulso

16/12/2026. Base `30822d5`, branch `codex/fase-07`; implementação da correção `3962b5d`. Autorização: pedido do diretor após QA reproduzir morte sem disparo. A R16 não recebeu aceite e esta correção não autoriza a Fase 08.

## Alteração

O pagamento genérico de Energy não possui disparo, alvo ou efeito. Agora recusa sacrifício acima do HP disponível com `lethal_strahl_requires_joint_resolution` antes de qualquer débito; não marca morte. A regra autoral dispara→morre exige resolução conjunta futura, não um pagamento avulso. Igualdade e congelamento mantêm seus bloqueios anteriores. [ADR0012](decisions/0012-bloqueio-strahl-letal-avulso.md) sucede esse trecho de ADR0011, preservando o documento histórico.

Arquivos executáveis: `Rules/EnergyRules.cs` (guard e remoção da morte isolada), `Web/src/api.ts` (mensagem em português), `Tests/ResourceTests.cs` e `ResourceTransactionTests.cs` (regressões). Sem schema, dependência, catálogo ou executor novo. Pacotes autorais não rastreados preservados.

## Evidência

| Execução | Resultado |
|---|---|
| [Reprodução antes da correção](../.tools/r16-strahl-red.log) | 2 falhas esperadas, exit1: comando de Recursos ainda aceitava pagamento letal sozinho ou após outro pagamento no mesmo lote. |
| [Focados com PostgreSQL](../.tools/r16-strahl-focused.log) | 21 passaram, zero falhas/pulos, exit0. |
| [Verificação padrão](../.tools/r16-strahl-verify-standard.log) | 232 .NET/PostgreSQL +5 Chromium;33 E2E pulados por escopo, exit0 observado. |
| [Aceite integrado](../.tools/r16-strahl-verify-full.log) | 232 .NET/PostgreSQL +38 Chromium, zero falhas/pulos, exit0 observado. Restore/build/lints/migração/seed fictício concluídos. |

O teste transacional monta a ficha por comandos autorizados: HPmax 1.000, HP atual 400, Energy 4.000, controle80%, referência5.000, limite1.500 e custo vital calculado450. Prévia e duas confirmações do comando `CampaignAction.Resources`/`ResourceAction.Pay` recusam. Cada leitura persistida conserva HP400, Energy4.000, vidaAlive e todo o snapshot/revisão/auditoria; não há evento nem recibo para a tentativa. A regressão pura também cobre recusa após um pagamento anterior no mesmo lote, sem persistir efeitos parciais.

O teste aritmético anterior foi corrigido: não letal com HP500 paga450 e terminaHP50; não serve mais para legitimar morte sem disparo. Nenhuma assertiva de disparo foi inventada, pois o executor não existe.

Logs e códigos de saída permanecem em `.tools/r16-strahl-*`; dados sintéticos, sem campanha real. Código congelado em3962b5d durante a validação. Docker/CI remoto não executados. Ao concluir, parar para nova QA; sem Fase08, push ou deploy.

Validação concluída com input executável3962b5d congelado; arquivos.exit preservados. Helper13720 e PostgreSQL18160 conferidos porPID/porta/caminho e encerrados ([log](../.tools/r16-strahl-cleanup.log), exit0), mantendo os dados sintéticos. Nenhuma migração ou alteração executável posterior. Sem mudanças rastreadas pendentes após fechamento; arquivos autorais não rastreados preservados. HEAD de entrega e status exatos em [.tools/r16-strahl-final-state.json](../.tools/r16-strahl-final-state.json). **Parado para nova QA; não há aceite da R16 nem GO da08.**
