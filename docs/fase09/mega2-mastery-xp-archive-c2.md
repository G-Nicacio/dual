# F09/MEGA2 — C2: arquivo do XP antigo de maestria

Estado: implementada, aguardando auditoria da Dot. Decisão de origem: ML-P09.

## Contrato

| Campo de `MasteryProgress` | Papel | Quem altera |
|---|---|---|
| `Experience` | XP inteiro antigo, arquivado | Ninguém |
| `LearningPercent` | Progresso novo, de 0,00 a 99,99 | Concessão do mestre; compra/concessão de rank volta a 0 |
| `Rank`, `PurchasedPoints` | Como na C1 | Aprendizado pode subir `Rank`; nunca altera `PurchasedPoints` |

- Não existe migração. Ficha antiga é lida com progresso 0, e o campo só é gravado quando for maior que zero. O JSON e o hash de fichas e comandos antigos não mudam.
- `Validate` recusa progresso negativo, a partir de 100, com mais de duas casas ou diferente de zero no rank 5.
- Compra e concessão de rank reiniciam o progresso novo, conforme `01_REGRAS_NORMATIVAS.md` §1 ("Compra de rank reseta progresso, sem carry").

## Concessão manual

`GrantExperience` continua sendo a concessão manual auditada do mestre, prevista na mesma regra, agora com `LearningPercent`:

- O mestre informa o valor **já final**. Nenhum fator de INT, aptidão, talento, patamar ou maestria relacionada é aplicado.
- A soma usa `MasteryLearningPercentageAdvance.ApplyFinal` (homologada): a cada 100 pontos percentuais sobe um rank, e o excedente continua até o rank 5.
- O comando inteiro é recusado se alguma maestria marcada já estiver no rank 5 (`mastery_at_maximum`).
- XP inteiro novo é recusado com `mastery_experience_retired`. Repetir um comando antigo já confirmado continua devolvendo o recibo original.

**Ponto para a Dot conferir:** `CONTINUIDADE.md` §3 pede para não integrar concessão operacional antes de B, D, E e F. Esta entrega leu isso como concessão automática ou calculada. Sem a concessão manual, o mestre ficaria sem ferramenta de treinamento, porque o XP inteiro foi arquivado.

## Fora do escopo

Recompensa de combate, participação, Analytics, relações entre maestrias e cálculo automático dos fatores.

## Provas

- `MasteryArchiveTests`: arquivo preservado, promoção com excedente, MAX, recusas e JSON antigo idêntico.
- `SheetTransactionTests`: disputa entre dois comandos, repetição e reabertura no PostgreSQL.
- `VoxOriginalExecutionTests`: maestria de Vox 0 não aparece para o jogador depois do treino.
- `sheets.spec.ts`: prévia, confirmação, visão do jogador, permissão e MAX no Chromium.
