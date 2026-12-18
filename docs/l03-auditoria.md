# L03 — Reconciliação de requisitos e limites dos adaptadores

Estado: diretor confirmou em conversa que o checkpoint integrado do R6 passou e aprovou explicitamente o escopo de infraestrutura em 17/12/2026. L03 aceito nesse recorte; não é habilitação dos 107 Vox nem automação integral. Contagens .NET/Node/Chromium, falhas/pulos e log final não foram enviados neste turno: não inventar totais; registrar a evidência quando disponível. Fontes: ADR 0015, `Dualidade_Codex/01_REGRAS_NORMATIVAS.md` (§9–10), `04_CATALOGO_E_IMPORTACAO.md` (§3), fase 08 e `docs/planejamento-fase-08.md` (L03, R002/R011, X08-02/X08-12). O AGENTS interno referido pelo AGENTS raiz não está na cópia local; não foi reconstruído por suposição.

| Requisito | Evidência de implementação/testes existentes | Limite a preservar |
|---|---|---|
| Aprendizado, INT e grau | VoxRules, VoxLearningRules, VoxLearningTests; conhecimento/revisão persistidos, slots naturais e Expert | Não substituir aprendizado; curva experimental, não aprovação de cada definição |
| R002, Energy/Vazão/controle/sobrecarga | VoxInstantRules, AssetEngine, VoxInstantTests | Não financiar Vox com exceção de Strahl; truque sem custo/amp; Eco proibido |
| R011, recitação e compromisso | VoxRecitationRules, VoxInstantTests; tempo real, confirmação GM, reserva por rodada, CJ05, Mestre | Recitação convencional em combate; reação usa aferição manual; não simular áudio nem gatilho inexistente |
| Reação | VoxReactionRules, VoxReactionTests | Uma resposta do alvo de ataque pendente; arbitragem narrativa ou autocura de dados (R5), sem contramagia ou defesa numérica |
| Acesso racial e selos | VoxRules, CapabilitySealRules, VoxOriginalExecutionTests | Reconsultar acesso; efeito independente já entregue não termina só por perda de acesso quando autorizado |
| Vox 0 | VoxOriginalRules, VoxOriginalExecutionRules, VoxOriginalTests | Autoria única por personagem na campanha, estudo GM, rank próprio; identidade de indivíduo entre campanhas e originalidade narrativa não são provadas pelo software |
| Editor e consequências | VoxOriginalEffectRules, ManifestationEffects, CapabilitySealRules, VoxOriginalExecutionTests | Propriedades, selo de identidade existente, âncora de uma cópia, GM; não é simulador de causalidade, nem editor universal de atributos/ações/condições compostas |
| Modos de Vox 0 | VoxOriginalPassiveRules, VoxOriginalAutomaticRules, VoxOriginalSustainedRules, VoxOriginalExecutionTests, assets.spec.ts | Passivo sem custo, automático no turno próprio, sustentação finita, propriedade independente reservada própria; outros modos somente cadastro |
| Cura, dano, integridade e condição convencionais | VoxHealingRules, VoxDamageRules, VoxIntegrityRules, VoxConditionRules, VoxInstantTests | Alvo único, exceto dano/cura/condição de área arbitrada R2b.1–2; dados físicos, alcance e linhas explícitos, sem dano ou defesa numérica reativa (autocura R5); periodicidade de sangramento R3b e dano por dados R3c; meia magnitude opcional R2c; parâmetros não suportados devem permanecer desabilitados |
| Sigilo e origem | AssetProjection, AssetCatalogRules, VoxLearningRules | Maelgrave é técnica de Relíquia, não Vox; lista de adaptadores para GM não é autorização por personagem |

## R1 — discrepâncias verificadas e correções

- A seleção convencional e reativa repetia parte dos critérios no navegador; agora usa as revisões cujo adaptador é reconhecido pelo servidor, cruzadas com o escopo fixado. Lista vazia desabilita prévia convencional. Aprendizado e publicação continuam distintos da execução. A projeção de compatibilidade fica reservada ao GM.
- Cura de dados tipados aceitava definições de área/alcance/linha não implementados e podia resolver durante pausa ou após escopo fechado. Rejeitar configuração incompatível antes de ação/custo; exigir fronteira segura e escopo vigente na aplicação, desconsiderando apenas a própria instância (mesmo contrato de integridade). Gatilho não reconhecido em Vox principal não é ignorado.
- Rejeitar efeitos tipados de Vox convencional com origem de técnica, Relíquia ou fonte externa; preservar o cadastro genérico separado. Três regressões .NET preparadas, não executadas neste ambiente.

## R2a — geometria de alvo único

- Quatro executores tipados passam a aceitar alcance numérico, linha de visão e linha de efeito explícitos. Alcance requer encontro moderno, usando distância XYZ sem arena e distância entre volumes na arena. Linhas requerem arena; visão de outro alvo requer perfil de visão e não admite cegueira/inconsciência. Raios de visão e efeito são independentes, com obstáculos reais, sem inferir percepção especial ou alvo invisível pelo texto. Autoconjuração não exige enxergar a si mesmo nem atravessar uma barreira até si.
- Revalidar na reserva inicial, conclusão e aplicação, usando a revisão fixada na instância. Fora de alcance ou barreira bloqueia antes da cobrança ou aplicação; uma conclusão de recitação recusada mantém a tentativa para decisão/cancelamento do GM, sem débito adicional. Efeito recusado após ativação não devolve custo. Sem geometria declarada, comportamento anterior permanece. Equipamento usa posição do proprietário fixado, não coordenadas próprias.
- Sete casos .NET preparados (quatro variações de alcance, conclusão/efeito, ausência de contexto, arena); execução no DEV. Não habilita área, percepção especial, efeitos compostos, reações numéricas nem importação canônica. Não altera regras de origem de Relíquias.

## R2b.1 — dano em área com alvos arbitrados e aplicação atômica

- Adaptador explícito `Targeting.Area = "gm-selected"`, resolução por resistência, único efeito tipado de dano. GM declara todos os alvos (1–100, distintos, sem o conjurador, participantes do encontro); não interpreta forma, centro, raio ou seleção automática. Alcance e linhas declarados são validados de conjurador a cada alvo, não de um centro de área. Revalida todos na ativação/conclusão e aplicação.
- Um custo e uma rolagem física compartilhada de magnitude; uma resistência por alvo, resultado binário; sem crítico de ataque/Eco. O servidor exige o conjunto exato de alvos fixados. A resolução inteira ocorre numa única transação, na janela do cast. Se qualquer alvo falhar na validação, não publica impactos parciais nem recibos. O custo anterior da ativação continua pago. Recibos e prévia individuais reservados ao GM; efeito marcado uma vez.
- Seis regressões .NET preparadas (incluindo falha tardia e rollback); execução no DEV. Não habilita cura/condição de área, área por ataque, dano parcial, seleção automática, formas espaciais, efeitos compostos ou RNG. Política de dados compartilhados e resistência binária é recorte operacional sujeito a revisão de cada definição no L11.

## R2b.2 — cura e condições em área arbitrada

- Mesmo identificador explícito `gm-selected`, 1–100 alvos distintos fixados. Cura manual usa uma magnitude compartilhada, parcelas explícitas por alvo e ledger existente; permite incluir o autor. Condição por resistência binária exclui o autor, exige encontro moderno e alvos vivos; preserva condição homônima vigente sem renovação. Alcance/linhas são revalidados por alvo. Cura mantém fronteira segura e escopo vigente do executor anterior; condição mantém janela do turno de conclusão.
- Lote atômico, sem segundo pagamento. Alvo/parcelas inválidos, resistência forjada ou falha tardia não publicam efeitos parciais. Recibos por alvo reservados ao GM. Cura exige seleção não vazia de parcelas de cada alvo; não automatiza a escolha de feridas ou o tratamento de alvos sem parcelas. Não inclui área automática, efeitos compostos, condições periódicas/remoção, dano parcial ou RNG. Cinco fatos .NET preparados, execução no DEV.

## R2c — meia magnitude em resistência bem-sucedida (opção explícita)

- `Targeting.VoxHalfDamageOnSave` (JSON `voxHalfDamageOnSave`, falso por padrão) só é aceito em dano convencional tipado, ativo, de ação principal e por resistência. Ataque, condição, cura, efeito manual e origem de Relíquia não recebem essa opção. Não altera nenhuma definição canônica nem presume que sucesso em resistência sempre cause dano.
- A configuração é fixada na conclusão do cast. Sucesso (inclusive empate) reduz magnitude bruta pela metade antes de imunidades, resistências, mitigação e arredondamento final; falha mantém magnitude completa. Não é acerto nem crítico, e o recibo `Partial` distingue o resultado, mesmo quando a imunidade zera o dano. Área arbitrada usa o mesmo cálculo por alvo, atomicidade e pagamento único. Prévia do GM mostra a regra e o resultado.
- Cinco casos .NET preparados (duas linhas de teoria e três fatos), não executados localmente. Mantém os comportamentos binários de definições existentes. Outros percentuais, efeitos compostos, periodicidade, remoção de condições, seleção espacial automática e defesa reativa numérica continuam não habilitados. A opção requer aprovação individual no catálogo, não é novo cânone universal.

## R3a — remoção convencional de uma condição comum

- Modo explícito `VoxCondition.Remove`, `Remaining = 0`, `Unit = TargetTurn`, resolução manual sem resistência e alvo único vivo em encontro moderno (pode ser o autor). Reutiliza ação, pagamento, recitação, escopo, geometria e fronteira segura; não remove condições por simples cura de HP. O tipo fixado na definição é um dos tipos comuns já aceitos pelo executor de aplicação.
- Remove apenas uma instância correspondente comum, finita, não periódica e não independente. Preserva os demais tipos, instâncias independentes/permanentes/periódicas, inconsciência, ressurgimento e sangramento. Se não houver instância elegível, registra ausência de efeito sem devolver o pagamento anterior. Recibo reservado indica remoção e identidade da condição, sem apresentar CD/d20 (campos numéricos legados zerados nesse modo). Sem segundo débito ou reaplicação.
- Cinco casos .NET preparados (três fatos e duas linhas de teoria), não executados aqui. Não habilita remoção em área, purificação geral, condições compostas, efeito periódico ou remoção de selos. Política de remoção restrita é opção de adaptador, não cânone universal; cada definição deve ser aprovada individualmente no L11.

## R3b — efeito periódico de sangramento graduado

- `VoxCondition.BleedingGrade` (JSON `bleedingGrade`) deve ser explícito e entre 1 e 3 somente para `bleeding`, com duração finita em `TargetTurn` e sem remoção. Usa a normalização de `CombatConditions` e `CombatTurns.Tick` já existentes: 1/3/5% de HP máximo (floor) no fim do turno normal do alvo, sem tick extra, sem dano no caído e sem cobrança retroativa. Dano físico não direto e não bloqueável segue as mitigações existentes. Não há dano imediato. Recibo da aplicação vincula a condição; eventos de tick atribuem o personagem de origem. A recitação altera CD, não a fração de HP.
- Reutiliza a resistência individual e pagamento único, alvo único/área arbitrada, sem renovação/empilhamento ou aumento de grau de sangramento já presente neste adaptador. A condição aplicada tem duração própria e não cobra manutenção. A interface informa grau, duração e frequência. Não altera a regra geral de tratamento de feridas nem habilita remoção do sangramento por R3a.
- Sete casos .NET preparados (três linhas de teoria e quatro fatos), não executados aqui. Não habilita DOT de dados/INT, outros efeitos periódicos, corrosão, condições compostas ou seleção automática. Política de aplicação/renovação restrita do adaptador, sujeita à aprovação da definição no L11; nenhuma mudança de origem ou cânone individual.

## R3c — dano periódico convencional por dados

- `VoxCondition.PeriodicDamage` com `DefinitionId = "vox-periodic-damage"`, duração finita em `TargetTurn`, sem remoção, dados homogêneos e tipo físico/radiante/outro. Mantém CD de condição, resistência binária, um pagamento, geometria e janela já existentes. Dados extras, INT e amplificação fixados na conclusão; GM declara uma única rolagem de magnitude (inclusive se resistido), compartilhada por todos os alvos e ticks. Sem dano imediato ou nova rolagem no tick.
- Magnitude bruta persistida na condição; o motor aplica imunidades, resistências e mitigação vigente por tick normal do afetado, dano não direto/não bloqueável, floor final, atribuição ao personagem de origem. Caído perde duração sem dano retroativo; turno extra não cobra nem reduz duração. Não renova ou empilha DOT genérico já presente (mesmo de outra definição). Campos reservados ao executor, não aceitos por AddCondition, ataques ou arena. Recibo GM registra faces e magnitude planejada, mesmo no caso resistido.
- Seis casos .NET preparados (duas linhas de teoria e quatro fatos), não executados aqui. A rolagem fixa e política de não acumulação são opções do recorte, não regra universal. Outros tipos especiais, DOT composto, ticks por outros gatilhos, efeitos de cura periódica, seleção geométrica automática e RNG não foram habilitados. Nenhuma definição canônica/Relíquia alterada.

## R4 — composição convencional explícita de condição e dano

- `Targeting.VoxSharedSave` (JSON `voxSharedSave`, falso por padrão) habilita exatamente duas consequências ordenadas: condição comum finita e dano de dados, alvo único, resistência binária compartilhada. Não aceita área, meia magnitude no sucesso, condição periódica/remoção, ataque ou origem de Relíquia. Não interpreta combinações a partir de texto. O catálogo guarda a ordem explicitamente; condição é resolvida primeiro, inclusive se o dano subsequente derrubar o alvo, e ambos reutilizam o mesmo total de resistência. A regra não é universal para os 107 Vox.
- Ação, pagamento, alcance/linhas, recitação e snapshots existentes. Uma confirmação do GM com faces físicas e d20; recibos separados, ambas etapas encerradas na mesma transação. Falha de validação em qualquer etapa não publica nem condição nem dano; o custo anterior de ativação não é estornado. Preserva bloqueios por pausa, escopo, demais instâncias pendentes e duplicação. Cinco casos .NET preparados (duas linhas de teoria e três fatos), não executados localmente.
- Ainda não suporta composições arbitrárias, condição+dano em área, ordem inversa, resistências independentes, efeitos periódicos compostos ou reação numérica.

## R5 — autocura reativa antes de um ataque pendente

- Suporte restrito a `incoming-attack`, ação de reação, um único efeito de cura de dados válido, resolução manual e sem área. Alvo único obrigatório: o próprio reator. Usa a mesma curva de Energy, INT/maestria e amplificação conhecida, com faces e parcelas declaradas pelo GM. O ataque continua pendente, sem novo gasto de ação principal ou reação na aplicação. Escopo, geometria, janela, pausa e outras pendências são verificados; a exceção de fronteira só desconsidera a própria instância e seu ataque na cópia de verificação.
- Ataque não pode resolver antes da confirmação ou encerramento da consequência. Cancelamento do ataque encerra autocura não entregue, sem estornar a reação ou o custo; não desfaz cura já entregue. Não permite combinar esquiva/bloqueio/aparo com a reação de Vox na mesma janela. Seis casos .NET preparados (três linhas de teoria e três fatos), não executados neste ambiente. Não concede escudo, bônus CA, mitigação, dano reativo, contramagia, cura de terceiros ou simultaneidade com recitação. Nenhuma definição canônica alterada; não assumir que todo Vox de cura tem gatilho reativo.

## R6 — prontidão por revisão e bloqueio de parâmetros sem executor

- Definições convencionais com grau explícito exigem origem independente de personagem, inclusive efeitos apenas narrativos. A validação não reclassifica técnica ou Relíquia como Vox. Legados sem grau continuam separados, não são candidatos ao executor convencional; não migrar automaticamente.
- Arbitragem convencional (principal e reação) e os quatro modos de Vox 0 rejeitam alcance, área, linhas, dificuldade, defesa ou outras opções estruturadas de resolução sem adaptador. O texto narrativo continua sujeito a arbitragem. O ativo de Vox 0 com alvo `self` exige exatamente o autor. Sem débito ou gasto de ação no comando recusado. Não se acrescenta suporte espacial novo a Vox 0.
- Catálogo e prévia de importação apresentam a compatibilidade por revisão com base nas listas GM do servidor, distinguindo rascunho, legado, somente cadastro, arbitragem ou execução tipada. Não inferem acesso do personagem nem publicam o catálogo. Texto de ajuda corrige a afirmação obsoleta de que não há área convencional. Quatro fatos .NET preparados, não executados localmente.

## Escopo de aceite aprovado pelo diretor (17/12/2026)

| Lacuna | Encaminhamento aprovado, sem declarar suporte |
|---|---|
| 107 definições, 195 talentos e Polifônico | L11: fonte e versão por definição, regras/custo/nível/pre-requisitos explícitos, teste de execução; o ID técnico CJ-POLIFONICO não constitui publicação. |
| Vox 0 fora dos quatro adaptadores limitados | Cadastro/arbitragem explícita; efeitos de atributos/ações, recitação, passivo pago, sustentação sem duração e gatilhos novos exigem caso autoral concreto antes de habilitar. |
| Reações | Escudo/CA, mitigação, contramagia, terceiros, simultaneidade reativa: somente com adaptador específico e teste da janela, sem presumir equivalência à autocura. |
| Área, percepção e combinações | Seleção pelo GM nos adaptadores `gm-selected`; geometria automática de formas, percepções especiais, composição além de condição+dano por resistência compartilhada exigem definições concretas. |
| Periodicidade e resolução | Dados físicos informados pelo GM; RNG integrado, outros tipos/gatilhos de DOT, cura periódica, remoção complexa e demais exceções não implementados. |
| Critério de aceite | Aceitar infraestrutura e recortes testados, não automação integral. Lacunas associadas a ficha concreta devem ser reavaliadas no L11 (ou antes se bloquearem outro lote); nenhum uso silencioso de modo sem adaptador. |

## Plano de fechamento delimitado do L03

Não criar adaptadores combinatórios até esgotar todos os poderes hipotéticos. Após R4, revisar três grupos: (1) fluxo numérico reativo e fronteiras de recitação; (2) opções de Vox 0 que exigem decisão autoral, distinguindo suporte de cadastro/arbitragem; (3) prontidão de catálogo e critérios de aceite. Área geométrica automática, RNG integrado, gatilhos/combinações especiais e importação individual não são declarados prontos; podem ser registrados como dependências de definições concretas do L11 somente com aceite explícito do diretor. Polifônico exige publicação/custo/pré-requisito confirmados. Aceite técnico do recorte não equivale a automação integral. Depois do checkpoint integrado e aceite, corrigir tamanho do bundle Vite por divisão de código, medir e regredir. Próximos lotes da fase 08 seguem `docs/planejamento-fase-08.md`: L04 Strahl; L05 Hartowanie; L06 Trwanie; L07 sol/corrosão/regeneração; L08 Relíquias/Liberação/Expansão; L09 demais capacidades raciais; L10 exceções/arbitragem; L11 importação e aceite. Fases 09–12 não autorizadas.

## Critérios históricos de aceite e pendências de evidência

1. R5 revisado e R6 integrado confirmados pelo diretor; escopo aprovado. Registrar as contagens reais do checkpoint quando o log estiver disponível.
2. Reconciliar as lacunas que exigem adaptadores adicionais versus arbitragem explicitamente autorizada. Não declarar implementação integral de passivos pagos, recitação de Vox 0, automatização geral, geometria/área, efeitos compostos, remoção ampla/periodicidade de condições, RNG ou talentos não publicados. CJ-POLIFONICO continua ID técnico, sem publicação/nível/custo definidos.
3. Executar `scripts/verify.ps1 -RequireDatabase -EndToEnd` com bancos descartáveis distintos. Registrar contagens efetivamente observadas, falhas/pulos e reexecuções; não somar testes repetidos como se fossem novos. Validar fronteiras de acesso, pausa, reconexão, sobrecarga e projeção em conjunto. L03 não está fechado só por passar o checkpoint focado.
4. Catálogo canônico: importação individual exige fonte/revisão, aprovação, compatibilidade e teste específico (L11). Nenhum dos 107 foi habilitado em massa por L03; não confundir a existência de executor com aprovação de uma ficha.
5. Após fechamento de Vox, tratar o aviso Vite por divisão de bundle/medição e regressão, não aumento cosmético do limite. Não iniciar outro lote sobrenatural sem autorização; sem push/deploy.

## HF pós-aceite — alvos que perdem geometria

QA Dot, aceito pelo diretor em 17/12/2026 (ADR 0016). Substitui a rejeição coletiva apenas na aplicação de área já paga: erros de alcance/linha de visão/efeito tornam-se exclusão individual registrada; todos excluídos consome a consequência sem reembolso. A lista original e a exigência de dados para todos permanecem. Erros de janela, escopo, dados e aplicação de alvos alcançáveis continuam atômicos; cura de excluído não inspeciona parcelas semanticamente. Dano/condição/periodicidade/cura cobertos por regressões preparadas; não altera recitação antes do pagamento nem alvo único. Testes DEV pendentes.
