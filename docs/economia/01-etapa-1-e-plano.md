# Economia global: etapa 1 e plano

Fonte: documento da economia v1.0, do CEO e do CCO, de 26/12/2026. É uma frente própria: não muda a contagem das 211 decisões da fase 09, não inicia a fase 10 e não está ligada a nenhuma campanha.

## Etapa 1, pronta no motor

`Domain/Economy.cs`, `Rules/EconomyRules.cs` e `Rules/EconomyMath.cs`. São contas puras: nada lê ou grava campanha, estoque, carteira ou relógio.

| Conta | O que faz | Teste em `EconomyRulesTests` |
| --- | --- | --- |
| Países | Sete IDs fixos, só a hiperpotência definida. Desconhecido, zero e não se aplica são estados distintos | `SevenCountriesExistWithoutInventedDataAndKeepTheirIdWhenNamed` |
| Preço | Os sete fatores, um arredondamento no fim e mínimo de 1 CR | `TheApprovedExampleCostsWhatTheDocumentSays`, `AMissingFactorIsNamedAndNeverBecomesOneOrZero` |
| Demanda | Usa o preço do período anterior. Limites são opcionais | `DemandNeedsEveryNumberAndAnswersToYesterdaysPrice` |
| Escassez | Faixa de 0,5 a 10, amortecimento e bordas de estoque zero | `ScarcityFollowsTheCoverageTable`, `EmptyShelfStopsSalesAtOnceAndSmoothingOnlyTouchesThePressure` |
| Distribuição | Maiores restos, desempate por ID. Rota bloqueada devolve à reserva | `DistributionLosesNoUnitAndABlockedRouteKeepsTheGoodsInReserve` |
| Produção | Até 10% ao mês, capacidade, resíduo e arranque explícito | `ProductionMovesTenPercentAtMostAndNeverRestartsAlone` |
| Inflação | Cesta independente, sem repetir a alta, com encadeamento na troca de pesos | `InflationCountsOnceAndChangingTheWeightsIsNotInflation` |
| Corporação | Passeio semanal com sorte própria de cada uma | `CorporationStaysInItsRangeAndItsLuckBelongsOnlyToItself` |
| Reparo e revenda | Tabelas do documento e recusa de item destruído | `RepairAndResaleMatchTheExamplesAndRefuseWhatHasNoAnswer` |

A potência da elasticidade é calculada em decimal, porque a função nativa pode diferir no último dígito entre Windows e Linux.

## O que o laboratório mostrou

`EconomyLaboratoryTests` roda sete mercados sintéticos por 120 meses. Nenhum explodiu nem perdeu unidade. O documento não diz em quantos meses a fábrica tenta corrigir uma sobra ou uma falta, e isso muda muito o resultado:

| Pressa da correção | Pior preço após o mês 24, partindo de excedente (base 1.000) |
| --- | --- |
| 1 mês | 9.117 |
| 6 meses | 4.421 |
| 12 meses | 1.853 |
| 24 meses | 1.103 |

Corrigir depressa corta a produção até faltar mercadoria. O laboratório usa 12 meses; o valor é parâmetro, sem número oficial. Prazo longo demora mais a sair da falta: com 24 meses, o pico da escassez foi 1.500, contra 1.078 com 1 mês. Calibração continua pendente.

## Plano

| Etapa | Entrega | Depende de |
| --- | --- | --- |
| 2 | Países, corporações, rotas, mercados e cotações gravados na campanha, com versão | Etapa 1 |
| 3 | Carteiras, dívidas, patrimônio, compra, reparo e venda numa transação só | Etapa 2 |
| 4 | Virada de dia, semana, mês e ano, eventos e os três modos | Etapas 2 e 3 |
| 5 | Telas do mestre e do jogador, laboratório e uso opcional no gerador | Etapas 2 a 4 |
| 6 | Auditoria, calibração e ativação pelo CEO | Todas |

ECO-01 a 11 e 16 têm só a parte de cálculo. Concorrência, histórico, privacidade e tela entram nas etapas seguintes. ECO-12 a 15 e 17 a 20 não começaram.
