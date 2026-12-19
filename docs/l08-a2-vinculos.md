# L08-A2 — exclusividade de vínculo

19/12/2026. Base real `ae5ee16`, branch `codex/l04-b`; A1 e D0-R2 locais testados, 42 .NET focados e 10 Node verdes na última passagem, maior chunk 307,41 kB. Não somar recortes à homologação L07 de 1056.

Decisões do diretor: Imposição bem-sucedida consome movimento; tentativa pode ocorrer durante o próprio turno sem exigir principal/bônus intactos; falha perde o restante, não desfaz ações anteriores. Maelgrave tem Liberação selada, que desbloqueia Escrever; Apagar convencional permanece acessível. Não implementar capacidade canônica individual neste pacote.

## Escopo

C60368 e regra de vínculo convencional recuperada: relação exclusiva nos dois sentidos. `BindRelic` rejeita novo vínculo se Relíquia ou portador já possuem vínculo não encerrado. O mesmo erro `relic_bond_conflict` é preservado, antes de mutação. Dois pares distintos continuam válidos. Fim explícito permite nova ligação sem herdar estado de Liberação. Conservadoramente, vínculo de Relíquia registrada com integridade zero ainda conta até seu encerramento explícito: A1 não encerra o vínculo histórico automaticamente. Não introduzir dissolução automática, marca de rejeição, seleção ou limpeza de vínculos legados conflitantes. Não alterar o acesso legado por inferência; correção explícita ainda disponível. Não inventar exceção configurável, migração ou regra de destruição verdadeira.

## Verificação

Quatro fatos puros preparados: recusa bilateral atômica, dois pares independentes com titularidade preservada, encerramento explícito após integridade zero e legado corrigível sem seleção automática. Roteiro DEV: formato global, build, 46 .NET focados esperados (42 anteriores +4), 10 Node. Não há dependência de PostgreSQL neste recorte. Testes integrados e concorrência multiplayer específica ainda pendentes. Não corrigir autorização de uso durante Liberação ativa nem origem de manifestações neste recorte; próximos gates de L08. Não fazer stage/commit/push/deploy no repositório do diretor.
