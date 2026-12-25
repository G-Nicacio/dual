# Fase 09 — Plano incremental, rastreabilidade e aceite

Estado: planejamento aprovado; todos os lotes funcionais aguardam GO individual. G09-00 externo preparado, não integrado/commitado. Esta divisão substitui a proposta de cinco lotes do planejamento original somente para organizar trabalho futuro. Nenhuma alteração de regra é autorizada por um teste sugerido.

## Estratégia para orçamento limitado de Codex

Gustavo informa ~25% semanal restante; não há medição de tokens nem garantia de conclusão de uma sessão. Não utilizar Codex como dono exclusivo do projeto. Prioridade: deixar o trabalho no disco, documentação e testes desde o primeiro passo. O próximo uso de Codex, após revisão/GO, deverá cobrir **somente G09-01a**, um núcleo puro, pequeno e testável; não tentar G09-01 inteiro nem toda a fase. Leo/Gustavo podem importar este pacote documental manualmente, assim não consumimos a sessão restante copiando decisões. G09-01a não depende de DB, UI, catálogo real, IP ou simulador. Se quota terminar em qualquer ponto, retomar do último estado verificável, não recomeçar nem sobrescrever alterações parciais. Ver `04-operacao-e-retomada.md`.

## Lotes e critérios de parada

| Lote | Dependência | Entrega delimitada e evidência mínima | Exclusões / ponto de parada |
|---|---|---|---|
| G09-00 | Baseline F08 | Revisar 233 decisões, contratos, mapa, fontes/pendências, pacote importado sem mudanças funcionais | Sem código, habilitação, stage/commit/push sem aceite |
| G09-01a | GO + G09-00 | Contratos mínimos puros de seed/versionamento, RNG estável, sub-seeds, distribuição fixa/categórica ponderada, validação de pesos e casos determinísticos; testes focados e handoff | Nada de identidade real, geração de ficha, DB, normal/lognormal, UI, novas permissões |
| G09-01b | 01a aceito | Uniforme, triangular, normal truncada, lognormal, mistura, domínios/arredondamento, limites de operações e testes estatísticos | Sem calibrar demografia por conta própria |
| G09-01c | 01b | Restrições finitas, filtragem de combinações, marginais condicionadas e composição exata; exemplo sintético QA-01 | Sem fingir probabilidades analíticas em busca não enumerável |
| G09-02a | 01c | Resolver identidade/classe/caps, estágios, autorização de exceções, origem narrativa, nível e NA separados; fixtures | Não migrar legados; se matriz narrativa exige modelo novo, propor ADR antes |
| G09-02b | 02a | Genética, potencial discreto, estoque, naturais/travas, orçamento inteiro de atributos e MOD; calcular derivados pelo motor | Sem calibrar presets definitivos nem completar outros orçamentos ficticiamente |
| G09-02c | 02b | Inicialização legítima HP/Energy/controle/contadores e condições autorizadas, sem efeitos ambientais | Não restaurar existentes nem ativar manifestações |
| G09-03a | 02b | Perícias: compra 0–10, restrições, agrupamentos, cognição, distribuição exata | Sem limiar INT autoral inventado |
| G09-03b | 03a | Política unitária de maestria reconciliada, rank/pontos/XP/treino, grupos e pacotes | Sem evolução por XP automática |
| G09-04a | 03b | Talentos sintéticos autorizados, 8 gates, revisão vigente, requisitos e grafo | Sem homologar conteúdo real |
| G09-04b | 04a | Pacotes transitivos, orçamento exato, potencial alterado, diagnóstico/repair | Sem ignorar typed prerequisites pendentes |
| G09-05a | 04b | Equipamentos/loadouts, raridade, instância, mãos, carga, munição, integridade, preço opcional | Sem moeda/carteira ou Relíquia sorteada |
| G09-05b | 05a + 02c | Capacidades, Vox slots/conhecimento/recitação e formas, perfil autoral de técnica indefinida e viabilidade | Sem manifestação inventada, concessão excepcional ou gate liberado |
| G09-06a | 02–05 | Avaliadores puros básicos: acerto/dano, custos, defesa, normalização e cobertura | Não executar combate nem consumir RNG |
| G09-06b | 06a | Utilidade multidimensional, pacotes/sinergias, busca limitada, perfis, retorno marginal, explicação | Não prometer ótimo global ou vitória |
| G09-07 | 06 | IP inicial modular, cobertura, pesos/referências versionados, projeções e IP separado do NA | Sem calibração por resultados de combate ou ranking de técnica desconhecida |
| G09-08a | 06 | Batches, sub-seeds estáveis, falhas parciais, alternativas do mesmo indivíduo, composição | Sem persistência canônica |
| G09-08b | 08a + 07 | Filtros, top-N, estatísticas, exportações autorizáveis, escala/benchmarks | Sem simulação de combate |
| G09-09a | 06/08 | Templates, loadouts/arquétipos, herança, pins e duplicação segura | Sem atualização retroativa |
| G09-09b | 09a | Travas, regeneração estrita/assistida, rebalanceamento, undo/redo de prévia, template de ficha | Sem violar travas/reset de existente |
| G09-10a | 08/09 | Persistência separada de rascunho, prévia/confirm, autorização, revisões, idempotência, transação, exclusividade | Sem mutação na prévia |
| G09-10b | 10a | Edição administrativa de existente, reconciliação de recursos/histórico, posicionamento opcional, projeções IP e sigilo | Sem duplicação de instância ou limpeza de uso |
| G09-11a | 10 | Central GM modo rápido/avançado, candidatos, ficha, travas, confirmação, templates/rascunhos | Sem bot |
| G09-11b | 11a | Comparação, painel estatístico, exportação, IP, nomes e descritivos | Sem biografia canônica inventada |
| G09-11c | 11b | QA visual/usabilidade desktop/móvel, teclado, erros/reconexão, feedback de batch | Revisão visual humana antes de aceite |
| G09-12a | 06/07 + 02/05 | Adaptador puro de ápice, otimização só atributos, snapshot e prévia; IP temporário | Sem ativação, sem fallback ordinário |
| G09-12b | 12a | Adendos autorais, invariantes/reconciliação e diagnósticos; validar preservação do bloqueio | Dano estrutural e integração do bot pendentes; sem liberação real |
| G09-QA | Todos os anteriores aceitos | Suite integrada, benchmarks, matriz, relatório, auditoria independente, aceite separado infraestrutura/conteúdo | Parar; sem F10, deploy ou push automático |
| G09-CONT | Infraestrutura homologada e GO próprio | Homologação real por grupos/definições individuais, D01/gates/evidências, regressões e disponibilidade de orçamento | Não exigir aprovar 302 de uma vez; não declarar disponibilidade enquanto insuficiente |

Ordenação proposta, não autorização para iniciar. Subdivisões adicionais permitidas com revisão técnica sem mudar escopo. Se um bloqueio impedir lote dependente, registrar e trabalhar apenas recorte independente autorizado. Todos os lotes geram handoff e checkpoint proporcional, não uma operação monolítica.

## Matriz inicial de testes (planejados, NÃO executados)

Cada grupo QA abaixo tem cobertura de decisão indicada. Na implementação, transformar em casos concretos com ID do teste, arquivo, comando, resultado, evidência e commit/candidato. Este mapa é rastreabilidade inicial por grupo, não prova de cobertura individual já implementada.

| QA | Decisões / área | Caso mínimo e resultado esperado |
|---|---|---|
| Q09-01 | 001–008, 036–037, 125 | NPC ordinário permitido; player rejeitado; prévia de ápice separada; NA não inferido; ficha ilegal nunca escolhida |
| Q09-02 | 009–011, 014, 022, 024, 136, 143–148, QA-01 | Peso negativo/soma zero/domínio vazio rejeitados; 70/30 + Marcial => 100/0 efetivo; quota exata 7/3 impossível; teoria vs observação identificadas |
| Q09-03 | 012–017, 097–100, 104, 106, 110, 124 | Matriz humano/Relíquia, puros/inata, Profano ambos; híbridos/caps; identidade desconhecida não ganha acesso; técnicas narrativas sem executor; Assimilação permanente preservada |
| Q09-04 | 018–027, 038–048, QA-02 | Potencial discreto/independência; orçamento N8=2050; N1..10; casos 113/114 pelo motor; natural avulso nunca sorteado; travas, extremos permitidos/raros conforme receita; domínio/overflow e gasto exato |
| Q09-05 | 049–058 | Perícias 0/10 válidas, 11 inválida; N1=18 e N10=45; bônus externos não comprados; irracional sem Medicina; priorização/variabilidade coerentes |
| Q09-06 | 059–069 | Política 1/rank, compra até Mestre, XP zerado, treinamento autorizado fora dos pontos, rank máximo; compartilhamento de variantes, pacote que desbloqueia Mestre; sem XP automático |
| Q09-07 | 070–081, 219, 231 | Cada gate isoladamente Unknown/Blocked rejeita; revisão fixada; DAG/diamante de dependências sem custo duplicado, ciclo; insuficiência vs busca inconclusiva, potencial altera orçamento; 0 real habilitados |
| Q09-08 | 082–096 | Arma/maestria/mãos, carga, peso/preço desconhecido, munição, instâncias/integridade, raridade ponderada, desarmado coerente, Relíquia exclusiva não sorteada |
| Q09-09 | 097–111 | Vox slots vazios válidos; INT base/revisão/recitação, raça, acesso situacional, custos/limite específicos; técnicas desconhecidas sem executor; nenhum Vox0/Eco/Imposição/Liberação concedido |
| Q09-10 | 112–124 | HP/Energy máximos novos; estoque protegido, Controle inicial e modificações legítimas; estado ferido não inventa amputação, preset explícito raro; recursos de existente preservados; sem efeitos ambientais/relógio |
| Q09-11 | 028–035, 125–141, 205 | Acerto por 20 resultados e dano esperado de fixtures; precisão/dano/defesa/energia e efeitos indiretos comparáveis; pacote, retorno marginal, limites de busca, softmax estável, perfil otimizado e natural distintos, não prometer ótimo; alternativas preservam identidade |
| Q09-12 | 136, 142–157, 207, 209 | Mesma seed/versões/entradas => conteúdo idêntico; trocar slot/categoria não altera outros slots; ordem paralela determinística; 50 completos; falhas parciais visíveis, top-N não altera população; sem persistir experimento |
| Q09-13 | 142–157, 193–194, 223 | Seeds fixas, tolerâncias justificadas, média/quantis/frequências, independência incondicional e condicionada, raridades sem quota oculta; denominadores e ausentes explícitos; CSV/JSON corretos e protegidos |
| Q09-14 | 158–168, 171–172 | Template v2 não altera v1/NPCs; ciclo herança rejeitado; trava granular, regen estrita não muda outros; assistida exige aprovação; rebalancear exatamente; undo/redo; duplicar Relíquia falha |
| Q09-15 | 169–170, 179, 195, 200, 206, 210, 216, 225 | IP determinístico por versão/contexto; utilidade arquétipo≠IP≠NA; autoridade/efeito indireto; resistência útil sem tradeoff não reduz defesa; cobertura parcial de técnica desconhecida, sem ranking falso; sigilo próprio/alheio; IP temporário separado |
| Q09-16 | 152–153, 160–165, 186–197, 199–200, 226 | Confirmação idempotente, revisão stale, rollback forçado na outbox, Relíquia ficou ocupada, autorização/campanha, rascunho não é NPC, posicionamento sem colisão, RNG/relógio intactos; segredo não vaza via preview/export/log/score |
| Q09-17 | 173–185, 067, 080, 093 | Ápice Marcial6/Sobrenatural10, recursos recalculados, 5% protegido, aquisições intactas, prévia pura; não ativa real, erro `resurgence_peak_and_bot_required`; voluntário ambas naturezas/ação movimento/recursos conforme adendo sem execução antecipada; integridade original experimental e decremento pendente; não usar saldo/máximo original como ápice |
| Q09-18 | 186–200, 232 | Playwright fluxo rápido/avançado, diagnóstico e probabilidades, cartões/travas, comparação, templates, painel estatístico, confirmação/rascunho; viewport desktop/móvel, foco/teclado, erros e reconexão; revisão visual com screenshots e aceite humano |
| Q09-19 | 201–216, 230 | Contratos/versionamento preparados sem bot/laboratório; segregação de estado/RNG, conhecimento e tática fora IP; teste de arquitetura/ausência de efeitos canônicos; cenários condicionais registrados para F11, não executados nesta fase |
| Q09-20 | 217–233, OPS-01 | Baseline/revisões preservadas, suite focada e integrada nos marcos, orçamento de trabalho e handoff retomável; relatório honesto de gates, pendências, testes e limites |

### Requisitos de QA estatístico

Para seleção categórica usar frequências esperadas/observadas e teste ou intervalos adequados à amostra, seeds pré-fixadas e nível/tolerância justificados. Para cauda rara não esperar ocorrência garantida em amostra pequena; separar testes de suporte (possibilidade) e estimativa de frequência com amostra suficiente. Para normal/lognormal truncadas, comparar estatística teórica da distribuição efetiva, não parâmetros da distribuição não truncada. Testar rejeições, domínio degenerado e limite de operações. Para diversidade verificar invariantes e padrões de concentração por fixture, sem meta de taxa de vitória. Para propriedades independentes, medir independência ANTES de restrições que induzem correlação; medir condicionamento separadamente. Guardar seed, amostra, versão, métricas e tolerâncias; não escolher seed depois de ver resultado para mascarar erro.

### Benchmarks e regressão

Registrar ambiente, versão, perfil, seed, volume, latência, memória, número de avaliações, falhas e cobertura; 1/50/100/1000 NPCs como pontos de medição, alternativas, regen parcial e ápice. 50 NPCs válidos era aceite original; executar com fixture que possui catálogo suficiente e depois conteúdo real autorizado. Não inventar promessa de 1000/10000 ou tempo. Repetir baseline global em marcos críticos e aceite final (com PostgreSQL real descartável e E2E), não em todo microstep se não necessário. Comando homologado: `pwsh -NoProfile -ExecutionPolicy RemoteSigned -File ./scripts/verify.ps1 -RequireDatabase -EndToEnd`. Para microlotes puros, identificar projeto/teste real e rodar filtro específico, build e checks de formato; não declarar suite total executada se não foi. Não usar DB de campanha, credenciais reais ou conteúdo privado. Registrar exit codes e logs redigidos.

### Critérios de fechamento

- Infraestrutura: todos os recortes autorizados entregues e revisados; orçamento exato em NPC convencional, validade, determinismo, transação, sigilo, UX e 50 NPCs fixture; revisão visual e regressão global real; documentação e matriz preenchidas; IP versão inicial com cobertura; ápice válido sem ativação. Nenhum bloqueio disfarçado de aviso.
- Conteúdo: aprovação individual dos gates e catálogo suficiente para fichas reais no recorte disponibilizado. Não vender aceite técnico como disponibilidade operacional completa. Rascunhos/previews e fixtures não são cânone.
- Integrações futuras: F10/F11 e expansões permanecem fora. Ativação real de Ressurgimento só após controlador, resolução estrutural, integração e GO específico.
- Aceite do diretor e autorização de commit/push/deploy são eventos diferentes. Parar após candidato para auditoria; nada de push, merge, force push ou deploy por conta própria.
