# Fase 05 — Motor de combate, ações, dano e condições

**Dependências:** 02–04.


## Objetivo
Duelo funcional sem renderização. Toda ação passa pelo mesmo motor e gera eventos. Dados digitais ou resultado de dado físico inserido por fluxo autorizado. O servidor decide críticos, modificadores e resultados.

## Estados
`Encounter`, `Participant`, `TurnState`, `ActionPlan`, `PendingResolution`, `ReactionWindow`, `ConditionInstance`, `AnatomyRegion`, `DamageEntry`, `DeathState`, `CombatEvent`. Fixar versão de regras por encontro; recursos de ação principal/bônus/movimento por turno, reação por rodada global; ordem, iniciativa, turnos extras e gatilhos explicitamente separados. Ação impossível não rola. Contra-ataque não abre reação. Não reintroduzir Preparar universal.

## Pipeline
1. Planejar e pré-validar comando, recursos, acesso, anatomia e alvo; apresentar custos conhecidos. Confirmar antes de rolar. Revalidar após qualquer alteração de estado.
2. Janela de reação cabível antes da resolução de acerto, inclusive se ataque poderia errar CA passiva. Defesa escolhida: esquiva, bloqueio, aparo em Postura, capacidades específicas; mestre/bot/usuário respondem à janela persistida. Pagamento conforme política, não duplicar.
3. Rolagem e acerto: d20+MOD+maestria+bônus; 1 natural erra, 20 natural acerta crítico mesmo contra Esquiva/Aparo convencionais; Bloqueio pode mitigar. Empate convencional favorece ataque; Bloqueio bem sucedido se acerto<=CA de Bloqueio. Crítico adicional, margem e resistências específicas conforme catálogo.
4. Se crítico elegível ao Eco, sortear d4 secreto após validação normal, nunca para resgatar ação inválida. Primeiro Eco mestre; subsequente 4 no d4. Eco substitui crítico, altera natureza do dano e ajusta custo do ataque a Controle 100%, não duplica débito.
5. Dano-base, modificadores ofensivos, categoria do golpe; parcelas por tipo; imunidade/resistência/vulnerabilidade antes do Bloqueio; Bloqueio único sobre total bloqueável, redistribuição proporcional; mitigação adicional por armadura/efeitos; arredondamento final; proteção anatômica; HP/condições/integridade; efeitos posteriores. Registrar bruto, mitigado, efetivo e excedente por origem.
6. Ataque de oportunidade/evento espacial pode pausar ação; finalização não desfaz eventos anteriores. Reações não encadeiam sobre contra-ataque. Triggers executam em ordem determinística; impedir ciclos, sem inventar limite de reação extra.

O motor deve suportar efeitos genéricos de mitigação percentual e anulação condicional de dano baseada em limiar absoluto ou percentual do HP máximo. A anulação ocorre após as mitigações aplicáveis, antes do arredondamento final e da resolução de consequências. Preservar a identidade de cada impacto e suas parcelas de dano. Não hardcodificar Hartowanie no motor; sua definição será cadastrada na Fase 08.


## Condições e anatomia
Condições binárias/gradativas/periódicas, duração e fonte; múltiplas instâncias conforme catálogo. HP único, anatomia por região e funcionalidade. Ferimento grave >50% do HP máximo efetivo após mitigação antes de limitar pelo HP restante; direcionado >25% em teste, penalidade por região; mestre decide compatibilidade. Proteção anatômica por teste Reflexos sem gastar reação, uma tentativa por ataque compatível, não reduz HP nem concede nova Esquiva. Cura HP não reconstrói membro nem trata automaticamente condições. Dano solar e cortes de cura registrados por parcela. Sobrevivência, recuperação, morte biológica e alma distinta; não simular cosmologia.

## Manobras
Agarrar, derrubar, empurrar/puxar, desarmar, fintar, imobilizar, escapar e arremessar: dados/disputas/perícias e restrições conforme catálogo preliminar. Principal convencional: atacar, Postura, dash, desengajar, ajudar e manobra; bônus conforme capacidade; movimento divisível, levantar metade; não inventar ataque grátis. Detalhes e números em base de teste (regras normativas).

## Aceite
Executar duelo headless, com iniciativa, turnos, reações, crítico, Eco, cura, 0 HP, morte e aprendizagem de maestria; nível apenas por marcoGM. Caso Dot 20 físico+80 solar imune, margem 10→0. Resistência+vulnerabilidade→1. Contra-ataque sem nova reação; 20 natural bloqueável. Testar dano misto, overkill, recuperação restrita, restauração do teto, desarmamento, armadura e reação indisponível. Comandos inválidos não avançam RNG/recursos. Repetir seed/estado reproduz resultados e eventos relevantes.

## Reconciliação retroativa — 15/12/2026

A validação e cobrança usam acúmulos da identidade persistente da manifestação, não contador global de ficha; alternar ataques/políticas não deve transferir/resetar acúmulo. Custo/Eco/reembolso preservam a política e o contexto do uso confirmado. Manutenção não gerar acúmulo não implica isenção. Prévia sem RNG/mutação; revisão, autorização e saldo revalidados ao confirmar. Legado ambíguo requer resolução explícita, sem inventar rateio. RC-B/RC-X complementam a regressão do pipeline, escudos, dano/curas e reações já consolidados. Nenhum adaptador sobrenatural08 foi autorizado.

R16/D06: periódicos convencionais no moribundo não causam falhas de morte; duração corre sem dano acumulado. Exposição solar é exceção futura, não inferida pelo tipo genéricoSolar.
