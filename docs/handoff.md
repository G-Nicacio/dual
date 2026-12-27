# Handoff vigente: encerramento da fase 09 (27/12/2026)

**Leia primeiro.** O que está abaixo desta seção é histórico e perde para ela.

- **Neste pacote:** as 15 decisões que estavam abertas, sobre o publicado abaixo. Ainda sem auditoria da CQO, bateria no Windows e aceite.
- **Publicado:** `60e6c9e440ced3754cfca89a7c6a3dd07137bb09e420d922f16f2ad0d944802f`, o mesmo em `main`, `fase-09` e `automacao`. Os três Actions estão verdes, conferidos pela CQO em 27/12.
- **Provas do publicado no Windows, em banco isolado:** 13 de 13 etapas e 3.893 testes: 3.373 .NET, 1 benchmark, 28 e 293 em Node e 198 de navegador.
- **Decisões:** [matriz das 233](fase09/06-matriz-decisoes.md). 184 prontas, 8 parciais, 19 só no núcleo, 13 fora da fase e 9 de processo.
- **Das 27 que não estão prontas,** 24 têm adiamento registrado, quase todas para a F10 e a F11, e 3 esperam só a medida do produto no Windows (147, 157 e 227).
- **Decisão autoral pendente:** nenhuma. Pesos e detalhes técnicos são do CTO e não voltam como pergunta.

## O que saber antes de mexer

- **O que mudou e por quê:** [encerramento-15-decisoes.md](fase09/encerramento-15-decisoes.md).
- **Cadastro, autorização de uso, elegibilidade, geração e execução são conferidos em separado.** Não junte um com o outro.
- **Papel do NPC** (`limits.role`) liga o que é novo. Receita sem ele reproduz o resultado antigo; não o preencha em receita salva.
- **Talentos raciais** pedem capacidade aprendida ou intrínseca, registrada em `RacialKnowledge`, que é privada do mestre.
- **Níveis do gerador:** Marcial 4, ou 6 com Relíquia; puros, Imortal e Profano 6; Avatar e Primeiro Eco Sobrenaturais 10.
- **Inventário e medida** rodam com `DUALIDADE_CATALOG_DIR`, `DUALIDADE_REPORT_DIR` e `DUALIDADE_MEASURE=1`. O relatório tem nomes do catálogo privado: nunca no repositório.
- **Importação:** colar um JSON com milhares de linhas travou o navegador de teste; em uma linha só, funciona.
- **Bloqueados:** Ressurgimento em jogo, PK-E031 e PK-E045. F10 e F11 não iniciadas. Sem deploy.
- **Sigilo:** catálogos preenchidos, lore e spoilers ficam fora do repositório, dos seeds, dos logs e das fixtures.

## O que falta para o aceite

1. Parecer da CQO sobre o commit deste pacote.
2. Bateria no Windows nesse commit, com a medida e o inventário do catálogo real.
3. Publicação e Actions verdes.
4. Conferência visual e aceite do Gustavo.

Depois da F09 vêm a repaginação do site e a F10, cada uma com GO próprio.

---

# Registros históricos

## CI — correção de checkout

[Relatório](ci-checkout-relatorio.md):checkout inicializa no formato Git SHA-256 do projeto e exige o HEAD exato do evento. Fonte homologada preservada; resultado GitHub e checkpoint constam do relatório externo atualizado. Fase09 continua aguardando GO de implementação.

## Fase09 — planejamento documental preparado

Consolidação da08 publicada na main por fast-forward, commit3d061fb; checkpoint principal com547 arquivos conferidos contra Git e extração. [Planejamento da09](planejamento-fase-09.md) preparado em atualização exclusivamente documental, sem implementação, conteúdo real ou bot. Fase09 aguardando GO de implementação do diretor. Os HEADs finais e checkpoints correspondentes ficam no relatório externo de encerramento.

# Fase 08 — encerramento definitivo aprovado

Gustavo (diretor/CEO) aprovou expressamente L11-QA-HF1 após auditoria independente de Leonardo (CTO), sem defeito bloqueante ou necessidade de HF2. **Fase08 tecnicamente encerrada:1203 .NET/PostgreSQL +20 Node +86 Chromium =1309 aprovados, zero falhas/pulos, exit0,510,79s.** Os388 hashes funcionais homologados permanecem preservados. Consolidação local, push da branch de desenvolvimento, integração e push da main e checkpoint definitivo autorizados; sem deploy manual, force push, exclusão de branches ou implementação da Fase09.

[Encerramento e pendências](fase-08-encerramento.md) é a referência atual. Os registros abaixo são históricos; suas restrições operacionais incompatíveis foram superadas por este aceite. Conteúdo reservado continua excluído. Fase09 aguarda GO de implementação do diretor; sua preparação documental está autorizada após a consolidação integral da08.

## Registros históricos preservados

## L11-QA-HF1 — candidato final ao encerramento técnico da Fase08

1203 .NET/PostgreSQL +20 Node +86 Chromium =1309 aprovados, zero falhas/pulos, exit0;510,79s. Dois testes PostgreSQL novos e uma regressão direta ampliada. Produção intacta em relação ao QA FINAL;388 hashes funcionais conferidos. [Relatório HF1](l11-qa-hf1-relatorio.md). Sem stage/commit/push/deploy/Fase09; aceite reservado ao diretor.

## L11-QA FINAL — candidato ao encerramento técnico da Fase08

1201 .NET/PostgreSQL +20 Node +86 Chromium =1307 aprovados, zero falhas/pulos, exit0;505,48s. Fonte funcional387 hashes conferidos. [Relatório QA](l11-qa-final-relatorio.md), [histórico/gates](decisions/0030-l11-qa-talentos-historico-gates.md), [Ressurgimento preparado e bloqueado](decisions/0031-ressurgimento-voluntario-preparacao.md). Nenhum conteúdo real habilitado. Sem stage/commit/push/deploy/Fase09. Aguardar auditoria e aceite do diretor.

## L11-QA FINAL — candidato em homologação

A operação atual corrige histórico de talentos, gates e diagnóstico, e enriquece o inventário reservado. [Relatório QA](l11-qa-final-relatorio.md), [ADR0030](decisions/0030-l11-qa-talentos-historico-gates.md) e [Ressurgimento em preparação](decisions/0031-ressurgimento-voluntario-preparacao.md). Sem stage/commit/push/deploy/Fase09. Registros anteriores incompatíveis são históricos.

## L11 — candidato homologado para auditoria final,20/12/2026

1189 .NET/PostgreSQL +10 Node +85 Chromium =1284 aprovados, zero falhas/pulos, exit0 (504,60s). Fonte funcional conferida por383 SHA256. [Relatório e limites](l11-relatorio.md), [inventário reservado/backlog](l11-inventario.md), [matriz integrada](fase-08-matriz-integrada.md). Nenhum conteúdo real habilitado; D01 adiada. Talentos preservam edição única por ID e aquisições fixadas; manifestações preservam coexistência de revisões. Sem stage/commit/push/deploy/Fase09. A Fase08 depende de auditoria e aceite do diretor.

## Operação L11 autorizada em 20/12/2026

A nova solicitação do diretor supera os avisos históricos de L11 não autorizado. Implementação candidata e inventário reservado em andamento; [relatório](l11-relatorio.md), [inventário](l11-inventario.md), [matriz R](fase-08-matriz-integrada.md) e [X08](fase-08-regressoes-x08.md). Sem stage/commit/push/deploy/Fase09. Conteúdo real não habilitado por falta de seleção D01 individual. Aceite integrado continua candidato, sujeito à auditoria do diretor.

## L10 aceito para consolidação local —20/12/2026

O diretor Gustavo aceitou o recorte L10-QA-HF1: **1183 .NET/PostgreSQL +10 Node +83 Chromium =1276 aprovados**, zero falhas/pulos, exit0. Integridade dos27 caminhos lógicos,527 arquivos de fonte e95 arquivos do snapshot conferida. Consolidação local em português e checkpoint exclusivamente por git archive HEAD autorizados. Fonte funcional intacta; homologação preservada sem repetição formal.

Energy ambiental Controle100% sem sobrecarga pessoal, arbitragem de uso único, auditoria reservada e correlação por CommandId+intervalo de revisões homologadas. Operação revertida tem referência de correção; legado sem associação comprovada continua desconhecido; operação não invalidada não prova efeito ativo. L00–L09 preservados. Cronos/Thalya seguem discussão; Maelgrave, Apagar/Escrever e Liberação selada preservados. Sem push/deploy ou implementação L11. Avisos históricos incompatíveis abaixo estão superados.

[Encerramento e handoff L11](l10-encerramento.md) · [Relatório homologado](l10-qa-hf1-relatorio.md) · [Plano L11, somente documental](planejamento-l11.md).

## L10-QA-HF1 homologado, aguardando aceite do diretor.

1183 .NET/PostgreSQL +10 Node +83 Chromium =1276 aprovados, zero falhas/pulos, exit0. Base L09 preservada em158a03a, índice vazio. [Relatório HF1](l10-qa-hf1-relatorio.md) e [inventário](l10-inventario.md). Snapshot .tools/l10-qa-hf1; ZIP candidato e SHA256 externos em Downloads/Dualidade/Checkpoints. Sem stage/commit/push/deploy ou implementação L11.

## L10-QA-HF1 em homologação

Rastreabilidade de operações revertidas e correção real por serviço: [relatório HF1](l10-qa-hf1-relatorio.md). Candidato sem stage/commit/push/deploy/L11.

## L10-QA FINAL — candidato homologado, aguardando aceite do diretor.

1182 .NET/PostgreSQL +10 Node +83 Chromium =1275 aprovados, zero falhas/pulos, exit0. Base L09 preservada em158a03a, índice vazio. [Relatório L10-QA](l10-qa-relatorio.md) e [inventário](l10-inventario.md). Snapshot .tools/l10-qa-final; ZIP candidato e SHA256 externos em Downloads/Dualidade/Checkpoints. Sem stage/commit/push/deploy ou implementação L11.

## L10-QA — revisão localizada

Evidência de uso único após sucesso, rascunhos isolados por campanha/autorização e histórico legível com auditoria persistente reservada. Sem stage/commit/push/deploy/L11. Relatório: [L10-QA](l10-qa-relatorio.md).

## L10 — candidato homologado, aguardando auditoria e aceite do diretor.

1181 .NET/PostgreSQL +10 Node +83 Chromium =1274 aprovados, zero falhas/pulos, exit0. Base L09 preservada em158a03a, índice vazio. [Relatório L10](l10-relatorio.md) e [inventário](l10-inventario.md). Snapshot .tools/l10-final; ZIP candidato e SHA256 externos em Downloads/Dualidade/Checkpoints. Sem stage/commit/push/deploy ou implementação L11.

## Operação L10 —20/12/2026

Nova autorização do diretor permite implementar/homologar L10 após L09 consolidado em158a03a, confirmado contra manifesto externo. Gates anteriores de L10 são históricos. Candidato sem stage/commit/push/deploy; L11 exclusivamente documental. [Inventário](l10-inventario.md), [relatório](l10-relatorio.md), [ADR0028](decisions/0028-l10-excecoes-arbitragem.md) e [plano L11](planejamento-l11.md).


## L09 homologado para consolidação —20/12/2026

1172 .NET/PostgreSQL +10 Node +82 Chromium = 1264 aprovados; zero falhas/pulos; exit0. Condições do aceite HF2 cumpridas; consolidação e git archive autorizados. Relatório: docs/l09-qa-hf2-relatorio.md. Sem push/deploy ou implementação L10/L11.

## Encerramento L09 — HF2,20/12/2026

Diretor aprovou o recorte HF1 condicionado à correção residual. Kotwica não acumula no mesmo deslocamento: primeira contribuição validamente comprometida pela iniciativa prevalece; próximas ficam inelegíveis, sem cobrança ou sobrescrita. Recusa/perda de requisitos antes do compromisso permite ao próximo reagir. Deslocamento independente tem compromisso próprio. Doskonałość, Expert/Mestre e disputa original preservados. Bastion convencional/Fortaleza continuam compondo conforme HF1. [Relatório HF2](l09-qa-hf2-relatorio.md). Consolidação local autorizada após homologação integral; sem push/deploy/L10/L11. Cronos/Thalya continuam discussão autoral, sem pacto antigo cadastrado.

## L09-QA-HF1 — candidato homologado em20/12/2026

**1169 .NET/PostgreSQL + 10 Node + 82 Chromium = 1261 aprovados**, zero falhas/pulos, exit code0. [Evidência e limites](l09-qa-hf1-relatorio.md).

As quatro decisões complementares do diretor, em **20/12/2026**, são: (1) Bastion convencional → Fortaleza persistente → mitigações pessoais; (2) absorção proporcional por componente elegível em cada camada; (3) Klatka resolve o corpo completo dentro ou fora, com arbitragem persistente quando não houver posição válida; (4) queda sem Derrubado automático, com eventual Atletismo arbitrado pelo mestre, sem altura mínima ou CD universal inventadas. A decisão anterior de iniciativa permanece vigente e foi integrada às janelas antigas de ataque, manobra e Strahl, com revalidação entre participantes.

[Relatório atual](l09-qa-hf1-relatorio.md) · [ADR0026](decisions/0026-l09-qa-hf1.md). Candidato homologado, aguardando auditoria e aceite do diretor, sem stage/commit/push/deploy/L10/L11. Registros anteriores incompatíveis são históricos. Cronos/Thalya seguem discussão autoral, sem cadastro do pacto antigo.

Próximo passo do diretor: auditar o candidato transportável HF1 e suas evidências, depois decidir aceite. Não consolidar automaticamente. Snapshot .tools/l09-qa-hf1; ZIP Dualidade_L09_QA_HF1_Candidato_9dc6477.zip, SHA256 externo e auditoria de entrega ao lado. O relatório HF1 substitui os limites históricos abaixo somente nos pontos expressamente implementados.

## Resultado desta operação —20/12/2026

Candidato validado: **1134 .NET/PostgreSQL + 10 Node + 78 Chromium = 1222 aprovados**, zero falhas/pulos, exit0. Limitações/classificação por modalidade e lacunas técnicas: [relatório independente](l09-qa-final-relatorio.md). Snapshot final .tools/l09-qa-final; candidato não consolidado, sem stage/commit/push/deploy, aguardando auditoria/aceite do diretor. L10 somente documental.

## Precedência L09-QA FINAL — diretor,20/12/2026

As sete famílias de decisões (Cisza; Klatka; Bastion; Rozbicie mundano; Doskonałość; quedas; iniciativa) estão aprovadas. Contrato, implementação efetiva, testes e limitações atuais: [relatório independente L09-QA FINAL](l09-qa-final-relatorio.md), [ADR0025](decisions/0025-l09-qa-final.md). Perguntas históricas incompatíveis abaixo estão superadas. L09 continua candidato sem stage/commit/push/deploy; L10 somente documental.

Cronos/Thalya: rework em discussão, acordo voluntário, sem cadastro do pacto antigo como bloqueio sobrenatural. Preservar incompatibilidade genérica por grupo/fonte, sem fichas particulares ou mudança de Maelgrave.

## Registro anterior preservado (histórico)

## Operação L09 — L08 aceito para checkpoint independente

## Operação L09 — candidato para QA

L08 consolidado separadamente em `9dc64773c09b9043cd16df4c27664bb265cb6bc639a006a5e271d282cfb61c8c`, branch `codex/l04-b`; ZIP real em Downloads/Dualidade/Checkpoints,459 arquivos, SHA256 no [relatório L09](l09-relatorio.md). Baseline1138 preservado.

L09: adaptadores tipados para Instinto/Voo/Doskonałość, rastreamento/concentração, teleporte/resistência, armamentos/proteção/recinto e interrupção/reflexão/ruptura nos recortes descritos. Uma Energy, RNG/relógio/arena/transação existentes. UI para mestre/controlador, amostra reservada, prévia sem rolagem/rastreamento, origem e barreiras de restauração. [Inventário e limites](l09-inventario.md), [ADR0024](decisions/0024-l09-arsenais-raciais.md), [planejamento L10 somente documental](planejamento-l10.md). Homologação final: 1101 .NET/PostgreSQL+10 Node+73 Chromium=1184, zero falhas/pulos, exit0; relatório/logs registram duração e limites. Snapshot recuperável: `.tools/l09-final/manifest.json`, arquivos e patch sobre o HEAD L08.

Não fazer stage/commit da L09 sem novo aceite. Não iniciar L10/L11; sem push/deploy. Preservar pendências e limitações L07/L08. O conjunto não autoriza inventar conteúdo faltante, converter fixture geométrica em Klatka canônica ou ampliar Expert para colisões ainda isoladas. Os registros abaixo são históricos.

Autorização posterior do diretor: consolidar/exportar L08 após integridade e implementar L09 com contrato suficiente. Conferência inicial:73/73 hashes idênticos ao candidato homologado, HEAD/branch/índice corretos,459 caminhos auditados sem credencial privada detectada. Só documentação de aceite muda antes do commit L08; não repetir1138 testes sem mudança funcional. L09 permanece sem stage/commit, L10 só plano e sem L11/push/deploy. Identificação do commit e ZIP real será registrada no relatório L09 e manifesto externo. Os registros abaixo são históricos.

## Histórico L08-QA FINAL — parada para revisão

Candidato em `codex/l04-b`, HEAD preservado `ae5ee16fd7c03077a2dce84ff855228a46753ddda48391a61c35f7c9d7d16e61`, índice vazio. Snapshot inicial dos64 caminhos em `.tools/l08-qa-inicial` com manifesto/hashes/cópias e patch. **1138 testes aprovados =1059 .NET/PostgreSQL +10 Node +69 Chromium**, zero falhas/pulos, comando integral exit0/422,24s. Formato global, build, lint, TypeScript, seed e bundle309,44kB aprovados. [Relatório](l08-qa-relatorio.md) contém matriz de regras, defeitos, evidências, inventário, perguntas e limites; [ADR0023](decisions/0023-l08-liberacao-imposicao-qa.md) registra decisões de engenharia.

Prévia de Imposição sem RNG/resultado futuro, guard de colisão antes do risco e barreiras de checkpoint cerebral/acesso corrigidos. Manutenção conjunta explícita, incompatibilidade declarativa por grupo/fonte e controle simples do próprio controlador entregues. Identidades do pacto, efeitos temporizados complexos, relógios/custos não adaptados, outras prioridades e morte verdadeira versus correção administrativa da Relíquia continuam delimitados. Não apresentar o pacto canônico como aplicado automaticamente. A regressão cerebral5%→recuperação→10% e descanso longo sem cura passou novamente.

Próximo passo: revisar e obter aceite explícito antes de selecionar stage, commit português e ZIP do HEAD. **Não implementar L09**; existe somente [plano técnico](planejamento-l09.md). Sem commit, push, deploy ou alteração de AGENTS.md nesta execução. Os registros abaixo são históricos; estados antigos de DEV pendente foram superados pelo comunicado de origem1125 e pela homologação local atual1138.

## Histórico L08-F/HF1 — recuperação cerebral especializada

D1/E-HF1 aceito pelo diretor: 1044 .NET/PostgreSQL + 10 Node, zero falhas/pulos; build/formato/lint/bundle (309,02 kB), 55 caminhos pendentes, sem Chromium. [F — contrato e testes](l08-f-regeneracao-cerebral.md) inclui teste solicitado pelo QA: segunda tentativa lesionada, recuperação, terceira tentativa com 10% e descanso longo sem cura. Diretor confirmou a taxa vital de 40% Eref, metade em Mestre (20% antes de Controle/sobrecarga), ação bônus deliberada, inclusive cooldown sem lesão. DEV F: 1048/1049 .NET/PostgreSQL; HF1 corrige fixture de autorização (oculta `not_found`, visível sem controle `forbidden`), preservando a regra de sigilo e todas as regressões. Suíte integrada pendente no DEV. Pacto Thalya/Cronos e adaptadores de efeitos complexos continuam isolados; não autorizar L09, commit/push/deploy antes do aceite e da revisão das pendências.

Registros anteriores são históricos.

## L08-D1/E — candidato após C2 aprovado no DEV

C2 aprovado: 1038 .NET/PostgreSQL + 10 Node, zero falhas/pulos, build/formato/lint/bundle (308,53 kB); 51 caminhos pendentes. D1/E prepara executor de Imposição, estado cerebral e descanso; ver [contrato, escopo e limites](l08-d1-e-imposicao.md). DEV pendente; F e QA não concluídos. Sem stage/commit/push/deploy.

# Handoff — Dualidade

## L08-C2 — ciclos e controle do portador (preparado)

B2b/C1 aceito: 1032 .NET/PostgreSQL, 10 Node, frontend verde, 43 caminhos pendentes, sem Chromium. Diretor confirmou fim voluntário sempre gratuito, inclusive fora de combate. [C2](l08-c2-liberacao.md): manutenção indefinida, instantânea fixa atômica, fim fora de combate e controlador no recorte simples; seis novos casos preparados. DEV pendente, sem stage/commit/push/deploy. Registros abaixo são históricos.

## L08-B2b/C1 — abertura paga e ciclo (preparado)

B2a aprovado no DEV: 164 .NET/PostgreSQL, 10 Node, zero falhas/pulos, build/formato/lint/bundle verdes; 39 caminhos pendentes. A pedido do diretor, agrupamos abertura transacional, encerramento voluntário e ciclo finito em segundos no [contrato B2b/C1](l08-b2b-c1-liberacao.md). Cinco regressões preparadas; suíte .NET/PostgreSQL completa, Node e frontend pendentes no DEV. Outros relógios e efeitos estruturados temporizados, manutenção indefinida, instantânea, controlador e pacto permanecem pendentes. Sem stage/commit/push/deploy. Registros abaixo são históricos.

## L08-B2a — ação e fronteira do executor (preparado)

B1 aprovado no DEV: 162 .NET/PostgreSQL, 10 Node, build/formato/lint e bundle verdes; 37 caminhos pendentes. Diretor decidiu movimento sempre, encerramento voluntário gratuito no próprio turno sem restituição. [Contrato B2a](l08-b2a-fronteira.md): candidato atualizado e entradas manuais de abertura tipada/combate bloqueadas; registro legado sem política e fora de encontro preservado. Testes puros e PostgreSQL de recusa sem recibo preparados. B2b abertura transacional e C ciclo/encerramento ainda pendentes. Sem stage/commit/push/deploy. Registros abaixo são históricos.

## L08-B1 — candidato de abertura de Liberação (preparado)

A4b aprovado no DEV: 156 .NET/PostgreSQL, 10 Node, build/formato/lint/bundle verdes; 35 caminhos pendentes, HEAD ae5ee16. [Contrato B1](l08-b1-liberacao.md): candidato puro combina vínculo, origem, conhecimento, consentimento, ação e Energy em uma abertura sem risco neurológico; seis casos preparados, DEV pendente. B2 persistência, bloqueio do desvio manual e C ciclo/efeitos ainda não implementados. Sem stage/commit/push/deploy. Registros abaixo são históricos.

## L08-A4b — revelação progressiva (preparado)

A4a aprovado no DEV: 153 .NET/PostgreSQL, 10 Node, build/formato/lint/bundle verdes; 32 caminhos pendentes, HEAD ae5ee16. [Contrato A4b](l08-a4b-revelacao.md): comando GM e UI registram conhecimento individual do vínculo com revisão explícita, sem consentimento automático ou prova retroativa de uso. Três regressões preparadas (uma PostgreSQL); DEV pendente. B executor de Liberação e neurologia ainda pendentes. Sem stage/commit/push/deploy. Registros abaixo são históricos.

## L08-A4a — consentimento e conhecimento (preparado)

A3 aprovado no DEV: 149 .NET/PostgreSQL, 10 Node, build/formato/lint/bundle verdes; 30 caminhos pendentes, HEAD ae5ee16. [Contrato A4a](l08-a4a-consentimento.md): manifestação dependente conhecida de Liberação ativa não é vetada pela retirada unilateral; nova Liberação continua exigindo consentimento. Projeção exige conhecimento e vínculo autorizado, sem inferir revelação de efeito independente. Quatro regressões preparadas (uma PostgreSQL); DEV pendente. A4b revelação progressiva, B executor de Liberação e neurologia ainda pendentes. Sem stage/commit/push/deploy. Registros abaixo são históricos.

## L08-A3 — origem e titularidade (preparado)

A2-QA passou no DEV: 50 .NET/PostgreSQL (duas corridas reais), 10 Node, 24 caminhos pendentes, HEAD ae5ee16; sem falhas/pulos. [Contrato A3](l08-a3-origem.md): valida categoria, alma titular e fonte Relíquia após herança/importação e em execução; fecha abertura genérica da Imposição sem implementar executor. Compatibilidade de registro de Relíquia sem TechniqueId explícito preservada; consentimento/Liberação paga e estado neurológico continuam pendentes. Seis casos puros e um PostgreSQL preparados; validação focada DEV com banco descartável e frontend pendente. Sem commit/push/deploy. Registros abaixo são históricos.

## L08-A2-QA — concorrência PostgreSQL (preparado)

A2 passou no DEV: 46 .NET focados e 10 Node, formato/build aprovados, 22 caminhos pendentes. Dot solicitou teste de corrida real. [Contrato](l08-a2-qa-db.md): duas novas regressões PostgreSQL com lock observado, revisão atualizada, replay e persistência de vínculo/evento/recibo/outbox; sem alteração de produção. Execução DEV pendente; banco descartável obrigatório, sem commit/push/deploy. A3 após QA.

## L08-A2 — exclusividade de vínculo (preparado)

D0-R2 passou no DEV: 42 .NET focados, 10 Node, formato/build/lint e bundle aprovados; 20 caminhos pendentes sobre ae5ee16. Diretor confirmou sucesso de Imposição com movimento, tentativa sem turno intacto e Liberação de Maelgrave selada (desbloqueia Escrever). A2 fecha somente exclusividade bilateral de novos vínculos, preserva legado e A1/D0. [Contrato](l08-a2-vinculos.md), quatro novos casos preparados; execução DEV pendente. Sem commit/push/deploy; sem executor de Liberação/Imposição. Registros anteriores são históricos.

## L08-D0-R2 — tabela de Imposição (preparado)

L08-A1 passou no DEV: build/formato, 27 .NET focados e 10 Node sem falhas/pulos; seis caminhos pendentes, sem homologação integrada. Diretor aprovou Imposição (“Impor”) como nome da antiga Expansão de Domínio. Diretor resolveu P13: tentativa válida frustrada por lesão perde o turno inteiro (principal, bônus e movimento restantes), Energy integral, contador+1 e CD imediato. Baseline de risco e intervalo mantida para playtest. [Contrato D0](l08-d0-imposicao.md): cálculo puro, 15 casos .NET preparados, sem executor/RNG/estado persistido ou nova regra de descanso. A1 preservado sem commit; D0 aguarda teste e aceite.

## L08-A1 — integridade do vínculo e Liberação (preparado)

19/12/2026. GO do diretor para L08 após L07 consolidado em `ae5ee16`. Recorte inicial: fechamento de estado de Liberação por destruição registrada, preservando consentimento, vínculo, maestria e instâncias explicitamente independentes. Quatro regressões .NET preparadas; execução DEV pendente. [Contrato](l08-a1-vinculos.md). Não habilita executor automático de Liberação ou Expansão, nem altera custos. Sem commit/push/deploy; aguardar aceite.

## L07-QA2 - aceite integrado

L07 (sol ambiental, corrosao maldita e regeneracao) homologado e aprovado pelo diretor em 19/12/2026 no recorte entregue: **980 .NET/PostgreSQL + 10 Node + 66 Chromium = 1056 aprovados, zero falhas/pulos**. QA1 de dados fisicos e sigilo incluido. [Relatorio final](l07-qa-relatorio.md). Colisoes isoladas, Expert em salvas/variantes/trajetorias e neurologia permanecem pendentes. L08 exige novo GO; sem push/deploy. Registros anteriores sao historicos.

## L07-REG — candidato para QA, 19/12/2026

Diretor autorizou regeneração incremental e resolveu vital/parcial/Moribundo/Expert/Mestre, incluindo a opçãoB antes da sobrevivência no fim do turno normal. Base b7a587a, branch codex/l04-b; os32 arquivos SOL/COR foram preservados com snapshot e hashes antes de editar. Implementados motor, automática paga, deliberada bônus, anatomia, Expert e janela vital persistente, com revisão/autorização/rollback/replay e sigilo. [Relatório REG](l07-regeneracao-relatorio.md) e [ADR0022](decisions/0022-l07-regeneracao.md) registram escopo, limites, inventário e exportação segura. **970 .NET/PostgreSQL +10 Node +66 Chromium =1046 testes aprovados, zero falhas/pulos**. Build, formato global, seed sintético, lint e bundle aprovados (maior chunk307,41kB, teto500kB; total558,21kB). Homologação final exit0. Parar para auditoria e aceite; sem stage/commit/push/deploy ou L08. Registros anteriores abaixo são históricos.

## L07-SOL/COR — candidato para QA, 19/12/2026

Base aprovada `b7a587a`, branch `codex/l04-b`, working tree inicialmente limpa. Implementados exclusivamente sol ambiental e Corrosão Maldita: floor por tick0,15/0,075, exposição autoritativa ao fim da rodada global e drenagem antes da manutenção com saldo restante. Fronteiras sem prioridade autoral continuam isoladas; L06/P07 preservados. **931 .NET/PostgreSQL +10 Node +65 Chromium =1006 testes aprovados, zero falhas/pulos**. Build, formato global, seed sintético, lint e orçamento de bundle aprovados. [Relatório](l07-sol-corrosao-relatorio.md) contém evidências, inventário, limitações e perguntas remanescentes; [ADR0021](decisions/0021-l07-sol-corrosao.md) registra as decisões. Parar para auditoria do Leonardo e aceite do diretor. Sem stage/commit/push/deploy; regeneração e L08 não autorizados. Registros anteriores abaixo são históricos.

## L06-QA.3 - aceite integrado

L06 (Trwanie) homologado no DEV e aprovado para consolidacao local pelo diretor. Base anterior `d833dfa`, branch `codex/l04-b`. **904 .NET/PostgreSQL + 10 Node + 64 Chromium = 978 testes aprovados, zero falhas/pulos**. Build, formato global, lint, seed sintetico e bundle aprovados. [Relatorio final](l06-qa-relatorio.md) registra as quatro decisoes finais, escopo e limites. Os registros anteriores sao historicos. L07 exige autorizacao separada; sem push/deploy.

## L06-QA2b.3 — Homologação da escolha divina (preparado)

QA2b.2 aprovada no DEV: 6 novos casos .NET, 51 regressões, 10 Node, build/formato/lint/web e bundle 305,12 kB aprovados; 87 caminhos pendentes, HEAD real `d833dfa`. QA2b.3 acrescenta um caso PostgreSQL via serviço e um cenário Chromium para a decisão de manutenção, sem mudança de produção. [Contrato](l06-qa2b3.md). Homologação integrada prevista 904 .NET/PostgreSQL + 10 Node + 64 Chromium = 978, não observada neste ambiente. Sem stage/commit/push/deploy; aguardar resultados e aceite explícito antes de consolidar L06. L07 bloqueado.

## L06-QA2b.2 — Decisão de manutenção persistente (preparado)

QA2b.1 aprovado no DEV: 8 novos casos, 43 regressões e 10 Node; sem commit. QA2b.2 integra escolha simultânea, janela privada, comando autorizado e UI; 6 casos .NET novos preparados, execução DEV pendente. Ver [contrato](l06-qa2b2.md). QA real PostgreSQL/Chromium e homologação permanecem pendentes. Não iniciar L07, sem stage/commit/push/deploy.

## Continuidade atual — L06-QA2b.1 (candidato puro)

QA2a aprovado pelo diretor: build/format verdes, 43 .NET focados e 10 Node, zero falhas/pulos; HEAD real `d833dfa`, 77 caminhos pendentes, sem stage/commit. QA2b.1 prepara candidato puro de pagamento conjunto Hartowanie/Trwanie, com soma do Limite, cotação individual, decisão explícita quando apenas uma manutenção pode ser paga, ausência de débito em prévia e distinção entre insuficiência e erro técnico. Oito casos .NET preparados. [Contrato](l06-qa2b1.md). Ainda não ligado à fronteira global: decisão persistida, transporte, autorização, retomada e UI seguem QA2b.2+. Guard anterior preservado; sem L07, commit, push/deploy.

## L06-QA2a — fechamento e regressões (preparado)

Diretor confirmou quatro decisões pós-D/E: prioridade de manutenção Hartowanie/Trwanie por escolha do controlador quando saldo insuficiente; Expert não reage a oportunidades/contra-ataques; membros reconstruídos indestrutíveis durante Trwanie; encerramento imediato ao fim do encontro. QA2a implementa os três últimos e registra a primeira; QA2b precisa de escolha persistente/autorizada na fronteira e permanece pendente. Baseline real d833dfa + candidato Codex de 76 arquivos, 955 testes reportados. [Contrato QA2a](l06-qa2a.md). Sete casos .NET preparados, execução DEV pendente. Sem commit, push ou deploy. Não iniciar L07.


## Continuidade atual — L06-D/E, 18/12/2026

HEAD continua `d833dfa` em `codex/l04-b`, sem commit. Diretor aceitou o núcleo A/B/C como base e autorizou D/E/homologação; preservar todo o diff local. Implementados ciclo convencional, custo3000/upkeep400, duração limitada por rank, fim gratuito no próprio turno, Expert antes de RNG na janela atual e Mestre por anatomia efetiva temporária. [Relatório atualizado](l06-trwanie-relatorio.md) e [ADR0020](decisions/0020-l06-trwanie-ciclo-expert-mestre.md) descrevem testes, fonte, limitação e perguntas agrupadas. P07 continua resolvida. **Homologação integrada: 882 .NET/PostgreSQL +10 Node +63 Chromium =955, zero falhas/pulados.** Build completo, formato global, lint e bundle aprovados; logs `.tools/l06-de-acceptance-final.log` e `.tools/l06-de-dotnet-post-audit.log`. Parar para QA do Leonardo; não iniciar L07/L08+, não fazer commit/push/deploy. Relatos anteriores abaixo são históricos.

## Estado atual — L06 candidato, 18/12/2026

HEAD continua `d833dfa`, branch `codex/l04-b`; alterações L06 locais, sem commit. Diretor autorizou somente L06 e resolveu P07 durante a execução: elevação do máximo persistente vinculada à redução original; remoção completa da maldição restaura o máximo normal, nunca soma o ajuste duas vezes. Núcleo implementado com fila/recibo, supressão física declarada e integração aos caminhos existentes de combate/Recursos. [Relatório](l06-trwanie-relatorio.md) contém resultados reais, limites, testes e arquivos; [ADR 0019](decisions/0019-l06-trwanie-proveniencia.md) detalha a proveniência. Não ampliar novas reduções cumulativas ou prioridades simultâneas sem regra. Parar para QA; sem L07, commit, push ou deploy. Consolidar commit em português e checkpoint somente após aprovação explícita, conforme protocolo incremental vigente.

Validação integrada final: **860 .NET/PostgreSQL + 10 Node + 62 Chromium = 932**, sem falhas/pulados. Build completo, formato e lint aprovados. Log `.tools/l06-acceptance.log`; PostgreSQL descartável encerrado ao fim, dados e logs preservados. QA do candidato ainda pendente.

Os parágrafos abaixo registram entregas anteriores, não o estado do candidato L06.

L05-QA: suite integrada DEV concluida com sucesso. .NET/PostgreSQL: 847; Node: 10; Chromium: 61; total: 918. Consulte docs/l05-qa-relatorio.md para escopo e pendencias. L06 aguarda aceite do diretor.

**Checkpoint DEV `6e23fe7` (branch `codex/l04-b`):** proprietário informou sucesso do L04-QA após HF1; ZIP real formatado recebido e verificado. Contagem final não recebida; último log antes de HF1 tinha 808/808 .NET, 10/10 Node e 57/60 Chromium. HF1 presente no ZIP. Desenho do cilindro e classificação definitiva da cura do Lebensraub pendentes. L05-A aprovado pelo diretor sem contagens; o ZIP HEAD ainda é 6e23fe7. L05-B aprovado no DEV pelo diretor, sem contagens; reconstruído A+B para preparar [L05-C](l05-c-hartowanie-combate.md). Consolidar B aprovado antes de aplicar C; o estado reservado integra proteção e fronteira global; comandos, UI e homologação pendentes. Sem push/deploy. L05-C aprovado pelo diretor, sem contagens. L05-D1 preparado: ativação autorizada e UI, D2 aguarda decisão do encerramento voluntário; ainda sem QA multiplayer. D1 + HF1 aprovados pelo diretor sem contagens; D2a preparado apenas para testes multiplayer da ativação, incluindo manutenção e reconexão. D2a aprovado pelo diretor sem contagens. D2b preparado: diretor escolheu próprio turno e gratuito; validação/execução de encerramento, UI e testes. [Contrato](l05-d2b-hartowanie-encerramento.md). QA integrado pendente. Registros abaixo são históricos e não descrevem HEAD atual.

## Git e checkpoint

- Branch real: `codex/l04-b`; HEAD `af898f2c1655c77174972846709d38b45c9429046b4d779792aa3618f8e42eea`.
- Esse commit consolida somente L04-B aprovado, mensagem “Integra Strahl convencional ao combate e fecha desvio da ativação genérica”. Diff recebido23 arquivos confirmado; revisão localizada corrigiu política Strahl na ativação manual genérica, que podia aplicar efeito sem os gates de combate. B final24 arquivos;60 regressões afetadas passaram. Não repetidos os363 testes anteriores por formalidade do aceite.
- ZIP aprovado via git archive: `C:\Users\Gustavo\Downloads\Dualidade\Checkpoints\Dualidade-af898f2.zip`; SHA256 `7EAB55AF03A940935D7A06C25017B2ACECDC4BEADF6057B77F8B55BD5EA9BB53`,345 entradas.326 caminhos versionados/candidatos e assinaturas sensíveis revisados; sem padrões privados identificados, dependências/.tools/dumps excluídos. Metadados em `.tools/l04-b-approved-checkpoint-final.json`.
- Diff C1:32 arquivos,27 edições/5 novos;13 métodos.NET/33 casos novos e2 cenários Chromium. Nenhuma migração SQL/dependência/importação autoral. Não misturar arquivos reservados ignorados. AGENTS interno segue local/ignorado; AGENTS raiz atualizado ao escopo atual.

## Fontes e decisões atuais

Ler AGENTS aplicáveis, [relatório C1](l04-c1-relatorio.md), [progresso](progress.md), ADR0016 e [ADR0017](decisions/0017-l04-c1-especializacoes.md). Consultar normas/catálogo apenas nas seções pertinentes. As propostas antigas de DM03/desconto vital e composição pendente não substituem as decisões recentes.

O prompt atual aprovou composição multiplicativa DM02×DM03×DM04 antes de crítico/mitigação, precisão intermediária, floor final de dano e ceil final de Energy. Diretor confirmou no chat: Mestre dispara convencional ao entrar em **2m fixos**, **sem nova defesa ativa**, seguindo oportunidade existente. Movimento forçado, teleporte e Desengajar conservam exclusões do motor anterior. Não restou decisão autoral bloqueante de C1; pendências de outros lotes permanecem abertas.

## Implementação

- StrahlRules continua sendo a ligação entre DefinitionPin verificada/racial/Eligible/Known, perfil aprovado, política individual e acesso racial atual. Não inventa IDs canônicos ou aquisição. Generic Combat/Manifestation/Resource mantêm seus guards; avulso que zera HP continua bloqueado. Fixture compartilha constantes/liquidação com executor real.
- StrahlTalentRules identifica efeitos tipados somente em revisões publicadas/verificadas realmente adquiridas, com versão/custo/requisitos/limites compatíveis. DM01 +2 acerto; DM02 ×1,15 dano convencional; DM03 por distância atual(≤1,5m×1,50;≤3m×1,25;≤6m×1,10;demais×1), nunca desconto vital. Arena usa volumes; fora, coordenadas aprovadas manualmente.
- DM04 é escolha explícita: ×1,50 dano/ref, ref7.500 e denominador vital7.500.2 usos/curto, restaurados também por longo via contador/descanso de talento existente. Só o candidato comprometido consome uso, inclusive erro. Sem cooldown paralelo. Composição:800/920/1.200/1.380/2.070, crítico3.105. Controle80%/saldo4.000:demanda9.375, déficit5.375, HPmax1.000→717HP.
- Expert4+ ignora só cobertura2/5; preserva paredes/linha de efeito/total/percepção/defesas. Mestre5 reutiliza crossing/janelas/IDs elegíveis de oportunidade na arena e geometria manual. Revalida acesso, reação, vida/condições, controle/pagamento e percepção/visibilidade antes de oferecer; não revela mover oculto.
- Reação Mestre sem principal/defesa extra/cadeias. Compromisso Energy/sobrecarga/reação → disparo → liquidação vital Alive/Dying/Dead em uma transação. Fronteiras e comandos persistidos impedem repetir oportunidade. Se mover cair, interrompe; caso contrário, arena pede revisão de continuação. Mesmo que quem reage morra, a cobrança e o disparo ficam registrados juntos.
- Consentimento de DM04/custo/usos/HP fixado na declaração e trajetória; fingerprint de plano distingue normal/amplificado. Prévia não altera estado. Alteração de custo vital exige novo consentimento; nenhuma janela pós-compromisso pode ser abandonada para escapar do custo.
- Controle compartilhado não transfere conhecimento: janela Mestre e permissão de resposta verificam o alvo por espectador. Um controlador que não o vê/localiza não recebe janela nem consegue disparar por conhecer seu ID.
- UI existente mostra benefícios, proximidade/dano, opção DM04/usos, Energy/vital/aviso de queda ou morte e Strahl entre respostas elegíveis. Metadados só ao controlador/mestre; exportação/hub/projeções preservados. Uso esgotado desmarca visualmente a opção e permite disparo normal.

## Verificação real desta sessão

- SDK10.0.405/Node24.21.0/npm11.19.0 e dependências já presentes. Sem reinstalação ou suíte integrada completa.
- Reutilizado cluster descartável `.tools/pg-l04b-disposable-20261218`,127.0.0.1:54339, somente dualidade_l04b_test/e2e. Porta livre antes de iniciar e host/porta conferidos no log do servidor; sem conexão de campanha real.
- Format/verify-format/build:exit0; build0 warnings/erros. **395.NET/PostgreSQL +10 Node +4 Chromium**,0 falhas/pulos. Lint/TypeScript/build:exit0; maior chunk **302.986bytes**(<500.000).
- Novos testes cobrem composição/limites, aquisição/versão, distância após movimento,0/1/2 usos/descanso/erro/rejeição/cancelamento, Expert0/2/5/total, Mestre indisponível/entrada/percepção/três fronteiras vitais/retomada/interrupção, snapshot/reconexão/replay concorrente e rollback ao falhar outbox. Chromium inclui DM04/Mestre reconectado/avisos/replay/sigilo e2 regressões B sem talentos.
- Os3 casos de retomada foram reforçados com uma segunda reação disponível e passaram novamente; não reabrem a mesma fronteira. Não somar aos395. Cluster/helper próprios encerrados depois da validação; dados preservados. Reexecução local requer iniciar `.tools/run-pg-l04b.mjs` e fornecer as mesmas conexões descartáveis, sem usar banco real.
- Evidências: `.tools/l04-c1-{format,format-verify,build,dotnet,node,web-lint,web-build,chromium}.{log,exit}`; filtro exato em `.tools/l04-c1-dotnet-filter.txt`. Ver relatório para tentativas intermediárias corrigidas. Não somar execuções intermediárias aos395 finais.
- Evidências anteriores350.NET/10Node/3Chromium são do aceite B; baseline675.NET/10Node/51Chromium é histórico ainda anterior. Docker/CI remoto não verificados.

## Limites e protocolo

Sem variantes, aprendizagem automática/importação autoral em massa, Hartowanie, Trwanie completo, novas Corrosão/regeneração ou exceções de Ressurgimento. Catálogos incompletos/requisitos não resolvidos não recebem benefícios automaticamente. Não finalizar L04.

Aguardar QA e aprovação explícita antes de consolidar C1. Só depois: selecionar arquivos correspondentes, commit local em português, auditoria de sensíveis e ZIP identificado pelo commit em `C:\Users\Gustavo\Downloads\Dualidade\Checkpoints`. C2 exige nova autorização. Manter branch atual e preservar pendências; sem push/deploy/destruição.
