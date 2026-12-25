# G09-MEGA2 — Propostas individuais de equipamento convencional

## Contrato

O modo manual permanece intacto. O mestre pode optar por uma proposta assistida, indicando explicitamente os modelos versionados e as posições que deseja considerar. O servidor não sorteia todo o catálogo, não concede gates de conteúdo e não amplia o acesso a modelos não verificados. O mestre deve revisar e confirmar o resultado integral. O plano continua local à confirmação, fora do rascunho; alternar o modo limpa o conjunto anterior para evitar interpretar escolhas obrigatórias como alternativas sem intenção.

Itens de mochila são obrigatórios. Cada posição equipada aceita uma alternativa ou nenhuma; a combinação conjunta é filtrada pelo validador de inventário existente. A carga confortável tem prioridade sobre alternativas que imponham penalidade; a carga obrigatória acima desse limiar pode ser mantida se transportável. Uma alternativa muito pesada pode ser descartada; definição inválida, arma com munição/requisito/efeito não resolvido ou outro erro de validação não é tratado como aprovação. Não há compra, transferência de estoque, Relíquia ou aquisição automática de poder.

## Política experimental

Até 12 linhas explícitas, quatro posições opcionais; enumeração conjunta finita (no máximo 256 combinações com 12 alternativas distribuídas igualmente pelas quatro posições). Pesos relativos por peça: `(1 + rank de maestria relevante) / (1 + raridade)^2`; escudo utiliza sua própria maestria e armadura não recebe rank fictício. Posição vazia tem peso 1, exceto mão principal cujo peso é `1 + rank de Artes Marciais`. Quando o mestre digita pesos por raridade, eles substituem o divisor da raridade; ver [mega3-equipamento-082-083-086-094.md](mega3-equipamento-082-083-086-094.md). Os produtos dos pesos orientam o sorteio condicionado às combinações válidas. Isso é uma heurística de afinidade, não IP, prova de utilidade ótima ou regra normativa. Não promete uniformidade da população. Seed, slot e namespace `assisted-equipment-v1` independem das outras etapas. A ordem das alternativas não altera a amostragem.

O selo vincula a prévia integral, a modalidade e, no modo assistido, a lista explícita de alternativas. A confirmação repete o processo sob lock e cria apenas as cópias listadas na prévia aprovada, junto ao restante da transação existente. Nenhum registro prévio é alterado durante a preparação.

## QA e limites

Três testes puros cobrem reprodução, diversidade, combinações de mãos, carga, mochila obrigatória e opções inválidas. Um teste PostgreSQL usa a confirmação existente, verifica os modelos realmente aprovados, idempotência, sigilo e ausência de gravação parcial. O cenário Chromium N2 existente passa pelo modo assistido; N1 mantém o manual. Não habilita a geração automática geral baseada em gates, munição vinculada, persistência de loadouts, capacidades sobrenaturais, IP ou avaliação integral do arsenal. Esses recortes continuam pendentes.
