# MEGA2 — MasteryLearningAudit (experimental, documental)

Baseline EnergyGenerationPilot: 2343 testes (2204 .NET/PG, 28 documentais, 76 web, 35 Chromium), 358 caminhos; evidencias-20261223-151010573.zip, 14/14 regressões do piloto. O recorte energético tem aquisição manual homologada e perfil prospectivo interno de 39 opções potenciais, não publicação do piloto. Nenhum gate adicional é aberto neste checkpoint.

## Proveniência e precedência

Fonte C: `Continuar RPG Frederick Conquista(5).txt` (nome da exportação disponível; conteúdo SHA-256 `c0fc24eee0be70ecde9b68f14e2769c387b2254c6c5d76abc39ddf10e2c1a60a`, mesmo hash que o inventário `mega2-avatar-catalog-audit.md`). Conferência direta das cinco linhas, nomes, efeitos e requisitos, contra os registros `documentary_only` do JSON. Não redistribuir histórico integral.

| ID | Nome | Efeito literal | Requisito | Custo de talento | Linha C |
|---|---|---|---|---:|---:|
| MT01 | Aprendiz Dedicado | +15% de experiência natural de maestria. | — | 1 | 48098 |
| MT02 | Assimilação Rápida | +15% adicionais de experiência natural de maestria. | MT01 | 1 | 48099 |
| MT03 | Conhecimento Transferível | O bônus de aprendizado por patamar de maestrias relacionadas passa de 5% para 7%. | MT01 | 1 | 48100 |
| MT04 | Estudo Metódico | +25% de experiência de maestria proveniente de treinamento formal. | MT02 | 1 | 48101 |
| MT05 | Polímata | +25% de experiência de maestria enquanto o personagem estiver nos patamares Leigo ou Iniciante. | MT03, MT04 | 1 | 48102 |

- C19567–19606: Gustavo substitui a proposta de 10% da maior maestria pela acumulação de 5% por patamar das outras relacionadas; não usar a maior isoladamente. O próprio alvo não contribui. A relação deve ser estabelecida, não deduzida de nomes.
- C21800–21855: aprendizado independente de nível geral e hardcaps; valor de experiência, dificuldade do patamar, Inteligência, talento contextual e transferência são componentes distintos. A fórmula de Inteligência e a tabela quantitativa são experimentais.
- C29275–29309: pontos e aprendizado são vias distintas; 3 pontos iniciais e +2 por nível; patamares pretendidos Iniciante/Treinado/Avançado/Expert/Mestre têm proposta 3/2/1/0,75/0,5. Não usar nível geral como fator.
- C29368–29442: multiplicadores de Inteligência e talento natural permanecem para balanceamento; decisão explícita de Gustavo em C29405: excedente ao subir naturalmente é descartado, novo patamar inicia em 0%. Não confundir com autorização para evoluir automaticamente no código atual.
- C40877: critérios definitivos de transferência entre maestrias relacionadas ainda pendentes. C47870–47888 e C48098–48102: árvore de talentos experimental e custo unitário de talento.
- `docs/fase09/01-decisoes.md` D09-069 e `02-contratos.md`: XP inicial zero por padrão, sem evolução automática por XP, rank adquirido via política unitária por recorte autorizado ou concessão explícita legítima. Rank 0–5; pontos comprados separados do XP. Não alterar essas decisões pela existência dos MT.

## Motor atual: lacunas reais, não bugs confirmados

| Componente | O que existe | Consequência |
|---|---|---|
| `Dualidade.Domain/Sheets.cs`, `MasteryProgress`, `MasteryDefinition` | Rank, Experience long, PurchasedPoints; definição com Id, Name, Conventional, Shared, Source, Public | Não há unidade percentual definida aqui, origem tipada de XP nem grafo de relações. Shared não prova relação. |
| `Dualidade.Rules/SheetCatalog.cs`, Masteries | Famílias de armas (short-blades, long-blades etc.), escudos, artes marciais, Vox | Exemplo histórico de katana/espada longa/adaga não autoriza decompor famílias, contar aliases ou somar ranks por arma. |
| `Dualidade.Rules/SheetRules.cs`, Change/GrantExperience | GM, motivo, IDs existentes e distintos, soma checked do mesmo valor inteiro a cada grupo solicitado; nenhum rank automático | Reason não é classificação confiável. Não aplicar multiplicadores a todos os grants já quantificados. |
| `Dualidade.Rules/SheetRules.cs`, BuyMastery/GrantMastery | Compra usa política de custo, limita rank a 5, zera XP; concessão exige motivo e também zera XP | Preservar PurchasedPoints, custo e regras de rank. |
| `Dualidade.Rules/CombatTurns.cs`, End | Mesmo MasteryExperience e RelevantMasteries do comando para cada participante | Não inferir XP natural individual nem recompensas pela presença no combate; manter caminho legado. |
| `Dualidade.Rules/Generation/CandidateMasteryGeneration.cs` | Compra/grant explícito autorizado conforme recorte | Não atribuir XP, relação ou rank por posse de MT, não alterar cap ou geração. |

`GrantExperience` legado pode conter valor já avaliado pelo GM. O novo modelo deve distinguir concessão final legada de cotação experimental sobre experiência-base. Não inferir que treinamento formal seja disjunto de aprendizado natural no cânone: C29275 usa aprendizado natural inclusive para treinamento. MT04 exige classificação explícita do evento para não contar a mesma parcela duas vezes por acidente. Não se pode inferir unidade XP inteiro/percentual, arredondamento, limite por grant, fonte da relação ou autorização de evolução.

## Próximo recorte recomendado (proposta técnica, não regra)

1. Laboratório puro sem mutação com origem explícita, XP-base e rank atual fornecidos; ausência de classificação não produz bônus automático. Distinguir XP já final de XP-base; preservar `GrantExperience` legado. Não criar percentual de conversão nem ajustar a recompensa histórica.
2. Autoridade exata para MT01–05, custo/pins e dependências transitivas; manter revisões documentais até existir efeito real. Relações explícitas e verificadas por ID, sem alvo próprio, duplicatas ou aliases. Sem usar `Shared` ou `Conventional` como equivalência.
3. Cotações em decimal com componentes auditáveis. MT01+MT02: 15 pontos percentuais adicionais na mesma família de bônus (interpretação experimental coerente com texto); MT03 troca o coeficiente 5 por 7, não soma 7 a 5. MT05 usa rank atual 0/1 como hipótese de implementação de Leigo/Iniciante. A composição com MT04/MT05, eventual sobreposição natural/formal, política de arredondamento e representação de XP precisam de proposta explícita e testes antes da integração. Não usar fórmula experimental de INT como definitiva.
4. Só depois: integração autoritativa no fluxo do GM, projeção/recibo, persistência e replay; distinguir aquisição manual de geração. Não habilitar N7–N10 nem alterar rank automático, custos, XP inicial ou geração existente.

### Casos mínimos futuros, antes de qualquer promoção

- MT02 sem MT01; MT05 sem MT03 ou MT04; revisão, aquisição, custo ou autorização adulterados/revogados; sem dupla contagem de MT03.
- Origem não classificada, concessão final legada, natural, formal e evento misto explicitamente decomposto; não inferir origem por texto livre.
- Alvo próprio/duplicatas/relação ausente, rank 0/1/2/5, nível geral independente, XP zero, fração e overflow; nenhuma conversão silenciosa.
- Manter ranks e PurchasedPoints; compra de um rank continua um ponto pela política unitária homologada; concessão explícita zera XP; nenhuma subida automática nem carryover introduzidos.
- Regressão de Grants/End antigos byte a byte; autoridade e idempotência em PG somente quando o novo fluxo existir. Piloto de geração, se autorizado posteriormente, precisa de gates próprios; 44 opções potenciais não garantem 40 elegíveis.

Esta entrega é apenas revisão de fontes e fronteiras do motor: não cria executor, revisões instaláveis, API, UI, cálculo ativo, teste C# ou novos pontos. Suíte oficial esperada permanece 2343; um novo caminho documental no manifesto. Não apresentar a revisão como homologação operacional MT01–05.
