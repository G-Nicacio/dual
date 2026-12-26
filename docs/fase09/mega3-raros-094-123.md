# D09-094 e D09-123: peça lendária e lesão antiga

26/12/2026. Implementadas em cópia isolada; aguardam auditoria da Dot. Fonte: "Parecer CCO/CEO sobre o Gerador de NPCs", 25/12/2026, seções 3 e 4.

As duas ficam na preparação das fichas, começam em branco e só acontecem se o mestre digitar a chance. São um sorteio por NPC, com sequência própria, tirada da seed da receita. Sem a chance, a preparação sai com os mesmos números e o mesmo formato de antes.

## Peça lendária

- **Só entre as que o mestre indicou.** O gerador não escolhe lendária do catálogo por conta própria, e Relíquia nunca entra.
- **Por NPC, não por posição.** Saindo o evento, ele recebe exatamente uma das indicadas. Não saindo, nenhuma. Indicar mais peças ou mais posições não aumenta a chance.
- **Quem não pode ter não recebe.** Mãos, carga, requisitos, pesos por raridade e o teto de preço, se digitado, continuam valendo. Se nada couber, o NPC segue com o sorteio comum e a ficha diz o motivo.
- **Não é de graça.** O gerador não debita nada, como já era com todo equipamento inicial, e mostra o preço de referência. O teto de preço é opcional e **só vale para o conjunto com a lendária**; com ele, conjunto sem preço conhecido não entra. Quando o evento não sai ou não cabe, o NPC segue com o sorteio comum, que não tem teto. A tela diz isso no próprio campo.
- Lendária posta na mochila é escolha obrigatória do mestre, não alternativa sorteada, e não muda.
- A chance é guardada junto do conjunto de equipamento reutilizável.

## Lesão antiga

Um evento de 0,5% por NPC, quando a receita autoriza, dividido por dez pesos condicionais (parecer de 26/12/2026, §3). Os pesos são editáveis e começam nestes valores.

| Condição | Peso | Chance nominal por NPC |
|---|---|---|
| Cicatriz antiga | 70 | 0,350% |
| Dedo perdido | 10 | 0,050% |
| Perna comprometida | 7 | 0,035% |
| Olho cego | 4 | 0,020% |
| Surdez de um ouvido | 3 | 0,015% |
| Mão perdida | 2 | 0,010% |
| Braço perdido | 1 | 0,005% |
| Perna perdida | 1 | 0,005% |
| Cegueira dos dois olhos | 1 | 0,005% |
| Surdez dos dois ouvidos | 1 | 0,005% |

- **Todas são só descrição.** O motor guarda lesão com região e condição, mas não tem penalidade ligada a ela. A condição "Cego" existe no combate e é o mestre que a aplica no encontro: nada a liga à ficha sozinho. A ficha avisa isso, e nenhuma penalidade foi criada.
- **Lado, dedo e lugar ficam para o mestre.** O sorteio não os inventa, nem inventa batalha. A fonte registrada diz que foi sorteio autorizado, sem acontecimento.
- **Imortal convencional não recebe a marca**, seja qual for a raça: ele regenera por aquisição. A lesão que o mestre digitar continua valendo.
- **O corpo decide, não a raça.** Não recebem a marca: demônio puro e Assimilado demoníaco, porque o motor reconstrói a anatomia de quem tem energia demoníaca acessível, e o sorteio não conhece origem que impeça isso. Origem solar, por exemplo, impediria; só o mestre pode dizer que foi essa. O híbrido demoníaco em Desconhecimento, Conflito, Coexistência ou Aceitação começa em forma humana, sem esse acesso, e pode receber. Natureza não definida não recebe, e a ficha diz que não deu para conferir.
- **As lesões digitadas pelo mestre ficam** como estão, na frente. Repetida, ou acima do máximo de dez, a sorteada não entra.
- HP, Energy, talentos e bônus não mudam.

## Probabilidade

A tela mostra a chance pedida, em quantos NPCs saiu, em quantos foi cumprida e a chance de sair ao menos uma vez no lote. A 0,2%, um lote de 20 tem 3,92%; a 0,5%, 9,54%. Não são cotas. A efetiva da lendária não é calculada antes: depende da carga e das mãos de cada NPC. Na lesão, a tela mostra a nominal de cada condição ao digitar e, depois de preparar, a chance efetiva de cada um. Ela é zero para quem não pode carregar a marca ou já tem dez lesões, e fica entre zero e a pedida quando parte das condições já está escrita na ficha. Receita antiga com só as quatro condições originais continua valendo, com os mesmos números (dot-0051). O evento que cai em quem não pode carregar a marca não é sorteado de novo nem passado a outro.
