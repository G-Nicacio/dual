# D09-159: templates iniciais

26/12/2026. **Aprovados pelo Gustavo no parecer CCO/CEO nº 03, seção 2.** Implementados em cópia isolada; aguardam auditoria da Dot. A proposta anterior, sem implementação, está no histórico do Git deste arquivo.

**Versão 2, 27/12/2026:** cada template leva também o papel do arquétipo, que liga a especialização racial e a escolha pela função ([encerramento](encerramento-15-decisoes.md)). Sem isso, nada mudou nos valores.

Na biblioteca de templates do gerador, "Templates iniciais (15)": um por arquétipo aprovado, iguais em toda campanha e só para leitura.

| Vem do template | Vem do formulário, sem mudança |
| --- | --- |
| Preferências aprovadas do arquétipo: atributos, perícias, maestrias e força da especialização | Nível, fixo ou sorteado |
| Variabilidade geral de 25% e perícias em 100% | Potencial, fixo ou sorteado |
| Escolha inteligente em 60%, coerência 50%, esforço rápido, focos iguais, sem âncora | Estoque, fixo, por faixa ou triangular |
| | Origem, especialização extrema autorizada, mínimos, máximos, exclusões e competência secundária |

- **Usar** preenche o formulário; nada é gerado nem gravado. O resultado é igual ao de aplicar o arquétipo à mão com os mesmos valores.
- **Duplicar** grava um template comum da campanha, editável e versionado. Um template da campanha precisa estar completo, então a cópia guarda também o que está no formulário naquele momento. A tela diz isso.
- **Os números são ponto de partida experimental**, não balanceamento definitivo: variabilidade 25%, perícias 100%, qualidade 60%, coerência 50%, esforço rápido e focos iguais (observação do CCO, 26/12/2026). O mestre pode mudar todos.
- Peso e prioridade são preferências, e são trocados. O que ele limitou continua. Perícia excluída continua excluída, e a tela avisa.
- Não há talento, equipamento, exceção racial nem ataque obrigatório em nenhum deles.
- Mistura de arquétipos continua no bloco próprio.

## O que um template inicial pode trocar

Separação pedida pelo CCO em 26/12/2026:

| Configuração | O template troca? | Onde ela vive |
| --- | --- | --- |
| Peso de atributo, perícia ou maestria; prioridades | Sim | Formulário da receita |
| Focos, atributo e maestria com que o ataque é medido | Sim, e a tela diz quais saíram | Formulário. Só medem: não concedem nem exigem nada |
| Mínimo, máximo, exclusão e competência secundária | Não | Formulário |
| Maestria, perícia ou atributo travado num candidato | Não | Prévia do candidato |
| Talento obrigatório e equipamento indicado | Não | Preparação das fichas |

A receita ainda não tem "maestria obrigatória": hoje só se trava maestria num candidato já gerado. Quando existir, entra na coluna do "não".

- Os iniciais têm versão, hoje 1. Eles vivem no código da tela; fichas, rascunhos e cópias guardam os próprios valores, então mudar um inicial no futuro não altera nada que já existe.

## Testes

- `scripts/starterTemplates.test.mjs`: os 15, a igualdade com o arquétipo à mão, os campos preservados e a recusa.
- `StarterTemplateTests`, no servidor, lê o mesmo arquivo que o teste acima confere (`starter-templates.json`): orçamento legal, campos do mestre obedecidos e cópia editada sem mudar a versão anterior nem a campanha.
- `generation-real.spec.ts`, "quinze templates iniciais": os 15 usados pela tela real, com nível, Potencial, faixa de estoque, mínimo e exclusão digitados, e a cópia.
