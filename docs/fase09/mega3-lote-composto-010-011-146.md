# D09-009, D09-010, D09-011, D09-144 e D09-146: lote composto, cotas exatas e origem sorteada

O mestre monta um lote com vários grupos. Cada grupo tem um nome, um template da biblioteca e uma quantidade, com cota exata se ele quiser.

## Sorteio e cota são coisas diferentes

| Forma | O que garante |
|---|---|
| Só a quantidade, com valor fixo na receita | Todos com aquele valor |
| Só a quantidade, com pesos na receita | A quantidade total. A contagem de cada valor varia com a seed, e a tela avisa |
| Cota exata por nível, por Potencial ou por origem | Aquela contagem de cada valor, ou a parte aparece como faltando |
| Origem sorteada por peso | A quantidade total. Cada candidato sorteia a própria origem com os pesos digitados |

A cota **substitui** o nível, o Potencial ou a origem do template, inclusive com valores que ele não previa. É escolha explícita do mestre, a tela mostra o que foi substituído, e o template não muda. O resto da receita continua como estava. Percentual não é aceito, porque nem todo percentual vira contagem inteira. Duas divisões no mesmo grupo também não: alguém teria de decidir qual nível fica com qual Potencial ou origem, e isso é do mestre, com um grupo por combinação.

## Origem

O mestre preenche as origens que quer, com contagem ou com peso. Campo vazio deixa a origem fora. No pedido, origem listada sem o peso é recusada, e nunca lida como zero. Peso zero mantém a origem na lista, sem chance: a tela diz "peso zero, sem chance", e não que ela é impossível. Ao menos um peso precisa passar de zero, e na cota exata zero não é aceito. **Não há peso padrão nem sugerido**, porque a frequência de cada origem no mundo é decisão do autor.

- **Origem impossível sai antes do sorteio, à vista.** Humano e híbrido a partir do nível 5 precisam de uma Relíquia escolhida, que o lote composto não oferece. As origens restantes dividem a chance na proporção dos pesos. A regra é a do contrato, em [02-contratos.md](02-contratos.md): eliminar combinação inválida, renormalizar e mostrar o efeito. O exemplo de lá, QA-01, é com classe fixa; aqui ela vale para o nível, com a mesma conferência que a prévia comum já faz. Nenhuma regra de elegibilidade mudou. A tela mostra o peso, a chance pedida, a chance que valeu e quantos saíram.
- **Nível sorteado não torna origem impossível.** No lote composto, só entram níveis que toda origem com peso alcança: até N4 com humano ou híbrido, até N6 só com demônio e deusa puros. Como nenhum par de nível e origem é inválido, sortear os dois separados dá o mesmo que sortear o conjunto. **O condicionamento conjunto de pesos não é oferecido aqui**: tirar só a origem mudaria a chance de cada nível. Um sorteio de nível inválido é recusado antes do sorteio de origem: o grupo fica vazio com o motivo, sem chance que valeu e sem sorteados, e os outros grupos seguem. O nível fixo do template não é usado nesse caso; se ele estiver acima do teto da origem, a parte leva o menor nível do sorteio no lugar.
- **Na cota exata nada é redistribuído.** A origem impossível fica com zero candidatos e o motivo.
- **Sem nenhuma origem possível, nada é sorteado.** O grupo fica vazio com o motivo. O mesmo vale quando as origens possíveis têm todas peso zero, com um motivo próprio.
- **Pedir mais candidatos só acrescenta.** A origem dos que já existiam não muda.
- **Profano, Avatar, Imortal e primeiro Eco ficam fora**, conforme D09-017: são escolha individual do mestre.
- **Demônio puro e deusa pura** seguem o caminho que já existe e pedem a Inata narrativa de cada um na confirmação.
- **Cada origem vira uma parte comum**, com o próprio rascunho. Rascunho, ficha integral e confirmação não mudaram.

## O que não muda sozinho

A seed de cada parte sai da seed do lote, do nome do grupo e do valor da cota. Reordenar, acrescentar, tirar ou falhar outro grupo não muda os candidatos dos demais. Mudar o nome do grupo muda. Dois grupos com a mesma receita são populações diferentes.

## O que falha aparece

Uma parte impossível fica com zero candidatos e o motivo. Nada entra no lugar dela, os limites não são afrouxados, e o título diz quantos saíram de quantos foram pedidos. Pedido ambíguo, como soma que não bate ou nome repetido, é recusado inteiro antes de gerar.

## Prévia, rascunho, replay e confirmação

Cada parte é um lote comum, com a própria seed. Por isso:

- a prévia de uma parte é idêntica à que a tela comum gera com a mesma receita e seed;
- cada parte é salva como um rascunho comum, revisada, revalidada e confirmada pelo caminho que já existe;
- revisar uma parte grava o rascunho antes de abrir. Não existe revisão solta, sem vínculo com a parte;
- cada parte tem um só ID de rascunho, usado por "salvar e revisar" e por "salvar todos". Repetir depois de uma queda, gerar o mesmo lote de novo ou mudar a campanha não cria outro;
- a confirmação é por parte, **não do lote inteiro**. Confirmar uma muda a campanha, então as outras pedem revalidação antes. A revalidação só passa se a reconstrução for idêntica. Se uma regra ou o catálogo mudou o resultado, ela é recusada e o rascunho fica como histórico.

Rota nova, só do mestre e só de leitura: `POST /api/campaigns/{campanha}/generation/composite-preview`.

## Limites

- Até 8 grupos e 20 candidatos no total, o mesmo teto de uma prévia comum. São limites da tela, não regras de RPG.
- Só receitas da biblioteca. Relíquia, Inata, aquisição e atributo extraordinário não têm campo aqui, então o lote composto não reserva nada exclusivo.
- O rascunho não guarda de qual lote ou template veio. O nome provisório de cada candidato leva o nome do grupo.
- O lote montado na tela não é gravado. Recarregar a página perde o lote e o vínculo com os rascunhos, que continuam na lista. Montar e salvar o mesmo lote depois disso cria outros rascunhos; a tela avisa.
- É um recorte simples: uma divisão por grupo. Cota conjunta em vários eixos, com combinação automática, segue só no núcleo.
- A cota do produto não usa `CandidateBatch` nem `ExactComposition`. O núcleo resolve cotas conjuntas com incompatibilidades entre eixos; aqui há uma divisão por grupo, e a contagem exata não precisa de busca. O sorteio de origem usa `FiniteConditioning`.
- A origem sorteada só existe no lote composto. A tela comum continua com origem escolhida, e um template guarda uma origem só.
- Classe não é sorteada nem fixada à parte: ela decorre da origem.
