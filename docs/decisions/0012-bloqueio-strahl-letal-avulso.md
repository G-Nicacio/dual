# ADR0012 — bloquear pagamento letal avulso de Strahl

16/12/2026. Fonte: devolutiva de QA e pedido expresso do diretor após a entrega R16 (`30822d5`). Sucede somente o trecho do ADR0011 que permitia morte direta pelo pagamento genérico. A regra autoral continua: disparar primeiro, resolver morte depois.

## Problema

`EnergyRules.Pay` descontava 4.000 Energy e sacrifício de 450 HP de uma ficha com 400 HP, marcando morte sem disparo, alvo ou efeito. O comando genérico de Recursos não executa Strahl e não pode garantir essa ordem. O teste anterior que aceitava essa morte isolada estava errado.

## Decisão

Recusar custo vital acima do HP atual com `lethal_strahl_requires_joint_resolution`, antes de debitar Energy, alterar HP, ledger, sobrecarga ou estado de vida. O pagamento letal avulso permanece indisponível até existir resolução conjunta autorizada de disparo e morte. Não acrescentar flag de bypass ou executor da Fase 08.

Igualdade custo=HP continua no bloqueio localizado já existente; congelamento continua impedindo Strahl. Pagamento não letal mantém a fundação anterior, sem alegar que houve disparo. Lotes sequenciais recusados não persistem os pagamentos anteriores do mesmo comando.

## Verificação e alcance

Regressões passam pelo `ResourceEngine` e por `CampaignService` com PostgreSQL: prévia, confirmação e repetição recusam o caso 400/4.000; HP, Energy, vida e snapshot completos ficam intactos, sem evento nem recibo. O caso não letal de 500 HP pagando 450 permanece coberto. [Relatório e logs](../correcao-r16-strahl.md).

Sem migração, regra de lore nova, Fase 08, push ou deploy. Aceite da R16 continua sujeito à nova QA.
