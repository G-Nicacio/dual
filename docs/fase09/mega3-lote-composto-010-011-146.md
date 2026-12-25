# D09-010, D09-011 e D09-146: lote composto e cotas exatas

O mestre monta um lote com vários grupos. Cada grupo tem um nome, um template da biblioteca e uma quantidade, com cota exata se ele quiser.

## Sorteio e cota são coisas diferentes

| Forma | O que garante |
|---|---|
| Só a quantidade, com valor fixo na receita | Todos com aquele valor |
| Só a quantidade, com pesos na receita | A quantidade total. A contagem de cada valor varia com a seed, e a tela avisa |
| Cota exata por nível ou por Potencial | Aquela contagem de cada valor, ou a parte aparece como faltando |

A cota **substitui** o nível ou o Potencial do template, inclusive com valores que ele não previa. É escolha explícita do mestre, a tela mostra o que foi substituído, e o template não muda. O resto da receita continua como estava. Percentual não é aceito, porque nem todo percentual vira contagem inteira. Cota de nível e de Potencial no mesmo grupo também não: alguém teria de decidir qual nível fica com qual Potencial, e isso é do mestre, com um grupo por combinação.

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
- É um recorte simples: um eixo de cota por grupo. Cota conjunta em vários eixos, com combinação automática, segue só no núcleo.
- A cota do produto não usa `CandidateBatch` nem `ExactComposition`. O núcleo resolve cotas conjuntas com incompatibilidades entre eixos; aqui há um eixo por grupo, e a contagem exata não precisa de busca.
