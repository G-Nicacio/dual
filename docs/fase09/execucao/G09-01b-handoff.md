# G09-01b — candidato externo preparado pelo Leo

**Estado:** código candidato preparado e revisão matemática independente em Python executada; compilação, testes C# e formato no DEV ainda pendentes. Não homologado. O pedido de continuar (“show next”, 21/12/2026) foi interpretado como GO para preparar o candidato deste microlote; o aceite formal de 01a/QA Dot permanece separado. Aplicar somente após confirmar esse pré-requisito. Nenhum acesso ao disco Windows, stage, commit, push, merge ou deploy. Nenhuma alteração nos arquivos de 01a ou nas regras do combate.

Base HEAD F08: `9f12a43e8a805dfb5c1e74c8d81d88bb532af1d795089b2c8219b3249c0abc06`. Overlay exigido: `G09-01a-03-candidato.zip` (SHA256 `532b45b3c2ae32ad902c5dbfb1f6c13dd72753b1a434db1716d8c65f9e3ffa40`). O arquivo `BASE.tsv` no pacote externo fixa os cinco arquivos C# de 01a e os seis contratos G09-00; conferir antes de copiar. Não sobrescrever alterações do usuário. `AGENTS.md` e `docs/progress.md` não foram editados: atualizar a autorização/status na consolidação posterior ao aceite; não confundir este candidato com o encerramento de 01a.

## Escopo

D09-009/022/024/136/148/223, contrato §2, recortes Q09-02/12/13/20. Uniforme, triangular, normal verdadeiramente truncada, lognormal com limites opcionais, misturas e projeção inteira explicitamente parametrizada. Sem presets demográficos, sem geração de fichas, condicionamento 01c, catálogo, DB ou UI.

Arquivos novos:
- `src/Dualidade.Rules/Generation/GenerationNumericDistribution.cs` — tipos imutáveis e projeção explícita.
- `src/Dualidade.Rules/Generation/NumericSampling.cs` — núcleo numérico.
- `src/Dualidade.Tests/GenerationNumericDistributionTests.cs` — 15 métodos Fact e um Theory com 3 casos (contagem planejada conferir no runner).
- Este handoff.

## Decisões técnicas e limites

- Reutilizar `GenerationRandom` V1 e `CategoricalDistribution` sem modificar seus vetores. Uniforme aberta sobre pontos médios de 2^52 células para evitar log(0) e arredondamento de 1. Valores transformados podem arredondar a endpoints; não são garantia de distribuição real de precisão infinita.
- Uniforme/triangular exigem parâmetros finitos e ordenados; intervalos degenerados retornam fixo sem consumir RNG. Triangular usa CDF inversa por segmento e suporta moda em ambos extremos. Interpolação evita overflow de spans de sinais opostos.
- Normal truncada: desvio positivo, intervalo estrito; amostragem por rejeição com três propostas (Box–Muller central; uniforme com envelope em intervalo estreito; exponencial na cauda, com reflexão negativa). Não recortar amostras por clamp. `Math.Clamp` aparece unicamente para localizar a moda do envelope, não para corrigir a amostra. 128 tentativas por chamada, erro explícito se esgotar. Coordenadas normalizadas colapsadas ou caudas sem resolução suficiente são rejeitadas. Limites são de engenharia/números representáveis, não de lore.
- Lognormal recebe média e desvio de ln(X), NÃO a média aritmética de X. Limites opcionais positivos, em unidades de X, convertidos para ln(X); `null` significa sem limite explícito. Truncamento antes da exponenciação. Overflow, underflow a zero ou resultado fora do limite físico por arredondamento geram diagnóstico, sem reroll silencioso. Não assumir média de 10.000 nem calibrar presets nesta entrega.
- Misturas selecionam componente por ID ordinal/peso binary64 exato, reutilizando 01a, e amostram o componente na mesma stream. Até 16 níveis de árvore, inclusive folhas; sem recursão ilimitada. Não compartilhe instância mutável de RNG entre threads. Componentes imutáveis são compartilháveis. Catálogos futuros devem limitar tamanho de inputs não confiáveis.
- Projeção inteira: arredondamento explícito via `MidpointRounding`, conversão checked e domínio inclusivo informado pelo chamador; nenhuma regra implícita para Energy, nível ou atributos. Distribuições de inteiros discretos exatas e condicionamento pertencem aos contratos de campos posteriores; arredondar uniforme contínua não equivale a uniforme discreta.
- Aritmética transcendente `Math.Log`, `Exp`, `Cos`, `Sqrt` e FMA dependem da implementação numérica de runtime/plataforma. Mesma seed, entradas e ambiente versionado são reproduzíveis; igualdade bit a bit entre runtimes/arquiteturas ainda não homologada. Registrar ambiente e vetores antes de prometer reprodução entre máquinas. Não aumentar versão do RNG já existente por esta extensão aditiva; futuras mudanças semânticas nas distribuições precisam de versão/pin próprio antes da persistência de receitas.

## Evidências e retomada

`evidence/numeric_reference.py` e `python-reference.log`: referência independente Python, dez fixtures, 327.680 amostras, todos os limites estatísticos previstos satisfeitos. Não são execução de C# e não substituem o runner. Verificação do ZIP/manifesto e aplicabilidade do patch realizadas separadamente. SDK .NET e PowerShell indisponíveis no ambiente do Leo; não houve build, execução xUnit nem formatador.

Próxima ação: aceitar 01a após revisão Dot/Gustavo; conferir HEAD/status e hashes; aplicar somente os quatro arquivos novos usando o script externo ou patch revisado; executar build, filtro focado de três classes (01a + 01b), format e diff check. Registrar resultados reais e hashes; se falhar, enviar logs e não avançar. G09-01c permanece bloqueado. Não executar suíte integrada por obrigação neste microlote, somente nos marcos definidos.

## Revisão local — conferência da base

`main` no HEAD completo e formato sha256 esperados, índice vazio e nenhuma operação Git pendente. Os 15 caminhos do overlay 01a e as 11 entradas de cada manifesto do ZIP foram verificados por bytes. O GO autoriza revisão/teste isolados. Revisão técnica positiva de Leo informada no pedido; aceite formal/QA Dot de 01a pendentes de confirmação. Árvore ativa intocada. O diretório `.tools/f09b-dev` contém uma cópia de HEAD e o overlay 01a, ambos de referência. `git apply --check` passou para a cópia isolada. O script do pacote foi revisado e está reservado para integração com aceite comprovado.

Próxima ação: salvar checkpoint da conferência, copiar somente os três C# manifestados para a cópia isolada e executar restore offline com o cache local e build com o SDK 10.0.405. Código recebido ainda sem compilação local.

## Primeira compilação isolada

Os três C# originais foram copiados do payload manifestado para `.tools/f09b-dev` e conferidos por hash. Nenhum script do pacote executado ou arquivo integrado na árvore ativa. Restore por cache local em modo serial, exit 0 (primeira tentativa sem flags seriais, exit 1 sem diagnóstico). `dotnet build Dualidade.sln --no-restore --disable-build-servers -m:1 -nr:false -p:UseSharedCompilation=false`, SDK local 10.0.405, exit 0, 0 avisos, 0 erros. Próxima ação: testes 01a/01b separadamente e regressões para qualquer defeito confirmado.

## Revisão numérica e regressão em andamento

Build e filtros originais: 22 casos de 01a e 18 de 01b, zero falhas/pulos, exit 0. A referência Python e o C# exibem os mesmos resultados nas dez fixtures à precisão impressa. Encontrado caso determinístico na interpolação triangular: quando U coincide com a fração no modo, a perna descendente precisa devolver exatamente o modo. O cálculo a partir de 3 pode arredondar um ULP abaixo do modo 0.6978823085091764 e gerar erro indevido. Reproduzir primeiro com teste C# no slot 1, depois corrigir somente a interpolação de mesmo sinal para trabalhar a partir do extremo mais próximo. Repetir build, filtros e formato.

## Resultado da revisão local do candidato corrigido

Estado: revisão e validação concluídas em `.tools/f09b-dev`. A integração na árvore ativa aguarda confirmação do aceite formal do G09-01a pelo diretor. Não houve stage, commit, push, merge, deploy, homologação, execução do instalador ou alteração dos 15 arquivos do overlay anterior. O ZIP de entrada permaneceu intacto.

### Conferência do contrato e da matemática

- Uniforme: grade aberta de 2^52 pontos médios, um word por amostra não degenerada. Interpolação evita overflow em spans com sinais opostos. Triangular: inversa da CDF nos dois segmentos, incluindo modo nos extremos. Intervalos degenerados dessas duas distribuições devolvem o valor fixo sem consumir RNG.
- Normal truncada: a Box–Muller central é aceita somente dentro do intervalo. No intervalo estreito, a proposta uniforme aceita pela densidade relativa à moda do intervalo. Na cauda, para z = a + delta, a proposta exponencial de taxa a remove o termo exp(-a·delta) da densidade alvo e a aceitação restante é exp(-delta²/2). Reflexão cobre a cauda negativa. O limite de 128 propostas gera falha explícita. A transformação final rejeita saídas fora do domínio de truncamento. A precisão perto de limites e o fechamento de intervalos em binary64 seguem os diagnósticos documentados.
- Lognormal: normal no espaço de ln(X), limites opcionais em X, exponenciação após a seleção. Resultado zero, infinito ou fora de limites físicos por arredondamento gera diagnóstico. Intervalos cujos logaritmos colapsam, caudas além da resolução implementada e parâmetros inválidos são recusados. Variação bit a bit das funções transcendentais entre runtimes e arquiteturas não homologada.
- Misturas: massas categóricas do 01a, IDs únicos e ordem canônica. A configuração copia entradas e a profundidade máxima inclui as folhas (16). Componentes compartilham o fluxo privado do chamador para preservar a reprodução. Projeção inteira: arredondamento explícito, conversão checked e limites inclusivos. Os testes de 01a confirmam os vetores existentes e seus hashes são idênticos em ambas as cópias.
- Recorte de D09-009/022/024/136/148/223 e Q09-02/12/13/20. G09-01c, calibração e validação integrada continuam pendentes.

### Defeito comprovado e alteração

No slot 1 da fixture `numeric-fixture/continuous`, com mínimo `double.Epsilon`, modo `0.6978823085091764` e máximo `3`, a inversa da triangular produz fração 1 na perna que parte de 3. `first + (second - first) * fraction` arredondava um ULP abaixo do modo e disparava `InvalidOperationException`. A regressão C# isolada falhou com exit 1 antes da correção. A interpolação de mesmo sinal agora se ancora no extremo mais próximo. Isso preserva o extremo exato para fração 1 e mantém o número de palavras consumidas. Alterados somente `NumericSampling.cs` e `GenerationNumericDistributionTests.cs` no C# original do pacote. `GenerationNumericDistribution.cs` preservado byte a byte.

### Comandos e evidências

Executar da cópia isolada com o SDK 10.0.405 do repositório. Logs detalhados em `evidence/` do checkpoint.

- `dotnet restore Dualidade.sln --source <cache-local-NuGet> --disable-parallel -p:NuGetAudit=false -m:1 -nr:false` → exit 0.
- `dotnet build Dualidade.sln --no-restore --disable-build-servers -m:1 -nr:false -p:UseSharedCompilation=false` → exit 0 antes e depois da correção, 0 avisos, 0 erros.
- `dotnet test src/Dualidade.Tests/Dualidade.Tests.csproj --no-build --no-restore --filter 'FullyQualifiedName~Dualidade.Tests.GenerationRandomTests|FullyQualifiedName~Dualidade.Tests.GenerationDistributionTests' --logger 'console;verbosity=detailed'` → 22 aprovados, exit 0.
- Mesmo comando com filtro `FullyQualifiedName~Dualidade.Tests.GenerationNumericDistributionTests` → 18 aprovados na versão original, 19 após a regressão, exit 0 em ambas. Total final de 41 aprovados, 0 falhas, 0 pulos.
- `dotnet format Dualidade.sln --verify-no-changes --no-restore --include src/Dualidade.Rules/Generation/GenerationNumericDistribution.cs src/Dualidade.Rules/Generation/NumericSampling.cs src/Dualidade.Tests/GenerationNumericDistributionTests.cs` → exit 0. `git diff --check` na árvore ativa → exit 0. Verificação equivalente de whitespace dos três arquivos novos contra `/dev/null`: nenhum diagnóstico; exit 1 de diferença por arquivo novo.
- As dez fixtures C# de 32.768 amostras cada concordam com a referência Python fornecida à precisão exibida. Exemplos: normal [-1,1] média -0,0001347120, variância 0,2918459468 e zero ocorrências nos extremos; cauda normal [8,9] média 8,1210109457 e variância 0,0139517802; mistura média 8,2513170828 e 8.185 ocorrências nas massas de extremo. Comparação dos resultados registrados, sem reexecutar a referência Python. Suíte integrada fora deste marco.

### Retomada e checkpoints

Candidato final `G09-01b-03-candidato-isolado.zip`, manifesto interno `MANIFEST.tsv` e adjacente `G09-01b-03-candidato-isolado.MANIFEST.tsv`. Checkpoint anterior compilado `G09-01b-02-build-isolado.zip`, precedido por `G09-01b-01-base-review.zip`. Cópia local em `.tools/F09-operacao/checkpoints/` e destino de exportação `C:\Users\Gustavo\Downloads\Dualidade\Checkpoints\F09\`. Cada checkpoint leva o HEAD, o overlay, os arquivos novos, o patch das alterações rastreadas e as evidências disponíveis.

Após comprovar o aceite formal de 01a, conferir HEAD, índice, overlay e a ausência dos quatro destinos novos. Extrair o candidato corrigido em pasta temporária e verificar SHA256/tamanho no manifesto. Copiar somente os três C# de G09-01b e este handoff aos caminhos listados em `files/`; os 15 caminhos de G09-00/01a já estão na árvore ativa. Usar este candidato corrigido para a instalação. O script e o patch do ZIP de entrada representam a versão anterior à correção. Repetir build, filtros, formato e conferência do diff na árvore ativa. Submeter a Leo/Dot, aguardar aceite do diretor. Nenhum GO para G09-01c.

## HF1 — autorização e reprodução

Gustavo confirmou o aceite do G09-01a para integração após revisão positiva de Leo e QA positivo de Dot. GO exclusivo para a fronteira lognormal e integração do 01b corrigido após testes isolados. HEAD, branch `main` e formato SHA-256 conferidos. Os 19 caminhos `files/` do candidato isolado inicial conferiram com o manifesto exportado. A árvore ativa ainda contém apenas o overlay 01a.

Próximo passo: acrescentar testes determinísticos com sigma 1e-18, registrar `exp(log(x))` observado no SDK 10.0.405, e executar RED antes de modificar produção. Preservar o Python e os logs originais.

### HF1 RED confirmado no .NET

O seletor inicial por `Name` descobriu zero casos. O filtro por `FullyQualifiedName` executou os seis casos esperados no SDK 10.0.405 e todos falharam com `InvalidOperationException` (exit 1). Runtime observado: exp(log(5)) = 4.999999999999999; exp(log(7)) = 6.999999999999999; exp(log(10)) = 10.000000000000002. O intervalo bilateral estreito contém limites logarítmicos distintos e a normal truncada retornou exatamente o log do máximo antes da falha na exponenciação. Evidência `evidence/HF1-01-red-runtime.log`. Próximo passo: preservar este checkpoint RED e corrigir a inversa somente quando a amostra coincide com um limite logarítmico explícito.

### HF1 correção aplicada na cópia isolada

Checkpoint RED verificado por extração. A lognormal conserva limites em X e os mesmos limites transformados usados pelo sampler. Se a amostra aceita coincide exatamente com um limite logarítmico explícito, retorna o limite original. No interior e sem limites preserva `Math.Exp` e a validação. Sem clamp, reroll ou nova chamada ao RNG. Uma faixa cujos logaritmos colapsam continua indisponível e o teste bilateral estreito cobre limites distintos próximos, inclusive consumo do RNG. Incluído teste para interior e distribuição sem limites. Próximo passo: executar build, testes e formato isolados e revisar a referência Python sem sobrescrever o original.

### HF1 GREEN isolado

Build da solução, filtro G09-01a (22), filtro G09-01b (26) e formato dos três C# passaram no SDK .NET 10.0.405. Total 48, zero falhas ou pulos; sete casos novos, seis reproduções RED e a verificação de interior/sem limites. As fixtures estatísticas mantiveram as contagens. A cópia `evidence/numeric_reference_hf1.py` atualiza a referência triangular e lognormal e foi executada no Python 3.13.13 (exit 0, 327.680 amostras estatísticas mais verificações de borda). A evidência histórica Python foi preservada por hash. O diff por hash contra o candidato anterior está limitado a `GenerationNumericDistribution.cs`, `GenerationNumericDistributionTests.cs` e este handoff.

Reprodução: uma amostra logarítmica igual a um limite explícito agora devolve o valor original configurado, inclusive se antes Exp devolvia um valor ligeiramente diferente já dentro da faixa. O stream consome a mesma quantidade de palavras. A representação restante depende dos logs, exponenciais e outras operações numéricas do runtime; igualdade bit a bit entre arquiteturas não foi homologada.

Próxima ação após verificar o checkpoint GREEN: confirmar novamente o overlay ativo, checar os quatro destinos novos, copiar os três C# validados e este handoff, e atualizar o estado operacional local. Depois repetir build, filtros e formato na árvore ativa.

### HF1 integração na árvore ativa

Gustavo confirmou aceite operacional do 01a e autorizou esta etapa. A conferência prévia confirmou HEAD, main, formato SHA-256, índice vazio, nenhuma operação Git e os 15 hashes intactos. Os três C# e este handoff foram copiados do checkpoint GREEN conferido, sem instalador ou patch antigos. Próximo passo: repetir as verificações na árvore ativa e atualizar as referências operacionais.

### HF1 resultado na árvore ativa

Build da solução com SDK 10.0.405 (0 avisos, 0 erros), 22 testes de 01a e 26 de 01b (48 ao todo, 0 falhas e 0 pulos), e formato focado nos três C#, todos exit 0. Repetidos os comandos da seção de revisão local, desta vez a partir da raiz do repo. Logs da integração em `evidence/HF1-03-active-*` e `evidence/HF1-03-integration.log`. A suíte integrada global não foi executada.

Os 12 arquivos de G09-00/01a que não são referências operacionais conservam os hashes originais. Somente `AGENTS.md`, `docs/planejamento-fase-09.md` e `docs/progress.md` receberam notas adicionais de estado. A referência Python atualizada e o original integram as evidências, sem alteração em arquivos de regras fora do candidato. HEAD permanece `9f12a43e8a805dfb5c1e74c8d81d88bb532af1d795089b2c8219b3249c0abc06`, branch `main`, formato SHA-256, índice vazio. Sem stage, commit, push, merge ou deploy. Nenhuma autorização para G09-01c.

Checkpoints HF1 em `C:\Users\Gustavo\Downloads\Dualidade\Checkpoints\F09\` e cópia em `.tools/F09-operacao/checkpoints/`:

- `G09-01b-HF1-01-red.zip` preserva a reprodução com seis falhas no C#.
- `G09-01b-HF1-02-green-isolado.zip` preserva a correção e a validação anterior à integração.
- `G09-01b-HF1-03-candidato-integrado.zip` preserva o candidato completo, com manifesto interno `MANIFEST.tsv` e cópia externa de mesmo nome-base com sufixo `.MANIFEST.tsv`.

Leo e Dot podem extrair o checkpoint integrado em pasta temporária, conferir SHA-256 e tamanho de cada entrada, comparar a base e repetir os filtros já descritos. Os arquivos já estão integrados na árvore ativa, então o procedimento de instalação isolada anterior é histórico. Após nova revisão independente, Gustavo decide o aceite e qualquer autorização posterior.
