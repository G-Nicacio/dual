# L00.2b.1 — Requisitos de talento não-ID (contrato reservado)

16/12/2026. Base local do diretor `ead1de1`, L00.2a compilado, 14/14 testes focados e formatação exit 0 conforme terminal fornecido. Esta entrega não conclui L00.2b nem autoriza L01.

## Decisão de engenharia e limites

P01 e catálogo §§2, 9–10 distinguem dependências ID de requisitos não-ID. O inventário recuperou 15 nós com esses requisitos. Dois dizem Sobrenatural, três explicitam capacidade aprendida e dez apenas nomeiam a capacidade. O texto recuperado não prova que mencionar uma capacidade equivale a aprendizado, acesso vigente, maestria ou estado racial.

- `Prerequisites` permanece o grafo de IDs de talentos. `TypedPrerequisites` é um campo opcional separado, com tipo, texto original e fonte. A ausência do campo preserva a serialização antiga; não migrar snapshots.
- Tipos técnicos: `CharacterClass` (0, classe explícita), `LearnedCapability` (1, aprendizado explicitamente citado), `UnspecifiedCapability` (2, nome documental sem semântica concluída). Nomes não são IDs de executor. Não cadastrar automaticamente os 15 talentos.
- O diagnóstico interno de classe usa `SheetRules.Class`, inclusive classe histórica quando se perde acesso; legado sem evidência retorna desconhecido. Isso não é uma nova autorização para adquirir talentos.
- Capacidade aprendida e capacidade apenas nomeada retornam desconhecido até existir vínculo autoritativo e decisão de semântica. Não deduzir pelo nome de maestria, ficha ou técnica, nem por uma string de origem.
- Neste sublote, requisito tipado não vazio exige rascunho `Public=false`, `Verified=false`. É bloqueio conservador de publicação/aquisição até concluir política de acesso e gates, não regra de jogo. Validação recusa campos incompatíveis, referência vazia, enum desconhecido, duplicidade semântica e mais de 20 requisitos por definição (limite técnico).
- A mesma condição de publicação é consultada na validação do grafo, aquisição e projeção, inclusive contra snapshot inválido. Rascunho não é dependência válida para nó publicado. O mestre vê os rascunhos, mas tampouco os adquire pelo fluxo convencional. Visibilidade, conhecimento e autorização continuam distintos.
- Campo opcional serializado somente quando presente; sem migração SQL, alteração de executor, habilitação, importação de conteúdo autoral ou mudança retroativa de talento adquirido. UI apresenta a restrição e não se torna autoridade.

## Testes e checkpoint

`TalentRequirementTests` contém 11 casos esperados (6 Fact + 5 linhas de Theory), incluindo legado, round-trip, dependência ausente/ciclo, flags, payload inválido, classe histórica, ausência de prova para capacidades, aquisição e projeção. A verificação no ambiente Leo consiste em comparação do ZIP original, sincronização do ZIP validado, `git apply --check`, `git diff --check` e regressões Node. O SDK .NET/PostgreSQL não está instalado no ambiente Leo. Não declarar os novos testes C# ou UI aprovados até execução local.

Após aplicar, formatar apenas os C# alterados, verificar solução e rodar testes focados `TalentRequirementTests|CatalogGateTests|SheetTests`. Validar lint/build frontend, depois regressão integrada no fechamento de L00, com bancos UTF-8 descartáveis. Qualquer falha bloqueia aceite; preservar logs. Falta fornecedor de evidências e vínculo autoritativo dos requisitos de capacidade, além de inventário completo das outras famílias. Sem L01, catálogo em massa, bot, Analytics, push ou deploy.
