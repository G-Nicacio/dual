# L08-D0 — fundação de risco e intervalo de Imposição

19/12/2026. A1 passou no DEV (27 .NET focados, 10 Node, zero falhas/pulos; build e formato verdes). Checkpoint real ae5ee16, seis alterações A1 ainda locais. Este recorte independente adianta a tabela antes de voltar ao executor de Liberação.

## Decisão

O diretor confirmou que uma tentativa válida frustrada por lesão perde o turno inteiro (principal, bônus e movimento restantes), perde a Energy integral, incrementa o contador e inicia o cooldown. O índice é a tentativa desde o descanso longo, incluindo falhas por lesão. Risco 0/5/10/20/40/80/100% da sétima em diante e cooldown 2^n rodadas globais mantidos como baseline de playtest. Sucesso inicia o intervalo ao encerrar; falha inicia no instante da tentativa. Validação negada antes do compromisso não é tentativa resolvida.

Contador, intervalo e lesão são independentes. Descanso longo reinicia contador; não cura lesão. Intervalo decorrido no relógio não reinicia contador; regeneração cerebral especializada remove lesão e cooldown, sem reiniciar contador. Descrição pública de Mestre permanece intacta.

## Implementação e limites

ImpositionAttemptRules calcula a cotação a partir do contador anterior, e avalia uma face percentual fornecida (1–100, lesão quando face <= chance). A face é argumento interno do candidato puro, não comando de jogador; não define consumo de RNG em 0/100%, transporte ou projeção. O resultado determina abertura, perda integral do turno e momento de início do cooldown, mas não muta a ficha. O executor futuro deve avançar pela fronteira normal de fim de turno, sem devolver ações nem pular periódicos/sobrevivência; interações de reação e turno extra ainda devem ser arbitradas se alterarem o resultado. Não chamar este motor para Liberação. Contadores impossíveis de representar em decimal (tentativa >=96) retornam erro técnico, sem inventar teto de jogo. Conversão para segundos e overflow do relógio ainda exigem adaptação futura. Não há pagamento, ação, persistência, calendário, descanso novo, lesão efetiva, importação ou executor. Custos por técnica e demais combinações aguardam integração.

Ver [auditoria de origem e acesso](l08-auditoria-tecnicas-reliquias.md). Esta revisão R2 substitui D0 e R1 anteriores, não é patch cumulativo. Nome autoral confirmado: Imposição (comando narrativo “Impor”); Liberação (“Liberar”) não muda. Os símbolos novos usam `ImpositionAttempt*`; preservados a categoria numérica 6 e o símbolo legado `ManifestationCategory.Expansion` para não alterar o contrato existente. Nenhuma migração, nova regra de fala ou alteração dos históricos. Decisões posteriores de 19/12/2026: sucesso consome ação de movimento; tentativa pode ocorrer no próprio turno sem exigir principal/bônus intactos; início é preferência estratégica. Maelgrave tem Liberação selada, que desbloqueia Escrever; Apagar permanece convencional. Nenhuma dessas decisões exige modificar a tabela pura D0.

15 casos xUnit preparados: oito linhas da tabela, seis fronteiras da rolagem e um teste de entradas inválidas/overflow. DEV confirmou 42 .NET focados (27 anteriores + 15 D0), 10 Node, formato/build/lint/bundle aprovados, sem falhas/pulos .NET/Node. Maior chunk 307,41 kB. Sem homologação integrada. Sem stage/commit/push/deploy no repositório do diretor. A1 e D0 ainda exigem consolidação futura; não iniciar L09.
