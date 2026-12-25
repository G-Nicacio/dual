# MEGA2 — EnergyFlowRacial

Baseline EnergyFlowManifestations: 2290 testes homologados, 336 caminhos. Integração em fatia, sem instalar/autorizar EN06–EN09 nem promover ao gerador. A composição experimental da fundação permanece inalterada.

## Caminhos migrados

- RacialArsenalCommands: ativação convencional, incluindo Doskonalosc (pagamento antes da contribuição da nova ativação), Cisza e demais modalidades suportadas.
- RacialArsenalReactions: reação comum e Przeskok; RacialArsenalStructures: contato; RacialBastionRules: fortaleza; RacialInterruptionRules: interrupção; RacialReflectionRules: pagamento do refletor. Todos usam o snapshot corrente no pagamento. A manutenção racial já havia sido migrada em EnergyFlowResources.
- RegenerationRules: orçamento da cotação usa a vazão corrente; Apply recalcula a cotação e usa o mesmo contexto no pagamento especializado PayRegeneration, preservando a janela vital e a alocação por parcela. RegenerationCombatRules passa contexto em cotação deliberada/expert/vital, resolução deliberada, automática, oferta expert e resposta. Chamadores puros/fixtures sem campanha preservam o caminho anterior.

## Exceções preservadas e inventário residual

Strahl convencional usa PrepareJointStrahl (custo vital diferido até impacto); salvas/variantes validam políticas IgnoreLimit=true, VitalPayment=false. Estes pagamentos NÃO consomem a vazão convencional. Não migrar só por contagem de chamadas: não há benefício de alterar esses executores; os novos testes verificam equivalência de custo e resultado com o núcleo contextual, fingerprint convencional e ausência de extensão ao pagamento vital das variantes. Controle, Doskonalosc, sobrecarga e saldo continuam governando o custo. StrahlFixtureRules e HartowanieFixtureRules são candidatos autônomos, não caminhos de campanha.

Chamadas a Derive sem campanha que usam somente controle, reserva, estoque ou custo (por exemplo ContextPolicy, SolarExposureRules, ResourceTime recuperação, ResourceEngine SetBalance, Resurgence e Eco) não dependem da vazão. Não alterar a semântica dessas propriedades. Revisar os chamadores indiretos, especialmente projeções de geração, CandidateResourceInitialization, CandidateCanonicalSheet, ManualCandidateVox e confirmação de candidatos, antes de ativar revisões. Nenhuma conclusão de exaustividade por grep.

## Cobertura acrescentada

7 casos .NET (fixtures sintéticas, sem aquisição persistente): Cisza paga 400 com L0=310, L=418, rejeita as três revogações antes de gastar ação/criar capacidade; quatro casos de cotação e execução deliberada de regeneração (L=135/100/110/120, HP=90/66/73/80, custo=135/99/110/120) com recibo; fingerprint e pagamento vital Strahl convencional invariantes, variante sem saldo rejeitada; Lebensraubstrahl e Salvenstrahl preservam exceção e não ganham vital, equivalência com núcleo contextual antes/depois de revogação.

Não extrapolar cobertura de Cisza para todas as reações/estruturas, ou regeneração deliberada para janelas automática/expert/vital. Permanecem regressões específicas de revogação nesses caminhos, Strahl real sob lock, manifestações especializadas, trajetória legada com ConventionalPaymentApproval nulo e reconexão, EN08 contextual, geração/selos, inventário final e QA transacional. EN06–EN09 seguem bloqueados. Nenhuma nova regra autoral.
