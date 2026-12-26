# D09-048: especialização extrema

26/12/2026. Implementada em cópia isolada; aguarda auditoria da Dot. Fonte: "Parecer CCO/CEO sobre o Gerador de NPCs", 25/12/2026, seção 2.

- **Só com autorização.** A receita guarda a chance por candidato, em porcentagem. Em branco, o evento não existe e a prévia sai igual à de antes, com o mesmo formato. A tela sugere 0,5, o valor experimental aprovado, mas começa vazia.
- **O que acontece.** Um único atributo recebe de 90% a 98% dos pontos livres. O resto é dividido entre os outros cinco, pelos pesos.
- **Pontos livres** são os investidos que sobram depois dos mínimos e das travas. Naturais, com ou sem concessão do mestre, não entram nem mudam.
- **Não contradiz perfil explicitamente equilibrado.** A receita declara equilíbrio quando os seis atributos têm peso escrito e igual. É o que o arquétipo Generalista, usado sozinho, passa a escrever. Nesse caso a tela apaga a chance ao aplicar o arquétipo, e o servidor recusa a receita que traga as duas coisas. Receita sem pesos não declara perfil nenhum, então continua podendo autorizar o evento.
- **Limite e trava valem mais.** Se o evento não couber, o candidato segue comum e a ficha diz o motivo: poucos pontos, limites da receita ou valores fixados nele. Nada é afrouxado.

## Escolhas técnicas, para conferência

O parecer pediu que estas fossem declaradas:

- **O que conta como equilíbrio explícito:** a receita não guardava essa informação, só a falta de preferência. Usei os seis pesos iguais, que já existiam no formato, em vez de criar um campo.
- **Qual atributo:** sorteado pelos pesos da receita, só entre os que podem receber a parte. Peso zero nunca é favorecido. É assim que o arquétipo influencia. A variação aleatória dos pesos não entra, para o favorecido não mudar quando os atributos são regenerados.
- **Qual parte:** cada número inteiro de pontos entre 90% e 98% tem a mesma chance. Se os outros atributos não comportam a sobra, ou se o favorecido tem máximo, só valem os números que cabem.
- **Orçamento pequeno:** com menos de 10 pontos livres nenhum inteiro cai na faixa, e o evento não acontece.
- **Sequência própria, da seed da receita.** Regenerar atributos não cria nem desfaz o evento. Aumentar a chance não troca o resultado de quem já o tinha.
- **Trava no próprio favorecido:** se o valor travado está na faixa, o evento continua; se não, vale a trava.
- **Plano excepcional** (Relíquia, Profano, Avatar, Primeiro Eco, Imortal) junto do evento é recusado, porque não há fonte dizendo como os dois se somam.

## Probabilidade

- **Pedida:** a da receita. **Efetiva:** igual à pedida se o evento cabe em todo nível e Potencial possíveis; nenhuma, se não cabe em nenhum; "não calculada", se depende de qual sair.
- **Observada:** quantos tiveram o evento e em quantos ele foi cumprido neste lote. Não é cota: a 0,5%, um lote de 20 tem 9,54% de chance de trazer ao menos um.
- A efetiva é da receita, não de um candidato. Trava individual pode impedir o evento nele e não entra nessa conta; a tela diz isso.

A chance viaja com o template, o lote composto, o rascunho, a cópia, a revalidação e a confirmação. Na biblioteca faz parte de "Especialização". A escala de força dos arquétipos não mudou.
