# L09-QA-HF1 — relatório independente do candidato

## Autorização, estado e recepção

Diretor Gustavo, **20/12/2026**. Implementação e QA de HF1 autorizados; sem stage, commit, push, deploy ou L10/L11. L09 continua candidato sem aceite. Fase08 não foi declarada integralmente entregue.

Branch `codex/l04-b`; HEAD `9dc64773c09b9043cd16df4c27664bb265cb6bc639a006a5e271d282cfb61c8c`. Entrada: **96 caminhos, 55 modificados e41 novos**, índice vazio, todos os SHA256 iguais ao manifesto recebido. Baseline recebido:1134 .NET/PostgreSQL+10 Node+78 Chromium=1222, zero falhas/pulos. Esse resultado pertence ao candidato anterior.

Recepção independente `.tools/l09-qa-hf1-received-20261220-091118/`, com `reception-hf1.json`, cópias e evidências. `.tools/l09-qa-final/` e os pacotes anteriores foram preservados. Nenhuma campanha real foi usada. As instruções aplicáveis e ADR0025/normas/relatório anterior foram lidos. [ADR0026](decisions/0026-l09-qa-hf1.md) registra esta revisão.

## Achados reproduzidos no código recebido

Uma cópia isolada do HEAD mais os96 arquivos recebidos foi construída em `.tools/l09hf1-reproduction/`. Somente essa cópia recebeu os testes que demonstram os defeitos antigos. Cinco reproduções confirmadas, zero falhas/pulos no teste de reprodução, em `l09hf1-baseline-reproduction-confirmed.log`:

| Achado | Observação real no candidato recebido | Regressão HF1 |
|---|---|---|
| Convencional sobre Fortaleza | Reação e Energy cobradas; React posterior recusava `racial_absorption_distribution_requires_arbitration`, deixando a janela pendente | Reforço resolve; exemplo180 e capacidade restante preservada |
| Höllenschrei/Fortaleza | HP caía5 e Fortaleza100 permanecia100 | Mesmo impacto consome5 da capacidade, HP conservado |
| Corpo parcial/Klatka | Ativação recusava `racial_destination_unavailable` antes de abrir resistência | Corpo incluído; resultado deixa volume inteiro dentro/fora ou arbitragem persistente |
| Terceiros em ataque | Reator principal era o alvo; aliado de iniciativa12 conseguia comprometer Bastion antes do de24 por chegar primeiro | Fila de iniciativa24→19→12; pedidos fora da vez recusados |
| Queda4m | Fim da causa acrescentava `prone` automaticamente | Dano10/HPmax1000 sem novo Derrubado; condição independente conservada |

As cinco reproduções **não são somadas à homologação do HF1**. Não foi provado que todo executor próprio ignorasse escudos: ataques convencionais já tinham integração; liquidações resolvidas não devem absorver novamente. O achado geral de cobertura foi auditado por caminho, sem converter ausência de contrato em defeito universal. Não há achado específico acima declarado como não reproduzido; modalidades sem elegibilidade suficiente são delimitadas abaixo.

## Quatro decisões complementares —20/12/2026

1. **Composição:** convencional primeiro, Fortaleza depois, então mitigações pessoais e consequências comuns.1000−200−400−100=300; Hartowanie40% deixa180. Uma Fortaleza por protegido e um Bastion convencional no impacto; nenhum empilhamento ilimitado. Nova tentativa sem autorização/distribuição suficiente não compromete o convencional.
2. **Rateio:** cada camada absorve proporcionalmente somente os componentes elegíveis que chegam a ela.600 físico+400 maldito, capacidade500 →300 físico+200 maldito restantes. Precisão decimal intermediária; nenhum rateio inteiro durante a absorção. O ajuste mínimo de representação decimal conserva a soma na maior parcela elegível; empates conservam ordem de componentes, sem transferir unidades inteiras entre tipos. O floor e o rateio final já existentes continuam somente depois das mitigações. Tipos, Direct, Blockable e bypass são preservados.
3. **Corpos/Klatka:** interseção com volume/painel entra no teste de Reflexos/CD já aprovado. Sucesso: corpo inteiro fora, destino externo imediato válido. Falha: corpo inteiro dentro. Reposicionamento mínimo contínuo validado pelo servidor, sem teleporte, dano, esmagamento, compressão ou gasto/gratuidade ofensiva adicional. Falta de espaço conserva resultado e abre arbitragem persistente, sem rerrolar.
4. **Quedas:** remover somente Derrubado automático. Preservar fórmula, apoio, ordem causal e liquidação única. Queda muito alta pode ter Atletismo arbitrado pelo mestre; corte/CD não foram estabelecidos. Não é Reflexos, não torna qualquer queda>3m um teste obrigatório e não altera dano. Os mecanismos existentes permitem registrar a arbitragem e aplicar uma condição explícita com motivo quando cabível; não foi criado executor automático com parâmetros escolhidos pelo controlador.

A regra anterior de iniciativa continua vigente; não constitui quinta decisão nem reabre as sete famílias anteriores. Cronos/Thalya permanecem discussão de rework/acordo voluntário, sem cadastro do pacto antigo ou implementação particular. Maelgrave e a incompatibilidade genérica foram preservadas.

## Caminhos de dano e fronteira compartilhada

`BastionImpactRules` chama o mesmo `CombatMath.Damage` e os executores de consequência existentes. Valida primeiro, obtém/consome as camadas ordenadas, reduz as parcelas e só então aplica mitigações pessoais. Não cria outro pipeline de combate nem uma segunda aplicação de HP. Vox e Höllenschrei atualizam a ficha depois do consumo para não restaurar capacidade por referência antiga.

| Modalidade | Integração efetiva e limite |
|---|---|
| Ataque convencional, equipamento e arma materializada | `CombatAttackResolution.ResolvePaidImpact`→fronteira comum, antes das mitigações; anatomia, Eco e consequência permanecem no motor atual |
| Strahl convencional | Mesmo executor de impacto; absorção do alvo não interfere no sacrifício vital do emissor |
| Salvas | Fronteira comum por feixe efetivamente acertado, uma capacidade persistida entre impactos; pagamento da salva continua único |
| Vernichtung/Lebensraub | Mesma fronteira por alvo; área conserva alvos próprios; drenagem usa perda efetiva após absorção |
| Vox ofensivo em ataque e área | `VoxDamageRules`→fronteira comum para cada alvo e componente direto tipado; recibo/replay/proveniência preservados |
| Höllenschrei | `RacialInterruptionRules`→fronteira comum por vítima, antes das mitigações e sem usar o convencional comprometido para outro impacto |
| Dano composto | Proporção por camada e componente; residual e bypass ficam fora da base de absorção |
| Projétil refletido | Executor pago comum usa Fortaleza do destinatário real; não repaga o ataque nem absorve no destinatário antigo |
| Perigo espacial tipado direto | `SpatialExecution.ApplyHazard`→fronteira comum; flags e consequências existentes preservados |
| Relíquias/técnicas inatas | Integradas **quando** produzem um ataque ou Vox tipado pelos adaptadores existentes. Categoria, nome, lore ou origem isoladamente não provam elegibilidade e não habilitam executor novo |
| Manifestação manual com DamageResolution já resolvida | `ManifestationCombatRules.PrepareResolvedImpact`/`ApplyResolvedDamage` recebem consequência resolvida e não absorvem novamente |
| Manifestação genérica/HealthCommand manual | Não há contrato suficiente de tipo/direto/bypass; permanece arbitragem da consequência, sem absorção automática presumida |
| Residual, sacrifício vital, sol ambiental/corrosão, consequência conceitual e bypass legítimo | Mantidos nos contratos próprios; não recebem absorção nova por inferência |
| Liquidação de Trwanie/regeneração/efeito já mitigado | Não volta à fronteira; absorção ocorre no impacto original, nunca novamente na liquidação |

`DamageComponent.BypassesBarriers` é evidência tipada de contrato confiável, aprovada pelo mestre no perfil; não é seleção livre do controlador. Não torna impactos conceituais arbitrários executáveis. O componente default omitido preserva fingerprints legados.

## Persistência, geometria e prioridade

Klatka guarda origens/resultados/índice, projeta sugestão/arbitragem somente à pessoa autorizada e permite ao mestre corrigir geometria com comandos auditados existentes. Ocupação, corpo completo, apoio, voo e segmento contínuo são revalidados na confirmação. Obstáculo interno é aceito se não atravessa painéis. Corpos maiores que o interior não são comprimidos. A fila de contatos posterior é conservada e revalida toque após o reposicionamento; não usa a posição corporal anterior. Cubo6×6×6, integridade única, manutenção e maestrias anteriores permanecem.

Ataques, reflexão, manobras e janelas de Strahl usam ordem persistida da iniciativa, reator original, índice e escolha. Terceiros podem participar mesmo se o alvo não tiver defesa disponível. Cada avanço revalida acesso racial, alvo/gatilho, reação, pagamento e geometria. Respostas invalidadas antes do compromisso não cobram; reações raciais legitimamente pagas são mantidas. Defesa primária usa o executor original ao final. A reação racial primária conserva a confirmação defensiva original e a escolha de atributo em manobra. A continuação de Strahl usa outro comando confirmado, sem repetir o compromisso de Höllenschrei; Przeskok conserva a evasão e dispensa escudos posteriores sem gatilho válido. Janelas de salvas/variantes conservam seus identificadores. Invalidação limpa consequência/traçado pendentes relacionados. Filas específicas de movimento, declaração e contato continuam no recorte aprovado; não se definiu prioridade universal de eventos.

O teste PostgreSQL real força falha de outbox e verifica rollback integral; envia quatro confirmações concorrentes com o mesmo recibo e verifica um avanço; reconstrói o serviço, repete recibo, revoga controlador e verifica projeção individual/privacidade. Para personagem oculto após revogação a resposta correta é `not_found`, preservando sigilo; não foi relaxada autorização.

## Cobertura e alterações legítimas de expectativa

Novos casos nos arquivos `RacialArsenalHf1*Tests.cs` e `VoxHf1BastionTests.cs`: exemplo180, reforço com capacidade restante, rateio600/400 e conservação decimal, componentes inelegíveis, mitigações por tipo, Höllenschrei, Vox ataque/área, Strahl/salvas/variantes/reflexão, Trwanie, recusa de combinação fixa ambígua antes de cobrar Bastion, corpos parciais/sucesso/falha/inteiramente dentro/fora, voo, vários corpos, destino ocupado, corpo7m e obstáculo sem espaço; fila24→19→12 com UUID oposto, defesa adiada, acesso/geometria/reação/saldo perdidos, manobra, salva sem reação do alvo, interrupção antes de pagamento e PostgreSQL real.

Regressão causal nova começa com voo racial legítimo e asas funcionais; um ataque real, com anatomia, incapacita as asas. Evento de ataque precede queda única, apoio finalz0, HP correspondente e ausência de prone; serialização/replay não repetem queda. O teste de asas já não funcionais anterior foi conservado como cobertura distinta.

Quatro testes Chromium novos em `l09.spec.ts`: Fortaleza recebe três impactos, com convencional no primeiro e capacidade700→200→0; Klatka parcialmente intersectada com reconexão e replay; voo vertical real→ataque→asas incapacitadas→queda única; três reatores simultâneos com reconexão entre escolhas. A ativação convencional permanece disponível no card de uma Fortaleza ativa. Capacidade restante é exibida apenas na projeção autorizada. Respostas têm prévia e confirmação reais. Custo sintético do reforço inclui a sobrecarga vigente da mesma manifestação; o teste não altera essa regra.

Preservados os1222 testes anteriores. Atualização legítima: a expectativa de recusa da absorção heterogênea em `BastionAbsorbsBeforeArmorAndHartowanieWithoutRemitigation` passou a sucesso conforme decisão A3; a legenda/botão de formação foi atualizada para reposicionar o corpo inteiro. Nenhum teste anterior foi removido ou pulado. Falhas intermediárias de fixture (motivo GM obrigatório, espera de confirmação, alcance e custo de sobrecarga) estão nos logs e foram corrigidas sem afrouxar a aplicação.

## Homologação integral

**1169 .NET/PostgreSQL + 10 Node + 82 Chromium = 1261 aprovados**, zero falhas/pulos, exit code0. Acréscimo de35 casos .NET e4 Chromium sobre o baseline1222; nenhuma reprodução isolada antiga foi incluída.

Comando executado exatamente:

`pwsh -NoProfile -ExecutionPolicy RemoteSigned -File ./scripts/verify.ps1 -RequireDatabase -EndToEnd`

Build:0 warnings/0 errors; formatação global verificada; PostgreSQL real e Node aprovados; migração/seed sintético, lint e TypeScript aprovados; bundle abaixo de500kB por chunk; Chromium82/82. Duração total:498.97s; início:2026-12-20T12:57:12.1863062-03:00; fim:2026-12-20T13:05:31.1543506-03:00. Os375 hashes de fonte congelados permaneceram idênticos.

Bancos descartáveis UTF8 exclusivos desta operação:dualidade_l09hf1_test_utf8 e dualidade_l09hf1_ui_utf8, em127.0.0.1:54429. O seed E2E usa somente fixture sintética. Metadados em l09hf1-database-evidence.json; log final l09hf1-verify-final.log e resultado l09hf1-verify-final-result.json, incluídos no snapshot.

A execução integral anterior, também exit0/Chromium82, ficou preservada como cohort1; foi repetida porque a revisão final de reações acrescentou três regressões depois do início daquela execução. Somente esta execução final homologa as fontes congeladas.

## Limites remanescentes e perguntas genuínas

- Impacto manual sem contrato suficiente continua manual; não há promessa de absorção universal por raça/categoria. Danos já resolvidos não são remitigados.
- Mitigação pessoal fixa global em múltiplos componentes conserva a arbitragem anterior da própria mitigação. A3 resolveu **absorção**, não a distribuição de toda redução pessoal fixa. Bastion convencional recusa essa composição antes de cobrar. Frações/tipos já aprovados continuam válidos.
- Sugestão geométrica usa fronteiras de corpos/obstáculos e trajetos contínuos validados, limitada ao orçamento técnico MaximumNodes já configurado na arena; não é um simulador físico universal nem solucionador de toda geometria concebível. Falta de solução válida mantém arbitragem explícita. Colisões especiais/apoio indeterminável mantêm o limite anterior.
- Queda muito alta: faltam altura mínima e CD de Atletismo para automatização futura. Isso não bloqueia o HF1 nem autoriza inventar parâmetros; arbitragem manual permanece disponível.
- Parametrização de conteúdo particular, exceções conceituais e modalidades não adaptadas das13 capacidades continuam nos relatórios/inventário anteriores, exceto limites expressamente superados pelo HF1. L07/L08 preservados, inclusive Expert em colisões/salvas/variantes/trajetórias onde já delimitado. Não confundir prioridade de participantes com ordem universal de efeitos.
- Os testes demonstram os cenários descritos, não todas as combinações possíveis de combate/UI. Não há regra ou ficha particular de Cronos/Thalya, nem implementação L10/L11.

## Pacote, hashes e reconstrução

Snapshot independente `.tools/l09-qa-hf1/`. Manifesto contém lista exata de caminhos, status, tamanho e SHA256; arquivos em `files/`, patch binário dos versionados e evidências em `evidence/`. Auditoria aplica o patch em uma cópia isolada do HEAD, repõe todas as cópias autoritativas e compara os hashes, preservando bytes/terminadores. Não substituir o working tree do proprietário.

Entrega: `C:\Users\Gustavo\Downloads\Dualidade\Checkpoints\Dualidade_L09_QA_HF1_Candidato_9dc6477.zip`. SHA256 externo: mesmo caminho com `.sha256`; auditoria de entrega: `Dualidade_L09_QA_HF1_Candidato_9dc6477.auditoria.json`. O hash integral do ZIP é externo para evitar referência circular dentro do próprio pacote; a auditoria externa e a resposta ao diretor registram o valor efetivo.

Não incluir DB, dumps, SDK, dependências, credenciais reais ou histórico privado integral. Varredura de caminhos/padrões reconhecidos e comparação de cada entrada do ZIP ficam registradas; não equivalem a prova formal de ausência de vulnerabilidades. Constantes de acesso presentes nas fixtures são exclusivamente sintéticas.

Estado final: **114 caminhos:59 modificados e55 novos**, incluindo os96 recebidos e18 caminhos adicionais. Índice vazio, branch/HEAD de entrada conservados. Lista exata e hashes no manifesto; patch e reconstrução isolada auditáveis. Sem stage, commit, push, deploy ou implementação L10/L11.

**L09-QA-HF1 — candidato homologado, aguardando auditoria e aceite do diretor.**

## Frase pro Gustavo entender

O escudo convencional reforça Fortaleza sem travar a luta, cada parcela de dano conserva sua parte, Klatka resolve o corpo inteiro e a iniciativa organiza quem reage. A queda causada por asas incapacitadas acontece uma vez, sem Derrubado automático. O pacote reúne o candidato auditável; aceite e consolidação continuam com o diretor.
