# ADR 0004 — Energy, relógio, descanso e saúde

15/12/2026 (America/Sao_Paulo). Aceite local da fase 02 e GO somente da fase 03 recebidos via Dot, QA delegado pelo diretor. Implementação local para revisão; sem fase 04, push ou deploy. O pacote normativo original e as revisões de Hartowanie foram preservados.

## Motor e persistência

`EnergyRules`, `HealthRules`, `ResourceEngine` e `ResourceTime` são puros. `ResourceState` é opcional por ficha; `CampaignTimeline` é opcional por campanha. Inicialização explícita aproveita os snapshots existentes sem preencher tetos, criar HP ou inferir capacidades. Migração 004 apenas acrescenta `Timeline:null` ao legado; 001–003/checksums preservados. Sem novas dependências de aplicação.

Comando `CampaignAction.Resources` e prévia autenticada/CSRF `/resource-preview` passam pela autorização central. Jogador controla apenas pagamento por políticas conhecidas e passivo em janela autorizada; configuração, saldo, dano/cura, tempo, descanso e arbitragem são exclusivos do mestre. Clientes não escolhem custo/resultado, dono ou permissão. Confirmação usa revisão, recibo por ator/campanha/comando, snapshot, evento `resources-1` com segundos ficcionais e outbox no mesmo commit. Prévia não grava recibo, relógio, sorteio ou débito.

## Energy

Estoque verdadeiro não é saldo. Protegido=ceil(5%E); reserva acessível e limite derivam das bases normativas, nível e Manipulação. Reforço passivo é contribuição separada nos quatro físicos, excluída da própria base de cálculo. Controle usa baseline/primeiro Eco ou override explicitamente registrado; nenhum poder é inferido da raça/lore.

`EnergyPolicy` versionada contém categoria, referência variável resolvida antes do uso, controle, sobretaxa, manutenção, limite, origem, pagamento vital e elegibilidade Eco. Revisão de mesmo ID/versão é imutável; edição de políticas durante janela de encontro travada é recusada. Visibilidade pode ser corrigida sem alterar a regra. Manutenções fixam a política completa no registro, evitando alterar efeitos vigentes ao importar nova versão.

Sobrecusto aplica ceil após controle; usos pagos aumentam o contador, manutenção/gratuidade não. Rodada global é uma fronteira de 10s, independente de turno próprio; uma rodada sem uso pago reduz um contador. Sequenciais validam cada demanda, simultâneos compartilham o limite. Ambiente exige aprovação explícita, não gasta/recupera saldo próprio nem gera Eco antecipado. Strahl ignora limite e, com elegibilidade híbrida confirmada, paga déficit por ceil(deficit/Cref*HPmax), caindo somente após o pagamento ter sido aceito. A manifestação completa e o Eco continuam na fase 08.

Mudança de teto reduz saldo se necessário e nunca preenche ao aumentar. Recuperação conserva numerador fracionário em denominador 3.600.000 (taxas inteiras em milésimos/hora), inclusive entre comandos; ao atingir o teto descarta fração/excedente. Correção manual de saldo é operação explícita, justificada, limitada à reserva e reinicia somente sua fração.

## Relógio e descanso

Tempo é decimal em segundos de campanha. Avanço busca a próxima fronteira de atividade, rodada relevante, manutenção ou expiração. Expiração tem precedência sobre manutenção no mesmo segundo. Todas as operações automáticas do mesmo instante são preparadas numa cópia; se alguma exige decisão, nenhuma recebe prioridade de pagamento implícita. A recuperação até aquela fronteira permanece, o restante para em `PendingTimeDecision`. O mestre resolve o efeito específico e retoma o plano original. Há limite técnico de 100.000 fronteiras por comando; excesso recusa sem commit, permitindo subdividir o avanço.

Descanso guarda início/destino, participantes, intervalos individuais sem lacunas/sobreposição, condições, alimentação, acomodação, multiplicador, interrupção, decisão de elegibilidade e resultados. Relógio avança uma vez para todos; cotidiano/repouso/meditação/sono recuperam 2/5/8/12,5% da reserva por hora, combate zero. Vigília exige classificação explícita. Um participante pode recuperar Energy enquanto seus usos aguardam decisão. Curto/longo usam mínimos de 1h/8h e aprovação individual, sem criar política automática para P05. Interrupção por fronteira invalida aprovação antecipada dos usos, exigindo nova decisão. Cancelar não restaura usos.

Longo restaura usos curtos e longos; curto apenas curtos. `RestRecharge` de talento e contadores tipados são explicitamente aprovados; expansão pode ter reset zero, Ascensão reset máximo. Nenhuma capacidade é criada. Resultados guardam antes/depois de saldo, HP e contadores/usos com visibilidade. Aprovação posterior atualiza os usos sem reaplicar tempo/Energy ou reescrever os valores históricos de HP/saldo. IDs de descanso e recibos impedem replay; histórico/reabertura são leitura.

## Saúde e pendências

HP atual continua persistido. Mudança temporária de CON/passivo conserva déficit absoluto enquanto HP positivo, limitada ao novo máximo. Ao chegar a zero registra Moribundo sem fabricar dano/ferimento ou falhas; retorno do teto não revive. Aumento por nível/permanente não cura. Morto não revive por cura convencional. Dano adicional em Moribundo registra as falhas normativas, sem antecipar turno, rolagem de morte ou motor de combate.

Parcelas guardam origem, natureza, dano efetivo após clamp, restante recuperável, restrições e instante. Overkill não aumenta a parcela. Solar é não regenerável. HP inicial parcial é déficit sem origem; mestre pode classificá-lo explicitamente sem alterar HP. Cura exige IDs e ordem explícitos de parcelas, respeita restrições e cura apenas o efetivamente recuperável. Nenhuma ordem universal é deduzida (P06). Conflitos entre teto e ledger bloqueiam cura até reconciliação explícita que só pode reduzir parcelas antigas/deficit, nunca criar ferimentos. Lacuna por aumento de teto não vira dano curável automaticamente. Essa política conservadora mantém P06 aberta.

Condição anatômica/neurológica é registro separado de HP e contadores. Dormir não altera HP, amputação ou lesão. `Frozen` é apenas contrato interno seguro para a fase 08: não há ativação pública de Trwanie nem implementação parcial de dano diferido/P07. Turnos de alvo/eventos de combate, exposição solar, lesões automáticas, técnicas e manutenções canônicas serão ligados às fases 05/08; nesta fase durações operacionais são segundos, incluindo rodadas convertidas em 10s.

P24: redistribuição passiva exige confirmação do mestre antes da primeira ação da rodada; leitura ou turno de cliente não abre janela. P01/P14 anteriores permanecem abertas. Nenhuma fórmula antiga, pressão energética, reforço ativo ou cânone ausente foi introduzido.

## Interface e acesso

Painéis PT-BR de recursos/saúde e tempo/descanso, padrão copiável com override individual, prévia sem cobrança, confirmação e popup de conclusão reabrível. Prévia inclui usos restaurados e efeitos pendentes. Projeções allowlist compartilham o filtro entre HTTP, exportação e SignalR; somente controlador/mestre vê mecânica. Estoque/protegido, ledger/fontes, planos individuais e capacidades/contadores reservados são do mestre. Histórico do jogador inclui apenas seus participantes autorizados e usos conhecidos; não recebe contagem ou nomes de outros participantes. Popup aberto usa a projeção atual e desaparece na revogação; reconexão não devolve o histórico retirado.

Execuções e rastreabilidade em [progress.md](../progress.md). Docker/CI remoto não foram executados nesta rodada.
