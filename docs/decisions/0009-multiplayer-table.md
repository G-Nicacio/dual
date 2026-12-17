# ADR 0009 — Mesa multiplayer, correções e revisões excepcionais

15/12/2026. Fase 06 aceita pelo diretor; somente fase 07 autorizada. Monólito, PostgreSQL, motores headless e filtros existentes preservados. Fase 08 depende de novo aceite.

## Sessão e autoridade

`CampaignAction.Table=22` usa `TableChange`, prévia, revisão, confirmação, chave idempotente, auditoria e outbox na mesma transação das ações existentes. Somente mestre membro da campanha opera pausa/retomada, correção, migração, alianças e controladores. Motivo obrigatório. Prévia não persiste nem consome RNG. `TableView` publica pausa; fronteiras e histórico completo de correções ficam reservados ao mestre.

Pausa conserva janelas, trajetórias, posições e recursos. Combate voluntário, reação e navegação recusam comandos enquanto pausados, também no motor puro; o relógio não avança. O mestre pode fazer intervenções explícitas nos fluxos existentes (condições, recuperação, recursos individuais, mapa, cancelamento de resolução/trajeto e encerramento). Operações globais de tempo/descanso exigem retomada. Nenhum resultado de jogo é escolhido por timeout de rede ou animação. Recibo de ação já aplicada pode ser consultado durante a pausa, sem reaplicar custo; autorização precede replay.

## Sincronização

`SubscribeStream` mantém uma assinatura por conexão e entrega `SessionProjection`: `streamId`, `sequence`, `reset`, `snapshot` autorizado e eventos de entrega sequenciados. O primeiro quadro tem sequência zero/reset, os seguintes avançam somente quando a projeção autorizada muda. O snapshot inclui o histórico de combate filtrado. Eventos de entrega significam atualização da projeção, sem fingir que conhecimento de histórico foi um novo evento de jogo. Não são a revisão global da campanha nem uma contagem de atividades ocultas.

`ProjectionInbox` descarta duplicados/fluxos aposentados, detecta lacuna e reset perdido, suspende a apresentação e pede um snapshot novo. Quadros atrasados não reabrem controles durante a ressincronização. Reconexão recebe novo fluxo e o estado persistido; a memória do transporte não é um replay durável. O log de campanha, snapshots e outbox são duráveis. `Subscribe`/`Projection` permanecem compatíveis com consumidores antigos; a interface atual usa o protocolo sequenciado.

Envio ocorre após commit, com checagem de sessão e acesso ao consumir a projeção. O envio de cada quadro tem limite técnico de cinco segundos; cliente com falha é desligado e pode ressincronizar. Isso não resolve/cancela reações nem avança tempo de jogo. Revogação remove dados/controles e impede replay autorizado anteriormente.

## Correção por fronteira segura

Migração 008 acrescenta `Table:null` e `campaign_checkpoints` privada por campanha/revisão. Não cria recursos, mapa, personagens ou conteúdo canônico. Um comando de jogo bem-sucedido guarda o estado anterior quando não há reação, trajeto, recuperação, rodada/tempo, descanso em andamento ou consequência manual pendente. A gravação usa a mesma transação do estado, recibo, evento e outbox. Falha no outbox não deixa checkpoint órfão.

O mestre pausa, escolhe uma fronteira anterior, vê alterações de HP/Energy, posições, condições, ações, estoque/integridade e todas as ações dependentes (inclusive de outros participantes), informa o motivo e confirma. Corrige o trecho inteiro, não um evento arbitrário isolado. Mudanças de permissões, notas/conteúdo, cadastro e intervenções anteriores criam barreiras: não se atravessa uma barreira silenciosamente. A lista retorna as cinquenta fronteiras mais recentes e filtra as anteriores à última barreira; não há exclusão automática dos dados históricos.

Restauram-se fichas de jogo, inventário, tempo, encontros e arena. Permissões, membros, notas, conhecimento, notificações, auditoria, recibos e revisão atual são conservados. Revisões públicas/por controlador avançam a partir dos valores atuais. RNG já consumido não volta: cursor é o máximo entre atual e salvo, e um encontro recriado terá nova identidade/seed. Motivo e diffs aplicados ficam na auditoria. O estado imediatamente anterior à correção também é arquivado.

Os eventos anteriores são mantidos nos encontros restaurados e a correção aponta os IDs reais dos comandos invalidados, obtidos do journal transacional. Cada evento projetado autorizado informa `corrected`, sem publicar a lista privada de IDs. Há aviso de correção filtrado pelo participante. Métricas futuras devem desconsiderar comandos invalidados; analytics não foi implementado nesta fase. Encontros removidos por correção continuam recuperáveis nos snapshots/journal privados, sem reinseri-los como encontros jogáveis.

## Versões e intervenção

Revisões normais continuam fixadas por encontro/instância. Migração excepcional exige pausa e fronteira segura, prévia concreta de campos alterados e confirmação. Revalida perfis pelo mesmo `CombatValidation`, conserva participantes, posições, HP, Energy, integridade, iniciativa, ações/movimento/reação gastos e anatomia de estado. Somente o motor instalado `combat-1` é aceito; não se executa código arbitrário de versão fornecida pelo cliente.

Pins explícitos de manifestações aprovadas valem para próximos usos do escopo ativo. Instâncias já abertas conservam sua definição/revisão. Armas continuam referenciando cópias e modelos fixados; políticas energéticas bloqueadas não são reescritas pela migração. Não se presumem regras canônicas ausentes.

Perfis conhecidos e cena percebida entram na invalidação por espectador, além de recursos/equipamentos/custos. Pausa/retomada invalidam confirmações abertas. Isso evita reutilizar uma prévia depois de alterar dano/alcance/custo ou alianças, preservando o sigilo de alterações desconhecidas.

## Interface e limites

Mesa reúne HUD autorizado, arena, ações, histórico, inventário conhecido e acesso aos fluxos existentes de ficha/XP, recursos, consentimento, conhecimento e descanso. Popup de reação é não modal, recolhível e persistido no servidor; a confirmação de custo/rolagem continua modal. Trocar seção ou ficha não resolve janela nem recarrega recursos. Em Arena/Combate/Mesa a reação aparece integrada para evitar controles duplicados. Catálogo de poderes, bots, gerador, métricas, animações cinematográficas e publicação ficam em suas fases.

P01/P03/P05/P06/P09/P14/P15/P16/P18/P21/P23/P24 e demais pendências permanecem. Docker/CI remoto não verificados pelo aceite local. Sem push/deploy. Parar para QA antes da fase 08.
