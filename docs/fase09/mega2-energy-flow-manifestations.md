# MEGA2 — EnergyFlowManifestations

Baseline: EnergyFlowCombat HF1, 2287 testes e 332 caminhos. EN06–EN09 continuam reservados, não importáveis, não autorizáveis e fora do gerador. Nenhuma alteração de definição, aquisição, custo ou fórmula.

## Integração

- `ManifestationPaymentRules.Prepare` recebe snapshot corrente; overload sem campanha preserva fixtures legadas. Pagamentos simultâneos mantêm o núcleo `EnergyRules.Pay`, sem persistir ajuste de limite.
- `AssetEngine` passa o estado candidato após preparação de ação, autoria ou reação aos três adaptadores. Inata, Relíquia, Liberação, Imposição e manifestações genéricas que usam esse caminho mantêm suas verificações prévias de origem, vínculo, consentimento, selo e revisão. Não são criadas novas formas de acesso.
- `VoxInstantRules.PreparePayment` exige campanha, inclusive no pré-teste da conclusão de recitação. Mantém política conhecida, sobrecarga, custo e semântica de falha existente (tentativa encerrada sem devolução da ação já comprometida).
- `VoxOriginalExecutionRules.Payment/OwnPayment` exige campanha. O gatilho automático do início de turno usa `s.State` antes de efeitos, e o pagamento malsucedido não aplica propriedade. Rotas sustentadas passam pela ativação comum e pela manutenção integrada em EnergyFlowResources.
- `ImpositionRules` usa `moved` na cobrança do ramo de lesão para não divergir da preparação do candidato de sucesso.

## Regressões novas (3 casos)

Dois casos pelo `AssetEngine`: manifestação genérica e Vox conhecido, ambos com política nominal 1250, vazão 1350, saldo 4000; revogar EN06, EN07 ou EN09 rejeita sem mutação/instância/débito. Com autoridade sintética integral paga 1250, saldo 2750, trace preservado. Terceiro caso testa pagamento agrupado 675+675, ausência de custo e exclusão de Hartowanie/Trwanie do adaptador genérico. O teste não cria aquisição/autorização real.

## Pendências explícitas

Não considerar comprovada a execução especializada individual sob revogação só pela propagação de contexto: testar recitação, reação, Vox original automático/sustentado, Inata/Relíquia, Liberação e Imposição (inclusive lesão) em fronteiras integradas. Ainda pendem execução racial (arsenal, reflexo, barreiras, interrupção), regeneração, Strahl, revisão de projeções/custos indiretos e geração prospectiva, EN08 contextual e QA transacional, inclusive trajetória legada com aprovação nula, reconexão, revogação sob lock e selos. Chamadores sem campanha em geração e fixtures não foram migrados neste lote. Nenhuma promoção operacional até auditoria de cobertura completa.
