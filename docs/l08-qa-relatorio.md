# L08-QA FINAL — recorte aprovado para consolidação local

Aceite posterior: o diretor aprovou o recorte entregue e autorizou a consolidação e exportação na Operação L09. Antes de qualquer edição L09, os73 caminhos foram conferidos contra `.tools/l08-qa-final/manifest.json`, com todos os hashes idênticos, HEAD/branch/índice correspondentes. Auditoria de459 caminhos versionados/candidatos: nenhum caminho privado ou padrão de credencial privada encontrado; fontes normativas e fixtures sintéticas são intencionais. Somente documentação de aceite foi atualizada para o checkpoint, sem alteração funcional nem necessidade de repetir a suíte integral. Hash do commit e manifesto do ZIP real constarão no registro de consolidação e no relatório L09. Os avisos de ausência de aceite abaixo descrevem o momento da auditoria anterior e foram superados por este aceite.

Autorização: pedido L08-QA FINAL do diretor, recebido por anexo nesta execução. Escopo: auditar o candidato completo A–F, corrigir defeitos demonstrados, completar modalidades com contrato suficiente, homologar localmente e planejar L09. **Não há aceite final do diretor neste relatório. Sem stage, commit, push, deploy ou implementação L09.**

## Estado inicial e preservação

- Repositório: `C:\Users\Gustavo\Desktop\dual`; branch `codex/l04-b`; HEAD `ae5ee16fd7c03077a2dce84ff855228a46753ddda48391a61c35f7c9d7d16e61`, contendo L07 consolidado.
- Candidato L08 recebido: **64 caminhos**, 40 modificados versionados e 24 novos; índice vazio. Não foram reaplicados patches anteriores. Leitura incluiu instruções raiz/internas, contrato, normas, pendências, catálogo, matriz, planejamento, handoff/progress e todos os contratos `docs/l08-*.md` existentes.
- Snapshot recuperável criado **antes da primeira edição**: `.tools/l08-qa-inicial/manifest.json` com HEAD, branch, tamanhos e SHA256 dos 64 arquivos; cópias exatas em `files/` e diff binário em `tracked.patch`. Ignorado pelo Git. Recuperação deve ser feita em cópia isolada do HEAD mais esses arquivos, sem sobrescrever o working tree atual.
- Aceite DEV de origem informado pelo diretor: **1049 .NET/PostgreSQL + 10 Node + 66 Chromium = 1125**, zero falhas/pulos, chunk309,02kB. Log de origem `.tools/leo-logs/l08-f-hf1-db.log`. O comunicado posterior supera os avisos históricos de DEV pendente dos pacotes A–F.

## Resultado funcional

O portador mantém vínculo, conhecimento, aprendizado, consentimento e maestria separados. Liberação abre com movimento e pagamento, conserva a ativa quando o consentimento é retirado e termina gratuitamente no próprio turno ou fora de combate em fronteira segura. Novos vínculos não herdam conhecimento/prova. Dependentes e agendas terminam quando a origem legítima se perde; instâncias explicitamente independentes conservam seu contrato.

Imposição usa a técnica inata própria. A prévia agora valida custo/movimento **sem revelar a rolagem futura**. Na confirmação, o servidor resolve a tentativa; lesão paga integralmente, registra contador/cooldown e termina o restante do turno pelo motor existente. Recuperação cerebral deliberada de Mestre usa bônus e taxa20%Eref antes de Controle/sobrecarga, inclusive cooldown sem lesão, preservando contador e última tentativa. A descrição pública de Mestre permanece vaga e não publica a tabela cerebral.

O controlador ganhou execução direta apenas de Imposição self conhecida, sem efeitos/manutenção e com políticas conhecidas. O mestre continua arbitrando o recorte autorizado mais amplo. Várias manutenções da mesma Liberação podem usar uma cadência explicitamente declarada e cobrança conjunta. Incompatibilidade entre Liberações pode ser configurada pelo mestre por identidades estáveis, sem nomes ou conteúdo canônico inventados.

## Defeitos encontrados e correções

| Achado | Causa comprovada | Correção e evidência |
|---|---|---|
| Prévia antecipava abertura/lesão de Imposição | `PreviewAssets` executava o mesmo candidato com RNG de confirmação; cursor persistido não avançava, mas o mestre via o resultado futuro e podia cancelar | `ImpositionRules.Preview` sem sorteio, instância ou tentativa futura; UI deixa claro o que foi validado. Dois testes com faces que lesionam/não lesionam, PostgreSQL e Chromium |
| Colisão isolada de regeneração podia selecionar tentativas pelo resultado | Só a falha por lesão entrava no fim de turno que poderia ser recusado por colisão de periódico/regeneração | Guard da fronteira conhecido antes do sorteio para qualquer tentativa com risco. Faces opostas têm a mesma recusa, sem mutação. Não se inventou prioridade da colisão |
| Checkpoint podia restaurar estado cerebral antigo ou fatos de acesso | Restore restaurava Sheet/Assets do passado, embora mantivesse permissões atuais e o maior cursor | Barreira específica antes da prévia e no motor: não reverter cérebro, vínculo/consentimento/conhecimento/prova, titularidade, selo, disponibilidade da fonte e incompatibilidade. Teste puro + recusa transacional, sem apagar eventos/recibos |

## Complementos com contrato suficiente

| Entrega | Implementação | Limite preservado |
|---|---|---|
| Manutenções múltiplas de Liberação | `ManifestationScheduleRules`, `ResourceTime`, campos opcionais de agenda/efeito: grupo fixado, pagamento simultâneo, insuficiência sem débito parcial | Uma cadência explícita compartilhada; não políticas em relógios independentes ou prioridade entre capacidades |
| Imposição simples do controlador | `ImpositionAccess`, revisão de encontro e resolução de escopo/alvo no servidor, botão na UI | Só self conhecido, sem efeitos/manutenção, custo conhecido; sem risco/resultado escolhido pelo cliente |
| Restrição de Liberações simultâneas | `Relic.ReleaseConstraint` com grupo e fonte, validação em abertura e relações, cadastro reservado ao mestre | Não cadastra Thalya/Cronos, não usa nome de exibição e não cria pactos de jogador |
| Overflow e fronteiras | Cálculo de cooldown em rodadas, conversão para segundos e soma ao relógio verificados antes de RNG/custo | Limite de representação não vira regra autoral de máximo de tentativas |
| Cobertura própria do frontend L08 | Três testes Chromium com API/PostgreSQL real | Sem endpoint de teste, mock de regra, seed ou resultado enviado pelo navegador |

## Matriz de regras e implementação auditada

| Regra autoral | Evidência de implementação | Evidência executável / situação |
|---|---|---|
| Um vínculo ativo por Relíquia e portador; técnica pertence à alma original | `AssetEngine.ValidateRelations`, BindRelic, `TechniqueOriginRules` | `RelicBondExclusivityTests`, `RelicBondTransactionTests`, `TechniqueOriginTests`; legado inconsistente recusado sem migrar/inventar vínculos |
| Conhecimento ≠ consentimento ≠ uso aprendido ≠ maestria | Revelations/LearnedManifestations por vínculo/origem/revisão; `AssetProjection`; retirada não apaga maestria | `RelicConsentReconciliationTests`, testes de revelação na partial `TechniqueOriginTests`, Chromium L08; novo vínculo sem herança |
| Retirar consentimento preserva ativa; nova ativação exige | Guard de abertura distinto de autorização da instância ativa | Testes A4/C2 e Chromium de revelação/Liberação |
| Liberação movimento; término voluntário gratuito; sem cooldown/risco/barra adicional | `RelicReleaseRules`, raiz fixada e lifecycle, UI | `TechniqueOriginTests`; Chromium verifica bônus/principal intactos, movimento consumido e ausência de refund |
| Duração e custos individuais, não universais | Políticas explícitas e adaptadores de duração; ausência de contrato gera erro | Testes de agenda/instante/insuficiência. Complexidade ainda não adaptada listada abaixo |
| Fonte perdida encerra dependentes e agendas; independência explícita | `AssetEngine.Synchronize`, `ResourceTime`, origem/vínculo fixados | `TechniqueOriginTests`, testes existentes de lifecycle/correção/parcela; grupo de manutenção novo também testado após EndBond |
| Inata própria para Imposição, nunca técnica da Relíquia | `TechniqueOriginRules`, `ImpositionRules.Blocked` e Prepare | `TechniqueOriginTests`, `ImpositionExecutorTests`; perda de acesso não apaga classe histórica |
| Risco0/5/10/20/40/80/100/100 e cooldown2^n rodadas | `ImpositionAttemptRules`, RNG do encontro, estado reservado | `ImpositionAttemptTests`, `ImpositionExecutorTests`, novos testes de prévia e overflow |
| Validar antes de rolar; lesão impede abertura; falha integral e fim normal | Candidato de sucesso completamente validado antes do risco; pagamento validado separado; `CombatTurns.EndTurn` | `ImpositionExecutorTests`, transações reais, Chromium até lesão garantida no máximo na sétima tentativa; ações anteriores não revertidas |
| Cooldown do sucesso só no encerramento efetivo | `ImpositionRules.ReconcileEnded` | Testes de fim voluntário, relógio, perda de acesso e persistência existentes |
| Lesão e prazo independentes; descanso longo só reseta contador | `ResourceTime`, estado Imposition e lesão ID | `ImpositionExecutorTests`, `CerebralRecoveryTests`; preservada regressão inversa do descanso |
| Recuperação cerebral de Mestre deliberada bônus, taxa20%Eref e integral | `RegenerationRules`, `RegenerationCombatRules`, `RegenerationAccess`, `RegenerationForm` | `CerebralRecoveryTests`: segunda5% lesionada → cura → terceira10% com face6–10; PostgreSQL e Chromium com sobrecarga efetiva |
| Remover só lesão de Imposição/CD, preservar histórico e outras lesões | Vínculo exato InjuryId; exclusão da via anatômica genérica e outros modos | `CerebralRecoveryTests`, Chromium; sem HP obrigatório e sem lesão fictícia |
| Sigilo/autorização atual inclusive replay | Projeções de Assets/Resources/Combat, autorização anterior ao recibo | Testes de transações, hub/export, quatro confirmações concorrentes, reconexão, pausa e revogação; controlador sem tabela/percentil/histórico reservado |
| Pacto Thalya/Cronos sem simultaneidade | Infraestrutura declarativa por grupo/fonte em Relic | Fixture sintética apenas; associação canônica ainda não cadastrada |
| Maelgrave: Apagar convencional, Escrever depende de Liberação selada | Regras/catalog/planejamento reconciliados; capacidade/selo já têm infraestrutura genérica | Nenhum poder particular ou interpretação de Liberação permanente implementados |

Os arquivos partial `TechniqueOriginTests.cs`, `ImpositionExecutorTests.cs`, `CerebralRecoveryTests.cs` e `L08FinalAuditTests.cs` compõem a mesma classe de testes. Usar o filtro pela classe cobre os quatro arquivos.

## Verificação efetivamente executada

**Aceite técnico local integral: 1138 aprovados, zero falhas e zero pulos; exit0.** Em relação ao baseline de origem1125: +10 casos .NET e +3 cenários Chromium. Não houve remoção ou skip de teste existente. Este resultado não substitui a revisão e o aceite do diretor.

| Verificação integral | Resultado real |
|---|---|
| Restore/build .NET | Exit0, zero warnings/errors no build |
| Formatação global C# | `dotnet format --verify-no-changes --no-restore`, exit0 |
| .NET/PostgreSQL real | **1059/1059**, zero falhas/pulos,13s |
| Node, inventário documental | **10/10**, zero falhas/pulos,60,12ms |
| Migração e seed sintético | Exit0, banco E2E isolado |
| npm ci, lint, produção e orçamento | Exit0; maior chunk **309,44kB**, limite500kB; JS total570,28kB |
| Chromium integral | **69/69**, zero falhas/pulos,6,4min |
| Comando integral | **422,24s**, inícioUTC2026-12-19T20:07:33.3211661, fimUTC2026-12-19T20:14:35.5659076, exit0 |
| TypeScript adicional | `npx tsc --noEmit`, exit0 |

O teste existente de falha de módulo de diagnóstico injeta deliberadamente erro de importação e verifica a recuperação da navegação; a mensagem React/Vite correspondente no log não é uma falha de suíte. Não houve execução remota de CI, Docker ou deploy; não são apresentados como verificados.

- Comando exigido: `pwsh -NoProfile -ExecutionPolicy RemoteSigned -File ./scripts/verify.ps1 -RequireDatabase -EndToEnd`.
- Log integral: `.tools/l08-qa-acceptance.log`; início/fim UTC, duração total e exit code: `.tools/l08-qa-acceptance-result.json`.
- Ambiente: SDK .NET10.0.405, Node24.21.0, npm11.19, PostgreSQL18.7 e Chromium gerenciado pelo Playwright existente. Sem novas dependências.
- Cluster desta auditoria: `.tools/pg-l08-qa-final`, porta54408, bancos novos e separados `dualidade_l08_qa_test_utf8` e `dualidade_l08_qa_e2e_utf8`. Não utilizaram os bancos DEV. Seed apenas sintético, sem credenciais privadas ou conteúdo autoral importado.
- Execução preliminar completa .NET:1055/1055. Após quatro casos novos de fronteira/overflow, filtro `FullyQualifiedName~TechniqueOriginTests`: **51/51**, exit0, zero skips; log `.tools/l08-qa-focused-final.log`. A suíte integral posterior de1059 revalidou também as regressões fora desse filtro.
- Chromium próprio L08: **3/3**,20,0s, exit0; log `.tools/l08-qa-chromium-focused.log`. Lint e `npx tsc --noEmit` também passaram. Não confundir este foco com o aceite integral.
- Falhas intermediárias preservadas: primeira suíte .NET em bancos descartáveis WIN1252 teve5 erros22P05 de encoding em JSONB; novos bancos UTF8 criados com template0 e encoding verificado resolveram todos, sem alterar testes/produto para acomodar encoding. Fixtures novas corrigidas após recusa legítima de política/estado/perfil; uma expectativa de custo foi ajustada para incluir a sobrecarga real, sem retirar a asserção de valor. Logs `.tools/l08-qa-dotnet.log`, `.tools/l08-qa-unicode.log` e `.tools/l08-qa-dotnet-utf8.log`. Nenhum teste foi ignorado ou enfraquecido para esconder falha real.

## Limitações remanescentes

| Classe | Limitação concreta | Comportamento atual / próximo passo |
|---|---|---|
| Técnica | Efeitos estruturados complexos na raiz temporizada de Liberação | Raiz agendada exige zero efeitos. Instantânea resolve consequências fixas arbitradas; manual permite registro/consequências no fluxo existente. Adaptar aplicação/tick/reversão por operação antes de habilitar uma raiz complexa; não declarar execução automática completa |
| Técnica/autoral localizada | Relógios diferentes de segundos explícitos e cadências independentes | Sem conversão universal de turno/rodada/evento. Usar somente adaptador com início/fração/expiração definidos; regra global10s não resolve toda colisão |
| Conteúdo/técnica | Custos especiais de Imposição fora de políticas convencionais próprias | Modalidades suportadas exigem políticas explícitas. Várias políticas próprias já são possíveis; não inferir sacrifício, Eco ou Energy alheia. Ficha individual e eventual adaptador de pagamento são necessários |
| Técnica/autoral localizada | Periódico/regeneração no fim do turno e outras prioridades ainda não arbitradas | Tentativa com risco potencialmente encerrando turno nessa colisão é bloqueada antes da rolagem. Sol antes de manutenção continua fechado; não se inventou ordem de outros efeitos. Expert em salvas/variantes/trajetórias permanece fora deste recorte |
| Técnica | Correção que atravesse cérebro/acesso legítimo | Checkpoint genérico bloqueado com erro explícito; futuro comando específico precisa evidenciar fatos corrigidos, preservar RNG/recibos e revalidar autorização. Não editar banco como contorno |
| Técnica | Morte verdadeira da alma da Relíquia versus integridade/correção administrativa | Não há executor de reparação/ressurreição. SaveRelic continua edição administrativa auditada e não distingue formalmente erro de cadastro de morte verdadeira; não usar aumento de integridade como reparação canônica. Exige discriminador/histórico antes dessa automação |
| Conteúdo não cadastrado | Identidades estáveis de Thalya/Cronos | Infraestrutura pronta; associação factual depende de cadastro comprovado. Sem grupo canônico, o pacto específico ainda não é aplicado automaticamente |
| Conteúdo não cadastrado | Fichas completas de Gyro/Maelgrave e outras Relíquias | Sem valores/IDs/poderes inventados. O contrato do selo e origem está documentado; disponibilidade individual não foi concedida |
| Autoral localizada | Fronteiras simultâneas e efeitos individuais sem contrato | Bloquear somente a modalidade afetada; perguntas abaixo. Não criar prioridade universal |

## Perguntas realmente restantes

Não é necessária nova decisão para usar o recorte suportado e testado. Para habilitar modalidades atualmente recusadas:

1. **Fato de conteúdo:** quais registros autorais estáveis de Relíquia correspondem a Thalya/Cronos e qual fonte deve acompanhar a associação? Não perguntar se o pacto existe: isso já foi decidido.
2. **Por ficha complexa:** quais efeitos são de abertura, recorrentes ou revertidos no fim, com quais alvos e referências aprovadas? Se a ficha já responder, é somente trabalho de adaptação técnica; não voltar a submeter a regra fechada.
3. **Somente relógio/colisão não definido:** a primeira fração de duração conta e qual fronteira/evento tem prioridade quando coincide com regeneração/periódico/expiração? Preservar prioridades já respondidas, sobretudo sol antes de manutenção.
4. **Somente custo especial não definido:** qual recurso, pagador, instante e política em tentativa frustrada/interrompida constam da ficha individual? A falha cerebral convencional integral já está fechada; não reabrir esse ponto nem presumir sacrifício de Strahl.

Não são perguntas abertas: ação de Liberação, encerramento gratuito, preservação da ativa sem consentimento, maestria/prova por vínculo, risco/cooldown, taxa cerebral, modo deliberado/bônus, preservação do contador/histórico, vital opçãoB, P07, floor da corrosão ou exposição solar. Neurologia diversa da lesão de Imposição continua sem generalização.

## Consolidação proposta e ponto de parada

1. Leozão e Dot revisam este candidato e suas limitações; Gustavo fornece aceite explícito. O resultado da suíte não equivale a esse aceite.
2. Após autorização, conferir novamente HEAD/branch/índice/diff, inventário e sensíveis versionados. Selecionar exclusivamente os arquivos do candidato aprovado, criar commit local em português e registrar seu hash. Nenhum stage/commit foi feito nesta execução.
3. Somente depois do commit aprovado, exportar ZIP do HEAD com `git archive`, manifesto e revisão identificada para o diretório de checkpoints autorizado. Não produzir ZIP que aparente conter mudanças ainda não consolidadas no HEAD.
4. L09 permanece apenas no [plano técnico](planejamento-l09.md), dependente de novo GO. Sem push/deploy. Parar para QA do candidato.

## Inventário final

**73 caminhos**: 42 modificados versionados e 31 novos. Inclui os64 recebidos e9 caminhos acrescentados nesta auditoria. Nenhuma alteração staged. `git diff --stat` isolado não contabiliza os novos.

Manifesto final e cópias recuperáveis do candidato: `.tools/l08-qa-final/manifest.json` e `files/`, além de `tracked.patch`. Não é ZIP do HEAD ou commit. Relatório, inventário e hashes correspondem ao working tree final.

| Estado Git | Caminho | Origem |
|---|---|---|
| Modificado | `docs/catalog-format.md` | Candidato recebido |
| Novo | `docs/decisions/0023-l08-liberacao-imposicao-qa.md` | Auditoria atual |
| Modificado | `docs/decisoes-remanescentes-reconciliacao.md` | Candidato recebido |
| Modificado | `docs/handoff.md` | Candidato recebido |
| Novo | `docs/l08-a1-vinculos.md` | Candidato recebido |
| Novo | `docs/l08-a2-qa-db.md` | Candidato recebido |
| Novo | `docs/l08-a2-vinculos.md` | Candidato recebido |
| Novo | `docs/l08-a3-origem.md` | Candidato recebido |
| Novo | `docs/l08-a4a-consentimento.md` | Candidato recebido |
| Novo | `docs/l08-a4b-revelacao.md` | Candidato recebido |
| Novo | `docs/l08-auditoria-tecnicas-reliquias.md` | Candidato recebido |
| Novo | `docs/l08-b1-liberacao.md` | Candidato recebido |
| Novo | `docs/l08-b2a-fronteira.md` | Candidato recebido |
| Novo | `docs/l08-b2b-c1-liberacao.md` | Candidato recebido |
| Novo | `docs/l08-c2-liberacao.md` | Candidato recebido |
| Novo | `docs/l08-d0-imposicao.md` | Candidato recebido |
| Novo | `docs/l08-d1-e-imposicao.md` | Candidato recebido |
| Novo | `docs/l08-f-regeneracao-cerebral.md` | Candidato recebido |
| Novo | `docs/l08-qa-relatorio.md` | Auditoria atual |
| Modificado | `docs/planejamento-fase-08.md` | Candidato recebido |
| Novo | `docs/planejamento-l09.md` | Auditoria atual |
| Modificado | `docs/progress.md` | Candidato recebido |
| Modificado | `Dualidade_Codex/01_REGRAS_NORMATIVAS.md` | Candidato recebido |
| Modificado | `Dualidade_Codex/02_DECISOES_PENDENTES.md` | Candidato recebido |
| Modificado | `Dualidade_Codex/03_MATRIZ_DE_TESTES.md` | Candidato recebido |
| Modificado | `Dualidade_Codex/04_CATALOGO_E_IMPORTACAO.md` | Candidato recebido |
| Modificado | `Dualidade_Codex/fases/03_energia_tempo_descanso.md` | Candidato recebido |
| Modificado | `Dualidade_Codex/fases/04_catalogos_propriedades.md` | Candidato recebido |
| Modificado | `Dualidade_Codex/fases/08_sobrenatural.md` | Candidato recebido |
| Modificado | `src/Dualidade.Application/AssetProjection.cs` | Candidato recebido |
| Modificado | `src/Dualidade.Application/Campaigns.cs` | Candidato recebido |
| Novo | `src/Dualidade.Application/ImpositionAccess.cs` | Auditoria atual |
| Modificado | `src/Dualidade.Application/RegenerationAccess.cs` | Candidato recebido |
| Modificado | `src/Dualidade.Application/TableCommands.cs` | Auditoria atual |
| Modificado | `src/Dualidade.Domain/Assets.cs` | Candidato recebido |
| Modificado | `src/Dualidade.Domain/Regeneration.cs` | Candidato recebido |
| Modificado | `src/Dualidade.Domain/Resources.cs` | Candidato recebido |
| Modificado | `src/Dualidade.Rules/AssetCatalogRules.cs` | Candidato recebido |
| Modificado | `src/Dualidade.Rules/AssetEngine.cs` | Candidato recebido |
| Modificado | `src/Dualidade.Rules/EnergyRules.cs` | Candidato recebido |
| Modificado | `src/Dualidade.Rules/HartowanieCombatRules.cs` | Candidato recebido |
| Novo | `src/Dualidade.Rules/ImpositionAttemptRules.cs` | Candidato recebido |
| Novo | `src/Dualidade.Rules/ImpositionRules.cs` | Candidato recebido |
| Novo | `src/Dualidade.Rules/L08RestorationRules.cs` | Auditoria atual |
| Modificado | `src/Dualidade.Rules/ManifestationCommitRules.cs` | Candidato recebido |
| Modificado | `src/Dualidade.Rules/ManifestationLifecycleRules.cs` | Candidato recebido |
| Modificado | `src/Dualidade.Rules/ManifestationScheduleRules.cs` | Candidato recebido |
| Modificado | `src/Dualidade.Rules/RacialBoundaryRules.cs` | Candidato recebido |
| Modificado | `src/Dualidade.Rules/RegenerationCombatRules.cs` | Candidato recebido |
| Modificado | `src/Dualidade.Rules/RegenerationRules.cs` | Candidato recebido |
| Novo | `src/Dualidade.Rules/RelicReleaseRules.cs` | Candidato recebido |
| Modificado | `src/Dualidade.Rules/ResourceEngine.cs` | Candidato recebido |
| Modificado | `src/Dualidade.Rules/ResourceTime.cs` | Candidato recebido |
| Modificado | `src/Dualidade.Rules/TableRules.cs` | Auditoria atual |
| Novo | `src/Dualidade.Rules/TechniqueOriginRules.cs` | Candidato recebido |
| Novo | `src/Dualidade.Tests/CerebralRecoveryTests.cs` | Candidato recebido |
| Novo | `src/Dualidade.Tests/ImpositionAttemptTests.cs` | Candidato recebido |
| Novo | `src/Dualidade.Tests/ImpositionExecutorTests.cs` | Candidato recebido |
| Novo | `src/Dualidade.Tests/L08FinalAuditTests.cs` | Auditoria atual |
| Novo | `src/Dualidade.Tests/RelicBondExclusivityTests.cs` | Candidato recebido |
| Novo | `src/Dualidade.Tests/RelicBondTransactionTests.cs` | Candidato recebido |
| Modificado | `src/Dualidade.Tests/RelicConsentReconciliationTests.cs` | Candidato recebido |
| Novo | `src/Dualidade.Tests/TechniqueOriginTests.cs` | Candidato recebido |
| Modificado | `src/Dualidade.Web/src/api.ts` | Candidato recebido |
| Modificado | `src/Dualidade.Web/src/AssetPanel.tsx` | Candidato recebido |
| Modificado | `src/Dualidade.Web/src/assets.ts` | Candidato recebido |
| Modificado | `src/Dualidade.Web/src/combat.ts` | Candidato recebido |
| Modificado | `src/Dualidade.Web/src/CombatPanel.tsx` | Candidato recebido |
| Modificado | `src/Dualidade.Web/src/RegenerationForm.tsx` | Candidato recebido |
| Modificado | `src/Dualidade.Web/src/ResourceEditor.tsx` | Candidato recebido |
| Modificado | `src/Dualidade.Web/src/resources.ts` | Candidato recebido |
| Modificado | `src/Dualidade.Web/src/RestPanel.tsx` | Candidato recebido |
| Novo | `src/Dualidade.Web/tests/l08.spec.ts` | Auditoria atual |
