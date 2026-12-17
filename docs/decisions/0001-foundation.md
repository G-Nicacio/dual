# ADR 0001 — Fundação local e fatia diagnóstica

Data: 15/12/2026. Status: decisão técnica implementada; aceite da fase pelo diretor pendente.

## Contexto

Repositório tinha somente README/LICENÇA versionados e o pacote `Dualidade_Codex/` ainda não rastreado. Não havia código, testes, migrações ou configurações de aplicação a preservar. O pacote original foi mantido intacto. A fase autorizada é exclusivamente 00.

## Stack

Adotar a proposta do contrato: monólito modular ASP.NET Core/C# + PostgreSQL e React/TypeScript. SDK 10.0.405 (.NET 10 LTS), Npgsql 10.0.0, PostgreSQL 18.7, React 19.3.1, Vite 8.4.3, TypeScript 5.9.3. Versões diretas fixas e lockfile npm versionado. SDK fixado em `global.json`, versões e instruções no README. Nenhum renderer de arena foi escolhido (P21 permanece).

Ambiente encontrado: runtime .NET 6/9, nenhum SDK; Node 24.21.0, npm 11.19.0, Docker CLI 29.9.2 sem engine Desktop configurado, sem psql. SDK instalado somente em `.tools`, e PostgreSQL portátil usado para validação real. Compose continua como caminho padrão reproduzível; portátil é opção local, não dependência de runtime.

O Git desta cópia usa IDs SHA-256. SourceLink do SDK rejeitou o hash; desabilitar consultas SourceLink/SCM para compilar sem adulterar histórico Git. Retomar quando a ferramenta suportar essa configuração. Não afeta lógica ou testes, mas remove links de fonte de símbolos.

Referências consultadas: [suporte .NET](https://dotnet.microsoft.com/en-us/platform/support/policy), [download .NET 10](https://dotnet.microsoft.com/en-us/download/dotnet/10.0), registros oficiais npm/NuGet e [PostgreSQL portátil](https://www.npmjs.com/package/embedded-postgres).

## Fluxo mínimo

Sala fictícia com rolagem diagnóstica, sem custo, turno, Energy, combate ou personagem. O cliente confirma intenção; servidor fixa ator/campanha e sorteia. O contrato puro pode ser usado em teste headless. Não criar projetos vazios de simulação/bots nem esqueletos das próximas fases.

Tipos usam IDs opacos, versão e GameTime decimal em segundos. Matemática usa decimal, empate longe de zero, floor/ceil/clamp; atributo indisponível é nullable e remove a contribuição antes do log. Zero ou negativo disponível é domínio inválido, nunca log(0). Entradas decimais não representam NaN/infinito; overflow usa semântica checked. RNG de API criptográfico; RNG seeded xorshift32-v1 apenas para ensaios determinísticos. Eventos guardam os resultados efetivamente rolados para auditoria.

## Persistência e entrega

Snapshot + eventos, sem event sourcing integral. Lock PostgreSQL por sala serializa os comandos; lookup do recibo ocorre antes de validar a revisão. Chave composta por campanha/ator/commandId, fingerprint inclui parâmetros e versão. Repetição com intenção idêntica devolve recibo original; chave reutilizada com outra intenção falha.

Snapshot, projeção local, recibo, evento e outbox são gravados numa transação. Evento tem ID, sequência da sala, causalId, ator de origem, versão, tempo de jogo e payload tipado. Trigger rejeita UPDATE/DELETE no log (append-only lógico, não proteção contra administrador de DB). Migração explícita com lock/checksum e seed idempotente exclusivamente fictício.

Projeção local é o primeiro consumidor, atualizado sincronicamente na transação. Worker reconhece outbox somente se essa projeção já cobre a sequência. Reinício/repetição não duplica aplicação; pendências permanecem até o reconhecimento. Não há broker, websocket ou entrega a espectadores ainda. Na fase de permissões, projeções e transporte precisam filtrar cada destinatário antes de trabalhar com qualquer segredo real.

## Limites deliberados

- Diagnóstico apenas Development e loopback; sem confiança em campos de identidade do corpo. Rotas não registradas em outro ambiente. POST rejeita origens de navegador estrangeiras. Não é autenticação para mesa real.
- Segurança completa de identidade/campanha/grants e projeções de segredos começa na fase 01. Não habilitar acesso remoto ao diagnóstico nem usar dados reais.
- RNG pode ser consumido numa tentativa que falha no armazenamento; como não há commit, nenhum resultado foi confirmado. Repetir após commit devolve sempre o resultado original. Invalidade de domínio/revisão não consome RNG.
- Sem undo arbitrário, outbox externa, lore, catálogos, arena, serviços pagos ou deploy. Pendências P01–P25 não foram convertidas em cânone.
- CI configurado; execução remota requer o usuário publicar as alterações. Verificação local completa registrada em `docs/progress.md`.
