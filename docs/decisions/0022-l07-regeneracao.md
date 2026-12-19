# ADR 0022 — Regeneração Demoníaca e decisões persistentes

Data: 19/12/2026. Estado: candidato para QA; sem aceite, commit, push ou deploy.
Base `b7a587a`, branch `codex/l04-b`, preservando o candidato SOL/COR de32 arquivos e1006 testes. Autorização exclusiva L07-REG e decisões definitivas posteriores do diretor, incluindo opçãoB vital. Normas D05/P06/Q08-09 e matriz REG-A–X são as fontes autorais; não há autorização para L08.

## Referência e alocação

`RegenerationRules` é puro. Eref depende apenas do nível, não da reserva ou estoque. Os percentuais definitivos de raça/maestria são tetos por utilização. A cotação seleciona parcelas elegíveis, calcula o HP efetivo e compõe custo normal/divino por parcela e custo anatômico/vital separado. O motor energético existente aplica Controle, Limite, sobrecarga por manifestação e ceil final. Uma busca monotônica sobre HP integral encontra a quantidade pagável sem aproximar o custo efetivo; taxas fixas precisam caber integralmente. Não há pagamento vital sacrificial, Eco ou reserva protegida.

Origem solar/restrição NoRegeneration sempre vence uma classificação convencional posterior. A natureza Radiante não estabelece origem divina. Fontes tipadas divinas/demoníacas e evidência explícita são utilizáveis; informação desconhecida não concede imunidade ou recuperação. O mestre pode classificar a origem para regeneração nas parcelas persistidas e classificar ferimentos registrados, com comando, motivo e auditoria. Essa classificação não cura nem cria ferimento. Automática prioriza menor custo; deliberada usa a ordem escolhida pelo controlador. Dano inelegível e déficit sem origem permanecem no ledger.

## Manifestation e anatomia

Usa definição genérica racial verificada, `targeting.regeneration=true`, self/automatic, ativação active/bonus e duração event; nenhuma lista de efeitos ou política de custo estático é executada. Perfil fixa id/version, revisão permanece no escopo, acesso e maestria da ficha são revalidados. Importação não confere acesso por si só e o executor manual genérico recusa esse discriminador. Não há módulo de personagem, dependência ou migração nova.

`InjuryRecord` recebe evidência opcional de classe/origem e marcador de reconstrução; referências e histórico são preservados. Reconstrução paga restaura somente a região legítima correspondente quando não há outro ferimento ativo impeditivo. Sem inferência por texto/severidade, membros novos, cura gratuita ou substituição de anatomia legítima. Ferimento neurológico continua inelegível para automação nesta entrega. A descrição pública de Mestre termina exatamente em “permitindo a recuperação cerebral especializada”.

## Turno e vital

Automática ocorre uma vez ao fim do turno normal vivo do puro, inclusive inconsciente com HP positivo. Não usa ação/sobrecarga, mas paga energia e respeita Limite. Deliberada usa bônus e sobrecarga da manifestação; pode complementar automática. Recibos persistidos e estado de turno evitam repetição.

Moribundo não recebe automática incondicional. O fim do turno normal abre `RegenerationWindow` vital antes da sobrevivência e suspende a continuação. O comando resolve apenas a escolha dessa janela e não concede acesso às ações convencionais. Aceitar exige40%Eref integral, com desconto de Mestre, mais HP positivo; não cria lesão. A exceção interna de pagamento permite somente este executor vital pagar enquanto Moribundo, preservando o bloqueio geral de Energy. Recusa ou orçamento insuficiente retoma exatamente um teste normal. Sucesso o dispensa; não chama automática de novo. Extra e morto não recebem janela.

## Expert

Após conhecer um golpe que reduziria HP a zero, o motor pode suspender seu impacto em janela Expert. Custos/rolagens do atacante já comprometidos não são repetidos. A capacidade usa o teto deliberado, energia, reação e contador persistente de um uso por descanso curto. Aceitação só confirma o resultado conjunto se HP final for estritamente positivo.

O candidato conjunto conserva o dano completo que cabe no HP sustentado pela regeneração. Na aceitação, aloca cura e liquida uma única vez o golpe, com ledger igual ao déficit final; nenhum overkill posterior é convertido em cura. Na recusa, aplica o impacto normal, com clamp/overkill normais. Corrosão é capturada apenas uma vez sobre o original quando sua liquidação ocorre, nunca sobre a cura. Os eventos anteriores não são reescritos: o golpe fica explicitamente aguardando regeneração e a resposta acrescenta uma liquidação, mantendo o prefixo do histórico imutável.

## Autorização, projeção e transação

Comandos36/37 reutilizam revisão, prévia pura, confirmação, lock transacional, recibo de idempotência e outbox. Somente mestre ou controlador legítimo com conhecimento pode agir. Custo, cura, rank e origem não vêm do cliente. A janela bloqueia ações conflitantes e a correção de mesa exige fronteira segura.

A projeção autoritativa da janela conserva impacto e fontes apenas no estado privado. O controlador recebe modalidade, tetos, IDs de parcelas próprias e opções anatômicas autorizadas, sem revelar fonte/origem reservada. Catálogo de regeneração é filtrado por vínculo/conhecimento e sua fonte/mecânica reservada é removida das projeções não GM. HTTP, hub, exportação e revogação seguem os filtros existentes.

## Limites

Trwanie mantém cura descartada e congelamento, sem crédito futuro ou cobrança presumida. Sua combinação de pagamento com regeneração permanece isolada. Periódicos no mesmo fim de turno e composições reativas com trajetórias/salvas/variantes que ainda precisariam de uma continuação conjunta retornam arbitragem em vez de escolher uma ordem ou repetir ataques. Isso é limitação explícita de integração, não nova regra autoral. Sol antes de manutenção permanece conforme ADR0021, sem prioridade universal de regeneração.

Evidência ausente exige registro factual do mestre; não se reabrem as decisões fechadas. Neurologia, Doskonałość, Ressurgimento, adaptação, Relíquias, Analytics e L08 não foram iniciados. Contagens, logs, exportação e inventário: [relatório REG](../l07-regeneracao-relatorio.md).
