# Morte a 0 HP, sangramento e cura comum

26/12/2026. Fonte: segundo parecer CCO/CEO, 26/12/2026, seção 4. Aguarda auditoria da Dot.

## Quem morre a 0 HP

| Categoria | A 0 HP |
| --- | --- |
| Jogador, boss, NPC importante, vontade extraordinária concedida pelo mestre | Cai e testa sobrevivência |
| Miniboss, NPC ou inimigo comum | Morre |

- O mestre escolhe a categoria na ficha, em **Ao chegar a 0 HP**, com motivo. A exceção individual vence a categoria nos dois sentidos e fica gravada na ficha.
- Sem classificação, quem é controlado por um jogador sobrevive e os demais são NPCs comuns. Nenhum valor de VON concede nada.
- A tela do mestre mostra o resultado que vale hoje. O jogador não vê a classificação.
- A morte entra no mesmo golpe que derrubou, com a mesma autoria, uma vez só, sem teste e sem rolagem. Dano registrado pelo mestre, sol, corrosão e efeitos seguem a mesma regra.
- **Exceções que respondem antes:** Imortalidade que impede a morte; regeneração vital, que ainda tem a janela no fim do turno (recusada, a pessoa morre sem testar); quebra da Máscara ou da Auréola no mesmo golpe.
- **Encontro que já estava em andamento termina com a regra antiga.** Os novos já começam com esta.

Mudar a categoria depois não ressuscita ninguém. Quem já estava caído e perde a sobrevivência morre no fim do próprio turno.

## Sangramento

Fere uma vez, no fim do turno normal da vítima, antes da regeneração automática. Turno extra não fere nem gasta duração, mesmo que a condição peça. Se o sangramento derruba, a regeneração automática não acontece, mas a janela vital sim.

Antes, sangramento e regeneração no mesmo fim de turno paravam o combate à espera do mestre. Agora têm ordem. Outros danos periódicos no mesmo instante continuam com o mestre, e os efeitos de rodada global não mudaram.

## Cura comum

Sem parcela escolhida, começa pela mais antiga e segue. O que ela não pode curar fica como está. No mesmo instante, vale a ordem em que os danos foram registrados. Exemplo do parecer: feridas de 400, 200 e 300, cura de 500, sobram 0, 100 e 300.

**Correção após auditoria da Dot (dot-0050):** a cura comum aceitava uma lista de parcelas que furava essa ordem. Agora a lista só passa se der o mesmo resultado da ordem; do contrário, `healing_oldest_first_required`, sem gravar nada. Vale na API e na tela, que não oferece mais o campo para cura comum.

Regeneração, drenagem de Strahl e a recuperação de Carmim mantêm a própria escolha. Quem marca isso é o motor (`OwnAllocation`); um pedido de fora não consegue marcar.

Testes: `SurvivalRulesTests`.
