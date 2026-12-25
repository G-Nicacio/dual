# MEGA2 — Avatar: auditoria documental do catálogo geral

Baseline homologada AvatarCatalogSampler: 1900 testes, 243 caminhos, evidencias-20261223-031048973.zip. Este checkpoint é documental, não instalação de conteúdo. Fonte C original `Continuar RPG Frederick Conquista(4).txt`, SHA256 `c0fc24eee0be70ecde9b68f14e2769c387b2254c6c5d76abc39ddf10e2c1a60a`. C47880 documenta custo unitário e 40 pontos em N10. C47897–48117 contém 100 nós das cinco árvores gerais. A fonte identifica o conjunto como experimental; a recuperação textual não prova aprovação definitiva, precedência sobre decisões posteriores, autorização operacional ou executor.

## Inventário rastreável

`mega2-avatar-catalog-audit.json` preserva ID, nome, linha, efeito textual e requisitos originais (IDs e outros requisitos separados), custo, classificação histórica e fila de engenharia. Verificado byte a byte o hash da Fonte C e comparados todos os 100 registros com suas linhas. Os 24 IDs `reviewed_baseline` correspondem às definições exatas de `ReviewedStarterTalents` deste checkpoint; a classificação não autoriza sua instalação em uma campanha. Os outros 76 são `documentary_only`; nenhuma evidência dos oito gates é emitida por este inventário. A árvore Marcial de 63, raciais de 24 e Especial de 8 permanecem fora do recorte, sem negar sua existência (195 no inventário completo L00).

| Árvore | Documentados | Revisados na baseline | Restantes |
|---|---:|---:|---:|
| Defesa | 20 | 5 | 15 |
| Mobilidade | 20 | 4 | 16 |
| Energética | 20 | 2 | 18 |
| Conjuração | 20 | 2 | 18 |
| Mental | 20 | 11 | 9 |
| Total | 100 | 24 | 76 |

## Primeira fila de engenharia (proposta técnica, não canonização)

16 IDs com fechamento de pré-requisitos na união da fila e da baseline, sem pré-requisitos externos explícitos na tabela original. A ausência de requisito externo textual não comprova elegibilidade contextual; D09-070 continua aplicável. A fila foi escolhida por coerência das famílias, não para garantir um resultado de orçamento antecipadamente. É necessário revisar a precedência autoral e o motor para cada efeito. Não substituir nenhum efeito por bônus genérico nem criar capacidade onde o personagem não a possui.

| Frente | IDs | Revisões técnicas necessárias |
|---|---|---|
| Bloqueio e desgaste | DF07, DF08 | Dano restante após bloqueio, integridade, ordem de mitigação, escudos, arredondamento e não aplicação fora do evento original |
| Mobilidade | MB06–MB10 | Custo de terreno, acrobacia relacionada a movimentação, salto, queda, interação MB06/MB10, terreno convencional versus outras restrições |
| Vazão | EN06–EN09 | Percentuais sobre valor original (10%, +10%, +15%), resistência a interferência; não aumentar estoque nem conceder acesso a energia ou técnica; identificar caminho autoritativo e compatibilidade com as regras de vazão vigentes |
| Aprendizado | MT01–MT05 | XP natural versus treinamento formal, patamares Leigo/Iniciante, bônus por relação, composição e arredondamento; preservar D09-069 (não evoluir rank automaticamente, XP inicial zero por padrão) |

O ramo energético EN10 (limite e consumo por descanso, classe Sobrenatural) não integra a fila. EN11 tem requisito externo de classe; o ramo EN12–EN15 herda esse requisito. CJ01–CJ04 requer revisão da capacidade de aprendizado de Vox e da elegibilidade; aprender um talento nunca cria conhecimento de Vox. Ações, reações, custos, repetição de testes, efeitos narrativos e recuperações seguem separados no campo `workstream`. As 76 linhas, inclusive as não prioritárias, preservam seus efeitos completos no inventário. A condição experimental da fonte e quaisquer divergências com decisões posteriores devem ser resolvidas antes da ativação; não há GO de executor nesta entrega.

## Bloqueios de N7–N10

1. Conteúdo: 24 efeitos revisados e 40 pontos requeridos em N10. A fila de 16 é somente o mínimo aritmético; 40 opções totais não significam 40 elegíveis para todo Avatar. Revogações, pré-requisitos e capacidades podem reduzir o conjunto, e N10 com exatamente 40 opções exige todas. Planejar margem posterior, sem fabricar talentos.
2. Infraestrutura do amostrador: 25–63 opções já homologadas por AvatarCatalogSampler. Continua restrita a custo unitário e componentes de até 12; revalidar o grafo após cada expansão.
3. Autoridade: `CandidateTalentAuthority.Resolve` ainda recusa políticas com `MaximumLevel > 6`, e `ReviewedStarterTalents.Policies` emite máximo 6. `AuthorizedAvatarCapDoesNotInventMissingTalentCatalog` confirma ausência de evidência de elegibilidade acima de N6, além da insuficiência de pacote. A futura ampliação da política precisa ser restrita a Avatar prospectivo legítimo e seu cap, com os gates independentes, sem elevar outros candidatos. Não foi feita nesta entrega.
4. Materialização, aquisição persistida, confirmação e UI de Avatar permanecem bloqueadas. Não há mudança de nível, API, catálogo, executor ou autorização. Não declarar N10 completo antes de passar por todos os gates e testes de execução real.

## QA e reprodução

No container: `node scripts/avatar-catalog-audit.mjs '/mnt/data/Continuar RPG Frederick Conquista(4).txt'` conferiu os 100 textos, linhas, requisitos e hash; resultado 100/24/76/16. A fonte integral não é redistribuída no patch. Se disponível no DEV, execute o mesmo verificador com o caminho da fonte original; edição diferente é recusada. Quatro novos casos documentais verificam contagem/classificação, promoção indevida, fechamento/omissão de requisito e rejeição de fonte divergente. A suíte offline usa o snapshot, não prova sozinha autenticidade do histórico original. Nenhuma alteração em código de produção ou testes C#. D09-079/229: insuficiência continua erro, não gerar parcialmente nem transformar auditoria documental em homologação operacional.
