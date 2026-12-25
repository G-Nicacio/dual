# Fase 09 — planejamento do Gerador Automático de Fichas

HF, G09-06a, G09-06b e G09-07 concluídos como candidato para revisão. O IP é experimental e parametrizável. G09-08 e lotes seguintes aguardam GO. [Índice técnico e operação vigente](fase09/README.md). Os registros abaixo preservam o histórico.

PEN-04 foi resolvida por adendo autoral. G09-05a e G09-05b e a integração pura estão disponíveis como candidato. G09-06a e fases seguintes aguardam GO. [Índice e limites de cobertura](fase09/README.md). Os registros abaixo preservam o histórico.

HF, G09-03b, G09-04a e G09-04b estão disponíveis como candidato com 175 testes focados aprovados. G09-05a e lotes seguintes aguardam GO. [Índice técnico e operação vigente](fase09/README.md). Os registros abaixo constituem histórico.

Gustavo liberou G09-02a operacionalmente e autorizou a execução de G09-02b, G09-03a e G09-02c. O candidato passou 126 testes focados e aguarda revisão independente. G09-03b e lotes posteriores seguem bloqueados. [Índice técnico e operação vigente](fase09/README.md). Os registros abaixo preservam o histórico.

Gustavo confirmou o aceite operacional de G09-01c e autorizou G09-02a. O núcleo puro de identidade e sua adaptação ao condicionamento passaram 95 testes focados e aguardam revisão. G09-02b e os lotes seguintes seguem bloqueados. [Handoff e evidências](fase09/execucao/G09-02a-handoff.md). Os aceites abaixo constituem histórico.

Gustavo confirmou o aceite operacional do G09-01b-HF1 e autorizou G09-01c. O candidato de condicionamento conjunto e composição exata passou 71 testes focados e aguarda revisão independente. G09-02a e lotes seguintes seguem bloqueados. Os aceites anteriores abaixo constituem histórico. [Handoff e evidências](fase09/execucao/G09-01c-handoff.md).

G09-01a foi aceito para integração após revisão de Leo e QA de Dot. O candidato G09-01b-HF1 está integrado na árvore de trabalho com 48 testes focados aprovados e aguarda aceite independente. O GO abrangeu a fronteira lognormal e a integração controlada. G09-01c e os lotes seguintes seguem bloqueados. A autorização inicial abaixo fica preservada como histórico. [Handoff e evidências](fase09/execucao/G09-01b-handoff.md).

Gustavo e Leo aprovaram o planejamento consolidado em 18 blocos e 233 decisões. O GO de Gustavo abrange a integração documental G09-00 e, na parte funcional, somente G09-01a. Os demais lotes continuam bloqueados e as pendências autorais e de homologação seguem abertas.

- [Decisões autorais](fase09/01-decisoes.md) e [matriz de rastreabilidade](fase09/06-matriz-decisoes.md)
- [Contratos](fase09/02-contratos.md) e [entregas e QA vigentes](fase09/03-entregas-e-qa.md)
- [Operação e retomada](fase09/04-operacao-e-retomada.md), [recorte G09-01a](fase09/05-prompt-codex-G09-01a.md) e [handoff](fase09/execucao/G09-01a-handoff.md)

O registro original a seguir preserva o contexto da preparação da fase. A matriz consolidada rege os lotes e o GO acima rege a execução.

**Somente planejamento. Implementação aguardando GO do diretor.** Este documento foi preparado após consolidar e publicar a Fase08 na main e gerar o checkpoint principal3d061fb. Não implementa gerador, bot, template executável ou fichas particulares; não habilita talentos/Vox reais. [Encerramento da08](fase-08-encerramento.md).

## Fontes e precedência

Requisitos recuperados do planejamento original local Dualidade_Codex/fases/09_gerador_fichas.md, dependências02–04 e08. O original é preservado localmente e não foi acrescentado ao Git ou checkpoint. As decisões posteriores das normas, reconciliação R16, lotes L00–L11 e ADR0030/0031 prevalecem. A futura10 depende de05–09; referência comportamental em template não implementa seu controlador.

As seções seguintes distinguem requisitos recuperados, propostas técnicas ainda não implementadas e decisões pendentes. Preferências de distribuição e algoritmos sugeridos no original não são balanceamento aprovado nem defaults novos. Progressão por marco do mestre e classe histórica seguem o contrato vigente; não reativar XP geral ou conceder evolução racial para completar uma ficha.

## Requisitos recuperados

| Dimensão | Contrato recuperado e limite vigente |
|---|---|
| Objetivo | Gerar NPCs válidos, variados e coerentes com uma função, sem procurar combo dominante ou criar cânone excepcional. Não usar LLM nem simulação em massa para o NPC comum. |
| Receitas | Arquétipo descreve prioridades de atributos, perícias, talentos, equipamento e capacidades. Template descreve raça/natureza/classe, nível/faixa, potencial/estoque, restrições/allowlists, quantidade, variância, aparência/nome e versão. Os nomes BuildArchetype/GenerationTemplate são propostas de contrato do original, sem schema implementado. |
| Lotes | GenerationBatch registra seed, versões do algoritmo/regras/catálogo/template, entradas, resultados e avisos. Cada ficha é instância independente. Editar template não migra NPC já persistido. |
| Validade | Mínimos, caps, orçamento inteiro exato, pré-requisitos, INT mínima, acesso racial, pontos, mãos/armas/maestrias, limite e custo das capacidades centrais. Contradição ou ausência de solução produz diagnóstico; não completar valores desconhecidos. |
| Seleção | Escolher atributos, perícias, maestrias, equipamento, talentos e capacidades respeitando dependências conjuntas. Reaproveitar o validador normal de ficha, sem override implícito do mestre. Avisar capacidades situacionais inviáveis no contexto. |
| Exclusões | Não sortear Relíquia consciente, Vox0, técnica única, primeiro Eco, Ascensão avançada ou valores canônicos excepcionais. Sem Vox de demônio puro, técnica selada liberada ou Relíquia aleatória. Nenhuma exceção congênita sem autorização pertinente. |
| Fluxo | Mestre cria/duplica receita e revisa prévia por indivíduo; pode editar/regenerar partes, aprovar e persistir lote atomicamente. Salvar sem inserir em combate; eventual colocação no mapa exige região válida e ausência de colisão. |
| Separação | Build e comportamento são independentes. Preset de IA é somente referência futura, sem bônus mecânico, poderes implícitos ou execução de bot na09. |
| Aceite original | Mesma seed+entradas+versões reproduz conteúdo; IDs de instância podem diferir. Lote de50 NPCs respeita orçamento, requisitos e acesso. Template inválido explica erro; revisão de receita não muda antigos. Diversidade/coerência verificadas por fixtures, sem meta de percentual de vitórias. |

## Infraestrutura reaproveitável

[SheetRules](../src/Dualidade.Rules/SheetRules.cs) fornece criação, orçamento e validação de ficha. [SheetCatalog](../src/Dualidade.Rules/SheetCatalog.cs), TalentRequirementRules e os contratos de atributos/maestrias/talentos conservam requisitos e revisão exata. Progressão, classe histórica, identidade racial, AscensionBudgetRules, elegibilidade e conhecimento devem ser consultados pelos contratos existentes, não reconstruídos pelo gerador.

Health/Resources/Energy, agenda, relógio e inventário permanecem fontes autoritativas. Não criar segunda reserva, custo paralelo ou saldo preenchido por suposição. Equipamento e manifestações mantêm revisões, vínculo, consentimento, integridade e proveniência. Preview/Command/expectedRevision, CampaignStore/transações/recibos/outbox, AccessPolicy e projeções existentes fornecem a base para autorização, concorrência e sigilo. A colocação opcional usa a geometria e ocupação da arena.

Esta é uma identificação de pontos de integração, não promessa de que toda operação atual já aceite geração em lote. Compatibilidade real será inspecionada no lote autorizado. Não editar produção nesta preparação.

## Oito gates e dependências da08

Cada definição candidata exige avaliação independente de RecoveredSource, AuthorRule, PlaytestBaseline, CompleteParameters, TestedExecutor, EligibilityAndKnowledge, AutomaticUse e AutomaticGeneration. Evidência vem de fonte confiável do servidor, fixada à identidade/revisão/campanha/fingerprint e ao contexto quando necessário. Unknown/Blocked impedem a seleção correspondente; o template do cliente não declara aprovação como fato.

Public/Verified, registro documental, autorização operacional do mestre ou sucesso de teste genérico não comprovam todos os gates. AutomaticGeneration é condição adicional a uso automático válido, nunca consequência implícita. Os195 talentos e107 Vox recuperados continuam não habilitados; D01 de seleção autoral permanece pendente. Infraestrutura genérica pode ser desenvolvida com fixtures após GO delimitado; conteúdo real depende da aprovação individual necessária, sem bloquear toda engenharia por uma seleção ainda adiada.

Revisões imutáveis e aquisições fixadas não mudam ao editar receita. Seleção vigente é explícita; histórico não vira menu irrestrito de novas aquisições. V3 não autoriza efeitos de v2 nem migra aquisições antigas. Revisão desaparecida em legado exige recuperação comprovada, sem reconstrução por nome ou hash. Nenhum lote do gerador pode atravessar barreira administrativa para reabrir permissão ou apagar concessão irreversível.

## Ressurgimento e futura10

A geração ordinária e a ficha temporária de ápice são produtos distintos. RacialResurgencePeakPolicy, RacialEligibilityRules, RacialResurgenceRules e CombatResurgenceRules devem ser preservados. Um futuro adaptador precisa gerar/validar o ápice temporário completo, conservar a proveniência e a oportunidade única, e integrar o controlador específico da10. A ficha ordinária não é fallback. A09 isolada não libera Ressurgimento.

Instintivo mantém morte verdadeira; voluntário mantém solicitação deliberada, aprovação explícita GM e avaliação narrativa excepcional. A ativação segue bloqueada até infraestrutura completa de ficha temporária e bot. Depois, perda total de controle, agressividade, restrições de arsenal, integridade, recuperação e despertar CD30 continuam obrigatórios. Permanecem sem resposta:HP/Energy integrais no voluntário; equivalência divina; ação/janela exatas. [ADR0031](decisions/0031-ressurgimento-voluntario-preparacao.md).

Bots da10 usarão o mesmo motor, comandos e conhecimento permitido ao controlador, sem acesso a segredos ou resultados futuros. O gerador poderá fixar uma referência versionada de preset; não executará decisões táticas, antecipará rolagens ou concederá capacidade por comportamento. Pausa, retomada e controle humano seguem os contratos existentes.

## Propostas técnicas para análise após GO

Uma função pura de geração, com entrada tipada validada, revisões fixadas e RNG de geração separado do combate, produziria prévia e diagnósticos sem persistência. O servidor autenticado confirmaria o lote revalidando permissões, versões, contexto e orçamento, com idempotência e estado/recibos/outbox atômicos. A alteração de catálogo entre prévia e confirmação exige revalidação, sem redefinir silenciosamente resultados.

Distribuição inteira determinística de restos, seleção com backtracking/repair limitado e amostragem entre soluções legais são alternativas recuperadas/propostas, não decisões algorítmicas finais. Limites de tentativas, quantidade e custo computacional precisam ser definidos no contrato do lote técnico, sem inventar números de balanceamento. Falha de busca deve ter diagnóstico limitado ao conhecimento autorizado, sem expor conteúdo reservado.

Reprodução exige seed+entradas canônicas+versões de algoritmo/regras/catálogos/template e decisões/contexto de elegibilidade relevantes. A validação compara conteúdo, sem exigir os mesmos UUIDs. Registrar escolhas e avisos para auditoria/laboratório futuro; não tocar RNG ou relógio de combate durante prévia. Regenerar apenas parte mantém origem e isolamento das demais instâncias.

## Lotes incrementais da proposta original (registro histórico)

| Lote proposto | Recorte e evidência de aceite |
|---|---|
| G09-00 | Refinar contratos, validação de parâmetros, fonte/versionamento e diagnóstico com fixtures; separar dados desconhecidos de escolhas geráveis. Sem conteúdo real. |
| G09-01 | Núcleo puro determinístico de atributos/nível/orçamento, mínimos/caps/arredondamento; mesma entrada reproduz conteúdo e contradição falha sem mutação. |
| G09-02 | Dependências entre perícias, maestrias, talentos, recursos/equipamento e capacidades permitidas; gates/contexto, revisão fixada e exclusões normativas. |
| G09-03 | Prévia e confirmação transacional de lotes por mestre, concorrência, retry, rollback, reconexão e sigilo. Sem assumir API em lote já existente. |
| G09-04 | Interface em português, edição/regeneração parcial, resumo de avisos, confirmação e colocação opcional válida na arena. Sem bot. |
| G09-QA | Homologação integrada com fixtures, inclusive lote de50 do aceite original, invalidez, reprodução, diversidade e revisão de receita sem migração; parar para aceite. |
| Dependência futura de ápice | Planejamento separado da ficha temporária e contrato do controlador, após decisões e infraestrutura pertinentes; não habilitar transformação incompleta em lote ordinário. |

## Decisões e perguntas que permanecem abertas

GO do diretor deve delimitar o primeiro lote e seus critérios técnicos. Para iniciar conteúdo real, o diretor precisa selecionar baselines/entradas (D01), parâmetros e allowlists efetivamente autorizados; não é necessário inventar aprovação universal dos302 registros para testar engenharia genérica. Prioridades e arquétipos do primeiro recorte real exigem escolha autoral apenas quando afetarem conteúdo ou balanceamento.

Nenhuma pergunta antiga já decidida sobre progressão, Energy, Hartowanie/Trwanie, regeneração ou arsenais é reaberta. Reworks de Cronos/Thalya/Myrka/Sofia, particularidades de Maelgrave e colisões sem contrato permanecem excluídos da geração até decisão aplicável. As três perguntas de Ressurgimento acima só bloqueiam seu adaptador específico, sem resposta por analogia.

Ponto de parada:**FASE08 ENCERRADA, CONSOLIDADA E INTEGRADA À MAIN — FASE09 AGUARDANDO GO DE IMPLEMENTAÇÃO DO DIRETOR**.
