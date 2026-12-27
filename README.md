# Dualidade

Mesa web para mestrar o RPG autoral Dualidade. O servidor calcula, rola e guarda tudo; a tela mostra só o que cada pessoa pode saber. O mundo e as regras são de Gustavo Nicácio, e os textos reservados do cânone ficam fora deste repositório.

## O que já funciona

- **Fichas:** atributos, perícias, maestrias, talentos, Energy, saúde, anatomia e descanso, com prévia antes de cada mudança e histórico.
- **Combate:** iniciativa, ataque com janela de reação, manobras, técnicas, Vox, capacidades raciais, munição especial, granadas e supressão. O sistema resolve sozinho os talentos que o mestre autorizar.
- **Arena:** mapa em metros nos três eixos, rota, salto, cobertura, visão e objetos destrutíveis.
- **Testes:** perícia, resistência mental e oposição, abertos ou secretos, com as repetições que os talentos dão.
- **Rituais:** grimório da campanha, preparo, Energy investida em etapas e registro do resultado. O efeito é sempre narrado pelo mestre.
- **Cibernética:** sistemas operacionais, implantes, Quickhacks, defeitos e mentes digitais.
- **Economia:** países, corporações, fábricas, rotas, mercados com estoque, inflação, dívida e reparo.
- **Gerador de NPCs:** fichas completas a partir de uma receita, com chances visíveis, travas, modelos, Índice de Poder por área, cibernética, aptidões de aprendizado e compra do equipamento no estoque da campanha.
- **Mesa compartilhada:** jogadores conectados ao mesmo tempo, pausa, correção de lances e reconexão sem perder a janela aberta.

Continuam com o mestre: o efeito dos rituais, técnicas narrativas, armadilhas, demolição, poções e os Quickhacks sem efeito numérico.

## Estado

As fases 00 a 08 estão encerradas. A fase 09, do gerador, da economia, da cibernética e da automação dos talentos, está em encerramento: faltam a decisão sobre 15 itens abertos, a conferência visual e o aceite do autor. A [matriz das 233 decisões](docs/fase09/06-matriz-decisoes.md) diz o que está pronto, adiado e aberto. Depois vêm a revisão visual e a fase 10. O Ressurgimento Instintivo continua bloqueado de propósito.

## Rodar

Precisa de .NET 10, Node 24 e PostgreSQL em UTF-8. Copie `.env.example` para `.env`, ajuste a conexão e rode no PowerShell:

```powershell
./scripts/dev.ps1 migrate   # cria ou atualiza o banco
./scripts/dev.ps1 api       # servidor em http://127.0.0.1:5080
./scripts/dev.ps1 web       # site em http://127.0.0.1:5173
./scripts/dev.ps1 backup    # cópia do banco
```

## Testar

```powershell
dotnet test Dualidade.sln
node --test scripts/catalog-inventory.test.mjs scripts/l11-documentary-extraction.test.mjs scripts/local-postgres-databases.test.mjs
cd src/Dualidade.Web
npm run lint; npm run build
node --test scripts/*.test.mjs
npx playwright test
```

Os testes que usam banco pedem um PostgreSQL só para isso. Nunca aponte para o banco da campanha.

## Organização

| Pasta | Conteúdo |
| --- | --- |
| `src/Dualidade.Domain` | Os registros do jogo, sem regra |
| `src/Dualidade.Rules` | As regras: contas, combate, arena, cibernética, economia e gerador |
| `src/Dualidade.Application` | Comandos, permissões e o que cada pessoa enxerga |
| `src/Dualidade.Infrastructure` e `src/Dualidade.Api` | PostgreSQL, login e tempo real |
| `src/Dualidade.Web` | O site em React |
| `src/Dualidade.Tests` | Testes de regra, de aplicação e de banco |

## Ler mais

- [Guia da mesa](docs/table-guide.md), [do combate](docs/combat-guide.md) e [da arena](docs/arena-guide.md)
- [Formato dos catálogos](docs/catalog-format.md), [cibernética](docs/cibernetica/regras.md) e [economia](docs/economia/01-etapa-1-e-plano.md)
- [Índice da fase 09](docs/fase09/README.md) e [decisões de arquitetura](docs/decisions)
- [Histórico das fases anteriores](docs/historico-do-readme.md)
