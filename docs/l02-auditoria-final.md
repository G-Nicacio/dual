# L02 — Checklist de fechamento do recorte racial

Estado: preparado para verificação integrada após L02.37 aprovado localmente pelo diretor. Não é certificado de execução nem GO L03. Fontes: ADR 0014, planejamento Fase 08, R16 e decisões autorais registradas em L02.37.

| Requisito | Implementação / regressões a verificar | Limite |
|---|---|---|
| Identidade, natureza, estágio e acesso distintos | RacialIdentityRules, RacialAccessRules, RacialIdentityTests, RacialAccessTests | Sem inferência por texto legado; natureza nativa não prova aprendizagem |
| R012: orçamento 3/6/10 e rodadas globais | AscensionBudgetRules, CombatAscensionRules, CombatTurns, RacialAscensionClockTests | Sem buff ou custo racial inventado |
| Inconsciência encerra forma e conserva débito | CombatSession.AddCondition, RacialAscensionClockTests, CombatAwakeningTests | Não inferir de atordoamento ou HP zero |
| Descanso aprovado restaura uso acumulado | ResourceEngine, RacialAscensionBudgetTests | Sem nova elegibilidade de descanso |
| Aceitação e Assimilação | RacialIdentityRules, AcceptanceCapacityRules, RacialAcceptanceTests, RacialAssimilationTests | Até duas escolhas de referência ≤500; não concede definição ou aprendizado |
| X08-13/14: Avatar, aquisição e teto | AvatarAcquisitionRules, SheetRules, RacialEligibilityTests, testes de aquisição | Não aumenta nível, atributos ou reservas diretamente |
| X08-15: sigilo e condição/aspecto separados | SheetDisclosureRules, SheetDisclosureTests, sheets.spec.ts | Controle por ficha; não revoga conhecimento já recebido |
| F08-02: morte verdadeira e Ressurgimento | RacialResurgenceRules, CombatResurgenceRules, RacialResurgencePeakPolicyTests, RacialResurgenceCombatTests | Concessão continua bloqueada sem gerador e bot |
| Despertar CD 15/30 e auxílio | CombatAwakeningTests, RacialResurgenceCombatTests, combat.spec.ts | Sem VON do ajudante, sem empilhamento ou cura, sem relógio fora do combate |
| Estado entre encontros | CombatAwakeningRules.CarryToEncounter, CombatAwakeningTests | Último encontro iniciado/encerrado; CD 30 permanece no registro próprio |
| Projeção, autoridade, repetição e fronteiras | CombatProjection, CampaignService, TableCommands, testes de acesso/combate/tabela | Acesso racial ainda não é autorização de execução |

## Antes do aceite

- Executar `scripts/verify.ps1 -RequireDatabase -EndToEnd` no Windows com bancos descartáveis distintos, incluindo todos os testes anteriores.
- Confirmar build, lint .NET e TypeScript, testes Node, PostgreSQL e Chromium, sem falhas ou pulos. A contagem pós-L02.37 não foi informada; conferir o delta de 15 casos .NET e um cenário Chromium deste pacote, não forçar um total presumido.
- Verificar diff, preservar alterações não rastreadas dos documentos auxiliares, não fazer push/deploy.
- Só considerar encerrada a infraestrutura de L02 depois da aprovação do diretor. L03 exige GO separado.

## Dependências mantidas abertas

- Ressurgimento real: gerador de ápice, bot com proposta/aprovação/recusa, arsenal por capacidade, integridade original versus temporária, integração transacional e testes. Não usar Grant legado como substituto.
- L03/L04/L05/L07/L09: avaliação racial atual deve ser reconsultada por cada executor, junto de conhecimento, aptidão, escolhas da Aceitação, catálogo, custos, agenda e autoridade; `RacialAccessRules.Inspect` não é um gate de automação. Casos não definidos, inclusive natureza desconhecida, Profano e fraquezas durante Ressurgimento, continuam sem conclusão automática.
- Interrupções e encerramento de efeitos ao perder acesso, agendas concorrentes e colisões com Trwanie dependem dos executores correspondentes. Sem capacidades novas.
- Despertar fora de combate não está automatizado. Controle de visibilidade por destinatário individual além da ficha e correções narrativas irreversíveis permanecem fora deste recorte.

## Aceite informado em 17/12/2026

482 .NET/PostgreSQL, 10 Node e 49 de 50 Chromium aprovados no integrado; o único cenário faltante (auxílio ao despertar) foi aprovado isoladamente após hotfix, segundo o diretor. Não equivale à reexecução integral após correção. Diretor deu continuidade ao L03 e confirmou a compatibilidade de Vox na Assimilação divina; ver ADR 0015.
