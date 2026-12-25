# MEGA2 — MasteryLearningApprovedMath (laboratório pós-decisão)

Baseline PolicyReview 2425/369, evidência `evidencias-20261223-161714755.zip` (2286 .NET/PG). Decisões autorais diretas de Gustavo nesta conversa em 23/12/2026, após PolicyReview, e GO comunicado por Dot às 17:44 BRT. Este documento registra as decisões posteriores; não reescreve retroativamente a auditoria histórica nem os executores normativos existentes.

## Decisões autorais

- ML-P01: base percentual direta ou XP bruto normalizado por R(N)=1000*2^(N-1), explicitamente tipados; o GM prefere percentual e pode usar XP bruto para boss. XP geral continua abolido.
- ML-P02: bônus MT01/02/04/05 aditivos entre si; fatores de patamar, INT, aptidão e transferência multiplicados separadamente. MT03 substitui a taxa de 5% por 7%, não adiciona outro fator. Treinamento formal também é natural, uma única base.
- ML-P03: duas casas decimais de progresso; avanço automático ao completar 100%, excedente passa ao rank seguinte; rank 5 Mestre exibe MAX e não acumula. Isto sucede D09-069 quanto ao aprendizado automático, sem alterar compra de rank, custo 1 ponto por rank, cap 5 ou XP legado. O modo de arredondamento de frações inferiores a 0,01 pp não foi escolhido.
- ML-P04: INT base; raiz quarta de INT/10; aptidão por personagem/maestria, definida pelo GM, oculta, escala aprovada 0,5 / 1 / 1,5 / 2 / 3. Ausência de aptidão não autoriza presumir convencional.
- ML-P05: granularidade por arma/família, grafo definitivo e rebalanceamento dos pontos naturais adiados expressamente. Não dividir famílias existentes nem presumir relações ou reduzir pontos. Sem promoção MT ou sampler dependente.

## Contratos isolados desta fatia

`MasteryLearningApprovedMath.Normalize`: percentual direto é identidade; XP bruto requer nível 1–10 e usa a referência aprovada (não é abertura de geração N7–10). `Factors`: fatores do rank atual 0–4 = 3/2/1/0,75/0,5, aptidão explícita, raiz quarta aproximada para diagnóstico (Math.Sqrt duas vezes, não uma política de arredondamento operacional). INT base é entrada declarada, não extraída de ficha autenticada. Rank Mestre não tem fator de próximo patamar.

`QuoteCurrentRank`: base em pp, exclusivamente origem natural ou formal; chama Components sobre a base normalizada, reavalia autoridade sintética e compõe B * P * I * A * T * (1 + soma de frações MT01/02/04/05). T = 1 + fração efetiva de transferência. Relações ausentes bloqueiam a cotação; explicitamente vazias significam zero somente no laboratório. Não infere relações por nomes, famílias ou aliases; não atesta nível, rank, INT base, aptidão, GM, orçamento ou vínculo. Resultado é magnitude teórica não quantizada à escala de progresso, calculada apenas para o patamar atual. Nenhum novo executor, endpoint, projeção pública ou dado privado persistido.

`MasteryLearningPercentageAdvance.ApplyFinal`: recebe somente progresso percentual separado e concessão FINAL já expressa exatamente em centésimos de pp. Valida representação sem arredondar automaticamente. Soma, avança a cada 100 pp, preserva excedente até rank 5, onde progresso armazenável é zero e IsMax é verdadeiro. Ex.: rank 1 85% + 40pp finais -> rank 2 25%. Não consulta a cotação, não compra ranks, não debita pontos e não lê/escreve MasteryProgress.Experience. AcceptedPercentagePoints é limitado à capacidade restante; UnusedAtMax é diagnóstico em decimal, sujeito à precisão nativa de decimal em magnitudes extremas. Nenhum novo formato persistido.

## Bloqueios operacionais

O excedente de uma concessão FINAL em pp não é o mesmo problema que atravessar patamares durante a conversão de uma base bruta. Exemplo com fatores demais iguais a 1: Leigo com 90%, base de 10pp e fator 3 produz 30pp se toda a base for cotada no rank inicial; carregar 20pp ao Iniciante é uma hipótese. Consumir apenas 10/3 pp da base no Leigo e reprecificar a base restante por fator 2 dá aproximadamente 13,333...pp no Iniciante, outra hipótese. MT05 também pode mudar ao cruzar rank 1->2. Nenhuma dessas duas políticas de cotação multi-rank está autorizada por inferência. Não encadear QuoteCurrentRank e ApplyFinal para concessão base operacional; perguntar ao Gustavo quando essa fatia se tornar necessária. Unidade, quantização e migração do legado também não são automaticamente resolvidas pela precisão de duas casas; preservar XP inteiro, compras e concessões atuais, sem conversão silenciosa. Aptidão e relações precisam de fonte autoritativa privada. Sem PG novo, sem mutação, sem publicação/promoção MT, sem sampler, sem abrir N7–10, sem commit/push/deploy.
