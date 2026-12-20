> Relatório histórico do candidato recebido. A auditoria, as quatro decisões complementares e a homologação corrente estão no [relatório L09-QA-HF1](l09-qa-hf1-relatorio.md). O snapshot anterior deste relatório permanece preservado.

# L09-QA FINAL — relatório independente do candidato

## Estado e integridade de entrada

Operação autorizada pelo diretor Gustavo em **20/12/2026**, sem stage, commit, push, deploy ou implementação L10/L11. Fase 08 não está integralmente concluída. L09 não foi aceito pelo diretor.

Branch conferida: `codex/l04-b`. HEAD: `9dc64773c09b9043cd16df4c27664bb265cb6bc639a006a5e271d282cfb61c8c`. Índice inicial vazio. Os **76 caminhos (51 modificados, 25 novos)** conferiram com o manifesto recebido, sem divergência de caminho ou SHA256. Logs anteriores inspecionados: 1101 .NET/PostgreSQL + 10 Node + 73 Chromium = 1184, exit 0; esse resultado pertence ao candidato recebido.

Recepção preservada independentemente em `.tools/l09-qa-received-20261220-073832/`, incluindo manifesto, arquivos novos, cópias, patch binário e evidências. `.tools/l09-final/` não foi sobrescrito. O SHA256 do ZIP consolidado L08 foi conferido no arquivo real e corresponde a877449ed87903f15e6256fc5c91d92a7ce34a3be34db8051daa78af4a294b44b. O snapshot final desta operação é `.tools/l09-qa-final/`.

## Sete decisões aprovadas e implementação

Estas sete famílias de decisões do diretor em **20/12/2026** prevalecem sobre perguntas/propostas incompatíveis nos registros históricos:

1. **Cisza:** dois turnos normais próprios completos posteriores; Expert/Mestre três. Turno de ativação e extras não debitam. O contador é persistido; encerramento no evento autoritativo de fim normal, sem conversão para segundos. Fim do encontro encerra Cisza; morte/acesso/selamento usam reconciliação. Mestre mantém uma rerrolagem, melhor resultado e opção de conservar o original após perda de acesso. Instâncias antigas com segundos mantêm seu registro legado; novas ativações usam somente turnos.
2. **Klatka:** cubo fechado de 6×6×6 m internos. Seis painéis e raiz compartilham integridade. A espessura de colisão é técnica, externa ao volume útil, com fonte na revisão; não é espessura física canônica. Terceiros inteiramente na região abrem testes persistentes de Reflexos contra 11+MOD(VON)+rank. O servidor calcula participantes e valida fuga contínua até a borda externa imediata, sem teleporte ou consumo de reação; ocupação, apoio e obstáculos são revalidados. Corpo atravessado por painel permanece delimitado. Primeira manutenção no fim da próxima rodada global completa, usando a origem temporal efetiva do encontro (7,5s→27,5s), sem arredondar para múltiplos absolutos de10; client não escolhe a cadência. Pagamento integral, sol prioritário e colisões de manutenção preservados.
3. **Bastion:** Fortaleza Mestre usa principal, referência1600, capacidade convencional dobrada, vínculo ao protegido e duração até esgotamento/encerramento legítimo. Acompanhamento deriva da identidade, sem posição independente. Não empilha com outro escudo persistente no mesmo protegido. Absorção passa a preceder traços e mitigações pessoais, após multiplicador ofensivo. Excedente segue uma única mitigação comum. O exemplo 1000−400−100, depois40%, resulta300; redução fixa tipada permite representar exatamente a armadura100. Parcelas heterogêneas/disputa de escudos sem regra são isoladas, sem ordem arbitrária.
4. **Rozbicie mundano:** Mestre usa arbitragem individual reservada do mestre na entidade dinâmica da arena: ID, referência, CD, integridade máxima, fonte e motivo. Exige contato/acesso/pagamento/prévia/confirmação. Uma tentativa consome a autorização; sucesso destrói, falha retira25% da máxima. O cliente controlador seleciona somente o alvo conhecido, sem poder fornecer seus parâmetros. Não automatiza desabamento ou morte de ocupantes. Armas mundanas reais podem ser vinculadas por itemId à representação física aprovada. O servidor fixa o fingerprint do item e a posição do portador; mudança de item, overlays ou posição exige nova arbitragem. A liquidação usa WearItem existente e integridade vigente, incluindo overlays, sem restaurar item destruído. Materializações energéticas não são aceitas como mundanas.
5. **Doskonałość:** Kotwica reduz pela metade o residual (20m→6m→3m). Hartowanie recebe+10 pontos percentuais, ignorando o valor absoluto legado para impedir duplicação; limiar Mestre estrito5% intacto. Expert/Mestre pode escolher bônus ou movimento; uma única modalidade por tentativa, paga antes do benefício. Voo continua gratuito e+50% aéreo racial; custo zero continua zero. Parâmetros de técnicas têm ID/tipo/base/fonte na revisão imutável, intensidade50+10rank%, seleção exclusiva inata/Relíquia e recusa de Vox. A infraestrutura calcula somente o parâmetro explicitamente aprovado; não executa novos poderes conceituais.
6. **Quedas:** floor(max(0,h−3)×HPmax/100), com decimal até a fronteira inteira comum de dano. Apoio e altura vêm da cena autoritativa. O fim da ação causal precede a queda; a aplicação também reconcilia causas de ficha, recursos e geometria na mesma transação. Posição no apoio impede segunda liquidação após reconexão. Usa impacto comum, Trwanie e filtros pertinentes; não acrescenta armadura/bloqueio ou Bastion automaticamente. Trajetória aérea é encerrada. Geometria obstruída abre delimitação persistente para correção do mestre, preservando a causa concluída.
7. **Reações simultâneas:** ordem de iniciativa já fixada. Contatos com Klatka agora usam fila persistida e revalidam acesso/alvo/capacidade após cada resposta; destruir a raiz encerra as seguintes sem cobrar. Janelas de novas declarações também usam iniciativa. Oportunidades espaciais já usavam a ordem vigente. A fila genérica de todos os poderes de terceiros em uma janela antiga de ataque ainda não foi unificada: contatos e declarações novas garantem iniciativa; combinações adicionais permanecem lacuna técnica identificada, sem alegar prioridade universal já entregue. Essa decisão não cria prioridade universal de eventos temporais.

## Auditoria, correções e segurança

Foram encontrados bloqueios/contratos antigos expressos no código: Cisza em segundos; duração geométrica sintética de Klatka com altura4; manutenção dependente da fronteira arbitrada na revisão; ausência de fuga inicial; Bastion sem Fortaleza e recusando mitigação pessoal; Kotwica sem composição residual; Hartowanie por redução absoluta arbitrada; Doskonałość somente movimento; perda de voo sem queda; contatos múltiplos recusados; novas declarações sem janela própria. Essas modalidades foram ampliadas conforme os limites acima. A revisão também corrigiu o isolamento ambiental que usava a espessura externa de colisão: agora usa exatamente o volume útil6×6×6, com regressão em2,99m/3,05m.

Höllenschrei recebeu adaptador compartilhado de declaração para **recitações em progresso e novas manifestações manuais/agendadas, incluindo raízes de Liberação e Imposição bem-sucedida, cujo metadado RequiresConcentration seja verdadeiro**, antes de executar etapas posteriores de efeito. Categoria/nome não define elegibilidade. Compromissos existentes, custos pagos e efeitos concluídos não são revertidos. Concentração sem teste numérico não ganha um teste inventado; o teste real de resistência de Höllenschrei usa o modificador compartilhado de Cisza. Permanecem referência1500, reação,8/12m, aliados, VON individual, dano integral/metade, interrupção/supressão e ausência de Eco.

Auditoria de autoridade: catálogo/pins/acesso/anatomia/maestria são revalidados; custos vêm de políticas e arbitragem GM persistida; geometria final vem da cena completa; interfaces usam prévia sem RNG e confirmação revalidada. Metadados de arbitragem são removidos da cena do controlador; fontes/motivos não aparecem na mensagem pública da tentativa. Parâmetros individuais reservados são omitidos da projeção não-GM. Novos campos opcionais omitidos quando nulos/default preservam fingerprints de definições legadas sem parâmetros novos. Restauração genérica não devolve autorização mundana consumida nem capacidade/rerrolagem gasta. Transação, outbox, revisão, recibos e checagem de acesso anteriores foram reutilizados.

Não foi introduzido endpoint alternativo de pagamento, concessão por aparência, lista de aprisionados recebida do cliente, RNG de prévia ou política de reembolso. Os testes PostgreSQL existentes de rollback, replay, corrida, reconexão, pausa e revogação foram executados no candidato atualizado. Regressão com três participantes e UUIDs em ordem contrária à iniciativa confirma fila persistente e ausência de cobrança após destruição. Encontrados e corrigidos ainda: autorização de Höllenschrei fora da vez na nova janela e ausência de comprovação de aliança em Bastion convencional contra terceiros. As regressões exigem recusa sem cobrança. A varredura de caminhos/conteúdo do pacote é registrada no manifesto final; não equivale a prova formal de ausência de vulnerabilidades.

## Estado individual das 13 capacidades

Classificação:1 implementada/homologada no recorte;2 parcial com limite;3 conteúdo autoral ausente;4 lacuna técnica;5 descartada. Homologação refere-se à execução registrada ao final, não ao aceite do diretor.

| Capacidade | Classe e estado efetivo |
|---|---|
| Instinto |1: bônus racial único derivado, acesso legítimo, sem reação extra; regressões preservadas. |
| Voo |2: deslocamento gratuito/vertical e+50% racial; queda com apoio determinável. Colisões especiais/apoio obstruído delimitados. |
| Blutspur |1 no recorte de amostra autorizada e posição real; sigilo, expiração e reconexão exercitados. Não concede identidade ou visão. |
| Cisza |1 no combate definido: turnos próprios persistidos e rerrolagem única. Não estabelece duração fora de combate. |
| Przeskok |2: geometria real, perigos e modalidade reativa; arraste/obstáculos conceituais continuam sem regra própria automatizada. |
| Kotwica |2: manobras tipadas e residual de Doskonałość. Queda/onda de choque não têm janela tipada de Kotwica; não se presumiu elegibilidade. |
| Zbrojownia |1 no recorte de modelo verificado, peça/munição individual e proveniência; sem dados de equipamento inventados. |
| Bastion |2: convencional e Fortaleza persistente; impactos homogêneos antes de mitigações. Distribuição heterogênea e concorrência de dois escudos permanecem isoladas. |
| Klatka |2: cubo, aprisionamento de corpos inteiramente contidos, fuga validada, manutenção e integridade única. Interseção parcial e colisão fuga/contato sem prioridade específica ficam delimitadas. |
| Höllenschrei |2: resistência/área/Cisza e novas declarações recitadas/manuais de concentração. Executores atômicos que já aplicam consequências e outros contratos de interrupção sem metadado suficiente precisam adaptação própria antes dos efeitos (classe4). Não há cancelamento universal. |
| Odbicie |1 no projétil tipado já pago/rolado; redireção e proveniência preservadas. Famílias sem prova de custo/natureza continuam fora desse recorte. |
| Rozbicie |2: construções raciais e objetos/estruturas mundanas representados por entidade dinâmica, arbitragem consumível e UI. Inclui item mundano identificado, geometria aprovada e desgaste vigente/overlays; objetos sem representação física autoritativa e outros executores de estrutura precisam adaptador (classe4). |
| Doskonałość |2: núcleo/ações/amplificações raciais aprovadas. Infraestrutura individual tipada disponível; técnicas concretas sem definição permanecem classe3, sem multiplicação global. |

Todestrieb, Więzy, Ciężar e maestria independente de Zbrojownia: classe5, descartados anteriormente, sem reintrodução.

## Testes e homologação

Focados anteriores à suíte integral: **99 .NET/PostgreSQL, zero falhas/pulos**; ampliação posterior de itens/raízes: **112 regressões focadas**, zero falhas/pulos. Chromium focal: **8 aprovados**,28,8s, mais uma execução própria aprovada de **Cisza/Höllenschrei reativos com reconexão** (10,8s incluindo servidores). A suíte integral final reúne os nove fluxos L09 sem somar repetições. Cinco fluxos novos: bônus de Doskonałość, Fortaleza, resistência de Klatka/reconexão, Rozbicie mundano e decisão Cisza/Höllenschrei. Esses resultados não são somados às rodadas integrais.

**Homologação integral final: 1134 .NET/PostgreSQL + 10 Node + 78 Chromium = 1222 aprovados; zero falhas/pulos; exit0; 478.92s.** Restore, build, formatação global, lint, TypeScript, seed sintético e bundle aprovados. Total JS580,65kB; maior chunk309,44kB, abaixo de500kB. Logs finais: .tools/l09qa-verify-final.log e .tools/l09qa-verify-final-result.json. Delta real sobre o recebido: +33 .NET e +5 Chromium, sem somar rodadas intermediárias.

Rodadas integrais anteriores preservadas: 1124+10+77=1211;1130+10+78=1218;1132+10+78=1220. Elas não certificam correções posteriores. A mensagem de módulo de diagnóstico indisponível no Chromium é injetada pelo teste de recuperação aprovado, não falha omitida. As correções finais de isolamento e cadência de Klatka tiveram regressões próprias e foram repetidas na rodada final.

Comando obrigatório: `pwsh -NoProfile -ExecutionPolicy RemoteSigned -File ./scripts/verify.ps1 -RequireDatabase -EndToEnd`.

Ambiente: cluster exclusivo `.tools/pg-l09-qa-independent`, porta54419. Bancos UTF8 independentes: `dualidade_l09qa_test_utf8` e `dualidade_l09qa_ui_utf8`. O banco de preparação `dualidade_l09qa_e2e_utf8` também foi preservado; recebeu senha sintética incompatível com o helper Chromium e foi substituído por outro banco novo, sem limpar/alterar o anterior. Tentativas iniciais sem acesso de rede local não contam como homologação. Os serviços antigos não foram utilizados. Logs de falhas e correções intermediárias foram preservados.

Cobertura nova .NET: turnos próprios/extra/ativação, ações bônus e duplicação, absorção ordenada, persistência/esgotamento, alturas/HP/queda única, arbitragem mundana sucesso/falha, fuga contínua e destino inválido, residual de Kotwica, metadados de concentração e custo preservado, parâmetro individual/fonte/Vox. Mudanças de expectativa antigas correspondem às decisões20/12: cadência de Klatka e aceitação de mitigação com Bastion; não houve skip/assert enfraquecido.

**Limite de cobertura UI:** há Chromium de Cisza/Höllenschrei com decisão e reconexão; não cobre todas as combinações, múltiplos impactos de Fortaleza, queda ou três reatores simultâneos. Esses fluxos não são declarados plenamente homologados na interface por existir botão/tipo. Ampliação remanescente é técnica, não pergunta autoral.

## Cronos/Thalya e L10

Rework em discussão: acordo voluntário de não usar manifestações supremas simultaneamente; Cronos conserva Relíquia/Liberação; Thalya poderá ser Deusa pura, técnica inata/Imposição, sem antiga Relíquia. Nada disso cadastra fichas ou conteúdo. **Não implementar automaticamente o pacto antigo como bloqueio sobrenatural.** Infraestrutura genérica de incompatibilidade por grupo/fonte integralmente preservada. Maelgrave intacta.

L10: exclusivamente planejamento. Priorizar contratos/conteúdo aprovados e resolver adaptadores/cobertura remanescentes em escopo técnico autorizado; não transportar lacunas como regras inventadas. Não implementar L10/L11, causalidade ou personagens particulares.

Perguntas autorais genuínas agrupadas: somente consequências de formação atravessando parcialmente um corpo ou colisões especiais de fuga/contato sem prioridade determinada; distribuição de absorção em parcelas heterogêneas quando produzir resultados distintos; parâmetros concretos de técnicas ainda sem definição aprovada. As sete decisões acima não devem ser perguntadas novamente.

## Entrega e reprodução

Lista exata de caminhos/status/SHA256 e índice: `.tools/l09-qa-final/manifest.json`; cópias `files/`, patch binário dos versionados `tracked.patch`, logs/resultados `evidence/`. Reconstruir em cópia isolada do HEAD L08: aplicar patch e repor todas as cópias candidatas indicadas pelo manifesto. Repor todas as cópias de files/ após aplicar o patch conserva os bytes/terminadores registrados no manifesto. Não substituir o working tree do proprietário. ZIP é candidato não consolidado, não checkpoint Git. Local/SHA256 externo: registro de entrega ao lado do pacote e resposta ao diretor.

Sem stage/commit/push/deploy. Não declarar Fase08 concluída nem L09 aceito.

## Arquivos do candidato

96 caminhos: 55 modificados e 41 novos, todos fora do índice. A lista inclui os76 recebidos e a ampliação desta auditoria. Hashes exatos constam no manifesto final.

| Caminho | Estado |
|---|---|
| `Dualidade_Codex/00_CONTRATO_E_ROADMAP.md` | modificado |
| `Dualidade_Codex/01_REGRAS_NORMATIVAS.md` | modificado |
| `Dualidade_Codex/02_DECISOES_PENDENTES.md` | modificado |
| `Dualidade_Codex/03_MATRIZ_DE_TESTES.md` | modificado |
| `Dualidade_Codex/04_CATALOGO_E_IMPORTACAO.md` | modificado |
| `Dualidade_Codex/fases/08_sobrenatural.md` | modificado |
| `docs/catalog-format.md` | modificado |
| `docs/decisions/0024-l09-arsenais-raciais.md` | novo |
| `docs/decisions/0025-l09-qa-final.md` | novo |
| `docs/decisoes-remanescentes-reconciliacao.md` | modificado |
| `docs/handoff.md` | modificado |
| `docs/l09-inventario.md` | novo |
| `docs/l09-qa-final-relatorio.md` | novo |
| `docs/l09-relatorio.md` | novo |
| `docs/planejamento-fase-08.md` | modificado |
| `docs/planejamento-l09.md` | modificado |
| `docs/planejamento-l10.md` | novo |
| `docs/progress.md` | modificado |
| `src/Dualidade.Application/ArenaCommands.cs` | modificado |
| `src/Dualidade.Application/ArenaProjection.cs` | modificado |
| `src/Dualidade.Application/AssetProjection.cs` | modificado |
| `src/Dualidade.Application/Campaigns.cs` | modificado |
| `src/Dualidade.Application/CombatProjection.cs` | modificado |
| `src/Dualidade.Application/RacialArsenalProjection.cs` | novo |
| `src/Dualidade.Application/TableCommands.cs` | modificado |
| `src/Dualidade.Application/TrwanieAccess.cs` | modificado |
| `src/Dualidade.Domain/Assets.cs` | modificado |
| `src/Dualidade.Domain/Combat.cs` | modificado |
| `src/Dualidade.Domain/RacialArsenal.cs` | novo |
| `src/Dualidade.Domain/Resources.cs` | modificado |
| `src/Dualidade.Domain/Spatial.cs` | modificado |
| `src/Dualidade.Rules/ArenaRules.cs` | modificado |
| `src/Dualidade.Rules/AssetCatalogRules.cs` | modificado |
| `src/Dualidade.Rules/AssetEngine.cs` | modificado |
| `src/Dualidade.Rules/CombatAttackResolution.cs` | modificado |
| `src/Dualidade.Rules/CombatEngine.cs` | modificado |
| `src/Dualidade.Rules/CombatEquipmentRules.cs` | novo |
| `src/Dualidade.Rules/CombatManeuvers.cs` | modificado |
| `src/Dualidade.Rules/CombatMath.cs` | modificado |
| `src/Dualidade.Rules/CombatTurns.cs` | modificado |
| `src/Dualidade.Rules/CombatValidation.cs` | modificado |
| `src/Dualidade.Rules/EnergyRules.cs` | modificado |
| `src/Dualidade.Rules/HartowanieLifecycleRules.cs` | modificado |
| `src/Dualidade.Rules/ImpositionRules.cs` | modificado |
| `src/Dualidade.Rules/L09RestorationRules.cs` | novo |
| `src/Dualidade.Rules/ManifestationScheduleRules.cs` | modificado |
| `src/Dualidade.Rules/PerceptionService.cs` | modificado |
| `src/Dualidade.Rules/RacialArsenalCommands.cs` | novo |
| `src/Dualidade.Rules/RacialArsenalEffects.cs` | novo |
| `src/Dualidade.Rules/RacialArsenalExecution.cs` | novo |
| `src/Dualidade.Rules/RacialArsenalReactions.cs` | novo |
| `src/Dualidade.Rules/RacialArsenalStructures.cs` | novo |
| `src/Dualidade.Rules/RacialBastionRules.cs` | novo |
| `src/Dualidade.Rules/RacialCapabilityRules.cs` | novo |
| `src/Dualidade.Rules/RacialContactRules.cs` | novo |
| `src/Dualidade.Rules/RacialDeclarationRules.cs` | novo |
| `src/Dualidade.Rules/RacialFallRules.cs` | novo |
| `src/Dualidade.Rules/RacialFormationRules.cs` | novo |
| `src/Dualidade.Rules/RacialInterruptionRules.cs` | novo |
| `src/Dualidade.Rules/RacialMundaneRules.cs` | novo |
| `src/Dualidade.Rules/RacialReflectionRules.cs` | novo |
| `src/Dualidade.Rules/RegenerationCombatRules.cs` | modificado |
| `src/Dualidade.Rules/RelicReleaseRules.cs` | modificado |
| `src/Dualidade.Rules/ResourceEngine.cs` | modificado |
| `src/Dualidade.Rules/ResourceTime.cs` | modificado |
| `src/Dualidade.Rules/SpatialCombat.cs` | modificado |
| `src/Dualidade.Rules/SpatialExecution.cs` | modificado |
| `src/Dualidade.Rules/SpatialService.cs` | modificado |
| `src/Dualidade.Rules/StrahlRules.cs` | modificado |
| `src/Dualidade.Rules/StrahlSalvoRules.cs` | modificado |
| `src/Dualidade.Rules/StrahlVariantRules.cs` | modificado |
| `src/Dualidade.Rules/TableRules.cs` | modificado |
| `src/Dualidade.Rules/TechniqueAmplificationRules.cs` | novo |
| `src/Dualidade.Rules/TrwanieCombatRules.cs` | modificado |
| `src/Dualidade.Rules/VoxRecitationRules.cs` | modificado |
| `src/Dualidade.Tests/RacialArsenalAllyAuthorizationTests.cs` | novo |
| `src/Dualidade.Tests/RacialArsenalAmmunitionTests.cs` | novo |
| `src/Dualidade.Tests/RacialArsenalBoundaryTests.cs` | novo |
| `src/Dualidade.Tests/RacialArsenalCombatTests.cs` | novo |
| `src/Dualidade.Tests/RacialArsenalDeclarationTests.cs` | novo |
| `src/Dualidade.Tests/RacialArsenalFinalQaIntegrationTests.cs` | novo |
| `src/Dualidade.Tests/RacialArsenalFinalQaTests.cs` | novo |
| `src/Dualidade.Tests/RacialArsenalIntegrationTests.cs` | novo |
| `src/Dualidade.Tests/RacialArsenalIsolationVolumeTests.cs` | novo |
| `src/Dualidade.Tests/RacialArsenalLifecycleTests.cs` | novo |
| `src/Dualidade.Tests/RacialArsenalMundaneItemTests.cs` | novo |
| `src/Dualidade.Tests/RacialArsenalPersistenceTests.cs` | novo |
| `src/Dualidade.Tests/RacialArsenalReactionOrderTests.cs` | novo |
| `src/Dualidade.Tests/RacialArsenalTests.cs` | novo |
| `src/Dualidade.Web/src/ArenaPanel.tsx` | modificado |
| `src/Dualidade.Web/src/AssetPanel.tsx` | modificado |
| `src/Dualidade.Web/src/CombatPanel.tsx` | modificado |
| `src/Dualidade.Web/src/RacialArsenalPanel.tsx` | novo |
| `src/Dualidade.Web/src/arena.ts` | modificado |
| `src/Dualidade.Web/src/combat.ts` | modificado |
| `src/Dualidade.Web/tests/l09.spec.ts` | novo |

## Frase pro Gustavo entender

O sistema passou a contar Cisza pelos seus turnos, formar a prisão cúbica com resistência, manter Fortaleza entre impactos, aplicar as amplificações aprovadas e resolver quedas com a geometria real. Ainda não automatiza todas as colisões especiais, a fila de terceiros nas antigas janelas de ataque, objetos sem geometria autoritativa e poderes sem contrato; a cobertura de interface desses casos também não está completa.


**L09-QA FINAL — candidato homologado, aguardando auditoria e aceite do diretor.**

Homologado nos recortes efetivamente executados acima; modalidades classes2/3/4 e cobertura UI parcial continuam explicitamente delimitadas. Sem aceite implícito, stage, commit, push, deploy ou L10/L11.
