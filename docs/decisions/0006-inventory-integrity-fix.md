# ADR 0006 — Peças individuais e integridade vigente

15/12/2026 (America/Sao_Paulo). Correção da fase 04 solicitada pelo diretor após QA. Fase 05 permanece bloqueada. Sem push/deploy. Preservados os valores de catálogo, o comportamento documentado de desgaste na base e as pendências de propriedades.

## Problemas confirmados

O servidor aceitava quantidade2 para arma, mas mantinha uma única integridade para a pilha. Além disso, projeção/desgaste usavam a integridade escrita enquanto movimento, reparo e carga consultavam a base. Em base30, escrita80 e desgaste40, a arma ficava com vigente40/base0 e era tratada simultaneamente como utilizável e destruída.

## Decisão

Somente `Consumable` e `Ammunition` empilham. Armas, escudos, armaduras, ferramentas e acessórios exigem `Quantity=1`, validada no servidor; a tela limita a uma peça e redefine a quantidade ao trocar de modelo. Para duas peças, criar duas cópias com IDs/históricos/integridades independentes. Alterar quantidade por payload não contorna a regra.

`InventoryRules.EffectiveIntegrity` é a leitura operacional única de item, usada em projeção, propriedade vinculada, carga, movimento, consumo, desgaste e reparo. Base é informação separada, exclusiva do mestre, para antecipar restauração/expiração. O jogador continua vendo somente a faixa qualitativa e o estado público pertinente.

O desgaste continua afetando base e escrita temporária. Base chegar a zero enquanto a vigente permanece positiva **não destrói a peça ainda**. Reparo é legítimo enquanto vigente positiva, mesmo que a base esteja zerada. Ao encerrar a escrita, volta a base resultante do desgaste/reparo. No caso30→80−40, sem reparo, a vigente40 permite movimento/reparo e entra na carga; ao expirar, a base0 passa a ser a vigente e destrói. Reparar10 antes do fim produz vigente50/base10; após expirar fica10, sem reparo automático.

Zero vigente registra destruição persistente: apagar, reescrever ou encerrar uma propriedade não ressuscita uma cópia destruída. Integridade indisponível bloqueia as operações que dependem de seu valor e exige arbitragem; ausência não é convertida silenciosamente em zero. Não foi criada uma nova regra de material, reparo mágico ou combate.

## Pilhas anteriores

Não há separação silenciosa nem migração que adivinhe o estado de cada peça. Pilhas legadas de equipamento são sinalizadas na projeção; operações de uso/desgaste/escrita ficam bloqueadas até correção explícita. O mestre pode confirmar **Separar as peças desta pilha antiga**, com prévia pura, revisão, auditoria e idempotência.

A separação conserva o ID original para a primeira peça; demais peças recebem IDs próprios. O mestre confirma aplicar o estado registrado a cada peça. Munição carregada, slot e referências de propriedade permanecem na original; não são duplicados nas novas cópias. Histórico anterior é preservado, acrescido da origem da correção. Escritas vigentes precisam ser restauradas antes da separação para não copiar efeitos/referências indevidamente. Limite técnico de2–1000 peças por confirmação; quantidades fora disso exigem tratamento específico, sem virar regra de balanceamento.

Campos opcionais preservam a leitura dos snapshots anteriores. Eventos novos de patrimônio usam `assets-2`; eventos/checksums anteriores não são reescritos. A separação é um comando normal transacional, não uma alteração direta de banco na aplicação. Fixtures de integração representam snapshots legados apenas em banco descartável.

O marcador de destruição distingue legado sem informação de estado avaliado pelo fluxo atual. Uma escrita positiva legada continua utilizável mesmo com base zero; base zero antiga apenas ocultada por apagamento não ganha permissão para ressuscitar a cópia por nova escrita. Leituras, restauração e ações usam a mesma interpretação, sem regravar campanhas em massa.

## Validação e parada

Regressões cobrem proibição de pilha em cinco tipos de equipamento, pilhas permitidas nos dois tipos consumíveis, duas cópias independentes, caso30→80−40, reparo antes do fim, restauração manual/cronológica, destruição irreversível, carga e privacidade. Separação legada tem prévia sem mutação e dez confirmações concorrentes produzindo uma única correção, sem duplicar munição. Chromium reproduz os dois relatos pela tela/API.

Evidências e comandos: [progress.md](../progress.md). P03/P16 e demais pendências permanecem abertas. A correção não autoriza fase 05.
