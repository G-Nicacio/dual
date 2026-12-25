# D0: o que o combate registra hoje

25/12/2026. Inventário para a etapa D. Nenhuma estatística foi ligada e nenhuma regra foi criada. Fonte das métricas: D13 e ML-P10 do Caderno; exemplos AN01 e AN05 em [telemetria-r16.md](../telemetria-r16.md).

## Conclusão

Os eventos atuais não bastam para calcular participação. Ataque, contra-ataque, queda, condição periódica e cura comum registram o HP que mudou. Vox, regeneração, Trwanie, dreno, sol, corrosão e perigos do cenário mudam HP sem dizer quanto, e queda ou morte nunca vira evento. Somar os eventos no fim daria número errado sem nenhum aviso.

## Como foi medido

Numa cópia descartável, cada comando bem-sucedido dos motores de combate, recursos e capacidades comparou o HP antes e depois com a soma de `Effective` dos eventos novos. Rodaram os testes que não usam banco, fora os do gerador. Em 131 mudanças de HP a conta fechou; em 91 não fechou. Os números contam cenários de teste, não frequência em jogo. Testes com banco não foram medidos.

| Origem da mudança de HP | Evento diz quanto? | Autoria disponível |
|---|---|---|
| Ataque, contra-ataque, oportunidade, feixes | Sim | Atacante |
| Condição periódica | Sim | `SourceCharacter`, quando existe |
| Queda | Sim | Sem causador registrado |
| Interrupção racial | Efetivo sim, excesso não | Quem usou |
| Cura comum | Sim | Quem curou |
| Dano e cura por Vox ou manifestação | **Não há evento de combate** | Recibo na instância e origem na parcela |
| Dreno do Strahl | Só no texto da mensagem | Quem disparou |
| Regeneração automática, deliberada ou vital | Não | O próprio, pelo recibo |
| Recuperação do Carmim | Não | Alvo |
| Retorno no teste de morte | Não | Não é cura de ninguém |
| Perigo do cenário (`spatial_effect`) | Não | Cenário |
| Sol e corrosão | Não há evento | Ambiente; corrosão só guarda a instância |
| Fim de Trwanie | Não | Origem guardada em cada impacto adiado |
| Custo vital do Strahl | Só no texto | É custo, nunca dano do inimigo |
| Ajuste manual do mestre | Não há evento | Mestre; não é contribuição |

## Armadilhas confirmadas por teste

1. **`Mitigated` não é quanto foi mitigado.** É o que sobrou depois da mitigação. No exemplo AN01, com 1.000 de dano, vale 450.
2. **`Prevented` mistura tudo.** É bruto menos final: junta barreira, resistência, bloqueio, armadura e Hartowanie. A D13 manda creditar cada etapa a quem a removeu. AN01 pede 250 e 300 em separado; hoje só existe 550.
3. **`Prevented` pode ser negativo.** Contra um alvo vulnerável, 100 de dano dão −50. Vulnerabilidade é amplificação e não pode descontar a defesa de ninguém.
4. **A regeneração de último instante duplica e troca o autor.** O mesmo golpe gera dois eventos com `Damage`: um do atacante com efetivo 0 e outro com o alvo como autor e o dano inteiro.
5. **Dano em Trwanie aparece como zero.** O evento sai com efetivo e excesso 0, e o encerramento não traz valores. O recibo guarda 750 no total, 300 efetivos, 450 de excesso e os impactos de 400, 200 e 150, com o rateio marcado como pendente. AN05 já define o rateio: 160/80/60 efetivos e 240/120/90 de excesso.
6. **Reflexão perde o atacante original no evento.** O autor passa a ser quem refletiu, o que está certo para o crédito. O originador só fica na parcela.
7. **Queda e morte não têm evento.** Só dá para perceber comparando a ficha antes e depois.
8. **O histórico vivo é cortado.** Ficam 200 eventos numa luta ativa e 40 numa encerrada. Calcular no fim, a partir do estado, perde o começo.

## Desenho proposto para D1

- **Acumular na hora.** Cada fronteira que muda HP entrega um fato tipado: causa, autor, alvo, efetivo, excesso e prevenção por etapa. O placar fica no `Encounter` e é gravado na mesma transação do comando.
- **Não somar eventos.** O evento continua servindo ao histórico e à tela.
- **Desfazer vem junto.** A correção devolve o encontro salvo e conserva só eventos, revisões e semente. O placar volta com o encontro. Isso precisa de teste com luta maior que a retenção.
- **Repetição não conta duas vezes.** Comando repetido devolve o recibo antes de chegar ao motor.
- **Adiado não é contado.** Trwanie e regeneração de último instante só entram quando o HP é liquidado, com o autor original.
- **Ausente não é zero.** Dano sem autor conhecido fica em "sem autoria". Encontro iniciado antes do placar fica marcado como incompleto.

### Critério de aceite

Para todo comando, em toda a suíte: **HP antes − HP depois = dano efetivo + custo vital − cura efetiva**, com ajustes do mestre e retorno no teste de morte em linhas próprias. Comando que não fechar reprova o teste. Além disso: luta acima da retenção, desfazer, repetir, reabrir no PostgreSQL, AN01, AN05, reflexão e sigilo do jogador.

## O que já está decidido e o que falta

| Ponto | Situação |
|---|---|
| Efetivo separado de excesso, cura real, prevenção por etapa, reflexão, Trwanie uma vez, assistência sem mínimo | Decidido (D13) |
| Inimigo comum que morre a 0 conta queda e morte | Decidido, mas a ficha não diz quem é comum, e o motor dá teste de morte a todos. D1 registra queda e morte como aconteceram e não classifica ninguém |
| Janela de tempo da assistência, empate no maior contribuinte e frações | **Sem fonte (P17).** D1 guarda as contribuições e não declara vencedor |
| Pesos, teto e regra contra farm | **Sem fonte.** Bloqueia E e o pagamento, não D1 |
