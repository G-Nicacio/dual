# L00.3 — Regressões de integração e preparação do aceite

16/12/2026. Diretor informou L00.2b.2 sem problemas; saída detalhada e hash do commit ainda não recebidos. A base de trabalho foi reconstruída a partir dos patches e ZIP de L00.2a. Nenhum arquivo C# formatado em L00.2b.1/2 é modificado aqui. O único C# existente alterado corresponde byte a byte ao ZIP validado de L00.2a antes desta alteração.

## Correção de auditoria

A inspeção de catálogo chamava o importador que resolve herança, mas confirmava estrutura olhando também a definição original isoladamente. Uma definição filha armazenada com alcance diferente do pai, sem override explícito, poderia ser estruturalmente válida isoladamente e ainda não corresponder à revisão resolvida. Agora a inspeção recusa esse snapshot (`invalid_asset_catalog`), sem reparar nem alterar o dado. Uma filha já resolvida ou com override explícito válido continua aceita. Não altera o importador, a arbitragem legada ou a execução de manifestações.

## Rastreabilidade para L00

| Família | Fonte disponível | Estado e limite |
|---|---|---|
| Talentos | 195 IDs recuperados, C47509–48277; inventário L00.1 | Texto/ID/grafo verificados; parâmetros, aprovação e efeitos não homologados. 15 requisitos externos separados. |
| Vox | 107 descrições C51012–51564 e índice normativo | Inventário por ID e fonte, sem prova de completude; encantamentos em português e adaptações no lote próprio. |
| Maestrias | `SheetCatalog.Masteries`, catálogo de campanha, normas §2 | Inventário atual sem revisão própria; estrutura/identidade revisada desconhecidas. Não inferir maestria de Artes Demoníacas. |
| Itens, manifestações e propriedades | `AssetCatalog`, catálogo §§4–8, fases anteriores | Fonte/revisão e fingerprint de cada definição armazenada; validade estrutural via importador. Pesos/preços/munição e parâmetros faltantes não viram zero. |
| Políticas energéticas | `EnergyPolicy` nas fichas, normas §4 | Contexto e identidade da manifestação não equivalem a definição global de catálogo. Não inferir vínculo nem aprovar executor por existência de política. |
| Racial, Relíquias, técnicas e exceções | Catálogo §§5–7; fase08 e R16 | Conceitos e regras documentados; inventário de definições armazenadas não é cadastro integral de poderes. Estado/acesso, execução e exceções ficam nos respectivos lotes. |
| Auditoria 1–20 | P04, C63437–64141 e relatório de recuperação | Evidência documental; não são 20 definições importáveis nem autorização de automação. |

Oito gates continuam independentes. Fonte recuperada não equivale a aprovação; D01 segue adiado. Nenhum fornecedor definitivo de evidências, conteúdo em massa, permissão automática, executor ou allowlist de geração foi introduzido. O inventário privado de 302 entradas não foi publicado. A inspeção é reservada e não deve ser exposta em HTTP ou SignalR. A semântica dos dez requisitos que apenas nomeiam uma capacidade permanece pendente de confirmação autoral; não converter automaticamente em aprendizado, acesso ou estado racial.

## Testes e aceite

- `CatalogIntegrationTests.InventoryRequiresStoredInheritanceToMatchResolvedDefinition`: divergência de herança recusada sem mutação; revisão resolvida e override explícito aceitos.
- `CatalogIntegrationTests.DraftImportEvidenceProjectionAndAcquisitionRemainSeparateAcrossTransactions`: PostgreSQL, criação real de campanha, convite, ficha e importação pelos comandos existentes; jogador não importa; replay não incrementa revisão; rascunho persistido não aparece no stream; diagnóstico satisfeito não autoriza aquisição nem gera recibo; publicação prematura recusada; aquisição legada funciona e é idempotente; mudança de conteúdo invalida a evidência, reconnect preserva sigilo.
- `scripts/verify.ps1` executa também os dez testes Node existentes, sem depender do histórico privado. Não modifica bancos nem configurações.

No ambiente Leo, Node executado, patch e diff validados em cópia descartável. SDK .NET/PostgreSQL e dependências frontend indisponíveis: os dois novos testes C# não foram executados aqui. Rodar formatação dirigida, testes focados e `./scripts/verify.ps1 -RequireDatabase -EndToEnd` no Windows usando bancos descartáveis UTF-8. Expectativa se os 12 testes de L00.2b.2 foram realmente executados: 271 .NET (232+14+11+12+2), 38 Chromium e 10 Node, zero falhas/pulos. Aceite condicionado aos resultados reais e auditoria final, sem GO L01.
