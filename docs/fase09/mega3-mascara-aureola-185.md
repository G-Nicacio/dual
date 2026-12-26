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

A tabela 2.5 do parecer está em `ResurgenceImpactTests`.

Detalhes de leitura, para conferência:

- **"Finalizaria" inclui cair a 0 HP.** Se valesse só para a morte definitiva, quem fosse morrer voltaria com 1 HP e quem só fosse cair ficaria pior, com 0. Quem já estava caído antes do golpe só é salvo se o golpe completasse a morte.
- **O dano corporal comum continua limitado ao HP disponível.** O adiado por Trwanie não tem esse teto. Nada mudou no overkill.
- **Dano refletido conta como recebido.** O que a própria pessoa causa a si não conta.
- Sem o HP de referência registrado, o desgaste é recusado em vez de usar o máximo atual.

## O que ainda falta decidir ou ligar

1. **Auréola que quebra com dívida de Trwanie pendente.** O parecer pede para não inventar o destino da dívida. Hoje o golpe é recusado inteiro com `resurgence_break_under_trwanie_requires_decision`, sem gravar nada. Falta o autor dizer se a dívida é paga na hora, acompanha a forma normal ou some.
2. **Trwanie durante o Ressurgimento divino** é recusado hoje pelo comando de combate, e a mesma trava vale para Strahl na forma demoníaca. O parecer pressupõe Trwanie nessa forma. A liberação depende do ápice e do controle pela IA, que são da ativação.
3. **Declarar um golpe contra a Máscara ou a Auréola** ainda não existe como ação de combate. A resolução aceita a parte direcionada, e o mestre tem o comando de dano à integridade.
4. **Retorno à forma normal**: a reconciliação de HP e Energy do ápice para a ficha original existe em prévia (`ResurgencePeakReturn`) e será ligada junto com a ativação.
