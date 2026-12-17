# L00 — Auditoria de fechamento e checkpoint para L01

16/12/2026. Escopo: inventário e gates da fase 08, sem autorização de uso de conteúdo nem de execução de L01 neste registro.

## Evidências de aceite

- Baseline original reproduzida no Windows: 232 .NET/PostgreSQL, 38 Chromium, zero falhas/pulos, exit 0, bancos descartáveis UTF-8.
- L00.1: 10 testes Node passaram no ambiente Leo e no Windows; 195 talentos, 107 Vox, 15 talentos com requisitos não-ID; sem importação.
- L00.2a: diretor apresentou 14 testes focados aprovados, formatação exit 0, commit `ead1de1`.
- L00.2b.1: diretor apresentou 40 testes focados aprovados (incluindo regressões), formatação exit 0, ESLint e build frontend.
- L00.2b.2: diretor informou sucesso dos comandos; saída detalhada não recebida.
- L00.3: diretor informou sucesso geral e 38 Chromium aprovados. Totais esperados do verificador: 271 .NET/PostgreSQL, 10 Node, 38 Chromium (319 no total). Contagens .NET/Node, skips e exit da execução integrada final ainda a conferir no log local, sem atribuir automaticamente ao resultado informado.
- Revisão Leo: código e diferenças da base reconstruída inspecionados; `git diff --check` sem erros; 10 testes Node executados novamente, sem falhas/pulos. SDK .NET, PostgreSQL e runtime Playwright indisponíveis neste ambiente; não constituem execução independente C#/E2E. Formatação local final de L00.2b.1/2 e L00.3 não recebida byte a byte.

## Critérios e limites

| Critério L00 | Evidência de engenharia | Limite |
|---|---|---|
| Fonte e identidade | Inventário C47509–48277/C51012–51564, índice Vox, referências e fingerprint por revisão | Recuperação não é aprovação; sem fornecedor canônico de evidência persistida |
| Duplicidade, referências, tipos e campos obrigatórios | Validação documental, grafo de talentos, importador tipado e inspeção da herança resolvida | Maestrias sem revisão própria não recebem identidade revisada inventada |
| Oito gates independentes | `CatalogGateRules` e `CatalogEvidenceRules`; evidência obsoleta/conflitante não confirma | Gates contextuais e habilitação dependem de integração futura autorizada |
| Segredo e compatibilidade | Rascunhos tipados reservados; aquisição/publicação bloqueadas; testes de projeção, replay e legado | Nenhuma nova permissão ou efeito automático; não expor diagnóstico bruto |
| Conteúdo não homologado | D01/P01, sem importar os 195 talentos/107 Vox; famílias restantes mapeadas em `l00-integracao.md` | Não constitui cadastro completo de poderes, prova de aprendizagem ou seleção de playtest |

## Esclarecimento autoral recebido

O diretor respondeu em 16/12/2026 sobre os dez requisitos que apenas nomeiam uma capacidade: "provavelmente quer dizer q precisa ter aprendido sim". Direção de interpretação: aprendizado/desbloqueio, não mera existência no catálogo. A formulação é provisória; não autoriza reclassificação automática, não resolve aquisição durante perda temporária de acesso, retenção do talento nem aplicação de efeitos. Preservar texto e fonte; manter `UnspecifiedCapability`/`SemanticsPending` até confirmação das fronteiras. Os três requisitos que já dizem "aprendido" continuam distintos no inventário. Sem nova regra normativa ou mudança funcional neste checkpoint.

## Paralelismo de testes

Hardware relatado: Ryzen 9 9950X3D (16 núcleos/32 processadores lógicos), aproximadamente 96 GB de RAM. O gargalo observado na baseline não é demonstradamente CPU: três casos Chromium levaram aproximadamente 59, 50 e 53 segundos. `playwright.config.ts` fixa `workers: 1`; `Program.cs` limita login a 30 requisições/minuto por IP; `tests/helpers.ts` aguarda a janela real em HTTP 429. A interface de login por teclado não usa esse helper. Mais workers na mesma API podem aumentar contenção/429 em vez de acelerar.

A coleção xUnit `PostgreSQL` é serial deliberadamente (`DatabaseCollection.cs`): testes de falha alteram constraints temporárias no mesmo schema. Não habilitar paralelismo nessa coleção nem afrouxar segurança para obter testes verdes. Manter verificador oficial com um worker até benchmark isolado demonstrar ganho sem flakiness. Alternativa futura: shards com API, porta, banco descartável e artefatos separados; não introduzir agora sem testes/necessidade. O CLI Playwright permite experimento explícito `--workers=4`; não confundir experimento com aceite oficial.

## Próximo checkpoint

Conferir o resumo do log e exit do aceite integrado local, registrar commit específico dos arquivos L00.3 e deste checkpoint. Aceite técnico final e GO nominal L01 são distintos. Após GO, iniciar contrato/ciclo de manifestação genérica e proveniência, preservar autoridade, atomicidade, revisão, custos, idempotência, sigilo e rollback; não executar adaptadores raciais, Strahl letal, Vox, Hartowanie, Trwanie, Relíquias ou geração antes de respectivos lotes. Não modificar regras normativas nem iniciar L01 por esta documentação. Sem push/deploy.

## Continuidade — confirmação autoral de 16/12/2026

O diretor confirmou a interpretação integral: requisito de capacidade significa aprendizado/desbloqueio; perda temporária de acesso não impede aquisição de talento cujo aprendizado já ocorreu, não remove talento adquirido e suspende apenas o benefício que depende de uso/acesso. O diretor também determinou que uma técnica aprendível não deve bloquear talentos alheios a ela; prefere miniárvores de especialização por capacidade. A auditoria encontrou dependências cruzadas no rascunho recuperado; ver [auditoria de ramos](l00-ramos-talentos.md). Não reescrever o grafo ou publicar conteúdo sem fechar as arestas específicas. D01/P01 mantêm seleção e importação adiadas.

Diretor informou novamente que está tudo certo e pediu continuidade. L01 autorizado como lote de engenharia, sem autorização de adaptadores raciais. Os totais completos do log final de L00 ainda não foram recebidos; manter distinção entre sucesso informado e verificação independente.
