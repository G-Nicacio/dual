# D09-027: atributo natural extraordinário

25/12/2026. Implementada em cópia isolada; aguarda auditoria da Dot. Fontes: D09-027, "atributos naturais extraordinários avulsos somente por atribuição individual do mestre, nunca sorteados mesmo como outlier; construir ao redor da concessão legítima", e D09-019, "separar NaturalValue, NaturalBudgetCost e InvestedPoints; concessão avulsa pode ter custo zero se autoral".

- Na prévia rápida, cada candidato tem um campo opcional. O mestre escolhe o atributo e digita valor natural, custo no orçamento e fonte. Nada vem preenchido, nem o custo.
- O valor é inteiro e maior que 10, porque até 10 já é o natural comum. Um candidato pode ter mais de um atributo concedido, um valor para cada.
- O custo sai do orçamento de atributos de sempre, que não aumenta. O motor monta o resto em volta pela regra que já existia: outro natural pode baixar, até 1, para o custo caber. Se nem assim couber, a concessão é recusada.
- O gerador nunca sorteia um natural acima de 10. Os outros candidatos do lote ficam idênticos, e regenerar, comparar alternativas ou transferir pontos preserva a concessão.
- Um máximo pedido para o atributo não é afrouxado, nem o valor é cortado: o conflito é recusado pelo nome. Se a ficha não fechar com a concessão e os limites juntos, o erro diz isso sem culpar os limites. As consultas de limites e probabilidades respondem "não dá para dizer" quando a falha depende da concessão.
- A concessão não dá classe, cap, raça, talento, acesso, Potencial nem Estoque verdadeiro. Muda só o que o motor já deriva do atributo.
- Valor, custo e fonte ficam no rascunho, na prévia integral, que o selo cobre, e no registro privado da confirmação. A ficha guarda valor e custo, não a fonte. O template não leva a concessão; a exportação JSON leva a dos candidatos selecionados.
- Mudar uma concessão gera nova prévia local, que pode ser desfeita. O rascunho salvo não é alterado em silêncio. Reabrir e revalidar o mesmo rascunho preservam a concessão.
- **Uma atribuição cria no máximo um NPC.** Copiar ou duplicar um rascunho com concessão é recusado, antes e depois da confirmação, porque a cópia seria outro indivíduo. Regenerar, transferir ou escolher uma alternativa também grava em outro rascunho; por isso cada atribuição tem identidade própria, e a confirmação recusa a que já criou um NPC. Dar o mesmo valor a outro NPC continua possível, atribuindo de novo.
- Receitas, rascunhos, selos e recibos sem concessão ficam idênticos aos anteriores.
- Os tetos de 1.000.000 para valor e custo e de 300 caracteres para a fonte são operacionais.

**O que falta para a decisão ficar completa.** Somar a concessão a Relíquia, Profano, Avatar, Primeiro Eco ou Imortalidade no mesmo lote, ou a uma Relíquia escolhida na confirmação do mesmo NPC. Hoje isso é recusado, porque nenhuma decisão diz como as concessões se combinam. É limitação da implementação, não regra do cânone. Enquanto faltar, D09-027 continua Parcial.

**Limites desta fatia.** Vale para a criação pelo gerador rápido; não edita personagens já existentes.

## Consulta da fonte na ficha criada

Na ficha do NPC, o mestre abre "Atributo extraordinário concedido na criação do NPC" e vê atributo, valor, custo, fonte e data gravados na confirmação. Ao lado aparece o natural de hoje, tirado da própria ficha.

- **Registro, não concessão.** A consulta não calcula orçamento, não transfere e não concede de novo. A identidade da concessão não sai do servidor. Mudar o natural depois muda a ficha, não o registro.
- **Mesmas garantias da fonte do déficit** ([D09-117](mega3-estado-inicial-116-117.md)), pelo mesmo código: só o mestre lê; ficha ausente responde 404; correção não atravessa a confirmação; NPC novo não herda. A rota é `GET /api/campaigns/{campanha}/characters/{ficha}/initial-naturals`.
- **Nada ausente é preenchido.** Registro sem atributo, valor, custo ou fonte, ou fora das regras da concessão, vira erro 409. Um custo ausente não aparece como zero.
- **Seções separadas.** A consulta de déficit não mostra a concessão, e a de concessão não mostra o déficit.

O registro é conferido com as regras atuais da concessão. Se elas mudarem, essa conferência precisa ser versionada, para não invalidar registros antigos legítimos.

Ficha feita fora do gerador não tem registro, e nada é deduzido de um natural alto nela.
