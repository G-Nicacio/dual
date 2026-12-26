# D09-185: desgaste da Máscara e da Auréola

26/12/2026. Fórmula implementada em cópia isolada; aguarda auditoria da Dot. Fontes: parecer de 25/12/2026, seção 10, e segundo parecer, 26/12/2026, seção 2.

**A ativação do Ressurgimento continua bloqueada** por `resurgence_peak_and_bot_required`. O combate já aplica o desgaste a quem tiver a forma ativa, mas nenhum caminho do jogo a ativa.

## O que existe

`ResurgenceIntegrityRules`, no motor de regras, fora do gerador:

```text
Imax = 100 × nível original
desgaste corporal   = k × Imax × (HP perdido ÷ HP máximo do ápice)
desgaste direcionado = k × m × Imax × (dano na estrutura ÷ HP máximo do ápice)
```

Padrões aprovados: k = 0,25 e m = 10.

- O dano corporal conta só até o HP que havia antes do golpe.
- Nada é arredondado por golpe. Curar HP não devolve integridade.
- A integridade não fica negativa, e a estrutura quebra uma vez só, pela transição que já existia.
- Ajuste do mestre é conferido e viaja no registro da concessão. Sem ajuste, o registro sai igual ao de antes.
- Sobra de divisão não exata conta como zero, para que quatro barras quebrem a estrutura com qualquer HP máximo. É precisão técnica e proporcional: cerca de 1 em 10²⁴ da integridade inicial, no limite das casas que o cálculo guarda, e nunca mais que um milionésimo dela. Integridade pequena, mas real, continua ativa, inclusive quando o ajuste do mestre a deixa minúscula. Os limites k até 100 e m até 1.000 também são técnicos.

Os vetores e cenários da seção 10.3 estão em `ResurgenceIntegrityTests`.

## O que o parecer de 26/12/2026 decidiu

| Pergunta | Decisão | Onde está |
| --- | --- | --- |
| Corpo e estrutura no mesmo golpe | Os dois desgastes somam. Um dano só não vira dois | `ResurgenceIntegrityRules.Damage` |
| HP máximo que muda no meio | Vale o HP máximo do ápice registrado na ativação (`HpReference`), fixo até o fim | `RacialResurgenceRules.Grant` |
| Dano indireto | Todo dano recebido, já mitigado, desgasta como corporal. Custo de HP, autoinfligido, erro e dano zero não | `CombatImpactRules.ApplyResolved`, `HealthRules.Apply` |
| Trwanie | Desgasta quando o dano é recebido, inteiro, com o HP congelado. O pagamento não cobra de novo | `ResurgenceIntegrityRules.Settle` |
| Quebra e morte no mesmo golpe | A quebra vem antes: vivo, inconsciente, 1 HP, CD 30 | `ResurgenceIntegrityRules.Settle` |

## O que o parecer nº 03 decidiu

Parecer CCO/CEO nº 03, 26/12/2026, §3, com a ambiguidade do §3.3 respondida pelo Gustavo: "1 HP só em queda, morte ou Trwanie". Vale sobre a leitura anterior deste documento nos pontos abaixo.

| Quando a estrutura quebra | HP ao voltar |
| --- | --- |
| O golpe não derruba e não há Trwanie | Conserva o HP que sobrou, limitado ao máximo da forma original |
| O golpe derrubaria a 0 HP | Exatamente 1 |
| O golpe mataria | Exatamente 1, vivo |
| Trwanie ativo, com qualquer HP congelado | Exatamente 1. O Trwanie termina |

- A dívida daquele Trwanie é **cancelada**, não paga nem transferida. Fica no registro como descartada (`TrwanieSettlement.Discarded`), e não desgasta a estrutura outra vez.
- Ferimentos anatômicos que o Trwanie tinha adiado somem com a dívida.
- O vínculo do Trwanie com o encontro é solto na mesma operação, inclusive quando a quebra vem de comando do mestre.
- O despertar continua d20 + modificador de VON, CD 30.
- Quem já estava caído a 0 HP, mas vivo, e tem a estrutura quebrada volta com 1 HP; quem já estava morto antes não volta. Leitura aceita pela Dot (dot-0054) e pelo CCO em 26/12.
- **O histórico não é reescrito.** Queda de um golpe anterior continua registrada como aconteceu, e o retorno entra como fato novo. Só quando a queda e a quebra são do **mesmo golpe** o fato dele deixa de contar como queda, porque a quebra vem antes.
- Lesões anteriores ao Trwanie continuam. Some apenas o que ele tinha adiado.

### Como recuperar o HP depois do retorno

O HP que falta sem ferida registrada fica como "sem origem": nenhuma ferida é inventada. **A pessoa não fica presa em 1 HP**, mas há um passo do mestre, igual ao que já existia para o déficit inicial (ADR 0004):

1. o mestre atribui a origem de parte ou de todo o HP que falta, em "Parcelas de dano e recuperação";
2. a cura comum passa a alcançar essa parte, em ordem de chegada.

Curar antes disso é recusado com `healing_deficit_without_origin`, que diz o que fazer, em vez do erro genérico de antes. Quando todas as feridas estão registradas, elas somam 1 a mais do que falta, por causa do 1 HP; o mestre reconcilia e a cura segue. Descanso não cura HP, por regra anterior a esta fase, e isso não mudou.

Código: `ResurgenceIntegrityRules.Settle` e `Return`, `CombatResurgenceRules.ReleaseTrwanie`. Testes: `ResurgenceImpactTests` e `SurvivalRulesTests`.

A tabela 2.5 do parecer está em `ResurgenceImpactTests`.

Detalhes de leitura, para conferência:

- **"Finalizaria" inclui cair a 0 HP.** Se valesse só para a morte definitiva, quem fosse morrer voltaria com 1 HP e quem só fosse cair ficaria pior, com 0. Vale para o golpe que derruba e para quem **já estava caído, mas vivo**: se a estrutura quebra depois, a pessoa também volta com 1 HP. (Este trecho dizia o contrário até a auditoria de 26/12, dot-0054.) Quem já estava morto não volta.
- **O dano corporal comum continua limitado ao HP disponível.** O adiado por Trwanie não tem esse teto. Nada mudou no overkill.
- **Dano refletido conta como recebido.** O que a própria pessoa causa a si não conta.
- Sem o HP de referência registrado, o desgaste é recusado em vez de usar o máximo atual.

## O que ainda falta decidir ou ligar

1. **Auréola que quebra com dívida de Trwanie pendente:** respondido no parecer nº 03, acima. A recusa `resurgence_break_under_trwanie_requires_decision` deixou de existir.
2. **Trwanie durante o Ressurgimento divino:** aceito pela regra desde o parecer nº 03. A forma continua sem poder ser ativada em jogo. Strahl na forma demoníaca segue recusado.
3. **Declarar um golpe contra a Máscara ou a Auréola** ainda não existe como ação de combate. A resolução aceita a parte direcionada, e o mestre tem o comando de dano à integridade.
4. **Retorno à forma normal**: a reconciliação de HP e Energy do ápice para a ficha original existe em prévia (`ResurgencePeakReturn`) e será ligada junto com a ativação.
