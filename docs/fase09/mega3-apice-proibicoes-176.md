# D09-176: o ápice não abre Imposição nem Liberação

Decisão: "Arsenal permitido conforme ADR0014 e regras legítimas; Imposição e Liberação proibidas; técnicas seladas não são liberadas por suposição."

Este recorte acrescenta testes e documentação. Nenhuma regra, tela, API ou dado muda. A ativação do Ressurgimento continua bloqueada até a F10.

## Onde a proibição já existia

| Situação | Quem recusa | Código de erro |
|---|---|---|
| Abrir Imposição com a Máscara ou Auréola inteira, ou aguardando despertar | `ImpositionRules`, na prévia e na execução | `combat_action_impossible` |
| Abrir Liberação de Relíquia nos mesmos dois estados | `RelicReleaseRules` | `combat_action_impossible` |
| Registrar Imposição pelo caminho genérico | `AssetEngine` | `imposition_executor_required` |
| Registrar Liberação, ou ligar a marca dela à mão, durante o encontro | `AssetEngine` | `release_executor_required` |
| Usar capacidade selada | `CapabilitySealRules`, chamado pelo `AssetEngine` | `capability_sealed` |
| Preparar o ápice com Imposição aberta | `ResurgencePeakGeneration` | `resurgence_peak_effect_resolution_required` |

As duas recusas do caminho genérico valem para qualquer personagem. Aqui elas importam porque impedem contornar a proibição.

## O que os testes provam

- `TechniqueOriginTests.ResurgenceNeverOpensImposition` e `ResurgenceNeverOpensRelicRelease`: natureza demoníaca e divina, forma inteira e quebrada. A mesma mesa, com a mesma identidade e sem Ressurgimento, abre as duas normalmente. A recusa não gasta Energy, ação, tentativa nem sorteio.
- `TechniqueOriginTests.ResurgenceDoesNotFreeASealedTechnique`: a técnica inata conhecida funciona durante o Ressurgimento; com selo ativo, é recusada, e o selo continua lá.
- `ResurgencePeakGenerationTests.PeakPreviewNeverUnlocksImpositionOrReleaseNorErasesNeurologicalHistory`: Imposição aberta impede a prévia. Tentativas, lesão e intervalo de uma Imposição encerrada seguem no registro original, e o arsenal continua marcado como pendente.

## O que fica para a F10

- A prévia recebe só a ficha, sem os vínculos da mesa. Ela não enxerga uma Liberação aberta antes do Ressurgimento. Quem ativar precisará conferir isso e resolver o encerramento.
- A lista do arsenal permitido e o seu executor não existem. Capacidades divinas, só as aprendidas, seguem o ADR 0014 e não são testadas aqui.
- As mesas dos testes montam o estado de Ressurgimento diretamente, porque a concessão real está bloqueada.

A situação na matriz continua **Núcleo**.
