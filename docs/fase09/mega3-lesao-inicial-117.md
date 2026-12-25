# D09-117: lesão inicial descrita pelo mestre

Em "Estado inicial", cada candidato pode receber até 10 lesões. O mestre escreve região, condição e fonte, e marca se é neurológica.

- **Só o que for escrito.** Não há sorteio, lista pronta, gravidade ou penalidade sugerida. Linha incompleta ou repetida segura o rascunho; nada é descartado em silêncio.
- **Lesão e HP são separados.** Lesão não tira HP, e déficit de HP não cria lesão. Quem quer as duas coisas digita as duas.
- **Mesmo registro da ficha.** A lesão entra no registro de lesões que o mestre já usa em "Registro/tratamento de lesão", com ID estável, e pode ser tratada por lá.
- **Neurológica** é a marca que o motor já tem: ela fica fora da regeneração comum. Nenhuma outra consequência é aplicada. A marca aparece na ficha, na comparação e no registro da criação, e duas lesões com o mesmo texto e classificação diferente aparecem como diferentes.
- **Sem classificação automática para regeneração.** Fratura, amputação e origem continuam sendo classificadas na ficha.
- A lesão fica na revisão do rascunho, aparece na ficha integral, na comparação de fichas e no JSON exportado, e entra no selo.

## Fonte na ficha criada

Na ficha do NPC, em "Energy e saúde", o mestre abre "Lesões declaradas na criação do NPC". Aparecem o que foi declarado, a fonte e a data, e a tela avisa quando a ficha de hoje diz outra coisa ou não tem mais aquela lesão. É só leitura.

`GET /api/campaigns/{campanha}/characters/{ficha}/initial-injuries` segue as regras da consulta de déficit: 403 para jogador, inclusive quem controla a ficha, 404 para quem não participa ou ficha inexistente, e 409 quando o registro existe e não pode ser lido. A fonte não entra na projeção da mesa.

Sem lesão, rascunho, pedido, selo e registro são os mesmos de antes. Não há migração.

## Limites

D09-117 fica **parcial**. D09-123, a lesão sorteada, continua só no núcleo: falta o autor dizer a frequência e quais lesões podem sair. Recuperação, condições e contadores iniciais não chegaram à tela. Os tetos de 10 lesões, 100 e 300 caracteres são da tela.

## Testes

- `GenerationInitialInjuryTests`: registro ausente e ilegível, comparação da revisão, rascunho, preparação, confirmação, HP intacto, sigilo, tratamento posterior e recusas.
- `generation-review.test.mjs` e `sheetComparison.test.mjs`: formulário, conferência e comparação.
- `generation-real.spec.ts`, "lesão inicial".
