# L00.1 — Inventário documental e diagnóstico dos gates

16/12/2026. Base original `0dc141e29fdfb0e4f073f2c2ef899b79222638e6b3a28a4aa67436e812bc7333`. O diretor autorizou iniciar L00 após reproduzir 232 testes .NET/PostgreSQL + 38 Chromium, exit 0, no Windows com bancos UTF-8 isolados. L00.1 é uma entrega intermediária, não o aceite do lote inteiro. L01 e posteriores continuam sem autorização. Sem push/deploy.

## Plano e fontes

1. Inventariar fontes recuperadas sem importar dados de campanha (esta entrega).
2. Revisar gates e contratos de validação tipada, preservando os caminhos existentes (L00.2, ainda não implementado).
3. Testes de regressão e checkpoint do lote antes de L01.

Fontes: `Dualidade_Codex/04_CATALOGO_E_IMPORTACAO.md` §§2, 3, 8–10; `01_REGRAS_NORMATIVAS.md` §§9–10; `02_DECISOES_PENDENTES.md` P01–P04/P22; fase08; `docs/planejamento-fase-08.md` L00; R16/D01. O histórico C é evidência documental, não regra que revoga o pacote atual.

## Oito gates, conforme catálogo §9

| Gate | Evidência atual desta entrega | Próximo fornecedor |
|---|---|---|
| Fonte recuperada | ID, nome, linha C e hash do arquivo; no Vox também linha do índice | Revisão da fonte e versões por definição |
| Regra autoral confirmada | Não avaliada individualmente | Matriz autoral e decisão explícita |
| Baseline experimental aprovada | Não avaliada individualmente; D01 adiado | Mestre, por revisão/seleção futura |
| Parâmetros completos | Não avaliados mecanicamente | Validador tipado e requisitos de cada capacidade |
| Executor implementado/testado | Não avaliado | Motor e evidências por revisão/operação |
| Elegibilidade/conhecimento | Não avaliados | Estado autoritativo da ficha e projeção por espectador |
| Uso automático habilitado | Não autorizado nesta entrega | Gates anteriores e autorização individual |
| Geração futura habilitada | Não autorizada nesta entrega | Fase09 e allowlist aprovada |

Validade estrutural é uma verificação transversal, não substitui regra autoral nem aprovação de baseline. O JSON documental usa `not_evaluated` em vez de presumir rejeição ou aprovação. Nenhum campo desse relatório autoriza uso real.

## Diagnóstico estático da base

| Local (linhas da base) | Fundação existente | Lacuna localizada |
|---|---|---|
| `src/Dualidade.Domain/Sheets.cs:20–25`; `Rules/SheetCatalog.cs:13–35` | Maestrias convencionais, talentos com fonte/revisão, validação de IDs, dependências/ciclos e dependências públicas | Pré-requisitos são apenas IDs; classe/capacidade aprendida/estado exigem representação distinta. Efeitos tipados existentes limitam-se a Manual e AttributeBudgetPotential. |
| `src/Dualidade.Rules/SheetRules.cs:221–229`; `Application/Campaigns.cs:353–361` | Aquisição valida publicação/verificação, nível, pré-requisitos e duplicação; importação preserva revisão adquirida | Verified/Public não são aprovação de baseline ou prova de executor. Não alterar aquisições existentes nesta entrega. |
| `src/Dualidade.Application/Campaigns.cs:330–338` | Importação de maestrias valida IDs/fontes e preserva definições adquiridas | Não confundir grupo de maestria com executor de capacidade nem criar grupo para Artes Demoníacas. |
| `src/Dualidade.Domain/Assets.cs:56–85`; `Rules/AssetCatalogRules.cs:29–113` | Definição separada de instância, validação de tipos, revisão, herança, ciclo, referência de pai e visibilidade; importação imutável por ID/revisão | Campos de ação, gatilho, requisitos e vários custos ainda são texto/contratos parciais; validação estrutural não prova completude. IDs de políticas dependem de contexto; não validar como se fossem referências do mesmo catálogo. |
| `src/Dualidade.Rules/AssetEngine.cs:223–265`; `Rules/ManifestationEffects.cs:7–50` | Registro manual verificado pelo mestre, pin de revisão, vínculo/acesso/custo e aplicação de consequências existentes | Não é executor sobrenatural. Efeitos de texto não podem virar scripts. Não confundir `ManualOnly` com execução automática ou remover a arbitragem atual. |
| `src/Dualidade.Domain/Resources.cs:21–26` | Política energética versionada, contexto de sobrecarga e visibilidade | Vínculo de custos e composição precisa ser verificado por operação/contexto, não inferido pelo texto do catálogo. |
| `src/Dualidade.Tests/SheetTests.cs:87–102`, `AssetTests.cs:~100–150` | Regressões de referência/ciclo, revisão e efeito manual | Preservar testes; acrescentar cobertura de gates antes de conectar automação. |

Os caminhos abreviados na tabela são relativos a `src/Dualidade.*`. A inspeção foi estática: não certifica ausência de bugs nem avalia estados de campanhas locais.

## Inventário reproduzível (apenas fonte)

`scripts/catalog-inventory.mjs` usa Node padrão, sem dependência nova, banco, rede, API ou importação. Lê a edição exata do histórico C (âncoras C47509/C51012) e o índice normativo do Vox. Recusa IDs duplicados, referências de talento ausentes, ciclos, campos textuais obrigatórios vazios, grau inválido, nome de Vox divergente e conjunto de IDs/contagens inesperado. Requisitos não-ID são preservados literalmente, não convertidos em permissões. As seis seções de Vox recebem verificação mínima de estrutura e texto; não é validação dos parâmetros mecânicos.

Execução real no ambiente do Leo (Node v22.16.0):

- `node --test scripts/catalog-inventory.test.mjs`: 10 testes, 10 passaram, 0 falhas/pulos, exit 0.
- `node scripts/catalog-inventory.mjs <histórico C> Dualidade_Codex/04_CATALOGO_E_IMPORTACAO.md`: exit 0, 195 talentos, 107 Vox (6 seções + 101 linhas de tabela), 15 talentos com requisitos não-ID, nenhum ID faltante/duplicado/ciclo detectado, nenhum uso/geração autorizado.
- SHA-256 história: `c0fc24eee0be70ecde9b68f14e2769c387b2254c6c5d76abc39ddf10e2c1a60a`; índice: `5371bd5fafce15dcf103f89509f917049a843b2dee2fc3d335b9e1119db4a39a`.

O script é específico dessa edição recuperada e não é importador genérico de Markdown. A primeira execução identificou falso duplicado porque a tabela de custos era lida como índice; corrigido delimitando a seção, com regressão dedicada. Não houve alteração no motor, schema, catálogo de campanha ou dados históricos. Não há SDK .NET/PostgreSQL no ambiente do Leo; a baseline do Windows é anterior a este patch e não é uma reexecução pós-patch.

Para repetir, na raiz do repositório:

```powershell
node --test scripts/catalog-inventory.test.mjs
# Opcional, se a edição original do histórico estiver disponível:
New-Item -ItemType Directory -Force .tools/leo-logs | Out-Null
node scripts/catalog-inventory.mjs "CAMINHO_DO_HISTORICO_C.txt" Dualidade_Codex/04_CATALOGO_E_IMPORTACAO.md > .tools/leo-logs/l00-inventario-privado.json
```

O relatório de saída é reservado: manter em `.tools/` (ignorado), não versionar, publicar ou enviar ao frontend. O histórico bruto também não entra no Git. Ausência desse arquivo no Windows não impede executar os testes sintéticos do script. Não há dependência da aplicação em relação a este utilitário.

## Checkpoint

L00.1 cobre os dois conjuntos recuperados prioritários, não todos os equipamentos, propriedades, manifestações raciais, técnicas e exceções. Não foram avaliadas as fichas individuais, os encantamentos anexos, as 20 respostas como dados executáveis, nem a completude dos parâmetros. L00.2 deve expandir o inventário por definição e projetar a validação backend de gates sem introduzir um segundo catálogo ou um atalho de autorização. Revisar requisitos não-ID, preservação de revisões antigas e visibilidade antes de qualquer alteração de contrato. D01 segue adiado. Parar para conferência desta entrega; nenhum executor L01 nem habilitação real.
