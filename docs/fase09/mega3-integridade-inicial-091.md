# D09-091: integridade inicial do equipamento

Ao indicar uma peça em "Equipamento inicial", o mestre pode digitar com quanta integridade ela começa. Em branco, começa na máxima do modelo, como antes.

- **Só o que o mestre digitar.** Não há sorteio de desgaste, porcentagem sugerida, relação com raridade ou riqueza, nem preço reduzido.
- **Maior que zero e até a máxima.** Fora disso a preparação e o conjunto recusam; nada é cortado para caber. Zero é peça destruída, que o inventário trata como outro estado.
- **Vale por linha.** Todas as unidades da linha e todos os NPCs que recebem a peça começam com o mesmo valor. Cada NPC tem cópia própria, e a partir daí elas se gastam separadas.
- **Não pesa no sorteio.** No modo de propostas individuais, a peça gasta tem a mesma chance da inteira. A integridade não muda dano, defesa, peso, carga ou preço na preparação.
- **O histórico não inventa causa.** A cópia registra "Integridade inicial X de Y, digitada pelo mestre na preparação; sem evento de dano registrado". Peça na máxima não ganha essa anotação.
- **O conjunto reutilizável guarda o número.** Conjuntos antigos continuam valendo, com a máxima.
- **Valor minúsculo aparece inteiro.** Integridade 0 quer dizer peça destruída, então 0,00001 aparece como 0,00001 no conjunto, na ficha e na comparação. Só zero aparece como zero.
- A ficha integral mostra "Integridade X de Y", e a comparação de fichas mostra o valor de cada um. O valor entra no selo: trocar depois de revisar recusa a confirmação.

Sem o campo, pedido, conjunto, ficha e selo são os mesmos de antes. Não há migração.

## Limites

D09-091 fica **parcial**: a mesma peça na mesma posição não pode aparecer em duas linhas com integridades diferentes, e o valor é o mesmo para todos os candidatos da preparação. Relíquia fica fora deste caminho.

O valor inicial digitado tem no máximo 15 algarismos. É limite técnico, não regra de RPG: com mais que isso, o navegador trocaria o final do número sem avisar, então o servidor recusa. A máxima do modelo vem do catálogo e não tem esse limite; se ela tiver mais de 15 algarismos, a tela mostra a aproximação do navegador.

## Testes

- `ManualCandidateEquipmentTests.TypedIntegrityIsKeptWithinTheModelAndNeverCorrected`
- `GenerationEquipmentSetTests.TypedIntegrityReachesEveryCopyAndItsAbsenceChangesNothing`
- `equipmentSets.test.mjs` e, em `generation-real.spec.ts`, "integridade inicial digitada" e "integridade minúscula".
- `sheetComparison.test.mjs`: diferença mínima entre duas fichas.

## Cópias independentes na mochila

A mochila aceita mais de uma linha do mesmo modelo. Cada linha é uma peça própria, com a sua integridade, e vira um objeto separado na criação. Duas espadas reservas, uma inteira e outra gasta, são duas linhas.

- Mão, escudo e armadura continuam com uma peça só por posição.
- O que empilha usa a quantidade; duas linhas iguais são recusadas.
- Peça que "às vezes" vem continua única por modelo, porque o sorteio dela é pelo modelo.
