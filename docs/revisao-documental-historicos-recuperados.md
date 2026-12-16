# Revisão documental dos históricos recuperados

15/12/2026. Base do repositório: `3a2bb8a`, incluindo o planejamento da Fase 08 nessa revisão. **Análise e relatório somente. Nenhuma autorização de implementação da 08, correção de fases anteriores, importação ou alteração normativa.**

A recuperação fecha a ausência material de **P01 e P04** e recupera as **107 descrições mecânicas de P02**. Isso não equivale a homologar todas as propostas nem a fechar a completude executável dos catálogos. Os achados de maior impacto no código existente são classe após perda de Relíquia, sobrecarga por manifestação e consentimento de manifestações comuns já usadas. Não há motivo documental para reconstruir as fases 00–07 inteiras.

## Fontes, precedência e limites

- [Caderno de continuidade][caderno]: guia e referências C/L, corte em 15/12/2026. L refere-se à exportação “Leitura de PDFs RPG”; C à “Continuar RPG Frederick Conquista”.
- [Catalogos recuperados][recuperados]: 195 talentos, descrições dos 107 Vox, regras comuns e vinte pares da auditoria. O próprio arquivo se identifica como versão histórica para conferência, preservando propostas.
- [Arquivo do mestre][arquivo]: JSON textual embutido, consultado por linha e contexto de `User:`/`Assistant:`. Contém 173.235 linhas L e 74.689 linhas C. O leitor suporta referências como `#C34119`.
- [Normas atuais][normas], [pendências P01–P25][pendencias], [catálogo atual][catalogo], [contrato][contrato], [matriz][matriz], [Fase 08][fase] e [planejamento em 3a2bb8a][plano]. Implementação e testes existentes foram inspecionados estaticamente.

Precedência aplicada: decisão explícita do dono, considerada em seu contexto e cronologia; especificação consolidada vigente; propostas experimentais identificadas; sínteses e histórico antigo. Um “sim” só resolve a pergunta a que responde. Texto de terceiro colado num turno de usuário não passa automaticamente a decisão própria. Em conflito sem revogação explícita, registrar a divergência; não aplicar silenciosamente uma versão ao código.

**Evitar validação circular:** C74329–C74578 contém o plano do Codex colado pelo usuário. Q08, critérios e limites nesse trecho não são novas respostas de lore. Depois aparecem interrupções e troca de chat, não uma aprovação das 22 questões. As vinte respostas de C64111 são de outra auditoria. A frase do caderno que remete a C74524 para Avatar também aponta para o plano; as fontes independentes são C73878, C73996 e C74203.

Leitura integral dos dois Markdown para a revisão mecânica, com consulta dirigida aos históricos completos e a contextos de aprovação. Não se afirma leitura linear de todas as 247.924 linhas nem recuperação dos anexos apenas citados. Não houve execução da suíte do jogo, build, acesso a banco ou novos testes executáveis. As verificações desta tarefa foram de texto, contagem, unicidade, grafo de referências e comparação estática. Números de testes do plano continuam históricos.

| Arquivo-fonte | SHA-256 desta leitura |
|---|---|
| Caderno de continuidade.md | `7EE30C3E88848EE88BD17AC5749B44EC2E95679EE2FE88A67A08C7B28A436E1A` |
| Catalogos recuperados.md | `567AE0524F004729647D331B8C7A156281B53FAB850929640C7D4F7E38D7AFAF` |
| Arquivo do mestre.html | `E2A72F2A47A02F0448338CA1594DB597690E355DCFDC3BC412FB348149A40DAD` |

## Resultado para P01–P25

“Recuperada” fecha a falta da fonte, não aprova sua importação. “Parcial” elimina a parte respondida e mantém apenas o restante indicado. “Aberta” significa sem resposta conclusiva encontrada no recorte pertinente, não prova de que nunca existiu uma fala sobre o assunto.

| Pendência | Resultado | Evidência e restante efetivo |
|---|---|---|
| P01 — 195 talentos | **Fonte recuperada** | Recuperados §1, C47509–48277: todos os IDs, efeitos e pré-requisitos textuais. Retirar “lista integral não recuperada” dos bloqueios futuros. Permanecem aprovação experimental por lote, semântica dos requisitos não-ID e adaptações/composições; ver inventário abaixo. |
| P02 — Vox e idioma | **Parcial; 107 descrições recuperadas** | Recuperados §2, C51012–51564. Elimina pedido para reenviar as descrições. Encantamentos são documento separado; versão Celestial/polonesa não pode ser deduzida. Há efeitos deliberadamente narrativos e parâmetros incompletos. C51780–51782 distingue invocações opcionais de truques da tradução futura. |
| P03 — equipamentos | **Parcial** | C52486–53717 contém muito mais que um modelo vazio: dados, atributos, mãos, alcance, propriedades, escudos, consumíveis e inventário. C53686 deixa expressamente sem preços, pesos individuais de todas as armas, capacidade de munição de todos os modelos e crafting completo. Armaduras antigas devem ceder à revisão C62796. |
| P04 — auditoria 1–20 | **Fonte recuperada; fechar ausência documental** | Recuperados §3 e originais C63437–64141 permitem associar perguntas às respostas. Isso não fecha as Q08 nem resolve políticas não perguntadas. O item11 rejeita dano HP no tick que zera energia; não aprova sozinho toda a proposta sobre múltiplos sóis. |
| P05 — elegibilidade de descanso | **Aberta na política automática** | C62875/C63070/C63171 e C64125/C64137 confirmam cronologia e configuração individual. Não estabelecem uma tabela universal de vigília/interrupção que substitua aprovação do mestre. Não voltar a perguntar se cada participante tem suas condições. |
| P06 — ledger e alocação de cura | **Parcial** | C64121 aprova registrar se a parcela pode ser curada naquela instância; C63716 exclui dívida de overkill. Priorizar a parcela mais barata em C63714 é sugestão, não resposta explícita específica. Ordem de alocação mista, corte de cura, expiração e teto ainda precisam de definição nos casos não cobertos. |
| P07 — Trwanie/teto permanente | **Parcial; caso central continua aberto** | C64120 fecha congelamento absoluto; C64202–64217 detalha danos registrados e cura descartada. N/K já incorporam isso. Não há resolução autoral encontrada para término com máximo permanentemente menor, prioridade de reconciliação e cada lesão diferida. |
| P08 — sol | **Parcial** | C63718–63743 + resposta C64122 fecha positivo→zero sem dano HP no mesmo tick. Sombra, nebulosidade, multiplicidade e ordem em turno extra não ficam todos resolvidos pelo “nope”. Escuridão e Controlar o Clima possuem propostas ambientais úteis, não política completa universal. |
| P09 — unidades e turnos extras | **Parcial** | C64124 confirma que turno não é rodada global. Há proposta de manutenção Vox no início do turno do conjurador (C51550) e regeneração automática ligada ao início do turno (C60010). Isso não resolve extra-turno, Arcos e colisões de agendas; não generalizar a todos os poderes raciais. |
| P10 — recitação | **Parcial** | C64126 permite tentativa se couber no tempo ficcional; pacote atual preserva janela real do evento, não timeout de navegador. C34124 fecha encantamento como investimento sem custo extra; CJ05 recupera exceção de ação. Erro deliberado, troca de Máscara durante execução e política completa de interrupção/retomada permanecem sem resposta específica. |
| P11 — vínculos/Retomada | **Parcial com regra importante já respondida** | C6735/C7307: manifestação comum já usada não pode ser vetada depois, durante vínculo; Liberação precisa de consentimento em cada ativação. C64127: efeitos geralmente encerram na Retomada, independentes conforme definição. Revogação durante Liberação ativa e reutilização de maestria entre vínculos continuam abertas. |
| P12 — fichas individuais | **Parcial** | Há descrições e revisões, mas caderno §12 mantém fichas/valores individuais em desenvolvimento. Não atribuir a toda técnica uma ficha pronta por haver lore. Catálogos gerais não substituem os valores particulares nem autorizam copiar números de personagens históricos. |
| P13 — Expansão/lesão | **Parcial** | C54424–54463 fornece tabela 0/5/10/20/40/80/100% e intervalos após a 1ª/2ª/3ª de 2/4/8 rodadas. A indexação de `2^n` não precisa ser perguntada de novo como se faltasse exemplo. Gatilho da lesão na abertura, sucesso/efeito da abertura lesionada e turnos extras ainda precisam de definição; valores permanecem experimentais. |
| P14 — XP/maestria/crit | **Parcial; há propostas incompatíveis para reconciliar** | C19205 aprova progresso percentual e que nível não determine velocidade; C19565 escolhe somar 5% por patamar relacionado, em vez de maior maestria10%. Compra reseta progresso. Não promover curva antiga100/300/900/2700/8100: a discussão migrou para percentual. XP represado e distribuição em grupo seguem sem política final coerente; N e testes atuais usam XP integral de referência. Crítico ampliado exige acerto, já respondido em C64113. |
| P15 — atributo indisponível | **Princípio resolvido; arbitragem concreta permanece** | C64128 e revisões de Maelgrave confirmam indisponível, sem log(0), investimento preservado. Não perguntar novamente se é indisponível ou atributo numérico0. Ação fisicamente impossível e consequência conceitual particular continuam dependendo do caso/definição, não de nova fórmula universal. |
| P16 — propriedade/escopo | **Parcial** | C63873 e C64128 confirmam retorno de camadas vigentes e indisponibilidade. Tipos/defaults técnicos já existem na04. Interação de escritas concorrentes e escopos conceituais não se resolve com uma lista de nomes de propriedades. |
| P17 — telemetria | **Parcial** | Histórico C65799 em diante contém objetivos e dimensões de métricas; N exige dano prevenido de Hartowanie. Isso não fornece definição operacional completa de kill/assist/reflexão ou atribuição de prevenido entre fontes. Sem crédito inventado para dano não rolado. |
| P18 — geometria | **Decisão técnica local já documentada; conteúdo excepcional aberto** | ADR0008 e código06 são a referência concreta para geometria/precisão. Recuperação não os substitui por um desenho histórico. Novos volumes/portais/barreiras precisam dos parâmetros da própria capacidade, sem reabrir tudo nem simular física completa. |
| P19 — utility AI | **Ainda configuração/engenharia futura** | Há objetivos de controlador comum e planejamento em C64809/C65464, não pesos finais validados. Não iniciar bots nem pedir ao dono “regra de RPG” para cada escolha de implementação. |
| P20 — gerador | **Ainda configuração futura** | C23818 confirma interesse em randomização de NPCs; isso não aprova allowlists, faixas atuais e exceções secretas. Não ressuscitar a escala energética antiga junto de reforço ativo descartado. Sem geração nesta tarefa/fase08. |
| P21 — stack/hospedagem | **Parcial técnica; implantação aberta** | Arquitetura local00–07 existe. Históricos são objetivos, não medição de capacidade nem contratação autorizada. Não reabrir stack estável por proposta histórica; hosting/escala/publicação continuam fora do escopo. |
| P22 — balanceamento | **Aberta como validação** | Arquivos se intitulam experimentais; C46607 e C67537 deixam playtest explícito. Recuperar 195 efeitos não é provar balanceamento. Valores aprovados como baseline podem ser versionados futuramente sem se tornarem cânone imutável. |
| P23 — percepção/NA/planos/alma | **Parcial** | C22922 recupera ±2 níveis e leitura aprofundada em−2; segredo e solicitação de informação continuam. C73878/C73996/C74203 fecham origem/elegibilidade Avatar e exame periódico como lore. Bordas de detecção, acesso ao exame, janela de alma/morte e operação entre planos não ficam numericamente completas. Não automatizar cosmologia. |
| P24 — reforço passivo | **Parcial; não reintroduzir reforço ativo** | C24631 reconhece retroalimentação; C59750/C64058 e N retiram reforço ativo. Janela e apresentação vigentes03 são decisão técnica já registrada; não usar debates antigos de triplicar físico para substituí-las. Detalhes autorais de redistribuição fora desse contrato continuam sem decisão adicional identificada. |
| P25 — Zbrojownia/teleporte | **Aberta nas exceções** | Catálogo Vox limita portais/teleportes a espaços compatíveis e diferencia técnicas; isso não determina Eco da arma divina nem atravessar toda barreira excepcional. A exclusão de Eco para Vox é fechada e não depende de P25. |

Nenhuma linha desta tabela altera o estado oficial de P01–P25 nos arquivos normativos. Ela indica o que deve ser atualizado numa futura consolidação autorizada.

## Resultado para Q08-01–Q08-22

| Questão do plano | O que retirar/reduzir da pergunta | O que ainda bloqueia o caso |
|---|---|---|
| Q08-01 | Não pedir novamente195 talentos/107 descrições. `5+2*(N−1)` foi escolha explícita C34120; truques ocupam slots e não gastam energia (C34122). | Resolver divergência documental de slots, classificar maturidade de cada ficha e confirmar composições experimentais; idioma/anexos separados. Não tratar a escolha dos slots como pergunta inédita. |
| Q08-02 | Tentativa reativa e exigência de tempo suficiente já são permitidas; não pedir regra de fala em segundos reais. | Duração ficcional validada por encantamento/gatilho e fronteira do evento, quando ausentes. C64126 não fornece tabela de janelas para todo gatilho. |
| Q08-03 | Recitação é investimento, não aumento de custo; dano por si não interrompe; CJ05 pode trocar principal por movimento; Silêncio não impede Vox conhecido instantâneo. | Máscara durante recitação, erro deliberado, retomada/cancelamento e ações já consumidas. Exceção de talento precisa de implementação, não invenção. |
| Q08-04 | Vox/Strahl/ambiente puro sem Eco já confirmado. Clarividência59 não é a técnica excepcional. | Zbrojownia continua precisando de política específica, sem reabrir exclusão de Vox. |
| Q08-05 | Uma alma/um estoque com propriedades raciais, sem duas barras e sem buff de forma, já está definido. | Identificar definições de acesso por capacidade. Representação de metadados é engenharia; não exigir do dono percentuais de mistura que ele não criou. |
| Q08-06 | Tempos3/6/10 e duas capacidades≤500 em Aceitação fora da forma foram aceitos **para playtest** em C46606–46607; não perguntar se a proposta sequer foi aceita. | Instante de débito, extra-turno e estados que suspendem/consomem tempo; aprovação individual do descanso existente. |
| Q08-07 | Strahl ref5000, fórmula e exemplo, variante não é simples slider, já definidos. DM03 e DM04 foram recuperados. | Elegibilidade exata por estado e déficit maior que HP atual; composição dos talentos com referência/ceil. Não confundir permitir disparar antes da queda com regra universal para qualquer usuário. |
| Q08-08 | Sacrifício é custo e disparo precede queda; não voltar a pedir isso. DM03 é desconto explícito de custo, não resistência a dano. | Pagamento sob Trwanie, interrupções e compromisso de custo/disparo nas combinações ainda não especificadas. |
| Q08-09 | Há tabela por rank e proposta de reconstrução demoníaca C43050/C42947; custo divino3× e proibição solar já definidos. Não pedir tabela como inexistente. | Validação do baseline histórico, significado/base de Eref e composição de reconstrução/cura mista; classificação por origem divina, não todo Radiante. |
| Q08-10 | Tick positivo→zero sem HP já respondido. Efeitos ambientais de Escuridão/Clima dão exemplos de proteção por incidência. | Ordem, sombra parcial/nuvens/múltiplas fontes/extra-turno continuam sem política completa. |
| Q08-11 | Alvo da corrosão é deusa;45%/22,5%, instâncias independentes e não recursivas foram confirmados/corrigidos. | Base em overkill, agenda, distribuição fracionária e mudança de forma com instância já criada. |
| Q08-12 | Congelar HP absoluto, descartar cura/Eco e registrar danos separados sem nova mitigação já respondido; não pedir esse núcleo de novo. | Máximo permanentemente alterado no fim e ordem de reconciliação/lesões; permanece P07. |
| Q08-13 | Hartowanie é pessoal e ajuda da alma é narrativa, sem segundo saldo operacional (C11129). Caso comum tem usuário como pagador. | Não foi encontrada exceção de terceiro pagador: **não transformar hipótese de engenharia em pergunta obrigatória ao dono**. Só reabrir se surgir capacidade autoral que a exija. |
| Q08-14 | Bonus/ref200/upkeep100 ou75 Expert já estão fechados; manutenção não gera acúmulo. Existe proposta de agenda Vox no início do turno. | Instante da primeira manutenção de Hartowanie, proteção ativa, falha de pagamento e perda de acesso em fronteiras concorrentes. Não transplantar agenda de Vox como resposta racial definitiva. |
| Q08-15 | HPmax vigente e limiar estrito por impacto não precisam de redefinição aritmética. HP atual congelado não implica máximo congelado. | Prioridade entre impacto, fim/expiração, mudança de CON e reconciliação ainda não fechada. |
| Q08-16 | DV11 e DV12 recuperam modificadores específicos de Doskonałość; EN13/CJ11 também existem. Expert de Hartowanie ref75 antes dos demais fatores já definido. | Composição/alcance das amplificações, sobretaxa15% de DV11 versus sobrecarga geral, aplicação de DV12 e ponto de leitura da ativação. |
| Q08-17 | Separar impacto/residual/custo e danozero≠miss já é norma. Não pedir novamente se sangramento ou sacrifício recebem Hartowanie. | Métrica de prevenido atribuída por fonte/kill/assist/reflexão e classificação particular de efeitos ambíguos. Proveniência tipada em si é engenharia. |
| Q08-18 | Veto de manifestação comum já usada está respondido negativamente; cada Liberação exige consentimento. Efeito dependente geralmente encerra na Retomada; independente segue definição. | Revogação durante Liberação ativa e continuidade de maestria do portador entre vínculos, sem copiar a da alma. |
| Q08-19 | Exemplo explícito após1ª=2,2ª=4,3ª=8 resolve indexação da proposta de cooldown; cura neurológica não reinicia contador/CD. | Momento da rolagem/efeito da lesão na abertura, usos extras/turnos extras e validação experimental. Não pedir outra vez se descanso cura lesão. |
| Q08-20 | Descrições raciais, Rozbicie falha25% e limite contra efeitos conceituais têm fonte; não pedir o arsenal como totalmente ausente. | Habilitar só fichas suficientemente precisas; barreira/teleporte/reflexão excepcionais e parâmetros individuais sem regra continuam bloqueados. |
| Q08-21 | Indisponível, transferência≠cópia, independência de fichas e arbitragem conceitual já estão definidos. | Escopos/conflitos particulares e janela de alma/morte; não criar simulador causal ou comportamento universal de propriedade apagada. |
| Q08-22 | Origem mortal/elegibilidade, condição≠raça/classe, aquisição possível após nascimento e ausência de bônus/grant automático já constam no plano e têm fontes independentes. Exames são periódicos, não descoberta automática pelo NA. | Indivíduos/instantes concedidos, idade/periodicidade concreta do exame quando necessária e quem conhece condição/aspecto. Esses dados não serão inventados por importador. |

## Contradições e impacto nas fases existentes

| Achado / fontes | Norma, plano ou implementação confrontada | Conclusão e revisão necessária, somente após autorização |
|---|---|---|
| **Classe preservada após perda de Relíquia.** C19570 é decisão própria direta; C19892 aprova a solução de classe/desenvolvimento permanentes e teto circunstancial. | N§1 e A007 admitem recalcular classe por acesso; [SheetRules.Class/Cap][sheet-rules] é derivado de `ManagedAccess`/flags, e [SheetTests][sheet-tests] espera `Martial` após perda. | **Divergência confirmada com decisão explícita recuperada.** Revisar02/04 e projeções07: separar classe histórica, acesso atual e teto circunstancial. Não basta tornar classe permanente sem preservar bloqueio de avanço quando falta acesso. Não mudar nesta tarefa. Isso não é uma decisão nova posterior à07: é informação anterior omitida/consolidada de outro modo. |
| **Sobrecarga por manifestação.** C22876–22889 descreve contador próprio de A e B; C22898 aprova tudo. EN14 depende dessa distinção. C63617 detalha eventos mas não revoga explicitamente a individualidade. | N§4 usa linguagem genérica e a03 implementa `ResourceState.Overload` e `PaidThisRound` únicos por ficha; [EnergyRules.Pay][energy] e [ResourceTime][time] usam esses valores em todos os usos. | **Divergência com a regra individual recuperada.** Revisar03 e integrações05/07 antes de automação que alterne poderes. Exemplo sA=2,sB=0 a controle80/ref100: B deve ser avaliado sem acumular os usos de A; contador único cobra188 em vez de125. Reconciliar redação normativa, preservando rodadas globais e recibos. |
| **Consentimento não é veto perpétuo a manifestação comum aprendida.** C6735/C7307 fecha a distinção de Liberação. | [AssetEngine.RecordManifestation][asset-engine] exige `bond.Consent` para origem `RelicId` mesmo fora de Liberação; modelo não demonstra histórico de primeiro uso por portador/vínculo. | **Revisão04 para o fluxo automatizado/manual que represente essa regra.** `TechniqueAccess` não exigir consentimento não corrige a recusa posterior do registro. Manter consentimento a cada Liberação; revogação ativa ainda é outra pergunta. Não remover guard indiscriminadamente. |
| **Slots de truques.** C34107 pergunta duas coisas; C34122 responde sim aos espaços e não ao custo. | K§3 diz “truque sem amp/slots/custo”; plano tratava fórmula5+2 como não aprovada. | Corrigir futuramente K e plano: truque ocupa slot, é gratuito e sem amp. Desbloqueia especificação de L03, sem exigir alteração imediata de03 porque ainda não há aprendizado automático de Vox. |
| **Fonte disponível≠ausente.** Recuperados §§1–3. | P01/P02/P04, K§2 e trechos do plano ainda afirmam não recuperação. | Atualização documental futura, preservando “experimental/incompleto para execução”. Não substituir o erro antigo por “tudo pronto”. |
| **DM03 reduz custo vital em20%; DM04 aumenta energia/dano em50%.** | R001 e `EnergyRules.Pay` são baseline sem talentos; fórmula atual não representa desconto vital nem referência original separada de modificada. | Não alterar R001 de45% para36% globalmente. Criar futuramente caso com talento e definir composição/ceil. Ausência desses efeitos hoje é lacuna de catálogo/executor, não bug no caso sem talentos aprovado03. |
| **Múltiplos tipos elementais.** Vox usa fogo, gelo, elétrico, ácido, psíquico, sonoro e impacto. | [DamageType][combat-domain] só contém Physical/Solar/Cursed/Radiant/Primordial/Other; [ApplyDamage][attack] mapeia ao ledger Solar/Cursed e demais Conventional. | Lacuna05 para importar afinidades por tipo e origem divina de regeneração. Colocar tudo em `Other` perde regras. Separar natureza/origem e tipo; Radiante não implica divino. Evolução compatível/versionada, sem refazer combate. |
| **Pré-requisitos não são só IDs de talentos.** Exemplos DM01 “Strahl aprendido”, EN10/EN11 “Sobrenatural”, DV01 “Zbrojownia”. | [TalentDefinition][sheets] tem `Prerequisites:string[]`; [SheetCatalog.ValidateTalents][sheet-catalog] resolve todos como IDs do catálogo; [AcquireTalent][sheet-rules] só checa aquisição, nível e publicação. | Lacuna02 para predicados de capacidade/classe/estado/conhecimento e visibilidade autorizada. Não cadastrar “Sobrenatural” como talento falso nem ignorar a coluna textual. Não marcar195 efeitos automáticos como Verified só porque o grafo passou. |
| **Efeitos de talentos e janela de uso.** CJ05, DF15, MB20, EN14 etc. | `TalentEffectKind` atual só Manual/AttributeBudgetPotential; usos existentes têm curto/longo, sem dispatcher geral de efeitos/“uma vez por cena”. | Infraestrutura02/03/05/06 deve evoluir por operações verificadas de L01 e adaptadores, preservando04 e07. Catálogo recuperado não contém195 executores. DF15 recupera reação após Aparo, não autoriza reagir ao contra-ataque. |
| **Agenda Vox proposta no início do turno do conjurador.** Recuperados linha789/C51550. | TimedResourceEffect da03 trabalha segundos/intervalo genérico; plano mantém primeira manutenção de Hartowanie aberta. | Não há contradição automática: relógio genérico suporta infraestrutura, mas falta adaptador de gatilho. Não declarar agenda racial resolvida por proposta de Vox nem usar10s como sinônimo de turno. |
| **“Não gerar” sobrecarga não significa necessariamente “não sofrer” a acumulada.** C30700–30702. | Políticas têm `Maintenance` e `SurchargeApplies` separados; fórmula pode usar contador mesmo sem incrementá-lo. | Não eliminar sobretaxa de manutenção universalmente sem definição. Revisar composição de políticas, não interpretar uma frase de forma mais ampla que a resposta do dono. |
| **Curva/percentual de aprendizado.** C19205 e C19565 mudam direção da proposta antiga. | N§1/A009 e implementação usam concessão integral de XP e curva configurada; P14 já está aberta. | Revisão02 potencialmente necessária ao fechar fórmula, mas não trocar agora por curva antiga fixa. “Integral para cada maestria” define não dividir entre maestrias, não resolve unidade/escala final. |
| **Versões antigas de armadura/corrosão/regen.** C52992 e C45579 são anteriores a C62796/C45606/C54658. | Norma e05 já têm armadura100/75/50/0, pesada50%CON, corrosão na deusa e mitigações atuais. | Conservar correções atuais. Não importar armadura média100%VEL, corrosão30% ou direção invertida por existirem nas tabelas históricas. |
| **Liberação e Escrita de Maelgrave.** Caderno §12 identifica proposta C31165 divergindo de C6. | K§7 e04 preservam Escrita selada e consequência conceitual manual. | Divergência histórica de P12/P16, sem decisão inequívoca suficiente para habilitar Escrita. Preservar o acesso efetivo documentado; não promover a proposta de Liberação como revogação automática do selo. Não exige mudar04 nesta análise. |
| **Regras complementares propostas e texto assertivo de assistente.** Recuperados §06G. | Arquivo usa “regra proposta”; histórico é majoritariamente construção do Leozão antes de aceite/playtest. | Não promover toda frase “quero” do assistente a vontade do dono. Conferir fonte/aprovação por lote. Ex.: sobreposição de bônus, janela de manutenção e custo de anatomia podem ser candidatas a baseline, não solução automática de toda Q08. |
| **Artefatos de renderização não são especificação executável.** Cadernos contêm laboratórios e exemplos. | C68137/planos podem ser textos colados, e gráficos usam arredondamentos/arrays ilustrativos. | Não importar JavaScript/JSX do histórico, copiar fórmula de um gráfico ou executar script do catálogo. A regra vem da decisão e de sua descrição, não de uma animação. |

### Escopo das revisões por fase

| Fase | Avaliação documental |
|---|---|
| 00 | Contratos de autoridade, transação, números e versionamento permanecem compatíveis. Nenhuma decisão recuperada exige reconstruir a fundação. |
| 01 | Separação de fichas, segredo/404, concessão de acesso e revogação continuam confirmadas pela auditoria. Novos estados/catálogos exigem projeções adequadas, sem mudança de princípio. |
| 02 | Revisão concreta de classe histórica/acesso/teto; requisitos e efeitos de talento precisam de tipos adicionais. Progressão de maestria só após fechamentoP14. Avatar já tem flag/teto, mas aquisição/elegibilidade seguem lacunas declaradas no plano. |
| 03 | Revisão concreta de sobrecarga por manifestação; custos compostos, gatilhos de manutenção e buffs de recuperação por talento são extensões futuras. P05/P06 não devem receber fallback novo. |
| 04 | Revisão concreta de consentimento comum versus Liberação e aprendizado por portador; importar definições somente depois de resolver os gates. Identidade/revisões/Retomada/integridade vigente continuam úteis. |
| 05 | Afinidades elementais/origem e ligação dos talentos/manifestações são extensão necessária; matemática genérica de Hartowanie continua correta no escopo existente. Preservar escudo disponível e ausência de reação a contra-ataque. |
| 06 | Talentos de movimento e construções Vox requerem adaptadores, não novo pathfinder. Preservar correções de caminho0, oportunidade pelo golpe que disparou a janela, parada parcial legal e dois corpos no arrasto. |
| 07 | Nova aquisição/classe, contadores, consentimento e agendas devem entrar em snapshot/correção/invalidação/projeção. Recuperação não autoriza contornar fronteiras seguras ou expor conteúdo secreto. |

As revisões acima são achados para trabalho futuro autorizado. Testes verdes anteriores podem consolidar um comportamento que diverge da decisão recuperada; preservam a evidência de execução, mas não resolvem essa divergência de regra.

## Completude dos catálogos

### Talentos

Conferência independente das tabelas Markdown: **195 linhas,195 IDs únicos, referências ID existentes e zero ciclos**. Foram visitados195 nós no grafo. Contagem: Marcial63 (D15,I12,A12,C12,T12), Defensiva20, Mobilidade20, Energética20, Conjuração20, Mental20, Demoníaca12, Divina12 e Especial8. A soma é195; nenhuma categoria ausente.

Cada entrada tem nome, descrição de efeito, pré-requisito textual e referência C. Isso fecha a recuperação de P01. A checagem de grafo considera apenas tokens de ID: não certifica condições como “Strahl aprendido”, compatibilidade racial, Sobrenatural ou validade narrativa. Também não avalia balanceamento nem aprovação final de cada efeito.

Antes da importação futura:

1. Manter ID original, fonte/linha, revisão e status de maturidade; mapear nomes antigos como “vazão” sem substituir o significado. Preservar texto original e interpretação aprovada em campos distintos.
2. Converter requisitos externos em predicados conhecidos e autorizados. Não gerar árvore racial secreta no cliente só para escondê-la visualmente. Diferenciar conhecimento do jogador de elegibilidade real da ficha.
3. Tipar efeitos de ação, custo, sobretaxa, defesa, cooldown, gatilho, movimento, integridade, condição e aprendizado. Declarar ordem de composição e alcance. Efeitos não suportados permanecem manuais/indisponíveis para automação.
4. Resolver combos concretos: DM03/DM04; EN13/CJ11; DV11/DV12 e Doskonałość; descontos versus amplificação; EN14 e contador individual. Validar duração de “próximo ataque”, “uma vez por turno/cena/descanso” e reação recuperada.
5. Aplicar custo padrão1/orçamento4N conforme norma, sem fabricar nível mínimo para cada nó; metadados obrigatórios do importador devem distinguir default técnico autorizado de requisito autoral inexistente.
6. Separar importação estrutural de habilitação. Hoje `Verified/Public` não prova executor implementado; aquisição manual não deve anunciar benefício automático inexistente. Cada operação precisa de teste específico e visão autorizada.

Exemplo recuperado que não pode ser apagado por regra genérica: DM03 reduz20% do sacrifício vital. Com HPmax1000, o caso baseline450 passa a360 com o talento, antes de discutir outros fatores. Isso é desconto de custo, não mitigação defensiva. Com DM04 junto, ainda é preciso definir qual referência permanece no denominador e onde arredondar; não dar um resultado canônico sem fechar essa composição.

### Vox

Conferência independente do Markdown: seis fichas em seções próprias e101 entradas em tabelas somam **107 números únicos,1–107, sem lacunas/duplicatas**. Os nomes do índice recuperado conferem com os IDs correspondentes do índice atual. Distribuição: graus9/8/7/6/5/4/3/2/1/0 têm6/6/4/5/10/12/20/16/14/14 entradas. Grau0 convencional/truque não se confunde com **Vox 0**, fenômeno inédito individual.

O material fornece mais do que resumos de nomes: dados, alcances/áreas, alvos, duração, resistências e exceções, incluindo Aprisionamento, Polimorfia, cura/anatomia, portais, Contramagia/Dissipar e múltiplos projéteis. A especificação genérica é recuperável: custo/INT por grau, ação principal e instantâneo como defaults explícitos, maestria e CD comuns, sem Eco/concentração universal. Exceções individuais prevalecem.

Ainda não é107 fichas executáveis fechadas:

- Texto integral dos encantamentos é um artefato separado. Os arquivos recuperados apontam para outro documento/chat; o pacote atual afirma ter grimório PT. É necessário conferir correspondência ID/versão/texto daquele artefato antes de uma importação, sem declarar Celestial traduzido. A extensão em palavras de C51769 não fornece duração ficcional exata.
- Polimorfia não fornece uma tabela universal de formas/atributos. Portal/Teleporte dependem de destino conhecido/compatível e topologia. Clima, Sonho, memória, investigação e efeitos absolutos mantêm arbitragem. Não inventar malha meteorológica, transformação racial ou IA onisciente para “completar” as fichas.
- Dano misto de Chuva de Meteoros/Tempestade Glacial precisa de distribuição explícita entre tipos se afinidades diferirem. Mísseis Mágicos separa acertos e distribui dados de maestria entre projéteis; não multiplicar o bônus por projétil nem fundir impactos no limiar de Hartowanie sem definição do agrupamento.
- Regeneração15 traz proposta de custos anatômicos100/200/400/600/800 e execução1min. Não confundir com tabela percentual de regeneração demoníaca ou fechar P06/P13 por isso.
- Glifo55 cobra os dois custos na criação; precisa de política tipada para distinguir preparação de posterior disparo e evitar dupla cobrança. Contramagia44/Dissipar45 têm penalidade por grau e limites contra inatas/Relíquias/raciais; não são dispel universal.
- “Construção”, “dependente” e “independente”, manutenção inicial/adicional, testes repetidos e sobreposição devem ser preservados por ficha. A regra de §06G se intitula proposta e não fecha toda combinação de talento/Trwanie/extra-turno.
- Catálogo e motor precisam preservar tipo elemental e origem divina separadamente. O uso de Radiante em Vox não pode tornar toda ferida3× mais cara para regeneração demoníaca.

A importação futura deve distinguir: texto/fonte recuperados; baseline autoral aceito para teste; parâmetros completos; executor suportado; acesso/conhecimento; habilidade habilitada. Falha em um desses níveis impede habilitação automática/geração, sem inventar conteúdo.

### Auditoria geral

As20 perguntas e respostas estão recuperadas com contexto consultável no HTML. Grande parte já se refletiu nas normas e no código: empate/crítico, imunidade antes de bloqueio, não reagir a contra-ataque, limite simultâneo, Eco sem crédito futuro, Trwanie, cura restrita, rodada global, descanso individual, Retomada, indisponível, revisão por encontro e fichas separadas.

Não há uma “nova auditoria aprovada da08” nesse material. P04 pode deixar de dizer que o original não foi localizado; Q08 continuam classificadas individualmente acima. Resposta curta não autoriza extrapolar multiplicidade solar, ordem de cura ou revogação de consentimento.

## Decisões remanescentes para o dono, sem repetir o que já foi respondido

Não é necessário responder tudo agora. A tabela delimita perguntas que afetam um lote futuro; decisões já encontradas foram retiradas. Escolha de DTO, parser, nomes internos, checkpoints e arquitetura não são novas perguntas de game design.

| Grupo | Pergunta residual concreta | Onde bloqueia |
|---|---|---|
| D01 — aprovação experimental | Quais baselines recuperadas podem ser habilitadas no primeiro playtest, especialmente tabelas de regeneração e combos ainda sem composição? Aprovação estrutural do conjunto não precisa tornar195 efeitos definitivos. | L00/L11 e capacidade correspondente. Não é pedido para reenviar os catálogos. |
| D02 — recitação | Para gatilhos sem janela definida, qual duração ficcional está disponível e como medir o encantamento? Máscara/silêncio/queda durante recitação encerram ou permitem retomar, e quais ações já consumidas permanecem? Qual consequência de erro deliberado? | P10,Q08-02/03,L03. Sem timeout humano real. |
| D03 — Ascensão | Em que fronteira é debitado o orçamento3/6/10, inclusive em turno extra/inconsciente? | P09,Q08-06,L02. Não perguntar de novo pelos3/6/10 ou≤500 em Aceitação: já aceitos para playtest. |
| D04 — Strahl | Quais estados permitem custo vital? Como proceder se HP disponível é menor que o sacrifício ou se Trwanie está ativo? Como compor DM03/DM04 com a referência original, déficit e ceil? | Q08-07/08,L04/L06. Disparo antes da queda e custo não defensável já definidos. |
| D05 — cura/regen | Qual a base exata de Eref e ordem de alocação das parcelas mistas/divinas/cortes de cura? Quais custos de anatomia e modificadores combinam em cada via? | P06,Q08-09,L07. Solar inelegível e divino3× já definidos. |
| D06 — sol/corrosão | Qual agenda em extra-turno e prioridade com fim de forma/upkeep/recuperação? Como tratar sombra parcial/múltiplas fontes? Na corrosão, qual base de overkill e como distribuir22,5 pelos ticks? | P08/P09,Q08-10/11,L07. Sem perguntar novamente se o tick que zera energia causa HP. |
| D07 — Trwanie | Como terminar com HPmax permanentemente diferente, em que ordem reconciliar cada impacto e lesão e como resolver a coincidência com mudança de CON/expiração? | P07,Q08-12/15,L06. Congelamento/cura descartada/não remitigação já definidos. |
| D08 — Hartowanie/Doskonałość | Quando vence a primeira manutenção racial e quando a proteção cessa por falta de pagamento/acesso? Quais benefícios Doskonałość amplifica e como se combinam DV11/DV12/EN13 com custos, controle e upkeep? | Q08-14/16,L05/L09. Sem pergunta hipotética obrigatória sobre terceiro pagador. |
| D09 — vínculos | Que efeito tem retirar consentimento de uma Liberação já ativa? A maestria própria do portador continua em quais novos vínculos? | P11,Q08-18,L08. Veto de manifestação comum já usada e consentimento de cada Liberação não estão abertos. |
| D10 — Expansão | A lesão é sorteada em qual ponto da abertura, e a abertura lesionada chega a produzir efeito? Como usos extras se relacionam com os calendários? | P13,Q08-19,L08. Contador/CD/lesão separados e2/4/8 já documentados como baseline. |
| D11 — progressão | Qual fórmula percentual final de aprendizado, referência no hardcap e concessão em grupo/XP geral no teto devem coexistir? Como compõe bônus de maestrias relacionadas e talentos sem reaproveitar curva descartada? | P14, revisão02. Não reabrir classe preservada ou aprendizagem sem penalização automática por nível. |
| D12 — exceções e conhecimento | Quais propriedades/volumes/barreiras excepcionais têm efeito computável aprovado? Zbrojownia permite Eco em que definição? Quem pode conhecer Avatar/aspecto e quais instantes/indivíduos foram concedidos? | P15/P16/P23/P25,Q08-20/21/22,L09/L10. Casos narrativos continuam manuais. |
| D13 — métricas e dados faltantes | Quando essas funções forem autorizadas: qual crédito de kill/assist/reflexão e atribuição de dano prevenido por fonte? Quais pesos/preços/capacidades de munição autorais preencher? | P03/P17, importação/relatórios pertinentes. Não bloqueia todos os lotes da08. |

Classe preservada, sobrecarga individual e slots de truques devem entrar numa futura reconciliação documental com as fontes acima, **sem devolver ao dono as mesmas perguntas como se nunca tivessem sido respondidas**. Se houver decisão explícita posterior revogando alguma delas, será necessário confrontá-la; uma síntese do assistente ou o plano colado não bastam como revogação.

## Encaminhamento documental e parada

Em futura rodada expressamente autorizada, atualizar P01/P02/P04 e a avaliação de completude; corrigir a divergência de slots e esclarecer classe/sobrecarga/consentimento nas normas; revisar somente as partes afetadas das Q08 e dos gates. Preservar o plano em `3a2bb8a` como base histórica e registrar a revisão. Importação estruturada só depois dessa reconciliação, com dry-run e diferenças concretas para QA.

Para implementação futura, os casos que merecem regressão específica são: perda de Relíquia sem troca de classe e sem avanço indevido; alternância A/B com sobrecarga independente; manifestação comum já usada versus Liberação negada; slots de truques; DM03/DM04 sem alterar R001 sem talentos; dano elemental/origem divina; requisitos não-ID e segredo racial. Cada caso deve passar por prévia→confirmação→persistência/projeção, pausa, reconexão, concorrência, versões imutáveis e correção segura. Não foram criados ou executados testes para isso nesta tarefa.

**Entrega atual: somente este relatório.** Normas, planejamento `3a2bb8a`, fontes recuperadas, código, testes e banco permanecem sem alteração. Nenhum GO de implementação está implícito na recuperação dos arquivos ou nas decisões de lore. Parar para revisão do relatório; sem push/deploy.

[caderno]: <C:/Users/Gustavo/OneDrive - Insper - Instituto de Ensino e Pesquisa/Documents/ChatGPT/Gustavo/Dualidade - Continuidade/Caderno de continuidade.md>
[recuperados]: <C:/Users/Gustavo/OneDrive - Insper - Instituto de Ensino e Pesquisa/Documents/ChatGPT/Gustavo/Dualidade - Continuidade/Catalogos recuperados.md>
[arquivo]: <C:/Users/Gustavo/OneDrive - Insper - Instituto de Ensino e Pesquisa/Documents/ChatGPT/Gustavo/Dualidade - Continuidade/Arquivo do mestre.html>
[normas]: ../Dualidade_Codex/01_REGRAS_NORMATIVAS.md
[pendencias]: ../Dualidade_Codex/02_DECISOES_PENDENTES.md
[catalogo]: ../Dualidade_Codex/04_CATALOGO_E_IMPORTACAO.md
[contrato]: ../Dualidade_Codex/00_CONTRATO_E_ROADMAP.md
[matriz]: ../Dualidade_Codex/03_MATRIZ_DE_TESTES.md
[fase]: ../Dualidade_Codex/fases/08_sobrenatural.md
[plano]: planejamento-fase-08.md
[sheet-rules]: ../src/Dualidade.Rules/SheetRules.cs
[sheet-tests]: ../src/Dualidade.Tests/SheetTests.cs
[energy]: ../src/Dualidade.Rules/EnergyRules.cs
[time]: ../src/Dualidade.Rules/ResourceTime.cs
[asset-engine]: ../src/Dualidade.Rules/AssetEngine.cs
[combat-domain]: ../src/Dualidade.Domain/Combat.cs
[attack]: ../src/Dualidade.Rules/CombatAttackResolution.cs
[sheets]: ../src/Dualidade.Domain/Sheets.cs
[sheet-catalog]: ../src/Dualidade.Rules/SheetCatalog.cs
