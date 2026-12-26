# D09-116 e D09-117: estado inicial com déficit

25/12/2026. Implementada em cópia isolada; aguarda auditoria da Dot. Fontes: D09-116, "presets configuráveis de estado inicial (descansado, cansado, ferido, etc.); números ilustrativos ainda não calibrados", e D09-117, "HP reduzido não implica lesão anatômica específica". D09-115 continua valendo: sem déficit, o NPC nasce com HP e Energy no máximo.

- Em cada candidato, o mestre pode digitar um déficit de HP, um de Energy, ou os dois, cada um com a própria fonte. Número sem fonte, ou fonte sem número, é recusado.
- O déficit fica na revisão do rascunho, junto do nome e da descrição. A prévia, o sorteio e o template não mudam. Reabrir, copiar e revalidar o preservam.
- Ele é descontado do máximo da ficha integral, que inclui talentos e pode ser maior que o da prévia parcial.
- Se zerar ou passar do HP, ou passar da reserva de Energy, a preparação é recusada. Nada é cortado para caber. HP 0 é o estado moribundo, com regras próprias, que este fluxo ainda não sabe montar. É uma limitação do fluxo, não uma proibição do autor.
- Na ficha criada, o HP entra como déficit sem origem atribuída. Não há lesão, parcela de dano, autor, sobrecarga, ação gasta, descanso, recuperação nem avanço de relógio.
- A fonte digitada fica na prévia integral, que o selo cobre, e no registro privado da confirmação.
- Um NPC com Imortalidade histórica aceita o déficit do mesmo jeito: aquisição, coração, sobrevivência e regeneração não mudam, e o registro guarda as duas informações.
- Rascunhos, seleções e recibos sem déficit ficam idênticos aos anteriores.
- O teto de 1.000.000.000, as 4 casas decimais e os 300 caracteres da fonte são operacionais.

**Limites desta fatia.** Os presets vieram depois, em [mega3-numeros-aprovados-024-116.md](mega3-numeros-aprovados-024-116.md). A lesão inicial digitada veio depois, em [mega3-lesao-inicial-117.md](mega3-lesao-inicial-117.md). Condições e contadores iniciais não chegaram à tela. Por isso D09-117 fica Parcial.

## Consulta da fonte na ficha criada (D09-117)

Na ficha do NPC, em "Energy e saúde", o mestre abre "Déficit declarado na criação do NPC" e vê o valor, a fonte e a data gravados na confirmação. É só leitura.

- **Histórico, não estado.** O texto diz que aquilo foi declarado naquele momento e não indica lesão, causa ou recuperação. O déficit de HP ainda sem origem atribuída aparece ao lado, como valor de hoje. Atribuir uma origem depois muda a ficha e não reescreve o registro.
- **Só o mestre.** `GET /api/campaigns/{campanha}/characters/{ficha}/initial-deficits` responde 403 a qualquer jogador, inclusive a quem controla a ficha e para ficha inexistente, e 404 a quem não participa. A fonte não entra na projeção da mesa nem na exportação dela.
- **Só o déficit.** Primeiro Eco, Imortalidade, outros NPCs do mesmo lote e a identificação do candidato não saem nessa resposta.
- **Eventos gravados.** O estado da campanha guarda cerca de 100 revisões de auditoria, então a consulta lê a tabela de eventos. O registro continua disponível em campanhas longas.
- **Sem registro é diferente de ilegível.** Ficha sem déficit declarado diz "Sem registro". Registro malformado, inválido ou repetido vira erro 409 e nunca é apresentado como ausência. Isso inclui entrada nula ou sem dono na lista, porque ela pode ser a da ficha consultada.
- **Correção da mesa.** A confirmação já é barreira: não se corrige para um ponto anterior a ela, e a consulta não muda essa regra. Corrigir para um ponto posterior desfaz o que veio depois na ficha e mantém o registro. O mesmo candidato não é confirmado duas vezes, e um NPC novo não herda a fonte de outro.
- **Existência corrente.** Se a ficha não estiver no estado atual da campanha, a resposta é 404, mesmo que o evento antigo continue gravado.

Limites: fichas feitas fora do gerador ou antes desta função não têm registro, e nada é deduzido delas. A fonte de atributo natural extraordinário, gravada no mesmo lugar, ainda não é mostrada. Recuperação continua fora.
