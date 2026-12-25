# G09-02a — handoff de execução

Gustavo confirmou o aceite operacional do G09-01c e deu GO exclusivo para G09-02a. HEAD `9f12a43e8a805dfb5c1e74c8d81d88bb532af1d795089b2c8219b3249c0abc06`, `main`, formato SHA-256, índice vazio e sem operação Git pendente. Os 24 caminhos do checkpoint `G09-01c-03-candidato.zip`, SHA-256 `48d5c3028fb16d0289cebd8c4f1fda724b1a7b4e43575df3eec0dc67316026cd`, foram conferidos por hash e tamanho. `git diff --check` exit 0. G09-01c soma 71 testes verdes anteriores e tem revisão técnica de Leo registrada no pedido. QA independente daquele recorte e homologação global são registros separados.

## Microetapa 1 — inventário e contratos

Fontes: P01 e P02, D09-007 e D09-012–017, D09-124, contrato §3, Q09-03, normas nas seções de identidade/progressão e ADR 0014. `SheetRules.Class/Cap` resolvem acesso/classificação histórica e teto. A matriz estrita de candidatos é adicional. `RacialIdentityRules.Validate` examina a forma do registro, enquanto `RacialEligibilityRules.Avatar` e `AvatarAcquisitionRules.Validate` cobrem a exceção existente. `RacialAccessRules.Inspect` é diagnóstico de forma/aptidão, sem conhecimento ou autorização de capacidade. `AcceptanceCapacityRules.Validate` cobre seleção e referência; `AscensionBudgetRules.Validate/Describe` descreve limites de estágios, sem ativação. `PrepareStageAdvance` é um fluxo de transição de ficha existente e não será acionado para candidatos.

Arquivos previstos: `CandidateIdentityRules.cs`, `CandidateIdentityConditioning.cs`, `CandidateIdentityTests.cs` e este handoff. Evidência pré-validada separada da receita, vinculada ao ID lógico e à origem do candidato. O núcleo puro não implementa o adaptador que verifica a origem e a integridade da evidência autoritativa. A resolução monta uma projeção interna mínima e não a retorna como ficha. Usa fatos narrativos distintos de conhecimento, acesso legítimo, definição, executor e autorização, sem conceder acesso técnico. NA vem apenas da evidência autoral. Aparência é um campo à parte. A projeção permite reutilizar a classe e o teto sem mutar legados, criar concessões, reservar itens, ativar capacidades ou inventar XP.

Lacuna de representação: `ProgressionAccess` e `ManagedTechniqueAccess` são resumos e não registram os seis fatos separadamente, a prova de perda de Relíquia ou a condição de Imortal. `RacialAccessRules` não resolve a forma sistêmica de Profano. ADR proposto antes do código para registrar a fronteira futura; sem alteração de modelos persistidos ou política de acesso no lote.

Próxima ação após o checkpoint de inventário: implementar e testar identidade, classe e nível. Nenhuma alteração funcional executada até aqui.

## Microetapa 2 — identidade, classe e nível em execução

Checkpoint de inventário verificado por extração. Implementar matriz estrita do candidato, validação de evidência ligada a identidade e exceções, projeção de classe/teto, NA e aparência. O teste desta etapa precede a validação de escolhas de Aceitação e a integração com os domínios finitos.

### Identidade, classe e nível verificados

`CandidateIdentityRules.cs` e `CandidateIdentityTests.cs` criados. A matriz principal valida origem real, classe solicitada, técnica narrativa dos puros, vínculo ou perda comprovada de Relíquia, Profano autoral com dois vínculos e as exceções. O cálculo usa `SheetRules.Class/Cap` e `AvatarAcquisitionRules.Validate`. Atributo narrativo de ameaça permanece fornecido pela autoridade. Nenhuma mudança no motor existente.

`.tools/dotnet/dotnet.exe test src/Dualidade.Tests/Dualidade.Tests.csproj --no-restore --disable-build-servers -m:1 -nr:false -p:UseSharedCompilation=false --filter FullyQualifiedName~Dualidade.Tests.CandidateIdentityTests` → 12 aprovados, zero falhas e pulos, exit 0. Último verde: identidade, classe e nível. Próxima ação após verificar o checkpoint: aplicar validadores de Aceitação, Assimilação e orçamento, integrar travas e diagnóstico de elegibilidade ao G09-01c, e executar as fixtures adicionais.

## Microetapa 3 — estágios e condicionamento em execução

As formas convencionais começam inativas na projeção. O orçamento finito pode ter teto conhecido e uso restante desconhecido, sem inventar histórico ou saldo. Aceitação exige seleção autoral explícita, inclusive a opção vazia. Assimilação informa permanência e preserva seleção anterior quando comprovada. A adaptação entrega razões de identidade estáveis por combinação junto do domínio de G09-01c, com travas duras e massa solicitada preservada.

### Estágios e condicionamento verificados

As escolhas de Aceitação são explícitas e validadas pelo motor, com cópia imutável na saída. A Assimilação exige forma confirmada, mantém a permanência e não cria histórico de consumo. Desconhecimento preserva arbitragem. Conflito, Coexistência e Aceitação começam sem Ascensão ativa, com uso restante desconhecido. `CandidateIdentityConditioning.cs` usa a enumeração e a normalização do G09-01c, associa o motivo da identidade à combinação e usa travas como restrições nomeadas. A busca exata continua separada, usando o mesmo domínio condicionado.

Filtro `CandidateIdentityTests` → 22 aprovados, zero falhas/pulos, exit 0. Checkpoint `G09-02a-03-estagios-condicionamento.zip`. Próxima ação: reforçar o teste de determinismo na adaptação e o bloqueio de exceções no sorteio, executar verificação cumulativa e registrar operação e pendências.

## Resultado final — revisão e aceite pendentes

### Matriz implementada

| Origem real | Condição para classe no candidato |
| --- | --- |
| Humano | Marcial na ausência de Relíquia legítima ou perda verificada de acesso histórico. Sobrenatural com um desses fatos. |
| Demônio Puro e Deusa Pura | Sobrenatural por D09-012. A existência da técnica é intrínseca à origem; conhecimento, acesso, definição, executor e automação exigem evidência própria. |
| Profano | Atribuição autoral confirmada e evidência de acesso legítimo a técnica inata e Relíquia. Sobrenatural. A forma mecânica continua desconhecida pelo motor vigente. |
| Híbrido | Estágio e natureza registrados mediante evidência correspondente. A classe resulta de acesso legítimo ou perda verificada de Relíquia. Ascensão ou aptidão racial isolada não muda a classe. |

Aparência e NA ficam em campos independentes. A prévia não deduz acesso pela aparência, estágio, Vox convencional ou Strahl. Para primeiro Eco, Avatar e Imortal, apenas atribuição explícita e evidência externa já validada. A elegibilidade e a aquisição de Avatar são conferidas pelo motor. O teto vem de `SheetRules.Cap`; ultrapassá-lo rejeita o nível sem ajuste ou progressão simulada. Imortal, isoladamente, não libera teto. Os fatos mecânicos de uma técnica podem permanecer indisponíveis sem impedir sua existência narrativa. Nenhum item exclusivo é criado, reservado ou vinculado pela prévia.

As travas entram como restrições do G09-01c, mantendo as chances solicitadas separadas das efetivas e preservando os motivos. Uma receita exclusivamente inválida retorna inviabilidade; o limite computacional mantém seu diagnóstico. LQA-08 e LQA-09 ficam registrados como cuidados em aberto para o orquestrador. A descrição individual desses identificadores não consta nas fontes locais consultadas. Os cuidados explícitos do pedido permanecem: conservar travas e diagnósticos da busca e não interpretar um testemunho de quotas como amostra aleatória.

Decisões atendidas no recorte D09-007/012/013/014/015/016/017/124 e Q09-03. A evidência de autoridade é uma dependência confiável do núcleo puro, sem adaptador ou persistência neste microlote. ADR 0032 proposto descreve essa lacuna e a indefinição da forma de Profano. Assimilação sem natureza resolvida fica com diagnóstico, sem inferência. As fixtures são sintéticas.

### Verificações executadas

- SDK local 10.0.405. `.tools/dotnet/dotnet.exe build Dualidade.sln --no-restore --disable-build-servers -m:1 -nr:false -p:UseSharedCompilation=false` → exit 0, zero avisos, zero erros.
- `.tools/dotnet/dotnet.exe test src/Dualidade.Tests/Dualidade.Tests.csproj --no-build --no-restore --filter 'FullyQualifiedName~Dualidade.Tests.GenerationRandomTests|FullyQualifiedName~Dualidade.Tests.GenerationDistributionTests|FullyQualifiedName~Dualidade.Tests.GenerationNumericDistributionTests|FullyQualifiedName~Dualidade.Tests.FiniteConditioningTests|FullyQualifiedName~Dualidade.Tests.ExactCompositionTests|FullyQualifiedName~Dualidade.Tests.CandidateIdentityTests' --logger 'console;verbosity=detailed'` → 95 aprovados, zero falhas e pulos, exit 0. Rerodado com build serial após formato, com o mesmo filtro e resultado. Dos 95, 71 anteriores e 24 novos.
- `.tools/dotnet/dotnet.exe format Dualidade.sln --verify-no-changes --no-restore --include src/Dualidade.Rules/Generation/CandidateIdentityRules.cs src/Dualidade.Rules/Generation/CandidateIdentityConditioning.cs src/Dualidade.Tests/CandidateIdentityTests.cs` → exit 0 após aplicar correção de whitespace na expressão `with` de um teste (checagem inicial exit 2). `git diff --check` e conferência do índice → exit 0. Suíte integrada global não executada.
- Dos 24 caminhos do overlay anterior, 21 intactos por hash. Acréscimos operacionais apenas em `AGENTS.md`, `docs/planejamento-fase-09.md` e `docs/progress.md`. Cinco novos caminhos: dois arquivos de regras do candidato, suas fixtures, ADR proposto e este handoff. A `main` permanece no HEAD base e o índice segue vazio. Logs sanitizados em `evidence/`.

### Checkpoints e retomada

`G09-02a-01-inventario.zip`, `G09-02a-02-identidade-classe-nivel.zip`, `G09-02a-03-estagios-condicionamento.zip` e `G09-02a-04-candidato.zip`, com manifestos adjacentes, em `C:\Users\Gustavo\Downloads\Dualidade\Checkpoints\F09\` e cópia local em `.tools/F09-operacao/checkpoints/`. O último verde inclui HEAD base, os 29 caminhos e evidências de build/testes/formato. Leo pode extrair, verificar hashes e revisar a matriz e a fronteira de confiança. Dot pode repetir os comandos com o SDK local. O candidato já está na árvore de trabalho. Qualquer consolidação depende do aceite do diretor. G09-02b permanece bloqueado.
