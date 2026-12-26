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

| Condição | O que vai para a ficha |
|---|---|
| Cicatriz antiga | Descrição |
| Dedo perdido | Descrição |
| Olho cego | Descrição |
| Perna comprometida | Descrição |

- **As quatro são só descrição.** O motor guarda lesão com região e condição, mas não tem penalidade anatômica nem sensorial ligada a ela. A ficha avisa isso, e nenhuma penalidade foi criada.
- **Lado, dedo e lugar ficam para o mestre.** O sorteio não os inventa, nem inventa batalha. A fonte registrada diz que foi sorteio autorizado, sem acontecimento.
- **Imortal convencional não recebe a marca**, seja qual for a raça: ele regenera por aquisição. A lesão que o mestre digitar continua valendo.
- **Regeneração racial.** Quem tem natureza demoníaca, a que o motor exige para regenerar, ou identidade desconhecida, não recebe a marca. O evento aparece como não registrado. Inclui o híbrido demoníaco em forma humana: é a leitura mais cuidadosa, para conferência.
- **As lesões digitadas pelo mestre ficam** como estão, na frente. Repetida, ou acima do máximo de dez, a sorteada não entra.
- HP, Energy, talentos e bônus não mudam.

## Em aberto

**Frequência entre as quatro condições.** O parecer diz que ela não foi fixada. A tela mostra quatro pesos, iguais e editáveis, e o servidor recusa pedido sem algum deles. Os pesos iguais são ponto de partida técnico, não decisão do autor.

## Probabilidade

A tela mostra a chance pedida, em quantos NPCs saiu, em quantos foi cumprida e a chance de sair ao menos uma vez no lote. A 0,2%, um lote de 20 tem 3,92%; a 0,5%, 9,54%. Não são cotas. A chance efetiva não é calculada antes: depende da carga, das mãos e da origem de cada NPC.
