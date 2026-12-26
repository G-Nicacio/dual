# ADR 0007 — Duelo headless e resoluções persistidas

15/12/2026. Fase 05 autorizada após o aceite da 04. Escopo exclusivo desta fase; sem fase 06, push ou deploy.

## Decisão

O motor puro `CombatEngine` recebe snapshot, comando, versão e sequência de dados. Não acessa banco, sessão, UI, rede ou relógio real. `Encounter` fixa `combat-1`, perfis aprovados, versões das armas, rank aplicável, anatomia e políticas de mitigação. Os modelos de arma vêm do catálogo verificado; parâmetros manuais exigem fonte explícita do mestre. Não foi reconstruído catálogo canônico.

`CombatDice` usa seed privada criada criptograficamente na aplicação e cursor persistido. SHA-256 com rejeição evita viés de módulo; seed/estado/comando iguais reproduzem os eventos. O mestre pode fornecer faces naturais tipadas, em ordem; dados de tamanho errado, ausentes ou excedentes recusam toda a resolução. Jogadores não podem enviar faces nem resultados derivados. Falhas descartam o estado de trabalho e o cursor.

Comandos de combate usam o pipeline existente da campanha: autorização antes de consultar recibos, revisão, transação PostgreSQL, snapshot/evento/recibo/outbox juntos. O teste transacional injeta falha no outbox e envia dez cópias concorrentes de planejamento e de resposta: uma resolução, um débito e uma revisão. `006_combat.sql` acrescenta apenas o campo opcional; não fabrica encontros nas campanhas antigas.

## Planejamento e reação

`combat-preview` valida sem mutar ou rolar e apresenta os custos conhecidos. Confirmar ataque persiste `PendingResolution` antes da rolagem, mesmo quando a CA passiva seria suficiente para errar. A resposta revalida alvo, equipamento, alcance, condição, ação, pagamento e defesa. O custo é pago na resolução, uma única vez. Aparo exige Postura e definição de contra-ataque; o contra-ataque não abre outra reação. Respostas e dados físicos sobrevivem ao transporte pelo pipeline idempotente, sem timeout ficcional baseado no relógio real.

Turnos principal/bônus/movimento são separados da reação por rodada. Turnos extras têm fila e não acrescentam dez segundos; condições declaram sua unidade e participação em extras. P09 não ganhou uma duração universal de Postura: o mestre declara `stanceNormalTurns` e `stanceTickOnExtraTurn`. No fim da rodada, o relógio avança uma vez, processando as fronteiras da fase 03. Uma decisão perigosa persiste a pausa e o destino temporal; `ContinueRound` retoma somente o restante, sem repetir fim de turno ou ticks anteriores.

Movimento gasto e concessões de Dash ficam registrados separadamente. O restante deriva do máximo vigente menos o que já foi gasto: aplicar/remover Lentidão, mudar carga ou reforço durante o turno não conserva um orçamento desatualizado, nem devolve a distância já percorrida. Particionar comandos de movimento não contorna a restrição. Levantar também fecha a janela passiva antes da primeira ação.

## Dano e equipamento

Parcelas do mesmo impacto passam por crítico/Eco, tipos, imunidade/resistência/vulnerabilidade, bloqueio único, mitigações percentuais e anulação condicional antes do arredondamento. A margem de bloqueio não é repetida por tipo. A anulação soma somente as parcelas elegíveis do impacto; o limite é estrito. Eventos registram bruto, mitigação, prevenido, efetivo e excesso. Condições independentes do dano não desaparecem por uma anulação.

As políticas genéricas aceitam redução, filtro por tipo/dano direto e limiar absoluto ou fração do HP máximo. **Nenhum efeito Hartowanie foi cadastrado ou hardcodificado.** Dano periódico tem `Direct=false`; Trwanie/Corrosão e suas manifestações permanecem na fase 08.

Combate consulta `EffectiveIntegrity` da fase 04, incluindo escrita temporária e destruição persistente. Pilhas de equipamento continuam recusadas. Desarmar larga a cópia; cópia no chão não pesa na carga nem permite atacar, e arma na mochila precisa de interação. Consumo usa unidades; munição é debitada uma vez. Carga conhecida reduz/bloqueia movimento pelos limites existentes. Peso incompleto não é inventado: o perfil exige `approvedLoadMultiplier` explícito para permitir movimento com carga não calculável.

Correção após QA: `ShieldAvailable` é a verificação comum da CA, capacidade de meio bloqueio de Mestre e desgaste por bloqueio. A habilidade do perfil exige escudo disponível e com integridade vigente positiva. Largar/quebrar a peça remove a opção, inclusive durante uma janela pendente; a confirmação revalida antes de rolar. Bloqueio convencional sem escudo conserva sua regra e não desgasta uma peça indisponível.

## Anatomia, saúde e pendências

Lesão usa dano líquido antes do clamp de HP. Proteção anatômica faz uma tentativa, não gasta reação e redireciona lesão sem reduzir HP. Anatomia e compatibilidade vêm do mestre. Cada par manobra/alvo exige `maneuverApprovals` com fonte, evitando presumir anatomia/tamanho. Escapar pode usar FOR/Atletismo ou VEL/Acrobacia contra o agarrador; empate favorece defensor. Deslocar agarrado custa o dobro e transporta o alvo, sem oportunidade por deslocamento forçado; agarrar ocupa a mão pertinente para armas de duas mãos.

O ledger da fase 03 conserva parcelas e restrições (inclusive solar), sem dívida por overkill ou cura por leitura. Cura de combate exige seleção explícita do mestre (P06), sem reconstruir anatomia ou ressuscitar morto. **Superado para a cura comum em 26/12/2026** (parecer CCO/CEO, §4): ela segue sempre a ordem de chegada das feridas; ver `docs/fase09/parecer-26-12-sobrevivencia-cura.md`. A recuperação de Carmim que exige alocação permanece identificada para arbitragem; não se escolhe ordem de parcelas automaticamente. Recuperação por sobrevivência volta a exatamente 1 HP e marca reconciliação P06; a cura não apaga parcelas arbitrariamente. Falhas suficientes declaram morte antes de permitir novo teste.

Eco elegível substitui o crítico, converte o golpe para primordial e devolve só a diferença de controle, sem autorizar uso inválido por reembolso futuro. Primeiro Eco exige autorização narrativa do mestre; posteriores usam d4 secreto. Controle permanente mínimo de 80% após o primeiro preserva exceção maior; Carmim usa temporariamente pelo menos 95%, sem gravar esse temporário como permanente. P14 continua bloqueando concessões de XP que dependam de política ausente; encerramento só distribui o XP explicitamente confirmado, preservando HP e saldo.

## Projeção e limites

Mestre recebe o registro reservado; jogador recebe participantes visíveis, seu turno/perfil conhecido, suas janelas e eventos autorizados. Seed, cursor, d4 secreto, fontes, mitigações e participantes ocultos não vão ao navegador/exportação. Revisões por destinatário e sequências filtradas evitam denunciar eventos secretos por lacunas ou contadores globais. Revogação remove controles e prévias abertas; reconexão refaz a autorização.

Esta fase entrega duelo em posições XYZ aprovadas manualmente, por API/UI ou chamada direta ao motor. Não inclui arena, colisão, pathfinding, cobertura calculada, tokens ou automação de percepção: P18/fase 06 permanecem abertos. Equipes explícitas evitam oportunidade contra aliado; sem equipe definida, os demais participantes do duelo são oponentes. Requisitos conceituais, capacidades não modeladas e conteúdo ainda incompleto continuam sob arbitragem, sem atalhos de cânone. A preparação avançada usa editor JSON validado e versionado, em português e com confirmação; não executa scripts.
