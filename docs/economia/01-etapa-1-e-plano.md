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

## Etapas 2 a 5 na campanha

`Domain/Economy.cs` guarda tudo num bloco opcional da campanha (`CampaignState.Economy`). Sem o mestre ligar, ele não existe e nada muda.

| Parte | Onde | O que garante |
| --- | --- | --- |
| Cadastro, carteiras e comércio | `Rules/EconomyEngine.cs` | Dinheiro, item e estoque mudam juntos ou não mudam |
| Virada dos períodos | `Rules/EconomyCalendar.cs` | Um ano de uma vez é igual a dia por dia, no Windows e no Linux |
| Permissão, cotação e prévia | `Application/Campaigns.cs` | Jogador só mexe na própria carteira e só compra em mercado aberto e legal |
| Tela | `Web/src/EconomyPanel.tsx` | Finanças, mercado e cadastro do mestre |

Escolhas técnicas, todas mudáveis em `EconomyParameters` ou no cadastro:

- Semana de 7 dias, mês de 30 e ano de 12 meses. A correção da produção mira 12 meses, com tolerância de 10% e amortecimento de 0,5 na pressão.
- Fábricas do mesmo produto dividem a procura pela capacidade de cada uma.
- O catálogo já guarda o preço com a raridade. A conta tira a raridade antes de aplicar os fatores.
- Evento de produção limita a saída do mês sem apagar o ritmo da linha. Evento de cesta encarece enquanto dura.
- Modo manual não simula o passado: os dias só ficam registrados. Ligar o automático depois não refaz esses dias.
- Conta impossível no modo automático para a economia e mostra o motivo. O relógio da mesa continua.
- O jogador lê o estoque em faixas: sem estoque, poucas unidades (1 a 9) e em estoque (10 ou mais). O mestre vê o número. O pedido do jogador é respondido pela faixa, antes de olhar a prateleira: uma unidade quando há poucas, até dez quando há bastante. Pedido maior é recusado sempre do mesmo jeito, havendo ou não unidades, e o mestre faz a venda. Assim nenhuma recusa conta a prateleira. O limite de dez é calibração.
- Peça vendida fica no registro com quantidade zero e não volta ao estoque de novas.
- Uma correção da mesa não atravessa um comando de economia: a transação não some sem ninguém ver.
- Relíquia não é item de catálogo e não entra em produto, mercado ou compra.

Falta para o mundo andar: população, renda, corporações, rotas e estoques, que são da autoria. A ativação continua com o CEO.
## Plano

| Etapa | Entrega | Depende de |
| --- | --- | --- |
| 2 | Países, corporações, rotas, mercados e cotações gravados na campanha, com versão | Etapa 1 |
| 3 | Carteiras, dívidas, patrimônio, compra, reparo e venda numa transação só | Etapa 2 |
| 4 | Virada de dia, semana, mês e ano, eventos e os três modos | Etapas 2 e 3 |
| 5 | Telas do mestre e do jogador, laboratório e uso opcional no gerador | Etapas 2 a 4 |
| 6 | Auditoria, calibração e ativação pelo CEO | Todas |

ECO-01 a 18 têm teste. O gerador compra equipamento e cibernética só quando o mestre escolhe os mercados e o dinheiro inicial; sem esse pedido, confirmar uma ficha nunca compra nem tira estoque. ECO-19 usa o laboratório das contas puras. O ECO-20 depende da rodada no Windows.
