# G09-01a — handoff de execução

## Estado inicial e autorização

- GO expresso de Gustavo na Operação G09-00 + G09-01a. Somente fundação probabilística pura tem GO funcional. G09-01b, G09-01c e demais lotes aguardam autorização.
- HEAD base: `9f12a43e8a805dfb5c1e74c8d81d88bb532af1d795089b2c8219b3249c0abc06`, `main`, formato `sha256`, alinhada a `origin/main` conforme rastreamento local. Árvore e índice inicialmente limpos. Ausência de merge, rebase, cherry-pick, revert, bisect, sequencer e index.lock.
- Conferências iniciais: `git rev-parse HEAD --show-object-format`, `git branch --show-current`, `git status --porcelain=v2 --branch`, todos exit 0. `Expand-Archive` e `Get-FileHash` no pacote de entrada verificaram sete entradas do manifesto. Os seis documentos importados em `docs/fase09/` foram conferidos por hash após a cópia.
- Arquivos modificados na integração: `AGENTS.md` e `docs/planejamento-fase-09.md`. Arquivos novos: os seis documentos G09-00 em bytes originais e este handoff.
- Último ponto funcional comprovado: baseline F08, 1.309 testes históricos. Nenhuma alteração funcional ou teste novo neste checkpoint documental.

## Microetapa 1 — inventário e contrato

`Dualidade.Rules` é o motor puro. O RNG de combate em `Randomness.cs` e seu consumidor `CommandProcessor` ficam fora do módulo. O namespace `Dualidade.Rules.Generation` não implementará `IRandomSource`. Projetos SDK incluem novos arquivos automaticamente. O runner existente é xUnit em `src/Dualidade.Tests/Dualidade.Tests.csproj`.

Planejados: `GenerationSeed.cs`, `GenerationRandom.cs` e `GenerationDistribution.cs` em `src/Dualidade.Rules/Generation/`. Testes `GenerationRandomTests.cs` e `GenerationDistributionTests.cs` em `src/Dualidade.Tests/`. Decisões D09-009/136/148/223, contratos §§0–2 e recortes Q09-02/12/13/20.

V1 usa SplitMix64 com aritmética módulo 2^64 e avanço inicial antes da primeira saída. Cada chamada a `CreateStream` reinicia um fluxo privado, para um slot lógico estável e uma categoria. Derivação SHA-256 com domínio fixo ASCII `Dualidade.Generation.Stream`, int32 de versão do algoritmo e uint64 seed de batch, seguidos por versões de regras, catálogo e template, ID de receita, uint64 de slot, ID de categoria e uint64 de revisão de reroll. Inteiros e prefixos de comprimento int32 em ordem big-endian. Textos são identificadores opacos, não brancos, UTF-8 estrito sem BOM, trim ou normalização. Sub-seed é o uint64 big-endian dos primeiros oito bytes do digest. Versões externas são pins opacos; o chamador mantém o contexto e as entradas canônicas para reprodução integral. Versão de algoritmo desconhecida falha; seed/slots/revisões admitem todo uint64.

Distribuições planejadas: resultado fixo sem consumo do RNG; categórica por ID ordinal único, pesos IEEE 754 finitos não negativos e soma positiva. Usar massas inteiras binárias exatas e amostragem por rejeição para evitar perda de categorias pequenas, viés de módulo ou overflow de soma. Fixtures sintéticas, vetores fixos, limites, ordens invertidas, fluxos paralelos independentes e frequências com seed fixa.

## Retomada

Nenhuma implementação parcial ou falha funcional conhecida. Testes focados, build e formato pendentes. Próxima ação: salvar checkpoint documental, implementar RNG/sub-seeds e executar os vetores antes das distribuições. Manter índice limpo. Checkpoints candidatos devem incluir documentos, arquivos novos, patch e evidência; seguir `04-operacao-e-retomada.md`.

### Preparação da microetapa 2

Checkpoint documental conferido por extração: `.tools/F09-operacao/checkpoints/G09-00-01-documental.zip`. `git diff --check` exit 0. Vetores independentes calculados com Node (exit 0), usando receita `receita/á`, categoria `classe` e pins `rules/v1`, `catalog/v1`, `template/v1`:

| Batch, slot e revisão | Sub-seed | Primeira saída | Segunda saída | Terceira saída |
|---|---|---|---|---|
| 0 | 11fab5f78f71f5bc | 6e3abd55f2dd9f0a | 26e954fdbff63f47 | 427c6aee052944d9 |
| uint64 máximo | 735362c6ed62b34c | 7a45dde0b0702726 | b34da8a15723292b | 90acf9aed35ea9e6 |

O dotnet global oferece SDK 11.0.101 e não resolve o pin 10.0.405. Usar `.tools/dotnet/dotnet.exe`, conforme `scripts/verify.ps1`. Próximo comando: `.tools/dotnet/dotnet.exe test src/Dualidade.Tests/Dualidade.Tests.csproj --no-restore --filter FullyQualifiedName~GenerationRandomTests`.

## Microetapa 2 — RNG e sub-seeds concluídos

Criados `GenerationSeed.cs`, `GenerationRandom.cs` e `GenerationRandomTests.cs` nos caminhos planejados. Implementação reproduz os vetores independentes. Testes verificam endereço e pins, processamento em ordem invertida e paralelo, extremos uint64, versões recusadas e identificação de entradas inválidas. Cada consumidor recria seu próprio stream; uma instância de stream tem estado mutável e deve ser usada por um consumidor de cada vez.

- `.tools/dotnet/dotnet.exe --version` → 10.0.405, exit 0.
- Primeira chamada de teste sem isolamento foi interrompida após cerca de 50 segundos sem saída (exit 1 da sessão). Causa da espera indeterminada.
- `.tools/dotnet/dotnet.exe test src/Dualidade.Tests/Dualidade.Tests.csproj --no-restore --disable-build-servers -m:1 -nr:false -p:UseSharedCompilation=false --filter FullyQualifiedName~GenerationRandomTests` → exit 0, 8 aprovados, 0 falhas, 0 pulos. Build no mesmo comando. O VSTest informou fallback no diretório de artefatos e concluiu normalmente.
- Último ponto funcional verificado: RNG/sub-seeds neste checkpoint. Arquivo previsto `.tools/F09-operacao/checkpoints/G09-01a-02-rng.zip`, com evidências em `evidence/` dentro do ZIP.
- Próxima ação após verificar o ZIP: implementar `GenerationDistribution.cs` e `GenerationDistributionTests.cs`, testar, verificar formato e gerar candidato final.

## Microetapa 3 — distribuição fixa e categórica em execução

Checkpoint RNG verificado, SHA256 `8DED44B87A7CECBC668A96E1E49EA55994363073E666ADC3EB7FFEC135631BAC`. Arquivos da etapa: `GenerationDistribution.cs` e `GenerationDistributionTests.cs`. Implementar e testar escala inteira exata em unidades de potência de dois, IDs ordinais, rejeição de duplicatas inclusive com peso zero e seleção degenerada sem consumo. O ticket uniforme usa bits baixos de palavras SplitMix64, em ordem little-endian, e rejeita valores fora do domínio, em até 128 tentativas com erro explícito se esgotadas. Testar a fronteira do prefixo, o descarte de tickets, extremos binary64 e frequências individuais/conjuntas. Nenhum teste desta microetapa foi executado até este registro.

### Resultado final do G09-01a

Microetapa 3 concluída. `FixedDistribution<T>` retorna o valor configurado. `CategoricalDistribution` tira uma cópia das entradas, rejeita IDs inválidos ou duplicados, pesos não finitos/negativos e domínio sem peso positivo. Aceita zero com sinal negativo como zero. Ordena por `StringComparer.Ordinal`, descarta categorias de peso zero e usa prefixos de massas inteiras exatas com `BigInteger`. A soma continua representável para quaisquer pesos binary64 finitos aceitos. Num domínio com um único peso positivo, o sorteio devolve essa categoria sem avançar o stream. Descartar um ticket fora da faixa em vez de aplicar módulo preserva a escolha uniforme no domínio inteiro. O limite de 128 tentativas aciona diagnóstico explícito, sem fallback.

Atende o recorte puro de D09-009 (fixa e categórica), D09-136/148 (determinismo versionado e streams separados por receita/slot/categoria/revisão), D09-223 (testes estatísticos com seeds fixas). Evidência parcial de Q09-02/12/13/20. As distribuições são genéricas, sem presets autorais. Ficam pendentes o condicionamento e a composição de QA-01, geração de fichas e homologação integrada. A derivação de 64 bits tem possibilidade teórica de colisão. Uso por stream individual; para processamento paralelo, cada endereço deve criar seu próprio stream.

### Arquivos e verificações

- Modificados: `AGENTS.md`, `docs/planejamento-fase-09.md` e `docs/progress.md`.
- Criados: `01-decisoes.md` a `06-matriz-decisoes.md` em `docs/fase09/`, este handoff, `GenerationSeed.cs`, `GenerationRandom.cs`, `GenerationDistribution.cs` em `src/Dualidade.Rules/Generation/` e `GenerationRandomTests.cs`, `GenerationDistributionTests.cs` em `src/Dualidade.Tests/`.
- `.tools/dotnet/dotnet.exe build Dualidade.sln --no-restore --disable-build-servers -m:1 -nr:false -p:UseSharedCompilation=false` → exit 0, 0 avisos e 0 erros.
- `.tools/dotnet/dotnet.exe test src/Dualidade.Tests/Dualidade.Tests.csproj --no-restore --disable-build-servers -m:1 -nr:false -p:UseSharedCompilation=false --filter 'FullyQualifiedName~Dualidade.Tests.GenerationRandomTests|FullyQualifiedName~Dualidade.Tests.GenerationDistributionTests' --logger 'console;verbosity=detailed'` → exit 0, 22 aprovados, 0 falhas, 0 pulos. Rerodado após corrigir as terminações de linha. A execução anterior com `--no-build --no-restore` e o mesmo filtro também aprovou 22.
- `dotnet format Dualidade.sln --verify-no-changes --no-restore --include <cinco arquivos C# acima>`, com SDK local → exit 0. Primeira tentativa bloqueada no acesso ao canal nomeado local do MSBuild (exit 1). Fora do sandbox, o formatter identificou a última quebra CRLF dos cinco arquivos (exit 2). A normalização para LF foi aplicada e a checagem repetida com sucesso.
- A execução inicial com filtro amplo `FullyQualifiedName~Generation` incluiu regressões de regeneração, totalizando 65 aprovados, 0 falhas, 1 teste PostgreSQL pulado por falta de banco descartável, exit 0. O filtro específico acima confirmou o recorte com zero pulos. A suite integrada, Node e Chromium permanecem pendentes para o marco de homologação.
- `git diff --check`, `git diff --cached --exit-code` e conferência dos seis hashes importados → exit 0. HEAD e branch mantidos. Alterações só na árvore local, sem stage, commit, push, merge ou deploy.

Sorteios estatísticos com seed `0x20261209`, 65.536 amostras por fixture, tolerância de um ponto percentual. Frequências de `a`: pesos 1:1 → 50,2487%; pesos 1:3 → 25,3723%; pesos 1:3 subnormais → 25,3723%; dois pesos máximos → 49,8871%. Duas categorias dominantes com um terceiro peso positivo mínimo → 50,1801% para a primeira. Frequências conjuntas de dois streams com marginais 50/50: 25,1907%, 24,7269%, 25,1007%, 24,9817%. Logs completos em `evidence/` no ZIP. A tolerância usa a desigualdade de Hoeffding para a distribuição ideal binomial, com limite por frequência abaixo de 0,000005. As seeds fixas permitem repetir as contagens.

### Último verde e retomada

Último ponto verde: candidato final dos cinco arquivos C#, com build, 22 testes focados e formato verificados. Checkpoint de retorno anterior: `G09-01a-02-rng.zip`. Candidato final: `G09-01a-03-candidato.zip`. Manifesto interno `MANIFEST.tsv` e cópia adjacente `G09-01a-03-candidato.MANIFEST.tsv`. Os dois diretórios de referência são `.tools/F09-operacao/checkpoints/` (cópia local) e `C:\Users\Gustavo\Downloads\Dualidade\Checkpoints\F09\` (destino da exportação). Os arquivos em `files/` conservam os bytes de cada alteração, inclusive os arquivos não rastreados.

Leo pode extrair o candidato em diretório temporário, conferir no manifesto SHA256/tamanho de cada entrada, comparar `HEAD.txt` e aplicar revisão aos caminhos em `files/` sobre base equivalente. A árvore local já contém o candidato; não reaplicar automaticamente. Em caso de retomada, comparar `git status --short --branch --untracked-files=all` e os hashes locais com o manifesto, preservar diferenças e repetir o comando de testes focados acima. Dot verifica os vetores, as fronteiras e as contagens. Gustavo decide o aceite após essas revisões. A retomada termina na revisão do G09-01a até novo GO.
