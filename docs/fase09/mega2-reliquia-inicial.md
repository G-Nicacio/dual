# MEGA2 — Vínculo inicial explícito de Relíquia existente

Baseline Unawareness: 1710 testes (1617 .NET/PG, 24 Node documentais, 50 Node web, 19 Chromium), 213 caminhos. Fonte normativa: D09-012, D09-017, D09-092, D09-106, D09-168; `02-contratos.md` (raça/classe, exclusividade e confirmação); `Dualidade_Codex/04_CATALOGO_E_IMPORTACAO.md`, separação L08. Nenhuma mudança de cânone.

## Recorte

Humanos ordinários N1–N4 já têm uma construção válida e completa com os talentos gerais exatos do catálogo experimental. Na preparação final, o mestre pode escolher explicitamente uma Relíquia existente por candidato selecionado, com forma personalizada e atestação de consentimento acompanhada de fonte. Não é sorteio, transferência de estoque, criação de nova alma nem atribuição automática de consentimento. Um lote pode misturar humanos com e sem o vínculo. A prévia parcial continua sendo a receita Marcial original: o vínculo é escolha local da confirmação, não herdada por templates, e o resultado integral mostra classe Sobrenatural e cap 6. Não oferece N5–N6 nesta receita. Os talentos gerais, os quatro orçamentos, HP, Energy e genética são preservados; a ficha final é revalidada antes de preparar equipamento/Vox.

O adaptador conservador exige uma Relíquia cadastrada com integridade positiva, sem overlays ou vínculo ativo, uma alma original sem personagem, única e não excepcional, uma titularidade e a técnica correspondente. Essas restrições são limites deste recorte, não novas regras universais. Técnicas seladas permanecem seladas; o vínculo não cria, revela ou aprende manifestações, não concede maestria, Liberação, Imposição, execução automática ou nova reserva. Definições e permissões existentes continuam governadas pelo motor.

## Implementação

A preparação verifica slots selecionados, exclusividade de IDs de Relíquia e consentimento; não reserva ou grava ativos. O selo vincula escolha, forma, fonte, classe/cap e fingerprint de Relíquia/alma/titularidade/técnica, além dos pins, revisão e conteúdo anteriores. Na confirmação bloqueada pelo mesmo mecanismo transacional, reconstrói a prévia, revalida o selo e cria a ficha privada e o vínculo na mesma gravação. Não sincroniza nem altera outras fichas. Compartilha `RelicBindingRules.Prepare` com `AssetEngine.BindRelic` sem modificar as condições legadas; o adaptador acrescenta verificações próprias. Propriedade da técnica continua com a alma da Relíquia; registra `BindRelic` com a fonte do consentimento. Após perda posterior, as regras existentes preservam a classe histórica. Campos novos nulos omitidos, preservando serialização anterior e replay de rascunhos. Sem alteração de banco, commit ou configuração de campanha real na instalação.

## QA e limites

Dois testes puros, um PostgreSQL e um Chromium adicionais: propriedade, integridade, consentimento, forma, ausência de reserva, recusas, duplicidade, fingerprint, sigilo, idempotência e vínculo atômico; regressões antigas do motor mantidas. Os 74 testes Node existentes e a sintaxe TS/TSX foram verificados no container. C#, formatador, build/lint web e Chromium real aguardam DEV. Pendentes: receitas Sobrenaturais humanas N5–N6, híbridos com Relíquia, Profanos, Avatar/Eco/Imortal, históricos de perda e catálogo ampliado. Não encerra MEGA2.
