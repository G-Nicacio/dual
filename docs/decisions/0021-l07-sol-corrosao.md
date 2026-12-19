# ADR 0021 — Exposição solar e Corrosão Maldita

Data: 19/12/2026. Estado: candidato implementado, aguardando QA e aceite.
Base aprovada: `b7a587a`, branch `codex/l04-b`. Sem commit, push ou deploy.

## Fontes e decisões autorais

Autorização L07-SOL/COR do diretor e três decisões definitivas posteriores, registradas em D06 das regras normativas e R008–R010 da matriz. Preservam-se L06 e P07. O prompt anterior sobre arredondamento foi superado: cada um dos três ticks usa `floor(base × 0,15)` para deusa pura ou `floor(base × 0,075)` para híbrido divino legitimamente ascendido, sem guardar frações. Base100 híbrido produz7+7+7=21.

O estado autoritativo de incidência no fim da rodada global determina o tick inteiro. Não há integração de exposição. Drenagem solar precede manutenções da mesma fronteira; as cobranças usam o saldo restante. Isso não estabelece a ordem de outros efeitos.

## Representação e resolução

`RacialEffectsState` é um campo opcional do estado de Recursos existente, sem tabela ou migração nova. Armazena exposição explícita, recibo do último tick solar, instâncias independentes de corrosão e proveniência pendente quando falta identidade racial conhecida. A elegibilidade usa `RacialAccessRules`; aparência e texto livre não concedem acesso.

Somente o mestre administra a exposição pelo comando de Recursos17, com fonte obrigatória, prévia pura e confirmação revalidada. Incidência direta/nublada/ausente é manual e autoritativa. Nenhuma luz artificial, lunar ou divina é automaticamente solar. O estado detalhado fica na projeção privada do mestre, usando os filtros HTTP, hub e exportação existentes.

`SolarExposureRules` drena10%/5% de R em puro/híbrido vulnerável, multiplicado por1/0,5/0 conforme incidência. Saldo inicialmente positivo nunca causa HP no mesmo tick. Saldo inicialmente zero causa20%/10% de HPmax, com origem solar e restrição à regeneração. Usa a precisão decimal dos motores existentes, sem introduzir arredondamento solar adicional. Estoque verdadeiro, reserva protegida, ações, Eco e sobrecarga não são consumidos.

`CombatImpactRules.ApplyResolved` captura componentes malditos diretos positivos após mitigação e antes do clamp por HP ou da fila de Trwanie. A instância guarda impacto, componentes e respectivas fontes, agenda e identidade própria; o alvo é a ficha proprietária. Primeiro tick na próxima fronteira global de10s, mais dois intervalos de10s. Cada fonte conserva sua agenda; residual é não direto, não remitigado e não recursivo. Golpe anulado não gera instância.

Moribundo/morto não recebe corrosão convencional, mas o tick é consumido sem backlog. Solar pode atingir Moribundo pelos mecanismos já existentes de saúde. Trwanie guarda impacto original e ticks separadamente e liquida uma única vez, sem recaptura. Encerramento de Ascensão divina purga instâncias correspondentes e conserva bloqueio até o término originalmente previsto. Reconciliação também cobre descanso e alterações legítimas de ficha.

## Fronteira, transação e retomada

O relógio agenda os efeitos raciais a cada fronteira global necessária. Antes da cobrança de manutenção, aplica ticks e grava recibo solar/avanço da instância. Turno extra, leitura ou reconexão não avançam esses marcadores. A fronteira de combate é sincronizada com o estado aplicado pelo motor de Recursos.

Insuficiência de manutenção mantém a decisão persistente existente; a retomada consulta o saldo atualizado e não reaplica os efeitos anteriores. Erro de persistência/outbox reverte a transação inteira, incluindo recursos, agenda, eventos e revisão. Replays concorrentes usam a idempotência existente. Testes PostgreSQL e Chromium exercitam esses caminhos.

## Limites e escolhas não autorais

Combinações não comutativas sem ordem documentada retornam arbitragem antes de confirmar a fronteira: recuperação sob sol, expiração concorrente, término de forma, periódicos concorrentes, encerramento de Trwanie e queda que alteraria manutenção. Corrosões simultâneas capazes de derrubar um alvo não congelado ficam isoladas até definição da ordem/atribuição. Encontro fora da grade global de10s com estes efeitos também exige arbitragem de alinhamento. Não se inventa prioridade por ordenação de IDs.

Identidade desconhecida conserva a origem do impacto pendente, sem presumir imunidade, fraqueza ou ticks retroativos. Dano manual sem componentes tipados/prova de natureza direta não recebe corrosão automaticamente. Regeneração, múltiplas fontes solares, Doskonałość e L08 permanecem fora do escopo. Não há importação canônica.

Critérios, evidências, inventário e perguntas restantes: [relatório L07](../l07-sol-corrosao-relatorio.md).
