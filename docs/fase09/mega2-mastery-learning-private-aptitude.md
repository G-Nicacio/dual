# MEGA2 — autoridade privada da aptidão natural

Baseline ApprovedMath: 2452 testes, 372 caminhos. GO autoral de 23/12/2026: escala 0,5 / 1 / 1,5 / 2 / 3, contextual por personagem e maestria, definida pelo GM e oculta do jogador.

## Contrato deste recorte

- `SetMasteryAptitude`: comando administrativo GM, revisão da campanha, motivo obrigatório, recibo idempotente e auditoria. `MasteryAptitudeChange(MasteryId, Aptitude)` com valor nulo limpa a atribuição. Não conceder aptidão padrão na ausência de registro.
- Registro opcional `CampaignState.MasteryAptitudes`, fora de `SheetState`, vinculado ao ID da campanha, personagem com ficha e definição exata atualmente presente no catálogo base ou importado. Atribuição independe de rank já comprado. IDs são exatos, sem aliases, relações inferidas ou expansão de famílias. Maestrias particulares fora desses catálogos (incluindo Vox original) ficam fora deste recorte.
- A consulta `MasteryAptitudeAuthority.Resolve` exige GM e snapshot do servidor. Ausência, duplicata, definição diferente/ausente, campanha divergente ou enum inválido não concedem autoridade. Alterações de catálogo não reescrevem o registro: uma definição idêntica voltando ao catálogo pode voltar a ser resolvida; uma definição alterada não pode. GM pode substituir ou limpar a atribuição explicitamente, inclusive limpar uma chave cuja definição saiu do catálogo. Sem migração automática quando a granularidade mudar.
- `CampaignView.MasteryAptitudes` somente para GM; campo nulo omitido em JSON, inclusive para os controladores e observadores. Sem notificações, revisão de personagem, mutação de ficha, reconciliação de combate ou recursos. A revisão administrativa da campanha avança uma vez; auditoria não inclui o valor de aptidão em Detail. Como outras ações administrativas não-undoable, constitui barreira para correção de mesa anterior. A correção de mesa usa o estado privado atual, não restaura aptidão histórica.
- A representação do enum experimental foi movida de Rules para Domain para permitir armazenamento tipado sem dependência inversa; ordem dos cinco valores preservada. Sem mudar matemática aprovada ou consumo de pontos.
- Sem integração com QuoteCurrentRank, GrantExperience, compra/concessão de rank, sampler, MT ou aprendizado real. Sem conversão de XP, arredondamento, grafo definitivo, reprecificação entre patamares ou abertura N7–N10. Não há migração SQL: snapshot existente usa JSON e campo opcional. Não criar registros em campanhas existentes pela instalação. Não há editor web nesta fatia; comando usa o serviço de campanha existente.

QA candidata: teste puro de autorização, vínculo, escala, roundtrip e privacidade de projeção, e PostgresFact pelo CampaignService real, campanha descartável, replay, revisão, ausência de efeitos na ficha e revogação. Execução .NET/PG depende do DEV.

## Registro em lote e sorteio (27/12/2026)

- O mestre registra uma por uma, em lote, por sorteio ou misturando os dois. O lote só preenche o que falta: nada já registrado muda, e salvar de novo não sorteia outra vez.
- A distribuição padrão é 15%, 60%, 20%, 4% e 1%, da menor aptidão à maior. É parâmetro do sorteio, não uma lei da população, e o mestre pode trocar os pesos.
- O sorteio cobre as maestrias do catálogo que a pessoa pode treinar. Maestria racial só entra para quem é daquela natureza, e maestria individual, só para o dono.
- No gerador, o mesmo sorteio é opcional. Sai da semente da ficha, aparece na prévia e é gravado na confirmação.
- Só o mestre vê o resultado.
