# D09-185: desgaste da Máscara e da Auréola

26/12/2026. Fórmula implementada em cópia isolada; aguarda auditoria da Dot. Fonte: "Parecer CCO/CEO sobre o Gerador de NPCs", 25/12/2026, seção 10.

**A ativação do Ressurgimento continua bloqueada** por `resurgence_peak_and_bot_required`. Nenhum golpe do combate chama esta conta ainda.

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

## Perguntas para o Gustavo e o CCO

Precisam de resposta antes de ligar a conta ao combate. Nenhuma foi decidida no código.

1. **Golpe que acerta corpo e estrutura juntos:** somam os dois desgastes, ou vale só um?
2. **HP máximo que muda no meio da luta:** vale o do começo da forma ou o do momento do golpe?
3. **Quebra e morte no mesmo golpe:** qual acontece primeiro?
4. **Dano sem alvo claro**, como sangramento, veneno e ambiente: desgasta como corporal, ou não desgasta? E o dano adiado por Trwanie desgasta quando é recebido, quando é pago ou nunca?

Também falta conferir, na integração, se o golpe direcionado atinge só a estrutura, como no simulador aprovado.
