# Jogar a mesa da fase 07

Execute `./scripts/dev.ps1 migrate` para aplicar 001–008 e inicie API/web pelos comandos do README. Use contas e campanha próprias no desenvolvimento; a verificação usa apenas fixtures sintéticas.

## Preparar e jogar

1. Prepare fichas/recursos em **Fichas**. O mestre consulta/edita ficha, XP, alocações e recursos pelo mesmo editor existente. HP e saldos precisam ser registrados; ler ou trocar de ficha não os restaura. Itens e conteúdo são importados em **Inventário e catálogos**, com fonte e revisão.
2. Abra **Mesa**. Em **Preparar encontro (mestre)**, carregue o rascunho dos participantes e informe perfis/ataques aprovados com fonte, revisão, posições e ressalvas pendentes. Revise e confirme. Não há ataque/talento canônico presumido. Os perfis usam o contrato do [guia de combate](combat-guide.md).
3. Em **Preparar ou editar arena (mestre)**, escolha/crie mapa, dimensões e modos aprovados e abra a instância. Veja o [guia da arena](arena-guide.md). Em **Alianças e controladores**, o mestre pode definir equipes táticas e atribuir/revogar controle, sempre com motivo e confirmação. Depois de iniciado, mudar alianças exige pausa e fronteira segura.
4. Confira iniciativa em **Combate** dentro da mesa, informando motivo e, se autorizado, dados físicos. Revise e confirme. HUD mostra somente HP/Energy, ações, movimento, iniciativa e condições autorizados.
5. Planeje movimento/ataque na arena e confirme a prévia. Reação aparece integrada na mesa ou em um popup nas outras seções; **Recolher reação** só esconde a apresentação. Reabrir, trocar de seção ou reconectar conserva a mesma janela. Dados digitais só são rolados na confirmação; faces físicas são exclusivas do mestre.
6. Resolva reação, revise continuação quando houver e encerre o turno. O relógio avança pelas regras existentes, não pela latência. Se aparecer **Ressincronizando**, aguarde o snapshot autorizado ou use **Reconectar**; controles antigos são removidos.
7. Para arbitrar, use os fluxos existentes: ficha/XP/recursos individuais, condições/cura e primeiro Eco em **Arbitragem e encerramento**, conhecimento/participantes em **Administração**, itens/consentimento e manifestações manuais em **Inventário e catálogos**, posição/terreno em **Arena**. Toda intervenção nova da mesa exige motivo, prévia e confirmação.
8. Encerre o encontro antes do descanso coletivo. **Preparar descanso coletivo** abre as configurações por participante; a elegibilidade dos usos continua decisão explícita do mestre (P05). Cada jogador recebe somente o próprio resultado; reabrir o popup não reaplica recuperação.

## Pausar e corrigir

Em **Ferramentas da mesa**, preencha **Motivo da intervenção** e revise a pausa. Ações voluntárias e avanço do tempo ficam suspensos; janelas e trajeto continuam registrados. O mestre mantém intervenções manuais, inclusive cancelar uma resolução ou trajeto. Retomar exige confirmação e continua do estado vigente.

Para desfazer um trecho, resolva/cancele reações, trajetos, recuperação, rodada/tempo e consequências manuais pendentes. Com a mesa pausada, abra **Corrigir a partir de uma fronteira segura**, liste as fronteiras e escolha o estado anterior à ação. Revise alterações e ações dependentes de todos os participantes antes de confirmar. É uma restauração do trecho inteiro. Permissões, conteúdo administrativo, auditoria e recibos atuais permanecem; rolagens consumidas não são reutilizadas.

Mudanças de acesso, notas/cadastro/conteúdo e correções/intervenções anteriores impõem barreira; escolha uma fronteira posterior. O histórico marca resultados corrigidos e o mestre pode consultar as correções auditadas. Não é um desfazer arbitrário que apaga eventos de terceiros.

## Migração excepcional

Pause em fronteira segura e abra **Migração excepcional de revisões**. Carregue os perfis/pins atuais, edite somente definições aprovadas e confira o diff da prévia. As revisões normais continuam fixadas; importar uma nova revisão não troca automaticamente o escopo em luta.

A migração mantém participantes, posição, iniciativa, HP/Energy, integridade e gastos de turno/reação; pins aprovados valem para próximos usos, conservando instâncias ativas. Somente a versão de motor instalada é aceita. Não reescreve políticas energéticas bloqueadas nem transforma conteúdo pendente em automação. Mudança conhecida invalida prévias anteriores.

## Contratos e verificação

`CampaignAction.Table=22`; `tableChange.action`: pausar=0, retomar=1, corrigir=2, migrar encontro=3, alianças=4, controlador=5. `POST /api/campaigns/{id}/table-preview` é exclusivo do mestre e devolve `approval`, alterações e ações dependentes. Confirme em `/commands` com a mesma revisão e `approval`. `GET .../table-checkpoints` retorna somente metadados autorizados ao mestre, nunca snapshots aos jogadores.

Hub: `SubscribeStream(campaignId)` → `SessionProjection` com fluxo, sequência, reset, snapshot autorizado e eventos de entrega. Lacuna solicita assinatura nova; duplicados/quadros antigos são descartados. A compatibilidade `Subscribe` permanece para consumidores antigos, e a mesa atual usa o fluxo sequenciado. Aviso de rede não decide reação nem tempo de jogo.

Aceite completo: `./scripts/verify.ps1 -RequireDatabase -EndToEnd`, com banco descartável e seed fictício. Resultados e limites: [progresso](progress.md). Decisões: [ADR 0009](decisions/0009-multiplayer-table.md). Fase 08 somente após novo aceite do diretor; sem push/deploy nesta rodada.
