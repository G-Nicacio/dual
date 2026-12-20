## L10-QA posterior

Revisão localizada em [relatório L10-QA](l10-qa-relatorio.md); esta seção abaixo preserva a entrega L10 original e sua contagem.

# L10 — relatório de entrega

20/12/2026. Estado: **L10 — candidato homologado, aguardando auditoria e aceite do diretor.** Nova operação L10 do diretor prevalece sobre avisos históricos de L10 somente documental. Sem stage/commit/push/deploy; nenhuma implementação L11.

## Entrada e integridade

Branch codex/l04-b; HEAD L09 completo:158a03ab04c70171732237cb8a9bb42b7568aec80f4d805fe945e82e765693bf. Índice e árvore inicialmente limpos. Manifesto externo Dualidade_L09_158a03a.zip.manifest.json identifica o mesmo commit,517 arquivos, homologação1172 .NET/PostgreSQL+10 Node+82 Chromium=1264, zero falhas/pulos e exit0. ZIP existente conferido: SHA256 2dc9ffbefbcd877bfc38dcf264ee9e48a60b8a77f25cb4205b8b4d567dff1d14. Handoff conferido com HF2/Kotwica e atualizado nesta operação. Nenhum hash foi presumido.

## Contratos e implementação por macrobloco

O [inventário L10.0](l10-inventario.md) registra fontes, identidade/revisão, origem/titularidade/requisitos, alvo/ação/custo/efeito, duração/reversão/sigilo, executor, integração, classe e limites. Q08-21/Q08-22, P12/P15/P16/P23, R004, P002/P005–P007 e C014 confrontados com normas, fase08 e ADRs.

A: evidência estruturada de arbitragem opcional nas operações existentes, validada antes de mutar: fonte/revisão, consequência, ciclo e reversão. Motivo continua obrigatório. Autoridade autenticada e entidade/comando/instante vêm da auditoria/histórico. Controlador não pode fornecer arbitragem. UI em português permite preparar evidência e conferir a prévia antes de confirmar. Evidência sempre reservada ao mestre; visibilidade da consequência mantém a política do recurso. Nenhuma decisão narrativa altera permissão, identidade, elegibilidade racial ou restaura recursos por si.

B: corrigidos custo e prévia ambientais para Controle100%, sem sobretaxa pessoal, incluindo legado de sobrecarga e categoria0 pessoal. CombatValidation não exige Controle pessoal para fonte ambiental. Aprovação e isolamento Klatka permanecem obrigatórios; posição não comprovada/externa continua bloqueada. Saldo pessoal não recebe crédito nem débito, crítico puro não gera Eco. Proveniência reutiliza ID/Version/Source da política, trace de ativação e custos Own/Ambient/Vital existentes. Não há nova reserva, disponibilidade infinita ou política de acesso implícita.

C: reutilizados PropertyRules/SheetRules/InventoryRules, relógio de expiração, Retake/Synchronize/TechniqueOriginRules, ConqueredProperty e pipeline de defesa. CA0, indisponibilidade e restauração ganharam regressão própria. Retomada conserva ID, remove titularidade/acesso anterior, recusa técnica de Relíquia e não copia consentimento/maestria/conhecimento do vínculo. Não foi inventada precedência de fontes concorrentes: permanece alteração explícita GM sobre referência única (ADR0005). Escritas físicas e reparo/desgaste continuam usando base e overlay existentes.

D: auditadas permissões, conhecimento, vínculo, concessão Avatar e projeções. L02 já exige origem mortal, preserva origem/aspecto/instante, exclui puros/Profano e não dá recursos/níveis automaticamente. Nenhuma reimplementação ou ficha criada. Barreira L08 impede restauração de titularidade/consentimento/acesso antigos; permissões são verificadas antes de recibos. Evidência nova só em Assets.Private, portanto API/hub/exportação/reconexão usam a allowlist existente. Fonte secreta não altera fingerprint individual de quem não a vê.

E: nenhum executor universal ou conteúdo particular criado. Cronos/Thalya continuam rework em discussão como acordo voluntário, sem pacto antigo cadastrado. Maelgrave continua Relíquia, com Apagar/Escrever distintos e Liberação selada; Gyro preservado. Conteúdo particular ausente permanece2/3 no inventário.

F: regressão acumulada dos lotes anteriores mantida, incluindo Energy única, sobrecarga por manifestação, P07, sol/corrosão/regeneração, consentimento/Liberação, Imposição/recuperação cerebral, Bastion→Fortaleza→mitigações, absorção proporcional, Klatka corporal, iniciativa, queda e Kotwica única por deslocamento.

## Reutilização, decisões técnicas e defeitos

[ADR0028](decisions/0028-l10-excecoes-arbitragem.md) detalha a extensão opcional retrocompatível, reserva da evidência, autoridade correlacionada pelo comando e ausência de migração/dependências novas. O motor, autorização, pagamento, relógio, transação, outbox, recibos e projeção existentes governam todos os controladores.

Defeitos corrigidos: custo ambiental herdava Controle/sobretaxa pessoal; guarda de combate exigia Controle próprio; prévia de política ambiental podia indicar custo indisponível por legado de sobrecarga pessoal. A primeira execução integral identificou expectativa antiga125 para referência100/Controle80 no teste Klatka. Foi atualizada para100 pelo R004, com comentário normativo e todos os asserts de isolamento preservados. Logs iniciais permanecem na evidência; não foram removidos testes nem ocultadas falhas.

Evidência também é gravada em AuditEntry.Arbitration no evento append-only transacional, com autoridade autenticada. Correção por snapshot conserva a auditoria atual mesmo que restaure Assets.History anterior; o teste PostgreSQL verifica o evento persistido e a reversão sem reaplicar desgaste. A DTO pública não serializa AuditEntry.

## Cobertura e homologação

Novos casos: cinco categorias de Controle ambiental, crítico ambiental real sem Eco/crédito, CA0/expiração/indisponível/natural1, evidência privada/recusa de operação inválida; PostgreSQL real de autoridade, prévia pura, corrida/replay, rollback da outbox, revisão obsoleta e revogação. Chromium novo cobre API/prévia/replay/reconexão e editor de evidência. Regressões anteriores cobrem efeitos temporizados, transferência, Avatar, sigilo, exportação e hub. A matriz normativa aponta nomes dos casos.

Comando obrigatório: pwsh -NoProfile -ExecutionPolicy RemoteSigned -File ./scripts/verify.ps1 -RequireDatabase -EndToEnd.

Resultado final: **1181 .NET/PostgreSQL +10 Node +83 Chromium =1274 aprovados; zero falhas/pulos; exit0; 499.82 segundos**. Não somar execuções focadas/repetidas. Build/formato global/Node/frontend/seed/Chromium integram o comando. Bancos exclusivos descartáveis dualidade_l10_test_utf8 e dualidade_l10_ui_utf8 no cluster local de QA porta54411, template0/UTF8/C; nenhuma campanha ou banco real utilizado. A tentativa inicial de cluster no sandbox não permitia conexão; QA final usa cluster separado fora do isolamento. Senhas de seed são exclusivamente sintéticas.

## Segurança, limitações e autoria

Auditoria de diff e projeções: evidência não chega ao controlador; campos sem binding permitido não viram propriedade; fonte e posição ambientais reservadas; erros do novo validador são genéricos. A evidência não autoriza scripts, escrita interna, mudança de dono/permissão, obtenção racial ou concessão por lore. A auditoria de padrões privados/caminhos e reconstrução integra o manifesto final; não equivale a prova formal de segurança.

Evidência não executa sua descrição de ciclo/reversão; usa-se o comando legítimo correspondente. Não há undo de causalidade arbitrária nem executor automático dos efeitos conceituais sem contrato. Operações não computáveis conservam reconhecimento manual, sem alegar execução. Cadências/efeitos temporizados complexos delimitados no L08 e colisões/Expert ainda delimitados no L07/L09 continuam fora. Concessões individuais sem identidade/fonte/momento continuam dados ausentes; não há exame ou seleção automática. Disponibilidade ambiental permanece aprovação explícita do mestre, sem estoque ambiental paralelo.

Não surgiram perguntas autorais bloqueantes para os núcleos implementados. Para habilitar poderes particulares no futuro, faltam suas definições individuais e autorização de conteúdo; não perguntar novamente regras já encerradas.

## Arquivos, snapshot e transporte

Arquivos candidatos e SHA256 por caminho: .tools/l10-final/manifest.json. Snapshot inclui base L09, arquivos, patch versionado, logs, evidências e auditoria de reconstrução. Não contém stage/commit L10. ZIP completo candidato não consolidado: Downloads/Dualidade/Checkpoints/Dualidade_L10_Candidato_158a03a.zip; SHA256 externo no arquivo homônimo .sha256 e manifesto de entrega. O hash do ZIP é externo para evitar circularidade. O pacote reconstruído deve coincidir em todos os arquivos com a árvore candidata congelada. A auditoria detectou quatro diferenças somente de representação CRLF/LF em arquivos sem alteração lógica no Git (LICENSE, relatórios L05/HF1 e teste L09); cópias de transporte explícitas preservam os bytes exatos, sem ampliar os23 arquivos candidatos lógicos. Manifesto distingue candidatePaths de transportOnlyPaths.

[Planejamento L11](planejamento-l11.md) exclusivamente documental separa recuperado, verificado, completo, executável, arbitrado e aguardando autoria. Não importa195 talentos/107 Vox nem inicia L11.

Arquivos candidatos (23):

- Dualidade_Codex/01_REGRAS_NORMATIVAS.md
- Dualidade_Codex/03_MATRIZ_DE_TESTES.md
- docs/catalog-format.md
- docs/decisions/0028-l10-excecoes-arbitragem.md
- docs/handoff.md
- docs/l10-inventario.md
- docs/l10-relatorio.md
- docs/planejamento-fase-08.md
- docs/planejamento-l10.md
- docs/planejamento-l11.md
- docs/progress.md
- src/Dualidade.Application/Campaigns.cs
- src/Dualidade.Domain/Access.cs
- src/Dualidade.Domain/Assets.cs
- src/Dualidade.Rules/ArbitrationRules.cs
- src/Dualidade.Rules/AssetEngine.cs
- src/Dualidade.Rules/CombatValidation.cs
- src/Dualidade.Rules/EnergyRules.cs
- src/Dualidade.Tests/L10ArbitrationTransactionTests.cs
- src/Dualidade.Tests/L10ExceptionTests.cs
- src/Dualidade.Tests/RacialArsenalBoundaryTests.cs
- src/Dualidade.Web/src/AssetPanel.tsx
- src/Dualidade.Web/tests/l10.spec.ts

## Frase pro Gustavo entender

O mestre consegue justificar uma exceção sem ganhar um botão que burla as regras; a fonte ambiental aprovada paga do jeito correto, e as propriedades e transferências continuam passando pelo mesmo motor.
