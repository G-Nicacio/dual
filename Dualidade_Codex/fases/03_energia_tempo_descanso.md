# Fase 03 — Energy, tempo, descanso e saúde

**Dependências:** 02.


## Escopo
Implementar estoque, reserva protegida/acessível, saldo, Controle Energético, Limite Energético (antiga Vazão), reforço passivo, sobrecusto, relógio e descanso. Reutilizar funções no combate. Não implementar pressão energética como subsistema.

## Recursos e tempo
- Estoque verdadeiro fixo salvo exceção do mestre; 5% protegido; reserva acessível e limite derivados de atributos-base, nível e Manipulação. Saldo persistente. Mudança de teto nunca preenche automaticamente saldo; reduções limitam saldo ao novo teto. Não criar energia acessível pela parcela protegida. Reforço ativo removido; passivo alocado nos 4 físicos dentro do teto indicado no contrato.
- `EnergyPolicy` por categoria e override: custo de referência, controle, sobretaxa, manutenção, limite, pagamento vital, origem (própria/ambiente), elegibilidade Eco. Validador convencional usa saldo e limite; simultâneos compartilham limite, sequenciais não o esgotam. Strahl e Relíquias podem ter exceções. Custo variável resolvido antes de validar. Sem cobrar/rolar em prévia.
- Relógio campanha em segundos; rodada global=10s, turno próprio não equivale a rodada. Duração por segundos, turno do alvo, rodada ou evento conforme definição. Processar fronteiras cronológicas, parar em decisões perigosas/reativas, nunca cobrar manutenção depois da expiração. Sem usar relógio real para recitação.
- Cura: HP atual persistido, tipos e origem de parcelas de dano, restrições de recuperação e saldo recuperável; overkill não é ferimento curável extra. Cura efetiva, tratamento e regeneração anatômica separados. Estado moribundo não sai por elevação de teto; Trwanie congela HP completamente (fase 08).

## Descanso
`RestEvent`: início/fim, tipo, participantes, atividades por intervalo, condições, alimentação, acomodação, modificador manual, interrupção e autorização individual, revisão e resultados. Curto 1h/longo 8h como base de teste; vigília não equivale automaticamente a repouso; mestre decide elegibilidade dos usos quando descanso interrompido (pendência). Não misturar horas simultâneas de sono e meditação. Avançar o relógio uma vez para o grupo, calcular por personagem, preservar fração de recuperação até unidade inteira e descartar excesso no teto. Recuperação 0/2/5/8/12,5% da reserva máxima/h conforme atividade. Sem cura automática de HP; não curar lesão ou amputação por dormir. Longo reinicia contador de imposições, não lesão; curto restaura Ascensão/usos correspondentes.

## Interface
Painel mestre com lista de participantes, configurações padrão copiáveis e override individual: tipo de descanso, horas totais/sono/meditação/repouso/vigília, condição do local, alimentação, modificador e validação. Prévia de Energy efetiva, usos restaurados e efeitos pendentes. Confirmar uma única vez; popup **DESCANSO CONCLUÍDO!** com resultados individuais autorizados, antes/depois, sem denunciar raça ou capacidades ocultas. Histórico e reabertura da notificação não reaplicam recuperação.

## Aceite
8h sono=100% de reserva vazia; 4h meditação=32%; 2h cotidiano+2h repouso=14%; 60×1min e 1h iguais sem mudança de atividade; dois jogadores com sono/condições diferentes, relógio avança uma vez; duplicate não cura. Testar redução do HP máximo a zero, retorno do teto sem ressurreição, saldo inacessível, limite simultâneo e exceção do Strahl. Testar duração e manutenção no meio de avanço longo.

## Reconciliação retroativa autorizada — 15/12/2026

Fontes e critérios atualizados em normas §9 e matriz RC; não constitui GO da08. Preservar dados legados ambíguos e exigir resolução explícita; detalhes operacionais/execuções no relatório consolidado.
Sobrecarga individual por identidade persistente de manifestação (C22872–22898): usosA não incrementamB; rodada global sem uso daquela manifestação dissipa1; não usar turno extra como rodada. Revisão, tela e reconexão não reiniciam contador. Manutenção não gera acúmulo, mas pode sofrer o existente conforme política. Identidade e contadores legados não reconstruíveis exigem decisão explícita, sem rateio arbitrário. Testar RC-B01–B06 e RC-X01, simultâneos, prévia, Eco e correção segura. Sem reforço ativo.

R16/D08 retroativo: controle permanente0especial,1=.5,2=.8,3=.95,4=1; legado intermediário preservado até decisão explícita. Primeiro Eco+1único; golpe100,Estado95,100legítimo preservado; Dosk futuro+1 temporário e Estado+Dosk100. Sobrecarga por manifestação preservada; nenhum executor racial antecipado.
