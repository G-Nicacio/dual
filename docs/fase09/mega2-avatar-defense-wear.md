# MEGA2 — DF08: desgaste defensivo convencional

Baseline AvatarCatalogAudit homologada: 1904 testes, 247 caminhos, evidencias-20261223-032237382.zip. Fonte C SHA256 c0fc24eee0be70ecde9b68f14e2769c387b2254c6c5d76abc39ddf10e2c1a60a, C47904: **DF08 Equipamento Resiliente — Reduz em 25% o desgaste dos equipamentos defensivos.** Requisito DF06; custo 1 (C47880). O inventário documental anterior permanece um snapshot histórico.

O executor experimental, revisão `g09-defense-wear-1`, usa o valor decimal de desgaste convencional que o motor já calcula para escudo e armadura. Multiplica por 0,75, sem novo arredondamento, após os fatores convencionais de sucesso e expertise de escudo. Não altera HP, mitigação, reação, regra de quebra, integridade máxima ou o valor original de sobreposições. O desconto só incide no desgaste causado pela resolução convencional de ataque em equipamento disponível do defensor, quando DF06 e DF08 foram adquiridos com revisões exatas e ambos os executores possuem autorização operacional atual. O motor de ativos continua responsável por efetivar o desgaste e reconciliar integridade/overlays. Nenhuma aplicação a armas, reparo, alteração direta de propriedade, comandos avulsos de desgaste ou manifestações que destroem equipamentos; esses escopos não são presumidos pelo adaptador. Se outro tipo de desgaste defensivo precisar do mesmo efeito, identificar sua fronteira e regra antes de estender.

A definição exata é reconhecida pela validação existente, inclusive autorização explícita, mas **não entra em Definitions/Install nem em Policies/ChooseRecipe do pacote padrão**. Não há promoção automática, importação em campanha, alteração do pool histórico ou mudança do teto. Importação e autorização explícitas do GM seguem o fluxo existente; a integração de geração deverá ser decidida após homologação e revisão dos demais efeitos. Reinstalar o pacote padrão não restaura autorização revogada de DF08. A definição não autoriza por si só nenhum executor.

## Fronteiras não resolvidas

- DF07: esclarecer se os 10% de dano restante são exclusivos das parcelas bloqueáveis e se Meio Bloqueio (automático) conta como bloqueio bem-sucedido; não implementar a redução antes de resolver.
- MB06/MB10: o modelo espacial atual possui multiplicadores de terreno, não distinção normativa suficiente entre difícil convencional e restrições não convencionais. Não converter arbitrariamente multiplicadores ou alterar navegação; MB08/MB09 exigem caminhos reais de salto/queda.
- EN06–09: confirmar a base de vazão e a composição com Doskonalosc; o caminho atual tem `EnergyRules.Derive(sheet)` sem autoridade de catálogo, e não se deve aplicar modificador apenas em projeção.
- MT01–05: o motor registra XP inteiro concedido, sem distinção autoritativa entre natural e formal nem a regra de arredondamento/composição completa. Não aumentar grants genéricos nem evoluir rank automaticamente.

## QA

Nove novos casos em CombatShieldTests: duas variantes de defesa com escudo e armadura e desgaste decimal; seis recusas por aquisição/autorizações/revisão; uma prova de não promoção e de desgaste avulso inalterado. N7–10 continuam bloqueados. 90 Node executados no container; C#, formatação e Chromium dependem do DEV.
