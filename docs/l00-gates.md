# L00.2a — Avaliação interna dos gates de catálogo

16/12/2026. Subentrega de L00, após aplicação e execução local de L00.1 pelo diretor (10/10 testes Node, `git diff --check` sem mensagens). Nenhum GO para L01.

## Plano e contrato

- Reusar `SheetCatalog.ValidateTalents` e `AssetCatalogRules.Import` como verificadores estruturais; não criar segundo catálogo nem alterar os validadores existentes.
- Inventariar as definições realmente presentes em `CampaignState`: talentos, maestrias, itens, manifestações e propriedades. Maestrias existentes não têm revisão própria nem validador compartilhado; sua estrutura fica desconhecida neste diagnóstico, IDs vazios/duplicados são recusados. Técnicas, almas, vínculos e instâncias não são confundidos com definições revisadas de catálogo.
- Representar separadamente os oito gates do catálogo §9, cada qual desconhecido, confirmado ou bloqueado. A presença de texto de fonte, `Verified`, `Eligible`, `Known` ou `ManualOnly=false` não prova os gates. Validade estrutural é condição transversal. D01 continua adiado.
- Avaliar evidências internas por categoria, ID, revisão, campanha e fingerprint do conteúdo armazenado. O hash SHA-256 da serialização JSON atual é identificação técnica conservadora, não assinatura autoral nem contrato de serialização entre versões. Nenhuma evidência de outra revisão/campanha/conteúdo é transportada. Elegibilidade/conhecimento requer contexto específico; ausência de contexto não confirma o gate.
- Exigir referência não vazia e uma única evidência por gate no escopo pertinente; duplicidade/contradição bloqueia em vez de selecionar arbitrariamente. Uso exige gates 1–7 e estrutura válida; geração exige também gate 8. ManualOnly e Verified explicitamente falso impedem o indicador positivo, mas não cancelam arbitragem manual existente.

`CatalogGateRules.Inspect` é diagnóstico puro: valida em memória o conjunto atual, sem chamar comandos de importação/persistência, e não recebe evidências de aprovação. Reutiliza a validação de importação para referências/herança/ciclos, verifica também itens e manifestações armazenados para não presumir aplicação de normalizações. Se a validação de conjunto falhar, retorna erro, sem relatório parcial enganoso. O limite de tamanho do importador continua aplicável a esse diagnóstico; não é política de limite novo de campanha. Nenhum gate fica confirmado pela mera inspeção. Dados ausentes não viram zero, permissões ou regras.

`CatalogGateRules.Assess` é função de avaliação de evidências, não motor de autorização. Os indicadores `HasAutomationEvidence` e `HasGenerationEvidence` significam apenas completude documental/técnica segundo evidências fornecidas pelo servidor. Nenhum endpoint ou caminho de execução consome esses indicadores nesta entrega. Não aceitar evidências do cliente, persistir o contexto opaco como permissão ou expor o relatório bruto a jogadores. Revisão do estado, contexto autoritativo, autorização vigente e verificadores de capacidade deverão ser integrados antes de qualquer uso. Não existe ainda fornecedor de evidência canônica por definição/revisão; não importar o JSON documental de L00.1 como prova automática.

## Arquivos e verificações

- `src/Dualidade.Rules/CatalogGateRules.cs`: diagnóstico e avaliação pura, sem alterar os motores existentes.
- `src/Dualidade.Tests/CatalogGateTests.cs`: 6 casos Fact e 8 casos de Theory, 14 casos esperados (contagem estática). Cobrem ausência de prova, cada gate independente, fronteiras de identidade/contexto, contradição, draft/manual/estrutura/versão, pureza de inventário, mudança de conteúdo, referências inválidas e duplicidade.
- `docs/l00-gates.md` e `docs/progress.md`: escopo, registro de evidências e limitações.

No ambiente Leo, `node --test scripts/catalog-inventory.test.mjs` executado novamente: 10 passaram, sem falhas/pulos. O SDK .NET e PostgreSQL não estão disponíveis nesse ambiente; os novos testes C# **não foram compilados nem executados**. Não atribuir a baseline anterior de 270 ao código novo. Após aplicar o patch, rodar testes focados e depois a verificação integrada no Windows, usando os bancos descartáveis UTF-8 já preparados:

```powershell
& ./.tools/dotnet/dotnet.exe test src/Dualidade.Tests/Dualidade.Tests.csproj --filter 'FullyQualifiedName~CatalogGateTests'
./scripts/verify.ps1 -RequireDatabase -EndToEnd
```

## Checkpoint

L00.2a não conclui L00. Falta validar os testes C#, revisar a integração de evidências e os requisitos não-ID (não conceder acesso por texto), decidir o formato técnico de registro por revisão e manter habilitação real bloqueada. L00.1 continua inventário de fontes 195/107; a relação dessas fontes com as definições efetivamente importadas não foi criada. Nenhuma capacidade, talento, ficha, executor, catálogo canônico, migração SQL, endpoint, UI, bot ou Analytics foi introduzido. Sem push/deploy e sem L01.
