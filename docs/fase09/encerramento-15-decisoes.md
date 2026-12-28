# Encerramento da F09: as 15 decisões

27/12/2026. Fonte: diretriz final CEO/CCO de 27/12/2026. Implementado sobre o commit `60e6c9e4`, em pacote separado, sem migração. **Aguarda a auditoria da Dot, a bateria no Windows, a conferência visual e o aceite do Gustavo.** Os pesos citados são iniciais, de responsabilidade técnica, e mudam sem mexer em regra.

Receita, rascunho, selo e seed anteriores continuam reproduzindo o mesmo resultado: tudo o que é novo depende do **papel do NPC**, campo opcional da receita, ou de a campanha ter o catálogo completo importado.

## Cinco coisas que não são a mesma

| Conceito | Pergunta | Onde é conferido |
|---|---|---|
| Cadastro | O item está na campanha, com fonte, versão e publicação? | `SheetCatalog` |
| Autorização de uso | O mestre liberou o efeito automático deste conteúdo exato? | `TalentExecutorRules` |
| Elegibilidade e aquisição | Esta ficha cumpre nível, requisitos e orçamento? | `TalentRequirementRules`, `SheetRules` |
| Disponibilidade na geração | O gerador pode escolher este item para este candidato? | `CatalogTalentPolicies` |
| Execução | O motor aplica o efeito ou o mestre arbitra? | executores do combate e da ficha |

Passar em um não faz passar em outro. A falta de executor não impede aquisição nem geração; a falta de autorização de uso impede a geração de talento que tem executor.

## Talentos e níveis: D09-001, 073, 081 e 231

- **Catálogo inteiro.** O gerador escolhe entre todos os talentos publicados da campanha que o candidato pode ter. A lista fechada dos 24 iniciais só vale para a campanha que ainda não importou o catálogo.
- **Raciais.** Aquisição ligada à capacidade racial aprendida ou intrínseca. O mestre registra o aprendizado na ficha; o gerador registra o que o papel ensinou. Nenhum pré-requisito foi criado nem restaurado.
- **Níveis 7 a 10.** Disponíveis para Avatar e Primeiro Eco Sobrenaturais, únicos cujo teto natural passa de 6. Marcial segue até 4, ou 6 com Relíquia; puros, Imortal e Profano até 6. Orçamentos integrais do motor. Ressurgimento e Ápice continuam bloqueados.
- **Escolha inteligente.** Avalia todos os elegíveis por pacote, isto é, o talento com os pré-requisitos que ainda faltam pagar, e troca até nada melhorar. O que o motor mede vale a medida; o que depende da cena recebe avaliação pelo papel, pela arma e pela ficha, e **nunca zero por falta de número**. Efeito que a ficha não tem como disparar vale zero e, em 100%, não entra se houver pacote legal melhor. Obrigatório e excluído pelo mestre mandam sempre.
- **É busca, não prova de ótimo.** A tela diz isso e mostra quantos foram avaliados e por que cada um entrou.
- A escolha inteligente trabalha junto de Relíquia, Profano, Avatar e Primeiro Eco planejados. Só a Imortalidade planejada continua recusada, porque tem mínimos próprios de atributo.

## Raças: D09-099, 100 e 114

- **Especialização pelo papel.** Oito papéis, e cada um dos 15 arquétipos aponta para um. O papel dá afinidade às capacidades da natureza do candidato, conforme P10, §10.3. Tabela em `RacialSpecialization`.
- **Sem orçamento novo.** Postos raciais saem dos pontos de maestria de sempre, no máximo 40% deles pelo papel, e sobra sempre ao menos um para o foco convencional. Aprender capacidade não custa ponto de talento. Ninguém recebe tudo.
- **Capacidade central é conferida pelo pagamento do motor**, com HP e Energy cheios, para uma ativação (`RacialPaymentCheck`). São três respostas. *Possível*, com o custo, e quando a Energy não basta para o Strahl, com o HP que sai e o aviso de que o disparo pode custar a vida. *Impossível*, por falta de Energy ou por custo acima da vazão. *Ainda não verificável*, quando o preço vem da política aprovada na campanha ou depende da cena.
  - O motor fixa o preço de Strahl (5.000, ignora a vazão), Trwanie (3.000 na ativação) e Hartowanie (200). Instinto e Voo não custam. As outras saem como não verificáveis: nenhum custo foi inventado.
  - A conferência informa e não troca a especialização. Nas fichas de nível 4 dos testes, Trwanie sai como impossível, e a ficha diz isso.
- **Ascensão.** Conflito pesa por 3 rodadas, Coexistência por 6, Aceitação por 10 e Assimilação não tem limite. Desconhecimento fica com o mestre. O estágio reduz quanto o híbrido investe no que só usa na forma. Nada é ativado, e não há tática de bot, que é da F10.

## Vox e maestrias: D09-062 e 101

- **Função do Vox.** Dano, área, controle, proteção, cura, mobilidade, investigação e utilidade narrativa, lidas dos campos do catálogo e, quando faltam, do texto da mecânica. A escolha usa função, papel, perícias pedidas, INT, pagamento e repertório, e prefere variar antes de repetir.
- **Expert e Mestre.** A busca pesa os benefícios das famílias convencionais que já agem no combate. Acerto e crítico usam a conta do motor; reação, recarga e manobra entram como aproximação declarada. Só ordena a escolha dos postos.

## Receita e rebalanceamento: D09-167 e 171

- **Posto exato.** A partir de uma ficha, cada maestria convencional, Vox ou racial pode ficar como está, ser fixada, ter faixa, virar preferência ou ser sorteada. Mestre fixado gera Mestre. O que não cabe é recusado com o motivo; nenhum posto desce em silêncio.
- **Rebalancear talentos e postos.** O mestre escolhe o que manter e o que tirar. Tirar um talento mostra antes o pacote de dependentes que sai junto. Só volta o que tem prova de compra: concessão, aprendizado natural, treino e XP ficam. **Registro antigo que não permite separar comprado de concedido é protegido.**
- **Postos raciais e de Vox comprados também mudam de lugar**, nas duas direções. Só recebe ponto a capacidade que o NPC conhece, e devolver o posto não apaga o aprendizado. Família própria da campanha fica onde está, porque não tem utilidade medida.
- Aplicar passa pela edição administrativa: prévia, confirmação atômica e idempotente. HP, Energy, cargas, usos e recargas não são restaurados.

## Limites e medição: D09-147, 157 e 227

Limites oficiais, na tela e no servidor: **20** candidatos por prévia, amostra de **400**, ou de **100** com escolha inteligente. Não há geração de 10.000 fichas.

`ProductMeasurementTests` mede pelo caminho do produto: tempo, memória alocada ao longo da operação, **pico simultâneo**, candidatos, configuração e determinismo. A bateria do Windows roda a medida e guarda o relatório. Os números de Linux e a medida oficial do Windows estão na [matriz](06-matriz-decisoes.md#medição-dos-limites).

## Inventário

`CatalogInventoryTests` passa item por item: importa, compra pelo comando da ficha, gera uma ficha legal com o item e registra quem executa. O catálogo da mesa é privado: o teste o lê de uma pasta fora do repositório e devolve aqui só contagens. Sem a pasta, usa um catálogo sintético e continua conferindo as mesmas regras.

Com o catálogo real, em 27/12/2026:

| | Cadastrados | Aquisição | Geração | Execução |
|---|---|---|---|---|
| Talentos | 195 | 195 | 195 | 195 com executor no motor; 19 deles dependem de a situação ser informada na cena |
| Vox | 107 | 107, com a INT do grau | 107, em ficha inicial legal | 10 com conjuração e números automáticos; 97 com conjuração automática e efeito arbitrado pelo mestre |

"Geração" quer dizer que existe ficha legal em que o gerador entrega o item quando o mestre o pede. Não quer dizer que ele saia com frequência: em 17 fichas sem nenhum pedido apareceram 97 talentos diferentes, e na escolha por função, 28 Vox. Graus altos exigem INT que só ficha dedicada alcança. Balanceamento em mesa não foi medido.

## Releitura depois da bateria

A bateria de 27/12 no commit `71ab53f9` passou em tudo menos em um teste de navegador, que esperava aptidão racial numa ficha sem origem racial registrada. A regra está certa e o teste foi corrigido. A releitura de matriz, diretriz e código achou quatro lacunas, fechadas aqui:

- **Rebalancear atributos e perícias** só alcançava NPC humano marcial sem equipamento, Vox ou Relíquia. Agora alcança as outras origens; ver [os limites](mega3-rebalanceamento-164-171.md#quais-npcs-desde-27122026).
- **Voo** entrou na especialização do combatente móvel.
- **Capacidade racial no combate.** O NPC sabia a capacidade, mas revisão, preços e perfil eram digitados à mão. Na ficha, "Preparar para o combate" registra a revisão e as políticas de Energy do que ele já conhece, com os custos de [l09-inventario.md](../l09-inventario.md), e o rascunho do encontro sai com elas. Não ensina, não ativa forma, não gasta Energy e não muda preço existente. **Klatka** continua com o mestre: altura, forma e espessura não têm valor definido.
- **Âncora por conjunto, capacidade e técnica**; ver [os limites](mega3-travas-e-arma-162-031-032-064.md).

Sem suporte, com aviso na tela: nível sorteado ou especialização extrema junto de Relíquia, Profano, Avatar, Primeiro Eco ou Imortalidade.

## Continua fora

Fase 10, Fase 11, bot, laboratório de balanceamento, Ressurgimento, repaginação do site, países e corporações. PK-E031 e PK-E045 seguem bloqueados. Rituais seguem manuais. As 24 decisões adiadas continuam adiadas.
