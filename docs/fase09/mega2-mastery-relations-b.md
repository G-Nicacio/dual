# F09/MEGA2 — B: relações entre famílias de maestria

Estado: fonte recuperada e tabela implementada, com GO de QA local da Dot em 25/12/2026; ambiente oficial (Windows, PostgreSQL 18) pendente. Nenhum executor concede progresso com ela ainda.

## Fonte

Arquivo exportado `Retomar RPG em andamento`, 11.830 linhas, SHA-256 `504e4b5b7189a24ccf743089d5c6567fb6a87b1c3cfae4dc2aa6b12991de255e`. O export não traz ID de mensagem; os IDs abaixo vêm de citações da Dot.

| Linhas | Autor | Conteúdo |
|---|---|---|
| 4049–4070 | Assistente | "B — Transferência entre famílias", marcada como proposta. Os seis pares estão na linha 4056, só como coordenadas de um desenho; por isso a busca por nomes falhava. A linha 4064 diz: "Relações diretas, recíprocas e sem transitividade automática." |
| 4083 | Gustavo | "Ah pode ser", com a ressalva sobre katana e espada longa, que hoje são a mesma família. |
| 5900 | Gustavo | "sim mantem as familias e seus beneficios. As relacoes podem ser aquelas q voce tinha sugerido antes". É a aprovação citada como `08e10a89`. |
| 5978–5994 | Assistente | "Recuperei exatamente as conexões que havia sugerido antes e que você acabou de aprovar." A linha 5985 redesenha as mesmas seis arestas e mostra Armas de Fogo, Escudos e Artes Marciais isoladas "por enquanto". |

Coordenadas da linha 4056, com os nomes da linha 4059:

| Linha no desenho | Par |
|---|---|
| (80,25)–(240,25) | Lâminas curtas e lâminas longas |
| (80,25)–(80,105) | Lâminas curtas e haste |
| (240,25)–(80,105) | Lâminas longas e haste |
| (80,105)–(240,105) | Haste e contundentes |
| (240,105)–(240,185) | Contundentes e flexíveis |
| (80,185)–(80,245) | Arcos e bestas |

## Contrato

- `MasteryRelations.For` devolve só as relações diretas, nos dois sentidos.
- Armas de fogo, escudos e Artes Marciais não têm relação por enquanto (linhas 5985–5994): lista vazia.
- Vox e manifestações sobrenaturais não têm decisão: `null`, e a cotação continua recusando o cálculo.
- Katana e espada longa contam uma vez, porque compartilham Lâminas longas.
