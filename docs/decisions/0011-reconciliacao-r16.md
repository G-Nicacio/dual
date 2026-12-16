# ADR0011 — marcos, controle discreto e contratos R16

16/12/2026. Autorização: diretor enviou `04_PROMPT_CODEX.md` do pacote R16. D01–D13 prevalecem nos assuntos explicitamente alterados. Auditoria independente ainda pendente. Sucede partes de ADR0010; aquele documento e relatórios anteriores permanecem imutáveis.

## Decisões

- `SheetAction.AdvanceLevel` acrescentada ao final do enum, valor13. Mestre, motivo, +1 e teto natural por classe/Eco/Avatar; sem refill. Mesmos recibos, revisão, transação/outbox e prévia. `LevelExperience !=0` recusado em qualquer comando de ficha/combate. `SheetState.Experience` e `SheetHistoryEntry.GrantedExperience` continuam história inativa; projeção ativa não tem XP geral e mestre recebe `HistoricalExperience`. Removidos requisito de XP e avanço automático genérico, inclusive após restore/configuração. Maestria manual integral e compra com reset preservadas; fórmula composta não implementada sem composição aprovada.
- `ResourceState.ControlLevel` opcional é categoria permanente0–4. Percentual legado permanece evidência; somente50/80/95/100 exatos são interpretáveis. Intermediário não é arredondado e custo afetado bloqueia, mantendo leitura/ledger/jogo convencional. ConfiguraçãoGM resolve categoria sem apagar percentual antigo. Categoria0 sem divisor nem ganho automático. PrimeiroEco avança uma categoria antes de registrar aquisição; posteriores não. Golpe100%, Estado95% sem reduzir100% legítimo. Dosk somente contrato futuro.
- Sobrecarga individual/identidade estável e correções anteriores preservadas. Não copiar contador global nem reiniciar por revisão/instância.
- Retirada de consentimento preserva Liberação ativa; nova ativação segue exigindo consentimento. Fim de vínculo, destruição, expiração e independência separados. Maestria própria persistente não é copiada entre portadores/técnicas, e novo vínculo não herda prova/consentimento.
- Periódicos convencionais não danificam moribundo; duração corre sem backlog. Na fundação de pagamentoStrahl já existente, congelamento impede pagamento mesmo sem sacrifício e custo vital acimaHP causa morte direta. Igualdade exata é bloqueio localizado porque é proposta, não decisão; exceção importante e ordem disparo/óbito aguardam adaptador futuro. Não criar exposição solar, Expansão, Trwanie, regeneração ou classificação comum/importante nesta rodada.

## Compatibilidade e persistência

Sem mudança SQL: estado éJSON e novo campo opcional, coberto por round-trip/snapshots. Migrações001–008/checksums, eventos e checkpoints não reescritos. Não há conversão deXP. `ExperienceToReach` permanece helper legado para evidência histórica em testes, sem caminho ativo.

Clientes antigos comXP geral recebem `general_experience_retired`, inclusive campo escondido em outra açãoGM. Remoção deXP da projeção exige frontend coordenado, entregue junto. Novos comandos de ficha/recursos usam `sheets-3-milestones` e `resources-3-control`; antigos conservam versão. Rollback para binário antigo reativariaXP/ignoraria categoria: requer correção adiante/compatibilidade em fronteira auditada, preservando dados, nunca reset destrutivo.

Categoria explícita prevalece sobre percentual legado preservado. Configuração auditada resolve um registro, sem criar política excepcional universal. Fórmula de aprendizagem/tabelas conflitantes/poderes ausentes permanecem bloqueios localizados.

## Evidência e parada

[Matriz D](../reconciliacao-r16.md), [pauta](../decisoes-remanescentes-reconciliacao.md) e [relatório](../relatorio-reconciliacao-r16.md) registram fontes/execução. Nenhum lote08, inclusiveL00/L01, importação geral, Analytics, bot ou simulador autorizado. Sem push/deploy. Parar para auditoria Dot/Leozão e aceite Gustavo.

Percentual legado0 não comprova categoria especial0: fica sem categoria até decisão explícita, sem promoção automática. Categoria especial só pelo campo categórico confirmado.
