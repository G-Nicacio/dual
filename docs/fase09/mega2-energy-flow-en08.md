# MEGA2 — EnergyFlowEN08

Baseline EnergyFlowRacial: 2297 testes homologados, 343 caminhos. EN08 continua experimental e bloqueado para importação, autorização operacional e geração; fixtures prospectivas não representam campanhas habilitadas.

## Integração contextual

`ReviewedStarterTalents.ContextBonus` agrega a contribuição de EN08 através de `ReviewedEnergyFlow.ResistanceBonus`, sem incluir EN08 na lista genérica de revisões exatas do catálogo. Isso preserva o gate operacional e a exigência transitiva de autorização vigente de EN06. A projeção `ContextualBonuses` acrescenta uma linha somente quando a mesma autoridade devolve um bônus não nulo. `SkillId` e `SkillTotal` nulos: +3 ao teste pertinente, não uma perícia fixa. `CombatMath.Skill` já utiliza o helper quando o chamador fornece contexto explícito; não aplicar a parcela duas vezes (total contextual OU contribuição contextual da perícia). Nenhum modificador permanente, recurso, acesso ou nova rolagem. A ficha existente já apresenta o contexto condicionado à decisão do mestre. Sem alterações de DTO ou frontend.

## Limites

Höllenschrei combina dano e interrupção inclusive de posturas e atos não energéticos; não há discriminador explícito de interferência externa na própria energia em seu teste genérico de VON. O mesmo vale para testes de concentração sem classificação inequívoca. Não inserir +3 em toda resistência, em Cisza ou em dano/mitigação por associação. Não inventar mecanismo de rolagem universal, perícia ou alvo. O bônus está disponível na via contextual existente para arbitragem explícita; eventual adaptação de manifestações específicas precisa de contrato inequívoco. Nenhuma alteração de regra autoral.

## QA

10 novos casos .NET: 8 variantes de contexto e autoridade, pins/custo/duplicatas/fingerprint inválidos e acesso de mestre/controlador versus observador. A regressão da fundação que esperava projeção ausente agora exige linha contextual prospectiva; os bloqueios de instalação/geração permanecem intactos. QA não cobre aquisição/revogação sob lock real. Próximo: geração prospectiva, consistência de selos e auditoria especializada/persistência; comparar pagamento convencional revogado versus Strahl IgnoreLimit contra controle sem revogação sob lock real, sem promover EN06–EN09 ou N7–N10.
