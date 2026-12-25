# Dualidade — continuidade vigente (24/12/2026)

**COMECE AQUI em todo chat novo.** Fase 09 continua em execução; não está concluída. A etapa A — ContinuityCorrections — está homologada (**2.490/2.490; 381 caminhos**); P1-A (catálogo imutável) está homologada (HF4 REV2, **2.525/2.525; 394/394 overlays**); e **C1 — orçamento N+1 — está FORMALMENTE HOMOLOGADA** (HF4 TESTS ONLY, **2.521/2.521; 386/386 overlays**). P1-B (empate nas manobras) e P1-C (Chromium integral) tiveram execução verde na HF1 Kotwica: **2.609/2.609 testes únicos**, zero falhas/skips/flakes, BASE **396/396** e pins/guards **14/14**; o aceite documental formal de P1-B/P1-C continua pendente. HEAD permanece `9f12a43e8a805dfb5c1e74c8d81d88bb532af1d795089b2c8219b3249c0abc06`; working tree sem commit. **Atualização de 25/12/2026:** C2 e B estão implementadas, com GO de QA local da Dot; falta rodar a suíte no ambiente oficial (Windows, PostgreSQL 18). Os próximos recortes são D (estatísticas de combate) e F1 (recompensa configurada antes da luta, sem pagar).

**Sincronização documental REV2:** preserva a BASE396 (396/396) e acrescenta `Dualidade_Codex/01_REGRAS_NORMATIVAS.md`, arquivo tracked e limpo no preimage stage 0, como o 397º caminho do overlay. Após a aplicação, o overlay e o status esperado são **397/397 = 396 caminhos BASE + 1 Codex**. O índice Git permanece limpo; não há staging, commit, push ou deploy.

**Evidência A:** pacote `Dualidade_G09-MEGA2_ContinuityCorrections_Leo.zip`, SHA-256 `df5504b2d1a2548823ace3bf58ce6911ccc690fbf05416e61a19da96d9001d0f`; evidência `evidencias-20261223-211854831.zip`, SHA-256 `33e58b2cc8b301c981efc7ce6e3893af805118bd7f6fe86f9192b28460a4c5a2`. 2.351 .NET/PG, 28 documentais, 76 web e 35 Chromium headless aprovados; build 13,52 s, zero avisos/erros. Não recontar testes focados isolados fora da suíte.

**Evidência C1 — HF4 TESTS ONLY:** pacote `Dualidade_G09-MEGA2_MasteryBudgetC1_HF4_TESTS_ONLY.zip`, 54.032 bytes, SHA-256 `bfc3f06a2b22366aafe45b3e6266fa8576f5041c0f28d587405299e2f77c1d26`; evidência `evidencias-20261223-232652608.zip`, 1.572.357 bytes, SHA-256 `e4325f2ea1ff2ce1d94120b2a54441ce0ba2c23570f261c3a71b50cf643c8d25`. .NET/PG 2.363/2.363 + Node documental 28/28 + Node web 76/76 + Chromium 54/54 = **2.521/2.521**, zero falhas/skips; overlay 386/386. C1 está homologada; não reaplicar nem reabrir sua homologação.

**Evidência P1-A:** HF4 REV2, pacote SHA-256 `5c589da12440cdb6a12e96dbbee3fcd8e3796f53600f208e5e53b2d59152bb09`; evidência SHA-256 `6054b9737d4e414171b86dacd791dec29e4651c2b1383fbbeec55839364dedd5`; 2.367 .NET/PG + 28 Node documental + 76 Node web + 54 Chromium = **2.525/2.525**; BASE/overlay 394/394. Barreira L08 preservada; `archiveOnly` permanece fixture sintética, não fluxo de remoção de fontes.

**Evidência P1-B/P1-C — HF1 Kotwica:** pacote `Dualidade_G09_P1B_KotwicaTieFixture_HF1_TESTS_ONLY.zip`, 42,111 bytes, SHA-256 `17b4e88581267c000167231774f0185ed1198a6631a4ad45224968591b749192`; evidência `evidencias-P1B-KOTWICA-HF1-20261224-062825264.zip`, 1,565,194 bytes, SHA-256 `6f7e08967098a0871acb56091b20e8198c08614412cf3d6a4f210cb3853fe318`. .NET/PG 2.381/2.381 + Node documental 28/28 + Node web 76/76 + Chromium 124/124 em 16 specs = **2.609/2.609 únicos**. O teste direcionado Kotwica 1/1 é adicional e não foi contado novamente. Build 5,41 s sem warnings/errors; formatter, web build/lint e `git diff --check` PASS; índice vazio; HEAD preservado; banco `dualidade_test_g09qa_utf8` (UTF8), PostgreSQL original PID 1724/porta 54329 preservado; benchmark 1.000 = 441,338 ms. BASE/overlay 396/396 e pins/guards 14/14 conferidos independentemente. Sem stage/commit/push/deploy.

## Estado de execução e gates

- **A — ContinuityCorrections: HOMOLOGADA.** Mental/v2 sintético, v1 reservada, correção do midpoint decimal e regressões aprovadas. Nenhuma promoção de MT, XP legado ou integração operacional.
- **P1-A — HOMOLOGADA.** Catálogo imutável/proveniência, HF4 REV2: 2.525/2.525, 394/394; barreira L08 preservada.
- **P1-B — EXECUÇÃO VERDE; AGUARDANDO HOMOLOGAÇÃO FORMAL.** Disputas reais dado×dado rerrolam ambos até haver vencedor; o fix de produção está em `src/Dualidade.Rules/CombatManeuvers.cs` (SHA `8142a057ce40704c8e9dd2d78eae1e375b89b022dbd8685bd90267e6022408f1`, 9.489 bytes). HF1 é somente teste: `RacialArsenalHf1AdditionalTests.cs` SHA `09248677b6226a4642f0991d1a489432f490eae504620c0ab866d2410eb8711a`; o teste de nove manobras `CombatManeuverTieTests.cs` permanece SHA `25c27b8ba68184b3ff274920ecd6494ad7ea10f27a2e22fb324e8686e23bda12`. Kotwica: empate 10/10 seguido de vitória do defensor 10/11, quatro dados registrados, escolha Strength preservada, sem deslocamento e sem cobrança/ação duplicada.
- **P1-C — EXECUÇÃO VERDE; AGUARDANDO HOMOLOGAÇÃO FORMAL.** Chromium headless 124/124 em todos os 16 specs; zero falhas, skips ou flakes.
- **P2-B — PRÓXIMO TESTE TÉCNICO, NÃO EXECUTADO.** Reproduzir a colisão potencial de ID de parcela vital em dois pagamentos avulsos não letais de Strahl no mesmo instante, após reposição legítima de Energy. Somente teste RED/TESTS ONLY independente depois da homologação formal P1-B/P1-C e aplicação documental; nenhuma regra ou produção alterada.
- **P2-A — FONTE NORMATIVA RECUPERADA; REPRODUÇÃO TÉCNICA PENDENTE.** ADR 0004, linha 15, define revisão `EnergyPolicy` de mesmo ID/versão como imutável, bloqueia edição durante encontro travado e permite corrigir visibilidade sem alterar a regra. Plano TESTS ONLY preparado; não há decisão autoral pendente.
- **B — relações entre maestrias: IMPLEMENTADA, GO DE QA LOCAL (25/12/2026); AMBIENTE OFICIAL PENDENTE.** São seis pares, recíprocos e não transitivos, com fonte recuperada e conferida pela Dot no original; ausência de relação conhecida é diferente de relação desconhecida. Nenhum executor usa a tabela ainda. Vox e manifestações sobrenaturais continuam sem definição. Contrato em [mega2-mastery-relations-b.md](docs/fase09/mega2-mastery-relations-b.md).
- **C1 — orçamento N+1: HOMOLOGADA.** HF4 TESTS ONLY: 2.521/2.521, zero falhas/skips, 386/386 overlays; evidência e SHA acima. Dois pontos no nível 1 e +1 por nível; somente `PurchasedPoints` consome. Legado acima de N+1 só é aceito até o teto histórico comprovável `3+2(N−1)`; acima dele a ficha é inválida. Custos não unitários de campanha permanecem armazenados, mas bloqueiam toda compra nova até adoção explícita de `[0,1,1,1,1,1]`; nada é reescrito automaticamente. Geração nova permanece estrita. Não reaplicar C1.
- **C2 — XP legado: IMPLEMENTADA, GO DE QA LOCAL (25/12/2026); AMBIENTE OFICIAL PENDENTE.** `Experience` é só arquivo: nada soma, converte ou zera. O progresso novo é `LearningPercent`, começa em 0,00% e nenhum comando o concede antes de F. Contrato e provas em [mega2-mastery-xp-archive-c2.md](docs/fase09/mega2-mastery-xp-archive-c2.md). Sem integração com combate.
- **D/E/F — estatísticas, participação e recompensa:** D0, o [inventário do que o combate registra](docs/fase09/mega2-combat-analytics-d0.md), está pronto. [D1](docs/fase09/mega2-combat-analytics-d1.md) acumula o placar durante a luta, sem recompensa, e tem GO de QA local. [D2](docs/fase09/mega2-combat-analytics-d2.md) mostra esse registro só ao mestre, como dado bruto, e aguarda auditoria. [F1](docs/fase09/mega2-combat-reward-f1.md) guarda a recompensa que o mestre escolhe ao criar o encontro, sem pagar, e tem GO de QA local. E e o pagamento dependem de decisão do autor. A recompensa vem depois das resoluções e de Trwanie.
- **G/H — MT manual e MasteryGenerationPilot:** gates próprios, sem publicação automática. N7–10 de geração ordinária continuam fechados.

## Planejamento completo e retomada

- [Registro vigente: decisões reconciliadas, correções, backlog, critérios de aceite e handoff](docs/fase09/CONTINUIDADE.md) — ler antes de qualquer alteração; prevalece sobre propostas e históricos incompatíveis.
- [Índice técnico da Fase 09](docs/fase09/README.md), [contrato C1](docs/fase09/mega2-mastery-budget-c1.md), [planejamento original](docs/planejamento-fase-09.md), [matriz de decisões](docs/fase09/06-matriz-decisoes.md), [contratos](docs/fase09/02-contratos.md), [QA](docs/fase09/03-entregas-e-qa.md) e [operação](docs/fase09/04-operacao-e-retomada.md). Ler fonte autoral, decisões posteriores, documento do recorte e código real; um índice histórico não concede autorização.
- MEGA1: geração/confirmação restrita e catálogo inicial revisado. MEGA2: origens, genética, equipamentos, Vox, Relíquias, exceções, talentos e laboratório de aprendizado; C1 trata apenas do orçamento de compra e versionamento de geração. C2 trata apenas do arquivamento de XP legado e compatibilidade. Nenhum dos dois ativa XP de combate.
- MEGA3 (planejado): arsenal, capacidades, especialização contextual, templates, inteligência de escolha, IP com cobertura explícita, edição administrativa e QA. MEGA4 (planejado): auditoria global, QA visual/PG, documentação e handoff. F10 bots e F11 laboratório continuam fora desta autorização.

## Protocolo Leo + Dot

Gustavo decide regras e cânone; Leo responde por arquitetura, código, pacotes e homologação; Dot executa no Windows, revisa independentemente e recupera fontes. Diferenciar aprovação autoral, hipótese de balanceamento, escolha técnica e implementação homologada. Não usar testes verdes como prova de fidelidade à lore. Documentar fonte → regra → executor → teste e qualquer revisão posterior. A Dot não altera o repositório manualmente; recebe ZIP, audita diffs/manifesto/SHA, aplica somente após aceite e executa o comando exato.

Execução noninteractive/headless em segundo plano, sem mouse/teclado, PostgreSQL preservado, banco QA UTF8 separado, nenhuma campanha real, sem stage/commit/push/deploy. Não avançar sobre falha, divergência, lacuna de proveniência ou decisão autoral não resolvida. GO para uma etapa não promove catálogo nem autoriza etapas futuras.

---

# Histórico anterior (preservado; status abaixo pode estar superado)

## Fase09 — planejamento documental preparado

Consolidação da08 publicada na main por fast-forward, commit3d061fb; checkpoint principal com547 arquivos conferidos contra Git e extração. [Planejamento da09](docs/planejamento-fase-09.md) preparado em atualização exclusivamente documental, sem implementação, conteúdo real ou bot. Fase09 aguardando GO de implementação do diretor. Os HEADs finais e checkpoints correspondentes ficam no relatório externo de encerramento.

# Fase 08 — encerramento definitivo aprovado

Gustavo (diretor/CEO) aprovou expressamente L11-QA-HF1 após auditoria independente de Leonardo (CTO), sem defeito bloqueante ou necessidade de HF2. **Fase08 tecnicamente encerrada:1203 .NET/PostgreSQL +20 Node +86 Chromium =1309 aprovados, zero falhas/pulos, exit0,510,79s.** Os388 hashes funcionais homologados permanecem preservados. Consolidação local, push da branch de desenvolvimento, integração e push da main e checkpoint definitivo autorizados; sem deploy manual, force push, exclusão de branches ou implementação da Fase09.

[Encerramento e pendências](docs/fase-08-encerramento.md) é a referência atual. Os registros abaixo são históricos; suas restrições operacionais incompatíveis foram superadas por este aceite. Conteúdo reservado continua excluído. Fase09 aguarda GO de implementação do diretor; sua preparação documental está autorizada após a consolidação integral da08.

## Registros históricos preservados

## L09 homologado para consolidação —20/12/2026

1172 .NET/PostgreSQL +10 Node +82 Chromium = 1264 aprovados; zero falhas/pulos; exit0. Condições do aceite HF2 cumpridas; consolidação e git archive autorizados. Relatório: docs/l09-qa-hf2-relatorio.md. Sem push/deploy ou implementação L10/L11.

## Encerramento L09 — HF2,20/12/2026

Diretor aprovou o recorte HF1 condicionado à correção residual. Kotwica não acumula no mesmo deslocamento: primeira contribuição validamente comprometida pela iniciativa prevalece; próximas ficam inelegíveis, sem cobrança ou sobrescrita. Recusa/perda de requisitos antes do compromisso permite ao próximo reagir. Deslocamento independente tem compromisso próprio. Doskonałość, Expert/Mestre e disputa original preservados. Bastion convencional/Fortaleza continuam compondo conforme HF1. [Relatório HF2](docs/l09-qa-hf2-relatorio.md). Consolidação local autorizada após homologação integral; sem push/deploy/L10/L11. Cronos/Thalya continuam discussão autoral, sem pacto antigo cadastrado.

# Dualidade

Mesa web para mestrar o RPG autoral Dualidade. **Fases 00–07 e recorte L08 aprovados**, preservando as limitações de cada entrega. L08 homologado com1138 testes e autorizado para consolidação local; [relatório e limites](docs/l08-qa-relatorio.md). Operação L09 autorizada como candidato separado, sem commit até novo aceite. L10 somente planejamento. Sem push ou deploy. As seções de entregas anteriores abaixo são históricas.

O pacote original reservado está em [Dualidade_Codex](Dualidade_Codex/README.md), preservado localmente fora dos commits. O conteúdo e a lore pertencem ao autor. A plataforma tem login, campanhas, fichas, Energy/tempo/saúde, patrimônio, duelo headless e arena com navegação autoritativa e conhecimento filtrado. Manifestações canônicas continuam nas fases correspondentes.

## Usar a fase 07

Execute `./scripts/dev.ps1 migrate` para aplicar 001–008 e abra **Mesa** na campanha. Ela reúne HUD autorizado, arena, combate, histórico e acesso a fichas, inventário, conhecimento e descanso. Reações persistem entre seções/reconexões; prévias e confirmações continuam antes de cobrar/rolar. O cliente detecta lacunas, suspende controles antigos e recebe um snapshot autorizado novo.

O mestre prepara encontro/mapa/participantes pelos editores existentes e define alianças/controladores com motivo e confirmação. **Ferramentas da mesa** oferece pausa/retomada, correção de um trecho inteiro em fronteira segura e migração excepcional de perfis/pins aprovados. A correção mostra ações dependentes, conserva permissões/auditoria/recibos e não reutiliza RNG consumido. Revisões normais permanecem fixadas; instâncias ativas não são reescritas pela migração.

Como operar e limites: [guia da mesa](docs/table-guide.md), [ADR 0009](docs/decisions/0009-multiplayer-table.md) e [relatório](docs/progress.md). Aceite local: **178 .NET + 34 Chromium**, sem falhas/pulados; build/lint/migração aprovados. Pendências preservadas. Docker/CI remoto não verificados. Parado para QA, sem iniciar a fase 08.

## Usar a fase 06

Execute `./scripts/dev.ps1 migrate` para aplicar a migração 007. Em **Combate**, prepare o encontro; em **Arena**, o mestre salva um mapa/revisão, confirma dimensões, modos e percepção dos participantes e abre a instância. Sem mapa, o duelo da fase 05 continua disponível. Com mapa vinculado, movimento/ataque usam o planejador compartilhado da arena.

A arena oferece pan/zoom e controles por teclado, régua XYZ, altitude, terreno/volumes, alcance, região alcançável e prévia de rota. O servidor calcula A*/Dijkstra usando o mapa percebido, valida os segmentos e só executa após confirmação. Aproximação parcial é explícita e não gasta ataque. Oportunidade/efeito pausa o trajeto; reconexão conserva a janela e a continuação exige nova revisão. Muralhas dinâmicas atualizam a navegação.

Dimensões e capacidades exigem aprovação do mestre. Arte não define colisão. Saltos/Przeskok sem política aprovada continuam manuais; não foram inventados poderes ou tamanhos canônicos. A correção de escudos, integridade vigente, limites genéricos de dano e pendências das fases anteriores permanecem.

Correções após QA: ataque mental aprovado já em alcance resolve com movimento zero sob Agarrado/Paralisado. A oportunidade persiste quais ataques cruzaram o próprio alcance; a lança não substitui a adaga que disparou a janela. Interface, confirmação e reconexão respeitam essa lista e os requisitos atuais.

O novo ajuste de ocupação faz a parcial terminar no último nó legal dentro do orçamento, mostrando o custo desse prefixo. Ao arrastar, passagem e destino consideram ambos os corpos no planejador e na execução; a região alcançável usa a mesma verificação. Quem é arrastado conserva sua posição relativa, inclusive como alvo de ataque. Prévia continua no mapa percebido, execução na cena completa.

Preparação e contrato: [guia da arena](docs/arena-guide.md). Geometria, benchmark, sigilo e limites: [ADR 0008](docs/decisions/0008-spatial-navigation.md). Resultados e rastreabilidade: [progresso](docs/progress.md). Aceite local da fase 06 após correções: **170 testes .NET + 29 Chromium**, sem falhas/pulados. O diretor aprovou esse aceite e autorizou a fase 07. Docker/CI remoto não verificados.

## Usar a fase 05

Execute `./scripts/dev.ps1 migrate` para aplicar também a migração 006, que apenas acrescenta metadados opcionais de encontros. Abra **Combate** na campanha. O mestre prepara perfis com fontes e versões, aprova a geometria XYZ e confirma a iniciativa; jogadores controlam somente as fichas atribuídas e capacidades conhecidas. Catálogo ausente permanece ausente.

Cada ação tem prévia sem mutação/rolagem e confirmação revalidada. Ataques abrem a reação persistida antes de cobrar e rolar; reconexão conserva a janela e repetição não duplica custos. Dados físicos são exclusivos do mestre. Turnos extras não avançam o relógio nem renovam reação; a rodada global avança dez segundos uma vez. Decisão temporal pausa a rodada e pode ser retomada sem repetir efeitos.

HP único, parcelas de dano, condições, anatomia, integridade e XP usam as regras existentes. Cura exige seleção explícita das parcelas pelo mestre (P06). A duração da Postura e compatibilidade de manobras exigem aprovação explícita; não foram inventadas decisões pendentes. Encerrar um combate não distribui XP nem recarrega HP ou saldo.

Consulte o [guia de preparação e contratos](docs/combat-guide.md), [ADR 0007](docs/decisions/0007-headless-combat.md) e [relatório de aceite](docs/progress.md). Aceite da fase 05 com correção de escudo: **125 testes .NET + 22 Chromium**, todos aprovados. O diretor autorizou a fase 06 após esse aceite. Docker/CI remoto permanecem não verificados.

## Usar a fase 04

Com PostgreSQL ativo e `.env` local, execute `./scripts/dev.ps1 migrate` para aplicar também a migração 005. Ela não cria itens, almas ou técnicas no legado. Inicie API e web com os comandos abaixo e abra **Inventário e catálogos** na campanha.

1. **Catálogos:** o mestre edita/importa lotes JSON tipados de `items`, `manifestations` e `properties`, com fonte e revisão. Clique **Validar e visualizar importação**, confira a prévia e confirme. Uma falha recusa o lote inteiro. As revisões são imutáveis; use nova versão para alterar a definição. Rascunhos e conteúdo não verificado não autorizam uso automaticamente. Consulte o [formato e exemplo sintético](docs/catalog-format.md).
2. **Inventário:** o mestre cria uma cópia a partir de revisão aprovada e escolhe dono, unidades, munição e posição. Cada cópia tem integridade própria; o controlador pode mover ou consumir suas cópias com prévia e confirmação. O mestre desgasta/repara a cópia selecionada. Zero destrói e não permite reparo; jogador vê faixa qualitativa, sem integridade exata. Carga usa FOR efetiva e pesos conhecidos; informação ausente permanece pendente (P03).
3. **Técnicas e Relíquias:** registre almas e técnicas, atribua titularidade única e relacione a alma original da Relíquia. Encerre um vínculo antes de trocar portador. A nova forma não copia a técnica nem cria uma segunda barra de Energy. Consentimento e Liberação são registros explícitos. Retomada transfere somente técnica comum elegível para a alma com a exceção autorizada, mantendo o ID e o histórico; técnica de Relíquia é recusada.
4. **Propriedades:** importe a definição, registre uma referência ao campo existente ou valor independente pertinente e escolha Apagar, Escrever ou Apagar+Escrever. Atributos/peso/integridade não ganham uma segunda fonte de verdade. Informe segundo de expiração ou restaure manualmente. FOR indisponível omite a contribuição sem log(0); investimento e modificadores permanecem. A escrita respeita tipo/domínio; peso não aceita “morto”.
5. **Manifestações:** fixe revisões antes dos registros manuais. A janela conserva a versão ativa e dos próximos usos mesmo após editar o catálogo. Escolha caster, vínculo, alvos/contexto e resultado arbitrado. O motor paga as políticas de energia aprovadas; depois o mestre confirma cada consequência aplicável, em ordem. Dano/cura/energia/anatomia/propriedade/integridade usam operações existentes; outros efeitos exigem arbitragem registrada, sem executar poderes futuros. Uma etapa não pode ser reaplicada.

Os dados canônicos não foram reconstruídos. Não importe lore reservada como conteúdo público. P11 exige resolver Liberação/manifestações dependentes antes de retirar consentimento; P15/P16 e consequências conceituais incompletas continuam explícitas. Registros de Direito de Conquista são distintos de Retomada; CA/ações/defesas e execução canônica pertencem às fases 05/08. Hartowanie foi preservado.

Decisões: [ADR 0005](docs/decisions/0005-assets-properties.md). Resultados e rastreabilidade P001–P008: [progresso](docs/progress.md). Commits locais por etapas têm mensagens em português; referências autorais reservadas não foram adicionadas ao Git.

Correção de inventário após QA: **somente consumíveis e munição empilham; equipamento tem uma peça por cópia**. Pilhas antigas ficam sinalizadas e o mestre pode separá-las com prévia, mantendo munição/referências na cópia original e sem copiar escritas vigentes. Restaure essas escritas antes de separar.

Tela, carga e ações usam a **integridade vigente**. Base30 → escrita80 → desgaste40 deixa vigente40/base0: a peça ainda pode mover/reparar. Sem reparo, expirar a escrita revela base0 e destrói; reparo10 antes do fim deixa vigente50/base10 e restaura para10. Zero vigente registra destruição que apagar/reescrever não desfaz. Mestre vê vigente/base; jogador continua vendo somente a faixa. Detalhes: [ADR 0006](docs/decisions/0006-inventory-integrity-fix.md). A correção foi aprovada pelo diretor antes da autorização da fase 05.

## Usar a fase 03

Com PostgreSQL ativo, execute `./scripts/dev.ps1 migrate` para aplicar as migrações atuais (001–007). A migração 004 acrescenta apenas metadados opcionais de tempo: não preenche HP, estoque ou saldo nas fichas existentes.

1. Na ficha, o mestre registra o estoque verdadeiro nos dados reservados. Se necessário, registra HP/saldo iniciais antes de ativar recursos. Abra **Energy e saúde → Prévia: inicializar recursos** e confirme. HP não informado permanece não informado; saldo não informado começa em zero, sem receber a reserva inteira.
2. Em **Configuração energética do mestre**, registre políticas tipadas com fonte e versão, controle/exceções explícitas e contadores aprovados. Não há catálogo de poderes inventado. O jogador seleciona IDs conhecidos para pagar; o servidor resolve custo, sobretaxa, limite e saldo. Prévia não cobra nem rola. A fundação de pagamento Strahl permite a exceção de limite e o déficit vital autorizado, sem implementar a manifestação da fase 08.
3. O mestre abre **Tempo e descanso**, escolhe participantes, copia padrões e ajusta atividades/condições individualmente. Vigília exige classificação explícita. Sono, meditação, repouso, vigília e cotidiano devem ocupar intervalos distintos que cubram a duração comum. Autorização dos usos é individual, com justificativa; pode permanecer pendente (P05).
4. Confira antes/depois de saldo, HP, usos e decisões temporais na prévia; confirme uma vez. O relógio avança uma vez pelo grupo. O popup **DESCANSO CONCLUÍDO!** e o histórico mostram apenas resultados autorizados. Reabrir, recarregar ou repetir o mesmo comando não reaplica recuperação. Descanso nunca cura HP ou lesões.
5. Durações e manutenções em segundos são registradas pelo mestre. Avanços processam cada fronteira e param em decisões perigosas/recursos insuficientes; manutenção não ocorre depois da expiração. Resolva a fronteira e retome o plano original, sem somar novamente o tempo já recuperado. Turnos/alvos/eventos de combate dependem da fase 05; o relógio real não governa regras.
6. Dano e cura ficam em **Parcelas de dano e recuperação — mestre**. Registre origem/restrições e escolha explicitamente as parcelas e sua ordem para curar. Déficit inicial sem origem e conflitos por mudança de teto exigem classificação/reconciliação (P06). Overkill não cria parcela extra; subir o teto não ressuscita. Tratamento anatômico é registro separado. Trwanie efetivo permanece na fase 08 (P07).

O estoque/protegido, fontes, ledger, políticas e contadores reservados não são enviados ao controlador. Leitores públicos não recebem recursos mecânicos. Correções de saldo são exclusivas do mestre, justificadas, limitadas ao teto e auditadas. Reduzir teto limita o saldo; aumentá-lo não o preenche. Redistribuição passiva requer janela confirmada pelo mestre antes da primeira ação da rodada (P24).

Decisões e limites: [ADR 0004](docs/decisions/0004-resources-rest-health.md). Evidências E001–E014 e regressões: [progresso](docs/progress.md).

## Usar a fase 02

Com PostgreSQL ativo, execute `./scripts/dev.ps1 migrate`. A migração 003 preserva as fichas existentes: não inicializa atributos nem enche recursos automaticamente. Inicie API/web como nas instruções abaixo, entre como mestre e abra uma ficha sob seu controle.

1. Clique em **Inicializar ficha N1**, confira a prévia e confirme. Os seis atributos começam com natural 10/custo 10; o orçamento de 120 inclui esses 60 pontos, deixando 60 para investimento. HP e saldo atuais começam **não informados**.
2. Atribua a ficha a um jogador. O controlador distribui investimentos e perícias; não consegue mudar natural, custo, bônus externo, estoque verdadeiro, natureza ou XP. Toda alteração tem prévia sem mutação e confirmação com revisão/autorização revalidadas.
3. O mestre edita perfil e dados reservados, registra concessões naturais, modificadores permanentes/temporários, XP e treinamento. Snapshots iniciais de HP/saldo ficam disponíveis antes da ativação dos recursos; depois dela, os fluxos de saúde/saldo da fase 03 substituem o snapshot genérico.
4. **HP, saldo de Energy e usos já restantes não são repostos por leitura, troca de ficha ou nível novo.** O máximo de HP é derivado; os valores atuais são persistidos. Com recursos ativados, mudanças de teto usam a reconciliação explícita da fase 03.
5. A subida aplica imediatamente os derivados e a diferença de orçamento. Distribuição fica pendente; durante encontro o mestre trava a janela de alocação. A elegibilidade para novo encontro exige distribuição concluída ou uma ressalva explícita auditada do mestre. É uma fundação de validação para o futuro motor de combate, sem implementar encontros nesta fase.

Em Administração → **Dados aprovados da ficha**, o mestre pode importar dados verificados, com fonte e revisão, e registrar uma decisão de custos de rank. O catálogo canônico de talentos começa vazio; nenhum dos 195 nós foi reconstruído. Os testes usam somente fixtures sintéticas. Árvores com ciclos, IDs duplicados, dependências ausentes ou dependência pública apontando para nó reservado são rejeitadas. Revisões verificadas são imutáveis; aquisições fixam revisão e custo. Nós reservados/não verificados ficam fora da aquisição automatizada e da visão do jogador.

Efeitos de talento são tipados: efeito manual é descritivo; o efeito de potencial altera apenas orçamento de atributos segundo a fórmula normativa. Empilhamento de múltiplos potenciais sem decisão é recusado. Limites e usos restantes são persistidos; a fase 03 restaura apenas definições com `restRecharge` aprovado (0 nenhum, 1 curto, 2 longo). Consumo por técnica depende da fase correspondente. Equipamentos, técnicas, propriedade indisponível e efeitos de combate continuam nas fases correspondentes.

**Pendências P01/P14:** sem catálogo validado não é possível preencher escolhas por adivinhação. A curva automática de XP de maestria não foi inventada: o XP inteiro antigo fica arquivado, sem conversão. O progresso novo em porcentagem existe na ficha, mas nenhum comando o concede antes da integração com o combate. Compra de rank exige custos explicitamente aprovados pelo mestre; rank integral zera o progresso do novo rank, sem carry. Grupos compartilhados usam um único ID; manifestações individuais têm IDs independentes, com fonte confirmada. Benefícios de técnicas não recebem uma regra universal de dados.

XP geral no teto, ou uma concessão que atravesse a política ainda não definida de retenção/excedente, recusa o comando inteiro com `xp_cap_policy_pending`: nada é descartado ou parcialmente aplicado. XP de maestria também não entra por comando: o inteiro antigo é só arquivo, e o progresso novo espera a etapa F. Nível histórico e maestrias permanecem ao perder acesso à Relíquia/poder. NA é manual e independente de XP. Avatar e primeiro Eco são concessões de acesso/progressão, sem buffs inventados.

Somente mestre e controladores recebem dados mecânicos da ficha. Raça real, natureza, NA, potencial-base, estoque verdadeiro e fontes de modificadores ficam reservados ao mestre; leitores de ficha pública continuam vendo apenas os campos autorizados da fase 01. Busca, exportação e hub preservam esses filtros.

Contrato e limites: [ADR 0003](docs/decisions/0003-sheets-progression.md). Resultados locais e matriz A001–A009: [progresso](docs/progress.md).

## Usar a fase 01

Prepare `.env`, suba PostgreSQL e execute os comandos de desenvolvimento abaixo. Quem já tinha o `.env` da fase 00 deve adicionar `Development__SeedPassword` conforme `.env.example`, sem sobrescrever as outras configurações. `./scripts/dev.ps1 migrate` aplica as migrações 001–007 e provisiona as fixtures locais:

| Conta fictícia | Visão inicial |
|---|---|
| `gm@dualidade.test` | Mestre da Mesa fictícia |
| `a@dualidade.test` | Jogador A |
| `b@dualidade.test` | Jogador B |

As três usam a senha de **`Development__SeedPassword`**, definida no `.env` local (exemplo exclusivamente fictício em `.env.example`). Não são contas de produção. O seed não altera senhas ou reatribui fichas em execuções posteriores.

Abra [a mesa local](http://127.0.0.1:5173), entre e escolha uma campanha. O mestre cria fichas independentes, atribui controle ou leitura, compartilha conhecimento e revoga acessos. Ficha nova começa reservada, a menos que o mestre marque leitura para a campanha. A visão do jogador contém apenas o que está autorizado. Busca, exportação, ajuda, notificações e SignalR usam a mesma projeção do backend.

Em Administração, convites ficam ligados a um e-mail, expiram em 48 horas e têm uso único. O link usa fragmento de URL para que o código não apareça no caminho ou query dos logs HTTP. Entre com a conta destinatária e aceite o convite. Não há envio automático de e-mail nem cadastro público. Para provisionar uma conta local fora das fixtures:

```powershell
./scripts/provision-user.ps1 -Email 'pessoa@example.test' -Name 'Participante'
```

O script pede a senha sem eco e a passa ao processo por variável de ambiente, sem colocá-la na linha de comando. Não redefine contas existentes. Qualquer usuário autenticado pode criar sua própria campanha e será mestre apenas dela; convites adicionam jogadores, sem superadmin global.

Na fase 01 foram introduzidos registros independentes de identidade, notas e permissões; a fase 02 acrescentou os dados mecânicos descritos acima. Abrir uma ficha vinculada continua sendo navegação: não transfere, copia ou recarrega recursos. Os casos Sofia/Helena/Myrka foram verificados com fixtures anônimas, sem criar essas fichas canônicas.

Diagnóstico local da fase 00 continua disponível depois do login. Em produção suas rotas não são registradas. A fase 05 permanece bloqueada por novo aceite/autorização.

## Requisitos

- .NET SDK **10.0.405**, conforme `global.json` (o runtime sozinho não compila).
- Node **24.21.0** e npm **11.19.0** usados na verificação.
- PostgreSQL **18.7**, local, ou Docker Desktop com engine Linux ativo.
- PowerShell 7 (`pwsh`) para os scripts, também disponível no runner Linux do CI.

Nesta execução o SDK foi baixado em `.tools/dotnet`, ignorado pelo Git. Os scripts usam essa cópia no Windows quando presente. Uma instalação normal do SDK também funciona. A aplicação não depende da pasta `.tools` quando o SDK e o PostgreSQL estão instalados.

## Migração, backup e restauração

Veja [operação](docs/operacao.md). Resumo: `./scripts/dev.ps1 backup` antes de atualizar, depois `./scripts/dev.ps1 migrate`.

## Executar localmente

Na raiz, prepare os dados fictícios e o banco:

```powershell
if (!(Test-Path .env)) { Copy-Item .env.example .env }
# Edite .env se necessário; não use credenciais ou dados reais.
docker compose up -d --wait db
npm --prefix src/Dualidade.Web ci
./scripts/dev.ps1 migrate
```

Em dois terminais PowerShell 7:

```powershell
./scripts/dev.ps1 api
```

```powershell
./scripts/dev.ps1 web
```

Abra [a mesa local](http://127.0.0.1:5173). API: `http://127.0.0.1:5080`. O frontend encaminha `/api` e `/health` ao backend local. Sem CORS aberto. Tema claro/escuro, ajuda, loading, erro, estado vazio e confirmação estão no shell.

O comando `migrate` aplica as migrações e faz seed idempotente de uma sala diagnóstica, contas e uma mesa **exclusivamente fictícias**, sem fichas canônicas. Não apaga dados. Migrações usam transação, lock e checksum; não rodam automaticamente no boot normal. Seed e diagnóstico exigem `Development`; diagnóstico também exige login e loopback. Identidade vem da sessão, e permissões de campanha são revalidadas no backend.

Health checks: `/health/live` (processo), `/health/ready` (banco e versão de schema). Respostas incluem `X-Correlation-ID`; erros não retornam conexão, stack trace ou payload privado. Logs JSON têm escopo de correlação.

### Alternativa sem Docker

Pode usar uma instância PostgreSQL existente **de desenvolvimento** e ajustar `.env`. Nesta máquina o CLI Docker existe, mas o Desktop não estava configurado. Para validar o aceite foi usada uma distribuição portátil isolada, sem serviço do Windows:

```powershell
npm install --prefix .tools/postgres embedded-postgres@18.7.0-beta.19 --no-audit --no-fund
$env:POSTGRES_PASSWORD='dualidade_local_only'
node scripts/local-postgres.mjs
```

Esse utilitário opcional cria `dualidade_dev` e `dualidade_test` apenas se ausentes, explicitamente em UTF8 via template0, em `.tools/pg-data`, escutando em `127.0.0.1:54329`. Se o banco de teste existente não for UTF8, cria/reutiliza `dualidade_test_g09qa_utf8` e informa o nome a usar. Não altera bancos legados nem redireciona o desenvolvimento. Um banco de desenvolvimento não UTF8 precisa de migração planejada e backup antes de usar a API, que agora exige UTF8 na inicialização e na migração. Ctrl+C encerra; os dados são preservados. O sufixo beta pertence ao empacotador; o servidor é PostgreSQL 18.7. Não inicie Docker e o portátil na mesma porta. Se npm bloquear o postinstall, o utilitário reconstitui os links dos binários com a opção documentada do pacote. Não é dependência da aplicação.

## Verificar

Instale o navegador de testes uma vez:

```powershell
Push-Location src/Dualidade.Web
npx playwright install chromium
Pop-Location
./scripts/verify.ps1
```

Esse comando executa restore/build .NET, lint C#, testes, instalação pelo lockfile, ESLint, typecheck/build web e testes Chromium da UI. Sem banco configurado, o teste PostgreSQL e o E2E completo são explicitamente pulados.

Para o aceite completo, mantenha PostgreSQL local ativo, crie um **banco descartável dedicado aos testes** e migre o banco da API com `./scripts/dev.ps1 migrate`. No portátil, ambos já são criados pelo utilitário. Configure:

```powershell
$env:DUALIDADE_TEST_DB='Host=127.0.0.1;Port=54329;Database=dualidade_test;Username=dualidade;Password=dualidade_local_only'
$env:ConnectionStrings__Dualidade=$env:DUALIDADE_TEST_DB
$env:Development__SeedPassword='local_fixture_only_42!'
./scripts/verify.ps1 -RequireDatabase -EndToEnd
```

Se o utilitário informou `dualidade_test_g09qa_utf8`, substitua o nome `dualidade_test` na variável acima antes de atribuir a conexão da API. Com Docker, crie o banco de teste com `docker compose exec db createdb -U dualidade dualidade_test`. Para isolar totalmente o aceite, use o mesmo banco descartável também em `ConnectionStrings__Dualidade`: o E2E cria campanhas e fichas fictícias, faz seed e testa revogações. O verificador inicia e encerra API/Vite: deixe as portas 5080/5173 livres. O teste PostgreSQL instala temporariamente constraints para provocar rollback; **nunca aponte essas variáveis de teste para campanha ou banco real**.

O workflow [verify.yml](.github/workflows/verify.yml) executa esse aceite com PostgreSQL vazio no GitHub Actions. Ele foi escrito, mas ainda não executado remotamente neste repositório. O mesmo comando passou localmente; resultados em [docs/progress.md](docs/progress.md).

## Estrutura e contratos

| Diretório | Responsabilidade |
|---|---|
| `src/Dualidade.Domain` | IDs, versões, tempo, resultado, estado/evento tipados |
| `src/Dualidade.Rules` | matemática comum, RNG injetável e motor puro de diagnóstico |
| `src/Dualidade.Application` | validação de escopo, deduplicação e orquestração transacional |
| `src/Dualidade.Infrastructure` | PostgreSQL, migração, snapshot, projeção, recibos, eventos e outbox |
| `src/Dualidade.Api` | composição, HTTP local, erros seguros, health e entrega local |
| `src/Dualidade.Web` | React/TypeScript e testes de navegador |
| `src/Dualidade.Tests` | unidade e integração PostgreSQL; executáveis sem UI |

Dependências apontam para dentro. O motor não lê DB/rede/relógio e não gera IDs; recebe RNG e estado. A API usa RNG criptográfico. Seed `xorshift32-v1` é apenas para testes/replay controlado. Não há limite artificial de dois milhões de faces.

O comando diagnóstico recebe `commandId`, `expectedRevision`, `ruleVersion` e `sides`. Snapshot, projeção, evento, recibo e outbox são persistidos juntos sob lock da sala. Duplicação devolve o resultado original mesmo após novas revisões; reutilizar a chave com parâmetros diferentes é conflito. Validação inválida não chama RNG. O log rejeita UPDATE/DELETE. O worker só reconhece entrega quando a projeção local já inclui a sequência do evento; não existe broadcast público nesta fase.

Decisões e limites: [ADR 0001](docs/decisions/0001-foundation.md) e [ADR 0002 — identidade e acesso](docs/decisions/0002-identity-access.md). Não há deploy, serviços pagos, campanhas reais, arena, bots, gerador ou importação canônica nesta entrega.

## Segurança e sincronização da fase 01

Sessão por cookie HttpOnly/SameSite Strict, Secure fora de Development, com validade de 8 horas e validação no banco em toda requisição. Senhas usam PasswordHasher do ASP.NET Core Identity. Tentativas de login têm limitação por IP e bloqueio temporário por conta. POSTs da API, incluindo login/logout, exigem token antiforgery (`GET /api/auth/csrf` → header `X-CSRF-TOKEN`). Origens estrangeiras são rejeitadas também no hub; configure `Web__Origin` se alterar a origem da aplicação.

Cookies e recibos de convites usam Data Protection. Chaves ficam em `src/Dualidade.Api/.keys`, fora dos assets e ignoradas pelo Git; preserve e proteja essa pasta para manter sessões e recibos entre reinícios. O ambiente local usa proteção por permissões do sistema de arquivos; nenhuma infraestrutura de chaves para hospedagem foi contratada nesta fase.

Permissões de leitura, controle de ficha, notas do mestre e conhecimento são distintas. Não membros recebem 404; ficha secreta e UUID inexistente têm a mesma resposta. Recursos conhecidos sem autorização de alteração recebem 403. Usuários comuns não recebem contadores, revisões globais, convites, auditoria nem membros ocultos. Notas de controlador só chegam a controladores/mestre; notas de mestre só ao mestre.

Comandos de campanha exigem commandId e revisão; ator vem da sessão. A revisão é da campanha para o mestre e da própria ficha para edições do jogador. Confirmação, evento, recibo, snapshot e outbox são transacionais. A auditoria identifica ator, ação, objeto e destinatário da permissão. Repetições revalidam o acesso atual antes de consultar recibos.

O hub não publica em grupos de campanha. Envia projeções individuais e revalida sessão/permissão durante a entrega, sob o lock que serializa revogações. Mudança apenas secreta não gera uma nova projeção do jogador. Revogação remove a ficha da tela e notificações derivadas; reconnect carrega a visão atual. Notificações privadas são persistidas no snapshot e filtradas novamente em toda leitura. Auditoria técnica de ações está disponível apenas para o mestre em `/api/campaigns/{id}/audit`.

Os registros textuais da fase 01 (catálogo/mapa/histórico/dados/ajuda/relatório) continuam como conhecimento protegido. O patrimônio tipado da fase 04 usa seu próprio painel. Geometria, resolução de combate e dashboards permanecem nas fases correspondentes. Texto é renderizado sem scripts/HTML arbitrários.
