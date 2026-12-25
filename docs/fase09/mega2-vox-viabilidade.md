# MEGA2 — Viabilidade energética do arsenal inicial

A aprendizagem continua independente da capacidade de conjurar. Para cada Vox aprendido, o servidor agora apresenta a avaliação de um pagamento isolado no estado inicial da ficha, sem recitação, sem sobrecarga futura, sem alvos e sem combate. Usa a resolução de política de `VoxInstantRules`, o custo conhecido de `EnergyRules` e a operação pura de pagamento do próprio motor. A ficha produzida por essa operação é descartada. Não há débito de recursos, ativação, gasto de ações, alteração de histórico, concessão de maestria ou validação geométrica.

* `payable`: o pagamento isolado é compatível com o estado inicial. Não prova disponibilidade de ação, alvo, efeito, concentração, manutenção ou sucessão de conjurações.
* `blocked`: o motor recusou por vazão, saldo ou estado de saúde. Isso não impede aprender o Vox.
* `unknown`: ausência de adaptador, recursos, política ou evidência; não equivale a custo zero ou impossibilidade.

O mestre pode escolher três políticas para propostas individuais: `uniform` (comportamento anterior), `prefer-payable` (primeiro sorteia entre pagáveis, depois entre os restantes), `only-payable` (restringe aos pagamentos comprovados, podendo propor zero conhecimentos). A amostragem continua uniforme sem reposição dentro do grupo, determinística por indivíduo, e nunca ultrapassa slots ou INT. O conjunto de entrada inteiro é validado antes de selecionar. Revisões inválidas e conteúdo reservado continuam bloqueadores, inclusive quando não seriam selecionados.

Os contadores do relatório distinguem elegibilidade para aprendizado, pagamento conhecido, bloqueado e desconhecido. A política, a prévia e os resultados entram no selo da confirmação. Mudar a política exige nova prévia, mesmo que os resultados coincidam. A opção permanece local à confirmação, não uma alteração da receita salva. A seleção não pretende ser um otimizador de utilidade do arsenal, IP ou avaliação de dano. Não habilita conteúdo novo.

QA: quatro fatos unitários sobre controle, fluxo, saldo, ausência de evidência, seleção e replay; ampliação do cenário PostgreSQL para rejeitar alteração de política após preparação; ampliação do Chromium real com política estrita e Vox de grau zero. Não há migration. Inatas, Relíquias e capacidades raciais completas continuam pendentes.
