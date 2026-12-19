# Reconciliação normativa — relatório consolidado

Iniciada em15/12/2026 e encerrada em16/12/2026. Branch `codex/fase-07`; base `afa7efe`; planejamento histórico `3a2bb8a`. Execução autorizada pelo pedido de reconciliação do diretor, abrangendo normas e quatro correções retroativas. **Fase08 não iniciada; catálogos não importados/habilitados; sem push/deploy.**

## Resultado e decisões aplicadas

| Bloco | Correção entregue | Fonte autoral | Evidência de regressão |
|---|---|---|---|
| A — classe/acesso/teto | Classe histórica persistida, desenvolvimento preservado, acesso atual separado e teto circunstancial. Outra fonte válida mantém acesso; recuperação não repõe recursos nem XP. Legado ambíguo exige decisão explícita apenas para progressão geral. | C19565–19570 e C19880–19897; confirmação no pedido atual | `HistoricalClassTests`, A007 atualizado, `SheetTests`, `AssetTests`, `SheetTransactionTests` e novo Chromium de classe |
| B — sobrecarga | Acúmulos/uso na rodada por manifestação; identidade independente de revisão/instância/tela; manutenção sofre conforme política sem gerar; dissipação individual na rodada global. Custos de prévia/combate/Eco e UI usam contexto correto. | C22872–22898; confirmação no pedido atual | `ManifestationOverloadTests`, `ReconciliationTransactionTests`, recursos/combate existentes e novo Chromium de alternância/cancelamento/recarga |
| C — consentimento | Uso comum revelado comprovado no vínculo não pode ser vetado depois. Nova Liberação continua exigindo consentimento; vínculo/acesso/origem/integridade permanecem necessários. | C6731–6737 e C7303–7314; confirmação no pedido atual | Sete testes `RelicConsentReconciliationTests`, `AssetTests`/`AssetTransactionTests` e regressões existentes da mesa/ativos |
| D — Vox | Slots5+2(N−1), truques ocupam slots sem Energy/amp, recitação não acrescenta custo e grau0≠Vox0 reconciliados. Não foi implementado aprendizado/recitação automática. | C34107–34124; confirmação no pedido atual | Revisão documental; RC-D01 é critério futuro de L03, não teste executado de um executor inexistente |

Durante a revisão adversarial também foram fechados dois casos diretamente relacionados a C: destruição da fonte encerra dependente sem `TechniqueId`, e Liberação ativa continua bloqueando revogação mesmo após retirar o flag `Release` ou marcar sobrevivência à perda de acesso. Não se inventou a política autoral de revogação ativa.

Fontes recuperadas e distinção entre decisões/propostas: [revisão documental anterior](revisao-documental-historicos-recuperados.md). Não foi repetida a auditoria integral. Respostas do assistente, laboratórios e o plano colado no histórico não foram tratados como decisões do dono.

## Documentação e rastreabilidade

Reconciliados [contrato](../Dualidade_Codex/00_CONTRATO_E_ROADMAP.md), [normas](../Dualidade_Codex/01_REGRAS_NORMATIVAS.md), [pendências](../Dualidade_Codex/02_DECISOES_PENDENTES.md), [matriz](../Dualidade_Codex/03_MATRIZ_DE_TESTES.md), [catálogo](../Dualidade_Codex/04_CATALOGO_E_IMPORTACAO.md) e especificações02/03/04/05/07/08. A007 foi substituído com fonte; critérios RC-A/B/C/X foram acrescentados, distinguindo resultados esperados de execução. Nenhuma fórmula de balanceamento foi alterada por conveniência.

P01 e P04 agora registram recuperação das fontes. P02 distingue107 descrições recuperadas de tradução/completude executável. **P01–P25 foram atualizadas individualmente** no arquivo de pendências, sem fechar grupos inteiros por resposta parcial. Os oito gates de catálogo separam fonte, regra confirmada, baseline experimental, parâmetros, executor testado, elegibilidade/conhecimento, habilitação automática e habilitação futura de geração.

**Q08-01–Q08-22 estão reconciliadas individualmente** no [plano revisado](planejamento-fase-08.md). Não se pergunta novamente pelos slots, truques, núcleo do sacrifício, núcleo de Trwanie, veto comum/consentimento de Liberação ou Aceitação≤500 aprovada para playtest. Q08-13 não cria uma decisão obrigatória sobre terceiro pagador inexistente.

Os grupos **D01–D13**, em ordem de impacto, têm regra confirmada, pergunta residual, exemplo, alternativas/consequências, lotes afetados e urgência na [pauta remanescente](decisoes-remanescentes-reconciliacao.md). Não existe decisão autoral nova indispensável para concluir A–D; as pendências nomeadas continuam bloqueando somente combinações futuras. P14 não recebeu política de XP represado/redistribuição. Atualização posterior de18/12/2026: P07 foi resolvida pelo diretor quanto à persistência e remoção vinculada da neutralização do máximo, registrada na norma e na ADR0019; apenas novas reduções cumulativas/colisões sem regra permanecem isoladas.

O pacote normativo era preexistente e não rastreado. O commit documental passou a rastrear **somente** os arquivos normativos/fases explicitamente alterados, sem anexos ou referências de lore. A versão local anterior foi preservada em `.tools/reconciliation-baseline/`; substituições e fontes constam nas normas e no [ADR0010](decisions/0010-reconciliacao-recuperada.md). `3a2bb8a` permanece acessível pelo Git; o relatório anterior não foi reescrito.

## Código, interfaces e dados

- Domain/Rules: `Sheets`, `SheetRules`, `Assets`, `AssetEngine`, `Resources`, `EnergyRules`, `ResourceEngine`, `ResourceTime`, `CombatValidation` e recálculo de Eco em `CombatAttackResolution`.
- Application: autorização de campos de reconciliação e fingerprint de custo conhecido. Transação, recibo, auditoria, outbox, checkpoints, permissões e RNG continuam nos caminhos existentes.
- Web: classe/teto/pendência somente na configuração privada do mestre; custo/acúmulo por política conhecida; formulário de reconciliação global legada com prévia/motivo; ajuda sobre consentimento e mensagens de erro. Nenhum dado secreto é escondido apenas por CSS.
- Testes:24 casos .NET novos (23 de regras/contratos/snapshots e1 transacional) e2 Chromium novos, além dos ajustes de expectativas/versionamento nos testes existentes. Baseline anterior:178 .NET/34 Chromium.

Não houve migração SQL nova. Campos opcionais no JSON aceitam registros anteriores sem reescrever schema/eventos/checkpoints; migrações001–008 e checksums foram preservados e aplicados no ambiente descartável. Versões de novos eventos: `sheets-2`, `resources-2`, `assets-3`.

| Legado | Tratamento e limite |
|---|---|
| Classe ausente, acesso positivo verificável | Prova Sobrenatural, preservada ao processar configuração/sincronização. Não concede habilidade nova. |
| Classe ausente, sem prova de acesso histórico | Não inferir Marcial. Teto desconhecido e XP geral bloqueado até configuração explícita com motivo; ações convencionais/maestria continuam possíveis. |
| Acúmulo global antigo não zero ou marca de uso antiga | Evidência preservada; não distribuir/dissipar automaticamente. Pagamento sujeito à sobretaxa aguarda `ResolveOverloads` autorizado. Contextos já registrados não podem ser apagados nessa resolução. |
| Política removida/reintroduzida ou revisada | Vínculo estável `PolicyBindings` impede trocar identidade para resetar acúmulos. Sem relação canônica entre políticas, não inventar uma ligação de ativação/upkeep. |
| Uso comum antigo de Relíquia | Reconhecer somente com instância, vínculo, portador, origem e revelação comprovados. Sem prova, continua exigindo primeiro consentimento; não copiar aprendizado/maestria entre vínculos. |
| Correção para checkpoint antigo | Restaura ficha, contadores, vínculos, aprendizados e instâncias juntos. Pode invalidar aquisição equivocada ou retornar à pendência de um legado; não restaura autorização antiga nem recua RNG consumido. |

## Validação efetivamente executada

**O log final registra202 .NET/PostgreSQL e36 Chromium aprovados, sem falhas/pulos.** Após a retomada do app, a sessão63979 não estava disponível para recuperar seu código de saída; não se atribui um código observado a essa sessão. O log contém o fim da suíte, sem exceção do script. A verificação padrão teve exit0 recuperado normalmente.

| Comando / verificação | Resultado registrado |
|---|---|
| Reprodução controlada de classe com comportamento anterior |2 falhas esperadas; fonte corrigida restaurada; `.tools/reconciliation-class-red.log` |
| Reprodução controlada de contador global/veto comum anterior |2 falhas esperadas: B cobrado125 em vez de100 e veto indevido; fonte corrigida restaurada; `.tools/reconciliation-overload-consent-red.log` |
| Focados novos |23 casos de regras passaram; integração inicialmente bloqueada por conexão local, depois1/1 passou com PostgreSQL acessível; `.tools/reconciliation-focused.log` e `.tools/reconciliation-transaction.log` |
| `./scripts/verify.ps1` com PostgreSQL configurado |Exit0:202 .NET/PostgreSQL, zero falhas/pulos; build e lints passaram;5 Chromium locais passaram,31 E2E pulados por não solicitar `-EndToEnd` |
| Primeiro aceite completo |202 .NET passaram;35 Chromium passaram e1 falhou por recarga prematura no teste novo. Log preservado em `.tools/reconciliation-verify-full-failed-ui.log` |
| Chromium focado após correção da espera |1/1 passou; `.tools/reconciliation-browser-focused.log` |
| Rodada integrada seguinte |202 .NET e35 Chromium passaram;1 navegação de diagnóstico falhou com `ERR_CONNECTION_FAILED`. Fonte/assertivas preservadas; o teste passou isoladamente1/1. Logs `.tools/reconciliation-verify-full-transient.log` e `.tools/reconciliation-browser-network-check.log` |
| `./scripts/verify.ps1 -RequireDatabase -EndToEnd` final |202 .NET/PostgreSQL e36 Chromium aprovados; build sem erros/warnings, lints, migração/seed e frontend concluídos. Zero falhas/pulos; log `.tools/reconciliation-verify-full.log`. Código de saída da sessão não recuperável após retomada |

Ambiente: .NET10.0.405, Node24.21.0, PostgreSQL18.7 UTF-8, Chromium/Playwright locais. Foram usados apenas bancos sintéticos `dualidade_reconciliation_test` e `dualidade_reconciliation_e2e_verified` no cluster descartável da tarefa. A primeira preparação E2E foi interrompida antes do navegador para alinhar a credencial fictícia aos helpers; usou-se outro banco vazio, sem alterar dados existentes. O launcher inicial isolado não aceitava conexões de outros processos; foi substituído por helper oculto compartilhado. Não houve rejeição de aprovação automática; elevação foi usada para pipes locais do MSBuild, conexão/processos e Git.

Docker e CI remoto não executados; produção não acessada. Warnings `NO_COLOR/FORCE_COLOR` dos subprocessos não são falhas de teste. Nenhum requisito indisponível foi contado como aprovado.

Na retomada de16/12, o helper temporário e o PID de PostgreSQL registrados já não estavam ativos; nenhuma escuta nas portas54329/5080/5173 foi encontrada. Não foi encerrado processo alheio nem apagado o cluster descartável preservado para auditoria.

## Planejamento futuro, riscos e auditoria

L00–L11 foram mantidos no plano revisado, com dependências, infraestrutura reconciliada, regras confirmadas, lacunas, decisões, critérios, regressões, autonomia e checkpoint. A matriz adicional distingue:

- **A, após futuro GO:** inventário/gates/dry-run, contratos definidos, casos isolados com números confirmados, verificações de acesso já especificadas e operações manuais auditáveis. Ex.: aritmética isolada de Strahl/Hartowanie ou caso de Trwanie cujo teto retorna.
- **B, parcialmente autônomo após futuro GO:** infraestrutura e fixtures independentes de agendas/composição/conteúdo ainda pendentes. Não habilitam capacidade real nem substituem L02; ficam separados de dados autorais.
- **C, bloqueado no trecho afetado:** reconciliação permanente de Trwanie, combinações de sacrifício/congelamento, agendas solares/corrosão indefinidas, revogação ativa, lesão durante abertura de Expansão, amplificações sem composição e conceito sem efeito computável. Esses bloqueios não impedem todos os demais lotes.

Tipos elementais, tipo/natureza/origem divina, predicados não-ID, executores de talentos, gatilhos, cadeias de custo, fila diferida e ciclo sobrenatural completo foram documentados como lacunas futuras. Somente classe, contexto de custo e prova de uso receberam extensões indispensáveis às correções atuais; nenhum módulo por personagem foi criado.

Pontos para Dot/Leozão: reconstrução de legados somente com prova; teto após perder uma entre várias fontes; contexto compartilhado sem inventar relação canônica; manutenção sofre/gera/dissipa; custo e refund Eco; prova de uso por vínculo/revisão; guard de Liberação ativa; restauração de checkpoint; segredo por visão; separação de critério RC-D01 futuro do que foi executado.

Riscos residuais: P14/P07 e demais decisões da pauta; ausência de prova em campanhas antigas exige trabalho explícito do mestre. Escritas conceituais de integridade de Relíquia permanecem P16: não foi definida equivalência entre vida da alma, base e overlay nem ressuscitação por escrita; não habilitar esse caso automaticamente. Caminhos convencionais de integridade, escudo, mitigação, cura, geometria, reação e segurança foram preservados nas regressões acumulativas.

## Commits e parada

| Commit | Entrega |
|---|---|
| `6cdd553` | Normas recuperadas, pendências e planejamento |
| `9e4c022` | Classe histórica e consentimento por vínculo |
| `9924627` | Sobrecarga contextual, legado e integração |
| `969c609` | Espera de confirmação no teste Chromium de reconexão |

HEAD de implementação testado: `969c609`; o commit de fechamento acrescenta apenas este relatório, ADR, progresso e checkpoint. O hash de entrega documental consta na entrega no chat. Para reproduzir, iniciar PostgreSQL descartável, configurar as duas conexões e credencial de seed sintética compatível com `tests/helpers.ts`, e usar os comandos de verificação acima; não apontar a uma campanha real.

**Concluído e parado para auditoria da Dot e do Leozão. Não iniciar a Fase08 ou outra fase. Sem push/deploy.**
