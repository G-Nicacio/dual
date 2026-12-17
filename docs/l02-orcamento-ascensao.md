# L02.4 — Contabilidade reservada de Ascensão

Fonte: D03 A/R16 D03.1–3, C46370–46634, plano L02/R012/Q08-06. Limites experimentais confirmados para implementação: Conflito 3, Coexistência 6, Aceitação 10 rodadas globais acumuladas. Desconhecimento arbitrado; Assimilação sem limite, não saldo zero. Ausência de uso comprovado não significa saldo intacto.

`AscensionUsage` é opcional na ficha, validado e reservado à projeção GM; sem campo de escrita em `SheetChange`. `AscensionBudgetRules` descreve o orçamento, debita uma rodada inteira já comprovada e restaura uso conhecido por descanso curto/longo aprovado. Não muda HP, Energy, classe, identidade ou atributos; não inicializa legado. Não habilita forma, Ressurgimento, troca de estágio, fração inicial, expiração simultânea ou execução automática. O chamador futuro deve garantir evento global único, forma ativa, ausência de pausa e aprovação do descanso; não chamar por turno extra ou desconexão. Não afirmar que integração de relógio/descanso já existe. Transições entre estágios com saldo anterior exigem política confirmada; não migrar contador por suposição. Cinco fatos puros/JSON preparados, execução .NET no Windows pendente. Q08-05/06/22 permanecem abertas. L03 bloqueado.

## Validação e integração L02.5

Dot informou L02.4 com 95 aprovados, zero falhas/pulos, commit anterior `87e104a`. A restauração de uso conhecido agora participa da conclusão aprovada ou aprovação posterior do descanso existente, dentro do candidato de `ResourceEngine`. Sem nova regra de elegibilidade (P05), sem nova projeção, sem reset de uso desconhecido. Não resolve uso ativo ou novos gastos entre descanso e aprovação tardia: reavaliar essas fronteiras antes de habilitar Ascensão. Três testes de motor preparados; persistência/HTTP e relógio racial ainda não validados neste recorte.

Dot informou L02.5: 98 aprovados, zero falhas/pulos, SHA, formatação e diff aprovados; commit anterior `eaed196`.

## L02.9 — Estado convencional reservado e encerramento candidato

D03/R16 D03.1–3: estado opcional e reservado de Ascensão convencional finita, separado da origem e do orçamento. Nulo não prova forma inativa. Candidato de rodada inteira comprovada encerra ao consumir a última rodada; encerramento por inconsciência comprovada não recarrega. Nenhum novo escritor, nenhum acesso por forma ou débito por relógio; somente fixtures. Desconhecimento, Assimilação e Ressurgimento não usam este contador de forma convencional finita. Descanso aprovado com forma ativa é bloqueado neste candidato por falta de política; não se define a regra de descanso. A confirmação do evento e dependências ainda é obrigação do futuro adaptador. Quatro regressões preparadas; não habilitar antes de Q08-05/06 e revisão da ordem de eventos e descanso tardio.

## L02.13 — Descanso após ADR 0014

Início e retomada de descanso encerram forma convencional confirmada sem recarregar o orçamento. Assimilação e estado de forma desconhecido não são convertidos em forma convencional inativa. Aprovação tardia recupera todo o uso conhecido atual; não termina forma ativada depois do descanso. Cancelamento não devolve a forma encerrada. Sem débito pendente por rodada, escritor de ativação ou efeitos dependentes nesta entrega: integrar e testar essas fronteiras antes de habilitar a transformação. A política anterior de bloqueio por forma ativa foi substituída somente nesses pontos confirmados. Dois fatos de motor e atualização de regressão pura, execução Windows pendente.

## L02.14 — Marca da rodada global (ADR 0014)

Dot informou L02.13: 116 focados aprovados, zero falhas/pulos, formatação e diff verdes, HEAD anterior `97313dc`. Marca reservada por encontro/rodada, pendente até o débito. Encerrar a forma não apaga a marca; repetir a mesma virada não debita novamente. Estado opcional compatível com legado; sem campo em SheetChange. Quatro fatos preparados. O adaptador ainda deve marcar ativação e continuidade, chamar uma vez na virada autoritativa, tratar fim de encontro, dependências, descanso e colisões; nenhuma dessas políticas adicionais é criada por este candidato. Caminho histórico sem marcador não pode debitar estado com marcador. Nenhuma transformação ou capacidade habilitada.

## L02.15 — Ligação ao relógio de combate

Dot informou 120 focados aprovados em L02.14, zero falhas/pulos, formatação e diff verdes, HEAD anterior `947ccfa`. Após decisão temporal resolvida e tick global existente, o candidato de combate debita a marca correspondente e, se a forma continua ativa, marca a próxima rodada. Não publica eventos raciais nem cria marca por suposição. Marca ausente ou divergente em forma ativa/uso pendente rejeita o candidato. Três regressões de motor com marca sintética: turno extra e esgotamento, pausa/retomada com forma encerrada, falha sem mutação. A ordem com efeitos raciais futuros, fim do encontro, inconsciência e descanso pendente não está certificada; não habilitar ativação por este recorte.

## L02.17 — Encerramento por inconsciência explícita

Dot informou L02.15 com 214 focados aprovados e L02.16 integrado com exit 0, 402 .NET/PostgreSQL, 39 Chromium e 10 Node (451), zero falhas/pulos, build e diff verdes, HEAD `40001cc`. D03/ADR 0014: a aplicação da condição `unconscious` pelo caminho comum de combate encerra a forma convencional ativa sem recuperar recursos, remover a marca pendente ou inferir estado ausente. Remover a condição não reativa a forma. Moribundo e atordoamento não provam inconsciência; Assimilação permanece intacta. Três regressões preparadas. Não cria testes de despertar CD 15/30, Ressurgimento, tratamento de morte, fim de encontro, efeitos dependentes ou escritor de ativação. Nenhuma alteração de projeção pública. L03 bloqueado.

## L02.18 — Preparação de ativação voluntária

Dot informou L02.17: 217 focados aprovados, zero falhas/pulos, formatação e diff verdes; HEAD anterior `b371739`. ADR 0014: candidato puro prepara forma convencional e marca da rodada, com custo de ação tipado (movimento em Conflito/Coexistência, bônus em Aceitação). Não debita antecipadamente, não muda HP/Energy, não reinicializa uso, não sobrescreve marca pendente ou debitada. Reativação na mesma rodada preserva a marca única. Exige forma inativa comprovada, saldo conhecido e finito. Quatro fatos preparados. Ainda sem comando, pagamento de ação, autorização ou efeitos. O motor existente representa movimento em metros, não como um custo de ação genérico; a integração precisa resolver essa diferença sem inventar fração ou custo. Fim de encontro com rodada pendente, estado inicial comprovado e dependências continuam fronteiras de habilitação. Sem alteração de cânone ou GO L03.

## L02.22 — Registro visual do uso inicial

A ficha reservada utiliza `RecordAscensionUsage` para registrar rodadas gastas confirmadas em estágio finito. Não preenche zero por padrão: ausência permanece desconhecida. Prévia e resumo mostram limite, gasto e saldo; os limites de apresentação seguem ADR 0014, e o servidor continua validando o comando, autorização e fronteira segura. Após confirmação não há sobrescrita pelo formulário. Assimilação não recebe contador finito; Desconhecimento permanece arbitrado. Um cenário Chromium preparado para prévia pura, autorização, limite, duplicação, recursos intactos, sigilo e reconexão. Não registra forma ativa/inativa, não cria marca nem concede transformação. Ações de movimento e fim de encontro permanecem bloqueados; L03 não autorizado.

## L02.23 — Primeiro recorte da evolução racial

ADR 0014 confirma preservar o gasto anterior: Conflito com duas rodadas gastas passa a Coexistência com duas gastas e quatro restantes, não seis. `AdvanceHybridStage` é reservado ao mestre, requer motivo e alvo explícito, usa a prévia e o envelope transacional existentes. Neste recorte suporta somente Conflito → Coexistência. Não altera fonte da identidade inicial, HP, Energy, classe, capacidades, marcador debitado ou estado desconhecido. A recusa de forma ativa, marca pendente e combate ativo é uma barreira técnica até integrar as agendas, não uma nova condição narrativa. Nenhuma inferência de uso zero. Aceitação exige integrar a escolha de capacidades, Assimilação exige tratar estado permanente e dependências; demais transições e correções não implementadas, não declaradas proibidas no cânone. Três fatos puros e um PostgreSQL preparados; sem UI própria nem execução .NET local.

## L02.24 — Evolução pela ficha reservada

Formulário de Conflito → Coexistência chama somente `AdvanceHybridStage` existente, com motivo obrigatório, prévia e confirmação. Exibe o estágio anterior e posterior e o orçamento retornado na prévia, preservando ausência de uso conhecido. O formulário aparece apenas para origem híbrida em Conflito no painel GM. A autorização, fronteira segura e validação de forma/débito continuam no servidor. Um cenário Chromium preparado para cancelamento, confirmação, recursos e gasto preservados, duplicação, reconexão e sigilo. Nenhuma nova transição, correção, capacidade ou alteração de cânone. Sem GO L03.

## L02.25 — Evolução inicial reservada

D03 e ADR 0014: `AdvanceHybridStage` também aceita Desconhecimento → Conflito quando o estágio anterior está explicitamente registrado. A passagem de arbitragem do mestre para limite finito de três rodadas não comprova gastos anteriores nem forma inativa; conserva ambos desconhecidos até registro autoritativo. Não inicializa saldo zero, não altera recursos, não permite salto ou regressão e mantém autorização, motivo, prévia e fronteira segura existentes. Dois fatos puros preparados; a interface anterior continua restrita a Conflito → Coexistência neste recorte. Sem novo escritor de forma, sem Aceitação, sem Assimilação, sem GO L03.

## L02.26 — Evolução inicial pela ficha reservada

A interface reutiliza `AdvanceHybridStage` também para Desconhecimento → Conflito quando a origem híbrida e o estágio inicial estão explicitamente registrados. Exibe prévia do limite três, gasto não registrado e saldo desconhecido, sem inicializar forma ou recursos. O motivo e a confirmação permanecem obrigatórios; a autorização e a fronteira segura são validadas no servidor. Após confirmar, oferece apenas a transição seguinte já implementada. Um cenário Chromium preparado para sigilo, autorização, cancelamento, confirmação, duplicação, reconexão e orçamento desconhecido. Não infere estágio ausente nem habilita Aceitação, Assimilação ou transformação. Sem GO L03.

## L02.27 — Registro inicial da forma inativa

O mestre pode confirmar explicitamente que a forma convencional finita está inativa via `RecordInactiveAscension`, com motivo, prévia e confirmação em fronteira segura fora de combate. O comando não desativa forma ativa, não sobrescreve registro existente, não elimina marca de rodada, não altera recursos ou orçamento, inclusive desconhecido. Interface reservada mostra estado desconhecido/ativo/inativo e oferece somente registro inicial comprovado. Dois fatos puros, extensão do teste PostgreSQL existente e um cenário Chromium preparados. Não habilita transformação, não resolve movimento, fim de encontro ou evolução posterior. Sem GO L03.

## L02.28 — Comandos de Ascensão e encerramento do encontro

Diretor confirmou custo de movimento inteiro e débito pendente no fim do encontro. `ActivateAscension` e `DeactivateAscension` utilizam a transação de combate, prévia de custo, turno autoritativo e validação de vida/condições, sem custo de Energy, buff ou habilitação de capacidades. Conflito/Coexistência consomem uma unidade inteira da capacidade base atual, com saldo suficiente (Dash acrescenta uma unidade segundo o motor existente); Aceitação consome bônus; desativação livre no próprio turno preserva a marca e não restitui ações. Não criar débito extra por reativação. O mestre é o único autorizado neste recorte; eventos específicos não entram na projeção de jogador, embora consumo de ação permaneça observável. Sem botões ainda, sem acesso de jogador antes da política de revelação. Encerramento do encontro liquida a marca pendente, desativa a forma convencional e não avança o relógio nem altera Assimilação. Marca inconsistente bloqueia a transação. Nove casos de regressão de motor e projeção preparados e teste PostgreSQL existente ampliado para prévia, autorização, idempotência e encerramento. Dependências de capacidades raciais e efeitos ainda não habilitados serão integradas nos respectivos recortes; não anunciar L02 completo. Sem GO L03.


## L02.29 — Comandos de Ascensão pela interface de combate

Painel reservado do mestre no turno do personagem expõe `ActivateAscension`/`DeactivateAscension` mediante a prévia e confirmação de combate existentes. Mostra forma e saldo antes do débito pendente; não oferece ativação quando estado ou saldo são desconhecidos ou esgotados. O servidor revalida ações, condições, turno, agenda e autorização; não concede acesso de jogador nem capacidades raciais. Eventos específicos têm rótulos no painel reservado. Um cenário Chromium preparado para prévia pura, cancelamento, consumo de movimento, ausência de custo de Energy, reconexão, desativação, débito no fim do encontro e sigilo. A projeção de jogador ainda não revela deliberadamente os eventos raciais; o gasto de movimento continua observável. Sem mudança normativa ou GO L03.
