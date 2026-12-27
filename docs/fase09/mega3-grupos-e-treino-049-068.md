# Grupos de perícias e treino anterior (D09-049 e D09-068)

Os dois ficam em "Prioridades de perícias e maestrias", são opcionais e entram nos limites da receita. Receita sem eles continua com o mesmo sorteio e o mesmo selo. Vão para rascunho, template e biblioteca.

## Grupos de perícias

- O mestre dá o nome, marca as perícias e digita um peso de 2 a 100. Até três grupos.
- O peso multiplica o de cada perícia do grupo. Prioridade vale 4, então prioritária num grupo de peso 6 fica com 24. Perícia em dois grupos multiplica os dois.
- Mínimo, máximo, exclusão e trava continuam mandando. Perícia excluída não entra em grupo: é recusa, não correção.
- O grupo não aparece na ficha, não dá bônus e não vira categoria. Não há grupo pronto, porque nenhuma fonte define quais seriam.
- "De onde vem cada valor" mostra o peso de cada grupo, e as probabilidades por perícia já contam com ele.

## Treino anterior

- Por família de maestria, o mestre digita a chance de cada posto: `0:7 2:3` é 70% sem treino e 30% com posto 2. Em branco, ninguém tem.
- O treino **não gasta ponto**. A ficha guarda o posto total e quanto foi comprado; a diferença é o treino, e a tela mostra os dois. O orçamento de maestria continua gasto inteiro em compras.
- O posto total não passa de 5.
- O sorteio usa sempre a seed da receita. Regenerar maestrias muda as compras, não o treino.
- O treino só abate a conta da própria família. Competência ocasional, travas e Vox somam o que falta comprar em cada uma, e o que sobra de treino numa família não paga outra. Corrigido em 27/12/2026 (DOT-0057).
- A transferência manual não leva treino para outra família. Trava abaixo do treino sorteado é recusada, sem apagar nenhum dos dois.
- A escolha inteligente conta o posto total e só move o que foi comprado.
- Nenhum acontecimento é inventado para explicar o treino.
- Só famílias convencionais. Vox e famílias da campanha continuam fora.
