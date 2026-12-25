# Fase 09 — Registro consolidado de decisões

**21/12/2026 | 18/18 blocos aprovados pelo diretor | Preparação documental, sem GO de código.**

Este registro consolida as respostas do Gustavo aos blocos P01–P18 na conversa de planejamento de 21/12/2026. As IDs D09-001–230 correspondem às IDs D09-01–230 usadas no chat (zeros adicionais apenas para ordenação); 231–233 registram as três respostas finais do P18. Não são 233 alterações de código independentes. Exemplos do chat não são defaults, cânone ou evidência de testes. A especificação complementar em `02-contratos.md` resolve detalhes de integração e identifica pontos ainda não fechados; `03-entregas-e-qa.md` mapeia entregas e critérios. As decisões novas prevalecem apenas nos pontos explicitamente aprovados, sem apagar normas ou histórico da F08.

Formato: ID | decisão aprovada (síntese operacional). Correções da Dot e esclarecimentos transversais estão no final. Nenhuma concessão excepcional pode ser inventada pelo gerador.

## P01 — Filosofia e modalidades (G09-00/01/08/09/12)
- D09-001 | Gerar qualquer NPC, inclusive importante. Não gerar ficha de player pelo fluxo ordinário; exceção: ápice temporário de Ressurgimento. Laboratório poderá copiar players, sem modificar cânone.
- D09-002 | Modalidades automática, assistida, ápice e experimental futura; exploração autoral usa o mesmo núcleo ordinário.
- D09-003 | Campos atribuíveis fixos, em faixa, automáticos ou preservados; derivados não são sorteáveis.
- D09-004 | Um algoritmo ordinário parametrizável por qualidade, coerência e especialização; sem LLM ou simulação massiva de combate.
- D09-005 | Arquétipo mecânico independente de comportamento, sem correlação obrigatória.
- D09-006 | Batches e variabilidade global e por categoria.
- D09-007 | NA atribuído pelo mestre, nunca derivado automaticamente da ficha; IP separado aprovado posteriormente.
- D09-008 | Edição autoral livre da prévia; persistidos sujeitos aos mecanismos administrativos e histórico existentes.

## P02 — Identidade, raça, classe e nível (G09-01/02/08)
- D09-009 | Seleção categórica ponderada; todo campo atribuível pode ser fixado ou ter sorteio autorizado.
- D09-010 | Batches probabilísticos por padrão; composição exata opcional, sem substituições silenciosas. Percentuais que não resultam em contagens inteiras exigem política explícita de arredondamento ou contagens, não aproximação escondida.
- D09-011 | Batches compostos por várias receitas independentes.
- D09-012 | Classe condicionada à identidade, técnica e acesso legítimos; humano Sobrenatural exige Relíquia (ou histórico legítimo após perda), demônio/deusa puros necessariamente Sobrenaturais por técnica inata, Profano necessariamente Sobrenatural por técnica inata E Relíquia. Híbridos seguem contrato de acesso. Não inferir classe por Vox convencional/Strahl. Distinguir existência narrativa e executor.
- D09-013 | Criar diretamente no nível solicitado, dentro do cap autorizado, sem simular progressão, inventar Eco ou Avatar. Bloquear contradições antes da geração quando possível.
- D09-014 | Distribuições de nível personalizáveis e aleatórias, dentro de combinações legais.
- D09-015 | Híbridos podem ser criados diretamente em estágios autorizados; Aceitação/Assimilação respeitam condições e escolhas legítimas; não inventar acontecimentos.
- D09-016 | Exploração: gerar, comparar, favoritar, descartar e travar candidatos; sem tornar cânone até confirmação.
- D09-017 | Avatar, Imortal, Profano e primeiro Eco fora do sorteio convencional; apenas configuração autoral explícita e válida.

## P03 — Genética, potencial e estoque (G09-01/02/06)
- D09-018 | Características genéticas não implicam umas às outras; dependências específicas podem ser configuradas em receitas, não impostas universalmente.
- D09-019 | Separar NaturalValue, NaturalBudgetCost e InvestedPoints; concessão avulsa pode ter custo zero se autoral.
- D09-020 | Atributos naturais influenciam distribuição de investimentos e utilidade marginal.
- D09-021 | Potencial sorteado por categorias discretas ponderadas (modelo A), não contínuo; valor fixo autoral válido pode ser granular.
- D09-022 | Biblioteca probabilística reutilizável: fixo, uniforme, normal limitada, lognormal, triangular, discreta ponderada, mistura; parametrização e domínio explícitos.
- D09-023 | Raridades probabilísticas somente entre escolhas legítimas e autorizadas; nenhuma concessão excepcional inventada.
- D09-024 | Presets estatísticos editáveis, sem demografia universal imposta. Leo desenha/calibra estoque; média convencional de referência 10.000 ao nascimento de combatentes sem fatores extraordinários, não mediana universal (fonte histórica recuperada, ver 02-contratos).
- D09-025 | Controle energético começa em categoria 1/50%; evolui somente por condições legítimas, não por sorteio de genética ou nível.
- D09-026 | Sem teto/piso biológico de potencial estabelecido; domínio positivo representável, orçamento computacional válido; não criar limite de lore.
- D09-027 | Atributos naturais extraordinários avulsos (ex. VON 10.000) somente por atribuição individual do mestre, nunca sorteados mesmo como outlier. Construir ao redor da concessão legítima.

## P04 — Arquétipos e especialização (G09-06/09)
- D09-028 | Arquétipo é preferência de construção, não regra absoluta.
- D09-029 | Biblioteca inicial de arquétipos de combate e não combatentes, editável; generalista, brutamontes, duelista, assassino, tanque, protetor, atirador, pugilista, escaramuçador, controlador, conjurador, artilheiro, suporte, investigador, social e personalizado são candidatos.
- D09-030 | Combinação ponderada de arquétipos (pesos sobre preferências, não orçamentos separados).
- D09-031 | Âncoras de build configuráveis (arma, técnica, capacidade ou conjunto).
- D09-032 | Adaptar ao kit real, elegibilidade, acesso e propriedades individuais.
- D09-033 | Coerência, especialização, sinergia, variabilidade e versatilidade parametrizáveis independentemente; esforço separado posteriormente.
- D09-034 | Seleção probabilística ponderada por utilidade, somente entre opções admissíveis; softmax é abordagem aprovada, implementação numérica estável.
- D09-035 | Arquétipos personalizados, reutilizáveis e versionados.
- D09-036 | Sem arquétipo permitido; padrão equilibrado, não caos aleatório.
- D09-037 | Gasto integral obrigatório dos quatro orçamentos convencionais, sem opção de deixar sobra. Sem solução, diagnóstico; não inventar aquisição. Não aplicar essa exigência de novos gastos ao ápice, slots Vox ou fichas existentes fora da geração.

## P05 — Atributos (G09-02/06)
- D09-038 | Distribuição equilibrada por padrão sem arquétipo.
- D09-039 | Referência especializada 65/25/10 (dois primários, dois secundários, dois de menor prioridade), orientação não regra rígida.
- D09-040 | Espectro configurável: 0% 1/3 por grupo, 25% 45/32/23, 50% 55/29/16, 75% 65/25/10, 100% 80/15/5; referências de construção aprovadas, não fórmula de progressão.
- D09-041 | Pesos personalizados por atributo; não limitar a dois por grupo.
- D09-042 | Avaliar MOD e demais efeitos reais, incluindo escalonamento linear, recursos e requisitos.
- D09-043 | Pontos de quebra favorecidos conforme qualidade, sem padronizar todos os NPCs.
- D09-044 | Considerar retorno marginal de naturais extraordinários atribuídos.
- D09-045 | Distribuição proporcional, seguida de refinamento limitado, com mínimos/requisitos/travas e gasto inteiro exato.
- D09-046 | Variabilidade sobre preferências, não sobre orçamento total.
- D09-047 | Mínimos e máximos individuais opcionais; configurações avançadas recolhidas por padrão.
- D09-048 | Especialização extrema (quase todo orçamento em um atributo) possível espontaneamente, muito rara, dentro de receita que permita; não contrariar perfil explicitamente equilibrado ou travas. Frequência a calibrar.

## P06 — Perícias (G09-03/06)
- D09-049 | Agrupamentos semânticos exclusivamente para orientação do gerador; não criam bônus ou categorias normativas.
- D09-050 | Perícia e atributo contextual independentes; não impor vínculo fixo.
- D09-051 | Considerar todas as aplicações mecânicas reais (não ocultar benefícios de Instinto/Reflexos por balanceamento artificial).
- D09-052 | Bônus externos e raciais legítimos não consomem pontos comprados.
- D09-053 | Zero investimento em uma ou várias perícias permitido; distribuição ampla no perfil equilibrado.
- D09-054 | Reutilizar especialização/coerência e demais hiperparâmetros.
- D09-055 | Pesos, fixos, mínimos, máximos e exclusões opcionais.
- D09-056 | Distribuição incremental probabilística e refinamento conjunto; reservar requisitos antes de gastar.
- D09-057 | Especialização máxima permitida (ex. N1 Instinto 10, Reflexos 8); não exigir raridade de extremo de atributos.
- D09-058 | Competências secundárias aleatórias ocasionais, mas só cognitivamente elegíveis; demônio inferior literalmente irracional não aprende Medicina por sorteio. Não inventar limiar universal de INT.

## P07 — Maestrias (G09-03/06/12)
- D09-059 | Um ponto compra um rank inteiro e zera XP; política [0,1,1,1,1,1] a reconciliar com configuração atual, sem custo crescente por suposição.
- D09-060 | Reutilizar catálogo, grupos, identidades e compartilhamentos; não cobrar cada variante separadamente.
- D09-061 | Orçamento compartilhado por maestrias convencionais e sobrenaturais elegíveis.
- D09-062 | Avaliar desbloqueios qualitativos de Expert/Mestre e efeitos próprios de cada capacidade.
- D09-063 | Avaliar pacotes de ranks, não apenas próximo passo.
- D09-064 | Distribuição conjunta com equipamentos/capacidades; maestria sem arma carregada pode ser legítima (materialização ou competência secundária).
- D09-065 | Maestrias secundárias aleatórias apenas elegíveis e coerentes com natureza cognitiva.
- D09-066 | Preservar conhecimento histórico comprovado; não fabricar história ou acesso.
- D09-067 | Ressurgimento não concede novas maestrias/ranks.
- D09-068 | Treinamento anterior adicional pode ser sorteado só se receita autorizar explicitamente; zero por padrão, origem separada dos PurchasedPoints, sem inventar eventos; rank máximo 5.
- D09-069 | Não automatizar evolução por XP de maestria; XP inicial zero por padrão, configuração manual legítima, aprendizagem futura pelo contrato vigente.

## P08 — Talentos (G09-04/06/12)
- D09-070 | Elegibilidade e oito gates antes de utilidade; revisar classe, raça, requisitos, conhecimento e cognição; revisão fixada.
- D09-071 | Avaliar pacotes transitivos de pré-requisitos, sem duplicar custos compartilhados; rejeitar ciclos/ausências conforme motor.
- D09-072 | Profundidade versus amplitude conforme hiperparâmetros; sem cotas obrigatórias artificiais.
- D09-073 | Avaliação multidimensional de efeitos diretos, indiretos, utilitários e desbloqueios.
- D09-074 | Considerar sinergias e antissinergias contextuais.
- D09-075 | Só incompatibilidade normativa exclui combinação; antissinergia é preferência.
- D09-076 | Reavaliar orçamento de atributos quando talento altera potencial; não acumular fontes sem autorização, evitar ciclos.
- D09-077 | Combos fortes legais podem aparecer raramente por sorte; não buscar sistematicamente combo dominante em NPC comum.
- D09-078 | Obrigatório, preferido, automático, desfavorecido, excluído; por talento ou grupos de catálogo autorizados.
- D09-079 | Distinguir receita incompatível, catálogo insuficiente, busca inconclusiva e geração completa; nunca concluir com sobra ou violação.
- D09-080 | Preservar talentos/revisões legítimos no ápice; não adquirir novos.
- D09-081 | Talentos secundários ocasionais, sem inserir escolhas irrelevantes deliberadamente no perfil de otimização máxima.

## P09 — Equipamentos (G09-05/06/09/12)
- D09-082 | Qualidade/raridade não depende automaticamente de nível, potencial, NA ou riqueza.
- D09-083 | Raridade ponderável, somente modelos/revisões autorizados; não criar variante inexistente.
- D09-084 | Avaliar conjuntamente armas, atributos, maestrias e talentos.
- D09-085 | Armaduras avaliadas conforme estratégia defensiva real, não apenas peso/raridade/CA.
- D09-086 | Loadouts personalizados e reutilizáveis.
- D09-087 | Permitir ficha sem equipamento de combate quando coerente.
- D09-088 | Carga confortável por padrão; restrições legítimas configuráveis, não presumir reforço ativo para carregar.
- D09-089 | Munição funcional para arma dependente, consumíveis e ferramentas configuráveis; não inventar peso, preço ou efeito ausente.
- D09-090 | Orçamento econômico opcional somente se dados suficientes; não criar economia completa na09.
- D09-091 | Integridade máxima padrão, estado inicial configurável; instâncias independentes.
- D09-092 | Relíquias conscientes/técnicas exclusivas não entram em sorteio de itens; vínculo, alma, identidade e consentimento legítimos.
- D09-093 | Ápice conserva instâncias, danos, munição e equipamentos; sem upgrade/restauração automática.
- D09-094 | Equipamento lendário em NPC genérico possível, muito raro, somente se receita permitir.
- D09-095 | Equipamentos secundários ocasionais se não prejudicarem construção, carga ou restrições.
- D09-096 | Combatente desarmado ou civil pode não portar equipamento de combate; não desarmar build dependente de arma.

## P10 — Capacidades, Vox e técnicas (G09-05/06/12)
- D09-097 | Separar identidade, elegibilidade, conhecimento, maestria, acesso atual e viabilidade.
- D09-098 | Capacidades raciais seguem seus próprios requisitos; sem orçamento racial fictício ou concessão por elegibilidade sozinha.
- D09-099 | Especialização racial conforme arquétipo e kit.
- D09-100 | Considerar Ascensão e suas limitações/estágios, sem presumir forma permanente onde não existe.
- D09-101 | Vox escolhidos por utilidade, custos e função, não apenas grau.
- D09-102 | Respeitar aprendizado, INT base, revisão, conhecimento e recitação; não inventar acesso.
- D09-103 | Quantidade de Vox conhecidos configurável; preferências/travas/exclusões.
- D09-104 | Permitir técnica particular ainda não detalhada autoralmente, sem executor fictício.
- D09-105 | Perfis autorais de avaliação qualitativa para técnicas particulares, separados de efeitos executáveis e com cobertura explícita.
- D09-106 | Não conceder automaticamente Vox 0, primeiro Eco, Avatar, Liberação, Imposição ou outros estados excepcionais.
- D09-107 | Avaliar viabilidade energética das capacidades centrais, conforme políticas específicas; distinguir inviável, situacional, desconhecida e ilegal.
- D09-108 | Vox secundários ocasionais quando elegíveis.
- D09-109 | Espaços de aprendizado de Vox podem ficar vazios, são teto, não orçamento obrigatório.
- D09-110 | Existência narrativa de técnica indefinida pode sustentar identidade/classe, mediante registro autoral legítimo; não significa acesso executável.
- D09-111 | Extensão futura: gerador procedural de propostas de manifestações a partir de efeitos tipados existentes. Revisão de compatibilidade, parâmetros, identidade, cânone e gates antes de publicação; especificação própria, fora do núcleo09.

## P11 — Recursos e estado inicial (G09-02/05/06/12)
- D09-112 | Derivados exclusivamente pelo motor de regras; estoque e estado atual são entradas legítimas, desconhecido não é zero.
- D09-113 | Avaliar investimentos pelos efeitos energéticos reais.
- D09-114 | Verificar viabilidade das capacidades centrais; não pressupor que conhecimento garante conjuração.
- D09-115 | Novo NPC começa com HP e Energy máximos legítimos por padrão; não é descanso nem restauração de existente.
- D09-116 | Presets configuráveis de estado inicial (descansado, cansado, ferido, etc.); números ilustrativos ainda não calibrados.
- D09-117 | Preservar proveniência de lesões, déficits e recuperação; HP reduzido não implica lesão anatômica específica.
- D09-118 | Preferência de distribuição do reforço passivo para futuro bot, respeitando janelas e regras.
- D09-119 | Separar estado base, inicial e potencial de combate; não somar buffs mutuamente impossíveis.
- D09-120 | Contadores legítimos inicializados para novos indivíduos; histórico desconhecido não é uso disponível.
- D09-121 | Geração independente de ambiente, relógio e combate; posicionamento posterior aplica regras ambientais.
- D09-122 | Padrão inicial de reforço passivo e preferência para bot; proposta sem distribuição inicial por padrão, configuração explícita apenas se legítima; nenhuma ativação gratuita.
- D09-123 | Lesões anatômicas aleatórias possíveis, muito raras e só em receita autorizada; preservar origem, sem inventar evento.
- D09-124 | Não implementar geração já com Ascensão voluntária/Hartowanie/manifestações sustentadas ativos. Exceção necessária: Assimilação permanente conforme norma existente, não uma ativação gratuita nova.

## P12 — Algoritmo (G09-01/06/07)
- D09-125 | Separar validade obrigatória de qualidade; ilegal nunca concorre.
- D09-126 | Vetor multidimensional de avaliação, não pontuação universal fixa de talentos.
- D09-127 | Utilidade ponderada por objetivos/arquétipo e hiperparâmetros.
- D09-128 | Avaliar probabilidades de acerto/dano esperado pelas regras reais, sem RNG de combate.
- D09-129 | Cenários abstratos de referência, calibráveis por contexto; sem simulação massiva ou equivalência nível=NA.
- D09-130 | Horizontes imediato, curto, sustentado; custos, manutenção e sobrecarga legítimos.
- D09-131 | Benefícios indiretos avaliados por comparação contrafactual, sem dupla contagem automática.
- D09-132 | Normalizar métricas de escalas distintas; transformação e parâmetros versionados/calibrados.
- D09-133 | Retorno marginal e pacotes interdependentes (atributos, perícias, talentos, maestrias, equipamentos).
- D09-134 | Núcleo híbrido: proporcional, probabilístico, pacotes, backtracking limitado, busca local; não busca exaustiva.
- D09-135 | Perfil otimizado favorece utilidade/sinergias; não concede bônus, não garante ótimo global; exploração de combos dominantes F11.
- D09-136 | Determinismo por seed, entradas canônicas, contexto e versões; RNG separado do combate; limites por operações.
- D09-137 | Diagnósticos explicáveis derivados de escolhas efetivas, não narrativa inventada.
- D09-138 | Avaliadores puros compartilháveis com F10/F11, separados de execução.
- D09-139 | Presets simples e avançado recolhido; rótulo provisório Otimizado, não 'Combeiro'.
- D09-140 | Esforço computacional independente de qualidade desejada; rápido em massa ou cuidadoso para importantes.
- D09-141 | Múltiplas alternativas do mesmo indivíduo, mantendo identidade e propriedades preservadas, sem duplicar vínculos.

## P13 — Variabilidade e batches (G09-01/08/10/11)
- D09-142 | Individual, população independente e alternativas do mesmo indivíduo.
- D09-143 | Variabilidade global e por categoria; 0% reduz variação de construção, não anula sorteios explicitamente configurados.
- D09-144 | Distribuições explícitas prevalecem sobre variabilidade; mostrar condicionamento causado por validade (QA-01).
- D09-145 | Outliers genuinamente probabilísticos, sem quota oculta de raridades ou fator universal de sorte.
- D09-146 | Batches compostos por receitas e quantidades/distribuições autorizadas.
- D09-147 | Limites operacionais por benchmarks, não promessas arbitrárias; paralelismo só se determinístico.
- D09-148 | Sub-seeds por batch, indivíduo e categoria, derivação estável e versionada; dependências ainda podem exigir reavaliação.
- D09-149 | Filtros e ordenação de candidatos, sem alterar a distribuição original.
- D09-150 | Comparação detalhada, separar valores reais de estimativas.
- D09-151 | Estatísticas populacionais (média, mediana, dispersão, percentis, frequências, correlação).
- D09-152 | Favoritos, descarte, seleção e aprovação parcial explícita, sem criação canônica automática.
- D09-153 | Preservar candidatos válidos em batch com falhas parciais; confirmação da seleção inteira é atômica.
- D09-154 | Separar geração de simulação de combate.
- D09-155 | Seleção automática por critério (ex. top 5 Energy de 100), mantendo acesso a resultados restantes; sem aprovação automática.
- D09-156 | Ordenação por eficiência estimada por função, sem equivalência a NA ou vitória.
- D09-157 | Batches experimentais sem persistência de NPCs, inclusive análise de grandes populações condicionada a limites reais.

## P14 — Templates e edição (G09-07/09/10)
- D09-158 | Templates completos e reutilizáveis, referenciam receita, arquétipo e loadout.
- D09-159 | Templates iniciais e personalizados, duplicáveis/editáveis.
- D09-160 | Revisões imutáveis; editar template não migra personagens anteriores; reprodução depende de versões disponíveis.
- D09-161 | Edição livre da prévia com proveniência explícita para concessões autorais; sem bypass genérico de validação.
- D09-162 | Travas por categoria e propriedade individual, incluindo naturais, investimento, talento, arma e rank.
- D09-163 | Regeneração estrita e assistida; assistida sugere desbloqueios, só altera com autorização explícita.
- D09-164 | Rebalanceamento automático para orçamento integral, respeitando travas e dependências.
- D09-165 | NPC persistido segue alteração administrativa; preservar histórico, recursos consumidos, instâncias e uso excepcional.
- D09-166 | Desfazer/refazer na prévia, restaurar original, comparar/salvar alternativas; persistido exige nova operação, sem apagar eventos.
- D09-167 | Criar template de personagem existente, escolher o que fixar, randomizar ou converter em preferências; sem copiar segredos indevidamente.
- D09-168 | Duplicação, geração semelhante, alternativa e template são operações distintas; não duplicar Relíquia/identidade exclusiva.
- D09-169 | IP mecânico calculado automaticamente, separado do NA narrativo; iniciar F09, complementar/calibrar F11.
- D09-170 | IP multidimensional, extensível, versionado; incluir autoridade sobre ficha alheia, si, ambiente e regras; cobertura/incerteza para desconhecidos.
- D09-171 | Rebalanceamento de atributos/talentos/ranks após edição autoral, sem violar travas.
- D09-172 | Herança de templates com referências versionadas, sem atualização retroativa; bloquear ciclos.

## P15 — Ressurgimento (G09-12)
- D09-173 | Adaptador especializado de ápice temporário, não fallback para ficha ordinária.
- D09-174 | Otimização máxima de atributos relevantes ao kit; sem aleatoriedade irrelevante deliberada.
- D09-175 | Preservar aquisições, estoque verdadeiro, potencial e naturais autorais; nível temporário Marcial 6/Sobrenatural 10; sem novos talentos/perícias/maestrias.
- D09-176 | Arsenal permitido conforme ADR0014 e regras legítimas; Imposição e Liberação proibidas; técnicas seladas não são liberadas por suposição.
- D09-177 | Ficha temporária independente, proveniência e versões fixadas; original não sobrescrita.
- D09-178 | Reconciliação sem segunda cura, HP/Energy restantes limitados aos máximos originais, consequências e uso preservados.
- D09-179 | IP convencional e temporário separados.
- D09-180 | Prévia pura não consome oportunidade, recursos, RNG ou relógio.
- D09-181 | Ativação continua bloqueada até ápice e controlador F10 completos, homologados e autorizados.
- D09-182 | Voluntário restaura integralmente HP/Energy nos máximos legítimos do ápice, como Instintivo.
- D09-183 | Voluntário para híbridos demoníacos e divinos elegíveis, excepcionalidade narrativa, aprovação GM, oportunidade compartilhada.
- D09-184 | Voluntário consome uma ação de movimento inteira no próprio turno; bot usa ação principal restante se disponível e GM aprovar; sem turno extra/reset de ações.
- D09-185 | Integridade inicial experimental 100 × nível ORIGINAL, ajuste GM; aceito condicionado a conferir/calibrar decréscimo e fragilidade antes de ativação. Fórmula de dano estrutural permanece pendente.

## P16 — Interface (G09-10/11)
- D09-186 | Central de geração exclusiva do mestre.
- D09-187 | Modo rápido e avançado recolhido; presets e defaults autorizados.
- D09-188 | Validação durante configuração, explicar exclusões, probabilidades efetivas e incompatibilidades; servidor revalida.
- D09-189 | Cartões/resumo de candidatos com destaques e acesso à ficha.
- D09-190 | Reutilizar interface de ficha, controles próprios de gerar/travar/editar/comparar/aprovar.
- D09-191 | Identificar proveniência: automática, manual, preservada, derivada e excepcional.
- D09-192 | Painel comparativo de alternativas, sem impor maior IP como escolha.
- D09-193 | Painel estatístico interativo: histogramas, boxplot, barras, dispersão, correlação, percentis, probabilidades solicitadas/efetivas/observadas.
- D09-194 | Exportação CSV e JSON autorizada, sem criação canônica.
- D09-195 | IP resumido e expandido com dimensões, contribuições e cobertura.
- D09-196 | Confirmação explícita e colocação opcional validada por geometria e ocupação.
- D09-197 | Sigilo por servidor, não por ocultação de UI; previews, diagnósticos e dados reservados protegidos.
- D09-198 | Nomes e descrições, idade/altura/peso conforme receita, catálogo extenso RPG personalizável e inspiração cultural opcional; sem biografias/eventos inventados; unicidade de nomes opcional.
- D09-199 | Rascunhos persistíveis separados de personagens canônicos, por autorização/campanha.
- D09-200 | IP próprio consultável por jogador se GM autorizar; não revelar segredos de terceiros.

## P17 — Integrações futuras (contratos G09-00/06/07/08/10; implementação F10/11)
- D09-201 | Ficha, comportamento, personalidade, inteligência tática e controlador separados.
- D09-202 | Inteligência tática não é atributo INT; cognição e conhecimento legítimos ainda limitam estratégias.
- D09-203 | Bot usa comandos e motor oficiais, sem execução paralela de combate.
- D09-204 | Conhecimento autorizado, confirmado/inferido/desconhecido; sem segredos alheios nem rolagens futuras.
- D09-205 | Avaliadores mecânicos compartilháveis por gerador, bot e laboratório.
- D09-206 | Inteligência tática fora do IP mecânico principal; desempenho é contextual.
- D09-207 | Registrar entradas, seeds, versões, métricas, proveniência e diagnósticos para experimentos.
- D09-208 | Laboratório isolado em estado/persistência/RNG, sem efeitos sobre campanha real.
- D09-209 | Seeds independentes para geração, cenário, comportamento, combate; experimentos reproduzíveis.
- D09-210 | Calibração IP versionada, não aprendizado automático que altere avaliação oficial sem aprovação.
- D09-211 | Reusar gerador para investigar balanceamento; taxas de vitória não são metas normativas.
- D09-212 | Configurar competência tática individual independente de agressividade/cautela.
- D09-213 | Copiar canônicos, inclusive players, para experimentos sem efeitos canônicos.
- D09-214 | Laboratório deve TESTAR ENCONTROS planejados: risco de TPK com bots máximos, duração, mortes, desgaste, dificuldade e outros desfechos; não só estatística de builds.
- D09-215 | Cenários com gatilhos/intervenções condicionais (ex. Noressa aparece antes de golpe fatal para impedi-lo; comparar com/sem intervenção); recuperar contratos prévios e definir janela antes de implementação F11; não presumir ressuscitação ou antecipar RNG.
- D09-216 | Sugestões de calibração do IP com grandes amostras, decisão humana antes de incorporar.

## P18 — Arquitetura, lotes, QA (todos os lotes)
- D09-217 | Preservar monólito modular, backend autoritativo e motor existente.
- D09-218 | Responsabilidades separadas: contratos, distribuições, elegibilidade, geração, avaliação, otimização, IP, validação, batch, template, estatísticas e ápice; não exigir 12 projetos.
- D09-219 | Oito gates obrigatórios e independentes para conteúdo candidato; desconhecido/bloqueado não passa.
- D09-220 | Reorganizar em lotes G09-00–12 + QA, com checkpoints; dependências e microlotes no plano técnico.
- D09-221 | Consolidação normativa/técnica antes de qualquer implementação, matriz e pendências explícitas.
- D09-222 | Testes determinísticos e baseados em propriedades, invariantes, fronteiras, regressões.
- D09-223 | QA estatístico com seeds fixas, tolerâncias justificadas, condicionamento e independência.
- D09-224 | QA de validade separado de qualidade, sem meta de vitória no gerador.
- D09-225 | Testes do IP: determinismo, cobertura, sensibilidade, explicabilidade, sigilo, versionamento, contexto e separação NA.
- D09-226 | QA de transação, concorrência, retry, idempotência, reconciliação, autorização e sigilo.
- D09-227 | Benchmarks antes de limites operacionais; medir latência, memória, candidatos e determinismo.
- D09-228 | Revisão e aprovação por lote; relatório, evidências, matriz, limitações, checkpoint retomável; sem novo lote automático.
- D09-229 | Aceite da infraestrutura separado de homologação de conteúdo real; não declarar produto plenamente utilizável com catálogo insuficiente.
- D09-230 | Proteger escopo F10/F11 e expansões futuras; economia e gerador procedural com contratos próprios.
- D09-231 | Infraestrutura com fixtures primeiro; operação controlada posterior de homologação dos 195 talentos e 107 Vox reais.
- D09-232 | Etapa própria de revisão visual e usabilidade após funcionamento, não só testes de API.
- D09-233 | Consolidar todas as decisões, refinamentos e pendências, revisar com Gustavo, somente então autorizar primeiro lote funcional. Aprovação do planejamento não equivale a GO.

## Correções e restrições transversais

**QA-01 (Dot, aceita):** pesos solicitados não são necessariamente probabilidades efetivas. Ex.: 70% humano/30% demônio puro + Marcial fixo -> 100% humano entre válidos; informar exclusões e causas. Composição exata 7/3 é impossível, não substituir por 10 humanos. Mostrar teoria exata quando calculável, estimativa identificada quando busca/condicionamento complexo, frequência observada separada; falha de busca não prova impossibilidade.

**QA-02 (Dot, aceita):** MOD(113)=10, MOD(114)=11; de 110 a 114 são quatro pontos. Erro de exemplo no P05, não bug identificado no motor. Teste de fronteira deve chamar `Numbers.AttributeModifier`.

**ECO-FUT:** economia posterior, manter definições/instâncias, preço, origem, transferências, seleção e pagamento separáveis; não inventar moeda/carteira/preços. Nenhuma dependência obrigatória da09.

**MANIF-FUT:** ferramenta de inspiração de manifestações por composição de efeitos tipados é extensão com especificação separada; proposta não habilita efeito, técnica, Relíquia ou gate.

**OPS-01 (Gustavo, após P18):** ~25% de uso semanal Codex informado pelo diretor, estimativa não verificável aqui. Planejar no máximo uma sessão confiável por agora; nenhum lote monolítico, nenhum trabalho exclusivamente em contexto de chat, entrega incremental retomável por Leo/Gustavo. Próxima autorização continua explícita.
