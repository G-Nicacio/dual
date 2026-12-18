# Handoff — Dualidade

18/12/2026. Diretor aprovou o checkpoint recebido L03-HF/L04-A.1/ADR0016 e alinhamento, com sucesso DEV informado, e autorizou exclusivamente L04-B. Testes anteriores não repetidos para reconfirmar aprovação.

- Fase08/L04; próximo trabalho: **L04-B — convencional no combate real**, ainda sem código nesta consolidação.
- Base: main/361cec8 (L04-A). Checkpoint aprovado consolida os17 arquivos modificados recebidos, ADR0016, handoff/alinhamento e atualização do AGENTS raiz. Hash final identificável pelo commit “Consolida checkpoint aprovado L03-HF e L04-A.1 e autoriza L04-B”.
- Pacotes aprovados: L00/L01 genérico/L02/L03 infraestrutura/WEB-PERF-01/L04-A/A.1/L03-HF. Não implica catálogo canônico habilitado nem autorização de L04-C1 ou outros lotes.
- Estado: checkpoint aprovado para consolidação; L04-B autorizado, a implementar; entrega L04-B deverá aguardar aprovação antes de commit.
- Arquivos de L04-B: nenhum nesta versão de checkpoint. Não misturar o candidato novo com os patches anteriores.

## Decisões e fundações

Ler AGENTS raiz e interno, ADR0016 (prevalece nos pontos alterados), normas D04/§11, planoL04/R001–R003. Convencional: principal,60m,ref5000,dano fixo800maldito,VON+maestria no acerto, ignoraLimite, semEco/investimento. Sacrifício menor/igual/maiorHP: vivo/sobrevivência/morte, sempre disparo antes da liquidação inclusive erro. Avulso que zeraHP bloqueado; Trwanie do conjurador bloqueia qualquerStrahl. Variantes/DM01–04/Expert/Mestre excluídos de L04-B. Pendências desses conteúdos não bloqueiam o convencional básico nem serão resolvidas por inferência.

Reutilizar StrahlFixtureRules/EnergyRules (candidato interno, sem autorização de rede), CombatActionRules/CombatMath/CombatImpactRules/ledger, RacialAccessRules e gates de conhecimento/acesso, CombatEngine/reação/arena, CampaignService/transação/recibos/outbox/projeções. L04-A/A.1 continua referência de regressão; extrair componentes comuns sem segundo motor. Não confundir definição, conhecimento, acesso e execução disponível.

## Evidência histórica e ambiente

Aprovação/sucesso de L03-HF/A.1 informado explicitamente no novo prompt; contagens detalhadas não fornecidas. Inspeção anterior localizou L03-final:675.NET/10Node/51Chromium,exit0; anterior à divisão de bundle e aos patches atuais. WEB-PERF-01 reportou maior chunk302,14kB e10Chromium focados; não são novas execuções deste checkpoint. Limite500.000bytes porchunk continua no build. SDK local10.0.405,Node24.21.0,npm11.19.0,dependências presentes.

As17 alterações recebidas são: normas01/catálogo04, docs/l03-auditoria/progress, Domain/Assets/Vox, Rules/AssetEngine/EnergyRules/VoxConditionRules/VoxDamageRules/VoxHealingRules/VoxTargetingRules, Tests/StrahlFixtureTests/VoxInstantTests, Web/AssetPanel/api/assets; mais ADR0016 novo. Cinco métodos(seis casos) deHF e caso de igualdade deStrahl presentes. Sem nova execução de testes na consolidação; git diff --check executado. Versões históricas preservadas.

## Protocolo e transferência

Trabalhar um pacote delimitado; validação proporcional: formatação/verificação/build/.NETfocados,10Node do inventário,lint/TypeScript/build/frontend eChromium focados para fluxos alterados; sem suíte integrada completa nesta execuçãoL04-B. Bancos exclusivamente descartáveis e configurados antes dos testes. Não reinstalar dependências sem necessidade. Atualizar progresso/handoff e relatório com comandos, resultados reais e falhas. Sem push/deploy/destruição.

Após aprovação explícita de um pacote, commit local com seleção de arquivos e mensagem portuguesa; depois git archive para C:\Users\Gustavo\Downloads\Dualidade\Checkpoints, ZIP identificado pelo commit, após revisão de sensíveis versionados. AGENTS interno existe localmente mas é ignorado; não incluir conteúdo reservado automaticamente. Normas/ADRs versionados e instruções operacionais deste handoff entram no arquivo. ZIP deste checkpoint gerado somente após commit; conferir caminho/hash registrado na continuidade do progresso. Ao concluir L04-B, manter diff para revisão e **não avançar L04-C1**.
