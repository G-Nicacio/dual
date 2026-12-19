# L08-A1 — integridade do vínculo e Liberação

Base real `ae5ee16fd7c03077a2dce84ff855228a46753ddda48391a61c35f7c9d7d16e61`, branch `codex/l04-b`, L07 homologado 1056 testes. GO L08 recebido. Primeiro recorte não altera fórmulas ou catálogo.

## Contrato e defeito localizado

R013/D09: consentimento de nova Liberação é obrigatório; retirada unilateral conserva Liberação ativa, diferentemente de destruição ou fim do vínculo. O comando `SetRelease` aceitava abrir uma Liberação em vínculo cujo objeto tinha integridade base zero. `Synchronize` já encerrava instâncias dependentes mas deixava o flag Release ativo. A correção usa a mesma integridade base positiva da elegibilidade existente; não cria uma política de overlays ou reparo de Relíquias. Vínculo e consentimento históricos permanecem, mas o flag ativo termina quando sua fonte deixa de existir ou é destruída. Instâncias explicitamente independentes continuam seguindo a regra anterior. Não migra aprendizado para novo vínculo, nem concede/retira maestria.

## QA

Quatro casos novos em RelicConsentReconciliationTests: recusa atômica de abertura em fonte destruída, encerramento de flag e efeito dependente, preservação de efeito independente, novo vínculo com consentimento sem herdar Liberação ou aprendizado. Revisão estática e aplicação/reversão Git em cópia isolada; testes .NET e formato pendentes no DEV. Sem alteração de esquema, interface ou dependência. Node de inventário continua no roteiro de verificação.

## Limites

Este é o fechamento do registro manual existente, não executor de abertura pago ou automático. Prova factual de uso legado segue D09; não inferir consentimento. Pacto Thalya/Cronos, custos, ação, manutenção, expansão, neurologia, integridade por overlays e outras colisões ainda não implementados por este pacote. Não iniciar L09, não fazer stage/commit/push/deploy. Aguardar aceite.
