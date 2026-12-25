# F09/MEGA2 — C2: arquivo do XP antigo de maestria

Estado: implementada, com GO de QA local da Dot em 25/12/2026; ambiente oficial (Windows, PostgreSQL 18) pendente. Decisão de origem: ML-P09.

## Contrato

| Campo de `MasteryProgress` | Papel | Quem altera |
|---|---|---|
| `Experience` | XP inteiro antigo, arquivado | Ninguém |
| `LearningPercent` | Progresso novo, de 0,00 a 99,99 | Ninguém até F; compra/concessão de rank volta a 0 |
| `Rank`, `PurchasedPoints` | Como na C1 | Aprendizado pode subir `Rank`; nunca altera `PurchasedPoints` |

- Não existe migração. Ficha antiga é lida com progresso 0, e o campo só é gravado quando for maior que zero. O JSON e o hash de fichas e comandos antigos não mudam.
- `Validate` recusa progresso negativo, a partir de 100, com mais de duas casas ou diferente de zero no rank 5.
- Compra e concessão de rank reiniciam o progresso novo, conforme `01_REGRAS_NORMATIVAS.md` §1 ("Compra de rank reseta progresso, sem carry").

## Concessão fechada até F

Nenhum comando alimenta o progresso novo nesta etapa, conforme a fronteira da C2 em `CONTINUIDADE.md`:

- XP inteiro novo falha com `mastery_experience_retired`.
- `GrantExperience` sem XP falha com `mastery_learning_pending`. Nenhum contrato público aceita porcentagem.
- As recusas não gravam estado, evento nem recibo. Repetir um comando antigo já confirmado continua devolvendo o recibo original.
- O mestre continua podendo conceder rank por treinamento (`GrantMastery`), sem gastar pontos.

A primeira revisão desta entrega abria uma concessão manual em porcentagem. Ela foi retirada: antecipava F e obrigava a decidir o que fazer quando só uma das maestrias marcadas está no rank 5. Essa decisão não está registrada e fica para o autor na etapa F.

## Fora do escopo

Concessão de progresso, recompensa de combate, participação, Analytics e cálculo dos fatores.

## Provas

- `MasteryArchiveTests`: arquivo preservado na compra e na concessão de rank, recusas, limites do progresso gravado e JSON antigo idêntico.
- `SheetTransactionTests`: disputa entre dois comandos, repetição, reabertura e recusas sem mutação no PostgreSQL.
- `VoxOriginalExecutionTests`: maestria de Vox 0 com arquivo e progresso não aparece para o jogador.
- `sheets.spec.ts`: aviso de arquivo, formulário ausente, concessão de rank com prévia, visão do jogador e MAX no Chromium.
