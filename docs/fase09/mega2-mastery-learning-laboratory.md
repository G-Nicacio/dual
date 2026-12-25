# MEGA2 — MasteryLearningLaboratory (experimental, puro)

Baseline MasteryLearningAudit: 2343 testes (2204 .NET/PG, 28 documentais, 76 web, 35 Chromium), 359 caminhos. A evidência `evidencias-20261223-152400629.zip` foi conferida contra o manifesto, inclusive TRX 2204/2204. Este recorte prepara classificação e componentes isolados; MT01–05 permanecem documentais. Nenhum catálogo, grant, motor, rank, aquisição, sampler, API, DTO, UI ou persistência existente é alterado.

## Fontes e fronteiras

Consultar `mega2-mastery-learning-audit.md` para a proveniência íntegra. Fonte C, SHA-256 c0fc24eee0be70ecde9b68f14e2769c387b2254c6c5d76abc39ddf10e2c1a60a:

- C19567–19606: 5% acumulativos por rank de cada outra maestria relacionada, sem contribuição do alvo.
- C29275–29309: aprendizado natural inclui treinamento; nível geral não é fator direto.
- C48098–48102: MT01/02 incidem sobre experiência natural, MT03 substitui 5% por 7%, MT04 treinamento formal, MT05 Leigo/Iniciante. Nenhum destes efeitos é executado neste recorte.
- D09-069: evolução automática continua proibida; o laboratório não concede XP nem ranks.

## Contrato experimental da API pura

`MasteryLearningLaboratory.Quote(MasteryLearningInput)` recebe ID do alvo, rank atual (0–5), valor decimal não negativo e origem explicitamente fornecida. Não recebe SheetState, CampaignState, nível geral, Reason, INT, talento natural, ou pontos. Não consulta o catálogo, não produz novo rank, não persiste nada. Não tem chamador operacional.

| Origem | Base natural | Base formal | Tratamento |
|---|---|---|---|
| Unclassified | ausente | ausente | valor preservado; nenhuma inferência |
| FinalAward | ausente | ausente | recompensa já final preservada, sem recalcular |
| Natural | valor de entrada | ausente | análise isolada de componentes |
| NaturalFormalTraining | valor de entrada | mesmo valor de entrada | duas classificações da mesma base, não duas concessões |

A classificação é declarada para esta experiência específica; não classifica eventos de combate automaticamente. O enum é um recorte técnico do laboratório, não uma taxonomia completa do universo. Eventos mistos com bases distintas deverão ser decompostos explicitamente em entradas antes de eventual integração futura; não há agregação de concessões neste pacote. Para final/não classificado, fornecer relações não vazias é erro de contexto, nunca uma autorização para recalcular.

A lista opcional de relações contém somente afirmações sintéticas de ID e rank fornecidas pelo chamador, não autoridade de campanha. Null significa relação não informada; lista vazia explícita significa soma zero neste cenário. Cada entrada precisa de ID não vazio, sem espaços nas extremidades, rank 0–5 e sem repetir o ID do alvo ou outro ID fornecido (comparação conservadora case-insensitive para impedir duplicação por caixa; não é resolução de aliases). A relação efetiva permanece pendente de grafo e verificação por IDs do catálogo. Não derivar relação por nomes, Shared, Conventional ou famílias de armas. Ordem da lista não muda o resultado.

Com relações sintéticas fornecidas, expomos somente `TransferFraction = 0.05m * somaRanks` e `TransferIncrement = Amount * TransferFraction`. Exemplo: base 2,5; ranks 5+3+0+2: fração 0,50 e parcela isolada 1,25. Sem combinar esta parcela com outros modificadores ou produzir valor final. No patamar 5, o rank é apenas contexto; esta cotação isolada não estabelece se uma concessão ao Mestre seria elegível. Overflow decimal retorna falha; zero e frações são mantidos sem conversão explícita para inteiro/percentual. A precisão finita do decimal .NET não constitui política de arredondamento de gameplay. A cotação não define unidade do XP persistido.

## QA candidata

24 casos xUnit puramente locais (5 Fact e 19 InlineData): final/não classificado, bases sobrepostas, relação ausente/vazia, rank atual 0/1/2/5, ordem e soma das relações, IDs inválidos/duplicados/alvo, rank inválido, origem desconhecida, valor negativo, zero/fração e overflow. Nenhuma nova cobertura PostgreSQL; nenhum efeito dos MT, nenhuma hipótese de composição com INT/talento natural, nenhum gate de aquisição ou geração. Suíte esperada: 2367 (2228 .NET/PG + 28 doc + 76 web + 35 Chromium). O próximo passo é autoridade experimental e dependências, seguida de composição explicitamente decidida, sem abrir o catálogo.
