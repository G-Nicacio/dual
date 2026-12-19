# L08-D1/E — executor e estado neurológico da Imposição

Base DEV C2 aprovada: 1038 .NET/PostgreSQL + 10 Node; build, formato, lint e bundle (308,53 kB) verdes. 51 caminhos pendentes, sem Chromium integrado. Esta entrega é candidata; não registrar aceite antes do DEV.

## Contrato aplicado

- Imposição é expressão máxima da técnica inata própria, não da Relíquia. Abertura requer definição verificada, conhecida, elegível, revisão fixada no encontro, movimento e política de Energy própria cadastrada. Não exigir turno intacto nem fala. Custos e consequências permanecem individuais, sem valores universais inventados.
- Candidato integralmente validado antes da avaliação do risco; operação inválida não consome ação, Energy, contador ou cursor. O risco usa `ImpositionAttemptRules`; 0/100% são resultados certos sem consumo aleatório; nas demais chances, d100 do RNG determinístico do encontro. Prévia exclusiva do mestre é descartável, confirmação revalida revisão, recibo e autorização. Estado neurológico e última tentativa ficam na projeção privada do mestre; JSON legado omite o campo ausente.
- Sucesso: gastar movimento e Energy; incrementar tentativa, manter principal/bônus como estavam; abrir instância com revisão e custos fixados. Cooldown só começa quando a instância termina. Encerramento explícito/arbitrado, expiração em segundos sem manutenção/efeitos e perda de acesso seguem o mesmo reconciliador. Intervalo `2^n * 10` segundos desde o fim real; contador não diminui com o tempo. Não reescrever a titularidade nem selar a Relíquia.
- Falha por lesão: não gravar a ativação provisória, não produzir efeitos dela; cobrar exatamente a política validada e incrementar contador, registrar lesão cerebral sem inventar dano de HP, iniciar cooldown no instante da tentativa. Consumir todas as ações restantes e usar `CombatTurns.EndTurn`, preservando periódicos e janelas legítimas. Se fronteira ainda exige arbitragem (por exemplo regeneração + periódico), transação é recusada integralmente em vez de pular regra.
- Bloqueio da técnica inata e Imposição durante cooldown ou lesão. Efeitos independentes previamente criados preservam a semântica existente de sobrevivência à perda de acesso. Liberação não consulta contador, cooldown ou lesão de Imposição.
- Descanso longo aprovado reinicia somente contador (inclusive via aprovação posterior de usos); curto não o altera. Tempo decorrido não cura lesão. Abertura fixa seu intervalo antes de eventual descanso. Configuração genérica de recursos não pode forjar o estado neurológico.

## Recorte executável e limites

Comando de ativação exclusivo do mestre (enum acrescentado ao fim, compatibilidade histórica). Interface de prévia e confirmação na aba Manifestações. Encerramento é o registro explícito já existente de fim da instância pelo mestre, não uma regra nova de encerramento voluntário em combate. A duração manual/sustentada sem manutenção e duração positiva em segundos sem manutenção/efeitos na raiz são suportadas. Outras durações, custos especiais, Imposições instantâneas, manutenção e efeitos temporizados complexos não são interpretados automaticamente. Efeitos de instâncias manuais continuam no executor/arbitragem existente. Não há interface de ativação direta pelo jogador. F deve implementar recuperação cerebral especializada (lesão e cooldown, sem reiniciar contador) e testar colisões de regeneração. Pacto Thalya/Cronos e efeitos complexos continuam pendentes de QA; nenhum identificador inventado.

## Validação

Seis fatos preparados: sucesso depois de outras ações, fracasso certo e independência da Liberação, sorteio determinístico e tentativa inválida, expiração, descanso/sigilo/configuração e transação PostgreSQL (prévia, rollback, confirmação concorrente e replay). Executar suíte .NET integral com PostgreSQL descartável, Node, formato, build, lint e orçamento. Chromium fica para homologação integrada. Não fazer stage/commit/push/deploy no DEV. Não marcar F ou QA como concluídos.
